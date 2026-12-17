using Cloris.Aion2Flow.Capture;
using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.SceneRuntime;

using static Cloris.Aion2Flow.Tests.Capture.TransportTestData;

namespace Cloris.Aion2Flow.Tests.Capture;

// The own stat table (0x4936), its changes (0x4a36) and the stats tab built from it. The tables are the character's of
// 30 Nov 2026: histories/Full_Login_and_teleport with all gear on, and histories/striping_gear after taking all of it off
// (its 0x4936 plus every own 0x4a36 to the end). The expected numbers are the game's stats tab in screenshots of both.
// OwnStats is the process's, which replays clear as they start, and an own-character packet sets PetProgress' and
// GroupLeaves' own character: the class runs apart from the others that parse frames (CaptureStoresCollection).
[Collection(CaptureStoresCollection.Name)]
public sealed class OwnStatsTests
{
    [Fact]
    public void The_Table_Rebuilds_The_Stats_Tab_With_All_Gear_On()
    {
        var table = Table(WithGear);
        Assert.Equal(138, table.Count);
        Assert.False(table.IsTemplate);
        Assert.Equal((3010, 18909, 724, 122), (table.Attack, table.Defense, table.Accuracy, table.Evasion));
        Assert.Equal((784, 544, 583), (table.CriticalHit, table.CriticalHitResist, table.Block));
        Assert.Equal((23691, 4367), (table.MaxHp, table.MaxMp));
        Assert.Equal(0.888, table.CooldownFactor, 6);
        // The sub stats tab rounds to 0.1 %: Combat Speed 34 %, Move Speed 19.4 %, Damage Boost 14.2 %, Weapon Damage
        // Boost 11.2 %, Critical Damage Boost 30.2 %, PvE Damage Boost 15.6 %, Heal Boost 102.5 %, Perfect Chance 10.1 %,
        // Double Chance 10.4 %.
        Assert.Equal(0.3396, table.Fraction(StatIds.CombatSpeed), 6);
        Assert.Equal(0.1941, table.Fraction(StatIds.MoveSpeed), 6);
        Assert.Equal(0.1421, table.Fraction(StatIds.DamageBoost), 6);
        Assert.Equal(0.1125, table.Fraction(StatIds.WeaponDamageBoost), 6);
        Assert.Equal(0.3015, table.Fraction(StatIds.CriticalDamageBoost), 6);
        Assert.Equal(0.1555, table.Fraction(StatIds.PvEDamageBoost), 6);
        Assert.Equal(1.0251, table.Fraction(StatIds.HealBoost), 6);
        Assert.Equal(0.101, table.Fraction(StatIds.PerfectChance), 6);
        Assert.Equal(0.1037, table.Fraction(StatIds.DoubleChance), 6);
    }

    // The same character with no gear: what's left is the base, Daevanion, titles, wings, pets and Genus insight.
    [Fact]
    public void The_Table_Rebuilds_The_Stats_Tab_With_No_Gear()
    {
        var table = Table(WithoutGear);
        Assert.Equal((414, 3447, 404, 95), (table.Attack, table.Defense, table.Accuracy, table.Evasion));
        Assert.Equal((585, 508), (table.CriticalHit, table.CriticalHitResist));
        Assert.Equal((14903, 4091), (table.MaxHp, table.MaxMp));
        Assert.Equal(0.101, table.Fraction(StatIds.CombatSpeed), 6);
        Assert.Equal(0.049, table.Fraction(StatIds.MoveSpeed), 6);
    }

    // A change before any table is dropped, a change sets new values (a 0 removes the stat, as a table leaves zeros out),
    // an empty one keeps all, a new own id means no table until the next, and a table replaces everything. The arrival's
    // table stays as it came until the next one, with the own id it came for. The change is the ring coming off in
    // histories/Login_ring_off_and_on (42.4 s): its tooltip's Attack 88 + 72 + 12 + 3 + 3 = 178 and Defense
    // 212 + 184 + 24 + 258 = 678.
    [Fact]
    public void Changes_Apply_Onto_The_Last_Table_Until_The_Next()
    {
        OwnStats.Clear();
        OwnStats.Observe(0x4a, 0x36, RingOff);
        Assert.Null(OwnStats.Current);

        OwnStats.Observe(0x49, 0x36, TableFrame(WithGear));
        var withRing = OwnStats.Current!;
        Assert.Equal((6246, 138, 1787), (withRing.OwnId, withRing.Values.Count, withRing.Values[StatIds.GearAttack]));
        OwnStats.Observe(0x4a, 0x36, RingOff);
        var withoutRing = OwnStats.Current!;
        Assert.Equal(178, withRing[StatIds.GearAttack] - withoutRing[StatIds.GearAttack]);
        Assert.Equal(678, withRing[StatIds.GearDefense] - withoutRing[StatIds.GearDefense]);
        Assert.Equal(3010, withRing.Attack);
        Assert.True(withoutRing.Attack < withRing.Attack);
        Assert.Same(withRing, OwnStats.Arrival);

        OwnStats.Observe(0x4a, 0x36, ChangeFrame(6246));
        Assert.Same(withoutRing, OwnStats.Current);
        OwnStats.Observe(0x4a, 0x37, ChangeFrame(6246, (317, 1)));
        Assert.Same(withoutRing, OwnStats.Current);
        OwnStats.Observe(0x4a, 0x36, ChangeFrame(6246, (317, 0)));
        Assert.Equal((137, 0), (OwnStats.Current!.Count, OwnStats.Current[StatIds.GearAttack]));

        OwnStats.Observe(0x4a, 0x36, ChangeFrame(6247, (317, 1)));
        Assert.Null(OwnStats.Current);
        Assert.Null(OwnStats.Arrival);
        OwnStats.Observe(0x49, 0x36, TableFrame(WithoutGear));
        Assert.Equal(414, OwnStats.Current!.Attack);
        Assert.Same(OwnStats.Current, OwnStats.Arrival);
        Assert.Equal(6247, OwnStats.Arrival!.OwnId);
        OwnStats.Clear();
        Assert.Null(OwnStats.Current);
        Assert.Null(OwnStats.Arrival);
    }

    // As the capture runs it: the frame parser's dispatcher hands every frame to OwnStats, and a table counts as parsed.
    [Fact]
    public void The_Frame_Parser_Feeds_It()
    {
        OwnStats.Clear();
        using var parser = new PacketFrameParser(SceneSinkFactory.CreateForLive(new SceneLiveReadModel())(), null, null, new PacketPlayerGroupState());
        Assert.True(Parse(parser, TableFrame(WithGear)));
        Assert.Equal(3010, OwnStats.Current!.Attack);
        Assert.True(Parse(parser, RingOff));
        Assert.Equal(1609, OwnStats.Current![StatIds.GearAttack]);
        OwnStats.Clear();
    }

    // Only frames that fit the layout exactly are read: the upstream reading of 0x4936 (an entity id, a mode, a group
    // code) never fit, and a short or long frame is something else.
    [Fact]
    public void Frames_That_Do_Not_Fit_Exactly_Are_Not_Read()
    {
        var frame = TableFrame(WithGear);
        Assert.True(OwnStats.TryReadTable(frame, out var values));
        Assert.Equal(138, values.Count);
        Assert.False(OwnStats.TryReadTable(frame[..^1], out _));
        Assert.False(OwnStats.TryReadTable([.. frame, 0], out _));
        Assert.False(OwnStats.TryReadTable([.. frame[..4], 0x01, .. frame[5..]], out _));

        var change = ChangeFrame(6246, (317, 1609));
        Assert.True(OwnStats.TryReadChange(change, out var ownId, out var changes));
        Assert.Equal((6246, 1609), (ownId, changes[317]));
        Assert.False(OwnStats.TryReadChange(change[..^1], out _, out _));
        Assert.False(OwnStats.TryReadChange(ChangeFrame(0, (317, 1609)), out _, out _));

        // A battlefield's template has 62-64 ids.
        Assert.True(Table(WithGear[..124]).IsTemplate);
    }

    // Your combat power (0x5636; the user's wish, 16 Dec 2026): [combat power][0][another number][0], 16 bytes in all 229
    // frames of 35 recordings. A frame one byte short or long, a 0 that isn't, or no power is something else.
    [Fact]
    public void Only_A_Power_Frame_Of_16_Bytes_Gives_Your_Combat_Power()
    {
        Assert.True(OwnStats.TryReadCombatPower(PowerFrame(192_378), out var power));
        Assert.Equal(192_378, power);
        Assert.False(OwnStats.TryReadCombatPower(PowerFrame(192_378)[..^1], out _));
        Assert.False(OwnStats.TryReadCombatPower([.. PowerFrame(192_378), 0], out _));
        Assert.False(OwnStats.TryReadCombatPower(PowerFrame(192_378, second: 1), out _));
        Assert.False(OwnStats.TryReadCombatPower(PowerFrame(192_378, last: 1), out _));
        Assert.False(OwnStats.TryReadCombatPower(PowerFrame(0), out _));
    }

    // As the capture runs it, at log-in: your combat power comes before any id of yours (0x5636), is kept, and goes to you
    // with the own-character packet (0x3336, player 42 of OwnCharacterNumberTests' header, level 45 and gear score 2,860
    // right after it). One inside another frame's body is no frame of the stream: nothing. One as the stream brings it,
    // your id known, goes to you. Clear forgets the one kept. Checked in the scene, where the values are shown.
    [Fact]
    public void The_Frame_Parser_Gives_Your_Combat_Power_To_You()
    {
        const long at = 1_796_036_000_000;
        var scene = new SceneLiveReadModel();
        using var processor = new PacketStreamProcessor(SceneSinkFactory.CreateForLive(scene)(), null);
        var connection = new TcpConnection(1, 2, 3, 4);
        // An HP update first, as the stream is only picked up at an opcode it knows.
        Assert.True(processor.AppendAndProcess(BuildLengthPrefixedEnvelope(Convert.FromHexString("14008D93A101020100" + "76EEA20000000000")), in connection, at));

        processor.AppendAndProcess(BuildLengthPrefixedEnvelope(PowerFrame(192_378)), in connection, at + 100);
        processor.AppendAndProcess(BuildLengthPrefixedEnvelope(BuildFrame(0x33, 0x36, [.. OwnCharacterNumberTests.Header, .. BitConverter.GetBytes(45), .. BitConverter.GetBytes(2_860), .. new byte[100]])), in connection, at + 200);
        Assert.Equal((true, 192_378, 2_860), You());

        processor.AppendAndProcess(BuildLengthPrefixedEnvelope(BuildFrame(0x2a, 0x38, PowerFrame(250_000))), in connection, at + 300);
        Assert.Equal((true, 192_378, 2_860), You());
        processor.AppendAndProcess(BuildLengthPrefixedEnvelope(PowerFrame(193_004)), in connection, at + 400);
        Assert.Equal((true, 193_004, 2_860), You());
        OwnStats.Clear();
        Assert.Equal(0, OwnStats.CombatPower);

        (bool, int, int) You()
        {
            scene.CreateFrame();
            return scene.Owner.MetadataRegistry.TryGetPcMetadata(42, out var you) ? (you.IsLocalPlayer, you.CombatPower, you.GearScore) : default;
        }
    }

    private static byte[] PowerFrame(int combatPower, int second = 0, int last = 0) =>
        BuildFrame(0x56, 0x36, [.. BitConverter.GetBytes(combatPower), .. BitConverter.GetBytes(second), .. BitConverter.GetBytes(201_544), .. BitConverter.GetBytes(last)]);

    private static readonly byte[] RingOff = ChangeFrame(6246, (28, 1321), (199, 3062), (218, 9703), (255, 551), (307, 10127), (317, 1609));

    private static StatTable Table(int[] pairs) =>
        OwnStats.TryReadTable(TableFrame(pairs), out var values) ? new StatTable(values) : throw new InvalidDataException();

    private static bool Parse(PacketFrameParser parser, byte[] frame) =>
        parser.ParsePacketEntry(frame, new TcpConnection(1, 2, 3, 4), new PacketProcessingTimestamp(1_796_036_000_000, 0), 1);

    // [00 00][varint n][n x (u16 id, i32 value)][u32 id 193][u32 0], as a whole frame.
    private static byte[] TableFrame(int[] pairs)
    {
        List<byte> body = [0x00, 0x00, .. VarInt(pairs.Length / 2)];
        for (var i = 0; i < pairs.Length; i += 2)
            body.AddRange([.. BitConverter.GetBytes((ushort)pairs[i]), .. BitConverter.GetBytes(pairs[i + 1])]);
        body.AddRange([.. BitConverter.GetBytes(18679), 0, 0, 0, 0]);
        return BuildFrame(0x49, 0x36, [.. body]);
    }

    // [varint own id][varint n][n x (u16 id, i32 value)][u32 0][u32 0], as a whole frame.
    private static byte[] ChangeFrame(int ownId, params (int Id, int Value)[] changes)
    {
        List<byte> body = [.. VarInt(ownId), .. VarInt(changes.Length)];
        foreach (var (id, value) in changes)
            body.AddRange([.. BitConverter.GetBytes((ushort)id), .. BitConverter.GetBytes(value)]);
        body.AddRange(new byte[8]);
        return BuildFrame(0x4a, 0x36, [.. body]);
    }

    private static byte[] VarInt(int value)
    {
        Span<byte> bytes = stackalloc byte[5];
        Assert.True(PacketTransportCodec.TryWriteVarInt(value, bytes, out var length));
        return bytes[..length].ToArray();
    }

    // A table's (id, value) pairs as a dictionary (the rotation explorer's tests).
    internal static Dictionary<int, int> Values(int[] pairs) => Enumerable.Range(0, pairs.Length / 2).ToDictionary(i => pairs[2 * i], i => pairs[2 * i + 1]);

    // (id, value) pairs of the two tables, numbers only. With all gear on it is also the arrival table of
    // histories/Login_and_dummy_fight (the damage model's base, RotationTableTests).
    internal static readonly int[] WithGear =
    [
        1, 24, 2, 11, 4, 28, 5, 6, 7, 51, 8, 26, 9, 12, 10, 19, 11, 71, 13, 75, 14, 59, 15, 45, 16, 49, 17, 34,
        19, 382, 28, 1421, 31, 568, 32, 1125, 33, 473, 38, 19, 44, 3015, 47, 300, 50, 51, 51, 390, 52, 2409, 56, 87,
        57, 1807, 58, 34, 61, 300, 65, 120, 69, 87, 70, 650, 76, 420, 89, 4000, 93, 2700, 96, 100000, 97, 100000,
        98, 23, 99, 304, 100, 143, 104, 402, 110, 246, 113, 75, 116, 106, 122, 84, 125, 63, 128, 737, 132, 30,
        133, 539, 136, 25, 146, 650, 147, 300, 158, 4361, 159, 3325, 193, 18679, 194, 140, 195, 60, 196, 2683,
        197, 4190, 199, 3077, 200, 67, 201, 255, 205, 1941, 206, -4000, 208, 406, 210, 780, 211, 100000, 215, 1000,
        216, 100, 218, 10251, 220, 4050, 221, 10, 242, 155300, 244, 22000, 252, 150000, 255, 558, 256, 5, 275, 35,
        276, 35, 277, 5000, 282, 3396, 284, 1380, 295, 100000, 297, 20000, 298, 650000, 300, 2000, 301, 4000,
        307, 10805, 312, 12, 317, 1787, 318, 300, 377, 500, 379, 1555, 380, 950, 385, -120, 386, -450, 396, 10,
        398, 8, 405, 10, 416, 10, 425, 1194, 426, 4310, 427, 320, 428, 370, 429, 650, 430, 110, 432, 450, 442, 1010,
        443, 1037, 444, 690, 445, 518, 446, 750, 447, 710, 448, 590, 449, 120, 496, 610, 500, 960, 501, 790,
        502, 830, 503, 930, 504, 990, 506, 840, 507, 750, 508, 570, 509, 570, 510, 600, 511, 600, 520, 400, 521, 400,
        534, 500, 551, -3000, 564, 120, 569, 25, 587, 11, 588, 337, 589, 146, 591, 10, 592, 81
    ];

    internal static readonly int[] WithoutGear =
    [
        1, 10, 2, 11, 4, 10, 5, 6, 7, 51, 8, 26, 9, 12, 10, 19, 11, 71, 13, 75, 14, 59, 15, 45, 16, 49, 17, 34,
        19, 382, 28, 471, 32, 125, 38, 19, 44, 1650, 47, 300, 50, 51, 51, 390, 52, 2409, 56, 87, 57, 1807, 58, 34,
        61, 300, 65, 120, 69, 17, 70, 600, 76, 420, 98, 23, 99, 304, 100, 143, 104, 392, 110, 246, 113, 75, 116, 92,
        122, 84, 125, 63, 128, 550, 132, 30, 133, 503, 136, 25, 146, 450, 147, 300, 159, 2800, 193, 12064, 194, 140,
        195, 60, 196, 2353, 197, 3990, 199, 2924, 200, 50, 201, 255, 205, 490, 206, -4000, 208, 406, 210, 780,
        211, 100000, 215, 1000, 216, 100, 218, 1325, 220, 1050, 221, 10, 242, 155300, 244, 22000, 252, 150000,
        255, 341, 256, 5, 275, 35, 276, 35, 277, 5000, 282, 1010, 284, 180, 295, 100000, 297, 20000, 298, 650000,
        300, 2000, 301, 4000, 377, 500, 379, 1405, 380, 600, 385, -120, 386, -450, 396, 10, 398, 8, 405, 10, 416, 10,
        425, 850, 426, 4310, 427, 320, 428, 370, 429, 650, 430, 110, 432, 450, 442, 510, 443, 957, 444, 190,
        445, 518, 446, 750, 447, 710, 448, 590, 449, 120, 496, 610, 500, 960, 501, 790, 502, 830, 503, 930, 504, 990,
        506, 840, 507, 750, 508, 570, 509, 570, 510, 600, 511, 600, 520, 400, 521, 400, 534, 500, 551, -3000,
        564, 120, 569, 25, 587, 11, 588, 90, 589, 146, 591, 10, 592, 81
    ];
}
