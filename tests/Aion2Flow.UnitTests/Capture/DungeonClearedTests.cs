using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.SceneRuntime;
using Cloris.Aion2Flow.Tests.Support;

using static Cloris.Aion2Flow.Tests.Capture.TransportTestData;

namespace Cloris.Aion2Flow.Tests.Capture;

// The game's "dungeon cleared" (0x0244 with the body 00 00, DungeonCleared), read on the way through the frame parser for the
// player history: only that opcode with exactly that body counts, not the "leaving the instance" (0x0540, the same body),
// nor a longer, shorter or other body; the frame still goes on unread. Its count is the process's, so this runs apart from
// the other classes that parse frames (CaptureStoresCollection), and an arrival here clears their stores.
[Collection(CaptureStoresCollection.Name)]
public sealed class DungeonClearedTests
{
    private const long At = 1_796_000_000_000;

    [Fact]
    public void Only_0x0244_With_The_Body_00_00_Counts()
    {
        using var parser = new PacketFrameParser(SceneSinkFactory.CreateForLive(new SceneLiveReadModel())(), null, null, new PacketPlayerGroupState());
        var before = DungeonCleared.Count;

        Parse(parser, BuildFrame(0x02, 0x44, [0x00, 0x00]));
        Assert.Equal(before + 1, DungeonCleared.Count);

        foreach (var other in (byte[][])[BuildFrame(0x05, 0x40, [0x00, 0x00]), BuildFrame(0x02, 0x44, [0x00]), BuildFrame(0x02, 0x44, [0x00, 0x00, 0x00]),
                     BuildFrame(0x02, 0x44, [0x01, 0x00]), BuildFrame(0x03, 0x44, [0x00, 0x00])])
            Parse(parser, other);
        Assert.Equal(before + 1, DungeonCleared.Count);
    }

    // Only as the stream brings it, as the group frames (GroupLeavesTests): not inside another frame's body nor in a packet
    // that isn't whole frames (slices the parser tries out). And a 0x0244 goes on to the rest of the parser as before: one
    // holding the spot a teleport announced is the arrival (the backup, MapArrivalTests).
    [Fact]
    public void Only_As_The_Stream_Brings_It_And_The_Frame_Goes_On()
    {
        var group = new PacketPlayerGroupState();
        using var parser = new PacketFrameParser(SceneSinkFactory.CreateForLive(new SceneLiveReadModel())(), null, null, group);
        var before = DungeonCleared.Count;
        var cleared = BuildFrame(0x02, 0x44, [0x00, 0x00]);

        Parse(parser, BuildFrame(0x2a, 0x38, cleared));
        Parse(parser, [0x00, .. cleared, .. PacketTransportCodec.Pattern]);
        Assert.Equal(before, DungeonCleared.Count);

        Assert.True(Parse(parser, MapArrivalTests.Announcement()));
        Assert.True(Parse(parser, BuildFrame(0x02, 0x44, [0, 0, 0, 0, 0, 0, .. MapArrivalTests.Spot, 1, 0, 0, 0, 0, 0])));
        Assert.False(group.MatchArrivalBackup(MapArrivalTests.Spot, At));
        Assert.Equal(before, DungeonCleared.Count);
    }

    private static bool Parse(PacketFrameParser parser, byte[] packet) =>
        parser.ParsePacketEntry(packet, new TcpConnection(1, 2, 3, 4), new PacketProcessingTimestamp(At, 0), 1);
}
