namespace Cloris.Aion2Flow.Services.Settings;

// A boss met with attacks the overlay doesn't come with (build 156, BossMechanics): his NPC code, the map (0: not known) and
// those attacks, each with how long he casts it in ms (0: at once, or not seen). Never changed, only replaced, as the copies
// of the settings share it.
public sealed record BossMet
{
    public int Boss { get; set; }

    public uint Map { get; set; }

    public Dictionary<int, int> Attacks { get; set => field = value ?? []; } = [];
}
