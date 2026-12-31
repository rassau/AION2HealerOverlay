using Cloris.Aion2Flow.SceneRuntime.Archive;
using Cloris.Aion2Flow.SceneRuntime.Combat;
using Cloris.Aion2Flow.SceneRuntime.Identity;
using Cloris.Aion2Flow.SceneRuntime.Journal;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.SceneRuntime.Observation;
using Cloris.Aion2Flow.SceneRuntime.Playback;
using Cloris.Aion2Flow.SceneRuntime.Projection;
using Cloris.Aion2Flow.SceneRuntime.Runtime;
using Cloris.Aion2Flow.SceneRuntime.Stores;

namespace Cloris.Aion2Flow.SceneRuntime;

public static class SceneSinkFactory
{
    public static Func<IRuntimeObservationSink> CreateForLive(SceneLiveReadModel scene) =>
        scene.CreateSink;

    public static ReplaySinkHolder CreateForReplay()
    {
        var scene = new SceneLiveReadModel(
            DateTimeOffset.UnixEpoch,
            ReplaySinkTimeProvider.Instance);
        return new ReplaySinkHolder(scene.CreateSink(), scene);
    }

    private sealed class ReplaySinkTimeProvider : TimeProvider
    {
        public static ReplaySinkTimeProvider Instance { get; } = new();

        public override DateTimeOffset GetUtcNow() => DateTimeOffset.UnixEpoch;

        // Its timestamp stands still too: the running time doesn't go on by the real time between reads.
        public override long GetTimestamp() => 0;
    }
}

public sealed class SceneLiveReadModel : ILiveSceneCollectionPolicy
{
    private const int LiveJournalInitialCapacity = 4_096;
    private const int LiveCombatEventInitialCapacity = 4_096;
    private const int LiveCombatantInitialCapacity = 128;
    private const int LivePairInitialCapacity = 512;
    private const int GroupFrameCatchUpEntries = 200_000;
    // How long a frozen boss scene still takes the kill message and the credit (ShouldAppendKill), as BossFightTracker's
    // late hits.
    private const long FrozenKillMilliseconds = 1_000;
    private readonly Lock _gate = new();
    // Journal times count from the start of their scene session.
    private readonly Dictionary<Guid, long> _sessionStartedMilliseconds = [];
    // The journal's next entry when this last left an effect out (Boss battles only, while no pull records): a debuff from before
    // it may have ended since, for what the group frame learns from the heals (DebuffRemoval).
    private long _missedBefore;
    private readonly List<int> _groupFrameMemberIds = [];
    private GroupFrameTracker? _groupFrame;
    private Func<int, int>? _groupFramePlayerOf;
    private Func<int, bool>? _groupFrameIsHostile;
    private Func<int, bool>? _groupFrameIsBoss;
    private Func<int, bool>? _groupFramePlacedHere;
    private readonly HashSet<int> _groupFrameBossTargets = [];
    private JournalCursor _groupFrameCursor;
    private JournalEntriesReader? _feedGroupFrame;
    private long _groupFrameNowMilliseconds;
    private readonly Queue<SceneArchivePayload> _pendingArchives = [];
    private readonly Queue<SceneArchivePayload?> _pendingMapTransitions = [];
    private readonly HashSet<int> _seededBossSceneRuntimeStates = [];
    // The players' HP each boss scene started with (SeedPlayersHp), [From, To) in the journal, oldest first: the group frame
    // passes them over (it took those readings as they came, or none while the scene waited, and a party status one would
    // make someone who left the party a member again).
    private readonly Queue<(long From, long To)> _seededPlayersHp = [];
    private readonly MapRuntimeObservationContext _mapRuntime = new();
    private readonly TimeProvider _timeProvider;
    private readonly ICombatOccurrenceObserver? _combatOccurrenceObserver;
    private readonly IAuraLifecycleObserver? _auraLifecycleObserver;
    private SceneReadModelOwner _owner;
    private long _nextFlushId;
    private SceneKind _kind;
    private CombatantStatisticsScope _combatantStatisticsScope = CombatantStatisticsScope.All;
    private TrainingDummyRules _trainingDummyRules = TrainingDummyRules.Default;
    private (int OriginServerId, string Nickname)? _rememberedLocalPlayer;
    private BossSceneState _bossState;
    private bool _hydrateBossSceneRuntimeStateOnCombat;
    private long _frozenEndObservationOrdinalExclusive = -1;
    // The scene's time it froze at (its latest entry then: the boss's 0 HP update).
    private long _frozenAtMilliseconds;
    private SceneArchivePayload? _frozenArchive;
    private BossResumeIdentity[]? _frozenBossIdentities;
    // Frozen because nobody fought its boss for 10 s (BossFocusGroupState.Empty), not because it died: the pull is paused and
    // journals on as while recording, so a resume (ResumeFrozenBoss) carries on with every hit, heal, HP update and death of
    // the pause (the user's wish, 10 Dec 2026: UHS ran on the HP from before it, +10 % in one of 70 pulls). One that isn't
    // taken up again keeps its history entry as cut at the freeze, and the next pull's reset trims the pause's entries. It
    // journals only while it can be taken up again (Pausing).
    // ponytail: a pause whose boss stays alive below full HP journals with no cap until the next pull or map: +0.5 % entries
    // for 36 pauses (2,408 s, the longest 401 s) in 22 recordings. Stop it at BossFightTracker's 5 min abandon if memory ever
    // shows.
    private bool _paused;
    // The pause can't be taken up again any more (Pausing): a plain freeze, its history entry still the cut at the freeze.
    private bool _pauseEnded;
    private LiveScenePlaybackState? _playbackState;
    private int _playbackSourceCount;

    public Guid SessionId { get; private set; }
    public DateTimeOffset SessionStarted { get; private set; }
    public ObservedEventJournal Journal { get; }
    // Replays keep every scene of the recording in the journal. Live, it holds only the current scene: archives take
    // theirs along, so the overlay's memory doesn't grow with play time.
    public bool KeepsWholeJournal { get; init; }
    public SceneRuntimeClock Clock { get; }
    public RuntimeMetadataRegistry MetadataRegistry => Volatile.Read(ref _owner).MetadataRegistry;
    public SceneReadModelOwner Owner => Volatile.Read(ref _owner);
    public SceneKind Kind
    {
        get
        {
            lock (_gate)
                return _kind;
        }
    }
    public BossSceneState BossState
    {
        get
        {
            lock (_gate)
                return _bossState;
        }
    }
    // Whether HP is journaled now, as ShouldAppendEntityVitalObservation goes: always with All fights; with Boss battles only
    // while a pull records or its pause can still be taken up again, not while the scene waits for a pull nor once it froze.
    // The map reads your party's HP only then (MapViewModel): the group frame keeps the last pull's until the next one.
    // ponytail: a pause counts until the capture finds it over at its next observation (Pausing, not called here as it ends
    // the pause for good), so this can say yes a moment too long.
    public bool RecordsHp
    {
        get
        {
            lock (_gate)
                return _kind == SceneKind.Standard || _bossState == BossSceneState.Recording || _paused && !_pauseEnded;
        }
    }
    public CombatantStatisticsScope CombatantStatisticsScope
    {
        get
        {
            lock (_gate)
                return _combatantStatisticsScope;
        }
    }
    public bool HasPendingProjectionChanges
    {
        get
        {
            lock (_gate)
                return _pendingArchives.Count > 0 ||
                       _pendingMapTransitions.Count > 0 ||
                       _owner.HasPendingProjectionChanges;
        }
    }

    public void SetCombatantStatisticsScope(CombatantStatisticsScope scope)
    {
        lock (_gate)
        {
            if (_combatantStatisticsScope == scope)
                return;

            _combatantStatisticsScope = scope;
            _owner.SetCombatantStatisticsScope(scope);
        }
    }

    // The settings' training dummy pulls, for this scene and the ones after it.
    public void SetTrainingDummyRules(TrainingDummyRules rules)
    {
        lock (_gate)
        {
            if (_trainingDummyRules == rules)
                return;

            _trainingDummyRules = rules;
            _owner.SetTrainingDummyRules(rules);
        }
    }

    // The player's character as remembered from an earlier session (see RuntimeMetadataRegistry.RememberLocalPlayerIdentity);
    // every scene started without the one before it learns it too.
    public void RememberLocalPlayer(int originServerId, string nickname)
    {
        lock (_gate)
        {
            _rememberedLocalPlayer = (originServerId, nickname);
            _owner.MetadataRegistry.RememberLocalPlayerIdentity(originServerId, nickname);
        }
    }

    public SceneLiveReadModel() : this(DateTimeOffset.Now)
    {
    }

    public SceneLiveReadModel(DateTimeOffset sessionStarted) : this(sessionStarted, TimeProvider.System)
    {
    }

    public SceneLiveReadModel(DateTimeOffset sessionStarted, TimeProvider timeProvider)
        : this(sessionStarted, timeProvider, null, null)
    {
    }

    public SceneLiveReadModel(
        DateTimeOffset sessionStarted,
        TimeProvider timeProvider,
        ICombatOccurrenceObserver? combatOccurrenceObserver,
        IAuraLifecycleObserver? auraLifecycleObserver)
    {
        _timeProvider = timeProvider;
        _combatOccurrenceObserver = combatOccurrenceObserver;
        _auraLifecycleObserver = auraLifecycleObserver;
        SessionId = Guid.NewGuid();
        SessionStarted = sessionStarted;
        RememberSessionStart();
        Clock = new SceneRuntimeClock(sessionStarted.ToUnixTimeMilliseconds());
        Journal = new ObservedEventJournal(LiveJournalInitialCapacity);
        _owner = CreateOwner(SessionId, sessionStarted, Journal.FirstObservationOrdinal);
        _kind = SceneKind.Standard;
        _bossState = BossSceneState.Waiting;
    }

    public void Reset()
    {
        lock (_gate)
        {
            ResetCore();
        }
    }

    public void Reset(Action reset)
    {
        lock (_gate)
        {
            reset();
            ResetCore();
        }
    }

    public void Reset(Func<DateTimeOffset> resolveSessionStarted)
    {
        lock (_gate)
        {
            ResetCore(resolveSessionStarted());
        }
    }

    public SceneArchivePayload ArchiveAndReset(Func<DateTimeOffset> resolveSessionStarted)
    {
        ArgumentNullException.ThrowIfNull(resolveSessionStarted);

        lock (_gate)
        {
            var archive = CreateArchivePayloadCore();
            ResetCore(
                resolveSessionStarted(),
                _kind,
                Clock.NextObservationOrdinal,
                archive);
            return archive;
        }
    }

    public long NextFlushId() => Interlocked.Increment(ref _nextFlushId);

    public IRuntimeObservationSink Synchronize(IRuntimeObservationSink sink) => new SynchronizedRuntimeObservationSink(sink, _gate);

    internal IRuntimeObservationSink CreateSink()
    {
        var journaling = new JournalingRuntimeObservationSink(
            Journal,
            Clock,
            () => SessionId,
            NextFlushId,
            this,
            _mapRuntime);
        return Synchronize(journaling);
    }

    public SceneReadModelFrame CreateFrame(int detailCombatantId = 0, bool forceDetailRefresh = false)
    {
        lock (_gate)
        {
            var frame = Owner.CreateFrame(detailCombatantId, forceDetailRefresh);
            RefreshBossStateCore();
            return frame;
        }
    }

    public SceneReadModelFrame CreateFrame(int detailCombatantId, ICombatDetailEventWriter detailWriter, bool forceDetailRefresh = false)
    {
        lock (_gate)
        {
            var frame = Owner.CreateFrame(detailCombatantId, detailWriter, forceDetailRefresh);
            RefreshBossStateCore();
            return frame;
        }
    }

    public CombatDetailDelta CreateDetailDeltaWithin(SceneCombatSnapshot snapshot, int combatantId, long fromMilliseconds, long toMilliseconds)
    {
        lock (_gate)
            return Owner.CreateDetailDeltaWithin(snapshot, combatantId, fromMilliseconds, toMilliseconds);
    }

    public void WriteDetailEventsWithin(SceneCombatSnapshot snapshot, int combatantId, ICombatDetailEventWriter writer, long fromMilliseconds, long toMilliseconds)
    {
        lock (_gate)
            Owner.WriteDetailEventsWithin(snapshot, combatantId, writer, fromMilliseconds, toMilliseconds);
    }

    // Each player's metric events from one moment to another (the fight graphs, best runs), all read in one pass; none for
    // anyone else.
    public Func<int, IReadOnlyList<CombatMetricDetailEvent>> CreateMetricEventsWithin(SceneCombatSnapshot snapshot, IReadOnlyCollection<int> players, long fromMilliseconds, long toMilliseconds)
    {
        if (players.Count == 0)
            return static _ => [];

        Dictionary<int, List<CombatMetricDetailEvent>> events;
        lock (_gate)
            events = Owner.CreateMetricEventsWithin(snapshot, players, fromMilliseconds, toMilliseconds);
        return id => events.TryGetValue(id, out var list) ? list : [];
    }

    // The same for a fight still going (the fight graphs' refresh), read on from where the last read of it stood.
    internal FightEvents CreateFightEvents(SceneCombatSnapshot snapshot, IReadOnlyCollection<int> players, long fromMilliseconds, long toMilliseconds, FightEventsCheckpoint? since)
    {
        if (players.Count == 0)
            return new FightEvents(static _ => []);

        lock (_gate)
            return Owner.CreateFightEvents(snapshot, players, fromMilliseconds, toMilliseconds, since);
    }

    // The skill monitor's frame: your auras, and with targetDestination everyone's on targetEntityId (none for 0) with
    // whether it's an ally (SceneLocalPlayerFrame.TargetIsAlly), and in enemies who of their openers is on the other side,
    // read at one time.
    public SceneLocalPlayerFrame CopyLocalPlayerAurasTo(List<AuraInstanceState> destination, int targetEntityId = 0, List<AuraInstanceState>? targetDestination = null,
        HashSet<int>? enemies = null)
    {
        ArgumentNullException.ThrowIfNull(destination);

        lock (_gate)
        {
            var frame = _owner.CopyLocalPlayerAurasTo(destination, targetEntityId, targetDestination, enemies);
            RefreshBossStateCore();
            return frame;
        }
    }

    // Which debuffs a heal can take off, learned while the group frame's tracker is fed (CopyGroupFrameTo).
    public DebuffRemoval DebuffRemoval { get; } = new();

    // The group frame: you, then your party, with their HP and the debuffs and your own auras on them. Returns the
    // time they were read at (Unix ms).
    public long CopyGroupFrameTo(List<GroupFrameMember> members, List<GroupFrameAura> auras, List<GroupFrameShield>? shields = null)
    {
        ArgumentNullException.ThrowIfNull(members);
        ArgumentNullException.ThrowIfNull(auras);

        lock (_gate)
        {
            var owner = _owner;
            owner.Refresh();
            _groupFrameNowMilliseconds = _timeProvider.GetUtcNow().ToUnixTimeMilliseconds();
            if (_groupFrame is null)
            {
                _groupFrame = new GroupFrameTracker(DebuffRemoval);
                _groupFrameCursor = Journal.CreateCursor(owner.SceneStartObservationOrdinal);
            }

            // Opened again after a long while: only the recent past matters.
            var catchUpStart = Journal.NextObservationOrdinal - GroupFrameCatchUpEntries;
            if (_groupFrameCursor.NextObservationOrdinal < catchUpStart)
                _groupFrameCursor = Journal.CreateCursor(catchUpStart);
            while (true)
            {
                var result = Journal.ReadEntries(_groupFrameCursor, 2_048, _feedGroupFrame ??= FeedGroupFrame);
                if (result.Count == 0)
                    break;

                _groupFrameCursor = result.Cursor;
            }

            var registry = owner.MetadataRegistry;
            var localPlayerEntityId = registry.LocalPlayerEntityId;
            // The places are the map's (a map start swaps the owner), so the owner is read at each call.
            _groupFrame.CopyMemberIdsTo(localPlayerEntityId, _groupFrameNowMilliseconds, _groupFrameMemberIds, _groupFramePlacedHere ??= entityId => _owner.IsPlacedHere(entityId));
            _groupFrame.CopyAurasTo(localPlayerEntityId, _groupFrameMemberIds, _groupFrameNowMilliseconds, _groupFramePlayerOf ??= entityId => PlayerOf(_owner, entityId),
                _groupFrameIsHostile ??= playerId => _owner.MetadataRegistry.IsHostile(playerId), auras);
            if (shields is not null)
                _groupFrame.CopyShieldsTo(shields);
            _groupFrame.CopyBossTargetsTo(_groupFrameNowMilliseconds, _groupFrameIsBoss ??= entityId => IsBoss(_owner, entityId), _groupFrameBossTargets);
            members.Clear();
            foreach (var entityId in _groupFrameMemberIds)
            {
                registry.TryGetPcMetadata(entityId, out var metadata);
                _groupFrame.GetHp(entityId, out var currentHp, out var maxHp);
                // Their class as the meter has it: from their spawn or their skills (the entity store), else the registry's.
                // ponytail: yours only after your first skill on each map (your own character's packet sends no class); the
                // settings' LocalPlayerClass would show it sooner but stays the last character's after a switch.
                var characterClass = (owner.Entities.TryGet(entityId, out var entity) ? entity.CharacterClass : null) ?? metadata.CharacterClass;
                members.Add(new GroupFrameMember(entityId, metadata.Nickname ?? string.Empty, entityId == localPlayerEntityId, currentHp, maxHp, _groupFrame.GetShield(entityId), _groupFrameBossTargets.Contains(entityId), owner.CountBossFightDeaths(entityId), metadata.OriginServerId ?? 0,
                    characterClass));
            }

            return _groupFrameNowMilliseconds;
        }
    }

    // The PvP death recap frame: the player's latest death in this scene owner (null: none), counting the damage of the last
    // windowSeconds before it (0: since the HP was last full), and their HP (null: unknown), so the frame can tell a respawn
    // the recap's tracker didn't see (a new scene owner after a map change). Times in Unix ms.
    public DeathRecap? ReadLatestDeathRecap(int windowSeconds, out long? localPlayerHp)
    {
        lock (_gate)
            return _owner.ReadLatestDeathRecap(windowSeconds, out localPlayerHp);
    }

    // The Players in sight frame: the players of these ids (the capture's, PlayerPositions.CopyInSight's) as
    // SceneReadModelOwner.CopySightPlayersTo has them, with the damage on you in the recap's window ending now; false while
    // you're dead.
    public bool CopySightPlayersTo(IReadOnlyList<int> entityIds, int windowSeconds, List<SightPlayer> into, out long totalDamage)
    {
        lock (_gate)
            return _owner.CopySightPlayersTo(entityIds, windowSeconds, into, out totalDamage);
    }

    private void FeedGroupFrame(JournalEntryBatch entries)
    {
        for (var i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            if (IsSeededPlayerHp(entry.Stamp.ObservationOrdinal))
                continue;

            var atMilliseconds = _sessionStartedMilliseconds.TryGetValue(entry.SceneSessionId, out var startedMilliseconds)
                ? startedMilliseconds + entry.ObservedAtMilliseconds
                : _groupFrameNowMilliseconds;
            _groupFrame!.Apply(entry, atMilliseconds, _missedBefore, _groupFramePlayerOf ??= entityId => PlayerOf(_owner, entityId),
                _groupFrameIsHostile ??= playerId => _owner.MetadataRegistry.IsHostile(playerId));
        }
    }

    // One of the players' HP a boss scene started with; the group frame reads in journal order, so the ranges it passed go.
    private bool IsSeededPlayerHp(long ordinal)
    {
        while (_seededPlayersHp.TryPeek(out var seeded) && seeded.To <= ordinal)
            _seededPlayersHp.Dequeue();
        return _seededPlayersHp.TryPeek(out var next) && ordinal >= next.From;
    }

    private static int PlayerOf(SceneReadModelOwner owner, int entityId) =>
        owner.MetadataRegistry.TryGetPcMetadata(entityId, out _)
            ? entityId
            : owner.Entities.TryGet(entityId, out var entity) &&
              entity.OwnerEntityId is int ownerEntityId &&
              owner.MetadataRegistry.TryGetPcMetadata(ownerEntityId, out _)
                ? ownerEntityId
                : 0;

    // The same bosses the boss fights go by.
    private static bool IsBoss(SceneReadModelOwner owner, int entityId) =>
        owner.Entities.TryGet(entityId, out var entity) && BossModeFocusTargets.IsFocusTarget(entity.Kind);

    private void RememberSessionStart() => _sessionStartedMilliseconds[SessionId] = SessionStarted.ToUnixTimeMilliseconds();

    public SceneArchivePayload? ChangeKind(SceneKind kind, DateTimeOffset sessionStarted, bool archiveCurrent)
    {
        lock (_gate)
        {
            SceneArchivePayload? archive = archiveCurrent ? CreateArchivePayloadCore() : null;
            if (archive is { } payload)
                FinalizePlaybackStateCore(payload);
            ResetCore(sessionStarted, kind);
            return archive;
        }
    }

    public SceneArchivePayload? ChangeKind(SceneKind kind, Func<DateTimeOffset> resolveSessionStarted, bool archiveCurrent)
    {
        lock (_gate)
        {
            SceneArchivePayload? archive = archiveCurrent ? CreateArchivePayloadCore() : null;
            if (archive is { } payload)
                FinalizePlaybackStateCore(payload);
            ResetCore(resolveSessionStarted(), kind);
            return archive;
        }
    }

    public bool TryDequeuePendingArchive(out SceneArchivePayload payload)
    {
        lock (_gate)
        {
            if (_pendingArchives.Count == 0)
            {
                payload = default!;
                return false;
            }

            payload = _pendingArchives.Dequeue();
            return true;
        }
    }

    public SceneArchivePayload CreateArchivePayload()
    {
        lock (_gate)
            return CreateArchivePayloadCore();
    }

    public bool TryDequeueMapTransition(out SceneArchivePayload? payload)
    {
        lock (_gate)
        {
            if (_pendingMapTransitions.Count == 0)
            {
                payload = null;
                return false;
            }

            payload = _pendingMapTransitions.Dequeue();
            return true;
        }
    }

    public LiveScenePlaybackSource CreatePlaybackSource()
    {
        lock (_gate)
            return CreatePlaybackSourceCore();
    }

    public LiveScenePlaybackSource CreatePlaybackSource(out RuntimeMetadataRegistry metadataRegistry)
    {
        lock (_gate)
        {
            metadataRegistry = _owner.MetadataRegistry;
            return CreatePlaybackSourceCore();
        }
    }

    internal SceneCombatSnapshot CreatePlaybackSnapshot(LiveScenePlaybackState state)
    {
        lock (_gate)
        {
            return ReferenceEquals(_playbackState, state) && state.EncounterId == SessionId
                ? Owner.CreateSnapshot()
                : state.GetFrozenSnapshot();
        }
    }

    internal void ReleasePlaybackSource(LiveScenePlaybackState state)
    {
        lock (_gate)
        {
            if (!ReferenceEquals(_playbackState, state))
                return;

            _playbackSourceCount--;
            if (_playbackSourceCount > 0)
                return;

            state.StopGrowing(Journal.NextObservationOrdinal);
            _playbackState = null;
            _playbackSourceCount = 0;
        }
    }

    private void ResetCore() => ResetCore(DateTimeOffset.Now);

    public void Reset(DateTimeOffset sessionStarted)
    {
        lock (_gate)
        {
            ResetCore(sessionStarted);
        }
    }

    private void ResetCore(DateTimeOffset sessionStarted)
        => ResetCore(sessionStarted, _kind, Clock.NextObservationOrdinal);

    private void ResetCore(DateTimeOffset sessionStarted, SceneKind kind)
        => ResetCore(sessionStarted, kind, Clock.NextObservationOrdinal);

    private void ResetCore(
        DateTimeOffset sessionStarted,
        SceneKind kind,
        long startOrdinal,
        SceneArchivePayload? playbackPayload = null)
    {
        FinalizePlaybackStateCore(playbackPayload);
        SessionId = Guid.NewGuid();
        SessionStarted = sessionStarted;
        RememberSessionStart();
        Clock.Reset(sessionStarted);
        _kind = kind;
        _bossState = BossSceneState.Waiting;
        _hydrateBossSceneRuntimeStateOnCombat = kind == SceneKind.Standard;
        _frozenEndObservationOrdinalExclusive = -1;
        _frozenArchive = null;
        _frozenBossIdentities = null;
        _paused = false;
        _seededBossSceneRuntimeStates.Clear();
        Owner.ResetCombat(
            SessionId,
            startOrdinal,
            sessionStarted,
            kind,
            trackBossFocus: kind == SceneKind.Standard);
        // Archives made before the reset have their own copies; nothing else reads the old scene any more.
        if (!KeepsWholeJournal)
            Journal.TrimBefore(startOrdinal);
    }

    void ILiveSceneCollectionPolicy.StartMapContext(in PacketObservationSource packet, uint mapId)
    {
        if (!_mapRuntime.HasMapScope && !_owner.HasCombatData)
        {
            _pendingMapTransitions.Enqueue(null);
            return;
        }

        var boundaryOrdinal = Clock.NextObservationOrdinal;
        // A paused pull leaves its cut at the freeze, without the pause; the next map takes its registry on as it is now.
        SceneArchivePayload archive;
        if (_paused)
        {
            _owner.Refresh();
            archive = GetFrozenArchivePayloadCore();
        }
        else
        {
            archive = _owner.CreateMapBoundaryArchive(boundaryOrdinal);
        }

        var retainedArchive = archive.Snapshot.Combatants.Count > 0
            ? archive
            : null;
        var metadataContinuity = _owner.MetadataRegistry.CreateContinuity();

        FinalizePlaybackStateCore(archive);
        SessionId = Guid.NewGuid();
        SessionStarted = packet.CaptureTimestampMilliseconds > 0
            ? DateTimeOffset.FromUnixTimeMilliseconds(packet.CaptureTimestampMilliseconds)
            : _timeProvider.GetLocalNow();
        RememberSessionStart();
        Clock.Reset(SessionStarted);
        _bossState = BossSceneState.Waiting;
        _hydrateBossSceneRuntimeStateOnCombat = false;
        _frozenEndObservationOrdinalExclusive = -1;
        _frozenArchive = null;
        _frozenBossIdentities = null;
        _paused = false;
        _seededBossSceneRuntimeStates.Clear();
        Volatile.Write(ref _owner, CreateOwner(SessionId, SessionStarted, boundaryOrdinal, metadataContinuity));
        if (!KeepsWholeJournal)
            Journal.TrimBefore(boundaryOrdinal);
        _pendingMapTransitions.Enqueue(retainedArchive);
    }

    bool ILiveSceneCollectionPolicy.ShouldAppendCombat(in PacketObservationSource packet, int sourceId, int targetId, IRuntimeObservationSink sink)
    {
        if (_kind == SceneKind.Standard)
        {
            if (_hydrateBossSceneRuntimeStateOnCombat &&
                TryResolveFocusTargetPlayerCombat(sourceId, targetId, out var activeTargetId, out _))
            {
                SeedBossSceneRuntimeState(in packet, activeTargetId, sink);
                if (_seededBossSceneRuntimeStates.Contains(activeTargetId))
                    _hydrateBossSceneRuntimeStateOnCombat = false;
            }

            return true;
        }

        RefreshBossStateCore();
        if (_bossState == BossSceneState.Recording)
        {
            if (TryResolveFocusTargetPlayerCombat(sourceId, targetId, out var activeTargetId, out var recordingActivitySourceId))
            {
                SeedBossSceneRuntimeState(in packet, activeTargetId, sink);
                Owner.ObserveBossCombatTrigger(activeTargetId, recordingActivitySourceId, ResolveObservedAtMilliseconds(in packet));
            }
            return true;
        }

        // Waiting or frozen by its bosses' deaths, a scene keeps no combat but the next pull's; paused, it keeps all of it.
        Owner.Refresh();
        if (!TryResolveFocusTargetPlayerCombat(sourceId, targetId, out var focusTargetId, out var activitySourceId))
            return Pausing();

        if (_bossState == BossSceneState.Frozen)
        {
            if (CanResumeFrozenBoss(focusTargetId, sink))
            {
                ResumeFrozenBoss(in packet, focusTargetId, activitySourceId, sink);
                return true;
            }

            if (IsDeadFocusTarget(focusTargetId, sink))
                return Pausing();

            _pendingArchives.Enqueue(GetFrozenArchivePayloadCore());
        }

        var started = packet.CaptureTimestampMilliseconds > 0
            ? DateTimeOffset.FromUnixTimeMilliseconds(packet.CaptureTimestampMilliseconds)
            : DateTimeOffset.Now;
        ResetCore(started, SceneKind.Boss);
        _bossState = BossSceneState.Recording;
        SeedBossSceneRuntimeState(in packet, focusTargetId, sink);
        SeedPlayersHp(in packet, sink);
        Owner.SetBossFocusTracking(true);
        Owner.ObserveBossCombatTrigger(focusTargetId, activitySourceId, 0);
        return true;
    }

    private void SeedBossSceneRuntimeState(in PacketObservationSource packet, int instanceId, IRuntimeObservationSink sink)
    {
        if (instanceId <= 0 ||
            _seededBossSceneRuntimeStates.Contains(instanceId) ||
            !sink.TryGetNpcRuntimeState(instanceId, out var state))
        {
            return;
        }

        _seededBossSceneRuntimeStates.Add(instanceId);
        sink.SeedNpcRuntimeState(in packet, instanceId, in state);
    }

    // A pull's scene starts with every player's last HP as last seen (the user's wish, 8 Dec 2026), as the boss's state is
    // seeded: none is journaled while the scene waits, so a death by the first hit someone took in the pull went uncounted
    // (DomainEventApplier.Died), and effective healing, UHS and Time alive counted from their first update in it. Players as
    // the applier tells them (DomainEventApplier.IsPlayerCharacter; the registry and the entity store outlive the reset), HP
    // and max HP only, at the pull's first moment: the last update the death rule takes (GroupFrameTracker.CountsHp), under
    // its own packet, so party or force status still showing the HP from before a death or a revive just before the pull is
    // passed over as in All fights, and a direct update keeps the hold; someone at 0 stays dead and isn't counted again. An
    // id whose lifecycle moved on to a new creature (ObserveSpawn) is left out.
    // ponytail: one entry per player whose HP the map saw: a median 7 per pull in 69 recordings, 1,440 at a crowded open-world
    // boss; only those seen lately if that ever weighs. One whose HP came before the overlay knew them as a player isn't
    // seeded (1 death of 3 in the recordings still missed that way).
    // ponytail: a seeded direct update takes the pull's first moment as its time, so party or force status in the pull's
    // first 2 s is passed over even when that update came long before (All fights takes it): a death or revive only status
    // tells there counts from the first status update after those 2 s. Journal the update's own time if that ever shows.
    // ponytail: effective healing takes no party or force status (DomainEventApplier), so a player seeded from status has no
    // HP for it until their first direct update in the pull, as before; hand it their last direct one if that shows.
    // ponytail: the player test reads the registry and the entity store outside the owner's lock, as IsFocusTarget does;
    // meanwhile a UI-side refresh can apply only this pull's seeds, which add no player. Lock it if more is journaled first.
    private void SeedPlayersHp(in PacketObservationSource packet, IRuntimeObservationSink sink)
    {
        var from = Clock.NextObservationOrdinal;
        var (entities, owner) = (_mapRuntime.Entities, Owner);
        foreach (var (id, state) in entities.NpcStates)
        {
            if (state.CountedHp is { } counted && entities.Lifecycle.Resolve(id) == id &&
                (owner.MetadataRegistry.TryGetPcMetadata(id, out _) || owner.Entities.TryGet(id, out var entity) && entity.IsPlayer))
                sink.SeedNpcRuntimeState(in packet, id, state.ToSnapshot() with { NpcCode = null, Kind = null, Hp = counted.Hp }, counted.Raw);
        }

        // A group frame opened later starts at this scene's start.
        if (_groupFrame is null)
            _seededPlayersHp.Clear();
        _seededPlayersHp.Enqueue((from, Clock.NextObservationOrdinal));
    }

    bool ILiveSceneCollectionPolicy.ShouldAppendExtendedObservation()
    {
        if (_kind == SceneKind.Standard || _bossState == BossSceneState.Recording || Pausing())
            return true;

        _missedBefore = Clock.NextObservationOrdinal;
        return false;
    }

    bool ILiveSceneCollectionPolicy.ShouldAppendEntityVitalObservation() =>
        _kind == SceneKind.Standard || _bossState == BossSceneState.Recording || Pausing();

    void ILiveSceneCollectionPolicy.OnBossMetadataChanged()
    {
        if (_kind == SceneKind.Boss && _bossState == BossSceneState.Recording)
            RefreshBossStateCore();
    }

    // The kill message and the credit come ~50 ms after the 0 HP update (DomainEventApplier) that freezes a boss scene: it
    // takes them for a second more, and its archive (the history entry) is cut again with each. A paused pull takes them as
    // it takes everything, its cut staying at the freeze.
    // ponytail: a cut per message, two per boss kill, the scene copied each time; cut once at the batch's end if that shows.
    bool ILiveSceneCollectionPolicy.ShouldAppendKill(in PacketObservationSource packet) =>
        _kind == SceneKind.Standard || _bossState == BossSceneState.Recording || Pausing() ||
        _bossState == BossSceneState.Frozen && ResolveObservedAtMilliseconds(in packet) - _frozenAtMilliseconds <= FrozenKillMilliseconds;

    void ILiveSceneCollectionPolicy.OnKillAppended()
    {
        if (_kind == SceneKind.Boss && _bossState == BossSceneState.Frozen && !_paused)
            CutFrozenArchive(Journal.NextObservationOrdinal);
    }

    private void RefreshBossStateCore()
    {
        if (_kind != SceneKind.Boss || _bossState != BossSceneState.Recording)
            return;

        var state = Owner.GetActiveBossFocusState();
        if (state == BossFocusGroupState.ActiveOrUnknown)
            return;

        FreezeBossSceneCore(paused: state == BossFocusGroupState.Empty);
    }

    private void FreezeBossSceneCore(bool paused)
    {
        if (_bossState == BossSceneState.Frozen)
            return;

        _frozenAtMilliseconds = Owner.LatestObservedAtMilliseconds;
        CutFrozenArchive(Owner.AppliedNextObservationOrdinal);
        _frozenBossIdentities = CaptureBossResumeIdentities();
        FinalizePlaybackStateCore(_frozenArchive);
        _bossState = BossSceneState.Frozen;
        // A training dummy's pull, or one of a boss whose NPC code isn't known, is never taken up again (CanResumeFrozenBoss):
        // it freezes as before build 123 (review of build 123, 10 Dec 2026: its pause journaled a neighbour's hits on another
        // dummy, and your DPS in the meter kept falling while you waited).
        _paused = paused && _frozenBossIdentities.Length > 0;
        _pauseEnded = false;
        Owner.SetBossFocusTracking(false);
    }

    // Whether a pause journals what comes now: only while it can still be taken up again, one of its bosses alive below full
    // HP on the map (as CanResumeFrozenBoss reads them). Once none is (all dead, or back at full HP after a reset or a wipe)
    // the pause is over for good: a plain freeze as before build 123 that journals nothing more, the HP update that ended it
    // included, its history entry the cut at the freeze as before (review of build 123, 10 Dec 2026: a wipe's pause counted
    // the run back until the next pull).
    // ponytail: a boss gone out of sight alive keeps its last HP on the map, so its pause journals on until the next pull or
    // map; end it when the boss leaves sight too if that shows.
    private bool Pausing()
    {
        if (!_paused || _pauseEnded)
            return false;

        var entities = _mapRuntime.Entities;
        foreach (var identity in _frozenBossIdentities!)
        {
            if (entities.NpcStates.TryGetValue(entities.Lifecycle.Resolve(identity.InstanceId), out var state) &&
                state is { NpcCode: int npcCode, Kind: NpcKind.Boss, Hp: long hp, MaxHp: long maxHp } &&
                npcCode == identity.NpcCode && hp > 0 && hp < maxHp)
            {
                return true;
            }
        }

        _pauseEnded = true;
        return false;
    }

    private void CutFrozenArchive(long endObservationOrdinalExclusive)
    {
        _frozenEndObservationOrdinalExclusive = endObservationOrdinalExclusive;
        _frozenArchive = Owner.CreateArchivePayload(endObservationOrdinalExclusive);
    }

    private bool CanResumeFrozenBoss(int focusTargetId, IRuntimeObservationSink sink)
    {
        if (_frozenBossIdentities is not { Length: > 0 } ||
            !sink.TryGetNpcRuntimeState(focusTargetId, out var state) ||
            state.NpcCode is not int npcCode ||
            state.Kind is not NpcKind.Boss ||
            state.Hp is not long hp ||
            state.MaxHp is not long maxHp ||
            hp <= 0 ||
            hp >= maxHp)
        {
            return false;
        }

        var identity = new BossResumeIdentity(focusTargetId, npcCode, NpcKind.Boss);
        for (var i = 0; i < _frozenBossIdentities.Length; i++)
        {
            if (_frozenBossIdentities[i] == identity)
                return true;
        }

        return false;
    }

    private bool IsDeadFocusTarget(int focusTargetId, IRuntimeObservationSink sink)
    {
        if (sink.TryGetNpcRuntimeState(focusTargetId, out var state) && state.Hp is long hp)
            return hp == 0;

        return Owner.EntityVitals.TryGet(focusTargetId, out var vital) && vital.CurrentHp == 0;
    }

    // A paused pull journaled its pause and goes on as All fights would.
    // ponytail: one frozen by its bosses' deaths journaled nothing since, and one whose pause ended (Pausing) nothing since
    // then, so taken up again (another boss of the encounter, or one back above 0 HP or below full: none of the 33 deaths'
    // freezes in 22 recordings) it goes on with the HP it had then, and a death meanwhile goes uncounted
    // (DomainEventApplier.Died). Seed the players whose HP changed since then if that shows.
    private void ResumeFrozenBoss(in PacketObservationSource packet, int focusTargetId, int activitySourceId, IRuntimeObservationSink sink)
    {
        _bossState = BossSceneState.Recording;
        _paused = false;
        _frozenEndObservationOrdinalExclusive = -1;
        _frozenArchive = null;
        _frozenBossIdentities = null;
        _seededBossSceneRuntimeStates.Remove(focusTargetId);
        Owner.SetBossFocusTracking(true);
        SeedBossSceneRuntimeState(in packet, focusTargetId, sink);
        Owner.ObserveBossCombatTrigger(focusTargetId, activitySourceId, ResolveObservedAtMilliseconds(in packet));
    }

    private BossResumeIdentity[] CaptureBossResumeIdentities()
    {
        var encounterBosses = Owner.BossFocus.GetEncounterBosses();
        if (encounterBosses.Count == 0)
            return [];

        var identities = new List<BossResumeIdentity>(encounterBosses.Count);
        for (var i = 0; i < encounterBosses.Count; i++)
        {
            var instanceId = encounterBosses[i].InstanceId;
            if (!Owner.Entities.TryGet(instanceId, out var entity) ||
                entity.Kind != NpcKind.Boss)
            {
                continue;
            }

            var npcCode = entity.NpcCode;
            if (npcCode is null && Owner.MetadataRegistry.TryGetNpcCode(instanceId, out var metadataNpcCode))
                npcCode = metadataNpcCode;

            if (npcCode is int resolvedNpcCode)
                identities.Add(new BossResumeIdentity(instanceId, resolvedNpcCode, entity.Kind));
        }

        return [.. identities];
    }

    private void FinalizePlaybackStateCore(SceneArchivePayload? payload = null)
    {
        var state = _playbackState;
        if (state is null)
            return;

        state.Freeze(payload ?? CreateArchivePayloadCore());
        _playbackState = null;
        _playbackSourceCount = 0;
    }

    private SceneArchivePayload CreateArchivePayloadCore()
    {
        if (_kind == SceneKind.Boss &&
            _bossState == BossSceneState.Frozen &&
            _frozenEndObservationOrdinalExclusive >= 0)
        {
            return GetFrozenArchivePayloadCore();
        }

        return Owner.CreateArchivePayload();
    }

    private SceneArchivePayload GetFrozenArchivePayloadCore() =>
        _frozenArchive ?? throw new InvalidOperationException("Frozen boss scene has no archive payload.");

    private LiveScenePlaybackSource CreatePlaybackSourceCore()
    {
        if (_kind == SceneKind.Boss && _bossState == BossSceneState.Frozen)
            return new LiveScenePlaybackSource(LiveScenePlaybackState.CreateFrozen(this, GetFrozenArchivePayloadCore()));

        var state = _playbackState;
        if (state is null)
        {
            var snapshot = _owner.CreateSnapshot();
            state = new LiveScenePlaybackState(
                this,
                SessionId,
                SessionStarted,
                snapshot,
                Journal,
                _owner.SceneStartObservationOrdinal,
                _owner.AppliedNextObservationOrdinal);
            _playbackState = state;
        }

        _playbackSourceCount++;
        return new LiveScenePlaybackSource(state);
    }

    private bool TryResolveFocusTargetPlayerCombat(int sourceId, int targetId, out int focusTargetId, out int activitySourceId)
    {
        var sourceIsFocusTarget = IsFocusTarget(sourceId);
        var targetIsFocusTarget = IsFocusTarget(targetId);
        if (sourceIsFocusTarget && IsBossFocusActivitySource(targetId))
        {
            focusTargetId = sourceId;
            activitySourceId = targetId;
            return true;
        }

        if (targetIsFocusTarget && IsBossFocusActivitySource(sourceId))
        {
            focusTargetId = targetId;
            activitySourceId = sourceId;
            return true;
        }

        focusTargetId = 0;
        activitySourceId = 0;
        return false;
    }

    private long ResolveObservedAtMilliseconds(in PacketObservationSource packet) =>
        packet.CaptureTimestampMilliseconds > 0
            ? Math.Max(0, packet.CaptureTimestampMilliseconds - SessionStarted.ToUnixTimeMilliseconds())
            : 0;

    private bool IsFocusTarget(int entityId) =>
        entityId > 0 &&
        Owner.Entities.TryGet(entityId, out var entity) &&
        BossModeFocusTargets.IsFocusTarget(entity.Kind);

    private bool IsBossFocusActivitySource(int entityId) =>
        Owner.IsBossFocusActivitySource(entityId);

    private SceneReadModelOwner CreateOwner(
        Guid sessionId,
        DateTimeOffset sessionStarted,
        long startObservationOrdinal,
        RuntimeMetadataContinuity? metadataContinuity = null)
    {
        var registry = metadataContinuity is null
            ? new RuntimeMetadataRegistry()
            : new RuntimeMetadataRegistry(metadataContinuity);
        if (_rememberedLocalPlayer is { } localPlayer)
            registry.RememberLocalPlayerIdentity(localPlayer.OriginServerId, localPlayer.Nickname);
        var owner = new SceneReadModelOwner(
            Journal,
            sessionId,
            sessionStarted,
            new EntityStore(),
            new SceneBoundaryStore(),
            registry,
            new CombatStore(LiveCombatEventInitialCapacity, LiveCombatantInitialCapacity, LivePairInitialCapacity),
            _timeProvider,
            _combatOccurrenceObserver,
            _auraLifecycleObserver,
            startObservationOrdinal);

        if (_kind != SceneKind.Standard)
        {
            owner.ResetCombat(
                sessionId,
                startObservationOrdinal,
                sessionStarted,
                _kind,
                trackBossFocus: false);
        }

        owner.SetCombatantStatisticsScope(_combatantStatisticsScope);
        owner.SetTrainingDummyRules(_trainingDummyRules);

        return owner;
    }

    private readonly record struct BossResumeIdentity(int InstanceId, int NpcCode, NpcKind Kind);
}

public sealed class ReplaySinkHolder(
    IRuntimeObservationSink sink,
    SceneLiveReadModel scene) : IDisposable
{
    public IRuntimeObservationSink Sink { get; } = sink;

    public ObservedEventJournal Journal => scene.Journal;

    public SceneReadModelOwner Owner => scene.Owner;

    public void Dispose() { }
}
