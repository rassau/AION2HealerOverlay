using Cloris.Aion2Flow.Protocol.Packets;

namespace Cloris.Aion2Flow.Tests.Capture;

public sealed class Packet3238TargetParserTests
{
    // Made-up frames in the shapes of two Abyss recordings of 1 Dec 2026: a player in sight (12345, 7, 9876) turning to a
    // player or an NPC, or to no one (0).
    [Theory]
    [InlineData("0C3238B96000B1A803", 12_345, 54_321)]
    [InlineData("0B32380700C0B802", 7, 40_000)]
    [InlineData("0B3238944D00D00F", 9_876, 2_000)]
    [InlineData("0A3238944D0000", 9_876, 0)]
    [InlineData("093238070000", 7, 0)]
    public void Reads_Whom_A_Player_Targets(string frame, int source, int target)
    {
        Assert.True(Packet3238TargetParser.TryParse(Convert.FromHexString(frame), out var sourceId, out var targetId));
        Assert.Equal((source, target), (sourceId, targetId));
    }

    // The same frames altered: the middle byte not 00, a byte after the target, no source; and a boss's target (0x2092).
    [Theory]
    [InlineData("0A3238944D0100")]
    [InlineData("0B3238944D000000")]
    [InlineData("0A32380000D00F")]
    [InlineData("082092B960")]
    public void Any_Other_Shape_Is_No_Target(string frame) =>
        Assert.False(Packet3238TargetParser.TryParse(Convert.FromHexString(frame), out _, out _));
}
