using System.Buffers.Binary;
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
    private const int Crasaur = 2_400_809, Slink = 2_400_819, Kalgolem = 2_400_471;
    // Made-up numbers shaped like the recordings': characters with their server on top, groups without.
    private const long Own = 0x0900_0000_0003_1234, Stranger = 0x0901_0000_0002_5678, OwnGroup = 0x47fe_4d59_0026_0001, OtherGroup = 0x2420_d683_0000_0002;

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
            Picked(950);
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
    // (another layout) or one byte short; drops one byte short. A pickup names the drop it was by object and serial.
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

        Assert.True(PetProgress.TryReadPickup(Pickup(25_454, 7), out var corpse, out var drop));
        Assert.Equal(25_454, corpse);
        Assert.False(PetProgress.TryReadPickup(Pickup(25_454)[..^1], out _, out _));
        Assert.False(PetProgress.TryReadPickup(BuildFrame(0x1f, 0x56, [0x02, .. new byte[41]]), out _, out _));

        Assert.True(PetProgress.TryReadDrops(Drops((25_453, 6, Stranger), (25_454, 7, Own)), out var drops));
        Assert.Equal([Stranger, Own], drops.Select(static read => read.Owner));
        Assert.Equal(drop, drops[1].Drop);
        Assert.NotEqual(drop, drops[0].Drop);
        Assert.False(PetProgress.TryReadDrops(Drops((25_454, 7, Own))[..^1], out _));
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
            Picked(950);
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
            Picked(950);
            PetProgress.ReadProgress(Progress(1110, 1), 1_000);
            Assert.True(PetProgress.ReadStageUp(StageUp(1110, 3)));
            PetProgress.ReadProgress(Progress(1040, 1), 1_000);
            Assert.True(PetProgress.ReadStageUp(StageUp(1040, 1)));
            Assert.Equal(["1040: 2 0/25", "1110: 4 0/0"], Lines());

            PetProgress.Clear();
            Looted(1022, 1, 1_000);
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
            Looted(1110, 1, 1_000);
            Looted(1110, 2, 2_000);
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
            Looted(1022, 1, 1_000);
            Looted(1022, 1, 301_000);
            Assert.Equal((1_000L, 301_000L), Listed(1022));

            Looted(1022, 1, 601_001);
            Assert.Equal((601_001L, 601_001L), Listed(1022));
        }
        finally
        {
            PetProgress.Clear();
        }
    }

    // The pets the pet farming frame lists (a point within the last 5 minutes, at most as many as set: those whose points
    // came last) and the creatures whose loot feeds those not at max, from one snapshot, as the pet frame and the map frame
    // take them; the pets left out when only the creatures are wanted.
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

            PetProgress.CopyListed(301_050, listed, codes, 16);
            Assert.Equal([1022, 1110], listed.Select(static pet => pet.Id).Order());
            Assert.Equal(Crasaur, Assert.Single(codes));

            PetProgress.CopyListed(301_051, listed, codes, 16);
            Assert.Equal([1110], listed.Select(static pet => pet.Id));
            Assert.Empty(codes);

            PetProgress.CopyListed(301_050, null, codes, 16);
            Assert.Equal(Crasaur, Assert.Single(codes));

            // Only one: the pet at max, whose point came last; Crasaur's creatures go with its pet.
            PetProgress.CopyListed(301_050, listed, codes, 1);
            Assert.Equal([1110], listed.Select(static pet => pet.Id));
            Assert.Empty(codes);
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

            Assert.True(first.AppendAndProcess(Pickup(99_999), in one, at - 50));
            Assert.True(first.AppendAndProcess(point, in one, at));
            Assert.True(second.AppendAndProcess(point, in two, at + 100));
            Assert.Equal(1, Assert.Single(PetProgress.Current).Gained);

            Assert.True(first.AppendAndProcess(Pickup(99_999, 8), in one, at + 4_950));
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

    // A chest's pets (one 0x0D90 for all, +5 an item, no pickup before it, as in the recording of 1 Dec 2026) go up their
    // levels as their counts say, but none comes into the frame; one already listed keeps its count right and its place
    // (no new last point). A point after a pickup then lists one of them with its count.
    [Fact]
    public void A_Chest_Counts_But_Lists_No_Pet()
    {
        PetProgress.Clear();
        try
        {
            PetProgress.ReadList(ListFrame([(1025, 2), (1163, 1)], [(1025, 40), (1163, 21)]));
            Looted(1025, 1, 1_000);
            Assert.True(PetProgress.ReadProgress(Points((1004, 5), (1025, 10), (1163, 5)), 2_000));
            Assert.Equal(["1025: 3 51/75"], Lines());
            Assert.Equal((1_000L, 1_000L), Listed(1025));

            Looted(1163, 1, 3_000);
            Assert.Equal(["1025: 3 51/75", "1163: 3 2/75"], Lines());
        }
        finally
        {
            PetProgress.Clear();
        }
    }

    // Only the player's own loot farms: their character's drops (its number from 0x3336) and, in a group, the group's
    // (0x0092), whoever picks them up. Someone else's pickup in the same moment neither farms nor spoils which creature it
    // was; another group's drop farms only while no group of the player's is known. A drop the overlay didn't see, or any
    // character's while the player's number isn't known, may be theirs; another character forgets the old one's groups.
    [Fact]
    public void Only_The_Players_Own_Loot_Farms()
    {
        PetProgress.Clear();
        NpcSight.Clear();
        try
        {
            PetProgress.SetOwnCharacter(Own);
            Dropped(25_001, Crasaur, Stranger, 1_000);
            PetProgress.ReadProgress(Progress(1022, 1), 1_050);
            Assert.Empty(PetProgress.Current);

            Dropped(25_002, Crasaur, Own, 2_000);
            Dropped(25_003, Slink, Stranger, 2_000);
            PetProgress.ReadProgress(Progress(1022, 1), 2_050);
            Assert.Equal($"{Crasaur} by {Crasaur}", Learned(1022));

            Dropped(25_004, Slink, OwnGroup, 3_000);
            PetProgress.ReadProgress(Progress(1110, 1), 3_050);
            Assert.Equal($"{Slink} by {Slink}", Learned(1110));

            PetProgress.ReadGroup(GroupList(OwnGroup));
            Dropped(25_005, Kalgolem, OtherGroup, 4_000);
            PetProgress.ReadProgress(Progress(1040, 1), 4_050);
            Assert.DoesNotContain(PetProgress.Current, static pet => pet.Id == 1040);
            Dropped(25_006, Kalgolem, OwnGroup, 5_000);
            PetProgress.ReadProgress(Progress(1040, 1), 5_050);
            Assert.Equal($"{Kalgolem} by {Kalgolem}", Learned(1040));

            Looted(1049, 1, 6_000);
            PetProgress.SetOwnCharacter(Stranger);
            Dropped(25_007, Kalgolem, OtherGroup, 7_000);
            PetProgress.ReadProgress(Progress(1016, 1), 7_050);
            PetProgress.SetOwnCharacter(0);
            Dropped(25_008, Kalgolem, Own, 8_000);
            PetProgress.ReadProgress(Progress(1005, 1), 8_050);
            Assert.Equal([1005, 1016, 1022, 1040, 1049, 1110], PetProgress.Current.Select(static pet => pet.Id).Order());
        }
        finally
        {
            PetProgress.Clear();
            NpcSight.Clear();
        }
    }

    // A group's top 16 bits are a time per server run and can come to 1000-2999, as a character's server: such a group is
    // still the player's when their party list names it, and another such group isn't.
    [Fact]
    public void A_Group_Whose_Top_Looks_Like_A_Server_Is_Still_A_Group()
    {
        PetProgress.Clear();
        NpcSight.Clear();
        try
        {
            const long ownGroup = 0x0400_4d59_0026_0001, otherGroup = 0x0400_4d59_0026_0002;
            PetProgress.SetOwnCharacter(Own);
            PetProgress.ReadGroup(GroupList(ownGroup));
            Dropped(25_001, Crasaur, otherGroup, 1_000);
            PetProgress.ReadProgress(Progress(1022, 1), 1_050);
            Assert.Empty(PetProgress.Current);

            Dropped(25_002, Slink, ownGroup, 2_000);
            PetProgress.ReadProgress(Progress(1110, 1), 2_050);
            Assert.Equal($"{Slink} by {Slink}", Learned(1110));
        }
        finally
        {
            PetProgress.Clear();
            NpcSight.Clear();
        }
    }

    // As the capture parses them: the own-character packet (0x3336) names the player's character (OwnCharacterNumberTests),
    // whose drop farms when picked up, and a stranger's doesn't; a party list (0x0092) names their group, whose drop then
    // farms, and another group's doesn't.
    [Fact]
    public void The_Frame_Parser_Knows_Whose_Loot_It_Is()
    {
        PetProgress.Clear();
        NpcSight.Clear();
        try
        {
            using var parser = new PacketFrameParser(SceneSinkFactory.CreateForLive(new SceneLiveReadModel())(), null, null, new PacketPlayerGroupState());
            const long at = 1_796_036_000_000;
            NpcSight.Saw(25_001, Crasaur, Vector3.Zero, at, dead: true);
            NpcSight.Saw(25_002, Slink, Vector3.Zero, at, dead: true);
            NpcSight.Saw(25_003, Crasaur, Vector3.Zero, at, dead: true);
            NpcSight.Saw(25_004, Kalgolem, Vector3.Zero, at, dead: true);

            Assert.True(Parse(parser, OwnCharacterNumberTests.Frame(Own), at));
            Assert.True(Parse(parser, Drops((25_001, 25_001, Stranger), (25_002, 25_002, Own)), at + 1_000));
            Assert.True(Parse(parser, Pickup(25_001, 25_001), at + 2_000));
            Assert.True(Parse(parser, Progress(1022, 1), at + 2_050));
            Assert.Empty(PetProgress.Current);

            Assert.True(Parse(parser, Pickup(25_002, 25_002), at + 3_000));
            Assert.True(Parse(parser, Progress(1110, 1), at + 3_050));
            Assert.Equal($"{Slink} by {Slink}", Learned(1110));

            Assert.True(Parse(parser, PartyList(OwnGroup), at + 4_000));
            Assert.True(Parse(parser, Drops((25_003, 25_003, OtherGroup), (25_004, 25_004, OwnGroup)), at + 5_000));
            Assert.True(Parse(parser, Pickup(25_003, 25_003), at + 6_000));
            Assert.True(Parse(parser, Progress(1040, 1), at + 6_050));
            Assert.DoesNotContain(PetProgress.Current, static pet => pet.Id == 1040);
            Assert.True(Parse(parser, Pickup(25_004, 25_004), at + 7_000));
            Assert.True(Parse(parser, Progress(1040, 1), at + 7_050));
            Assert.Equal($"{Kalgolem} by {Kalgolem}", Learned(1040));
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

    // [u8 1][u32 corpse][u32 object][u32 serial][u64 picker][u8 flag]
    internal static byte[] Pickup(int corpse, int serial = 534_660_127) =>
        BuildFrame(0x1f, 0x56, [0x01, .. Bytes(corpse, 0x0002_9ac1, serial), .. BitConverter.GetBytes(0x0905_0000_0001_2345L), 0x00]);

    // [u8 n][n x (u32 corpse, x/y/z twice, u32 object, u32 serial, u32 item, u32 count, u8, u64 owner, u64 time, 2 bytes)][u8],
    // the object the pickups' above.
    internal static byte[] Drops(params (int Corpse, int Serial, long Owner)[] drops)
    {
        List<byte> body = [(byte)drops.Length];
        foreach (var (corpse, serial, owner) in drops)
        {
            var entry = new byte[63];
            BinaryPrimitives.WriteInt32LittleEndian(entry, corpse);
            BinaryPrimitives.WriteInt32LittleEndian(entry.AsSpan(28), 0x0002_9ac1);
            BinaryPrimitives.WriteInt32LittleEndian(entry.AsSpan(32), serial);
            BinaryPrimitives.WriteInt32LittleEndian(entry.AsSpan(36), 534_660_021);
            BinaryPrimitives.WriteInt32LittleEndian(entry.AsSpan(40), 1);
            BinaryPrimitives.WriteInt64LittleEndian(entry.AsSpan(45), owner);
            body.AddRange(entry);
        }

        body.Add(0x00);
        return BuildFrame(0x1e, 0x56, [.. body]);
    }

    // [varint n][n x (u32 pet, u32 points)]: several pets at once, as a chest gives them.
    private static byte[] Points(params (int Pet, int Points)[] gains) =>
        BuildFrame(0x0d, 0x90, [.. VarInt(gains.Length), .. gains.SelectMany(static gain => Bytes(gain.Pet, gain.Points))]);

    // [u8 0][u64 the group's number], then the list (not read for it).
    private static byte[] GroupList(long group) => BuildFrame(0x00, 0x92, [0x00, .. BitConverter.GetBytes(group), .. new byte[8]]);

    // A party list the capture reads (a member row at +90, as in PacketPlayerGroupParserTests), the group's number at +1.
    private static byte[] PartyList(long group)
    {
        var body = new byte[90 + 56 + 1 + 4];
        BinaryPrimitives.WriteInt64LittleEndian(body.AsSpan(1), group);
        body[25] = 0x05;
        PacketPlayerGroupParserTests.BuildProfileListRow(0x05, entityId: 77, memberSlotIndex: 3, originServerId: 1001, nickname: "Abcd").CopyTo(body, 90);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(90 + 48), 123_456);
        return BuildFrame(0x00, 0x92, body);
    }

    // A pickup of loot whose drop and creature the overlay didn't see: the player's, as far as it knows.
    internal static void Picked(long at) => PetProgress.ReadPickup(Pickup(99_999), at);

    // A point for the pet 50 ms after such a pickup: listed, without a creature.
    internal static void Looted(int pet, int points, long at)
    {
        Picked(at - 50);
        PetProgress.ReadProgress(Progress(pet, points), at);
    }

    // A corpse of that creature whose drop (its serial the corpse's id) has that owner, picked up at at.
    private static void Dropped(int corpse, int code, long owner, long at)
    {
        NpcSight.Saw(corpse, code, Vector3.Zero, at - 5_000, dead: true);
        PetProgress.ReadDrop(Drops((corpse, corpse, owner)));
        PetProgress.ReadPickup(Pickup(corpse, corpse), at);
    }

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
