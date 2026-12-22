using Cloris.Aion2Flow.SceneRuntime.Combat;
using Cloris.Aion2Flow.SceneRuntime.Identity;
using Cloris.Aion2Flow.SceneRuntime.Journal;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.SceneRuntime.Observation;
using Cloris.Aion2Flow.SceneRuntime.Stores;

namespace Cloris.Aion2Flow.SceneRuntime.Projection;

internal sealed class SceneProjectionState
{
    // How far past the latest entry the clock may take the running time (RunningEnd).
    private const long RunningClockLeadMilliseconds = 15_000;

    private SceneCombatSnapshotAdapter? _adapter;
    private CombatantStatisticsScope _combatantStatisticsScope = CombatantStatisticsScope.All;
    private TrainingDummyRules _trainingDummyRules = TrainingDummyRules.Default;
    // The game said the dungeon is cleared (StateCodes.DungeonCleared) in this scene, for your copy of the map (NoteClear).
    private bool _dungeonCleared;
    // Your map and copy as this scene's last OwnPlace gave them, null before one; kept over Reset, as GroupPresence's.
    private (long Map, long Copy)? _place;

    public static SceneProjectionState Create(
        Guid encounterId,
        ICombatOccurrenceObserver? combatOccurrenceObserver = null,
        IAuraLifecycleObserver? auraLifecycleObserver = null)
        => new(
            encounterId,
            new EntityStore(),
            new SceneBoundaryStore(),
            new RuntimeMetadataRegistry(),
            new CombatStore(),
            combatOccurrenceObserver,
            auraLifecycleObserver);

    public SceneProjectionState(
        Guid encounterId,
        EntityStore entities,
        SceneBoundaryStore boundary,
        RuntimeMetadataRegistry metadataRegistry,
        CombatStore combat,
        ICombatOccurrenceObserver? combatOccurrenceObserver = null,
        IAuraLifecycleObserver? auraLifecycleObserver = null)
    {
        EncounterId = encounterId;
        Entities = entities;
        Boundary = boundary;
        MetadataRegistry = metadataRegistry;
        Presence = new GroupPresence(metadataRegistry, boundary);
        Combat = combat;
        CombatOccurrenceObserver = combatOccurrenceObserver;
        AuraLifecycleObserver = auraLifecycleObserver;
        Applier = CreateApplier(trackBossFocus: true);
    }

    public Guid EncounterId { get; private set; }

    public EntityStore Entities { get; }

    public SceneBoundaryStore Boundary { get; }

    public RuntimeMetadataRegistry MetadataRegistry { get; }

    // Whose missing HP counts when, with the registry's lifetime (the map's), kept over Reset. Not on the registry: the
    // frame hands that to the UI thread, and this is read only under the scene's lock.
    public GroupPresence Presence { get; }

    public CombatStore Combat { get; }

    public DomainEventApplier Applier { get; private set; }

    // The scene's clock as its events tell it: the latest entry applied (ms from the scene's start).
    public long LatestObservedAtMilliseconds { get; private set; }

    public CombatantStatisticsScope CombatantStatisticsScope => _combatantStatisticsScope;

    public SceneCombatSnapshotAdapter Adapter =>
        _adapter ??= new(
            Entities,
            Applier.EntityVitals,
            Combat,
            Applier.Mechanics,
            Applier.Resources,
            Boundary,
            Applier.BossFocus,
            EncounterId,
            Applier.SameCharacters,
            Presence);

    private ICombatOccurrenceObserver? CombatOccurrenceObserver { get; }

    private IAuraLifecycleObserver? AuraLifecycleObserver { get; }

    public DomainEventMaterialization ApplyEntry(in ObservedEventEntry entry)
    {
        LatestObservedAtMilliseconds = Math.Max(LatestObservedAtMilliseconds, entry.ObservedAtMilliseconds);
        if (entry.Domain == ObservedEventDomain.State)
            NoteClear(in entry.State);
        return Applier.ApplyEntry(entry);
    }

    // A clear counts once the scene had a hit: a late 0x0244 (DungeonCleared) that comes after a reset or a map change is
    // about the fight before. It holds for your copy of the map: another copy than your last (a dungeon reset inside one
    // scene, see GroupPresence.PlaceYou; teleports and respawns keep yours) is a new run, whose time runs on between pulls.
    private void NoteClear(in StateObservation state)
    {
        if (state.StateCode == StateCodes.DungeonCleared)
            _dungeonCleared |= Combat.Events.Count > 0;
        else if (state.StateCode == StateCodes.OwnPlace)
        {
            var place = (state.Value0, state.Value1);
            _dungeonCleared &= _place is null || _place == place;
            _place = place;
        }
    }

    public void CompleteFlush() =>
        Applier.CompleteFlush();

    // Where the time of an "All fights" scene runs to past its last hit (SceneCombatSnapshotAdapter.BuildSnapshot): on between
    // pulls, and after the last boss until the map changes, a whole second at a time. By the entries' clock, plus the lead:
    // live, the time since the latest entry was applied (SceneReadModelOwner), at most 15 s, so it stops soon after the
    // packets do (the game closed). The lead goes by the monotonic clock, which time sync can't step or set apart from the
    // entries' capture clock. 0 for a boss pull (its time ends at its last hit), before any fight, and once the game said
    // the dungeon is cleared (NoteClear; the user's wish, 19 Dec 2026): the time ends at the last hit then, a later hit
    // takes it on.
    public long RunningEnd(SceneKind kind, long leadMilliseconds = 0)
    {
        if (kind != SceneKind.Standard || Combat.Events.Count == 0 || _dungeonCleared)
            return 0;

        return (LatestObservedAtMilliseconds + Math.Clamp(leadMilliseconds, 0, RunningClockLeadMilliseconds)) / 1000 * 1000;
    }

    // After the entries before the reset were applied (SceneReadModelOwner.ResetCombat): the new applier's times start at 0.
    public void Reset(Guid encounterId, bool trackBossFocus)
    {
        Presence.Rebase();
        EncounterId = encounterId;
        Applier = CreateApplier(trackBossFocus);
        _adapter = null;
        LatestObservedAtMilliseconds = 0;
        _dungeonCleared = false;
    }

    public void SetCombatantStatisticsScope(CombatantStatisticsScope scope)
    {
        _combatantStatisticsScope = scope;
        Applier.CombatantStatisticsScope = scope;
    }

    public void SetTrainingDummyRules(TrainingDummyRules rules)
    {
        _trainingDummyRules = rules;
        Applier.BossFights.DummyRules = rules;
    }

    private DomainEventApplier CreateApplier(bool trackBossFocus)
    {
        var applier = new DomainEventApplier(
            Entities,
            Boundary,
            MetadataRegistry,
            Combat,
            CombatOccurrenceObserver,
            AuraLifecycleObserver,
            Presence)
        {
            TrackBossFocus = trackBossFocus,
            CombatantStatisticsScope = _combatantStatisticsScope
        };
        applier.BossFights.DummyRules = _trainingDummyRules;
        return applier;
    }
}
