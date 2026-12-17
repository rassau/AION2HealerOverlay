using Cloris.Aion2Flow.Capture;
using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.SceneRuntime;
using Cloris.Aion2Flow.SceneRuntime.Observation;
using Cloris.Aion2Flow.SceneRuntime.Playback;
using Cloris.Aion2Flow.SceneRuntime.Twins;

using static Cloris.Aion2Flow.Tests.Capture.TransportTestData;

namespace Cloris.Aion2Flow.Tests.Capture;

// A player coming into sight (0x4536) lists their lasting auras, all ten passives among them, each with its level: the
// made-up spawn of PlayerPositionsTests, here for player 6802 (varint 92 35, another made-up name), with two of their
// passives appended. The spawn also ends in their Abyss rank and combat power, holds their gear score, and in PvP areas
// says their side.
public sealed class SpawnPassiveLevelTests
{
    private const int Player = 6_802;

    [Fact]
    public void A_Spawns_Passive_Levels_Go_Into_The_Journal()
    {
        var scene = Spawn(withPassives: true);
        var segment = scene.Owner.CreateLiveTimelineSegment();
        var states = new List<(int, long, long)>();
        segment.ReadEntries(segment.CreateCursor(), 512, entries =>
        {
            for (var i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                if (entry.Domain == ObservedEventDomain.State && entry.State.StateCode == StateCodes.SkillLevel)
                    states.Add((entry.State.EntityId, entry.State.Value0, entry.State.Value1));
            }
        });

        Assert.Equal([(Player, 177_300_001L, 16L), (Player, 177_100_001L, 12L)], states);
        Assert.Equal(new Dictionary<int, int> { [17_730_000] = 16, [17_710_000] = 12 }, SeenSkillLevels.Read(segment, long.MaxValue, TestContext.Current.CancellationToken)[Player]);
        // The projection takes no entity from them, and playback, as with positions, no State event.
        var without = Spawn(withPassives: false);
        Assert.Equal(EntityIds(without), EntityIds(scene));
        Assert.Equal(StateEvents(without), StateEvents(scene));
    }

    // Two made-up spawns in the same shape ending in the rank tail [21 f4 cb 1f][pet u32][grade 5][combat power 192,378]
    // [00 x4][01] (Packet4536PcMetadataParserTests' vector) after 40 bytes of nothing: one in a PvP area (name prefix 0x17,
    // side 1 after the kind) and one elsewhere (0x07, no side). Ids 7201 and 7202 of their own: the spawns go into the
    // PlayerPositions store other classes share. The first holds a gear score block before that tail ([a character number
    // no other class uses][1 stat][level 45][0][gear score 2,860], as in Packet4536PcMetadataParserTests); the second none.
    [Fact]
    public void A_Pvp_Spawn_Gives_The_Players_Side_Rank_Combat_Power_And_Gear_Score()
    {
        const long at = 1_794_250_000_000;
        var scene = new SceneLiveReadModel();
        using var processor = new PacketStreamProcessor(SceneSinkFactory.CreateForLive(scene)(), null);
        var connection = new TcpConnection(1, 2, 3, 4);
        Assert.True(processor.AppendAndProcess(BuildLengthPrefixedEnvelope(Convert.FromHexString("14008D93A101020100" + "76EEA20000000000")), in connection, at));
        byte[] tail = [.. new byte[40], .. Convert.FromHexString("21F4CB1F94040000050000007AEF02000000000001")];
        byte[] gear = [.. BitConverter.GetBytes(0x0900_0000_0007_2010), 1, .. BitConverter.GetBytes((ushort)7), .. BitConverter.GetBytes(1_007), .. BitConverter.GetBytes(45), 0, 0, 0, 0, .. BitConverter.GetBytes(2_860)];

        // Entity, name, class, faction, then kind, side (PvP areas only), flags, a byte, position and heading.
        byte[] pvp = [0xa1, 0x38, 0x03, 0xa0, 0xa0, 0x01, 0x17, 0x04, .. "Abcd"u8, 0x14, 0x00, 0x00, 0x00, 0x02, .. Convert.FromHexString("0201C0D6CFBAFB47E514C8C700E2A246FCDD9543"), .. gear, .. tail];
        byte[] elsewhere = [0xa2, 0x38, 0x03, 0xa0, 0xa0, 0x01, 0x07, 0x04, .. "Efgh"u8, 0x14, 0x00, 0x00, 0x00, 0x02, .. Convert.FromHexString("0280D2CFBAFB47E514C8C700E2A246FCDD9543"), .. tail];
        Assert.True(processor.AppendAndProcess(BuildLengthPrefixedEnvelope(BuildFrame(0x45, 0x36, pvp)), in connection, at + 100));
        Assert.True(processor.AppendAndProcess(BuildLengthPrefixedEnvelope(BuildFrame(0x45, 0x36, elsewhere)), in connection, at + 200));
        scene.Owner.Refresh();

        Assert.Equal(("Abcd", 1, 5, 192_378, 2_860), Spawned(7_201));
        Assert.Equal(("Efgh", 0, 5, 192_378, 0), Spawned(7_202));

        (string, int, int, int, int) Spawned(int entityId) =>
            scene.Owner.MetadataRegistry.TryGetPcMetadata(entityId, out var player) ? (player.Nickname, player.Side, player.Rank, player.CombatPower, player.GearScore) : default;
    }

    private static SceneLiveReadModel Spawn(bool withPassives)
    {
        const long at = 1_794_250_000_000;
        var scene = new SceneLiveReadModel();
        using var processor = new PacketStreamProcessor(SceneSinkFactory.CreateForLive(scene)(), null);
        var connection = new TcpConnection(1, 2, 3, 4);
        // An HP update first, as the stream is only picked up at an opcode it knows.
        Assert.True(processor.AppendAndProcess(BuildLengthPrefixedEnvelope(Convert.FromHexString("14008D93A101020100" + "76EEA20000000000")), in connection, at));

        // Entity, name, class, faction, then kind, flags, a byte, position and heading.
        byte[] spawn = [0x92, 0x35, 0x03, 0xa0, 0xa0, 0x01, 0x07, 0x08, .. "Player02"u8, 0x14, 0x00, 0x00, 0x00, 0x02, 0x02, 0x80, 0x92, .. Convert.FromHexString("CFBAFB47E514C8C700E2A246FCDD9543")];
        if (withPassives)
            spawn = [.. spawn, .. Passive(177_300_001, 16), .. Passive(177_100_001, 12)];
        Assert.True(processor.AppendAndProcess(BuildLengthPrefixedEnvelope(BuildFrame(0x45, 0x36, spawn)), in connection, at + 100));
        return scene;
    }

    private static byte[] Passive(uint effect, byte level) =>
        [.. BitConverter.GetBytes(effect), 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0x80, 0x75, 0xd5, 0x2a, 0xbb, 0x03, 0x00, 0x00, 0x92, 0x35, level, 0x00];

    private static int[] EntityIds(SceneLiveReadModel scene)
    {
        scene.CreateFrame();
        return [.. scene.Owner.Entities.Entities.Keys.Order()];
    }

    private static int StateEvents(SceneLiveReadModel scene)
    {
        var segment = scene.Owner.CreateLiveTimelineSegment();
        var markers = ScenePlaybackTrackIndex.Build(segment, TestContext.Current.CancellationToken).ReadWindow(0, long.MaxValue, segment.CurrentEndObservationOrdinalExclusive, 100);
        return markers.AsSpan().ToArray().Count(static marker => marker.Track == ScenePlaybackTrack.State);
    }
}
