using System.Buffers.Binary;
using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.Protocol.Packets;
using Cloris.Aion2Flow.SceneRuntime;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.SceneRuntime.Observation;
using Cloris.Aion2Flow.Tests.Support;

using static Cloris.Aion2Flow.Tests.Capture.TransportTestData;

namespace Cloris.Aion2Flow.Tests.Capture;

[Collection(CaptureStoresCollection.Name)]
public sealed class Packet218DBattleToggleParserTests
{
    private const long At = 1_798_200_000_000;

    // The last form is a boss with a time limit entering battle: 01 01 and when the limit runs out (Unix ms), here 12:04 UTC on
    // 25 Dec 2026. Read as unclear, it switched a boss already in battle off.
    [Theory]
    [InlineData("0B218D8C93030001", true, 0)]
    [InlineData("0B218D8C93030000", false, 0)]
    [InlineData("13218D8C93030101802716ADA2010000", true, At + 240_000)]
    public void Reads_Whether_The_Npc_Is_In_Battle_And_When_Its_Time_Limit_Runs_Out(string packet, bool expected, long endsAt)
    {
        Assert.True(Packet218DBattleToggleParser.TryParse(Convert.FromHexString(packet), out var battle));
        Assert.Equal((51_596, expected, endsAt), (battle.NpcId, battle.IsActive, battle.EndsAtUnixMilliseconds));
    }

    // The limit reaches the boss's fight in whole seconds, measured by the server's clock as the last round trip echo gave it
    // (here 2.4 s ahead of this PC's); without an echo by this PC's. One out of range is none.
    [Theory]
    [InlineData(2_400, 240_030, true, 240_000)]
    [InlineData(-900, 299_960, true, 300_000)]
    [InlineData(0, 600_000, false, 600_000)]
    [InlineData(0, 7_200_000, true, 0)]
    [InlineData(0, -5_000, true, 0)]
    public void The_Time_Limit_Reaches_The_Fight_By_The_Servers_Clock(long lead, long left, bool echo, long expected)
    {
        var scene = new SceneLiveReadModel(DateTimeOffset.FromUnixTimeMilliseconds(At), new FixedTimeProvider());
        var sink = SceneSinkFactory.CreateForLive(scene)();
        using var parser = new PacketFrameParser(sink, null, null, new PacketPlayerGroupState());
        sink.AppendNickname(new(At + 10, 0, 0, 0, 1, default), 100, "Abcd", characterClass: CharacterClass.Gladiator);
        sink.AppendNpcKind(new(At + 20, 0, 0, 0, 2, default), 51_596, NpcKind.Boss);
        if (echo)
        {
            var body = new byte[18];
            BinaryPrimitives.WriteUInt64LittleEndian(body.AsSpan(2), (1_000UL << 24) + 5_000);
            BinaryPrimitives.WriteInt64LittleEndian(body.AsSpan(10), At + 100 + lead);
            Assert.True(Parse(parser, BuildFrame(0x03, 0x36, body), At + 100));
        }

        Assert.True(Parse(parser, BuildFrame(0x21, 0x8D, [0x8C, 0x93, 0x03, 1, 1, .. BitConverter.GetBytes(At + 1_000 + lead + left)]), At + 1_000));
        var hit = new CombatWireObservation { SkillCode = 11_000_010, Damage = 500, HitCount = 1, AttemptCount = 1 };
        sink.AppendCombatWireObservation(new(At + 1_500, 0, 0, 0, 3, default), 100, 51_596, in hit);

        var fight = Assert.Single(scene.CreateFrame().BossFights);
        Assert.Equal((expected, expected > 0 ? 1_000 + expected : 0), (fight.LengthMilliseconds, fight.LimitEndsAt));
    }

    private static bool Parse(PacketFrameParser parser, byte[] packet, long at) =>
        parser.ParsePacketEntry(packet, new TcpConnection(1, 2, 3, 4), new PacketProcessingTimestamp(at, 0), 1);

    private sealed class FixedTimeProvider : TestTimeProvider
    {
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.FromUnixTimeMilliseconds(At);
    }
}
