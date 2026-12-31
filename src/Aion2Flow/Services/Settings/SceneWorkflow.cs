namespace Cloris.Aion2Flow.Services.Settings;

// What sets a workflow off (Settings → Workflows). Saved by name; the boxes list them in this order, so new ones go last.
public enum WorkflowTrigger
{
    // A boss pull begins while none was on (a training dummy's doesn't count).
    BossFightStarted,
    // The last pull that was on is over: a kill, a reset or wipe, the boss left alone, or the map left.
    BossFightEnded,
    // Arriving on a dungeon's map from another map (WorkflowTriggerTracker.IsDungeon).
    EnteredDungeon,
    // Arriving in a PvP area from a map that isn't one (WorkflowTriggerTracker.IsPvpMap), or an overlay started inside the
    // Abyss seeing a player's side.
    EnteredPvpArea,
    // Arriving on a map that isn't a PvP area from one.
    LeftPvpArea,
    // Arriving on the battle royale map, the Abyss Outland (its waiting room is on it), or an overlay started there.
    EnteredBattleRoyale,
    // Arriving on another map from it.
    LeftBattleRoyale
}

// A workflow (Settings → Workflows): when its trigger happens, its scene is applied. One that's off is kept but does
// nothing.
public sealed class SceneWorkflow
{
    public WorkflowTrigger Trigger { get; set; }

    // The scene's id (FrameScene.Id); 0, or a deleted scene's: none.
    public int SceneId { get; set; }

    public bool Enabled { get; set; } = true;

    // A boss fight's trigger passes over fights in PvP areas (WorkflowTriggerTracker.IsPvpArea). On at first, also for a
    // workflow saved before build 118: a missing key reads as on.
    public bool NotInPvpAreas { get; set; } = true;

    public SceneWorkflow Clone() => new() { Trigger = Trigger, SceneId = SceneId, Enabled = Enabled, NotInPvpAreas = NotInPvpAreas };
}
