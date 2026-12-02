using System.Numerics;
using Cloris.Aion2Flow.Capture;
using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.Protocol.Packets;
using Cloris.Aion2Flow.SceneRuntime;
using Cloris.Aion2Flow.Tests.Support;

using static Cloris.Aion2Flow.Tests.Capture.TransportTestData;

namespace Cloris.Aion2Flow.Tests.Capture;

// The NPCs in sight (NpcSight) as the capture keeps them for the pet farming frame: where they came into sight (0x4136),
// their moves, their deaths, leaving sight (0x4236) and a map arrival, laid out as recorded (1 Dec 2026).
[Collection(CaptureStoresCollection.Name)]
public sealed class NpcSightTests
{
    // The boss Tiere (2320810, entity 25454) coming into sight on 6 Nov 2026 (Packet4136ParserTests), as a whole frame: after
    // the code a flags byte (00), 02, then x, y, z and the heading (30.9°).
    private static readonly byte[] TiereBody = Convert.FromHexString(
        "EEC6010C2200AA6923000002ABF881460C8B844600541C470080F741001601E0ECDD09E0ECDD09640000006400000000000000000000000000000000");
    private static readonly byte[] TiereSpawn = BuildFrame(0x41, 0x36, TiereBody);
    private static readonly Vector3 TiereAt = new(16_636.333984375f, 16_965.5234375f, 40_020f);
    // Vakron's spawn (UnidentifiedBossHelperTests), heading 357.2°.
    private const string VakronSpawn = "E5014136CFB5020C3000AC69230000020A3A18C75EC6B8C600D958470098B24300FE01B0FDA70DB0FDA70D640000006400000000000000000000000000000000000000A8DE0000A8DE000001000000000000000000000000000000000000000603110181969800FFFFFFFFFFFFFFFF8075D52ABB030000CFB50201080A3A18C75EC6B8C600D95847110284969800FFFFFFFFFFFFFFFF8075D52ABB030000CFB502010A3A18C75EC6B8C600D958471103E11CB700FFFFFFFFFFFFFFFF8075D52ABB030000CFB502010A3A18C75EC6B8C600D95847060046000000FF4D0F00FFE84F1F00";

    [Fact]
    public void A_Spawn_Says_Where_The_Npc_Stands()
    {
        Assert.True(Packet4136Parser.TryParse(TiereSpawn, out var tiere));
        Assert.Equal((25_454, (int?)2_320_810, (Vector3?)TiereAt, (int?)20_412_000), (tiere.EntityId, tiere.NpcCode, tiere.Position, tiere.CurrentHp));

        Assert.True(Packet4136Parser.TryParse(Convert.FromHexString(VakronSpawn), out var vakron));
        Assert.Equal((39_631, (int?)2_320_812, (Vector3?)new Vector3(-38_970.0390625f, -23_651.18359375f, 55_513f)), (vakron.EntityId, vakron.NpcCode, vakron.Position));

        // A heading past 360° is no spawn's: no place.
        var turned = TiereBody.ToArray();
        BitConverter.GetBytes(400f).CopyTo(turned, 3 + 3 + 4 + 2 + 12);
        Assert.True(Packet4136Parser.TryParse(BuildFrame(0x41, 0x36, turned), out var off));
        Assert.Null(off.Position);
    }

    // The flags byte (00, 40 or 08 after the code) puts the HP pair where it is: 08 has 12 more bytes after the heading,
    // and frames of today's lengths (112 after the id, here Tiere's made up so) had their HP lost; a frame of the length the
    // reader went by before (106, modes 05 20 00) with flags 00 has it in the usual place.
    [Fact]
    public void The_Flags_Byte_Says_Where_The_Hp_Is()
    {
        byte[] Spawn(byte flags, int extra, int length)
        {
            List<byte> body = [0xEE, 0xC6, 0x01, 0x05, 0x20, 0x00, 0xAA, 0x69, 0x23, 0x00, flags, 0x02, .. TiereBody[12..28], .. new byte[extra], 0x00, 0x16, 0x01,
                0xE0, 0xEC, 0xDD, 0x09, 0xE0, 0xEC, 0xDD, 0x09, 0x64, 0x00, 0x00, 0x00, 0x64, 0x00, 0x00, 0x00];
            body.AddRange(new byte[length + 3 - body.Count]);
            return BuildFrame(0x41, 0x36, [.. body]);
        }

        Assert.True(Packet4136Parser.TryParse(Spawn(0x08, 12, 112), out var extended));
        Assert.Equal(((int?)20_412_000, (Vector3?)TiereAt), (extended.CurrentHp, extended.Position));
        Assert.True(Packet4136Parser.TryParse(Spawn(0x00, 0, 106), out var plain));
        Assert.Equal(((int?)20_412_000, (Vector3?)TiereAt), (plain.CurrentHp, plain.Position));
        Assert.True(Packet4136Parser.TryParse(Spawn(0x00, 12, 112), out var misplaced));
        Assert.Null(misplaced.CurrentHp);
    }

    // The level after the HP pair's gauge (Packet4136Parser.ReadLevel), laid out as creatures came on 1-2 Dec 2026 (a made-up
    // id at Tiere's place): a Shadow Spider (2400031: 50 HP, a second pair of 0/0, the list [2, 1]) says 1, a Moss Crab
    // (2400363: 119,700 HP, 100/100, [1]) 32. Unknown (0) where the layout differs: a list of 4 as bosses carry, no
    // 01 00 00 00, a frame cut short in the level, Tiere's (nothing after the zeros) and Vakron's (03 where 00 belongs). The
    // capture keeps it in NpcSight, for the map frame's Calibrate.
    [Fact]
    public void A_Spawn_Says_The_Creatures_Level()
    {
        static byte[] Spawn(int code, byte[] hpPair, byte[] secondPair, byte[] list, int level, int one = 1) =>
            BuildFrame(0x41, 0x36, [0xC1, 0xB8, 0x02, 0x05, 0x20, 0x00, .. BitConverter.GetBytes(code), 0x00, 0x02, .. TiereBody[12..28], 0x00, 0x16, 0x01, .. hpPair,
                0x64, 0x00, 0x00, 0x00, 0x64, 0x00, 0x00, 0x00, .. new byte[16], .. secondPair, .. BitConverter.GetBytes(one), .. new byte[16], 0x06, 0x00, .. list, 0x00,
                .. BitConverter.GetBytes(level), 0x8E, 0x9E, 0x13, 0xDF, 0x00]);
        static (int? MaxHp, int Level) Read(byte[] frame)
        {
            Assert.True(Packet4136Parser.TryParse(frame, out var parsed));
            return (parsed.MaxHp, parsed.Level);
        }

        byte[] crabHp = [0x94, 0xA7, 0x07, 0x94, 0xA7, 0x07], full = [0x64, 0x00, 0x00, 0x00, 0x64, 0x00, 0x00, 0x00];
        var spider = Spawn(2_400_031, [0x32, 0x32], new byte[8], [0x02, 0x01], 1);
        Assert.Equal(((int?)50, 1), Read(spider));
        Assert.Equal(((int?)119_700, 32), Read(Spawn(2_400_363, crabHp, full, [0x01], 32)));
        Assert.Equal(0, Read(Spawn(2_400_363, crabHp, full, [0x06, 0x01, 0xCE, 0x5A], 32)).Level);
        Assert.Equal(0, Read(Spawn(2_400_363, crabHp, full, [0x01], 32, one: 0)).Level);
        Assert.Equal(0, Read(spider[..^6]).Level);
        Assert.Equal(0, Read(TiereSpawn).Level);
        Assert.Equal(0, Read(Convert.FromHexString(VakronSpawn)).Level);

        NpcSight.Clear();
        try
        {
            using var parser = new PacketFrameParser(SceneSinkFactory.CreateForLive(new SceneLiveReadModel())(), null, null, new PacketPlayerGroupState());
            Assert.True(Parse(parser, spider, 1_796_036_000_000));
            var alive = new List<NpcSight.Npc>();
            NpcSight.CopyAlive(null, alive);
            Assert.Equal((2_400_031, 1), (Assert.Single(alive).Code, alive[0].Level));
        }
        finally
        {
            NpcSight.Clear();
        }
    }

    // As the capture runs it: in sight from the spawn, moved by its moves (0x1A37: flags, a byte, x, y, z), dead with HP 0
    // (0x008D) or the kill message (0x048D), its corpse still in sight; gone with 0x4236, which still counts as not
    // parsed; a spawn with HP 0 is a corpse; all gone at a map arrival. A move of someone not in sight as an NPC (a player) adds nothing.
    [Fact]
    public void The_Capture_Keeps_The_Npcs_In_Sight()
    {
        NpcSight.Clear();
        try
        {
            using var parser = new PacketFrameParser(SceneSinkFactory.CreateForLive(new SceneLiveReadModel())(), null, null, new PacketPlayerGroupState());
            var alive = new List<NpcSight.Npc>();
            var tiere = new HashSet<int> { 2_320_810 };
            const long at = 1_796_036_000_000;

            Assert.True(Parse(parser, TiereSpawn, at));
            NpcSight.CopyAlive(tiere, alive);
            Assert.Equal((25_454, TiereAt, at), (Assert.Single(alive).EntityId, alive[0].Position, alive[0].AtMilliseconds));

            var moved = TiereAt + new Vector3(250, -100, 0);
            Assert.True(Parse(parser, BuildFrame(0x1a, 0x37, [0xEE, 0xC6, 0x01, 0x00, 0x00, .. Xyz(moved)]), at + 1_000));
            Assert.True(Parse(parser, BuildFrame(0x1a, 0x37, [0x9B, 0x23, 0x00, 0x00, .. Xyz(moved)]), at + 1_000));
            NpcSight.CopyAlive(tiere, alive);
            Assert.Equal((moved, at + 1_000), (Assert.Single(alive).Position, alive[0].AtMilliseconds));
            Assert.False(NpcSight.TryGetCode(4_507, out _));

            Assert.True(Parse(parser, BuildFrame(0x00, 0x8d, [0xEE, 0xC6, 0x01, 0x02, 0x01, 0x00, .. new byte[8]]), at + 2_000));
            NpcSight.CopyAlive(tiere, alive);
            Assert.Empty(alive);
            Assert.True(NpcSight.TryGetCode(25_454, out var corpse));
            Assert.Equal(2_320_810, corpse);

            Assert.False(Parse(parser, BuildFrame(0x42, 0x36, [0xEE, 0xC6, 0x01, 0x00, 0x03]), at + 6_000));
            Assert.False(NpcSight.TryGetCode(25_454, out _));

            // Its spawn with current HP 0 (the varint at 31-34): a corpse coming into sight. One without a place on that id
            // (heading 400°) is something else, no creature of that code.
            Assert.True(Parse(parser, BuildFrame(0x41, 0x36, [.. TiereBody[..31], 0x00, .. TiereBody[35..]]), at + 6_500));
            NpcSight.CopyAlive(tiere, alive);
            Assert.Empty(alive);
            Assert.True(NpcSight.TryGetCode(25_454, out _));
            var placeless = TiereBody.ToArray();
            BitConverter.GetBytes(400f).CopyTo(placeless, 24);
            Parse(parser, BuildFrame(0x41, 0x36, placeless), at + 6_600);
            Assert.False(NpcSight.TryGetCode(25_454, out _));

            // NPC 52404 killed by player 4507 ("Abcd"; KillPacketTests).
            NpcSight.Saw(52_404, 2_400_809, TiereAt, at, dead: false);
            Assert.True(Parse(parser, Convert.FromHexString("16048DB49903620704019B2300090441626364"), at + 7_000));
            NpcSight.CopyAlive(new HashSet<int> { 2_400_809 }, alive);
            Assert.Empty(alive);

            // A new map (0xf84e, MapArrivalTests): nothing in sight from the old one.
            Assert.True(Parse(parser, TiereSpawn, at + 8_000));
            Assert.True(Parse(parser, Convert.FromHexString("1EF84E00000000D20400E640468040B7C600E0AC43030000000000"), at + 9_000));
            Assert.False(NpcSight.TryGetCode(25_454, out _));
            Assert.False(NpcSight.TryGetCode(52_404, out _));
        }
        finally
        {
            NpcSight.Clear();
        }
    }

    // A spawn on an id in sight is another creature now (ids are reused): its code and place, alive again.
    [Fact]
    public void A_Reused_Id_Is_The_New_Creature()
    {
        NpcSight.Clear();
        try
        {
            NpcSight.Saw(25_454, 2_400_809, Vector3.Zero, 1_000, dead: false);
            NpcSight.Died(25_454);
            NpcSight.Saw(25_454, 2_400_819, TiereAt, 2_000, dead: false);
            var alive = new List<NpcSight.Npc>();
            NpcSight.CopyAlive(new HashSet<int> { 2_400_809, 2_400_819 }, alive);
            Assert.Equal((2_400_819, TiereAt), (Assert.Single(alive).Code, alive[0].Position));
        }
        finally
        {
            NpcSight.Clear();
        }
    }

    // Without codes every living NPC in sight (the map frame's Calibrate), none of the dead; an empty set of codes none.
    [Fact]
    public void Without_Codes_Every_Living_Npc_Is_Copied()
    {
        NpcSight.Clear();
        try
        {
            NpcSight.Saw(25_454, 2_400_809, Vector3.Zero, 1_000, dead: false);
            NpcSight.Saw(25_455, 2_400_819, TiereAt, 1_000, dead: false);
            NpcSight.Saw(25_456, 2_400_819, TiereAt, 1_000, dead: true);
            var alive = new List<NpcSight.Npc>();

            NpcSight.CopyAlive(null, alive);
            Assert.Equal([25_454, 25_455], alive.Select(static npc => npc.EntityId).Order());
            NpcSight.CopyAlive(new HashSet<int>(), alive);
            Assert.Empty(alive);
        }
        finally
        {
            NpcSight.Clear();
        }
    }

    private static bool Parse(PacketFrameParser parser, byte[] frame, long at) =>
        parser.ParsePacketEntry(frame, new TcpConnection(1, 2, 3, 4), new PacketProcessingTimestamp(at, 0), 1);

    private static byte[] Xyz(Vector3 position) =>
        [.. BitConverter.GetBytes(position.X), .. BitConverter.GetBytes(position.Y), .. BitConverter.GetBytes(position.Z)];
}
