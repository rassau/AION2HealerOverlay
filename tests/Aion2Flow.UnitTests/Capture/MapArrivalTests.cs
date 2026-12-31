using System.Buffers.Binary;
using System.Numerics;
using Cloris.Aion2Flow.Capture;
using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.Protocol.Packets;
using Cloris.Aion2Flow.SceneRuntime;
using Cloris.Aion2Flow.Tests.Support;

using static Cloris.Aion2Flow.Tests.Capture.TransportTestData;

namespace Cloris.Aion2Flow.Tests.Capture;

// Arrivals clear the capture's stores (GroupLeaves' ties among them), so this runs apart from the others that fill them.
[Collection(CaptureStoresCollection.Name)]
public sealed class MapArrivalTests
{
    // Arriving where 0x2136 sent the player: 0x2336 until the game update of 11 Nov 2026, 0x5196 since (back in the open
    // world after Draupnir, 11 Nov 2026; out of Draupnir, 9 Nov 2026), 0xf84e since the one of 18 Nov 2026, 0x9ed7 since
    // the evening of 25 Nov 2026, 0xc836 since the one of 2 Dec 2026, 0x6fbf since the one first seen on 10 Dec 2026, 0x1678
    // since Season 2's, first seen on 16 Dec 2026, 0xbc30 since the one of 23 Dec 2026, 0x63b9 since the one of 30 Dec 2026 (all
    // made up: a place, 2 bytes and a count where the game puts them; then each one byte short). Without it no map change
    // counted after the first.
    [Theory]
    [InlineData("1E5196B4143E670348D05D29C73FA9B74500000100000000000000", true)]
    [InlineData("1E2336000000000000473441C8DA535D4800301C4604000000D627", true)]
    [InlineData("1EF84E00000000D20400E640468040B7C600E0AC43030000000000", true)]
    [InlineData("1E9ED70A1D58C7EB8EB4C700CED746E74700000000000005000000", true)]
    [InlineData("1EC836000080426F4710C00848002EDB453A910500000000000000", true)]
    [InlineData("1E6FBF0041B74620218BC7000078465C2100000000000003000000", true)]
    [InlineData("1E16780041B74620218BC700007846000000000000030000005C21", true)]
    [InlineData("1EBC3000000000000000000041B74620218BC70000784603000000", true)]
    [InlineData("1E63B900000000000000000041B74620218BC70000784603000000", true)]
    [InlineData("150140560400000000000000000000000100", false)]
    [InlineData("0B5196B4143E670348D05D29", false)]
    [InlineData("19F84E00000000D20400E640468040B7C600E0AC4303", false)]
    [InlineData("199ED70A1D58C7EB8EB4C700CED746E7470000000000", false)]
    [InlineData("19C836000080426F4710C00848002EDB453A91050000", false)]
    [InlineData("196FBF0041B74620218BC7000078465C210000000000", false)]
    [InlineData("1916780041B74620218BC70000784600000000000003", false)]
    [InlineData("19BC3000000000000000000041B74620218BC7000078", false)]
    [InlineData("1963B900000000000000000041B74620218BC7000078", false)]
    public void Arrival_Is_Known_By_Each_Opcode(string hex, bool arrival) =>
        Assert.Equal(arrival, Packet2336ArrivalParser.TryParse(Convert.FromHexString(hex)));

    // The backup for an arrival renamed once more (PacketStateHandler.ParseMapArrivalByPosition): a packet holding the
    // x, y, z a 0x2136 announced, at most 60 s after it. The spot is map 1010's from the replay fixture of 29 Jul 2026.
    private const long Announced = 1_794_600_000_000;
    private const uint X = 0xc7581d0a, Y = 0xc7b48eeb, Z = 0x46d7ce00;
    internal static readonly byte[] Spot = Convert.FromHexString("0A1D58C7EB8EB4C700CED746");

    [Theory]
    [InlineData(0, true)]
    [InlineData(60_000, true)]
    [InlineData(60_001, false)]
    [InlineData(-1, false)]
    public void The_Backup_Waits_60_Seconds_For_The_Spot(long after, bool match) =>
        Assert.Equal(match, Armed().MatchArrivalBackup(Spot, Announced + after));

    [Fact]
    public void A_Packet_Past_The_60_Seconds_Ends_The_Wait()
    {
        var state = Armed();

        Assert.False(state.MatchArrivalBackup([], Announced + 60_001));
        Assert.False(state.MatchArrivalBackup(Spot, Announced + 5_000));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    [InlineData(13)]
    public void The_Spot_Counts_Anywhere_In_The_Body(int offset)
    {
        var body = new byte[25];
        Spot.CopyTo(body, offset);

        Assert.True(Armed().MatchArrivalBackup(body, Announced));
    }

    [Fact]
    public void Without_The_Whole_Spot_It_Waits_On()
    {
        var state = Armed();
        byte[] oneBitOff = [.. Spot];
        oneBitOff[^1] ^= 1;

        Assert.False(state.MatchArrivalBackup(oneBitOff, Announced));
        Assert.False(state.MatchArrivalBackup(Spot.AsSpan(1), Announced));
        Assert.True(state.MatchArrivalBackup(Spot, Announced + 1));
    }

    // Twelve zero bytes would turn up in almost any packet.
    [Fact]
    public void A_Spot_Of_Zeros_Arms_Nothing()
    {
        var state = new PacketPlayerGroupState();
        state.ArmArrivalBackup(0, 0, 0, Announced);

        Assert.False(state.MatchArrivalBackup(new byte[24], Announced));
    }

    [Fact]
    public void A_New_Announcement_Replaces_The_Spot_And_The_Time()
    {
        var state = Armed();
        state.ArmArrivalBackup(Z, Y, X, Announced + 3_000);

        Assert.False(state.MatchArrivalBackup(Spot, Announced + 3_000));
        Assert.True(state.MatchArrivalBackup([.. Spot[8..], .. Spot[4..8], .. Spot[..4]], Announced + 63_000));
    }

    // Through the frame parser: a 0x2136 to map 1010 arms the backup, the known arrival ends the wait.
    [Fact]
    public void The_Known_Arrival_Ends_The_Wait()
    {
        var group = new PacketPlayerGroupState();
        using var parser = new PacketFrameParser(SceneSinkFactory.CreateForLive(new SceneLiveReadModel())(), null, null, group);

        Assert.True(Parse(parser, Announcement()));
        Assert.True(group.MatchArrivalBackup(Spot, Announced));
        Assert.True(Parse(parser, Arrival()));
        Assert.False(group.MatchArrivalBackup(Spot, Announced));
    }

    // The arrival since the game update of 2 Dec 2026, 0xc836 with the spot after 2 zero bytes, is read by its name: the
    // backup found it until then, writing its warning to the log (app.log) at every arrival.
    [Fact]
    public void The_Arrival_Of_2_Dec_2026_Ends_The_Wait_Without_A_Warning()
    {
        var group = new PacketPlayerGroupState();
        using var parser = new PacketFrameParser(SceneSinkFactory.CreateForLive(new SceneLiveReadModel())(), null, null, group);
        List<string> logged = [];
        var sink = CaptureLog.Sink;
        CaptureLog.Sink = (level, message) =>
        {
            if (message.Contains("0xc836", StringComparison.Ordinal))
                logged.Add($"{level}: {message}");
        };
        try
        {
            Assert.True(Parse(parser, Announcement()));
            Assert.True(Parse(parser, BuildFrame(0xc8, 0x36, [0, 0, .. Spot, 0x3a, 0x91, 5, 0, 0, 0, 0, 0, 0, 0])));
        }
        finally
        {
            CaptureLog.Sink = sink;
        }

        Assert.False(group.MatchArrivalBackup(Spot, Announced));
        Assert.Empty(logged);
    }

    // And 0x6fbf since the one first seen on 10 Dec 2026, in 0x9ed7's layout again: the spot first.
    [Fact]
    public void The_Arrival_Of_10_Dec_2026_Ends_The_Wait_Without_A_Warning()
    {
        var group = new PacketPlayerGroupState();
        using var parser = new PacketFrameParser(SceneSinkFactory.CreateForLive(new SceneLiveReadModel())(), null, null, group);
        var logged = Logged("0x6fbf", () =>
        {
            Assert.True(Parse(parser, Announcement()));
            Assert.True(Parse(parser, BuildFrame(0x6f, 0xbf, [.. Spot, 0x5c, 0x21, 0, 0, 0, 0, 0, 0, 3, 0, 0, 0])));
        });

        Assert.False(group.MatchArrivalBackup(Spot, Announced));
        Assert.Empty(logged);
    }

    // And 0x1678 since Season 2's (16 Dec 2026), 0x6fbf's layout with its 2 bytes moved to the end: the backup found it until
    // then (27 warnings that evening).
    [Fact]
    public void The_Arrival_Of_16_Dec_2026_Ends_The_Wait_Without_A_Warning()
    {
        var group = new PacketPlayerGroupState();
        using var parser = new PacketFrameParser(SceneSinkFactory.CreateForLive(new SceneLiveReadModel())(), null, null, group);
        var logged = Logged("0x1678", () =>
        {
            Assert.True(Parse(parser, Announcement()));
            Assert.True(Parse(parser, BuildFrame(0x16, 0x78, [.. Spot, 0, 0, 0, 0, 0, 0, 3, 0, 0, 0, 0x5c, 0x21])));
        });

        Assert.False(group.MatchArrivalBackup(Spot, Announced));
        Assert.Empty(logged);
    }

    // And 0xbc30 since the one of 23 Dec and 0x63b9 since the one of 30 Dec 2026, the spot after 8 bytes; also to a map the game
    // data doesn't know: the overlay changes to it all the same (its number stands for its name), as it does to the Abyss
    // Outland, which the packs lack and MapAdditions names.
    [Theory]
    [InlineData(0xbc, 0x30, 1_010u)]
    [InlineData(0x63, 0xb9, 1_010u)]
    [InlineData(0x63, 0xb9, 190u)]
    [InlineData(0x63, 0xb9, 123_456u)]
    public void The_Arrivals_Of_Late_Dec_2026_End_The_Wait_Without_A_Warning(int opcode0, int opcode1, uint map)
    {
        var group = new PacketPlayerGroupState();
        var scene = new SceneLiveReadModel();
        using var parser = new PacketFrameParser(SceneSinkFactory.CreateForLive(scene)(), null, null, group);
        var logged = Logged($"0x{opcode0:x2}{opcode1:x2}", () =>
        {
            Assert.True(Parse(parser, Announcement(map)));
            Assert.True(Parse(parser, BuildFrame((byte)opcode0, (byte)opcode1, [0, 0, 0, 0, 0, 0, 0, 0, .. Spot, 3, 0, 0, 0])));
        });

        Assert.False(group.MatchArrivalBackup(Spot, Announced));
        Assert.Empty(logged);
        scene.Owner.Refresh();
        Assert.Equal(map, scene.Owner.Boundary.CurrentMapId);
    }

    // A map's number the game data doesn't know counts only in a frame the stream brings: not in a packet that isn't whole
    // frames, in which the parser looks for some; one it knows does there too.
    [Theory]
    [InlineData(1_010u, true)]
    [InlineData(123_456u, false)]
    public void An_Unknown_Map_In_A_Slice_Is_No_Announcement(uint map, bool counts)
    {
        var group = new PacketPlayerGroupState();
        using var parser = new PacketFrameParser(SceneSinkFactory.CreateForLive(new SceneLiveReadModel())(), null, null, group);
        Parse(parser, [0x00, .. Announcement(map), .. PacketTransportCodec.Pattern]);

        Assert.Equal(counts, group.MatchArrivalBackup(Spot, Announced));
    }

    // A made-up 0x7ca5 holding the spot, which no case reads, is the arrival: alone or in an LZ4 container (5 of the 47
    // recorded arrivals came in one). It ends the wait, so another such frame can't switch the map once more, and the
    // log (app.log) names its code.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void An_Unread_Frame_Holding_The_Spot_Is_The_Arrival(bool inLz4Container)
    {
        var group = new PacketPlayerGroupState();
        using var parser = new PacketFrameParser(SceneSinkFactory.CreateForLive(new SceneLiveReadModel())(), null, null, group);
        var arrival = BuildFrame(0x7c, 0xa5, [0, 0, 0, 0, 0, 0, .. Spot, 1, 0, 0, 0, 0, 0]);
        List<string> logged = [];
        var sink = CaptureLog.Sink;
        CaptureLog.Sink = (level, message) =>
        {
            if (message.Contains("0x7ca5", StringComparison.Ordinal))
                logged.Add($"{level}: {message}");
        };
        try
        {
            Assert.True(Parse(parser, Announcement()));
            Assert.True(Parse(parser, inLz4Container ? BuildCompressedFrame(arrival) : arrival));
        }
        finally
        {
            CaptureLog.Sink = sink;
        }

        Assert.False(group.MatchArrivalBackup(Spot, Announced));
        Assert.Equal(
            "Warning: Map arrival found by the announced position in packet 0x7ca5: the game may have renamed the arrival packet (known: 2336, 5196, f84e, 9ed7, c836, 6fbf, 1678, bc30, 63b9).",
            Assert.Single(logged));
    }

    // Only frames as the stream brings them count. The parser tries the body of a frame it can't read (a 0x2a38 too
    // short for one) as a frame of its own, and in a packet that isn't whole frames (here a bad length byte first) it
    // looks at each offset for a frame ending with the transport pattern: each time a made-up 0x7ca5 holding the spot,
    // which isn't taken for the arrival.
    [Fact]
    public void A_Slice_Holding_The_Spot_Is_No_Arrival()
    {
        var group = new PacketPlayerGroupState();
        using var parser = new PacketFrameParser(SceneSinkFactory.CreateForLive(new SceneLiveReadModel())(), null, null, group);

        Assert.True(Parse(parser, Announcement()));
        Assert.False(Parse(parser, BuildFrame(0x2a, 0x38, BuildFrame(0x7c, 0xa5, Spot))));
        Assert.False(Parse(parser, [0x00, .. BuildFrame(0x7c, 0xa5, Spot), .. PacketTransportCodec.Pattern]));
        Assert.True(group.MatchArrivalBackup(Spot, Announced));
    }

    // A force member's position (0x2c96) can hold where they land: it came 50 and 400 ms before 2 arrivals. GroupLeaves reads
    // it on the way (whose it is; these first 8 bytes are no character's), and still it's no arrival.
    [Fact]
    public void A_Force_Position_Holding_The_Spot_Is_Still_No_Arrival()
    {
        var group = new PacketPlayerGroupState();
        using var parser = new PacketFrameParser(SceneSinkFactory.CreateForLive(new SceneLiveReadModel())(), null, null, group);

        Assert.True(Parse(parser, Announcement()));
        Assert.False(Parse(parser, BuildFrame(0x2c, 0x96, [.. Spot, .. new byte[24]])));
        Assert.True(group.MatchArrivalBackup(Spot, Announced));
    }

    // The frames read for where you stand (PacketOwnPositionParser; no "you" here) go on to the backup as before: one
    // holding the spot is the arrival, its code in the warning; without the announcement it's nothing.
    [Theory]
    [InlineData(0x03, 0x38)]
    [InlineData(0x09, 0x38)]
    [InlineData(0x0e, 0x38)]
    [InlineData(0x16, 0x38)]
    [InlineData(0x1c, 0x38)]
    [InlineData(0x3e, 0x37)]
    [InlineData(0x3f, 0x37)]
    public void A_Frame_Read_For_Your_Position_Holding_The_Spot_Is_Still_The_Arrival(int opcode0, int opcode1)
    {
        var frame = BuildFrame((byte)opcode0, (byte)opcode1, [0, 0, 0, 0, 0, 0, .. Spot, 1, 0, 0, 0, 0, 0]);
        var group = new PacketPlayerGroupState();
        using var parser = new PacketFrameParser(SceneSinkFactory.CreateForLive(new SceneLiveReadModel())(), null, null, group);
        var logged = Logged($"0x{opcode0:x2}{opcode1:x2}", () =>
        {
            Assert.True(Parse(parser, Announcement()));
            Assert.True(Parse(parser, frame));
        });

        Assert.False(group.MatchArrivalBackup(Spot, Announced));
        Assert.Single(logged);
        using var fresh = new PacketFrameParser(SceneSinkFactory.CreateForLive(new SceneLiveReadModel())(), null, null, new PacketPlayerGroupState());
        Assert.False(Parse(fresh, frame));
    }

    // An NPC's aimed skill at you (7861) whose place is the spot: where you stand, exact, and still the arrival.
    [Fact]
    public void An_Aimed_Skill_At_You_Holding_The_Spot_Is_Your_Position_And_Still_The_Arrival()
    {
        var group = new PacketPlayerGroupState { LocalPlayerId = 7_861 };
        using var parser = new PacketFrameParser(SceneSinkFactory.CreateForLive(new SceneLiveReadModel())(), null, null, group);
        // [30001][0][skill 1803315][1][2][7861][bearing][the spot][the cooldown part: 0, 1, 0, 1,500 ms]
        var aimed = BuildFrame(0x09, 0x38, [0xb1, 0xea, 0x01, 0, .. BitConverter.GetBytes(1_803_315), 1, 2, 0xb5, 0x3d, .. BitConverter.GetBytes(1.5f), .. Spot, 0, 1, 0, 0xdc, 0x0b]);
        var logged = Logged("0x0938", () =>
        {
            Assert.True(Parse(parser, Announcement()));
            Assert.True(Parse(parser, aimed));
        });

        Assert.Single(logged);
        Assert.False(group.MatchArrivalBackup(Spot, Announced));
        Assert.True(PlayerPositions.TryGet(7_861, out var fix));
        Assert.Equal(new PlayerPositions.Fix(new Vector3(BitConverter.ToSingle(Spot, 0), BitConverter.ToSingle(Spot, 4), BitConverter.ToSingle(Spot, 8)), Announced), fix);
    }

    // The log lines naming `code` while `act` runs.
    private static List<string> Logged(string code, Action act)
    {
        List<string> logged = [];
        var sink = CaptureLog.Sink;
        CaptureLog.Sink = (level, message) =>
        {
            if (message.Contains(code, StringComparison.Ordinal))
                logged.Add($"{level}: {message}");
        };
        try
        {
            act();
        }
        finally
        {
            CaptureLog.Sink = sink;
        }

        return logged;
    }

    private static PacketPlayerGroupState Armed()
    {
        var state = new PacketPlayerGroupState();
        state.ArmArrivalBackup(X, Y, Z, Announced);
        return state;
    }

    // A teleport (2) to the map (1010 at first), to the spot.
    internal static byte[] Announcement(uint map = 1_010)
    {
        var body = new byte[38];
        body[0] = 1;
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(4), map);
        Spot.CopyTo(body, 16);
        body[32] = 2;
        return BuildFrame(0x21, 0x36, body);
    }

    // The known arrival (0x2336) at the spot: after an announcement, the arrival there.
    internal static byte[] Arrival() => BuildFrame(0x23, 0x36, [0, 0, 0, 0, 0, 0, .. Spot, 1, 0, 0, 0, 0, 0]);

    private static bool Parse(PacketFrameParser parser, byte[] frame) =>
        parser.ParsePacketEntry(frame, new TcpConnection(1, 2, 3, 4), new PacketProcessingTimestamp(Announced, 0), 1);
}
