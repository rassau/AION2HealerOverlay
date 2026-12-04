using System.Numerics;
using Cloris.Aion2Flow.Capture;
using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.Protocol.Packets;
using Cloris.Aion2Flow.SceneRuntime;
using Cloris.Aion2Flow.Tests.Support;

using static Cloris.Aion2Flow.Tests.Capture.TransportTestData;

namespace Cloris.Aion2Flow.Tests.Capture;

// The players in sight as what shows other players gets them (PlayerPositions.CopyInSight): never while their stealth
// runs, with whom their last aimed skill went at, moved on by their speed. Other classes share the store (and clear
// sight at their map arrivals), so these use ids 7101-7199 of their own and look at nothing else, and run apart from
// those that parse arrivals. The speeds need Smooth player movement, on at first, and never Use momentum (your own).
[Collection(CaptureStoresCollection.Name)]
public sealed class PlayerSightTests
{
    private static readonly Vector3 P = new(5_000, 5_000, 100);
    private static readonly Vector3 P2 = new(5_500, 5_000, 100);

    // Shadow Walk's records (Shadowstep's 3 s stealth 131800001 among them), Ranger Stealth's and the hide-and-seek event's
    // Stealth; not Shadowstep's Evasion (131400301) or its insignias (130000011), records not ending in 1, nor the event's
    // Remove Stealth (49002151).
    [Theory]
    [InlineData(131_800_201u, true)]
    [InlineData(131_800_101u, true)]
    [InlineData(131_800_001u, true)]
    [InlineData(131_800_571u, true)]
    [InlineData(141_900_201u, true)]
    [InlineData(49_002_031u, true)]
    [InlineData(131_400_301u, false)]
    [InlineData(130_000_011u, false)]
    [InlineData(131_800_200u, false)]
    [InlineData(141_900_200u, false)]
    [InlineData(49_002_151u, false)]
    public void Stealth_Heads_Are_Shadow_Walks_Stealths_And_The_Events_Only(uint head, bool stealth) =>
        Assert.Equal(stealth, PlayerPositions.IsStealthHead(head));

    // A Shadow Walk (made-up instance 42): gone from the copy from its open to its end, while their moves keep coming; then
    // back where they last moved to. The end of another of their auras (43) changes nothing.
    [Fact]
    public void A_Player_Who_Goes_Into_Stealth_Leaves_The_Sight_Copy_Until_It_Ends()
    {
        PlayerPositions.LinkSpawn(7101, [], P, 1_000);
        Assert.Equal(P, Seen(1_100, 7101)?.Position);

        PlayerPositions.StealthStarted(7101, 42, 1_200, 20_000);
        Assert.Null(Seen(1_300, 7101));
        PlayerPositions.UpdateMember(7101, P2, 1_400);
        PlayerPositions.AuraEnded(7101, 43, 1_500);
        Assert.Null(Seen(1_500, 7101));

        PlayerPositions.AuraEnded(7101, 42, 1_600);
        Assert.Equal(P2, Seen(1_600, 7101)?.Position);

        long sequence = 0;
        Assert.Contains(7101, StealthStarts(ref sequence));
        Assert.DoesNotContain(7101, StealthStarts(ref sequence));
    }

    // A spawn whose aura list holds a stealth (made-up bytes in the 0x2A38's shape): hidden from the start, without a
    // stealth start (the user never saw them), until its end; a spawn without it shows them, the old instance forgotten.
    // Only a stealth head cast by the player counts; a lasting one (ff x8, as passives have) has no duration.
    [Fact]
    public void A_Spawn_Carrying_A_Stealth_Hides_The_Player_From_The_Start()
    {
        byte[] spawn = [.. new byte[8], .. StealthRecord(42, 131_800_201, caster: 7105), .. new byte[4]];
        Assert.Equal((42, (long?)20_000), PlayerPositions.StealthIn(spawn, 7105));
        Assert.Null(PlayerPositions.StealthIn(spawn, 7106));
        Assert.Null(PlayerPositions.StealthIn([.. new byte[8], .. StealthRecord(42, 131_400_301, caster: 7105), .. new byte[4]], 7105));
        Assert.Equal((42, (long?)null), PlayerPositions.StealthIn([.. new byte[8], .. StealthRecord(42, 131_800_201, caster: 7105, duration: null), .. new byte[4]], 7105));

        var sequence = Newest();
        PlayerPositions.LinkSpawn(7105, spawn, P, 1_000);
        Assert.Null(Seen(1_100, 7105));
        Assert.DoesNotContain(7105, StealthStarts(ref sequence));
        PlayerPositions.AuraEnded(7105, 42, 1_200);
        Assert.NotNull(Seen(1_200, 7105));

        PlayerPositions.LinkSpawn(7105, spawn, P, 2_000);
        Assert.Null(Seen(2_100, 7105));
        PlayerPositions.LinkSpawn(7105, [], P, 3_000);
        Assert.NotNull(Seen(3_100, 7105));
    }

    // A spawn's stealth runs its whole duration and 2 s more from the spawn, though some of it ran already: Shadowstep's
    // 3 s from a spawn at 1 s ends at 6 s. A lasting one only with its end.
    [Fact]
    public void A_Spawns_Stealth_Runs_Its_Whole_Duration_From_The_Spawn()
    {
        PlayerPositions.LinkSpawn(7107, [.. new byte[8], .. StealthRecord(5, 131_800_001, caster: 7107, duration: 3_000), .. new byte[4]], P, 1_000);
        Assert.Null(Seen(5_999, 7107));
        Assert.NotNull(Seen(6_001, 7107));

        PlayerPositions.LinkSpawn(7108, [.. new byte[8], .. StealthRecord(6, 131_800_201, caster: 7108, duration: null), .. new byte[4]], P, 1_000);
        Assert.Null(Seen(3_601_000, 7108));
        PlayerPositions.AuraEnded(7108, 6, 3_601_000);
        Assert.NotNull(Seen(3_601_000, 7108));
    }

    // Without its end (0x2C38), a stealth hides the player for its duration and 2 s more (one end came 1.25 s late):
    // Shadow Walk's 20 s, a 30 s one (as the event's may be), Shadowstep's 3 s; a lasting one until its end, as one whose
    // duration the decoder saturated. Out of sight it's forgotten: back in sight, their spawn tells.
    [Fact]
    public void A_Stealth_Ends_By_Itself_Two_Seconds_After_Its_Duration_And_Is_Forgotten_Out_Of_Sight()
    {
        for (var id = 7111; id <= 7117; id++)
            PlayerPositions.LinkSpawn(id, [], P, 500);

        PlayerPositions.StealthStarted(7111, 7, 1_000, 20_000);
        Assert.Null(Seen(22_999, 7111));
        Assert.NotNull(Seen(23_001, 7111));

        PlayerPositions.StealthStarted(7113, 9, 1_000, 30_000);
        Assert.Null(Seen(26_000, 7113));

        PlayerPositions.StealthStarted(7114, 10, 1_000, 3_000);
        Assert.Null(Seen(5_900, 7114));
        Assert.NotNull(Seen(6_100, 7114));

        PlayerPositions.StealthStarted(7115, 11, 1_000, null);
        Assert.Null(Seen(3_601_000, 7115));
        PlayerPositions.AuraEnded(7115, 11, 3_601_000);
        Assert.NotNull(Seen(3_601_000, 7115));

        // A duration the decoder saturates (top byte 0x80 or more, never seen) hides as a lasting one, not wrapping round.
        PlayerPositions.StealthStarted(7117, 13, 1_000, long.MaxValue);
        Assert.Null(Seen(3_601_000, 7117));
        PlayerPositions.AuraEnded(7117, 13, 3_601_000);
        Assert.NotNull(Seen(3_601_000, 7117));

        PlayerPositions.StealthStarted(7112, 8, 1_000, 20_000);
        PlayerPositions.StealthStarted(7116, 12, 1_000, null);
        PlayerPositions.LeftSight(7112);
        PlayerPositions.LeftSight(7116);
        PlayerPositions.LinkSpawn(7112, [], P, 2_000);
        PlayerPositions.LinkSpawn(7116, [], P, 2_000);
        Assert.NotNull(Seen(2_100, 7112));
        Assert.NotNull(Seen(2_100, 7116));
    }

    // The stealth note's moments: only a player in sight and not hidden yet going into stealth; a second stealth while
    // the first runs is none.
    [Fact]
    public void Only_A_Visible_Player_In_Sight_Going_Into_Stealth_Is_A_Stealth_Start()
    {
        var sequence = Newest();
        PlayerPositions.StealthStarted(7121, 1, 1_000, 20_000);
        Assert.DoesNotContain(7121, StealthStarts(ref sequence));

        PlayerPositions.LinkSpawn(7122, [], P, 1_000);
        PlayerPositions.StealthStarted(7122, 2, 1_100, 20_000);
        Assert.Single(StealthStarts(ref sequence), id => id == 7122);
        PlayerPositions.StealthStarted(7122, 3, 1_200, 20_000);
        Assert.DoesNotContain(7122, StealthStarts(ref sequence));
    }

    // Whom a player aims at (their aimed skill at someone, 7199): it stays while their target does, and ends as they
    // target another or no one, die or leave sight (back in sight, their next aimed skill tells). A player out of sight
    // aims at no one.
    [Fact]
    public void An_Aimed_Skill_Marks_Whom_A_Player_Targets_Until_They_Switch_Leave_Or_Die()
    {
        PlayerPositions.LinkSpawn(7141, [], P, 1_000);
        PlayerPositions.Aimed(7141, 7199, 1_100);
        Assert.Equal(7199, Seen(1_100, 7141)?.AimedAt);
        PlayerPositions.Targeted(7141, 7199);
        Assert.Equal(7199, Seen(1_200, 7141)?.AimedAt);
        PlayerPositions.Targeted(7141, 0);
        Assert.Equal(0, Seen(1_300, 7141)?.AimedAt);

        PlayerPositions.Aimed(7141, 7199, 1_400);
        PlayerPositions.Targeted(7141, 5);
        Assert.Equal(0, Seen(1_500, 7141)?.AimedAt);

        PlayerPositions.Aimed(7141, 7199, 1_600);
        PlayerPositions.Died(7141);
        Assert.Equal(0, Seen(1_700, 7141)?.AimedAt);

        PlayerPositions.Aimed(7141, 7199, 1_800);
        PlayerPositions.LeftSight(7141);
        Assert.Null(Seen(1_900, 7141));
        PlayerPositions.LinkSpawn(7141, [], P, 2_000);
        Assert.Equal(0, Seen(2_100, 7141)?.AimedAt);

        PlayerPositions.Aimed(7149, 7199, 2_200);
        PlayerPositions.LinkSpawn(7149, [], P, 2_300);
        Assert.Equal(0, Seen(2_400, 7149)?.AimedAt);
    }

    // Whom a player aimed at before their stealth is forgotten, and an aimed skill while it runs counts only as the attack
    // that ends it, the stealth's end following within 0.1 s (one player set their target 0.76 s before attacking from
    // stealth): nothing else they did hidden marks them as they show again, here a skill 0.2 s before the end. A stealth
    // that runs out without its end applies none; aimed skills count again then.
    [Fact]
    public void A_Player_In_Stealth_Aims_At_No_One_Until_They_Show_Again()
    {
        PlayerPositions.LinkSpawn(7151, [], P, 1_000);
        PlayerPositions.Aimed(7151, 7199, 1_100);
        PlayerPositions.StealthStarted(7151, 11, 1_200, 20_000);
        PlayerPositions.Aimed(7151, 7199, 1_300);
        PlayerPositions.AuraEnded(7151, 11, 1_500);
        Assert.Equal(0, Seen(1_500, 7151)?.AimedAt);

        PlayerPositions.Aimed(7151, 7199, 1_600);
        Assert.Equal(7199, Seen(1_700, 7151)?.AimedAt);

        PlayerPositions.StealthStarted(7151, 12, 2_000, 3_000);
        PlayerPositions.Aimed(7151, 7198, 6_900);
        Assert.Null(Seen(6_900, 7151));
        Assert.Equal(0, Seen(7_050, 7151)?.AimedAt);
        PlayerPositions.Aimed(7151, 7198, 7_100);
        Assert.Equal(7198, Seen(7_100, 7151)?.AimedAt);

        // A spawn starts them afresh: one carrying a stealth, for a player still in sight (no leave before it), leaves no aim
        // from before to show once the stealth ends.
        PlayerPositions.LinkSpawn(7151, [.. new byte[8], .. StealthRecord(13, 131_800_201, caster: 7151), .. new byte[4]], P, 7_200);
        PlayerPositions.AuraEnded(7151, 13, 7_300);
        Assert.Equal(0, Seen(7_300, 7151)?.AimedAt);
    }

    // An attack out of stealth: the aimed skill that ends it comes 0-36 ms before the stealth's end (0x2C38; 28 of 28 in the
    // recordings). Held unseen while they hide (the end of another of their auras changes nothing), it frames them as they
    // show if that end comes 0.1 s after it at most: from that skill on, not their next. Later, they show unframed.
    [Theory]
    [InlineData(7161, 0, 7199)]
    [InlineData(7162, 36, 7199)]
    [InlineData(7163, 100, 7199)]
    [InlineData(7164, 101, 0)]
    public void An_Attack_Out_Of_Stealth_Is_Framed_From_The_Skill_That_Ends_It(int attacker, int endsAfter, int aimedAt)
    {
        PlayerPositions.LinkSpawn(attacker, [], P, 1_000);
        PlayerPositions.StealthStarted(attacker, 21, 1_100, 20_000);
        PlayerPositions.Aimed(attacker, 7199, 5_000);
        PlayerPositions.AuraEnded(attacker, 22, 5_000);
        Assert.Null(Seen(5_000 + endsAfter, attacker));

        PlayerPositions.AuraEnded(attacker, 21, 5_000 + endsAfter);
        Assert.Equal(aimedAt, Seen(5_000 + endsAfter, attacker)?.AimedAt);
    }

    // A held aim goes with a new stealth, a switch to another target (one to the same keeps it) or death: the stealth's end
    // within 0.1 s shows them unframed then.
    [Fact]
    public void A_Held_Aim_Goes_With_A_New_Stealth_Another_Target_Or_Death()
    {
        PlayerPositions.LinkSpawn(7165, [], P, 1_000);
        PlayerPositions.StealthStarted(7165, 31, 1_100, 20_000);
        PlayerPositions.Aimed(7165, 7199, 5_000);
        PlayerPositions.StealthStarted(7165, 32, 5_010, 20_000);
        PlayerPositions.AuraEnded(7165, 31, 5_020);
        Assert.Null(Seen(5_020, 7165));
        PlayerPositions.AuraEnded(7165, 32, 5_030);
        Assert.Equal(0, Seen(5_030, 7165)?.AimedAt);

        PlayerPositions.LinkSpawn(7166, [], P, 1_000);
        PlayerPositions.StealthStarted(7166, 33, 1_100, 20_000);
        PlayerPositions.Aimed(7166, 7199, 5_000);
        PlayerPositions.Targeted(7166, 7199);
        PlayerPositions.AuraEnded(7166, 33, 5_020);
        Assert.Equal(7199, Seen(5_020, 7166)?.AimedAt);
        PlayerPositions.StealthStarted(7166, 34, 6_000, 20_000);
        PlayerPositions.Aimed(7166, 7199, 7_000);
        PlayerPositions.Targeted(7166, 7198);
        PlayerPositions.AuraEnded(7166, 34, 7_020);
        Assert.Equal(0, Seen(7_020, 7166)?.AimedAt);

        PlayerPositions.LinkSpawn(7167, [], P, 1_000);
        PlayerPositions.StealthStarted(7167, 35, 1_100, 20_000);
        PlayerPositions.Aimed(7167, 7199, 5_000);
        PlayerPositions.Died(7167);
        PlayerPositions.AuraEnded(7167, 35, 5_020);
        Assert.Equal(0, Seen(5_020, 7167)?.AimedAt);
    }

    // Only the end of their last stealth running makes a held aim theirs. With two at once (Shadow Walk, then
    // Shadowstep's 3 s), the end of one 20 ms after the skill keeps them hidden and the aim held, and the other's end
    // 0.4 s after the skill shows them unframed. Nor does the end of another of their auras as a stealth runs out
    // without its end: Shadowstep's 3 s from 1.1 s and the 2 s margin end at 6.1 s, 0.1 s after the skill.
    [Fact]
    public void Only_The_End_Of_Their_Last_Stealth_Makes_A_Held_Aim_Theirs()
    {
        PlayerPositions.LinkSpawn(7168, [], P, 1_000);
        PlayerPositions.StealthStarted(7168, 36, 1_100, 20_000);
        PlayerPositions.StealthStarted(7168, 37, 4_000, 3_000);
        PlayerPositions.Aimed(7168, 7199, 5_000);
        PlayerPositions.AuraEnded(7168, 36, 5_020);
        Assert.Null(Seen(5_020, 7168));
        PlayerPositions.AuraEnded(7168, 37, 5_400);
        Assert.Equal(0, Seen(5_400, 7168)?.AimedAt);

        PlayerPositions.LinkSpawn(7169, [], P, 1_000);
        PlayerPositions.StealthStarted(7169, 38, 1_100, 3_000);
        PlayerPositions.Aimed(7169, 7199, 6_000);
        PlayerPositions.AuraEnded(7169, 39, 6_100);
        Assert.Equal(0, Seen(6_100, 7169)?.AimedAt);
    }

    // A visible aim is newer than a held one: Shadowstep's 3 s from 1 s hides them until 6 s without its end (the 2 s
    // margin), an aim at 5.95 s is held and one at 6.01 s shows; the stealth's end coming late, at 6.04 s (0.09 s
    // after the held one), keeps the newer.
    [Fact]
    public void A_Visible_Aim_Replaces_A_Held_One()
    {
        PlayerPositions.LinkSpawn(7170, [], P, 1_000);
        PlayerPositions.StealthStarted(7170, 36, 1_000, 3_000);
        PlayerPositions.Aimed(7170, 7199, 5_950);
        PlayerPositions.Aimed(7170, 7198, 6_010);
        PlayerPositions.AuraEnded(7170, 36, 6_040);
        Assert.Equal(7198, Seen(6_040, 7170)?.AimedAt);
    }

    // Through the stream (made-up frames in the recordings' shapes): 7131's self-cast Shadow Walk (instance 42, 20 s, at
    // x 5000, y 5000, z 100), the end of another of their auras (43), then its own; 7132's aimed skill at 7133
    // (17410020), their target 7133 and then no one; 7131's attack out of a second Shadow Walk, as the recordings have it:
    // their aimed skill at 7133 while hidden, the stealth's end 20 ms later (0-36 ms in the recordings).
    [Fact]
    public void Stealth_Aims_And_Targets_Come_Through_The_Stream()
    {
        const long at = 1_794_700_000_000;
        using var processor = new PacketStreamProcessor(SceneSinkFactory.CreateForLive(new SceneLiveReadModel())(), null);
        var connection = new TcpConnection(1, 2, 3, 4);
        // An HP update first, as the stream is only picked up at an opcode it knows.
        Assert.True(processor.AppendAndProcess(Envelope("14008D93A101020100" + "76EEA20000000000"), in connection, at));
        PlayerPositions.LinkSpawn(7131, [], P, at);
        PlayerPositions.LinkSpawn(7132, [], P, at);
        var sequence = Newest();

        Assert.True(processor.AppendAndProcess(Envelope("332A38DB3701132A891CDB07204E00000000000040E20100A1010000DB3701881CC9000000409C4500409C450000C842"), in connection, at + 100));
        Assert.Null(Seen(at + 200, 7131));
        Assert.Single(StealthStarts(ref sequence), id => id == 7131);
        Assert.True(processor.AppendAndProcess(Envelope("0C2C38DB3701002B01"), in connection, at + 300));
        Assert.Null(Seen(at + 400, 7131));
        Assert.True(processor.AppendAndProcess(Envelope("0C2C38DB3701002A07"), in connection, at + 500));
        Assert.Equal(P, Seen(at + 600, 7131)?.Position);

        Assert.True(processor.AppendAndProcess(Envelope("110238DC3700E4A709011802DD37"), in connection, at + 700));
        Assert.Equal(7133, Seen(at + 800, 7132)?.AimedAt);
        Assert.True(processor.AppendAndProcess(Envelope("0B3238DC3700DD37"), in connection, at + 900));
        Assert.Equal(7133, Seen(at + 1_000, 7132)?.AimedAt);
        Assert.True(processor.AppendAndProcess(Envelope("0A3238DC370000"), in connection, at + 1_100));
        Assert.Equal(0, Seen(at + 1_200, 7132)?.AimedAt);

        Assert.True(processor.AppendAndProcess(Envelope("332A38DB3701132A891CDB07204E00000000000040E20100A1010000DB3701881CC9000000409C4500409C450000C842"), in connection, at + 1_300));
        Assert.True(processor.AppendAndProcess(Envelope("110238DB3700E4A709011802DD37"), in connection, at + 1_400));
        Assert.Null(Seen(at + 1_410, 7131));
        Assert.True(processor.AppendAndProcess(Envelope("0C2C38DB3701002A07"), in connection, at + 1_420));
        Assert.Equal(7133, Seen(at + 1_420, 7131)?.AimedAt);
    }

    // A speed frame (0x1D37; in flight 0x2A37) gives a player's speed (7171, count 1) by its mask: 0x02 a signed byte for x
    // after the count, then 0x04 one for y, a part left out being 0; with neither, or no byte for it, none.
    [Theory]
    [InlineData(0x1d, 39, "0AF6", "10,-10")]
    [InlineData(0x1d, 47, "0AF6", "10,-10")]
    [InlineData(0x1d, 35, "F605", "-10,0")]
    [InlineData(0x1d, 37, "0500", "0,5")]
    [InlineData(0x1d, 5, "05", "0,5")]
    [InlineData(0x1d, 1, "0AF6", "none")]
    [InlineData(0x1d, 33, "0AF6", "none")]
    [InlineData(0x1d, 39, "", "none")]
    [InlineData(0x2a, 31, "2030", "32,48")]
    public void A_Speed_Frame_Gives_The_Speed_Its_Mask_Says(int opcode0, int mask, string tailHex, string speed)
    {
        Assert.True(Packet1D37Parser.TryParse(BuildFrame((byte)opcode0, 0x37, [.. Varint(7_171), (byte)mask, 1, .. Convert.FromHexString(tailHex)]), out var parsed));
        Assert.Equal(7_171, parsed.SourceId);
        Assert.Equal(speed, parsed.Speed is { } units ? FormattableString.Invariant($"{units.X},{units.Y}") : "none");
    }

    // The mask and the count are a byte each: a count of 0x80 or more (NPCs' frames) leaves the speed bytes where they are.
    [Fact]
    public void A_Speed_Frames_Count_Is_One_Byte()
    {
        Assert.True(Packet1D37Parser.TryParse(BuildFrame(0x2a, 0x37, [.. Varint(7_171), 39, 0x85, 0x0A, 0xF6]), out var parsed));
        Assert.Equal<(int, int, Vector2?)>((39, 0x85, new Vector2(10, -10)), (parsed.GroupCode, parsed.StateCode, parsed.Speed));
    }

    // While a window shows players in sight, one in sight (7172) moves on by their speed from where their mark is: 10 cm/s
    // a unit, for 0.15 s past each speed frame, the height held (a frame later moves it on from there). Their next position
    // ends it, also one in the same ms right after a speed frame.
    [Fact]
    public void A_Player_In_Sight_Moves_On_By_Their_Speed_Until_Their_Next_Position()
    {
        var window = new object();
        PlayerPositions.ShowsSight(window, true);
        try
        {
            PlayerPositions.LinkSpawn(7172, [], P, 1_000);
            PlayerPositions.Moving(7172, new Vector2(10, -5), 1_100);
            Assert.Equal(P, Seen(1_100, 7172)?.Position);
            Assert.Equal(P + new Vector3(10, -5, 0), Seen(1_200, 7172)?.Position);
            Assert.Equal(P + new Vector3(15, -7.5f, 0), Seen(1_250, 7172)?.Position);
            Assert.Equal(P + new Vector3(15, -7.5f, 0), Seen(9_000, 7172)?.Position);

            PlayerPositions.Moving(7172, new Vector2(0, 20), 1_300);
            Assert.Equal(P + new Vector3(15, 12.5f, 0), Seen(1_400, 7172)?.Position);

            PlayerPositions.UpdateMember(7172, P2, 1_500);
            Assert.Equal(P2, Seen(1_600, 7172)?.Position);
            PlayerPositions.Moving(7172, new Vector2(10, 0), 1_700);
            PlayerPositions.UpdateMember(7172, P, 1_700);
            Assert.Equal(P, Seen(1_800, 7172)?.Position);
        }
        finally
        {
            PlayerPositions.ShowsSight(window, false);
        }
    }

    // Speeds are kept only while a window shows players in sight (the map, Players in sight; 7173): none before one opens,
    // kept while one of two is open, gone as the last one closes.
    [Fact]
    public void Speeds_Count_Only_While_A_Window_Shows_Players_In_Sight()
    {
        var (map, list) = (new object(), new object());
        PlayerPositions.LinkSpawn(7173, [], P, 1_000);
        PlayerPositions.Moving(7173, new Vector2(10, 0), 1_000);
        Assert.Equal(P, Seen(1_100, 7173)?.Position);
        try
        {
            PlayerPositions.ShowsSight(map, true);
            PlayerPositions.ShowsSight(list, true);
            PlayerPositions.Moving(7173, new Vector2(10, 0), 1_000);
            PlayerPositions.ShowsSight(map, false);
            Assert.Equal(P + new Vector3(10, 0, 0), Seen(1_100, 7173)?.Position);
            PlayerPositions.ShowsSight(list, false);
            Assert.Equal(P, Seen(1_100, 7173)?.Position);
        }
        finally
        {
            PlayerPositions.ShowsSight(map, false);
            PlayerPositions.ShowsSight(list, false);
        }
    }

    // A speed never shows or moves a player in stealth (7174): the one they had as it started goes, those while it runs
    // count for nothing, so they show again where they last stood; the next moves them on. A spawn, after leaving sight
    // (7175) or not (7176), stands where it says; a speed before one coming into sight (7177) is none.
    [Fact]
    public void Speeds_Leave_Stealth_Spawns_And_Sight_As_They_Were()
    {
        var window = new object();
        PlayerPositions.ShowsSight(window, true);
        try
        {
            PlayerPositions.LinkSpawn(7174, [], P, 1_000);
            PlayerPositions.Moving(7174, new Vector2(10, 0), 1_000);
            PlayerPositions.StealthStarted(7174, 44, 1_000, 20_000);
            for (var at = 1_100; at <= 2_000; at += 100)
                PlayerPositions.Moving(7174, new Vector2(10, 0), at);
            Assert.Null(Seen(2_000, 7174));
            PlayerPositions.AuraEnded(7174, 44, 2_000);
            Assert.Equal(P, Seen(2_100, 7174)?.Position);
            PlayerPositions.Moving(7174, new Vector2(10, 0), 2_100);
            Assert.Equal(P + new Vector3(10, 0, 0), Seen(2_200, 7174)?.Position);

            PlayerPositions.LinkSpawn(7175, [], P, 1_000);
            PlayerPositions.Moving(7175, new Vector2(10, 0), 1_100);
            PlayerPositions.LeftSight(7175);
            PlayerPositions.LinkSpawn(7175, [], P2, 1_200);
            Assert.Equal(P2, Seen(1_250, 7175)?.Position);

            PlayerPositions.LinkSpawn(7176, [], P, 1_000);
            PlayerPositions.Moving(7176, new Vector2(10, 0), 1_100);
            PlayerPositions.LinkSpawn(7176, [], P2, 1_200);
            Assert.Equal(P2, Seen(1_250, 7176)?.Position);

            PlayerPositions.Moving(7177, new Vector2(10, 0), 1_100);
            PlayerPositions.LinkSpawn(7177, [], P, 1_150);
            Assert.Equal(P, Seen(1_200, 7177)?.Position);
        }
        finally
        {
            PlayerPositions.ShowsSight(window, false);
        }
    }

    // Through the stream (made-up frames): 0x2A37 (mask 31) and 0x1D37 (mask 39) move a player in sight (7178) on.
    [Fact]
    public void Speed_Frames_Come_Through_The_Stream()
    {
        const long at = 1_794_800_000_000;
        var window = new object();
        PlayerPositions.ShowsSight(window, true);
        try
        {
            using var processor = new PacketStreamProcessor(SceneSinkFactory.CreateForLive(new SceneLiveReadModel())(), null);
            var connection = new TcpConnection(1, 2, 3, 4);
            Assert.True(processor.AppendAndProcess(Envelope("14008D93A101020100" + "76EEA20000000000"), in connection, at));
            PlayerPositions.LinkSpawn(7178, [], P, at);

            Assert.True(processor.AppendAndProcess(BuildLengthPrefixedEnvelope(BuildFrame(0x2a, 0x37, [.. Varint(7178), 31, 1, 10, 0, .. new byte[8]])), in connection, at + 100));
            Assert.Equal(P + new Vector3(15, 0, 0), Seen(at + 300, 7178)?.Position);
            Assert.True(processor.AppendAndProcess(BuildLengthPrefixedEnvelope(BuildFrame(0x1d, 0x37, [.. Varint(7178), 39, 1, 0, 10])), in connection, at + 400));
            Assert.Equal(P + new Vector3(15, 15, 0), Seen(at + 600, 7178)?.Position);
        }
        finally
        {
            PlayerPositions.ShowsSight(window, false);
        }
    }

    private static PlayerPositions.Seen? Seen(long now, int entityId)
    {
        List<PlayerPositions.Seen> seen = [];
        PlayerPositions.CopyInSight(now, seen);
        foreach (var player in seen)
        {
            if (player.EntityId == entityId)
                return player;
        }

        return null;
    }

    private static List<int> StealthStarts(ref long sequence)
    {
        List<int> starts = [];
        PlayerPositions.CopyStealthStarts(ref sequence, starts);
        return starts;
    }

    private static long Newest()
    {
        long sequence = 0;
        StealthStarts(ref sequence);
        return sequence;
    }

    // The 0x2A38's shape in a spawn's aura list: [instance varint][head u32][clock][caster varint][level 1][buff ref
    // 13180040 u32].
    private static byte[] StealthRecord(int instance, uint head, int caster, long? duration = 20_000) =>
        [.. Varint(instance), .. BitConverter.GetBytes(head), .. Clock(duration), .. Varint(caster), 0x01, .. BitConverter.GetBytes(13_180_040)];

    // [duration, u16 + u48 ms][expiry u32][417 u32]; a lasting aura's [ff x8][80 75 d5 2a][bb 03 00 00].
    private static byte[] Clock(long? duration) => duration is { } milliseconds
        ? [.. BitConverter.GetBytes(milliseconds), .. BitConverter.GetBytes(987_654), .. BitConverter.GetBytes(417)]
        : [0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0x80, 0x75, 0xd5, 0x2a, 0xbb, 0x03, 0x00, 0x00];

    private static byte[] Varint(int value)
    {
        List<byte> bytes = [];
        for (; value >= 0x80; value >>= 7)
            bytes.Add((byte)(value | 0x80));
        bytes.Add((byte)value);
        return [.. bytes];
    }

    private static byte[] Envelope(string frameHex) => BuildLengthPrefixedEnvelope(Convert.FromHexString(frameHex));
}
