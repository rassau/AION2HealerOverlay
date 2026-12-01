using System.Numerics;
using Cloris.Aion2Flow.Capture;
using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.SceneRuntime;
using Cloris.Aion2Flow.Tests.Support;

using static Cloris.Aion2Flow.Tests.Capture.TransportTestData;

namespace Cloris.Aion2Flow.Tests.Capture;

// The pets' levels and points (PetProgress) from the log-in list (0x0090), the points (0x0D90), the step up (0x1490) and
// the loot pickups (0x1F56), laid out as in the pet-farm recordings of 1 Dec 2026: pet ids and creature codes as there,
// the counts made up.
[Collection(CaptureStoresCollection.Name)]
public sealed class PetProgressTests
{
    private const int Crasaur = 2_400_809, Slink = 2_400_819;

    // Owned at stage 1 counts to 25 (level 2), at stage 2 to 75 (level 3), stage 3 is the last; a pet only among the counts
    // isn't owned yet and counts to 5 (level 1), one in neither is at level 1 with 0.
    [Fact]
    public void The_Log_In_List_Gives_Each_Pet_Its_Level_And_Count()
    {
        PetProgress.Clear();
        try
        {
            var list = ListFrame([(1022, 1), (1110, 2), (1172, 3)], [(1022, 14), (1040, 2), (1110, 21), (1172, 0)]);
            Assert.True(PetProgress.TryReadList(list, out var listed));
            Assert.Equal([(2, 14), (3, 21), (4, 0), (1, 2)], new[] { 1022, 1110, 1172, 1040 }.Select(pet => listed[pet]));

            Assert.True(PetProgress.ReadList(list));
            foreach (var pet in new[] { 1022, 1110, 1040, 1049 })
                Assert.True(PetProgress.ReadProgress(Progress(pet, 1), 1_000));
            Assert.Equal(["1022: 2 15/25", "1040: 1 3/5", "1049: 1 1/5", "1110: 3 22/75"], Lines());
        }
        finally
        {
            PetProgress.Clear();
        }
    }

    // Only frames laid out exactly so are read: a pet named twice in an entry, a stage past 3, ids out of order, a count
    // past the bytes; a point one byte short or long; a step up of another length or stage 0; a pickup of two corpses
    // (another layout) or one byte short.
    [Fact]
    public void Frames_That_Do_Not_Fit_Are_Not_Read()
    {
        Assert.False(PetProgress.TryReadList(BuildFrame(0x00, 0x90, [.. BitConverter.GetBytes(1172), 0x01, .. Bytes(1022, 1023, 1), 0x00]), out _));
        Assert.False(PetProgress.TryReadList(ListFrame([(1022, 4)], []), out _));
        Assert.False(PetProgress.TryReadList(ListFrame([(1110, 1), (1022, 1)], []), out _));
        Assert.False(PetProgress.TryReadList(BuildFrame(0x00, 0x90, [.. BitConverter.GetBytes(1172), 0x05, .. Bytes(1022, 1022, 1)]), out _));

        var point = Progress(1110, 1);
        Assert.True(PetProgress.TryReadProgress(point, out var gains));
        Assert.Equal([(1110, 1)], gains);
        Assert.False(PetProgress.TryReadProgress(point[..^1], out _));
        Assert.False(PetProgress.TryReadProgress([.. point, 0], out _));
        Assert.False(PetProgress.TryReadProgress(BuildFrame(0x0d, 0x90, [0x00]), out _));

        Assert.True(PetProgress.TryReadStageUp(StageUp(1110, 3), out var pet, out var stage));
        Assert.Equal((1110, 3), (pet, stage));
        Assert.False(PetProgress.TryReadStageUp(StageUp(1110, 3)[..^1], out _, out _));
        Assert.False(PetProgress.TryReadStageUp(StageUp(1110, 0), out _, out _));

        Assert.True(PetProgress.TryReadPickup(Pickup(25_454), out var corpse));
        Assert.Equal(25_454, corpse);
        Assert.False(PetProgress.TryReadPickup(Pickup(25_454)[..^1], out _));
        Assert.False(PetProgress.TryReadPickup(BuildFrame(0x1f, 0x56, [0x02, .. new byte[41]]), out _));
    }

    // At its target a pet goes up a level and keeps the rest: 5 at level 1, 25 at level 2; 75 at level 3 is the last, its
    // count 0. Points past more than one target go up more than once.
    [Fact]
    public void At_Its_Target_A_Pet_Goes_Up_A_Level_And_Keeps_The_Rest()
    {
        PetProgress.Clear();
        try
        {
            PetProgress.ReadList(ListFrame([(1022, 1), (1110, 2)], [(1022, 24), (1040, 4), (1110, 74)]));
            PetProgress.ReadProgress(Progress(1040, 2), 1_000);
            PetProgress.ReadProgress(Progress(1022, 3), 1_000);
            PetProgress.ReadProgress(Progress(1110, 2), 1_000);
            PetProgress.ReadProgress(Progress(1049, 31), 1_000);

            Assert.Equal(["1022: 3 2/75", "1040: 2 1/25", "1049: 3 1/75", "1110: 4 0/0"], Lines());
            Assert.True(PetProgress.Current.Single(static pet => pet.Id == 1110).IsMax);
        }
        finally
        {
            PetProgress.Clear();
        }
    }

    // The step up names the stage: the step to max the counting reached already changes nothing; a level the counting
    // didn't reach starts at 0, and a pet whose count isn't known becomes max as well.
    [Fact]
    public void A_Step_Up_Sets_The_Stage_The_Game_Names()
    {
        PetProgress.Clear();
        try
        {
            PetProgress.ReadList(ListFrame([(1110, 2)], [(1040, 3), (1110, 74)]));
            PetProgress.ReadProgress(Progress(1110, 1), 1_000);
            Assert.True(PetProgress.ReadStageUp(StageUp(1110, 3)));
            PetProgress.ReadProgress(Progress(1040, 1), 1_000);
            Assert.True(PetProgress.ReadStageUp(StageUp(1040, 1)));
            Assert.Equal(["1040: 2 0/25", "1110: 4 0/0"], Lines());

            PetProgress.Clear();
            PetProgress.ReadProgress(Progress(1022, 1), 1_000);
            PetProgress.ReadStageUp(StageUp(1022, 3));
            Assert.Equal(["1022: 4 0/0"], Lines());
        }
        finally
        {
            PetProgress.Clear();
        }
    }

    // Started after the log-in list went by, the overlay knows no counts: this session's points show, until the next list
    // gives the counts (the points stay).
    [Fact]
    public void Without_The_Log_In_List_A_Pet_Has_This_Sessions_Points()
    {
        PetProgress.Clear();
        try
        {
            PetProgress.ReadProgress(Progress(1110, 1), 1_000);
            PetProgress.ReadProgress(Progress(1110, 2), 2_000);
            var pet = Assert.Single(PetProgress.Current);
            Assert.Equal(((int?)null, 3, 0), (pet.Count, pet.Gained, pet.Level));

            PetProgress.ReadList(ListFrame([(1110, 2)], [(1110, 30)]));
            pet = Assert.Single(PetProgress.Current);
            Assert.Equal(((int?)30, 3, 3), (pet.Count, pet.Gained, pet.Level));
        }
        finally
        {
            PetProgress.Clear();
        }
    }

    // A pet's point came 41-61 ms after the pickup of the corpses that dropped its item: the creature they all were of joins
    // the pet's (two corpses of one at once too); pickups of two creatures, older than 150 ms or of a corpse whose spawn
    // wasn't seen teach nothing. A second creature joins the first, and the latest names the pet.
    [Fact]
    public void A_Point_Learns_The_Creature_Whose_Corpse_Was_Picked_Up()
    {
        PetProgress.Clear();
        NpcSight.Clear();
        try
        {
            var at = new Vector3(16_636, 16_965, 40_020);
            NpcSight.Saw(25_454, Crasaur, at, 0, dead: false);
            NpcSight.Died(25_454);
            NpcSight.Saw(25_455, Crasaur, at, 0, dead: true);
            NpcSight.Saw(25_456, Slink, at, 0, dead: true);

            Assert.True(PetProgress.ReadPickup(Pickup(25_454), 10_000));
            PetProgress.ReadProgress(Progress(1022, 1), 10_050);
            Assert.Equal($"{Crasaur} by {Crasaur}", Learned(1022));

            PetProgress.ReadPickup(Pickup(25_454), 20_000);
            PetProgress.ReadPickup(Pickup(25_455), 20_000);
            PetProgress.ReadProgress(Progress(1022, 2), 20_050);
            Assert.Equal($"{Crasaur} by {Crasaur}", Learned(1022));

            PetProgress.ReadPickup(Pickup(25_455), 30_000);
            PetProgress.ReadPickup(Pickup(25_456), 30_010);
            PetProgress.ReadProgress(Progress(1110, 1), 30_060);
            Assert.Equal(" by 0", Learned(1110));

            PetProgress.ReadPickup(Pickup(25_456), 40_000);
            PetProgress.ReadProgress(Progress(1110, 1), 40_151);
            Assert.Equal(" by 0", Learned(1110));

            PetProgress.ReadPickup(Pickup(99_999), 50_000);
            PetProgress.ReadProgress(Progress(1110, 1), 50_050);
            Assert.Equal(" by 0", Learned(1110));

            PetProgress.ReadPickup(Pickup(25_456), 60_000);
            PetProgress.ReadProgress(Progress(1022, 1), 60_040);
            Assert.Equal($"{Crasaur},{Slink} by {Slink}", Learned(1022));
        }
        finally
        {
            PetProgress.Clear();
            NpcSight.Clear();
        }
    }

    // A pet comes into the frame with its first point, and keeps its place while points come within 5 minutes of each
    // other; one after more than 5 minutes without brings it in anew.
    [Fact]
    public void A_Pet_Is_Listed_From_Its_First_Point_After_Five_Minutes_Without()
    {
        PetProgress.Clear();
        try
        {
            PetProgress.ReadProgress(Progress(1022, 1), 1_000);
            PetProgress.ReadProgress(Progress(1022, 1), 301_000);
            Assert.Equal((1_000L, 301_000L), Listed(1022));

            PetProgress.ReadProgress(Progress(1022, 1), 601_001);
            Assert.Equal((601_001L, 601_001L), Listed(1022));
        }
        finally
        {
            PetProgress.Clear();
        }
    }

    // The pets the pet farming frame lists (a point within the last 5 minutes) and the creatures whose loot feeds those not
    // at max, from one snapshot, as the pet frame and the map frame take them; the pets left out when only the creatures are
    // wanted.
    [Fact]
    public void The_Listed_Pets_And_The_Creatures_That_Feed_Them()
    {
        PetProgress.Clear();
        NpcSight.Clear();
        try
        {
            PetProgress.ReadList(ListFrame([(1110, 2)], [(1110, 74)]));
            Feed(1022, Crasaur, 25_454, 1_000);
            Feed(1110, Slink, 25_455, 2_000);
            List<PetProgress.Pet> listed = [];
            HashSet<int> codes = [];

            PetProgress.CopyListed(301_050, listed, codes);
            Assert.Equal([1022, 1110], listed.Select(static pet => pet.Id).Order());
            Assert.Equal(Crasaur, Assert.Single(codes));

            PetProgress.CopyListed(301_051, listed, codes);
            Assert.Equal([1110], listed.Select(static pet => pet.Id));
            Assert.Empty(codes);

            PetProgress.CopyListed(301_050, null, codes);
            Assert.Equal(Crasaur, Assert.Single(codes));
        }
        finally
        {
            PetProgress.Clear();
            NpcSight.Clear();
        }
    }

    // As the capture runs it: a point read on one connection and its copy on another (a mirrored stream) counts once, as
    // the pets' frames count as parsed; the same point later on is another one.
    [Fact]
    public void A_Mirrored_Point_Counts_Once()
    {
        PetProgress.Clear();
        try
        {
            var sinks = SceneSinkFactory.CreateForLive(new SceneLiveReadModel());
            var deduplicator = new CanonicalPacketMirrorDeduplicator();
            using var first = new PacketStreamProcessor(sinks(), null, PacketTransportFraming.DirectAligned, 0, mirrorDeduplicator: deduplicator, connectionOrdinal: 1);
            using var second = new PacketStreamProcessor(sinks(), null, PacketTransportFraming.DirectAligned, 0, mirrorDeduplicator: deduplicator, connectionOrdinal: 2);
            var (one, two) = (new TcpConnection(1, 2, 3, 4), new TcpConnection(5, 6, 7, 8));
            const long at = 1_796_036_000_000;
            var point = Progress(1110, 1);

            Assert.True(first.AppendAndProcess(point, in one, at));
            Assert.True(second.AppendAndProcess(point, in two, at + 100));
            Assert.Equal(1, Assert.Single(PetProgress.Current).Gained);

            Assert.True(first.AppendAndProcess(point, in one, at + 5_000));
            Assert.Equal(2, Assert.Single(PetProgress.Current).Gained);
        }
        finally
        {
            PetProgress.Clear();
        }
    }

    // As the capture parses them: the log-in list, a pickup and its point, the step up, each counted as parsed; the pets
    // and their creatures stay through a map arrival (0xf84e, MapArrivalTests), which empties only the NPCs in sight.
    [Fact]
    public void The_Frame_Parser_Feeds_The_Pets()
    {
        PetProgress.Clear();
        NpcSight.Clear();
        try
        {
            using var parser = new PacketFrameParser(SceneSinkFactory.CreateForLive(new SceneLiveReadModel())(), null, null, new PacketPlayerGroupState());
            const long at = 1_796_036_000_000;
            NpcSight.Saw(25_454, Crasaur, Vector3.Zero, at, dead: true);

            Assert.True(Parse(parser, ListFrame([(1110, 1)], [(1110, 3)]), at));
            Assert.True(Parse(parser, Pickup(25_454), at + 1_000));
            Assert.True(Parse(parser, Progress(1110, 1), at + 1_050));
            Assert.True(Parse(parser, Convert.FromHexString("1EF84E00000000D20400E640468040B7C600E0AC43030000000000"), at + 2_000));
            Assert.Equal(["1110: 2 4/25"], Lines());
            Assert.Equal($"{Crasaur} by {Crasaur}", Learned(1110));

            Assert.True(Parse(parser, StageUp(1110, 3), at + 3_000));
            Assert.Equal(["1110: 4 0/0"], Lines());
        }
        finally
        {
            PetProgress.Clear();
            NpcSight.Clear();
        }
    }

    private static bool Parse(PacketFrameParser parser, byte[] frame, long at) =>
        parser.ParsePacketEntry(frame, new TcpConnection(1, 2, 3, 4), new PacketProcessingTimestamp(at, 0), 1);

    // Each pet as "id: level count/target", by id.
    private static string[] Lines() =>
        [.. PetProgress.Current.OrderBy(static pet => pet.Id).Select(static pet => $"{pet.Id}: {pet.Level} {pet.Count}/{pet.Target}")];

    // Its creatures, "by" the one that names it.
    private static string Learned(int id) => PetProgress.Current.Single(pet => pet.Id == id) is var pet ? $"{string.Join(',', pet.Codes)} by {pet.LastCode}" : "";

    private static (long ListedAt, long RoseAt) Listed(int id) => PetProgress.Current.Single(pet => pet.Id == id) is var pet ? (pet.ListedAt, pet.RoseAt) : default;

    // [u32 summoned pet][varint n1][n1 x (u32 pet, u32 pet, u32 stage)][varint n2][n2 x (u32 pet, u32 count)], then the
    // currencies and boards (not read), as a whole frame.
    internal static byte[] ListFrame((int Pet, int Stage)[] owned, (int Pet, int Count)[] counts)
    {
        List<byte> body = [.. BitConverter.GetBytes(1172), .. VarInt(owned.Length)];
        foreach (var (pet, stage) in owned)
            body.AddRange(Bytes(pet, pet, stage));
        body.AddRange(VarInt(counts.Length));
        foreach (var (pet, count) in counts)
            body.AddRange(Bytes(pet, count));
        body.AddRange([0x02, 0x05, 0x05, 0x0a, 0x00]);
        return BuildFrame(0x00, 0x90, [.. body]);
    }

    // [varint 1][u32 pet][u32 points]
    internal static byte[] Progress(int pet, int points) => BuildFrame(0x0d, 0x90, [0x01, .. Bytes(pet, points)]);

    // [u16 0][u32 pet][u32 stage][u8 board key][u32 board level][u64 board exp]
    private static byte[] StageUp(int pet, int stage) => BuildFrame(0x14, 0x90, [0x00, 0x00, .. Bytes(pet, stage), 0x05, .. Bytes(10), .. new byte[8]]);

    // [u8 1][u32 corpse][u32 a][u32 item serial][u64 picker][u8 flag]
    internal static byte[] Pickup(int corpse) =>
        BuildFrame(0x1f, 0x56, [0x01, .. Bytes(corpse, 0x0002_9ac1, 534_660_127), .. BitConverter.GetBytes(0x0905_0000_0001_2345L), 0x00]);

    // A point for the pet 50 ms after the pickup of a corpse of that creature (within the 150 ms), which it learns so.
    internal static void Feed(int pet, int code, int corpse, long at)
    {
        NpcSight.Saw(corpse, code, Vector3.Zero, at - 5_000, dead: true);
        PetProgress.ReadPickup(Pickup(corpse), at);
        PetProgress.ReadProgress(Progress(pet, 1), at + 50);
    }

    private static byte[] Bytes(params int[] values) => [.. values.SelectMany(static value => BitConverter.GetBytes(value))];

    private static byte[] VarInt(int value)
    {
        Span<byte> bytes = stackalloc byte[5];
        Assert.True(PacketTransportCodec.TryWriteVarInt(value, bytes, out var length));
        return bytes[..length].ToArray();
    }
}
