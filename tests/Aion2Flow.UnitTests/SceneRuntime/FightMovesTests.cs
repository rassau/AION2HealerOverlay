using System.Numerics;
using Cloris.Aion2Flow.SceneRuntime;
using Cloris.Aion2Flow.SceneRuntime.Observation;
using Cloris.Aion2Flow.SceneRuntime.Stores;

namespace Cloris.Aion2Flow.Tests.SceneRuntime;

// The MVP frame's moves of a boss fight (FightMoves), read from a scene's journal and its mechanic events as live: each
// player's perfect dodges, how far they moved and whether they died. The fight runs from 10 s to 40 s of the scene; the
// players are made up.
public sealed class FightMovesTests
{
    private static readonly DateTimeOffset Started = new(2026, 12, 7, 20, 0, 0, TimeSpan.Zero);
    private const int Abcd = 300, Efgh = 301, Ijkl = 302, Mnop = 303, Qrst = 304, Boss = 900, Add = 901;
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

    // A player's perfect dodges inside the fight (PerfectDodge), each once: one dodge is its target and marker, however many
    // hits it caught and from whom; records without a marker are a dodge each. Not counted: a hit on an invulnerability
    // skill (another effect), a mode-56 record of one's own invulnerability (even with the dodge's effect), evades, dodges
    // before or after the fight, and the boss dodging (no player).
    [Fact]
    public void Perfect_Dodges_Count_Once_Each_Inside_The_Fight()
    {
        var (scene, _) = CreateScene();
        var mechanics = new MechanicStore();
        Immune(mechanics, Boss, Abcd, 15_000, marker: 7_001);
        Immune(mechanics, Boss, Abcd, 15_050, marker: 7_001);
        Immune(mechanics, Add, Abcd, 15_100, marker: 7_001);
        Immune(mechanics, Boss, Abcd, 20_000, marker: 7_002);
        Immune(mechanics, Boss, Abcd, 25_000, marker: 0);
        Immune(mechanics, Boss, Abcd, 25_500, marker: 0);
        Immune(mechanics, Boss, Abcd, 30_000, marker: 7_003, effect: 100_031);
        Immune(mechanics, Abcd, Abcd, 31_000, marker: 7_004, outcome: CombatWireOutcomeKind.ActiveSkillInvincible);
        Evade(mechanics, Boss, Abcd, 32_000, evades: 3);
        Immune(mechanics, Boss, Abcd, 5_000, marker: 7_005);
        Immune(mechanics, Boss, Abcd, 45_000, marker: 7_006);
        Immune(mechanics, Boss, Efgh, 35_000, marker: 7_001);
        Immune(mechanics, Abcd, Boss, 36_000, marker: 9_001);

        var moves = FightMoves.Read(scene.Owner.CreateLiveTimelineSegment(), mechanics.FreezeEventSegment(), From, To, [Abcd, Efgh, Ijkl],
            TestContext.Current.CancellationToken);

        Assert.Equal([4, 1, 0], ((int[])[Abcd, Efgh, Ijkl]).Select(player => moves[player].PerfectDodges));
        Assert.False(moves.ContainsKey(Boss));
    }

    // The test above builds its mechanic records by hand. A 0x0538 link record sent through a scene (sink, DomainEventApplier,
    // MechanicStore) keeps what PerfectDodge reads: outcome, body effect and marker on the observation, the packet rule on the
    // mechanic. So the playback's test (mechanic and event key) agrees with the one the MVP card and the details use.
    [Fact]
    public void A_Link_Record_Through_A_Scene_Keeps_What_Perfect_Dodge_Reads()
    {
        using var scene = new SceneTestHarness();
        Link(scene, PerfectDodge.EffectRawId, marker: 501, at: 1_000);
        Link(scene, 100_031, marker: 502, at: 1_100);
        _ = scene.CreateSnapshot();

        var records = scene.Owner.Mechanics.Events;
        Assert.Equal(2, records.Count);
        Assert.All(records, static entry => Assert.Equal(PerfectDodge.Is(entry.Observation), PerfectDodge.Is(entry.Mechanic, entry.EventKey)));
        var dodge = Assert.Single(records, static entry => PerfectDodge.Is(entry.Observation));
        Assert.Equal(501, dodge.Observation.Marker);

        // As PacketCombatHandler builds it: the boss's hit on Abcd, who was immune.
        static void Link(SceneTestHarness scene, uint effect, int marker, long at)
        {
            var link = new CombatWireObservation
            {
                SkillCode = 1_003, BodyResourceEffectRef = ResourceEffectRef.FromRaw(effect), AttemptCount = 1, DetailRaw = Boss, Marker = marker, Type = 48,
                Modifiers = DamageModifiers.Invincible, OutcomeKind = CombatWireOutcomeKind.PeriodicLinkInvincible
            };
            scene.AppendCombatWireObservation(Boss, Abcd, in link, timestamp: at);
        }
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

    // An attack whose attempts the target evaded, as the combat store's mechanics keep it.
    private static void Evade(MechanicStore store, int source, int target, long atMilliseconds, int evades)
    {
        var observation = new CombatWireObservation { SkillCode = 1_003, AttemptCount = evades, Modifiers = DamageModifiers.Evade };
        var mechanic = new CombatMechanicOccurrence(DamageModifiers.Evade, 0, evades, evades, 0, 0, 0,
            CombatResolutionTrace.FromPacket(CombatPacketRule.DirectValue, default, default));
        store.Apply(source, target, in observation, in mechanic, atMilliseconds, 0, new RawPacketReference(0x0438, 64, 0));
    }

    // A hit on a target the game showed immune, as PacketCombatHandler builds it: a 0x0538 link record (a perfect dodge with
    // the dodge aura's effect and its instance as the marker), or with ActiveSkillInvincible a mode-56 record.
    private static void Immune(MechanicStore store, int source, int target, long atMilliseconds, int marker, uint effect = PerfectDodge.EffectRawId,
        CombatWireOutcomeKind outcome = CombatWireOutcomeKind.PeriodicLinkInvincible)
    {
        var link = outcome == CombatWireOutcomeKind.PeriodicLinkInvincible;
        var observation = new CombatWireObservation
        {
            SkillCode = 1_003, BodyResourceEffectRef = ResourceEffectRef.FromRaw(effect), AttemptCount = 1, Marker = marker, Type = link ? 48 : 56,
            Modifiers = DamageModifiers.Invincible, OutcomeKind = outcome
        };
        var mechanic = new CombatMechanicOccurrence(DamageModifiers.Invincible, 0, 1, 0, 1, 0, 0,
            CombatResolutionTrace.FromPacket(link ? CombatPacketRule.PeriodicLinkInvincible : CombatPacketRule.ActiveSkillInvincible, default, default));
        store.Apply(source, target, in observation, in mechanic, atMilliseconds, 0, new RawPacketReference(0x0538, 64, 0));
    }

    private static PacketObservationSource Source(double atSeconds, ushort opcode) =>
        new(Started.AddSeconds(atSeconds).ToUnixTimeMilliseconds(), 0, opcode, 0, 0, default);
}
