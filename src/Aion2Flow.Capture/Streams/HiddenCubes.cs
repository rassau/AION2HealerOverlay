using System.Numerics;

namespace Cloris.Aion2Flow.Capture.Streams;

// The Hidden Cubes the server has announced and not taken away again, for the cube finder and the map frame. The server
// keeps what each client sees (48 recordings, 1 Dec 2026; see PacketObjectHandler): a placed object (cubes, event objects,
// things to use in dungeons, …) comes with 0x3436 as it comes within its range of you (a cube about 113 m, counted in 3D),
// goes out of range with a state (0x3536) starting with 1 (a cube at about 117-135 m), and a used-up one goes with 0x058D
// and a state starting with 4, but only while in range: about one out of range nothing comes at all, so a cube taken then
// would stay for good. On the way back the server announces again each one that's still there, by the time you're about
// 113 m from it; so an out-of-range cube that your own positions keep within 100 m for 3 s without that is gone
// (Approached). A cube is known by its code. Units are cm, like PlayerPositions.
// ponytail: only the codes of the cubes recorded so far, the Hidden Cube (11 Nov 2026) and the Large Hidden Cube that
// needs 5 keys (2 Dec 2026: the same 0x3436 and range, in at 92-111 m, out at 127-134 m); add others as recordings show
// them, after checking their range (a code with a 60 m range would have its cubes dropped at 100 m before they're
// announced).
internal static class HiddenCubes
{
    // OutOfRangeSince: when the server last said it left your range (null while in range); NearSince: when your own
    // positions came within 100 m of it since then (null while not).
    public readonly record struct Cube(int EntityId, int Code, Vector3 Position, long SeenAtMilliseconds, long? OutOfRangeSince = null, long? NearSince = null);

    // 13 m inside a cube's range, and 3 s: the server's announce came within 0.4 s of a first own position that deep
    // (1,533 announces), and a single stale own position (an aura renewal repeating a place up to 20 s old) can't drop one.
    private const float GoneCheckCentimeters = 100 * 100;
    private const long GoneAfterMilliseconds = 3_000;
    private const int LargeCode = 1_301_466;
    private static readonly int[] Codes = [1_301_199, LargeCode];
    private static readonly Lock Gate = new();
    private static readonly Dictionary<int, Cube> ByEntity = [];

    public static bool IsCube(int code) => Array.IndexOf(Codes, code) >= 0;

    // A Large Hidden Cube: the cube frame and the map show it apart.
    public static bool IsLarge(int code) => code == LargeCode;

    public static void Saw(int entityId, int code, Vector3 position, long atMilliseconds)
    {
        if (!IsCube(code))
            return;

        lock (Gate)
            ByEntity[entityId] = new Cube(entityId, code, position, atMilliseconds);
    }

    public static void Remove(int entityId)
    {
        lock (Gate)
            ByEntity.Remove(entityId);
    }

    // Out of your range (0x3536 state 1): from now on it may be taken without a word.
    public static void LeftRange(int entityId, long atMilliseconds)
    {
        lock (Gate)
        {
            if (ByEntity.TryGetValue(entityId, out var cube))
                ByEntity[entityId] = cube with { OutOfRangeSince = atMilliseconds, NearSince = null };
        }
    }

    // Your own position, as your auras and the other frames that say where you stand bring it
    // (PacketParseContext.FixOwnPosition): an out-of-range cube it has kept within 100 m for 3 s, without a 0x3436 (Saw
    // puts it back in range), is gone. A position farther off starts the 3 s anew.
    // ponytail: stale renewals 3 s apart, each near the cube, would drop it (never seen: they came singly); start anew on
    // long gaps between own positions if that ever shows.
    public static void Approached(Vector3 ownPosition, long atMilliseconds)
    {
        lock (Gate)
        {
            if (ByEntity.Count == 0)
                return;

            foreach (var cube in ByEntity.Values.ToArray())
            {
                if (cube.OutOfRangeSince is null)
                    continue;

                if (Vector3.Distance(ownPosition, cube.Position) > GoneCheckCentimeters)
                {
                    if (cube.NearSince is not null)
                        ByEntity[cube.EntityId] = cube with { NearSince = null };
                }
                else if (cube.NearSince is not { } since)
                    ByEntity[cube.EntityId] = cube with { NearSince = atMilliseconds };
                else if (atMilliseconds - since >= GoneAfterMilliseconds)
                    ByEntity.Remove(cube.EntityId);
            }
        }
    }

    public static void CopyTo(List<Cube> destination)
    {
        lock (Gate)
        {
            destination.Clear();
            destination.AddRange(ByEntity.Values);
        }
    }

    // On a new map objects come anew, under new ids.
    public static void Clear()
    {
        lock (Gate)
            ByEntity.Clear();
    }
}
