using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.SceneRuntime;
using Cloris.Aion2Flow.SceneRuntime.Journal;
using Cloris.Aion2Flow.SceneRuntime.Observation;
using Cloris.Aion2Flow.Tests.Support;

using static Cloris.Aion2Flow.Tests.Capture.TransportTestData;

namespace Cloris.Aion2Flow.Tests.Capture;

// The game's "dungeon cleared" (DungeonCleared), read on the way through the frame parser for the player history: 0x0044
// with any body, or 0x0244 with exactly 00 00 (b135: the game skipped 0x0244 twice on 16 Dec 2026, never 0x0044), not the
// "leaving the instance" (0x0540, the same body), nor a 0x0244 with a longer, shorter or other body, nor the 0x0344 and
// 0x0444 after a clear; the frame still goes on unread. Its count is the process's, so this runs apart from the other
// classes that parse frames (CaptureStoresCollection), and an arrival here clears their stores.
[Collection(CaptureStoresCollection.Name)]
public sealed class DungeonClearedTests
{
    private const long At = 1_796_000_000_000;

    // The 0x0044 made up: 04 00, then 95 zero bytes where the game puts its member blocks (97-114 bytes recorded); alone, and
    // in an LZ4 container, as 15 of the 16 recorded came.
    [Fact]
    public void A_0x0044_And_A_0x0244_With_The_Body_00_00_Count_Once_Each()
    {
        using var parser = new PacketFrameParser(SceneSinkFactory.CreateForLive(new SceneLiveReadModel())(), null, null, new PacketPlayerGroupState());
        var before = DungeonCleared.Count;
        var cleared = BuildFrame(0x00, 0x44, [0x04, 0x00, .. new byte[95]]);

        Parse(parser, cleared);
        Assert.Equal(before + 1, DungeonCleared.Count);
        Parse(parser, BuildCompressedFrame(cleared));
        Assert.Equal(before + 2, DungeonCleared.Count);
        Parse(parser, BuildFrame(0x02, 0x44, [0x00, 0x00]));
        Assert.Equal(before + 3, DungeonCleared.Count);

        foreach (var other in (byte[][])[BuildFrame(0x05, 0x40, [0x00, 0x00]), BuildFrame(0x02, 0x44, [0x00]), BuildFrame(0x02, 0x44, [0x00, 0x00, 0x00]),
                     BuildFrame(0x02, 0x44, [0x01, 0x00]), BuildFrame(0x03, 0x44, [0x00, 0x00]), BuildFrame(0x03, 0x44, new byte[72]), BuildFrame(0x04, 0x44, new byte[41])])
            Parse(parser, other);
        Assert.Equal(before + 3, DungeonCleared.Count);
    }

    // Only as the stream brings it, as the group frames (GroupLeavesTests): not inside another frame's body nor in a packet
    // that isn't whole frames (slices the parser tries out), either of the two. And a 0x0244 goes on to the rest of the
    // parser as before: one holding the spot a teleport announced is the arrival (the backup, MapArrivalTests).
    [Fact]
    public void Only_As_The_Stream_Brings_It_And_The_Frame_Goes_On()
    {
        var group = new PacketPlayerGroupState();
        using var parser = new PacketFrameParser(SceneSinkFactory.CreateForLive(new SceneLiveReadModel())(), null, null, group);
        var before = DungeonCleared.Count;

        foreach (var cleared in (byte[][])[BuildFrame(0x02, 0x44, [0x00, 0x00]), BuildFrame(0x00, 0x44, [0x04, 0x00])])
        {
            Parse(parser, BuildFrame(0x2a, 0x38, cleared));
            Parse(parser, [0x00, .. cleared, .. PacketTransportCodec.Pattern]);
        }

        Assert.Equal(before, DungeonCleared.Count);

        Assert.True(Parse(parser, MapArrivalTests.Announcement()));
        Assert.True(Parse(parser, BuildFrame(0x02, 0x44, [0, 0, 0, 0, 0, 0, .. MapArrivalTests.Spot, 1, 0, 0, 0, 0, 0])));
        Assert.False(group.MatchArrivalBackup(MapArrivalTests.Spot, At));
        Assert.Equal(before, DungeonCleared.Count);
    }

    // Each clear counted is journaled once for the scene too (StateCodes.DungeonCleared, b139: the time of "All fights" ends
    // at its last hit from then on), through the sinks as live; a 0x0244 with another body and a clear inside another
    // frame's body or in a packet that isn't whole frames neither count nor journal.
    [Fact]
    public void Each_Clear_Counted_Is_Journaled_Once()
    {
        using var harness = new SceneTestHarness();
        using var parser = new PacketFrameParser(harness.Sink, null, null, new PacketPlayerGroupState());
        var before = DungeonCleared.Count;

        Parse(parser, BuildFrame(0x00, 0x44, [0x04, 0x00, .. new byte[95]]));
        Assert.Equal((before + 1, 1), (DungeonCleared.Count, Clears(harness)));
        Parse(parser, BuildFrame(0x02, 0x44, [0x00, 0x00]));
        Assert.Equal((before + 2, 2), (DungeonCleared.Count, Clears(harness)));

        Parse(parser, BuildFrame(0x02, 0x44, [0x01, 0x00]));
        Parse(parser, BuildFrame(0x2a, 0x38, BuildFrame(0x00, 0x44, [0x04, 0x00])));
        Parse(parser, [0x00, .. BuildFrame(0x02, 0x44, [0x00, 0x00]), .. PacketTransportCodec.Pattern]);
        Assert.Equal((before + 2, 2), (DungeonCleared.Count, Clears(harness)));
    }

    private static bool Parse(PacketFrameParser parser, byte[] packet) =>
        parser.ParsePacketEntry(packet, new TcpConnection(1, 2, 3, 4), new PacketProcessingTimestamp(At, 0), 1);

    // The clears the harness's scene journaled.
    private static int Clears(SceneTestHarness harness)
    {
        var (journal, clears) = (harness.Journal, 0);
        var cursor = journal.CreateCursor(journal.FirstObservationOrdinal);
        while (cursor.NextObservationOrdinal < journal.NextObservationOrdinal)
        {
            cursor = journal.ReadEntries(cursor, ObservedEventJournal.SegmentCapacity, entries =>
            {
                for (var i = 0; i < entries.Count; i++)
                {
                    if (entries[i].Domain == ObservedEventDomain.State && entries[i].State.StateCode == StateCodes.DungeonCleared)
                        clears++;
                }
            }).Cursor;
        }

        return clears;
    }
}
