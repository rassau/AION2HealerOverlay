using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.SceneRuntime;
using Cloris.Aion2Flow.Tests.Support;

using static Cloris.Aion2Flow.Tests.Capture.TransportTestData;

namespace Cloris.Aion2Flow.Tests.Capture;

// What the game tells of the world bosses' times (WorldBossTimes), on made-up messages of the recorded ones' layout. The store
// is the process's, so the class runs apart from the others that parse frames (CaptureStoresCollection).
[Collection(CaptureStoresCollection.Name)]
public sealed class WorldBossTimesTests
{
    private const long Now = 1_798_653_600_000;

    // Each boss's place, whether it's up and its time, past where an up one stands and the byte with every eighth boss; what
    // follows the list isn't read. Nothing of one that was refused, is cut off, or has places of another map or a time that
    // isn't one.
    [Fact]
    public void A_List_Gives_Each_Boss()
    {
        (bool, long)[] bosses = [.. Enumerable.Range(0, 10).Select(static i => (i % 3 == 0, i == 3 ? 0 : Now + i * 60_000L))];
        var list = List(1110, bosses);
        var report = WorldBossTimes.Read([.. list, 1, 2, 3], Now)!;
        Assert.Equal((1110u, Now), (report.Map, report.ReadAt));
        Assert.Equal(bosses.Select(static (boss, i) => new WorldBossSeen(111001 + i, boss.Item1, boss.Item2)), report.Bosses);
        Assert.Empty(WorldBossTimes.Read(List(23, []), Now)!.Bosses);

        Assert.Null(WorldBossTimes.Read(List(1110, bosses, result: 15214), Now));
        Assert.Null(WorldBossTimes.Read(list.AsSpan(..^1), Now));
        Assert.Null(WorldBossTimes.Read(List(1110, bosses, places: 22), Now));
        Assert.Null(WorldBossTimes.Read(List(1110, [(false, 12_345)]), Now));
        Assert.Null(WorldBossTimes.Read([], Now));
    }

    // Only as the stream brings them (as the join requests): not inside another frame's body, nor in a packet that isn't whole
    // frames. The Abyss's entry window tells both layers' next artifact siege, one that isn't open none; in the Abyss a message
    // tells one layer's.
    [Fact]
    public void The_Parser_Reads_Them_As_The_Stream_Brings_Them()
    {
        try
        {
            WorldBossTimes.Clear();
            using var parser = new PacketFrameParser(SceneSinkFactory.CreateForLive(new SceneLiveReadModel())(), null, null, new PacketPlayerGroupState());
            var list = BuildFrame(0x01, 0x91, List(20, [(true, 0), (false, Now)]));
            Parse(BuildFrame(0x2a, 0x38, list));
            Parse([0x00, .. list, .. PacketTransportCodec.Pattern]);
            Assert.Null(WorldBossTimes.Newest);
            Parse(list);
            var newest = WorldBossTimes.Newest!;
            Assert.Equal((20u, Now), (newest.Map, newest.ReadAt));
            Assert.Equal([new WorldBossSeen(2001, true, 0), new WorldBossSeen(2002, false, Now)], newest.Bosses);

            Parse(BuildFrame(0x07, 0xe3, [0, 0, 2, .. Siege(2001, next: 0), .. Siege(1001, Now + 60_000)]));
            Assert.Equal((Now + 60_000, 0L), WorldBossTimes.Sieges);
            Parse(BuildFrame(0x05, 0xe3, Siege(2001, Now + 120_000)));
            Assert.Equal((Now + 60_000, Now + 120_000), WorldBossTimes.Sieges);
            // One cut off, and one of something else.
            Parse(BuildFrame(0x05, 0xe3, Siege(1001, Now + 180_000)[..^1]));
            Parse(BuildFrame(0x05, 0xe3, Siege(3001, Now + 180_000)));
            Assert.Equal((Now + 60_000, Now + 120_000), WorldBossTimes.Sieges);

            // The hourly events: an invasion that opens, as it does or in the list after a login; not one that has begun or is over,
            // nor the festival's games.
            Parse(BuildFrame(0x01, 0x60, Event(210101, state: 1, Now)));
            Parse(BuildFrame(0x01, 0x60, Event(220101, state: 2, Now)));
            Parse(BuildFrame(0x01, 0x60, Event(220101, state: 1, Now)[..^1]));
            Parse(BuildFrame(0x01, 0x60, [0, .. Event(220101, state: 0, Now)[1..5], .. new byte[8]]));
            Assert.Null(WorldBossTimes.Invasion);
            Parse(BuildFrame(0x01, 0x60, Event(220101, state: 1, Now)));
            Assert.Equal(new InvasionSeen(1, Now), WorldBossTimes.Invasion);
            Parse(BuildFrame(0x00, 0x60, [2, .. Event(300002, state: 2, Now), .. Event(220301, state: 1, Now + 1)]));
            Assert.Equal(new InvasionSeen(3, Now + 1), WorldBossTimes.Invasion);
            Parse(BuildFrame(0x00, 0x60, [0]));
            Assert.Equal(new InvasionSeen(3, Now + 1), WorldBossTimes.Invasion);

            // An Elyos' one. The server's clock comes with the round trip echo only: no other message tells it.
            WorldBossTimes.Clear();
            Parse(BuildFrame(0x01, 0x60, Event(120202, state: 1, Now + 2)));
            Assert.Equal(new InvasionSeen(2, Now + 2), WorldBossTimes.Invasion);
            Assert.InRange(WorldBossTimes.Now, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - 60_000, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            Parse(BuildFrame(0x03, 0x36, [0, 0, .. BitConverter.GetBytes(1_000UL << 24), .. BitConverter.GetBytes(Now + 3_000)]));
            Assert.InRange(WorldBossTimes.Now, Now + 3_000, Now + 63_000);

            void Parse(byte[] packet) => parser.ParsePacketEntry(packet, new TcpConnection(1, 2, 3, 4), new PacketProcessingTimestamp(Now, 0), 1);
        }
        finally
        {
            WorldBossTimes.Clear();
        }
    }

    // The game's own map window is open (build 161): what comes only then, on your home map, also refused as asked for too soon, or a
    // list a second after the one before, whichever map it's of, also one that can't be read. Not one of another length, nor a list
    // at its own pace, or two at once after a lag. The pace goes by the capture's clock.
    [Fact]
    public void The_Games_Open_Map_Window_Shows()
    {
        var seen = 0;
        WorldBossTimes.MapWindowSeen += Count;
        try
        {
            WorldBossTimes.Clear();
            byte[] map = [0, 0, .. BitConverter.GetBytes(1110)], window = [.. map, 2, .. new byte[42]], list = List(20, [(false, Now)]);
            using var parser = new PacketFrameParser(SceneSinkFactory.CreateForLive(new SceneLiveReadModel())(), null, null, new PacketPlayerGroupState());
            Parse(0x0c, window, 0);
            Assert.Equal((1, (WorldBossReport?)null), (seen, WorldBossTimes.Newest));
            Parse(0x01, list, 10);
            Parse(0x01, list, 1_060);
            Assert.Equal(2, seen);
            Assert.Equal((1, 1, 1), (Seen(0x0c, window, 1_200), Seen(0x0c, [.. map, 0], 2_400), Seen(0x0c, [23, 0, 0, 0, 0, 0, 0], 3_400)));
            Assert.Equal((0, 0), (Seen(0x0c, window[..^1], 4_600), Seen(0x0c, [], 4_600)));

            Assert.Equal((0, 0, 1, 1), (Seen(0x01, list, 10_000), Seen(0x01, list, 13_000), Seen(0x01, list, 14_050), Seen(0x01, list, 15_100)));
            Assert.Equal((1, 1, 0, 0), (Seen(0x01, List(1011, [(false, Now)], places: 21013), 15_900), Seen(0x01, list, 16_790), Seen(0x01, list, 21_900), Seen(0x01, list, 21_920)));

            void Parse(byte opcode, byte[] body, long at) =>
                parser.ParsePacketEntry(BuildFrame(opcode, 0x91, body), new TcpConnection(1, 2, 3, 4), new PacketProcessingTimestamp(Now + at, 0), 1);
        }
        finally
        {
            WorldBossTimes.MapWindowSeen -= Count;
            WorldBossTimes.Clear();
        }

        void Count() => seen++;

        int Seen(byte opcode, byte[] body, long at)
        {
            seen = 0;
            WorldBossTimes.Observe(opcode, 0x91, body, Now, Now + at);
            return seen;
        }
    }

    // [u16 result][u32 map][varint count], then each boss: [u8 up][varint place][3 x f32, only of one that's up][u8 with every
    // eighth][u64 time]. places: the map their numbers are of, when not the list's.
    internal static byte[] List(uint map, (bool Up, long Time)[] bosses, ushort result = 0, uint? places = null)
    {
        using var body = new MemoryStream();
        using var writer = new BinaryWriter(body);
        writer.Write(result);
        writer.Write(map);
        writer.Write7BitEncodedInt(bosses.Length);
        for (var i = 0; i < bosses.Length; i++)
        {
            writer.Write(bosses[i].Up);
            writer.Write7BitEncodedInt((int)(places ?? map) * 100 + 1 + i);
            if (bosses[i].Up)
                foreach (var at in (float[])[1_234.5f, -678.25f, 90f])
                    writer.Write(at);
            if (i % 8 == 0)
                writer.Write((byte)0xff);
            writer.Write(bosses[i].Time);
        }

        return body.ToArray();
    }

    // [u8 3][varint event][u8 1 open to join, 2 begun][u64 when it opened][u64 since when it's so][u64 until when].
    internal static byte[] Event(int id, byte state, long start)
    {
        using var body = new MemoryStream();
        using var writer = new BinaryWriter(body);
        writer.Write((byte)3);
        writer.Write7BitEncodedInt(id);
        writer.Write(state);
        writer.Write(start);
        writer.Write(state == 1 ? start : start + 180_000);
        writer.Write(state == 1 ? start + 180_000 : start + 780_000);
        return body.ToArray();
    }

    // [u8 open][u32 1001 the lower Abyss, 2001 the middle one][u8][u8][u64 the last siege's end][u64 the next one's start, only
    // of one that's open].
    internal static byte[] Siege(uint abyss, long next)
    {
        using var body = new MemoryStream();
        using var writer = new BinaryWriter(body);
        writer.Write(next != 0);
        writer.Write(abyss);
        writer.Write((ushort)0x0101);
        writer.Write(next == 0 ? 0L : next - 432_000_000);
        if (next != 0)
            writer.Write(next);
        return body.ToArray();
    }
}
