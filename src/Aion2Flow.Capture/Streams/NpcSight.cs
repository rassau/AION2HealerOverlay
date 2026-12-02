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

    // ponytail: a cap against removals the overlay missed; full, it starts over and the NPCs standing in sight come back
    // only as they come into sight anew. Prune by age if a real session ever reaches it (~200 are in sight at most).
    private const int MaxEntries = 4_096;
    private static readonly Lock Gate = new();
    private static readonly Dictionary<int, Npc> ByEntity = [];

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
    }

    // 0x4236, whatever the reason.
    public static void Left(int entityId)
    {
        lock (Gate)
            ByEntity.Remove(entityId);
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
            ByEntity.Clear();
    }
}
