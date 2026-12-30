using System.Numerics;
using Cloris.Aion2Flow.Capture;
using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.Protocol.Packets;
using Cloris.Aion2Flow.SceneRuntime;
using Cloris.Aion2Flow.SceneRuntime.Journal;
using Cloris.Aion2Flow.SceneRuntime.Observation;
using Cloris.Aion2Flow.Tests.Support;

using static Cloris.Aion2Flow.Tests.Capture.TransportTestData;

namespace Cloris.Aion2Flow.Tests.Capture;

// Your own position from frames besides your auras (PacketOwnPositionParser, PacketParseContext.FixOwnPosition) and where
// a dash of yours lands (PlayerPositions.Dashed), from made-up frames in the recordings' shapes through the frame parser.
// Other classes share PlayerPositions (and arrivals clear its sight), so each test has a "you" of its own (7801-7899) and
// runs apart from those that clear it. NPC 30001 (a 3-byte id), player 7802. With Use momentum on, which each test here
// turns on (the dash's prediction needs it; off at first, and off again after each test).
[Collection(CaptureStoresCollection.Name)]
public sealed class OwnPositionTests : IDisposable
{
    private const long At = 1_795_000_000_000;
    private static readonly Vector3 P = new(61_250, -107_008, 4_120);
    private static readonly Vector3 Q = P + new Vector3(300, 0, 0);
    private static readonly Vector3 R = P + new Vector3(0, 500, 0);

    public OwnPositionTests() => PlayerPositions.Momentum = true;

    public void Dispose() => PlayerPositions.Momentum = false;

    // Each source's layout, read where it holds you (7801): an NPC's aimed skill (0x0938), a player's (0x1C38), a player's
    // 8-digit skill effect (0x0338, its tail 8 or 7 bytes; ids of 3 bytes too), a wave of Ludra's Trial (0x0338 as well, of
    // its own 7-digit skill), a skill effect (0x0E38: 6 bytes between its two places exact, 7 loose, the first place either
    // way), a stop (0x1638, 0x3E37, 0x3F37).
    [Theory]
    [InlineData("0938", 7_801, false)]
    [InlineData("1c38", 7_801, false)]
    [InlineData("0338", 7_801, false)]
    [InlineData("0338 1-byte varint", 7_801, false)]
    [InlineData("0338 3-byte ids", 17_801, false)]
    [InlineData("0338 trial wave", 7_801, false)]
    [InlineData("0e38", 7_801, false)]
    [InlineData("0e38 7 bytes", 7_801, true)]
    [InlineData("1638", 7_801, false)]
    [InlineData("3e37", 7_801, false)]
    [InlineData("3f37", 7_801, false)]
    public void A_Frame_Naming_You_Says_Where_You_Stand(string frame, int self, bool loose)
    {
        Assert.True(PacketOwnPositionParser.TryRead(Frame(frame), self, out var position, out var looser));
        Assert.Equal(P, position);
        Assert.Equal(loose, looser);
    }

    // None of these says where you (7801) stand: another flag, target or caster, a layout a byte off, a place off the map,
    // an NPC's 7-digit skill effect, no "you" yet, and frames this reader isn't for, you first.
    [Theory]
    [InlineData("0938 flag 0", 7_801)]
    [InlineData("0938 at 7802", 7_801)]
    [InlineData("0938 by you", 7_801)]
    [InlineData("0938 15 bytes", 7_801)]
    [InlineData("0938 off the map", 7_801)]
    [InlineData("0338 7-digit skill", 7_801)]
    [InlineData("0338 21 bytes", 7_801)]
    [InlineData("0e38 29 bytes", 7_801)]
    [InlineData("0e38 32 bytes", 7_801)]
    [InlineData("0e38 by you", 7_801)]
    [InlineData("1638 4 bytes after", 7_801)]
    [InlineData("1638 of 7802", 7_801)]
    [InlineData("3f37 3 bytes after", 7_801)]
    [InlineData("3f37 of 7802", 7_801)]
    [InlineData("0938", 0)]
    [InlineData("0238 you first", 7_801)]
    [InlineData("0438 you first", 7_801)]
    [InlineData("1438 you first", 7_801)]
    [InlineData("1538 you first", 7_801)]
    public void A_Frame_That_Doesnt_Say_Where_You_Stand_Is_Not_Read(string frame, int self) =>
        Assert.False(PacketOwnPositionParser.TryRead(Frame(frame), self, out _, out _));

    // An NPC's aimed skill at you (7811): your position, exact, into the journal and the cube check (as your auras'). Not
    // parsed, as before. A cube out of range 50 m away goes once your positions kept within 100 m of it for 3 s.
    [Fact]
    public void A_Fix_From_A_Frame_Naming_You_Reaches_Your_Position_The_Journal_And_The_Cube_Check()
    {
        HiddenCubes.Clear();
        try
        {
            var scene = Scene();
            using var parser = Parser(scene, 7_811);
            HiddenCubes.Saw(7_899, 1_301_199, P + new Vector3(5_000, 0, 0), At);
            HiddenCubes.LeftRange(7_899, At);

            Assert.False(Parse(parser, Aimed(0x09, 30_001, 1_803_315, 7_811, P), At));

            Assert.True(PlayerPositions.TryGet(7_811, out var fix));
            Assert.Equal(new PlayerPositions.Fix(P, At), fix);
            Assert.Equal([(0x0938, P)], Positions(scene, 7_811));
            Assert.Single(Cubes(), cube => cube.EntityId == 7_899);

            Assert.False(Parse(parser, Aimed(0x09, 30_001, 1_803_316, 7_811, P), At + 3_000));
            Assert.DoesNotContain(Cubes(), cube => cube.EntityId == 7_899);
        }
        finally
        {
            HiddenCubes.Clear();
        }
    }

    // Anyone's aimed skill at you (7821), as most come (0x0238): a looser fix, parsed as before. Not from three NPC skills
    // that aim beside you, your own cast at yourself or one at someone else; an exact fix (an NPC's 0x0938) holds 2 s.
    [Fact]
    public void An_Aimed_Skill_At_You_Is_A_Looser_Fix_That_Waits_For_No_Exact_One()
    {
        using var parser = Parser(Scene(), 7_821);

        Assert.True(Parse(parser, Aimed(0x02, 30_001, 1_234_567, 7_821, P), At));
        Assert.Equal(new PlayerPositions.Fix(P, At, Loose: true), Fix(7_821));

        Assert.True(Parse(parser, Aimed(0x02, 30_001, 1_227_340, 7_821, Q), At + 100));
        Assert.True(Parse(parser, Aimed(0x02, 30_001, 1_802_800, 7_821, Q), At + 200));
        Assert.True(Parse(parser, Aimed(0x02, 30_001, 1_216_100, 7_821, Q), At + 300));
        Assert.True(Parse(parser, Aimed(0x02, 7_821, 1_234_567, 7_821, new Vector3(0.7f, 0.7f, 0)), At + 400));
        Assert.True(Parse(parser, Aimed(0x02, 30_001, 1_234_567, 7_802, Q), At + 500));
        Assert.Equal(P, Fix(7_821).Position);

        Assert.False(Parse(parser, Aimed(0x09, 30_001, 1_803_315, 7_821, R), At + 600));
        Assert.Equal(new PlayerPositions.Fix(R, At + 600), Fix(7_821));

        Assert.True(Parse(parser, Aimed(0x02, 30_001, 1_234_567, 7_821, Q), At + 700));
        Assert.True(Parse(parser, Aimed(0x02, 30_001, 1_234_567, 7_821, Q), At + 2_599));
        Assert.Equal(R, Fix(7_821).Position);
        Assert.True(Parse(parser, Aimed(0x02, 30_001, 1_234_567, 7_821, Q), At + 2_600));
        Assert.Equal(new PlayerPositions.Fix(Q, At + 2_600, Loose: true), Fix(7_821));
    }

    // Your own moves (7831) are fixes of your position, never a player in sight, even with a party list naming you (until
    // build 114 that let them into sight): 0x1E37 exact, the other kinds loose, 0x3C37 (where a teleport lands, ahead) not
    // at all. Parsed as before. A member's (7832) still put them in sight. Your journal keeps one a second.
    [Fact]
    public void Your_Own_Moves_Are_Your_Position_Never_A_Player_In_Sight()
    {
        var scene = Scene();
        using var parser = Parser(scene, 7_831);
        PlayerPositions.LinkCharacter(0x03E9_0000_0000_7831, 7_831);
        PlayerPositions.LinkCharacter(0x03E9_0000_0000_7832, 7_832);

        Assert.True(Parse(parser, BuildFrame(0x1e, 0x37, [.. Varint(7_831), 0x11, 0x00, .. Xyz(P)]), At));
        Assert.Equal(new PlayerPositions.Fix(P, At), Fix(7_831));
        Assert.True(Parse(parser, BuildFrame(0x1a, 0x37, [.. Varint(7_831), 0x00, 0x09, .. Xyz(Q)]), At + 2_500));
        Assert.Equal(new PlayerPositions.Fix(Q, At + 2_500, Loose: true), Fix(7_831));
        Assert.True(Parse(parser, BuildFrame(0x1b, 0x37, [.. Varint(7_831), 0x00, .. Xyz(R)]), At + 3_000));
        Assert.Equal(new PlayerPositions.Fix(R, At + 3_000, Loose: true), Fix(7_831));
        Assert.True(Parse(parser, BuildFrame(0x3c, 0x37, [.. Varint(7_831), 0x00, .. Xyz(P + new Vector3(2_500, 0, 0))]), At + 3_500));
        Assert.Equal(R, Fix(7_831).Position);
        Assert.DoesNotContain(InSight(At + 3_500), seen => seen.EntityId == 7_831);

        var member = P + new Vector3(1_000, 1_000, 0);
        Assert.True(Parse(parser, BuildFrame(0x1b, 0x37, [.. Varint(7_832), 0x00, .. Xyz(member)]), At + 3_600));
        Assert.Contains(InSight(At + 3_600), seen => seen.EntityId == 7_832 && seen.Position == member);
        Assert.DoesNotContain(InSight(At + 3_600), seen => seen.EntityId == 7_831);
        Assert.Equal([(0x1E37, P), (0x1A37, Q)], Positions(scene, 7_831));
    }

    // Where a map change puts you: the own-character packet (0x3336) repeats the spot its announcement (0x2136) gave, 3 s
    // after it here; an exact fix of the new you (7841). None without the spot (7842) or past the 60 s (7843).
    [Fact]
    public void A_Map_Change_Puts_You_Where_It_Was_Announced()
    {
        using var parser = Parser(Scene(), 0);
        Assert.True(Parse(parser, MapArrivalTests.Announcement(), At));
        Assert.True(Parse(parser, MapArrivalTests.Arrival(), At));

        Assert.True(Parse(parser, OwnCharacter(7_841, withSpot: true), At + 3_000));
        var spot = new Vector3(BitConverter.ToSingle(MapArrivalTests.Spot, 0), BitConverter.ToSingle(MapArrivalTests.Spot, 4), BitConverter.ToSingle(MapArrivalTests.Spot, 8));
        Assert.Equal(new PlayerPositions.Fix(spot, At + 3_000), Fix(7_841));

        Assert.True(Parse(parser, OwnCharacter(7_842, withSpot: false), At + 4_000));
        Assert.False(PlayerPositions.TryGet(7_842, out _));

        using var later = Parser(Scene(), 0);
        Assert.True(Parse(later, MapArrivalTests.Announcement(), At));
        Assert.True(Parse(later, OwnCharacter(7_843, withSpot: true), At + 60_001));
        Assert.False(PlayerPositions.TryGet(7_843, out _));
    }

    // A frame inside another one's body, or one the parser finds after a bad byte, could hold anything: no fix of you
    // (7851) from such a slice. The same frame as the stream brings it is one.
    [Fact]
    public void Only_Frames_As_The_Stream_Brings_Them()
    {
        using var parser = Parser(Scene(), 7_851);
        var aimed = Aimed(0x09, 30_001, 1_803_315, 7_851, P);

        Parse(parser, BuildFrame(0x2a, 0x38, aimed), At);
        Parse(parser, [0x00, .. aimed, .. PacketTransportCodec.Pattern], At + 100);
        Assert.False(PlayerPositions.TryGet(7_851, out _));

        Parse(parser, aimed, At + 200);
        Assert.Equal(P, Fix(7_851).Position);
    }

    // Your dash (17000100, cast at yourself, its 12 bytes a unit vector x 100): from where you stood, 7 m along it, as an
    // exact position stamped at its landing (cast + 450 ms), until your first exact position at or after that; an arrival
    // ends it. 7881.
    [Fact]
    public void A_Dash_Of_Yours_Shows_Where_It_Lands_Until_Your_Next_Position()
    {
        using var parser = Parser(Scene(), 7_881);
        PlayerPositions.UpdateEntity(7_881, P, At - 200);

        Assert.True(Parse(parser, Dash(7_881, 17_000_100, new Vector3(0, -100, 0)), At));
        Assert.Equal(new PlayerPositions.Fix(P + new Vector3(0, -700, 0), At + 450), Fix(7_881));
        Assert.Equal(At + 450, PlayerPositions.DashLandsAt(7_881));
        Assert.Null(PlayerPositions.DashLandsAt(7_882));

        PlayerPositions.UpdateEntity(7_881, Q, At + 600);
        Assert.Equal(new PlayerPositions.Fix(Q, At + 600), Fix(7_881));
        Assert.Equal(At + 450, PlayerPositions.DashLandsAt(7_881));

        // 17000101 goes 8.8 m; an arrival ends the dash.
        Assert.True(Parse(parser, Dash(7_881, 17_000_101, new Vector3(60, 80, 0)), At + 1_000));
        Assert.True(Vector3.Distance(Q + new Vector3(528, 704, 0), Fix(7_881).Position) < 0.01f);
        Assert.True(Parse(parser, MapArrivalTests.Announcement(), At + 1_100));
        Assert.True(Parse(parser, MapArrivalTests.Arrival(), At + 1_100));
        Assert.Equal(new PlayerPositions.Fix(Q, At + 600), Fix(7_881));
        Assert.Null(PlayerPositions.DashLandsAt(7_881));
    }

    // Where the dash starts: your newest exact position stamped at most 50 ms after the cast, its own aura in the cast's
    // ms (here after the cast frame) among them, never the answer itself (7882). Later ones before the landing neither move
    // it (its start again at +60 ms, 4 m along at +250 ms) nor end it, a looser one never ends it; one at +450 ms does (7883).
    [Fact]
    public void A_Dash_Starts_At_Your_Last_Position_And_Holds_Until_One_At_Its_Landing()
    {
        using var parser = Parser(Scene(), 7_882);
        Assert.True(Parse(parser, Dash(7_882, 17_000_100, new Vector3(100, 0, 0)), At));
        Assert.False(PlayerPositions.TryGet(7_882, out _));
        PlayerPositions.UpdateEntity(7_882, R, At);
        Assert.Equal(new PlayerPositions.Fix(R + new Vector3(700, 0, 0), At + 450), Fix(7_882));

        using var other = Parser(Scene(), 7_883);
        PlayerPositions.UpdateEntity(7_883, P, At - 100);
        Assert.True(Parse(other, Dash(7_883, 17_000_100, new Vector3(100, 0, 0)), At));
        var landing = new PlayerPositions.Fix(P + new Vector3(700, 0, 0), At + 450);
        PlayerPositions.UpdateEntity(7_883, P, At + 60);
        Assert.Equal(landing, Fix(7_883));
        PlayerPositions.UpdateEntity(7_883, P + new Vector3(400, 0, 0), At + 250);
        Assert.Equal(landing, Fix(7_883));
        Assert.False(PlayerPositions.UpdateEntity(7_883, Q, At + 449, loose: true));
        Assert.Equal(landing, Fix(7_883));
        PlayerPositions.UpdateEntity(7_883, R, At + 450);
        Assert.Equal(new PlayerPositions.Fix(R, At + 450), Fix(7_883));
    }

    // Not a dash (7884): a vector 0.5 m long or one rising, a skill not known as a dash, a dash at someone else. Nor is your
    // own cast at yourself a fix of your position, whatever its 12 bytes (an older position lets a looser one in).
    [Fact]
    public void Only_Your_Known_Dashes_At_Yourself_With_A_Unit_Vector_Count()
    {
        using var parser = Parser(Scene(), 7_884);
        PlayerPositions.UpdateEntity(7_884, P, At - 5_000);

        Assert.True(Parse(parser, Dash(7_884, 17_000_100, new Vector3(50, 0, 0)), At));
        Assert.True(Parse(parser, Dash(7_884, 17_000_100, new Vector3(100, 0, 20)), At + 100));
        Assert.True(Parse(parser, Dash(7_884, 17_000_102, new Vector3(100, 0, 0)), At + 200));
        Assert.True(Parse(parser, Aimed(0x02, 7_884, 17_000_100, 7_802, new Vector3(100, 0, 0), cooldown: 500), At + 300));
        Assert.True(Parse(parser, Aimed(0x02, 7_884, 1_234_567, 7_884, Q), At + 400));

        Assert.Equal(new PlayerPositions.Fix(P, At - 5_000), Fix(7_884));
        Assert.Null(PlayerPositions.DashLandsAt(7_884));
    }

    // A looser position of yours stamped after a dash's landing, with no exact one since (7885): newer than that guess, it
    // shows instead; the dash still lands when it said (DashLandsAt).
    [Fact]
    public void A_Looser_Position_After_A_Dashs_Landing_Shows_Instead_Of_It()
    {
        PlayerPositions.UpdateEntity(7_885, P, At);
        PlayerPositions.Dashed(7_885, new Vector2(1, 0), 7.0, At);
        Assert.Equal(new PlayerPositions.Fix(P + new Vector3(700, 0, 0), At + 450), Fix(7_885));

        var later = P + new Vector3(2_000, 0, 0);
        Assert.True(PlayerPositions.UpdateEntity(7_885, later, At + 3_000, loose: true));
        Assert.Equal(new PlayerPositions.Fix(later, At + 3_000, Loose: true), Fix(7_885));
        Assert.Equal(At + 450, PlayerPositions.DashLandsAt(7_885));
    }

    // A dash never starts from a position of yours over 2 s old (7886): that old place would show as where you land,
    // fresh. The cast's own aura (in its ms) then places the start.
    [Fact]
    public void A_Dash_Never_Starts_From_A_Position_Over_2_Seconds_Old()
    {
        PlayerPositions.UpdateEntity(7_886, P, At - 60_000);
        PlayerPositions.Dashed(7_886, new Vector2(1, 0), 7.0, At);
        Assert.Equal(new PlayerPositions.Fix(P, At - 60_000), Fix(7_886));

        PlayerPositions.UpdateEntity(7_886, R, At);
        Assert.Equal(new PlayerPositions.Fix(R + new Vector3(700, 0, 0), At + 450), Fix(7_886));
    }

    // Where the server stops you (0x3F37 here) is a halt (7887): your position never runs on past it (OwnHeading). Another
    // exact source isn't one.
    [Fact]
    public void Where_The_Server_Stops_You_Is_A_Halt()
    {
        using var parser = Parser(Scene(), 7_887);
        Parse(parser, BuildFrame(0x3f, 0x37, [.. Varint(7_887), 1, 0, .. Xyz(P), 0, 0]), At);
        Assert.Equal(new PlayerPositions.Fix(P, At, Halt: true), Fix(7_887));

        Parse(parser, Aimed(0x09, 30_001, 1_803_315, 7_887, Q), At + 100);
        Assert.Equal(new PlayerPositions.Fix(Q, At + 100), Fix(7_887));
    }

    // A square of Ludra's Trial strikes whoever stands on it, so one that strikes you (7888) says you do. In it already,
    // right at its side too, you stay where you are, as of now; else your position goes to the spot in it nearest to your
    // last one, a metre in from its sides at your height, whatever an exact one just said, and to its middle without one.
    // It's a halt: your position never runs on out of it. Not one that strikes someone else, nor another NPC, nor a slice.
    // For a second it's the square under you. One that strikes you as you dash off leaves alone where you land.
    [Fact]
    public void A_Square_Of_Ludras_Trial_That_Strikes_You_Says_You_Stand_On_It()
    {
        NpcSight.Clear();
        try
        {
            using var parser = Parser(Scene(), 7_888);
            NpcSight.Saw(30_001, 2_920_771, P, At, dead: false);
            NpcSight.Saw(30_002, 2_920_772, P + new Vector3(600, 0, 0), At, dead: false);
            NpcSight.Saw(30_003, 2_301_014, P, At, dead: false);

            Parse(parser, Strike(7_802, 30_001), At);
            Parse(parser, Strike(7_888, 30_003), At);
            Parse(parser, BuildFrame(0x2a, 0x38, Strike(7_888, 30_001)), At);
            Assert.False(PlayerPositions.TryGet(7_888, out _));
            Assert.Equal(0, NpcSight.SquareUnderYou(At));

            AssertStruck(30_001, 100, P);
            Assert.Equal((30_001, 0), (NpcSight.SquareUnderYou(At + 1_100), NpcSight.SquareUnderYou(At + 1_101)));
            PlayerPositions.UpdateEntity(7_888, P + new Vector3(-150, 900, 40), At + 200);
            AssertStruck(30_001, 300, P + new Vector3(-150, 200, 40));
            PlayerPositions.UpdateEntity(7_888, P + new Vector3(-290, 299, 40), At + 400);
            AssertStruck(30_001, 550, P + new Vector3(-290, 299, 40));
            AssertStruck(30_002, 600, P + new Vector3(400, 200, 40));

            Assert.True(Parse(parser, Dash(7_888, 17_000_100, new Vector3(100, 0, 0)), At + 1_700));
            Assert.True(Parse(parser, Strike(7_888, 30_002), At + 1_730));
            Assert.Equal(new PlayerPositions.Fix(P + new Vector3(1_100, 200, 40), At + 2_150), Fix(7_888));
            Assert.Equal(30_002, NpcSight.SquareUnderYou(At + 1_730));
            NpcSight.Clear();
            Assert.Equal(0, NpcSight.SquareUnderYou(At + 1_730));

            void AssertStruck(int square, long after, Vector3 spot)
            {
                Assert.True(Parse(parser, Strike(7_888, square), At + after));
                Assert.Equal(new PlayerPositions.Fix(spot, At + after, Halt: true), Fix(7_888));
                Assert.Equal(square, NpcSight.SquareUnderYou(At + after));
            }
        }
        finally
        {
            NpcSight.Clear();
        }
    }

    // A square's strike (0x0438) as the safe one's come, without damage: who's struck, 0, 0, the square, its skill and the rest.
    private static byte[] Strike(int target, int square) =>
        BuildFrame(0x04, 0x38, [.. Varint(target), 0, 0, .. Varint(square), .. BitConverter.GetBytes(1_803_013), 0x41, 2, 0xff, 0x2d, 0xbf, 0x0a, 1, 0, 0, 0, 0x90, 0x4e, 1, 0]);

    private static PacketFrameParser Parser(SceneLiveReadModel scene, int self) =>
        new(SceneSinkFactory.CreateForLive(scene)(), null, null, new PacketPlayerGroupState { LocalPlayerId = self });

    // A scene whose journal holds everything, to read back what was journaled.
    private static SceneLiveReadModel Scene() => new() { KeepsWholeJournal = true };

    private static bool Parse(PacketFrameParser parser, byte[] frame, long at) =>
        parser.ParsePacketEntry(frame, new TcpConnection(1, 2, 3, 4), new PacketProcessingTimestamp(at, 0), 1);

    private static PlayerPositions.Fix Fix(int entityId)
    {
        Assert.True(PlayerPositions.TryGet(entityId, out var fix));
        return fix;
    }

    private static List<PlayerPositions.Seen> InSight(long now)
    {
        List<PlayerPositions.Seen> seen = [];
        PlayerPositions.CopyInSight(now, seen);
        return seen;
    }

    private static List<HiddenCubes.Cube> Cubes()
    {
        List<HiddenCubes.Cube> cubes = [];
        HiddenCubes.CopyTo(cubes);
        return cubes;
    }

    // The journal's positions of an entity, in order: opcode and place.
    private static List<(int Opcode, Vector3 Position)> Positions(SceneLiveReadModel scene, int entityId)
    {
        List<(int, Vector3)> positions = [];
        var journal = scene.Journal;
        var cursor = journal.CreateCursor(journal.FirstObservationOrdinal);
        while (cursor.NextObservationOrdinal < journal.NextObservationOrdinal)
        {
            var result = journal.ReadEntries(cursor, ObservedEventJournal.SegmentCapacity, entries =>
            {
                for (var i = 0; i < entries.Count; i++)
                {
                    var entry = entries[i];
                    if (entry.Domain == ObservedEventDomain.State && entry.State.StateCode == StateCodes.Position && entry.State.EntityId == entityId)
                        positions.Add((entry.Opcode, StateCodes.UnpackPosition(entry.State.Value0, entry.State.Value1)));
                }
            });
            cursor = result.Cursor;
        }

        return positions;
    }

    // An aimed skill (0x0238 anyone's, 0x0938 an NPC's): [source][mode 0][skill][marker 1][flag][target][bearing][x, y, z]
    // [the cooldown part: 0, 1, 0, its ms], the cooldown 16 bytes into the tail as aimed skills have it.
    private static byte[] Aimed(byte opcode0, int source, uint skill, int target, Vector3 at, byte flag = 2, int cooldown = 1_500) =>
        BuildFrame(opcode0, 0x38, [.. Varint(source), 0, .. BitConverter.GetBytes(skill), 1, flag, .. Varint(target), .. BitConverter.GetBytes(1.5f), .. Xyz(at), 0, 1, 0, .. Varint(cooldown)]);

    // Your dash, cast at yourself with its 500 ms cooldown: its 12 bytes where it goes.
    private static byte[] Dash(int self, uint skill, Vector3 way) => Aimed(0x02, self, skill, self, way, cooldown: 500);

    // The own-character packet of `self`: the header (OwnCharacterNumberTests), then the announced spot somewhere or not.
    private static byte[] OwnCharacter(int self, bool withSpot) =>
        BuildFrame(0x33, 0x36, [.. Varint(self), .. OwnCharacterNumberTests.Header[1..], .. new byte[40], .. (withSpot ? MapArrivalTests.Spot : new byte[12]), .. new byte[520]]);

    // The frames of the reader's theories, as named there; `P` where they hold a place.
    private static byte[] Frame(string name)
    {
        var npc = Varint(30_001);
        var you = Varint(7_801);
        byte[] instance = [0x81, 0x80, 0x80, 0x01];
        byte[] tail = [0x85, 0x01, 0, 0, 0, 0, 0, 0];
        return name switch
        {
            "0938" => Aimed(0x09, 30_001, 1_803_315, 7_801, P),
            "0938 flag 0" => Aimed(0x09, 30_001, 1_803_315, 7_801, P, flag: 0),
            "0938 at 7802" => Aimed(0x09, 30_001, 1_803_315, 7_802, P),
            "0938 by you" => Aimed(0x09, 7_801, 1_803_315, 7_801, P),
            "0938 15 bytes" => BuildFrame(0x09, 0x38, [.. npc, 0, .. BitConverter.GetBytes(1_803_315), 1, 2, .. you, .. BitConverter.GetBytes(1.5f), .. Xyz(P)[..11]]),
            "0938 off the map" => Aimed(0x09, 30_001, 1_803_315, 7_801, P with { X = 2e7f }),
            "1c38" => BuildFrame(0x1c, 0x38, [.. Varint(7_802), 0, .. BitConverter.GetBytes(14_342_350), 1, 2, .. you, 0, 0, 0, 0, .. Xyz(P), 0, 0, 0, 0, 1]),
            "0338" => BuildFrame(0x03, 0x38, [.. Varint(7_802), 0, .. you, .. BitConverter.GetBytes(14_342_350), 1, .. instance, .. Xyz(P), .. tail]),
            "0338 1-byte varint" => BuildFrame(0x03, 0x38, [.. Varint(7_802), 0, .. you, .. BitConverter.GetBytes(14_342_350), 1, .. instance, .. Xyz(P), .. tail[1..]]),
            "0338 3-byte ids" => BuildFrame(0x03, 0x38, [.. Varint(30_002), 0, .. Varint(17_801), .. BitConverter.GetBytes(14_342_350), 1, .. instance, .. Xyz(P), .. tail]),
            "0338 trial wave" => BuildFrame(0x03, 0x38, [.. npc, 0, .. you, .. BitConverter.GetBytes(1_803_012), 1, .. instance, .. Xyz(P), .. tail]),
            "0338 7-digit skill" => BuildFrame(0x03, 0x38, [.. npc, 0, .. you, .. BitConverter.GetBytes(1_801_881), 1, .. instance, .. Xyz(P), .. tail]),
            "0338 21 bytes" => BuildFrame(0x03, 0x38, [.. Varint(7_802), 0, .. you, .. BitConverter.GetBytes(14_342_350), 1, .. instance, .. Xyz(P), .. tail, 0]),
            "0e38" => BuildFrame(0x0e, 0x38, [.. npc, 2, .. you, .. BitConverter.GetBytes(1_803_315), 1, .. instance, .. Xyz(P), .. new byte[6], .. Xyz(Q)]),
            "0e38 7 bytes" => BuildFrame(0x0e, 0x38, [.. npc, 2, .. you, .. BitConverter.GetBytes(1_803_315), 1, .. instance, .. Xyz(P), .. new byte[7], .. Xyz(Q)]),
            "0e38 29 bytes" => BuildFrame(0x0e, 0x38, [.. npc, 2, .. you, .. BitConverter.GetBytes(1_803_315), 1, .. instance, .. Xyz(P), .. new byte[5], .. Xyz(Q)]),
            "0e38 32 bytes" => BuildFrame(0x0e, 0x38, [.. npc, 2, .. you, .. BitConverter.GetBytes(1_803_315), 1, .. instance, .. Xyz(P), .. new byte[8], .. Xyz(Q)]),
            "0e38 by you" => BuildFrame(0x0e, 0x38, [.. you, 2, .. you, .. BitConverter.GetBytes(1_803_315), 1, .. instance, .. Xyz(P), .. new byte[6], .. Xyz(Q)]),
            "1638" => BuildFrame(0x16, 0x38, [.. you, .. npc, .. BitConverter.GetBytes(17_270_247), .. Xyz(P), 1, 0, 0]),
            "1638 4 bytes after" => BuildFrame(0x16, 0x38, [.. you, .. npc, .. BitConverter.GetBytes(17_270_247), .. Xyz(P), 1, 0, 0, 0]),
            "1638 of 7802" => BuildFrame(0x16, 0x38, [.. Varint(7_802), .. npc, .. BitConverter.GetBytes(17_270_247), .. Xyz(P), 1, 0, 0]),
            "3e37" => BuildFrame(0x3e, 0x37, [.. you, 1, 0, .. Xyz(P), 0, 0]),
            "3f37" => BuildFrame(0x3f, 0x37, [.. you, 1, 0, .. Xyz(P), 0, 0]),
            "3f37 3 bytes after" => BuildFrame(0x3f, 0x37, [.. you, 1, 0, .. Xyz(P), 0, 0, 0]),
            "3f37 of 7802" => BuildFrame(0x3f, 0x37, [.. Varint(7_802), 1, 0, .. Xyz(P), 0, 0]),
            "0238 you first" => BuildFrame(0x02, 0x38, [.. you, 1, 0, .. Xyz(P), 0, 0]),
            "0438 you first" => BuildFrame(0x04, 0x38, [.. you, 1, 0, .. Xyz(P), 0, 0]),
            "1438 you first" => BuildFrame(0x14, 0x38, [.. you, .. npc, 0, 0, 0, 0, .. Xyz(P), 0, 0, 0]),
            "1538 you first" => BuildFrame(0x15, 0x38, [.. you, .. npc, 0, 0, 0, 0, .. Xyz(P), 0, 0, 0]),
            _ => throw new ArgumentOutOfRangeException(nameof(name)),
        };
    }

    private static byte[] Xyz(Vector3 at) => [.. BitConverter.GetBytes(at.X), .. BitConverter.GetBytes(at.Y), .. BitConverter.GetBytes(at.Z)];

    private static byte[] Varint(int value)
    {
        List<byte> bytes = [];
        for (; value >= 0x80; value >>= 7)
            bytes.Add((byte)(value | 0x80));
        bytes.Add((byte)value);
        return [.. bytes];
    }
}
