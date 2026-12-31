using System.Runtime.InteropServices;
using Cloris.Aion2Flow.SceneRuntime.Archive;
using Cloris.Aion2Flow.SceneRuntime.Combat;
using Cloris.Aion2Flow.SceneRuntime.Identity;
using Cloris.Aion2Flow.SceneRuntime.Journal;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.SceneRuntime.Runtime;
using Cloris.Aion2Flow.SceneRuntime.Stores;

namespace Cloris.Aion2Flow.SceneRuntime.Projection;

// A player in sight as SceneReadModelOwner.CopySightPlayersTo reads them: Known false for you and an id the scene has no
// player for; IsEnemy not on your side (IsOnYourSide); InYourGroup your party or force; Rank and CombatPower from their spawn
// (0 unknown); Damage what they and their summons did to you in the window read; InYourLegion of your legion (IsInYourLegion).
public readonly record struct SightPlayer(int EntityId, bool Known = false, string Nickname = "", CharacterClass? Class = null,
    int OriginServerId = 0, bool IsEnemy = false, bool InYourGroup = false, int Rank = 0, int CombatPower = 0, long Damage = 0, bool InYourLegion = false);

public sealed class SceneReadModelOwner(
    ObservedEventJournal journal,
    Guid encounterId,
    DateTimeOffset sceneStarted,
    EntityStore entities,
    SceneBoundaryStore boundary,
    RuntimeMetadataRegistry metadataRegistry,
    CombatStore combat,
    TimeProvider? timeProvider = null,
    ICombatOccurrenceObserver? combatOccurrenceObserver = null,
    IAuraLifecycleObserver? auraLifecycleObserver = null,
    long? startObservationOrdinal = null)
{
    public const long BossFocusVisibilityTimeoutMilliseconds = 10_000;
    private readonly Lock _gate = new();
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;
    private readonly SceneProjectionState _projection = new(encounterId, entities, boundary, metadataRegistry, combat, combatOccurrenceObserver, auraLifecycleObserver);
    private readonly SceneCombatSnapshotBuilder _snapshotBuilder = new();
    private readonly Dictionary<int, CombatDetailSubscription> _detailSubscriptions = [];
    private readonly Dictionary<int, CombatDetailDelta> _lastDetailDeltas = [];
    private readonly Dictionary<BossDamageContributionKey, BossDamageContributionAccumulator> _bossDamageContributionScratch = [];
    private readonly List<BossDamageContribution> _bossDamageContributionBuffer = [];
    // CopySightPlayersTo's per-player damage, reused; only touched under _gate.
    private readonly Dictionary<int, long> _liveDamage = [];
    private JournalEntriesReader? _applyEntriesReader;
    private JournalCursor _cursor = journal.CreateCursor(startObservationOrdinal ?? journal.FirstObservationOrdinal);
    private long _lastAppliedFlushId = startObservationOrdinal.HasValue ? journal.LastCompletedFlushId : -1;
    private long _appliedFlushId = startObservationOrdinal.HasValue ? journal.LastCompletedFlushId : -1;
    private SnapshotCacheKey _snapshotCacheKey;
    private SceneCombatSnapshot? _snapshotCache;
    private long _snapshotCacheValidUntilMilliseconds = -1;
    private ProjectionCacheStats _projectionCacheStats;
    // The monotonic timestamp (TimeProvider.GetTimestamp) when the latest entry was applied, none before one: the running
    // time goes on by the time since then (GetRunningLeadMilliseconds).
    private long? _latestEntryAppliedTimestamp;

    public SceneReadModelOwner(ObservedEventJournal journal) : this(journal, Guid.NewGuid(), DateTimeOffset.Now)
    {
    }

    public SceneReadModelOwner(ObservedEventJournal journal, Guid encounterId) : this(journal, encounterId, DateTimeOffset.Now)
    {
    }

    public SceneReadModelOwner(ObservedEventJournal journal, Guid encounterId, DateTimeOffset sceneStarted) : this(journal, encounterId, sceneStarted, new EntityStore(), new SceneBoundaryStore(), new RuntimeMetadataRegistry(), new CombatStore())
    {
    }

    public SceneReadModelOwner(ObservedEventJournal journal, Guid encounterId, DateTimeOffset sceneStarted, RuntimeMetadataRegistry metadataRegistry) : this(journal, encounterId, sceneStarted, new EntityStore(), new SceneBoundaryStore(), metadataRegistry, new CombatStore())
    {
    }

    public SceneReadModelOwner(ObservedEventJournal journal, Guid encounterId, DateTimeOffset sceneStarted, RuntimeMetadataRegistry metadataRegistry, TimeProvider timeProvider) : this(journal, encounterId, sceneStarted, new EntityStore(), new SceneBoundaryStore(), metadataRegistry, new CombatStore(), timeProvider)
    {
    }

    public SceneReadModelOwner(ObservedEventJournal journal, Guid encounterId, DateTimeOffset sceneStarted, RuntimeMetadataRegistry metadataRegistry, TimeProvider timeProvider, ICombatOccurrenceObserver combatOccurrenceObserver) : this(journal, encounterId, sceneStarted, new EntityStore(), new SceneBoundaryStore(), metadataRegistry, new CombatStore(), timeProvider, combatOccurrenceObserver)
    {
    }

    public SceneReadModelOwner(ObservedEventJournal journal, Guid encounterId, DateTimeOffset sceneStarted, RuntimeMetadataRegistry metadataRegistry, TimeProvider timeProvider, ISceneEventObserver sceneEventObserver) : this(journal, encounterId, sceneStarted, new EntityStore(), new SceneBoundaryStore(), metadataRegistry, new CombatStore(), timeProvider, sceneEventObserver, sceneEventObserver)
    {
    }

    public SceneReadModelOwner(ObservedEventJournal journal, Guid encounterId, DateTimeOffset sceneStarted, RuntimeMetadataRegistry metadataRegistry, TimeProvider timeProvider, ICombatOccurrenceObserver? combatOccurrenceObserver, IAuraLifecycleObserver? auraLifecycleObserver) : this(journal, encounterId, sceneStarted, new EntityStore(), new SceneBoundaryStore(), metadataRegistry, new CombatStore(), timeProvider, combatOccurrenceObserver, auraLifecycleObserver)
    {
    }

    public SceneReadModelOwner(ObservedEventJournal journal, Guid encounterId, DateTimeOffset sceneStarted, EntityStore entities, SceneBoundaryStore boundary, CombatStore combat) : this(journal, encounterId, sceneStarted, entities, boundary, new RuntimeMetadataRegistry(), combat)
    {
    }

    public SceneReadModelOwner(ObservedEventJournal journal, EntityStore entities, SceneBoundaryStore boundary, CombatStore combat) : this(journal, Guid.NewGuid(), DateTimeOffset.Now, entities, boundary, new RuntimeMetadataRegistry(), combat)
    {
    }

    public SceneReadModelOwner(ObservedEventJournal journal, EntityStore entities, SceneBoundaryStore boundary, RuntimeMetadataRegistry metadataRegistry, CombatStore combat) : this(journal, Guid.NewGuid(), DateTimeOffset.Now, entities, boundary, metadataRegistry, combat)
    {
    }

    public EntityStore Entities => _projection.Entities;

    // For the group frame: how often they died in the current boss fight.
    internal int CountBossFightDeaths(int entityId) => _projection.Applier.BossFights.DeathsOf(entityId);
    // For the group frame: whether their heartbeats place them on your map (GroupPresence.IsPlacedHere).
    internal bool IsPlacedHere(int entityId) => _projection.Presence.IsPlacedHere(entityId);
    public SceneBoundaryStore Boundary => _projection.Boundary;
    public RuntimeMetadataRegistry MetadataRegistry => _projection.MetadataRegistry;
    public CombatStore Combat => _projection.Combat;
    public MechanicStore Mechanics => _projection.Applier.Mechanics;
    public ResourceStore Resources => _projection.Applier.Resources;
    public EntityVitalStore EntityVitals => _projection.Applier.EntityVitals;
    public AuraStore Auras => _projection.Applier.Auras;
    public DomainEventApplier Applier => _projection.Applier;
    public BossFocusStore BossFocus => _projection.Applier.BossFocus;
    public CombatantStatisticsScope CombatantStatisticsScope => _projection.CombatantStatisticsScope;
    public Guid EncounterId { get; private set; } = encounterId;
    public SceneKind Kind { get; private set; } = SceneKind.Standard;
    public DateTimeOffset SceneStarted { get; private set; } = sceneStarted;
    public long SceneStartObservationOrdinal { get; private set; } = startObservationOrdinal ?? journal.FirstObservationOrdinal;
    public long AppliedObservationOrdinal { get; private set; }
    public long AppliedNextObservationOrdinal => _cursor.NextObservationOrdinal;
    public long AppliedFlushId => _appliedFlushId;
    // The scene's clock as its entries tell it: the latest applied (ms from the scene's start).
    internal long LatestObservedAtMilliseconds
    {
        get
        {
            lock (_gate)
                return _projection.LatestObservedAtMilliseconds;
        }
    }
    public ProjectionCacheStats ProjectionCacheStats => _projectionCacheStats;
    public bool HasPendingProjectionChanges
    {
        get
        {
            lock (_gate)
                return HasPendingProjectionChangesCore();
        }
    }

    internal bool HasCombatData
    {
        get
        {
            lock (_gate)
            {
                RefreshCore();
                return _projection.Combat.Combatants.Count > 0;
            }
        }
    }

    public SceneCombatSnapshot CreateSnapshot()
    {
        lock (_gate)
        {
            RefreshCore();
            return CreateSnapshotCore();
        }
    }

    public SceneReadModelFrame CreateFrame(int detailCombatantId = 0, bool forceDetailRefresh = false)
    {
        lock (_gate)
        {
            RefreshCore();
            return CreateFrameWithMarkers(detailCombatantId, forceDetailRefresh, null);
        }
    }

    public SceneReadModelFrame CreateFrame(int detailCombatantId, ICombatDetailEventWriter detailWriter, bool forceDetailRefresh = false)
    {
        lock (_gate)
        {
            RefreshCore();
            return CreateFrameWithMarkers(detailCombatantId, forceDetailRefresh, detailWriter);
        }
    }

    public SceneArchivePayload CreateArchivePayload()
    {
        lock (_gate)
        {
            RefreshCore();
            var snapshot = CreateSnapshotCore();
            return SceneArchivePayload.CreateLocked(
                snapshot,
                SceneStarted,
                _projection.Entities,
                _projection.Boundary,
                _projection.MetadataRegistry,
                _projection.Applier.BossFocus,
                _projection.Applier.EntityVitals,
                _projection.Combat,
                _projection.Applier.Mechanics,
                _projection.Applier.Resources,
                CreateAdapter(),
                CreateTimelineSegment(isLiveGrowing: false),
                _projection.Applier.BossFights.CreateSnapshots(GetSceneNowMilliseconds()),
                UhsCounted);
        }
    }

    internal SceneArchivePayload CreateArchivePayload(long endObservationOrdinalExclusive)
    {
        lock (_gate)
            return CreateArchivePayloadCore(endObservationOrdinalExclusive);
    }

    internal SceneArchivePayload CreateMapBoundaryArchive(long endObservationOrdinalExclusive)
    {
        lock (_gate)
        {
            if (endObservationOrdinalExclusive < _cursor.NextObservationOrdinal)
                throw new InvalidOperationException("Cannot create a map-boundary archive before the applied journal cursor.");

            RefreshCore(endObservationOrdinalExclusive, completeFlushes: false);
            _projection.CompleteFlush();
            var snapshot = CreateSnapshotCore();
            return SceneArchivePayload.CreateLocked(
                snapshot,
                SceneStarted,
                _projection.Entities,
                _projection.Boundary,
                _projection.MetadataRegistry,
                _projection.Applier.BossFocus,
                _projection.Applier.EntityVitals,
                _projection.Combat,
                _projection.Applier.Mechanics,
                _projection.Applier.Resources,
                CreateAdapter(),
                CreateTimelineSegment(isLiveGrowing: false, endObservationOrdinalExclusive),
                _projection.Applier.BossFights.CreateSnapshots(GetSceneNowMilliseconds()),
                UhsCounted);
        }
    }

    internal SceneJournalSegment CreateLiveTimelineSegment() => CreateLiveTimelineSegment(out _, out _);

    internal SceneJournalSegment CreateLiveTimelineSegment(out Guid encounterId, out DateTimeOffset sceneStarted) =>
        CreateLiveTimelineSegment(out encounterId, out sceneStarted, out _);

    // With its scene's id and start, and who counts when (the fight graphs' UHS and Rec., SceneReadModelFrame.UhsCounted),
    // under the same lock: read unlocked, they can tear or straddle a reset (see MainViewModel.RememberSeenLevels), and a
    // frame's could be a pull behind the journal.
    internal SceneJournalSegment CreateLiveTimelineSegment(out Guid encounterId, out DateTimeOffset sceneStarted, out IReadOnlyDictionary<int, UhsCount> uhsCounted)
    {
        lock (_gate)
        {
            RefreshCore();
            (encounterId, sceneStarted) = (EncounterId, SceneStarted);
            uhsCounted = UhsCounted;
            return CreateTimelineSegment(isLiveGrowing: true);
        }
    }

    internal T ReadLocked<T>(Func<EntityStore, SceneBoundaryStore, RuntimeMetadataRegistry, CombatStore, MechanicStore, ResourceStore, SceneCombatSnapshotAdapter, T> reader)
    {
        lock (_gate)
        {
            RefreshCore();
            return reader(_projection.Entities, _projection.Boundary, _projection.MetadataRegistry, _projection.Combat, _projection.Applier.Mechanics, _projection.Applier.Resources, CreateAdapter());
        }
    }

    public CombatDetailDelta CreateDetailDelta(SceneCombatSnapshot snapshot, int combatantId, bool forceRefresh = false)
    {
        lock (_gate)
        {
            RefreshCore();
            var adapter = CreateAdapter();
            return CreateDetailDeltaCore(adapter, snapshot, combatantId, forceRefresh);
        }
    }

    // A combatant's detail events from one moment to another, e.g. one boss fight; leaves the live detail feed alone. None
    // for a snapshot of an earlier encounter: its moments are another scene's.
    public CombatDetailDelta CreateDetailDeltaWithin(SceneCombatSnapshot snapshot, int combatantId, long fromMilliseconds, long toMilliseconds)
    {
        lock (_gate)
        {
            if (snapshot.EncounterId != EncounterId)
                return new CombatDetailDelta { CombatantId = combatantId };

            var events = CreateAdapter().CreateDetailEventsWithin(snapshot, combatantId, fromMilliseconds, toMilliseconds);
            return new CombatDetailDelta
            {
                CombatantId = combatantId,
                MetricEvents = events.MetricEvents,
                MechanicEvents = events.MechanicEvents,
                ResourceEvents = events.ResourceEvents
            };
        }
    }

    // The same straight into a writer, no lists (the solo meter's skill rows, MainViewModel.RefreshSkills); nothing for a
    // snapshot of an earlier encounter.
    public void WriteDetailEventsWithin(SceneCombatSnapshot snapshot, int combatantId, ICombatDetailEventWriter writer, long fromMilliseconds, long toMilliseconds)
    {
        lock (_gate)
        {
            if (snapshot.EncounterId == EncounterId)
                CreateAdapter().WriteDetailEvents(snapshot, combatantId, writer, CombatDetailProjectionScope.EncounterWindow, fromMilliseconds, toMilliseconds);
        }
    }

    // The players' metric events from one moment to another, all in one pass (the fight graphs, best runs); see
    // SceneCombatSnapshotAdapter.CreateMetricEventsWithin. None for a snapshot of an earlier encounter.
    public Dictionary<int, List<CombatMetricDetailEvent>> CreateMetricEventsWithin(SceneCombatSnapshot snapshot, IReadOnlyCollection<int> players, long fromMilliseconds, long toMilliseconds)
    {
        lock (_gate)
            return snapshot.EncounterId != EncounterId ? [] : CreateAdapter().CreateMetricEventsWithin(snapshot, players, fromMilliseconds, toMilliseconds);
    }

    // The same for a fight still going, read on from where the last read of it stood (since; see
    // SceneCombatSnapshotAdapter.CreateMetricEventsWithin).
    internal FightEvents CreateFightEvents(SceneCombatSnapshot snapshot, IReadOnlyCollection<int> players, long fromMilliseconds, long toMilliseconds, FightEventsCheckpoint? since)
    {
        lock (_gate)
        {
            if (snapshot.EncounterId != EncounterId)
                return new FightEvents(static _ => []);

            var lists = CreateAdapter().CreateMetricEventsWithin(snapshot, players, fromMilliseconds, toMilliseconds, since, out var firstSecond, out var checkpoint);
            return new FightEvents(id => lists.TryGetValue(id, out var list) ? list : [], firstSecond, checkpoint);
        }
    }

    public CombatSkillBreakdownSnapshot CreateSkillBreakdown(SceneCombatSnapshot snapshot, int combatantId)
    {
        lock (_gate)
        {
            RefreshCore();
            return CreateAdapter().CreateSkillBreakdown(snapshot, combatantId);
        }
    }

    public void Refresh()
    {
        lock (_gate)
        {
            RefreshCore();
        }
    }

    // The PvP death recap: the player's latest death in this scene (null: none), counting the damage of the last windowSeconds
    // before it (0: since the HP was last full), and their last own HP update (null: none yet), in Unix ms.
    public DeathRecap? ReadLatestDeathRecap(int windowSeconds, out long? localPlayerHp)
    {
        lock (_gate)
        {
            RefreshCore();
            return _projection.Applier.ReadDeathRecap(SceneStarted.ToUnixTimeMilliseconds(), windowSeconds, out localPlayerHp);
        }
    }

    // The Players in sight frame: one SightPlayer per id, in order, with the damage on you in the death recap's window ending
    // now (windowSeconds as ReadLatestDeathRecap's) and totalDamage all of it, players and NPCs; false while you're dead (no
    // damage then). The ids are the capture's raw ones, the journal's for players but after a rare id reuse (the group frame
    // joins them so too).
    public bool CopySightPlayersTo(IReadOnlyList<int> entityIds, int windowSeconds, List<SightPlayer> into, out long totalDamage)
    {
        lock (_gate)
        {
            RefreshCore();
            var alive = _projection.Applier.ReadLiveDamage(GetSceneNowMilliseconds(), windowSeconds, _liveDamage, out totalDamage);
            var self = MetadataRegistry.LocalPlayerEntityId;
            var yours = MetadataRegistry.TryGetPcMetadata(self, out var you) ? you.Faction : Faction.Unknown;
            var yourSide = MetadataRegistry.LocalPlayerSide();
            into.Clear();
            foreach (var entityId in entityIds)
            {
                into.Add(entityId != self && MetadataRegistry.TryGetPcMetadata(entityId, out var player)
                    ? new SightPlayer(entityId, Known: true, player.Nickname, player.CharacterClass, player.OriginServerId ?? 0, !IsOnYourSide(player, yours, yourSide),
                        player.HasGroupRelation, player.Rank, player.CombatPower, _liveDamage.GetValueOrDefault(entityId), IsInYourLegion(player, you))
                    : new SightPlayer(entityId));
            }

            return alive;
        }
    }

    // Your legion (the map's green ring): both names known and alike, and the same server where both servers are known, as
    // servers can have legions of the same name and cross-server areas such as the Abyss mix them. you: your metadata, or
    // none (default: no legion).
    private static bool IsInYourLegion(in PcMetadata player, in PcMetadata you) =>
        you.HasLegionName && player.HasLegionName && string.Equals(player.LegionName, you.LegionName, StringComparison.Ordinal) &&
        !(player.HasOriginServerId && you.HasOriginServerId && player.OriginServerId != you.OriginServerId);

    // enemies: whoever opened an aura on the target from the other side (IsOnYourSide), a summon by its owner; nobody in the Abyss
    // Outland, where there are no sides: what anyone but the target itself opened on it is an enemy's.
    internal SceneLocalPlayerFrame CopyLocalPlayerAurasTo(List<AuraInstanceState> destination, int targetEntityId = 0, List<AuraInstanceState>? targetDestination = null,
        HashSet<int>? enemies = null)
    {
        lock (_gate)
        {
            RefreshCore();
            var entityId = MetadataRegistry.LocalPlayerEntityId;
            var observedAtMilliseconds = GetSceneNowMilliseconds();
            if (targetDestination is null)
                Auras.CopyActiveAurasTo(entityId, observedAtMilliseconds, destination);
            else
                Auras.CopyLocalPlayerAurasTo(entityId, targetEntityId, observedAtMilliseconds, destination, targetDestination);
            var yours = MetadataRegistry.TryGetPcMetadata(entityId, out var self) ? self.Faction : Faction.Unknown;
            var yourSide = MetadataRegistry.LocalPlayerSide();
            if (enemies is not null)
            {
                enemies.Clear();
                if (targetDestination is not null && Boundary.CurrentMapId != SceneMapIdClassifier.AbyssOutland)
                    AddEnemies(targetDestination, yours, yourSide, enemies);
            }

            // A summon goes by its owner here too: yours or an ally's is an ally.
            var targetIsAlly = TryGetPlayerOf(targetEntityId, out var target) && IsOnYourSide(target, yours, yourSide);
            var targetIsNpc = Entities.IsKnownNpc(targetEntityId, MetadataRegistry) && !Entities.IsPlayersSummon(targetEntityId, MetadataRegistry);
            return new SceneLocalPlayerFrame(EncounterId, SceneStartObservationOrdinal, AppliedNextObservationOrdinal, entityId, observedAtMilliseconds, targetIsAlly,
                targetIsNpc);
        }
    }

    private void AddEnemies(List<AuraInstanceState> auras, Faction yours, int yourSide, HashSet<int> enemies)
    {
        foreach (var aura in auras)
        {
            if (TryGetPlayerOf(aura.OpenerEntityId, out var player) && !IsOnYourSide(player, yours, yourSide))
                enemies.Add(aura.OpenerEntityId);
        }
    }

    // A player, or a summon by its owner (as SceneSinkFactory's PlayerOf).
    private bool TryGetPlayerOf(int entityId, out PcMetadata player) =>
        MetadataRegistry.TryGetPcMetadata(entityId, out player) ||
        Entities.TryGet(entityId, out var entity) && entity.OwnerEntityId is int ownerId && MetadataRegistry.TryGetPcMetadata(ownerId, out player);

    // Your party and force go by their membership (in 45 saved histories 51 party members carried the other faction). In
    // PvP areas such as the Abyss the others go by the side their spawn carries once yours is known (yourSide,
    // RuntimeMetadataRegistry.LocalPlayerSide): both sides there were of one race in the recordings, faction told 0 of 595
    // enemies. Elsewhere, and until then, a player who fought you or them on this map is on the other side
    // (RuntimeMetadataRegistry.IsHostile; in battlefields, which send no side, the other side carries your faction), the
    // other players go by their faction; one whose faction, or yours, isn't known counts as yours. In the Abyss Outland it's
    // all against all.
    private bool IsOnYourSide(in PcMetadata player, Faction yours, int yourSide) =>
        Boundary.CurrentMapId != SceneMapIdClassifier.AbyssOutland &&
        (player.GroupRelation != PlayerGroupRelation.Unknown ||
        (player.Side != 0 && yourSide != 0
            ? player.Side == yourSide
            : !MetadataRegistry.IsHostile(player.EntityId) && (player.Faction == Faction.Unknown || yours == Faction.Unknown || player.Faction == yours)));

    internal BossFocusGroupState GetActiveBossFocusState()
    {
        lock (_gate)
        {
            RefreshCore();
            return _projection.Applier.BossFocus.GetGroupState(GetSceneNowMilliseconds(), BossFocusVisibilityTimeoutMilliseconds);
        }
    }

    public void SetBossFocusTracking(bool enabled)
    {
        lock (_gate)
        {
            RefreshCore();
            _projection.Applier.TrackBossFocus = enabled;
            _snapshotCache = null;
            _snapshotCacheValidUntilMilliseconds = -1;
        }
    }

    public void SetCombatantStatisticsScope(CombatantStatisticsScope scope)
    {
        lock (_gate)
        {
            RefreshCore();
            _projection.SetCombatantStatisticsScope(scope);
            _snapshotCache = null;
            _snapshotCacheValidUntilMilliseconds = -1;
        }
    }

    // A dummy pull under way keeps its length; the cut-off counts at once.
    public void SetTrainingDummyRules(TrainingDummyRules rules)
    {
        lock (_gate)
        {
            RefreshCore();
            _projection.SetTrainingDummyRules(rules);
        }
    }

    internal bool IsBossFocusActivitySource(int instanceId) =>
        _projection.Applier.IsBossFocusActivitySource(instanceId);

    public void ObserveBossCombatTrigger(int bossInstanceId, int activitySourceId, long observedAtMilliseconds)
    {
        lock (_gate)
        {
            RefreshCore();
            if (_projection.Applier.TrackBossFocus && _projection.Applier.IsBossFocusActivitySource(activitySourceId))
                _projection.Applier.BossFocus.ApplyCombatActivity(bossInstanceId, observedAtMilliseconds, observedAtMilliseconds);
            _snapshotCache = null;
            _snapshotCacheValidUntilMilliseconds = -1;
        }
    }

    private void RefreshCore() => RefreshCore(long.MaxValue, completeFlushes: true);

    private SceneArchivePayload CreateArchivePayloadCore(long endObservationOrdinalExclusive)
    {
        if (endObservationOrdinalExclusive == long.MaxValue)
        {
            RefreshCore();
        }
        else
        {
            if (endObservationOrdinalExclusive < _cursor.NextObservationOrdinal)
                throw new InvalidOperationException("Cannot create an archive capture before the applied journal cursor.");
            RefreshCore(endObservationOrdinalExclusive, completeFlushes: true);
            // A boss scene's cut at its boss's death, mostly within the batch of the 0 HP update: the rest of the batch
            // never reaches the frozen scene, so it's settled here, the boss's kill (KillTracker) with it.
            _projection.CompleteFlush();
        }

        var snapshot = CreateSnapshotCore();
        return SceneArchivePayload.CreateLocked(
            snapshot,
            SceneStarted,
            _projection.Entities,
            _projection.Boundary,
            _projection.MetadataRegistry,
            _projection.Applier.BossFocus,
            _projection.Applier.EntityVitals,
            _projection.Combat,
            _projection.Applier.Mechanics,
            _projection.Applier.Resources,
            CreateAdapter(),
            CreateTimelineSegment(isLiveGrowing: false, endObservationOrdinalExclusive),
            _projection.Applier.BossFights.CreateSnapshots(GetSceneNowMilliseconds()),
            UhsCounted);
    }

    private bool HasPendingProjectionChangesCore()
    {
        if (_cursor.NextObservationOrdinal < journal.NextObservationOrdinal)
            return true;

        var completedFlushId = Math.Min(journal.LastCompletedFlushId, _lastAppliedFlushId);
        if (completedFlushId > _appliedFlushId || _snapshotCache is null)
            return true;

        if (GetSceneNowMilliseconds() > _snapshotCacheValidUntilMilliseconds)
            return true;

        // The running time's next second counts too: the meter's poll picks it up, a refresh a second at most.
        return _snapshotCacheKey != SnapshotCacheKey.From(EncounterId, _projection.Entities, _projection.Applier.EntityVitals, _projection.Boundary, _projection.Combat, _projection.Applier.Mechanics, _projection.Applier.Resources, _projection.Applier.BossFocus, _projection.RunningEnd(Kind, GetRunningLeadMilliseconds()), _projection.MetadataRegistry, UhsVersion);
    }

    private (long, long, long) UhsVersion => _projection.Presence.VersionWith(_projection.Applier.SameCharacters);

    // Under the gate, from the state the snapshot and the boss fights read.
    private IReadOnlyDictionary<int, UhsCount> UhsCounted => _projection.Presence.Counted(_projection.Applier.SameCharacters);

    private void RefreshCore(long stopBeforeObservationOrdinal, bool completeFlushes)
    {
        var latestObserved = _projection.LatestObservedAtMilliseconds;
        while (true)
        {
            var availableEndObservationOrdinal = Math.Min(stopBeforeObservationOrdinal, journal.NextObservationOrdinal);
            if (_cursor.NextObservationOrdinal >= availableEndObservationOrdinal)
                break;

            var result = journal.ReadEntries(_cursor, stopBeforeObservationOrdinal, 256, _applyEntriesReader ??= ApplyEntries);
            if (result.Count == 0)
                break;

            _cursor = result.Cursor;
        }

        // Entries apply when a frame or the meter's poll next reads the scene, soon after they come.
        if (_projection.LatestObservedAtMilliseconds > latestObserved)
            _latestEntryAppliedTimestamp = _timeProvider.GetTimestamp();

        if (!completeFlushes)
            return;

        var completedFlushId = Math.Min(journal.LastCompletedFlushId, _lastAppliedFlushId);
        if (completedFlushId > _appliedFlushId)
        {
            _projection.CompleteFlush();
            _appliedFlushId = completedFlushId;
        }
    }

    private void ApplyEntries(JournalEntryBatch entries)
    {
        for (var i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            _projection.ApplyEntry(entry);
            AppliedObservationOrdinal++;
            _lastAppliedFlushId = Math.Max(_lastAppliedFlushId, entry.Stamp.FlushId);
        }
    }

    private SceneReadModelFrame CreateFrameWithMarkers(int detailCombatantId, bool forceDetailRefresh, ICombatDetailEventWriter? detailWriter) => CreateFrameCore(detailCombatantId, forceDetailRefresh, detailWriter);

    private SceneReadModelFrame CreateFrameCore(int detailCombatantId, bool forceDetailRefresh, ICombatDetailEventWriter? detailWriter)
    {
        var snapshot = CreateSnapshotCore();
        SceneCombatSnapshotAdapter? adapter = null;
        var bossDamageContributions = snapshot.BossFocuses.Count == 0 ? [] : CreateBossDamageContributions(adapter = CreateAdapter(), snapshot);
        CombatDetailDelta? detail = null;
        CombatDetailUpdateResult detailUpdate = default;
        if (detailCombatantId > 0)
        {
            adapter ??= CreateAdapter();
            if (detailWriter is not null)
            {
                detailUpdate = CreateDetailUpdateCore(adapter, snapshot, detailCombatantId, forceDetailRefresh, detailWriter);
            }
            else
            {
                detail = CreateDetailDeltaCore(adapter, snapshot, detailCombatantId, forceDetailRefresh);
            }
        }

        return new SceneReadModelFrame
        {
            Snapshot = snapshot,
            MetadataRegistry = MetadataRegistry,
            ReadModelRevision = snapshot.ReadModelRevision,
            DetailCombatantId = detailCombatantId,
            Detail = detail,
            DetailUpdate = detailUpdate,
            BossFocuses = snapshot.BossFocuses,
            BossDamageContributions = bossDamageContributions,
            BossFights = _projection.Applier.BossFights.CreateSnapshots(GetSceneNowMilliseconds()),
            SamePlayers = (adapter ?? CreateAdapter()).SamePlayers,
            UhsCounted = UhsCounted
        };
    }

    private SceneCombatSnapshot CreateSnapshotCore()
    {
        var now = GetSceneNowMilliseconds();
        var runningEnd = _projection.RunningEnd(Kind, GetRunningLeadMilliseconds());
        var key = SnapshotCacheKey.From(EncounterId, _projection.Entities, _projection.Applier.EntityVitals, _projection.Boundary, _projection.Combat, _projection.Applier.Mechanics, _projection.Applier.Resources, _projection.Applier.BossFocus, runningEnd, _projection.MetadataRegistry, UhsVersion);
        if (_snapshotCache is not null && _snapshotCacheKey == key && now <= _snapshotCacheValidUntilMilliseconds)
        {
            _projectionCacheStats = _projectionCacheStats.WithHit();
            return _snapshotCache;
        }

        var adapter = CreateAdapter();
        _snapshotBuilder.Reset(
            EncounterId,
            Kind,
            _projection.Combat.Combatants.Count + _projection.Applier.Mechanics.Combatants.Count + (_projection.Applier.Resources.Pairs.Count * 2),
            0);
        adapter.BuildSnapshot(_snapshotBuilder, runningEnd);
        ApplyBossFocusSnapshots(_snapshotBuilder, now);
        ApplyBossNpcCodes(_snapshotBuilder);
        var snapshot = _snapshotBuilder.ToSnapshot(adapter.ReadModelRevision);
        _snapshotCacheKey = SnapshotCacheKey.From(EncounterId, _projection.Entities, _projection.Applier.EntityVitals, _projection.Boundary, _projection.Combat, _projection.Applier.Mechanics, _projection.Applier.Resources, _projection.Applier.BossFocus, runningEnd, _projection.MetadataRegistry, UhsVersion);
        _snapshotCache = snapshot;
        _snapshotCacheValidUntilMilliseconds = GetSnapshotCacheValidUntilMilliseconds(snapshot);
        _projectionCacheStats = _projectionCacheStats.WithMiss();
        return snapshot;
    }

    private SceneCombatSnapshotAdapter CreateAdapter() => _projection.Adapter;

    private SceneJournalSegment CreateTimelineSegment(bool isLiveGrowing, long? endObservationOrdinalExclusive = null)
    {
        var end = Math.Clamp(endObservationOrdinalExclusive ?? AppliedNextObservationOrdinal, SceneStartObservationOrdinal, AppliedNextObservationOrdinal);
        // An archive (history, a frozen boss scene) takes its entries along: the live journal lets go of them once the
        // next scene starts, and they go when the archive does.
        var source = isLiveGrowing ? journal : journal.CopyRange(SceneStartObservationOrdinal, end);
        return new SceneJournalSegment(source, SceneStartObservationOrdinal, end, isLiveGrowing);
    }

    private BossDamageContribution[] CreateBossDamageContributions(SceneCombatSnapshotAdapter adapter, SceneCombatSnapshot snapshot)
    {
        if (snapshot.BossFocuses.Count == 0 || snapshot.Combatants.Count == 0)
            return [];

        _bossDamageContributionScratch.Clear();
        _bossDamageContributionBuffer.Clear();
        foreach (var pair in _projection.Combat.Pairs.Values)
        {
            if (pair.TotalDamage <= 0 || !IsBossFocus(snapshot, pair.TargetId))
                continue;

            var sourceId = adapter.ResolveDetailCombatantId(pair.SourceId);
            if (sourceId <= 0 || !snapshot.Combatants.TryGetValue(sourceId, out var sourceMetrics) || !sourceMetrics.IsVisiblePlayerCombatant)
                continue;

            var key = new BossDamageContributionKey(pair.TargetId, sourceId);
            ref var contribution = ref CollectionsMarshal.GetValueRefOrAddDefault(_bossDamageContributionScratch, key, out _);
            contribution.DamageAmount += pair.TotalDamage;
            contribution.LastObservedAtMilliseconds = Math.Max(contribution.LastObservedAtMilliseconds, pair.LastObserved);
        }

        if (_bossDamageContributionScratch.Count == 0)
            return [];

        foreach (var (key, contribution) in _bossDamageContributionScratch)
            _bossDamageContributionBuffer.Add(new BossDamageContribution(key.BossId, key.SourceCombatantId, contribution.DamageAmount, contribution.LastObservedAtMilliseconds));
        _bossDamageContributionBuffer.Sort(static (left, right) =>
        {
            var cmp = left.BossId.CompareTo(right.BossId);
            return cmp != 0 ? cmp : right.DamageAmount.CompareTo(left.DamageAmount);
        });
        return [.. _bossDamageContributionBuffer];
    }

    private static bool IsBossFocus(SceneCombatSnapshot snapshot, int instanceId)
    {
        var bosses = snapshot.BossFocuses;
        for (var i = 0; i < bosses.Count; i++)
        {
            if (bosses[i].InstanceId == instanceId)
                return true;
        }

        return false;
    }

    private CombatDetailDelta CreateDetailDeltaCore(SceneCombatSnapshotAdapter adapter, SceneCombatSnapshot snapshot, int combatantId, bool forceRefresh)
    {
        var subscription = GetDetailSubscription(combatantId);
        if (forceRefresh || !_lastDetailDeltas.ContainsKey(combatantId))
        {
            var cold = subscription.CreateSnapshotDelta(adapter, snapshot);
            _lastDetailDeltas[combatantId] = cold;
            return cold;
        }

        if (subscription.Poll(adapter, snapshot) is { } delta)
        {
            _lastDetailDeltas[combatantId] = delta;
            return delta;
        }

        return _lastDetailDeltas[combatantId];
    }

    private CombatDetailUpdateResult CreateDetailUpdateCore(SceneCombatSnapshotAdapter adapter, SceneCombatSnapshot snapshot, int combatantId, bool forceRefresh, ICombatDetailEventWriter writer)
    {
        var subscription = GetDetailSubscription(combatantId);
        return subscription.Update(adapter, snapshot, forceRefresh, writer);
    }

    private long GetSceneNowMilliseconds() =>
        Math.Max(0, (_timeProvider.GetUtcNow() - SceneStarted).Ticks / TimeSpan.TicksPerMillisecond);

    // By the monotonic clock: never set against the entries' capture clock, and a time sync stepping the wall clock while
    // no entries come doesn't show.
    private long GetRunningLeadMilliseconds() =>
        _latestEntryAppliedTimestamp is long appliedAt ? _timeProvider.GetElapsedTime(appliedAt).Ticks / TimeSpan.TicksPerMillisecond : 0;

    private static long GetSnapshotCacheValidUntilMilliseconds(SceneCombatSnapshot snapshot)
    {
        var validUntil = long.MaxValue;
        for (var i = 0; i < snapshot.BossFocuses.Count; i++)
        {
            var observedAt = snapshot.BossFocuses[i].LastObservedAtMilliseconds;
            var expiresAt = observedAt > long.MaxValue - BossFocusVisibilityTimeoutMilliseconds
                ? long.MaxValue
                : observedAt + BossFocusVisibilityTimeoutMilliseconds;
            validUntil = Math.Min(validUntil, expiresAt);
        }

        return validUntil;
    }

    private void ApplyBossFocusSnapshots(SceneCombatSnapshotBuilder builder, long now)
    {
        var bosses = _projection.Applier.BossFocus.GetObservedBosses(now, BossFocusVisibilityTimeoutMilliseconds);
        for (var i = 0; i < bosses.Count; i++)
        {
            var boss = bosses[i];
            _projection.Applier.BossFocus.TryGetStaggerGauge(boss.InstanceId, out var stagger);
            builder.AddBossFocus(new SceneBossFocusSnapshot
            {
                InstanceId = boss.InstanceId,
                Kind = ResolveBossFocusKind(boss.InstanceId),
                Hp = boss.Hp,
                MaxHp = boss.MaxHp,
                CumulativeLostHp = boss.CumulativeLostHp,
                LastObservedAtMilliseconds = boss.LastObservedAtMilliseconds,
                HasHp = boss.HasHp,
                HasMaxHp = boss.HasMaxHp,
                StaggerCurrent = stagger.Current,
                StaggerMax = stagger.Max
            });
        }
    }

    private NpcKind ResolveBossFocusKind(int instanceId) =>
        _projection.Entities.TryGet(instanceId, out var entity) ? entity.Kind : NpcKind.Unknown;

    private void ApplyBossNpcCodes(SceneCombatSnapshotBuilder builder)
    {
        var bosses = _projection.Applier.BossFocus.GetEncounterBosses();
        for (var i = 0; i < bosses.Count; i++)
        {
            var instanceId = bosses[i].InstanceId;
            if (_projection.Entities.TryGet(instanceId, out var entity) && entity.NpcCode is int npcCode)
            {
                builder.AddBossNpcCode(npcCode);
                continue;
            }

            if (_projection.MetadataRegistry.TryGetNpcCode(instanceId, out var metadataNpcCode))
                builder.AddBossNpcCode(metadataNpcCode);
        }
    }

    private CombatDetailSubscription GetDetailSubscription(int combatantId)
    {
        if (!_detailSubscriptions.TryGetValue(combatantId, out var subscription))
        {
            subscription = new CombatDetailSubscription(_projection.Combat, _projection.Applier.Mechanics, _projection.Applier.Resources, combatantId);
            _detailSubscriptions[combatantId] = subscription;
        }

        return subscription;
    }

    public void ResetCombat(Guid encounterId, long startOrdinal) => ResetCombat(encounterId, startOrdinal, DateTimeOffset.Now);

    public void ResetCombat(Guid encounterId, long startOrdinal, DateTimeOffset sceneStarted)
        => ResetCombat(encounterId, startOrdinal, sceneStarted, SceneKind.Standard, trackBossFocus: true);

    public void ResetCombat(Guid encounterId, long startOrdinal, DateTimeOffset sceneStarted, SceneKind kind, bool trackBossFocus)
    {
        lock (_gate)
        {
            RefreshCore(startOrdinal, completeFlushes: false);
            EncounterId = encounterId;
            Kind = kind;
            SceneStarted = sceneStarted;
            SceneStartObservationOrdinal = startOrdinal;
            _projection.Combat.Clear();
            _projection.Reset(encounterId, trackBossFocus);
            _latestEntryAppliedTimestamp = null;
            _detailSubscriptions.Clear();
            _lastDetailDeltas.Clear();
            _cursor = journal.CreateCursor(startOrdinal);
            AppliedObservationOrdinal = 0;
            _appliedFlushId = journal.LastCompletedFlushId;
            _lastAppliedFlushId = _appliedFlushId;
            _snapshotCache = null;
            _snapshotCacheKey = default;
            _snapshotCacheValidUntilMilliseconds = -1;
        }
    }

    private struct BossDamageContributionAccumulator
    {
        public long DamageAmount;
        public long LastObservedAtMilliseconds;
    }
}

public readonly record struct BossDamageContribution(int BossId, int SourceCombatantId, long DamageAmount, long LastObservedAtMilliseconds);

internal readonly record struct BossDamageContributionKey(int BossId, int SourceCombatantId);

// PlayersRevision: one character's ids count as one (SameCharacterIds), so a name or server that comes makes a new snapshot.
// UhsVersion: who counts when (GroupPresence.VersionWith), which a leave or a member's place changes without anything else.
internal readonly record struct SnapshotCacheKey(Guid EncounterId, long CombatRevision, long MechanicRevision, long ResourceRevision, long EntityIdentityRevision, long EntityVolatileStateRevision, long EntityVitalRevision, long BoundaryRevision, long SceneTransitionRevision, long BossFocusRevision, long SkillMapRevision, long RunningEnd, long PlayersRevision,
    (long, long, long) UhsVersion)
{
    public static SnapshotCacheKey From(Guid encounterId, EntityStore entities, EntityVitalStore entityVitals, SceneBoundaryStore boundary, CombatStore combat, MechanicStore mechanics, ResourceStore resources, BossFocusStore bossFocus, long runningEnd, RuntimeMetadataRegistry players,
        (long, long, long) uhsVersion) =>
        new(encounterId, combat.Revision, mechanics.Revision, resources.Revision, entities.IdentityRevision, entities.VolatileStateRevision, entityVitals.Revision, boundary.Revision, boundary.SceneTransitionRevision, bossFocus.Revision, CombatResourceRegistry.SkillMapRevision, runningEnd, players.Revision,
            uhsVersion);
}

public readonly record struct ProjectionCacheStats(long SnapshotBuilds, long SnapshotCacheHits)
{
    public ProjectionCacheStats WithMiss() => new(SnapshotBuilds + 1, SnapshotCacheHits);
    public ProjectionCacheStats WithHit() => new(SnapshotBuilds, SnapshotCacheHits + 1);
}

public readonly record struct SceneReadModelFrame
{
    public SceneReadModelFrame()
    {
        Snapshot = SceneCombatSnapshot.Empty;
        MetadataRegistry = null;
        ReadModelRevision = 0;
        DetailCombatantId = 0;
        Detail = null;
        DetailUpdate = default;
        BossFocuses = default;
        BossDamageContributions = [];
        BossFights = [];
        SamePlayers = new Dictionary<int, int>();
        UhsCounted = new Dictionary<int, UhsCount>();
    }

    public SceneCombatSnapshot Snapshot { get; init; }
    public RuntimeMetadataRegistry? MetadataRegistry { get; init; }
    public long ReadModelRevision { get; init; }
    public int DetailCombatantId { get; init; }
    public CombatDetailDelta? Detail { get; init; }
    public CombatDetailUpdateResult DetailUpdate { get; init; }
    public SnapshotList<SceneBossFocusSnapshot> BossFocuses { get; init; }
    public IReadOnlyList<BossDamageContribution> BossDamageContributions { get; init; }
    // The scene's pulls somebody hit the boss in, by that first hit; it only grows at its end (BossFightTracker).
    public IReadOnlyList<SceneBossFight> BossFights { get; init; }
    // One character's other ids and the row each counts under (SameCharacterIds), for the meter's Time alive and the MVP
    // frame; never changed after.
    public IReadOnlyDictionary<int, int> SamePlayers { get; init; }
    // Every id whose missing HP counts at some time in the scene, and when (GroupPresence: you and your group's members),
    // for the fight graphs, best runs and whom the healer values add up (MainViewModel.InHealerGroup); never changed after.
    public IReadOnlyDictionary<int, UhsCount> UhsCounted { get; init; }
}
