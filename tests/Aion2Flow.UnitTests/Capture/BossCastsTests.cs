using Cloris.Aion2Flow.Capture;
using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.SceneRuntime;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.SceneRuntime.Observation;
using Cloris.Aion2Flow.Tests.Support;
using Step = Cloris.Aion2Flow.Capture.Streams.BossCasts.Step;

using static Cloris.Aion2Flow.Tests.Capture.TransportTestData;

namespace Cloris.Aion2Flow.Tests.Capture;

// What the frame "Next mechanic" is told of the bosses' casts (BossCasts), from made-up frames in the recordings' shapes
// through the frame parser. BossCasts is one for all, so these run with the capture stores' tests, one after another.
[Collection(CaptureStoresCollection.Name)]
public sealed class BossCastsTests : IDisposable
{
    private const long At = 1_795_000_000_000;
    // "You" none of OwnPositionTests', which shares your place's store.
    private const int You = 7_901, Boss = 30_101, Helper = 30_102, Code = 2_300_290;
    private const int Breath = 1_803_120, Wave = 1_803_012;
    private readonly PacketFrameParser _parser;

    public BossCastsTests()
    {
        var sink = SceneSinkFactory.CreateForLive(new SceneLiveReadModel())();
        _parser = new PacketFrameParser(sink, null, null, new PacketPlayerGroupState { LocalPlayerId = You });
        sink.AppendNpcCode(new(At, 0, 0, 0, 1, default), Boss, Code);
        sink.AppendNpcKind(new(At, 0, 0, 0, 2, default), Boss, NpcKind.Boss);
        sink.AppendNpcHp(new(At, 0, 0, 0, 3, default), Boss, 505, 1_000);
    }

    public void Dispose()
    {
        BossCasts.Listen(null);
        _parser.Dispose();
    }

    // A boss's cast as it begins (0x0938) with its length, whomever and wherever it aims at, as it goes off (0x0238), as it's
    // broken off (0x0C38) and as it hits you (0x0438) with the damage; each with the boss, their code and HP.
    [Fact]
    public void Each_Step_Of_A_Boss_Cast_Is_Told()
    {
        BossCasts.Listen(new HashSet<int>());
        foreach (var target in new byte[] { 0, 1, 2, 3 })
            Assert.Equal([Told(Step.Begins, 2_333)], Tell(Begins(Boss, Breath, 2_333, target)));
        Assert.Equal([Told(Step.GoesOff, 0)], Tell(GoesOff(Boss, Breath)));
        Assert.Equal([Told(Step.Stops, 0)], Tell(BuildFrame(0x0c, 0x38, [.. Varint(Boss), 1, 0, .. BitConverter.GetBytes(Breath), 0])));
        Assert.Equal([Told(Step.HitsYou, 23_400)], Tell(Hits(Boss, You, Breath, 23_400)));

        static BossCasts.Cast Told(Step step, int value) => new(step, Boss, Code, IsBoss: true, Breath, At, value, 50.5);
    }

    // Not told: anything while no frame listens, a player's cast, a helper's, unless it's one of those asked for, which come
    // without being a boss's, and a hit on someone else or without damage. A helper's hit on you is.
    [Fact]
    public void Only_What_The_Frame_Asks_For_Is_Told()
    {
        Assert.Empty(Tell(Begins(Boss, Breath, 2_333, 2)));
        BossCasts.Listen(new HashSet<int> { Wave });
        Assert.Empty(Tell(Begins(7_902, 17_010_000, 1_000, 2)));
        Assert.Empty(Tell(Begins(Helper, Breath, 2_333, 2)));
        Assert.Empty(Tell(GoesOff(Helper, Breath)));
        Assert.Empty(Tell(Hits(Boss, 7_902, Breath, 23_400)));
        Assert.Empty(Tell(Hits(Boss, You, Breath, 0)));
        Assert.Equal([new BossCasts.Cast(Step.Begins, Helper, 0, IsBoss: false, Wave, At, 2_800, 100)], Tell(Begins(Helper, Wave, 2_800, 2)));
        Assert.Equal([new BossCasts.Cast(Step.HitsYou, Helper, 0, IsBoss: false, Breath, At, 500, 100)], Tell(Hits(Helper, You, Breath, 500)));

        // An NPC dead or out of sight, and a new map, where all are gone.
        NpcSight.Died(Helper);
        NpcSight.Left(Boss);
        NpcSight.Clear();
        Assert.Equal([(Step.Gone, Helper), (Step.Gone, Boss), (Step.Gone, 0)], Taken().Select(static cast => (cast.Step, cast.EntityId)));

        // Taken once, and nothing left over for the next frame that listens.
        Tell(GoesOff(Boss, Breath), take: false);
        BossCasts.Listen(new HashSet<int>());
        Assert.Empty(Taken());
    }

    private List<BossCasts.Cast> Tell(byte[] frame, bool take = true)
    {
        _parser.ParsePacketEntry(frame, new TcpConnection(1, 2, 3, 4), new PacketProcessingTimestamp(At, 0), 1);
        return take ? Taken() : [];
    }

    private static List<BossCasts.Cast> Taken()
    {
        List<BossCasts.Cast> casts = [];
        BossCasts.Take(casts);
        return casts;
    }

    // [caster][0][skill][level][target flags][target][4 bytes with 1][facing][x, y, z with 2][the cast's length in ms][the rest].
    private static byte[] Begins(int caster, int skill, int milliseconds, byte target) => BuildFrame(0x09, 0x38,
        [.. Varint(caster), 0, .. BitConverter.GetBytes(skill), 1, target, .. Varint(You), .. new byte[(target & 1) * 4], .. BitConverter.GetBytes(90f), .. new byte[(target & 2) * 6], .. Varint(milliseconds), 0, 0]);

    private static byte[] GoesOff(int caster, int skill) =>
        BuildFrame(0x02, 0x38, [.. Varint(caster), 0, .. BitConverter.GetBytes(skill), 1, 0, .. Varint(caster), .. BitConverter.GetBytes(90f), 0, 1, 0, .. Varint(1_500)]);

    // [target][layout 4: 8 bytes of effect][0][source][skill][marker][type][the effect][unknown][damage][0].
    private static byte[] Hits(int source, int target, int skill, int damage) =>
        BuildFrame(0x04, 0x38, [.. Varint(target), 4, 0, .. Varint(source), .. BitConverter.GetBytes(skill), 0x41, 2, 0xff, 0x2d, 0xbf, 0x0a, 1, 0, 0, 0, 1, .. Varint(damage), 0]);

    private static byte[] Varint(int value)
    {
        List<byte> bytes = [];
        for (; value >= 0x80; value >>= 7)
            bytes.Add((byte)(value | 0x80));
        bytes.Add((byte)value);
        return [.. bytes];
    }
}
