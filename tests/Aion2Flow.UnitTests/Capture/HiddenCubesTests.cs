using System.Numerics;
using Cloris.Aion2Flow.Capture;
using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.SceneRuntime;
using Cloris.Aion2Flow.Tests.Support;

using static Cloris.Aion2Flow.Tests.Capture.TransportTestData;

namespace Cloris.Aion2Flow.Tests.Capture;

// A Hidden Cube taken while you're out of its range: the server says nothing then, so it stayed listed for good. It does
// say when a cube leaves your range (0x3536 state 1) and announces one that's still there again on the way back (0x3436),
// so an out-of-range cube that your own positions keep within 100 m for 3 s without that is gone (the recording
// cubes_collected_not_updated of 1 Dec 2026, checked over 48 recordings).
[Collection(CaptureStoresCollection.Name)]
public sealed class HiddenCubesTests
{
    private const int Cube = 1_301_199, LargeCube = 1_301_466;
    private static readonly Vector3 Spot = new(40_000, 50_000, 1_000);
    // A renewal (0x2b38) of the local player's (891) aura from the Valkron run, after the opcode: standing at (37882.67,
    // 57886.727, 41307), the last 12 bytes.
    private static readonly byte[] Renewal = Convert.FromHexString("FB061335578F600AE2040000000000002E153DAEA1010000FB060FEFA7090102ACFA1347BA1E6247005B2147");

    [Fact]
    public void An_Out_Of_Range_Cube_Not_Announced_Again_Within_100_M_For_3_S_Is_Gone()
    {
        HiddenCubes.Clear();
        try
        {
            HiddenCubes.Saw(1, Cube, Spot, 1_000);
            // In range all along, 50 m off: never checked.
            HiddenCubes.Saw(2, Cube, Spot + new Vector3(5_000, 0, 0), 1_000);
            // Out of range, then announced again: in range once more.
            HiddenCubes.Saw(3, Cube, Spot, 1_000);
            HiddenCubes.LeftRange(1, 2_000);
            HiddenCubes.LeftRange(3, 2_000);
            HiddenCubes.Saw(3, Cube, Spot, 2_500);

            HiddenCubes.Approached(Spot + new Vector3(0, 10_100, 0), 3_000);
            HiddenCubes.Approached(Spot + new Vector3(0, 9_000, 0), 4_000);
            HiddenCubes.Approached(Spot + new Vector3(0, 2_000, 0), 6_999);
            Assert.Equal([1, 2, 3], Ids());
            // Off past 100 m in between: the 3 s start anew.
            HiddenCubes.Approached(Spot + new Vector3(0, 20_000, 0), 7_000);
            HiddenCubes.Approached(Spot, 8_000);
            HiddenCubes.Approached(Spot, 10_999);
            Assert.Equal([1, 2, 3], Ids());
            HiddenCubes.Approached(Spot, 11_000);
            Assert.Equal([2, 3], Ids());
        }
        finally
        {
            HiddenCubes.Clear();
        }
    }

    // Through the capture: you (0x4a36), the cube 50 m east of where your aura renewal puts you (0x3436), out of range
    // (0x3536 01 01), then that renewal (0x2b38) again and again: gone 3 s after the first one within 100 m.
    [Fact]
    public void The_Capture_Drops_A_Cube_Taken_Out_Of_Range_From_Your_Own_Auras()
    {
        const long at = 1_795_000_000_000;
        HiddenCubes.Clear();
        try
        {
            var scene = new SceneLiveReadModel();
            using var processor = new PacketStreamProcessor(SceneSinkFactory.CreateForLive(scene)(), null);
            var connection = new TcpConnection(1, 2, 3, 4);
            // An HP update first, as the stream is only picked up at an opcode it knows.
            Assert.True(processor.AppendAndProcess(BuildLengthPrefixedEnvelope(Convert.FromHexString("14008D93A101020100" + "76EEA20000000000")), in connection, at));
            processor.AppendAndProcess(BuildLengthPrefixedEnvelope(BuildFrame(0x4a, 0x36, [0xfb, 0x06])), in connection, at + 100);
            processor.AppendAndProcess(BuildLengthPrefixedEnvelope(Spawn(new Vector3(42_882.67f, 57_886.727f, 41_307f))), in connection, at + 200);
            processor.AppendAndProcess(BuildLengthPrefixedEnvelope(OwnRenewal(0)), in connection, at + 300);
            Assert.Equal([32_762], Ids());

            processor.AppendAndProcess(BuildLengthPrefixedEnvelope(BuildFrame(0x35, 0x36, [0xfa, 0xff, 0x01, 0x01, 0x01, 0x00])), in connection, at + 1_000);
            Assert.Equal((at + 1_000, (long?)null), Single());
            processor.AppendAndProcess(BuildLengthPrefixedEnvelope(OwnRenewal(1)), in connection, at + 2_000);
            Assert.Equal((at + 1_000, at + 2_000), Single());
            processor.AppendAndProcess(BuildLengthPrefixedEnvelope(OwnRenewal(2)), in connection, at + 4_900);
            Assert.Equal([32_762], Ids());
            processor.AppendAndProcess(BuildLengthPrefixedEnvelope(OwnRenewal(3)), in connection, at + 5_000);
            Assert.Empty(Ids());
        }
        finally
        {
            HiddenCubes.Clear();
        }
    }

    // The Large Hidden Cube of the game update of 2 Dec 2026 (5 keys to open) comes like the Hidden Cube, with the same
    // 0x3436 within the same range (2 recordings): kept like it, and known apart by its code.
    [Fact]
    public void A_Large_Cube_Is_Kept_And_Known_Apart()
    {
        HiddenCubes.Clear();
        try
        {
            Assert.True(PacketObjectHandler.TryReadSpawn(Spawn(Spot, LargeCube), out var entityId, out var code, out var position));
            HiddenCubes.Saw(entityId, code, position, 1_000);
            HiddenCubes.Saw(2, Cube, Spot, 1_000);

            Assert.Equal([2, 32_762], Ids());
            Assert.Equal((LargeCube, true, false), (code, HiddenCubes.IsLarge(code), HiddenCubes.IsLarge(Cube)));
        }
        finally
        {
            HiddenCubes.Clear();
        }
    }

    // That renewal a few cm farther east each time: the capture drops a packet repeated within 2 s as a mirror of the first.
    private static byte[] OwnRenewal(int centimetres)
    {
        var body = (byte[])Renewal.Clone();
        var x = BitConverter.ToSingle(body, body.Length - 12);
        BitConverter.TryWriteBytes(body.AsSpan(body.Length - 12), x + centimetres);
        return BuildFrame(0x2b, 0x38, body);
    }

    // The one cube kept: since when out of range, since when within 100 m.
    private static (long?, long?) Single()
    {
        var cubes = new List<HiddenCubes.Cube>();
        HiddenCubes.CopyTo(cubes);
        var cube = Assert.Single(cubes);
        return (cube.OutOfRangeSince, cube.NearSince);
    }

    private static int[] Ids()
    {
        var cubes = new List<HiddenCubes.Cube>();
        HiddenCubes.CopyTo(cubes);
        return [.. cubes.Select(static cube => cube.EntityId).Order()];
    }

    // The cube of the 11 Nov 2026 recording (HiddenCubeFinderTests), put where the test needs it, with the code it needs.
    private static byte[] Spawn(Vector3 position, int code = Cube)
    {
        var body = Convert.FromHexString(
            "fa ff 01 04 00 cf da 13 00 6c 0f a5 47 74 36 39 48 00 6c 51 46 00 00 00 00 00 50 20 43 01 01 01 7b 44 29 cc a1 01 00 00 00 00 00 00 00 00 00 00 30 9f 28 93 07 00 00".Replace(" ", ""));
        BitConverter.TryWriteBytes(body.AsSpan(5), code);
        BitConverter.TryWriteBytes(body.AsSpan(9), position.X);
        BitConverter.TryWriteBytes(body.AsSpan(13), position.Y);
        BitConverter.TryWriteBytes(body.AsSpan(17), position.Z);
        return BuildFrame(0x34, 0x36, body);
    }
}
