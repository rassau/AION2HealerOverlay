using System.Buffers.Binary;
using System.Text;
using Cloris.Aion2Flow.Protocol.Packets;

using static Cloris.Aion2Flow.Tests.Capture.TransportTestData;

namespace Cloris.Aion2Flow.Tests.Capture;

// The player's character number from the own-character packet (Packet3336NicknameParser.ReadCharacterNumber). It has no
// fixed place, so it's found by the record around it: [current map, instance, current map again, 4 bytes, a saved place's
// map, x, y, z][the number][current z][a 1], laid out as in the 128 own-character packets of 38 recordings (1 Dec 2026);
// name, numbers and places made up. The record's map and instance say where the player is. And the player's legion from
// the same packet (TryParse), found by its shape too.
public sealed class OwnCharacterNumberTests
{
    private const long Number = 0x0900_0000_0003_1234;
    // [entity][0x5f][3 bytes of flags][0x37][name][u16 server 2304][u32][faction], as the game sends it.
    internal static readonly byte[] Header = [0x2a, 0x5f, 0x91, 0xc1, 0x2a, 0x37, 4, .. Encoding.ASCII.GetBytes("Abcd"), .. BitConverter.GetBytes((ushort)2304), 0, 0, 0, 0, 0x01];

    // Found wherever the record sits: in the recordings its place moved by some 550 bytes.
    [Theory]
    [InlineData(0)]
    [InlineData(37)]
    [InlineData(551)]
    public void The_Number_Is_Read_By_The_Record_Around_It(int before) => Assert.Equal(Number, Read(Frame(Number, before)));

    // No number when not exactly one place fits: none, two, or the record off in one of its checks.
    [Theory]
    [InlineData("none")]
    [InlineData("two")]
    [InlineData("server")]
    [InlineData("map")]
    [InlineData("one")]
    [InlineData("place")]
    public void Not_Exactly_One_Fitting_Place_Gives_No_Number(string broken) =>
        Assert.Equal(0, Read(Frame(Number, records: broken switch { "none" => 0, "two" => 2, _ => 1 }, broken: broken)));

    // The legion [its number, the server's 2 bytes on top][length]["Qrst"] `at` bytes after the header (some 250 in the
    // recordings: 271-276 after the opcode, 3 Dec 2026) is read wherever it sits within 512 of them; none past that (where
    // the recordings had a record with the player's own name, some 2,200 bytes further on), with another server on top or
    // nothing under it, nor the player's own name ("Abcd").
    [Theory]
    [InlineData(250, 2304, 0x123L, "Qrst", "Qrst")]
    [InlineData(0, 2304, 0x123L, "Qrst", "Qrst")]
    [InlineData(600, 2304, 0x123L, "Qrst", "")]
    [InlineData(250, 2303, 0x123L, "Qrst", "")]
    [InlineData(250, 2304, 0L, "Qrst", "")]
    [InlineData(250, 2304, 0x123L, "Abcd", "")]
    public void The_Legion_Is_Read_By_Its_Shape_After_The_Header(int at, int server, long number, string name, string legion)
    {
        List<byte> body = [.. Header, .. new byte[at], .. BitConverter.GetBytes((long)server << 48 | number), (byte)name.Length, .. Encoding.ASCII.GetBytes(name)];
        body.AddRange(new byte[2_200]);
        Assert.True(Packet3336NicknameParser.TryParse(BuildFrame(0x33, 0x36, [.. body]), out var parsed));
        Assert.Equal(legion, parsed.LegionName);
    }

    // No legion in a packet without one: the character number's record (its number has the server on top too) isn't one.
    [Fact]
    public void A_Packet_Without_A_Legion_Gives_None()
    {
        Assert.True(Packet3336NicknameParser.TryParse(Frame(Number), out var parsed));
        Assert.Equal("", parsed.LegionName);
    }

    // The same record says where the player is (build 122): its current map and the 4 bytes after it, which copy of the map
    // (instance); nothing without a number, also when two places fit.
    [Theory]
    [InlineData(1, 1_110u, 4_188u)]
    [InlineData(0, 0u, 0u)]
    [InlineData(2, 0u, 0u)]
    public void The_Record_Says_Which_Map_And_Copy_Of_It_You_Are_In(int records, uint map, uint instance)
    {
        Read(Frame(Number, records: records), out var readMap, out var readInstance);
        Assert.Equal((map, instance), (readMap, readInstance));
    }

    // Your gear score (the user's wish, 16 Dec 2026): [level][gear score] right where the header ends, as in 150 of 150
    // own-character packets; none with the level outside 1-60 or the gear score outside 1-3,999, nor from a packet that
    // ends before it.
    [Theory]
    [InlineData(45, 2_860, true, 2_860)]
    [InlineData(30, 850, true, 850)]
    [InlineData(0, 2_860, true, 0)]
    [InlineData(61, 2_860, true, 0)]
    [InlineData(45, 4_000, true, 0)]
    [InlineData(45, 0, true, 0)]
    [InlineData(45, 2_860, false, 0)]
    public void Your_Gear_Score_Comes_Right_After_The_Header(int level, int gearScore, bool whole, int read)
    {
        byte[] body = [.. Header, .. BitConverter.GetBytes(level), .. BitConverter.GetBytes(gearScore)];
        var frame = BuildFrame(0x33, 0x36, whole ? [.. body, .. new byte[100]] : body[..^1]);
        Assert.True(Packet3336NicknameParser.TryParse(frame, out var parsed));
        Assert.Equal(read, Packet3336NicknameParser.ReadGearScore(frame, parsed.TailOffset));
    }

    // The flags before the name are three bytes whatever they are, never a number: the usual ones of a character on a map, the
    // Abyss Outland's, whose first byte would end a number, and those with the prefix 0x5e; without the marker right after
    // them it's another packet.
    [Theory]
    [InlineData("5F91C12A37", true)]
    [InlineData("5F81C1283F", true)]
    [InlineData("5F11800837", true)]
    [InlineData("5F13800837", true)]
    [InlineData("5E11800837", true)]
    [InlineData("5F0037", false)]
    [InlineData("5F9180C12A37", false)]
    [InlineData("4F91C12A37", false)]
    public void The_Name_Comes_After_Three_Bytes_Of_Flags(string preamble, bool read)
    {
        byte[] body = [0x2a, .. Convert.FromHexString(preamble), .. Header[6..], .. new byte[40]];
        Assert.Equal(read, Packet3336NicknameParser.TryParse(BuildFrame(0x33, 0x36, body), out var parsed));
        if (read)
            Assert.Equal((0x2a, "Abcd", 2304), (parsed.PlayerId, parsed.Nickname, parsed.OriginServerId));
    }

    private static long Read(byte[] frame) => Read(frame, out _, out _);

    private static long Read(byte[] frame, out uint map, out uint instance)
    {
        Assert.True(Packet3336NicknameParser.TryParse(frame, out var parsed));
        return Packet3336NicknameParser.ReadCharacterNumber(frame, parsed.TailOffset, out map, out instance);
    }

    // The header, filler, the records, then the rest of the packet (some 520 bytes in the recordings).
    internal static byte[] Frame(long number, int before = 100, int records = 1, string broken = "")
    {
        List<byte> body = [.. Header];
        body.AddRange(new byte[before]);
        for (var i = 0; i < records; i++)
            body.AddRange(Record(number, broken));
        body.AddRange(new byte[520]);
        return BuildFrame(0x33, 0x36, [.. body]);
    }

    // [current map][instance][current map][4 bytes][saved map][x][y][z][number][current z][1]; broken: which check fails.
    private static byte[] Record(long number, string broken)
    {
        var record = new byte[45];
        BinaryPrimitives.WriteUInt32LittleEndian(record, 1_110);
        BinaryPrimitives.WriteUInt32LittleEndian(record.AsSpan(4), 4_188);
        BinaryPrimitives.WriteUInt32LittleEndian(record.AsSpan(8), broken == "map" ? 1_111u : 1_110u);
        BinaryPrimitives.WriteUInt32LittleEndian(record.AsSpan(16), 1_001);
        BinaryPrimitives.WriteSingleLittleEndian(record.AsSpan(20), broken == "place" ? float.NaN : 61_250f);
        BinaryPrimitives.WriteSingleLittleEndian(record.AsSpan(24), -107_008f);
        BinaryPrimitives.WriteSingleLittleEndian(record.AsSpan(28), 4_120f);
        BinaryPrimitives.WriteInt64LittleEndian(record.AsSpan(32), broken == "server" ? number & 0xFFFF_FFFF_FFFF | 999L << 48 : number);
        BinaryPrimitives.WriteSingleLittleEndian(record.AsSpan(40), 4_200f);
        record[44] = broken == "one" ? (byte)0x02 : (byte)0x01;
        return record;
    }
}
