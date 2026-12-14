using Cloris.Aion2Flow.SceneRuntime.Observation;

namespace Cloris.Aion2Flow.SceneRuntime.Combat;

// A perfect dodge (the user's wish, 11 Dec 2026): a dodge that caught an attack at the right moment. The game sends each hit
// it caught as a 0x0538 link record of an immune hit (PacketCombatHandler: OutcomeKind PeriodicLinkInvincible) whose body
// effect is 2001, the dodge's ~0.2 s invulnerability aura on the target (0x2A38 group 17, effect 200, put on by every class's
// dodge skill, 11000100 to 18000100 and the X000101 ones); the record's Marker is that aura's instance. In 71 recordings
// 6,376 of the 7,171 immune hits on players were such; the others (100031, 100021) came from invulnerability skills, and
// an NPC's immune phases carry other effects. One dodge can catch many hits (up to 123 seen): it is its target and marker,
// and counts once.
// ponytail: 2001 is the game's own number; an update that renumbers the dodge aura breaks the count. Re-check the 0x2A38
// group-17 aura of the X000100 dodge casts then.
public static class PerfectDodge
{
    public const uint EffectRawId = 2001;

    // A mechanic record (MechanicStore) of a hit a perfect dodge caught.
    public static bool Is(in CombatWireObservation observation) =>
        observation.OutcomeKind == CombatWireOutcomeKind.PeriodicLinkInvincible && observation.BodyResourceEffectRef.RawId == EffectRawId;

    // The same from what a playback event keeps: the packet rule that outcome becomes (CompactAvoidanceCanonicalizer) and
    // the event's key.
    public static bool Is(in CombatMechanicOccurrence mechanic, CombatEventKey eventKey) =>
        mechanic.Resolution.PacketRule == CombatPacketRule.PeriodicLinkInvincible && eventKey.BodyResourceEffectRef.RawId == EffectRawId;

    // True the first time a dodge shows among those seen (one set per count); a marker of 0 or less makes each record a
    // dodge of its own.
    public static bool IsNew(HashSet<(int Target, int Marker)> seen, int targetId, int marker) =>
        marker <= 0 || seen.Add((targetId, marker));
}
