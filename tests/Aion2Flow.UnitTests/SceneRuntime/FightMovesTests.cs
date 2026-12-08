using System.Numerics;
using Cloris.Aion2Flow.SceneRuntime;
using Cloris.Aion2Flow.SceneRuntime.Observation;
using Cloris.Aion2Flow.SceneRuntime.Stores;

namespace Cloris.Aion2Flow.Tests.SceneRuntime;

// The MVP frame's moves of a boss fight (FightMoves), read from a scene's journal and its mechanic events as live: the evades
// of attacks on each player, how far they moved and whether they died. The fight runs from 10 s to 40 s of the scene; the
// players are made up.
public sealed class FightMovesTests
{
    private static readonly DateTimeOffset Started = new(2026, 12, 7, 20, 0, 0, TimeSpan.Zero);
    private const int Abcd = 300, Efgh = 301, Ijkl = 302, Mnop = 303, Qrst = 304, Boss = 900;
    private const long From = 10_000, To = 40_000;
    private const ushort Move = 0x0E37, Renewal = 0x2B38, Direct = 0x008D, PartyStatus = 0x1B92, ForceStatus = 0x2B96;

    // Abcd walks 10 m steps (20 m), jumps 60 m in a second (a teleport: nothing, the walk goes on from there, 10 m more),
    // dies, lies there 50 m from where they get up again (the release: nothing) and walks 10 m more: 40 m. Before the fight
    // they stood 50 m off, which doesn't count. Efgh stands still within a metre or so: 0 m, known.
    [Fact]
    public void Distance_Counts_Moves_Past_The_Noise_And_Leaves_Out_Teleports_And_Deaths()
    {
        var (scene, sink) = CreateScene();
        At(sink, 5, Abcd, -50, 0);
        At(sink, 10, Abcd, 0, 0);
        At(sink, 11, Abcd, 10, 0);
        At(sink, 12, Abcd, 20, 0);
        At(sink, 13, Abcd, 80, 0);
        At(sink, 14, Abcd, 90, 0);
        Hp(sink, 15, Abcd, 0);
        At(sink, 16, Abcd, 140, 0);
        Hp(sink, 20, Abcd, 5_000);
        At(sink, 30, Abcd, 140, 0);
        At(sink, 31, Abcd, 150, 0);
        At(sink, 10, Efgh, 0, 0);
        At(sink, 11, Efgh, 1, 0);
        At(sink, 12, Efgh, 0, 1);
        At(sink, 13, Efgh, 1, 1);

        var moves = Read(scene, [Abcd, Efgh]);

        Assert.Equal(40, moves[Abcd].Meters!.Value, 3);
        Assert.True(moves[Abcd].Died);
        Assert.Equal(((double?)0, false), (moves[Efgh].Meters, moves[Efgh].Died));
    }

    // A renewal's position (0x2B38) is where they stood up to seconds before: counted, a runner would go back and forth.
    // Its positions alone are none.
    [Fact]
    public void Renewal_Positions_Do_Not_Count()
    {
        var (scene, sink) = CreateScene();
        At(sink, 10, Abcd, 0, 0);
        At(sink, 11, Abcd, 30, 0, Renewal);
        At(sink, 12, Abcd, 2, 0);
        At(sink, 13, Abcd, 30, 0, Renewal);
        At(sink, 11, Efgh, 0, 0, Renewal);
        At(sink, 13, Efgh, 30, 0, Renewal);

        var moves = Read(scene, [Abcd, Efgh]);

        Assert.Equal((double?)0, moves[Abcd].Meters);
        Assert.Null(moves[Efgh].Meters);
    }

    // The evades of attacks on a player inside the fight: not those before or after it, not their own attacks the boss
    // evaded, not immune hits.
    [Fact]
    public void Evades_Count_For_Whom_They_Missed_Inside_The_Fight()
    {
        var (scene, _) = CreateScene();
        var mechanics = new MechanicStore();
        Evade(mechanics, Boss, Abcd, 15_000, evades: 2);
        Evade(mechanics, Boss, Abcd, 39_000, evades: 1);
        Evade(mechanics, Boss, Abcd, 50_000, evades: 4);
        Evade(mechanics, Boss, Abcd, 5_000, evades: 8);
        Evade(mechanics, Abcd, Boss, 20_000, evades: 3);
        Evade(mechanics, Boss, Abcd, 25_000, evades: 0, invincibles: 2);
        Evade(mechanics, Boss, Efgh, 25_000, evades: 1);

        var moves = FightMoves.Read(scene.Owner.CreateLiveTimelineSegment(), mechanics.FreezeEventSegment(), From, To, [Abcd, Efgh, Ijkl],
            TestContext.Current.CancellationToken);

        Assert.Equal([3, 1, 0], ((int[])[Abcd, Efgh, Ijkl]).Select(player => moves[player].Evades));
    }

    // Without a position of theirs in the fight the distance is unknown (not 0): before it and after it don't count. One
    // position is a known 0.
    [Fact]
    public void No_Position_In_The_Fight_Is_Unknown()
    {
        var (scene, sink) = CreateScene();
        At(sink, 5, Abcd, 0, 0);
        At(sink, 45, Abcd, 100, 0);
        At(sink, 20, Ijkl, 0, 0);

        var moves = Read(scene, [Abcd, Efgh, Ijkl]);

        Assert.Equal([null, null, (double?)0], ((int[])[Abcd, Efgh, Ijkl]).Select(player => moves[player].Meters));
    }

    // Died: HP 0 at any moment of the fight, also lying dead as it starts. A death and revive before it doesn't count, nor a
    // death after it; without HP no one died.
    [Fact]
    public void Dead_At_Any_Time_In_The_Fight_Counts_As_Died()
    {
        var (scene, sink) = CreateScene();
        Hp(sink, 5, Abcd, 0);
        Hp(sink, 8, Abcd, 9_000);
        Hp(sink, 5, Efgh, 0);
        Hp(sink, 5, Ijkl, 9_000);
        Hp(sink, 20, Ijkl, 0);
        Hp(sink, 25, Ijkl, 9_000);
        Hp(sink, 5, Mnop, 9_000);
        Hp(sink, 45, Mnop, 0);

        var moves = Read(scene, [Abcd, Efgh, Ijkl, Mnop, Qrst]);

        Assert.Equal([false, true, true, false, false], ((int[])[Abcd, Efgh, Ijkl, Mnop, Qrst]).Select(player => moves[player].Died));
    }

    // Party and force status still showing the HP from before (a 0 a second after a direct update showed them alive) is
    // passed over, as for the meter's deaths: no death. One 2 s or more after the last direct update counts.
    [Fact]
    public void Party_Status_Still_Showing_The_Hp_From_Before_Is_No_Death()
    {
        var (scene, sink) = CreateScene();
        Hp(sink, 15, Abcd, 9_000);
        sink.AppendNpcHp(Source(16, PartyStatus), Abcd, 0, 10_000);
        sink.AppendNpcHp(Source(19, PartyStatus), Abcd, 9_000, 10_000);
        Hp(sink, 15, Efgh, 9_000);
        sink.AppendNpcHp(Source(18, ForceStatus), Efgh, 0, 10_000);

        var moves = Read(scene, [Abcd, Efgh]);

        Assert.Equal((false, true), (moves[Abcd].Died, moves[Efgh].Died));
    }

    private static (SceneLiveReadModel Scene, IRuntimeObservationSink Sink) CreateScene()
    {
        var scene = new SceneLiveReadModel(Started);
        return (scene, SceneSinkFactory.CreateForLive(scene)());
    }

    private static Dictionary<int, FightMoves.Moves> Read(SceneLiveReadModel scene, int[] players) =>
        FightMoves.Read(scene.Owner.CreateLiveTimelineSegment(), default, From, To, players, TestContext.Current.CancellationToken);

    // A position in metres on the map's plane (the journal keeps cm).
    private static void At(IRuntimeObservationSink sink, double atSeconds, int entityId, float x, float y, ushort opcode = Move) =>
        sink.AppendPosition(Source(atSeconds, opcode), entityId, new Vector3(x * 100, y * 100, 0));

    private static void Hp(IRuntimeObservationSink sink, double atSeconds, int entityId, long hp) =>
        sink.AppendNpcHp(Source(atSeconds, Direct), entityId, hp, 10_000);

    // An attack whose attempts the target evaded (or was immune to), as the combat store's mechanics keep it.
    private static void Evade(MechanicStore store, int source, int target, long atMilliseconds, int evades, int invincibles = 0)
    {
        var modifiers = (evades > 0 ? DamageModifiers.Evade : DamageModifiers.None) | (invincibles > 0 ? DamageModifiers.Invincible : DamageModifiers.None);
        var observation = new CombatWireObservation { SkillCode = 1_003, AttemptCount = evades + invincibles, Modifiers = modifiers };
        var mechanic = new CombatMechanicOccurrence(modifiers, 0, evades + invincibles, evades, invincibles, 0, 0,
            CombatResolutionTrace.FromPacket(CombatPacketRule.DirectValue, default, default));
        store.Apply(source, target, in observation, in mechanic, atMilliseconds, 0, new RawPacketReference(0x0438, 64, 0));
    }

    private static PacketObservationSource Source(double atSeconds, ushort opcode) =>
        new(Started.AddSeconds(atSeconds).ToUnixTimeMilliseconds(), 0, opcode, 0, 0, default);
}
