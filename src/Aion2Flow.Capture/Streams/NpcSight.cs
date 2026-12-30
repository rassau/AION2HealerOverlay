using System.Numerics;

namespace Cloris.Aion2Flow.Capture.Streams;

// The NPCs in sight, by their raw entity id, for the pet farming frame's arrows and sound. An NPC comes into sight with
// 0x4136 (where it stands, or a corpse at 0 HP), moves on 0x1A37, 0x1B37, 0x1C37 or 0x2937 (about once a second while it
// moves, nothing while it stands, so its last place holds), dies with 0x008D HP 0 and the 0x048D kill message, and leaves
// sight with 0x4236 (out of range at 66-73 m, or its corpse removed ~4 s after the kill). Read from the two pet-farm
// recordings and 53 histories (1 Dec 2026): no NPC sends a second 0x4136 while in sight, and ids are reused, so a 0x4136
// puts or overwrites. A dead one stays until its 0x4236: the loot pickup names its corpse. Units are cm, like
// PlayerPositions.
internal static class NpcSight
{
    // Level: as its 0x4136 says it, 0 unknown (Packet4136Parser.ReadLevel).
    public readonly record struct Npc(int EntityId, int Code, Vector3 Position, long AtMilliseconds, bool Dead, int Level);

    // Ludra's Trial (MapViewModel.SafeSquare has what it is): the floor's 36 squares, the safe one with a code of its own.
    public const int SafeSquare = 2_920_771, Square = 2_920_772;

    // ponytail: a cap against removals the overlay missed; full, it starts over and the NPCs standing in sight come back
    // only as they come into sight anew. Prune by age if a real session ever reaches it (~200 are in sight at most).
    private const int MaxEntries = 4_096;
    private static readonly Lock Gate = new();
    private static readonly Dictionary<int, Npc> ByEntity = [];
    // The trial's square that struck you last, and when (StruckYou).
    private static (int EntityId, long AtMilliseconds) _struckYou;

    // 0x4136: in sight here, alive unless it came as a corpse.
    public static void Saw(int entityId, int code, Vector3 position, long atMilliseconds, bool dead, int level = 0)
    {
        lock (Gate)
        {
            if (ByEntity.Count >= MaxEntries && !ByEntity.ContainsKey(entityId))
                ByEntity.Clear();
            ByEntity[entityId] = new Npc(entityId, code, position, atMilliseconds, dead, level);
        }
    }

    // A move of anyone: only NPCs already in sight are kept, the others are players.
    public static void Moved(int entityId, Vector3 position, long atMilliseconds)
    {
        lock (Gate)
        {
            if (ByEntity.TryGetValue(entityId, out var npc))
                ByEntity[entityId] = npc with { Position = position, AtMilliseconds = atMilliseconds };
        }
    }

    // HP 0 or the kill message: its corpse stays in sight until removed.
    public static void Died(int entityId)
    {
        lock (Gate)
        {
            if (ByEntity.TryGetValue(entityId, out var npc) && !npc.Dead)
                ByEntity[entityId] = npc with { Dead = true };
        }

        BossCasts.Gone(entityId);
    }

    // 0x4236, whatever the reason.
    public static void Left(int entityId)
    {
        lock (Gate)
            ByEntity.Remove(entityId);
        BossCasts.Gone(entityId);
    }

    // The code of an NPC in sight, dead or alive (a corpse being looted).
    public static bool TryGetCode(int entityId, out int code)
    {
        lock (Gate)
        {
            var found = ByEntity.TryGetValue(entityId, out var npc);
            code = npc.Code;
            return found;
        }
    }

    // An NPC struck you. Is it one of the trial's squares, you stand on it: where its middle is, else null. A square strikes
    // whoever stands on it from the wave that hit it with someone on it (about 4, 8, 11 and 15 s after the squares appear)
    // to the trial's end, never before (0 of 10,921 strikes): the safe one without damage every 0.25 s, 1.3 s apart at
    // most, the others about every 0.5 s.
    public static Vector3? StruckYou(int entityId, long atMilliseconds)
    {
        lock (Gate)
        {
            if (!ByEntity.TryGetValue(entityId, out var npc) || npc.Code is not (SafeSquare or Square))
                return null;

            _struckYou = (entityId, atMilliseconds);
            return npc.Position;
        }
    }

    // The trial's square that struck you in the last second, so the one you stand on; 0: none. Is it the safe one, it
    // protects you, and only then: at 89 trials (22 to 27 Dec 2026, normal and hard) the final hit struck none of the 371
    // players it had struck in the 3 s before; all 109 others it struck died, one in the middle of a safe square that no
    // wave had hit.
    public static int SquareUnderYou(long now)
    {
        lock (Gate)
            return now - _struckYou.AtMilliseconds <= 1_000 ? _struckYou.EntityId : 0;
    }

    // The living ones of these codes; null: every living one (the map frame's Calibrate).
    public static void CopyAlive(IReadOnlySet<int>? codes, List<Npc> destination)
    {
        destination.Clear();
        if (codes is { Count: 0 })
            return;

        lock (Gate)
        {
            foreach (var npc in ByEntity.Values)
            {
                if (!npc.Dead && codes?.Contains(npc.Code) != false)
                    destination.Add(npc);
            }
        }
    }

    // On a new map (and at a replay's start) everything comes into sight anew; the server's own removals for the old map
    // can come 40 s late.
    public static void Clear()
    {
        lock (Gate)
        {
            ByEntity.Clear();
            _struckYou = default;
        }

        BossCasts.Gone(0);
    }
}
