namespace Cloris.Aion2Flow.Capture.Streams;

// The bosses' casts as the server tells them, and what of them hits you, for the frame "Next mechanic"
// (NextMechanicViewModel). Kept only while that frame is open (Listen), until it takes them at its next step (Take).
internal static class BossCasts
{
    public enum Step : byte
    {
        Begins, // 0x0938, Value: the cast's length in ms.
        GoesOff, // 0x0238; an instant cast has only this.
        Stops, // 0x0C38, broken off.
        HitsYou, // 0x0438, Value: the damage.
        Gone, // An NPC died or left sight (NpcSight), 0: all of them, on a new map.
    }

    // Who casts (their raw entity id and NPC code, 0 while that isn't known) and whether that's a boss; a helper's cast has
    // the helper's own. HpPercent: the caster's HP as it's told, 100 while it isn't known.
    public readonly record struct Cast(Step Step, int EntityId, int NpcCode, bool IsBoss, int Skill, long AtMilliseconds, int Value, double HpPercent);

    // ponytail: a cap against a frame whose clock stands still; the frame takes them ten times a second, a few each time.
    private const int MaxKept = 4_096;
    private static readonly Lock Gate = new();
    private static readonly List<Cast> Kept = [];
    private static IReadOnlySet<int>? _helperSkills;

    // helperSkills: which skills count when an NPC that is no boss casts them (Ludra's Trial: its waves come from helpers);
    // null: nothing is kept.
    public static void Listen(IReadOnlySet<int>? helperSkills)
    {
        lock (Gate)
        {
            _helperSkills = helperSkills;
            Kept.Clear();
        }
    }

    // NPCs' skills have 7 digits, players' 8.
    public static bool Wants(int skill) => skill is >= 1_000_000 and < 10_000_000 && Volatile.Read(ref _helperSkills) is not null;

    public static void Add(in Cast cast)
    {
        lock (Gate)
        {
            if (_helperSkills is not { } helperSkills || !cast.IsBoss && cast.Step < Step.HitsYou && !helperSkills.Contains(cast.Skill))
                return;

            if (Kept.Count >= MaxKept)
                Kept.Clear();
            Kept.Add(cast);
        }
    }

    // Told, not looked up: a boss often comes into sight a moment before the arrival that empties NpcSight.
    public static void Gone(int entityId) => Add(new Cast(Step.Gone, entityId, 0, false, 0, 0, 0, 0));

    // All kept since the last time, oldest first.
    public static void Take(List<Cast> into)
    {
        into.Clear();
        lock (Gate)
        {
            into.AddRange(Kept);
            Kept.Clear();
        }
    }
}
