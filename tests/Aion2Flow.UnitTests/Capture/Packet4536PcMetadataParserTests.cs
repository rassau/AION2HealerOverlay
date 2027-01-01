using Cloris.Aion2Flow.Protocol.Packets;

using static Cloris.Aion2Flow.Tests.Capture.TransportTestData;

namespace Cloris.Aion2Flow.Tests.Capture;

public sealed class Packet4536PcMetadataParserTests
{
    // A spawn (made-up name) that ends right after its class code: TryParse threw ArgumentOutOfRangeException for it, on
    // the capture thread too, where candidate streams are classified.
    [Fact]
    public void A_Spawn_Cut_Right_After_The_Class_Code_Is_Rejected()
    {
        byte[] body = [0x01, 0x07, 0x04, .. "Abcd"u8, 0x05, 0x00, 0x00, 0x00];

        Assert.False(Packet4536PcMetadataParser.TryParse(BuildFrame(0x45, 0x36, body), out _));

        // With the faction byte it parses as before.
        Assert.True(Packet4536PcMetadataParser.TryParse(BuildFrame(0x45, 0x36, [.. body, 0x01]), out var spawn));
        Assert.Equal(1, spawn.EntityId);
        Assert.Equal("Abcd", spawn.Nickname);
        Assert.Equal(5, spawn.ClassCode);
        Assert.Equal(1, spawn.FactionCode);
    }

    // A spawn's lasting auras (made-up bytes): only the spawned player's (100) at level 2 or more count, not another
    // caster's (101) at 18 nor their own at 1.
    [Fact]
    public void A_Spawn_Gives_The_Players_Own_Passive_Levels()
    {
        byte[] packet = [0x01, 0x02, .. Aura(177_300_001, caster: 100, level: 16), .. Aura(177_200_001, caster: 101, level: 18), .. Aura(177_100_001, caster: 100, level: 1)];
        var into = new (uint Effect, int Level)[16];

        Assert.Equal(1, Packet4536PcMetadataParser.ReadPassiveLevels(packet, 100, into));
        Assert.Equal((177_300_001u, 16), into[0]);
        Assert.Equal(0, Packet4536PcMetadataParser.ReadPassiveLevels([0x01, 0x02, 0x03], 100, into));

        // A full `into` ends the scan.
        byte[] two = [.. Aura(177_300_001, caster: 100, level: 16), .. Aura(177_100_001, caster: 100, level: 12)];
        Assert.Equal(2, Packet4536PcMetadataParser.ReadPassiveLevels(two, 100, into));
        Assert.Equal(1, Packet4536PcMetadataParser.ReadPassiveLevels(two, 100, into.AsSpan(0, 1)));
    }

    // Where a player stands as they come into sight (made-up name, real headers): kind, flags and a byte, then x, y, z and
    // the heading. In the Abyss and the PvP boss fights a byte (1 or 2) comes before the flags; a spawn whose position
    // makes no sense (a layout not seen yet) gives none.
    [Theory]
    [InlineData("0280D2")]
    [InlineData("0200D2")]
    [InlineData("0188D2")]
    [InlineData("0201C0D6")]
    [InlineData("020288D2")]
    [InlineData("010140D6")]
    public void A_Spawn_Says_Where_The_Player_Stands(string header)
    {
        var spawn = Spawn(header, x: -27_599.76f, y: 36_944.22f, z: 35_235f, heading: 256.5f);

        Assert.True(Packet4536PcMetadataParser.TryParse(BuildFrame(0x45, 0x36, spawn), out var parsed));
        Assert.Equal(new System.Numerics.Vector3(-27_599.76f, 36_944.22f, 35_235f), parsed.Position);
    }

    [Theory]
    [InlineData(-2.0735963e28f, 256.5f)]
    [InlineData(35_235f, 1.0e32f)]
    [InlineData(35_235f, -90f)]
    [InlineData(float.NaN, 256.5f)]
    public void A_Spawn_Whose_Position_Makes_No_Sense_Gives_None(float z, float heading)
    {
        Assert.True(Packet4536PcMetadataParser.TryParse(BuildFrame(0x45, 0x36, Spawn("0201C0D6", -27_599.76f, 36_944.22f, z, heading)), out var parsed));
        Assert.Null(parsed.Position);
    }

    // A spawn in a PvP area whose flags (0x88) carry the header extension, 12 bytes more, here ending in a negative float:
    // read with the PvP byte as the flags, the extension wasn't skipped and the walk stepped over the server id
    // (made-up server 1001, legion "Wxyz").
    [Fact]
    public void A_Pvp_Spawn_Gives_The_Players_Server_And_Legion()
    {
        byte[] spawn = [.. Spawn("020288D2", -27_599.76f, 36_944.22f, 35_235f, 256.5f),
            .. BitConverter.GetBytes(0f), .. BitConverter.GetBytes(0f), .. BitConverter.GetBytes(-1f),
            0xE9, 0x03, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0xE9, 0x03, 0x04, .. "Wxyz"u8, 0x01, 0x00, 0x00, 0x00];

        Assert.True(Packet4536PcMetadataParser.TryParse(BuildFrame(0x45, 0x36, spawn), out var parsed));
        Assert.Equal(1001, parsed.OriginServerId);
        Assert.Equal("Wxyz", parsed.LegionName);
    }

    // A player's side in PvP areas (made-up name, real headers): the byte between the kind and the flags, as the name's
    // prefix 0x17 says (every Abyss and PvP boss spawn); with 0x07 (battlefields, PvE) there's none, the position read as
    // before.
    [Theory]
    [InlineData("0201C0D6", 0x17, 1)]
    [InlineData("020288D2", 0x17, 2)]
    [InlineData("0201C0D6", 0x07, 0)]
    [InlineData("020288D2", 0x07, 0)]
    public void A_Pvp_Spawn_Says_The_Players_Side(string header, int prefix, int side)
    {
        var spawn = Spawn(header, x: -27_599.76f, y: 36_944.22f, z: 35_235f, heading: 256.5f, prefix: (byte)prefix);

        Assert.True(Packet4536PcMetadataParser.TryParse(BuildFrame(0x45, 0x36, spawn), out var parsed));
        Assert.Equal(side, parsed.Side);
        Assert.Equal(new System.Numerics.Vector3(-27_599.76f, 36_944.22f, 35_235f), parsed.Position);
    }

    // A spawn's end (made-up tails of the recordings' shapes, after 40 bytes of spawn): [21 f4 cb 1f][pet 1172][grade]
    // [combat power][00 00 00 00][state], with a byte before the combat power, or a u32 before it and a byte after the
    // state. A grade outside 1-19 or no marker gives nothing, a combat power under 10,000 only the grade.
    [Theory]
    [InlineData("21F4CB1F94040000050000007AEF02000000000001", 0, 5, 192_378)]
    [InlineData("21F4CB1F9404000005000000077AEF02000000000001", 0, 5, 192_378)]
    [InlineData("21F4CB1F9404000003000000E110000071300600000000000200", 0, 3, 405_617)]
    [InlineData("21F4CB1F94040000000000007AEF02000000000001", 0, 0, 0)]
    [InlineData("21F4CB1F94040000140000007AEF02000000000001", 0, 0, 0)]
    [InlineData("21F5CB1F94040000050000007AEF02000000000001", 0, 0, 0)]
    [InlineData("21F4CB1F94040000050000000F2700000000000001", 0, 5, 0)]
    // The marker counts in the last 64 bytes only: 64 from the end gives the grade (the combat power can't be there), 65
    // nothing.
    [InlineData("21F4CB1F94040000050000007AEF02000000000001", 44, 5, 0)]
    [InlineData("21F4CB1F94040000050000007AEF02000000000001", 45, 0, 0)]
    public void The_Spawns_End_Holds_The_Abyss_Rank_And_Combat_Power(string tail, int after, int rank, int combatPower) =>
        Assert.Equal((rank, combatPower), Packet4536PcMetadataParser.ReadRank([.. new byte[40], .. Convert.FromHexString(tail), .. new byte[after]]));

    // A player's gear score (the user's wish, 16 Dec 2026) from the one block [character number][n][n x (stat id, value)]
    // [level][0][gear score] in their spawn (made-up bytes amid filler): with 4 stats or 5, at a lower level too. A second
    // block that fails a check (as the 31 strangers' false ones: odd stat ids, gear score 0) leaves the real one; two that
    // pass, none, or the one off in a check (another server on top, bits 32-47 set, ids out of order, level 61, gear score
    // 4,000) give nothing.
    [Theory]
    [InlineData("four", 2_860)]
    [InlineData("five", 2_860)]
    [InlineData("low", 850)]
    [InlineData("false second", 2_860)]
    [InlineData("two", 0)]
    [InlineData("none", 0)]
    [InlineData("server", 0)]
    [InlineData("middle", 0)]
    [InlineData("order", 0)]
    [InlineData("level", 0)]
    [InlineData("gear", 0)]
    public void A_Spawn_Gives_The_Players_Gear_Score_From_Its_One_Block(string shape, int gearScore)
    {
        const long number = 0x0900_0000_0003_1234;
        ushort[] four = [7, 21, 33, 150], five = [7, 21, 33, 150, 402];
        var block = shape switch
        {
            "five" => GearBlock(number, five, 45, 2_860),
            "low" => GearBlock(number, four, 30, 850),
            "none" => [],
            "server" => GearBlock(999L << 48 | 0x3_1234, four, 45, 2_860),
            "middle" => GearBlock(number | 1L << 32, four, 45, 2_860),
            "order" => GearBlock(number, [7, 33, 21, 150], 45, 2_860),
            "level" => GearBlock(number, four, 61, 2_860),
            "gear" => GearBlock(number, four, 45, 4_000),
            _ => GearBlock(number, four, 45, 2_860),
        };
        var second = shape switch
        {
            "false second" => GearBlock(number, [600, 633], 45, 0),
            "two" => GearBlock(number, five, 45, 2_860),
            _ => [],
        };

        Assert.Equal(gearScore, Packet4536PcMetadataParser.ReadGearScore(BuildFrame(0x45, 0x36, [.. new byte[30], .. block, .. new byte[20], .. second, .. new byte[40]]), out var level, out var server));
        Assert.Equal(gearScore == 0 ? (0, 0) : (shape == "low" ? 30 : 45, 0x0900), (level, server));
    }

    // A spawn cut in its header, also right after the PvP byte: no position, and nothing thrown on the capture thread.
    [Theory]
    [InlineData("02")]
    [InlineData("0201")]
    [InlineData("0201C0D6CFBAFB47")]
    public void A_Spawn_Cut_In_Its_Header_Gives_No_Position(string header)
    {
        byte[] spawn = [0x01, 0x07, 0x04, .. "Abcd"u8, 0x05, 0x00, 0x00, 0x00, 0x02, .. Convert.FromHexString(header)];

        Assert.True(Packet4536PcMetadataParser.TryParse(BuildFrame(0x45, 0x36, spawn), out var parsed));
        Assert.Null(parsed.Position);
    }

    // Whose server it is when a place a byte before or after it looks like one too (the recordings' shapes, 1 Jan 2027, made-up names):
    // 2314 was read as 2562, which no server is, or as 2561 before a legion, which was missed then; 2304 stays what it is.
    [Theory]
    [InlineData("020A091011", 2314, "")]
    [InlineData("00090B111010", 2304, "")]
    [InlineData("010A09100000000000" + "0A0904" + "5778797A" + "01000000", 2314, "Wxyz")]
    public void A_Spawn_Gives_The_Server_The_Player_Is_On(string identity, int server, string legion)
    {
        byte[] spawn = [.. Spawn("0200D2", -27_599.76f, 36_944.22f, 35_235f, 256.5f), .. Convert.FromHexString(identity), .. Aura(177_300_001, caster: 1, level: 16)];

        Assert.True(Packet4536PcMetadataParser.TryParse(BuildFrame(0x45, 0x36, spawn), out var parsed));
        Assert.Equal((server, legion), (parsed.OriginServerId, parsed.LegionName));
    }

    // Entity 1, the name's prefix, "Abcd", class 5, faction 2, then the header and the position.
    private static byte[] Spawn(string header, float x, float y, float z, float heading, byte prefix = 0x07) =>
        [0x01, prefix, 0x04, .. "Abcd"u8, 0x05, 0x00, 0x00, 0x00, 0x02, .. Convert.FromHexString(header),
            .. BitConverter.GetBytes(x), .. BitConverter.GetBytes(y), .. BitConverter.GetBytes(z), .. BitConverter.GetBytes(heading)];

    // [u64 character number][n][n x (u16 stat id, i32 value)][u32 level][u32 0][u32 gear score].
    internal static byte[] GearBlock(long number, ushort[] ids, int level, int gearScore)
    {
        List<byte> block = [.. BitConverter.GetBytes(number), (byte)ids.Length];
        foreach (var id in ids)
            block.AddRange([.. BitConverter.GetBytes(id), .. BitConverter.GetBytes(1_000 + id)]);
        block.AddRange([.. BitConverter.GetBytes(level), 0, 0, 0, 0, .. BitConverter.GetBytes(gearScore)]);
        return [.. block];
    }

    private static byte[] Aura(uint effect, byte caster, byte level) =>
        [.. BitConverter.GetBytes(effect), 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0x80, 0x75, 0xd5, 0x2a, 0xbb, 0x03, 0x00, 0x00, caster, level, 0x00];
}
