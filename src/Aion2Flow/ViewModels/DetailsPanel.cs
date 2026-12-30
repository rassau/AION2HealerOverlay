using Cloris.Aion2Flow.SceneRuntime.Archive;
using Cloris.Aion2Flow.SceneRuntime.Combat;
using Cloris.Aion2Flow.SceneRuntime.Stores;
using Cloris.Aion2Flow.Services;

namespace Cloris.Aion2Flow.ViewModels;

// A details view and what its tabs last worked out (MainViewModel): the flyout's follows the meter's selection, a frame's
// (Open details in own frame) stays on the entry, fight and player it opened for.
internal sealed class DetailsPanel(CombatantDetailsFlyoutViewModel view)
{
    public CombatantDetailsFlyoutViewModel View { get; } = view;
    // The flyout's selection (0: none); a frame's player (0 once it's closed).
    public int CombatantId { get; set; }
    // The history entry shown; null: the live scene.
    public ArchivedEncounterRecord? Record { get; set; }
    // Null: the meter's DisplayContext (the flyout's).
    public SceneDisplayContext? Context { get; set; }
    // A frame's only: its entry, its boss fight (-1: the whole entry), whether it shows, and its last build.
    public Guid EncounterId { get; set; }
    public int FightIndex { get; init; } = -1;
    public bool Shown { get; set; } = true;
    public SceneCombatSnapshot? Scope { get; set; }
    public long BuiltAt { get; set; }
    public long BuiltRevision { get; set; } = -1;
    // What the Buffs tab, the twin tab's specializations and Time alive were last worked out for (encounter, from, to,
    // player), when, and the work under way.
    public (Guid Encounter, long From, long To, int Combatant)? BuffUptimeShown { get; set; }
    public (Guid Encounter, long From, long To, int Combatant)? SpecializationsShown { get; set; }
    public (Guid Encounter, long From, long To, int Combatant)? TimeAliveShown { get; set; }
    public long BuffUptimeComputedAt { get; set; }
    public long SpecializationsComputedAt { get; set; }
    public long TimeAliveComputedAt { get; set; }
    public CancellationTokenSource? BuffUptimeCancellation { get; set; }
    public CancellationTokenSource? SpecializationsCancellation { get; set; }
    public CancellationTokenSource? TimeAliveCancellation { get; set; }
    // Time alive's last read, which a live one goes on from; everyone's for one character on several ids.
    public DeadStretches? TimeAliveRead { get; set; }
    public AllDeadStretches? TimeAliveAllRead { get; set; }
    // The player the twin tab shows (server id, name).
    public (int ServerId, string Name)? TwinShown { get; set; }
}

// What a frame of its own holds (DetailsPopOutWindow), a player's details or a boss's review: its title line.
public interface IFrameContent
{
    string? FrameTitle { get; }
}

// What a frame shows (MainViewModel.DetailsTargetOf): the history entry (null: live), its encounter, the boss fight (-1: the
// whole entry) and the player.
internal readonly record struct DetailsTarget(ArchivedEncounterRecord? Record, Guid EncounterId, int FightIndex, int CombatantId);
