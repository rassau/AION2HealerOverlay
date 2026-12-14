using System.Buffers.Binary;
using System.Text;
using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.SceneRuntime;
using Cloris.Aion2Flow.Tests.Support;

using static Cloris.Aion2Flow.Tests.Capture.TransportTestData;

namespace Cloris.Aion2Flow.Tests.Capture;

// Join requests to your group finder listing (JoinRequests), for the player recap frame: a request (0x0797) is open until
// its applicant is taken in (0x0B97 with their character id), the game answers you (0x0997) while it's the only one open
// (the answer names no one), or 20 s are up; a second request from the same character replaces the first. The live store is
// the process's, so the class runs apart from the others that parse frames (CaptureStoresCollection).
[Collection(CaptureStoresCollection.Name)]
public sealed class JoinRequestsTests
{
    private const long At = 1_796_000_000_000;

    [Fact]
    public void Open_Until_Taken_In_Answered_Alone_Or_20_s_On()
    {
        var requests = new JoinRequests();
        Assert.Empty(requests.Open(0));
        requests.Observe(0x07, 0x97, Request(1, 2318, "Abcd"), 0);
        requests.Observe(0x07, 0x97, Request(2, 1316, "Efgh"), 1_000);
        var open = requests.Open(1_500);
        Assert.Equal([(2318, "Abcd"), (1316, "Efgh")], open);
        Assert.Same(open, requests.Open(1_600));

        requests.Observe(0x09, 0x97, [0, 0], 2_000);
        Assert.Equal(2, requests.Open(2_000).Length);
        requests.Observe(0x0b, 0x97, Taken(2, 1316, "Efgh"), 3_000);
        Assert.Equal([(2318, "Abcd")], requests.Open(3_000));
        requests.Observe(0x09, 0x97, [0, 0x3c], 4_000);
        Assert.Empty(requests.Open(4_000));

        requests.Observe(0x07, 0x97, Request(3, 2303, "Ijkl"), 5_000);
        requests.Observe(0x07, 0x97, Request(3, 2303, "Ijkl"), 6_000);
        Assert.Equal([(2303, "Ijkl")], requests.Open(6_000));
        Assert.Equal([(2303, "Ijkl")], requests.Open(25_999));
        Assert.Empty(requests.Open(26_000));

        // One run out isn't open any more, so an answer then is to the one left.
        requests.Observe(0x07, 0x97, Request(4, 2318, "Mnop"), 30_000);
        requests.Observe(0x07, 0x97, Request(5, 2318, "Qrst"), 45_000);
        requests.Observe(0x09, 0x97, [0, 0], 51_000);
        Assert.Empty(requests.Open(51_000));
    }

    // Their server is the one after the name (the party rows'), not the character id's where the two differ.
    [Fact]
    public void Their_Server_Is_The_One_After_The_Name()
    {
        var requests = new JoinRequests();
        requests.Observe(0x07, 0x97, Request(1, 1321, "Abcd", idServerId: 1314), 0);
        Assert.Equal([(1321, "Abcd")], requests.Open(0));
        requests.Observe(0x0b, 0x97, Taken(1, 1314, "Abcd"), 1_000);
        Assert.Empty(requests.Open(1_000));
    }

    [Fact]
    public void Only_A_Whole_Request_Counts()
    {
        var requests = new JoinRequests();
        var request = Request(1, 2318, "Abcd");
        foreach (var other in (byte[][])[request[..^1], [.. request, 0], Request(1, 999, "Abcd"), Request(1, 3000, "Abcd"), Request(1, 2318, "")])
            requests.Observe(0x07, 0x97, other, 0);
        requests.Observe(0x08, 0x97, Request(1, 2318, "Abcd"), 0);
        requests.Observe(0x07, 0x96, Request(1, 2318, "Abcd"), 0);
        Assert.Empty(requests.Open(0));
    }

    // Only as the stream brings them, as the group frames (GroupLeavesTests): not inside another frame's body nor in a packet
    // that isn't whole frames (slices the parser tries out).
    [Fact]
    public void The_Parser_Reads_Them_As_The_Stream_Brings_Them()
    {
        using var parser = new PacketFrameParser(SceneSinkFactory.CreateForLive(new SceneLiveReadModel())(), null, null, new PacketPlayerGroupState());
        var request = BuildFrame(0x07, 0x97, Request(0x1234, 2318, "Mnop"));

        Parse(parser, BuildFrame(0x2a, 0x38, request));
        Parse(parser, [0x00, .. request, .. PacketTransportCodec.Pattern]);
        Assert.DoesNotContain((2318, "Mnop"), JoinRequests.Live.Open(Environment.TickCount64));
        Parse(parser, request);
        Assert.Contains((2318, "Mnop"), JoinRequests.Live.Open(Environment.TickCount64));
        Parse(parser, BuildFrame(0x0b, 0x97, Taken(0x1234, 2318, "Mnop")));
        Assert.DoesNotContain((2318, "Mnop"), JoinRequests.Live.Open(Environment.TickCount64));
    }

    // [u32 listing][u64 character id][u32 class][u32 level][u32 gear][u8 length][name][23 bytes: their server ...]; the
    // character id's server is theirs too unless given.
    private static byte[] Request(long number, int serverId, string name, int idServerId = 0)
    {
        var text = Encoding.UTF8.GetBytes(name);
        var body = new byte[48 + text.Length];
        BinaryPrimitives.WriteUInt32LittleEndian(body, 0x000ba81d);
        BinaryPrimitives.WriteInt64LittleEndian(body.AsSpan(4), number | (long)(idServerId > 0 ? idServerId : serverId) << 48);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(12), 16);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(16), 45);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(20), 2_700);
        body[24] = (byte)text.Length;
        text.CopyTo(body, 25);
        BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(25 + text.Length), (ushort)serverId);
        body[25 + text.Length + 14] = 1;
        return body;
    }

    // [u16][u64 character id][u8 length][name][u32 class][u32 level][u32 gear][17 bytes].
    private static byte[] Taken(long number, int serverId, string name)
    {
        var text = Encoding.UTF8.GetBytes(name);
        var body = new byte[11 + text.Length + 12 + 17];
        BinaryPrimitives.WriteUInt16LittleEndian(body, 524);
        BinaryPrimitives.WriteInt64LittleEndian(body.AsSpan(2), number | (long)serverId << 48);
        body[10] = (byte)text.Length;
        text.CopyTo(body, 11);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(11 + text.Length), 16);
        return body;
    }

    private static bool Parse(PacketFrameParser parser, byte[] packet) =>
        parser.ParsePacketEntry(packet, new TcpConnection(1, 2, 3, 4), new PacketProcessingTimestamp(At, 0), 1);
}
