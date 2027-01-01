using System.Numerics;
using Avalonia;
using Cloris.Aion2Flow.Capture;
using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.Controls;
using Cloris.Aion2Flow.Resources.Catalog;
using Cloris.Aion2Flow.SceneRuntime;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.SceneRuntime.Projection;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Hotkeys;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.Tests.Support;
using Cloris.Aion2Flow.ViewModels;

using static Cloris.Aion2Flow.Tests.Capture.PetProgressTests;
using static Cloris.Aion2Flow.Tests.Capture.TransportTestData;

namespace Cloris.Aion2Flow.Tests.Services;

// The map frame's marks (MapViewModel), updated as each animation frame does (UpdateMarks) from your position and what the
// capture keeps (PetProgress, NpcSight, HiddenCubes); where MapView draws them; and the frame in the scenes. Pet ids and
// creature codes as in the pet-farm recordings of 1 Dec 2026, the monsters' and the friendly NPC's codes the game data's.
// It opens no window, so it runs with the windowless tests.
[Collection(CaptureStoresCollection.Name)]
public sealed class MapViewModelTests
{
    private const int Kalgolem = 2_400_471, Crasaur = 2_400_809, Slink = 2_400_819, Cube = 1_301_199, LargeCube = 1_301_466;
    // In the game data: a monster (a Mumu Watcher), a boss, a friendly NPC and a Shadow Spider (a monster too).
    private const int Monster = 2_400_350, Boss = 2_400_353, Friendly = 2_950_194, Spider = 2_400_031;
    private static readonly Vector3 Me = new(50_000, 50_000, 1_000);

    // Without your own position nothing is placed; up to 2 s old it's where you are, then a guess (faded). A cube 10 m east
    // of you is placed 10 m east, one 5 m north (and above you) 5 m north, one 260 m away not at all (the Hidden Cubes frame
    // drops it too); none with "Hidden Cubes" hidden.
    [Fact]
    public void Without_Your_Position_Nothing_Is_Placed()
    {
        using var frame = new MapFrame();
        HiddenCubes.Saw(60_001, Cube, Me + new Vector3(1_000, 0, 0), 1_000);
        HiddenCubes.Saw(60_002, Cube, Me + new Vector3(0, -500, 300), 1_000);
        HiddenCubes.Saw(60_003, Cube, Me + new Vector3(26_000, 0, 0), 1_000);
        var map = frame.ViewModel;

        map.UpdateMarks(null, false, 2_000);
        Assert.Equal((false, false), (map.HasPosition, map.IsFaded));
        Assert.Empty(map.Marks);

        map.UpdateMarks(Me, false, 2_000);
        Assert.Equal((true, false), (map.HasPosition, map.IsFaded));
        Assert.Equal([new(MapMarkKind.Cube, 0, -5), new(MapMarkKind.Cube, 10, 0)], Sorted(map));

        map.UpdateMarks(Me, true, 2_000);
        Assert.Equal((true, true), (map.HasPosition, map.IsFaded));
        Assert.Equal(2, map.Marks.Count);

        frame.Settings.MapShowCubes = false;
        map.UpdateMarks(Me, false, 2_000);
        Assert.Empty(map.Marks);
    }

    // A cube more than 3 m above you gets an arrow up, one more than 3 m below an arrow down, one within 3 m none: the 3D
    // arrows' rule (OwnHeading).
    [Fact]
    public void A_Cube_Above_Or_Below_You_Says_So()
    {
        using var frame = new MapFrame();
        HiddenCubes.Saw(60_001, Cube, Me + new Vector3(1_000, 0, 1_500), 1_000);
        HiddenCubes.Saw(60_002, Cube, Me + new Vector3(-1_000, 0, -301), 1_000);
        HiddenCubes.Saw(60_003, Cube, Me + new Vector3(0, 1_000, 300), 1_000);
        frame.ViewModel.UpdateMarks(Me, false, 2_000);
        Assert.Equal([new(MapMarkKind.Cube, -10, 0, -1), new(MapMarkKind.Cube, 0, 10, 0), new(MapMarkKind.Cube, 10, 0, 1)], Sorted(frame.ViewModel));
    }

    // A cube that went out of your range is faded (it may be taken unseen then) until the server announces it again.
    [Fact]
    public void A_Cube_Out_Of_Your_Range_Is_Faded()
    {
        using var frame = new MapFrame();
        HiddenCubes.Saw(60_001, Cube, Me + new Vector3(13_000, 0, 0), 1_000);
        HiddenCubes.Saw(60_002, Cube, Me + new Vector3(-1_000, 0, 0), 1_000);
        HiddenCubes.LeftRange(60_001, 1_500);
        frame.ViewModel.UpdateMarks(Me, false, 2_000);
        Assert.Equal([new(MapMarkKind.Cube, -10, 0), new(MapMarkKind.Cube, 130, 0, Faded: true)], Sorted(frame.ViewModel));

        HiddenCubes.Saw(60_001, Cube, Me + new Vector3(13_000, 0, 0), 2_500);
        frame.ViewModel.UpdateMarks(Me, false, 3_000);
        Assert.Equal([new(MapMarkKind.Cube, -10, 0), new(MapMarkKind.Cube, 130, 0)], Sorted(frame.ViewModel));
    }

    // A Large Hidden Cube has a mark of its own (MapView draws its diamond larger), faded out of your range like a cube's.
    [Fact]
    public void A_Large_Cube_Has_A_Mark_Of_Its_Own()
    {
        using var frame = new MapFrame();
        HiddenCubes.Saw(60_001, LargeCube, Me + new Vector3(1_000, 0, 0), 1_000);
        HiddenCubes.Saw(60_002, Cube, Me + new Vector3(-1_000, 0, 0), 1_000);
        HiddenCubes.LeftRange(60_001, 1_500);
        frame.ViewModel.UpdateMarks(Me, false, 2_000);
        Assert.Equal([new(MapMarkKind.Cube, -10, 0), new(MapMarkKind.LargeCube, 10, 0, Faded: true)], Sorted(frame.ViewModel));
    }

    // Ludra's Trial (the user's wish, 23 Dec 2026): each of the floor's squares is an NPC of its own (0x4136, laid out as on
    // 24 Nov 2026; here three, at made-up places), the safe one with a code only it has. They're marked over the player
    // standing there, the safe one last; it goes as it leaves sight (0x4236), all go with Ludra's safe square hidden (kept).
    [Fact]
    public void The_Safe_Square_At_Ludras_Trial_Is_Marked_Over_Everything()
    {
        using var frame = new MapFrame();
        using var parser = new PacketFrameParser(SceneSinkFactory.CreateForLive(new SceneLiveReadModel())(), null, null, new PacketPlayerGroupState());
        var map = frame.ViewModel;
        Spawn(101, 2_920_771, Me + new Vector3(900, -300, 0));
        Spawn(102, 2_920_772, Me + new Vector3(300, -300, 0));
        Spawn(103, 2_920_772, Me + new Vector3(-300, -300, 0));
        PlayerPositions.Seen[] seen = [new(11, Me + new Vector3(1_000, -300, 0), 0)];
        SightPlayer[] players = [new(11, Known: true, "Abcd", CharacterClass.Cleric, InYourGroup: true)];
        var player = new MapMark(MapMarkKind.AllyPlayer, 10, -3, Class: CharacterClass.Cleric, Ring: MapRing.Group, EntityId: 11);

        map.UpdateMarks(Me, false, 2_000, seen, players);
        Assert.Equal((4, player, new MapMark(MapMarkKind.SafeSquare, 9, -3)), (map.Marks.Count, map.Marks[0], map.Marks[^1]));
        Assert.Equal([new(MapMarkKind.Square, -3, -3), new(MapMarkKind.Square, 3, -3)], map.Marks[1..^1].OrderBy(static mark => mark.East));

        frame.Settings.MapShowSafeSquare = false;
        map.UpdateMarks(Me, false, 2_000, seen, players);
        Assert.Equal([player], map.Marks);
        Assert.False(new SettingsService(frame.SettingsService.FilePath).Current.MapShowSafeSquare);
        using (var next = new MapFrame(static saved => saved.MapShowSafeSquare = false))
            Assert.False(next.Settings.MapShowSafeSquare);

        frame.Settings.MapShowSafeSquare = true;
        Spawn(101, 2_920_771, Me + new Vector3(900, -300, 0));
        map.UpdateMarks(Me, false, 2_000);
        Assert.Equal([new MapMark(MapMarkKind.SafeSquare, 9, -3)], map.Marks);
        Parse(0x42, [101, 0x00, 0x03]);
        map.UpdateMarks(Me, false, 2_000);
        Assert.Empty(map.Marks);

        // Modes, code, flags, 02, where it stands, no heading, then its 4,655 HP of 4,655.
        void Spawn(byte id, int code, Vector3 at) => Assert.True(Parse(0x41, [id, 0x04, 0x20, 0x00, .. BitConverter.GetBytes(code), 0x00, 0x02, .. BitConverter.GetBytes(at.X),
            .. BitConverter.GetBytes(at.Y), .. BitConverter.GetBytes(at.Z), .. new byte[6], 0x01, 0xAF, 0x24, 0xAF, 0x24, 0x64, 0x00, 0x00, 0x00, 0x64, 0x00, 0x00, 0x00, .. new byte[16]]));
        bool Parse(byte opcode, byte[] body) =>
            parser.ParsePacketEntry(BuildFrame(opcode, 0x36, body), new TcpConnection(1, 2, 3, 4), new PacketProcessingTimestamp(1_796_036_000_000, 0), 1);
    }

    // A gold ring for each living creature in sight whose loot feeds a pet the pet farming frame lists: not its dead, not
    // those of a pet at max, nor of one without a point for 5 minutes; none with "Pet creatures" hidden.
    [Fact]
    public void The_Creatures_Of_The_Listed_Pets_Are_Placed()
    {
        using var frame = new MapFrame();
        var map = frame.ViewModel;
        PetProgress.ReadList(ListFrame([(1110, 2)], [(1110, 74)]));
        frame.Point(1022, Crasaur, 1_000);
        frame.Point(1110, Slink, 2_000);
        frame.Point(1040, Kalgolem, 100_000);
        NpcSight.Saw(40_001, Crasaur, Me + new Vector3(2_000, -500, 0), 100_000, dead: false);
        NpcSight.Saw(40_002, Crasaur, Me + new Vector3(300, 0, 0), 100_000, dead: true);
        NpcSight.Saw(40_003, Slink, Me + new Vector3(0, 300, 0), 100_000, dead: false);
        NpcSight.Saw(40_004, Kalgolem, Me + new Vector3(-700, 0, 0), 100_000, dead: false);

        map.UpdateMarks(Me, false, 301_050);
        Assert.Equal([new(MapMarkKind.PetCreature, -7, 0), new(MapMarkKind.PetCreature, 20, -5)], Sorted(map));

        // The frame keeping only 2 pets, those whose points came last: Crasaur's pet's is the oldest (the one at max keeps
        // its place, without creatures).
        frame.Settings.PetFarmingTrackedPets = 2;
        map.UpdateMarks(Me, false, 301_050);
        Assert.Equal([new MapMark(MapMarkKind.PetCreature, -7, 0)], map.Marks);
        // Saved once its slider is let go, kept through the frames' own saves, and 1-16 only.
        frame.Settings.SaveOverlayOpacity();
        frame.SettingsService.Update(static s => s.MapPosition = new System.Drawing.Point(1, 2));
        Assert.Equal(2, new SettingsService(frame.SettingsService.FilePath).Current.PetFarmingTrackedPets);
        Assert.Equal((1, 16), (new AppSettings { PetFarmingTrackedPets = 0 }.PetFarmingTrackedPets, new AppSettings { PetFarmingTrackedPets = 17 }.PetFarmingTrackedPets));
        frame.Settings.PetFarmingTrackedPets = 16;

        // Crasaur's pet had its point 5 minutes and a millisecond ago.
        map.UpdateMarks(Me, false, 301_051);
        Assert.Equal([new MapMark(MapMarkKind.PetCreature, -7, 0)], map.Marks);

        frame.Settings.MapShowPets = false;
        map.UpdateMarks(Me, false, 301_051);
        Assert.Empty(map.Marks);
    }

    // Calibrate adds a white ring for every living monster and boss in sight, by the game data's kind: not a friendly NPC,
    // not a dead monster; under the pets' creatures, which are monsters too.
    [Fact]
    public void Calibrating_Places_Every_Monster_In_Sight()
    {
        using var frame = new MapFrame();
        var map = frame.ViewModel;
        CombatResourceRegistry.SetGameResources(ResourceCatalog.Load(ResourceLanguage.English));
        Assert.Equal([NpcKind.Monster, NpcKind.Boss, NpcKind.Friendly], new[] { Monster, Boss, Friendly }.Select(Kind));
        NpcSight.Saw(40_001, Monster, Me + new Vector3(1_000, 0, 0), 1_000, dead: false);
        NpcSight.Saw(40_002, Boss, Me + new Vector3(0, 2_000, 0), 1_000, dead: false);
        NpcSight.Saw(40_003, Friendly, Me + new Vector3(-1_000, 0, 0), 1_000, dead: false);
        NpcSight.Saw(40_004, Monster, Me + new Vector3(0, -1_000, 0), 1_000, dead: true);

        map.UpdateMarks(Me, false, 2_000);
        Assert.Empty(map.Marks);

        map.IsCalibrating = true;
        map.UpdateMarks(Me, false, 2_000);
        Assert.Equal([new(MapMarkKind.Monster, 0, 20), new(MapMarkKind.Monster, 10, 0)], Sorted(map));

        frame.Point(1022, Monster, 2_100);
        map.UpdateMarks(Me, false, 3_000);
        Assert.Equal([MapMarkKind.Monster, MapMarkKind.Monster, MapMarkKind.PetCreature], map.Marks.Select(static mark => mark.Kind));

        static NpcKind Kind(int code) =>
            CombatResourceRegistry.TryResolveNpcCatalogEntry(code, out var entry) ? CombatResourceRegistry.ResolveNpcKind(entry.Kind) : NpcKind.Unknown;
    }

    // No white ring for a creature its 0x4136 says is level 1: the minimap has no dot for the Shadow Spiders. A level the frame
    // didn't carry (0) and level 32 keep theirs; NpcSight keeps the spider (the loot pickup names its corpse by it).
    [Fact]
    public void Calibrating_Leaves_Out_Level_1_Creatures()
    {
        using var frame = new MapFrame();
        var map = frame.ViewModel;
        CombatResourceRegistry.SetGameResources(ResourceCatalog.Load(ResourceLanguage.English));
        NpcSight.Saw(40_001, Spider, Me + new Vector3(1_000, 0, 0), 1_000, dead: false, level: 1);
        NpcSight.Saw(40_002, Spider, Me + new Vector3(-1_000, 0, 0), 1_000, dead: false);
        NpcSight.Saw(40_003, Monster, Me + new Vector3(0, 2_000, 0), 1_000, dead: false, level: 32);

        map.IsCalibrating = true;
        map.UpdateMarks(Me, false, 2_000);
        Assert.Equal([new(MapMarkKind.Monster, -10, 0), new(MapMarkKind.Monster, 0, 20)], Sorted(map));
        Assert.True(NpcSight.TryGetCode(40_001, out _));
    }

    // The players in sight as Players in sight has them (made-up players; see PlayerListViewModelTests): an enemy as their
    // class's icon (EnemyPlayer), with an arrow when more than 3 m above or below you; an ally of your side (AllyPlayer) only
    // once shown, drawn among the enemies by rank and distance, the nearer over the farther (see
    // The_More_Important_Players_Are_Drawn_Over_The_Others); not your party or force while they're hidden (here; shown at
    // first: see below), never one the scene doesn't know (you among them); none without your position.
    [Fact]
    public void Players_In_Sight_Are_Marked_By_Side_And_Class_With_Their_Level()
    {
        using var frame = new MapFrame();
        var map = frame.ViewModel;
        frame.Settings.MapShowGroup = false;
        PlayerPositions.Seen[] seen =
        [
            new(11, Me + new Vector3(1_000, 0, 400), 0),
            new(12, Me + new Vector3(-1_000, 0, -200), 0),
            new(21, Me + new Vector3(0, -500, 0), 0),
            new(22, Me + new Vector3(300, 300, 0), 0),
            new(99, Me + new Vector3(-300, 300, 0), 0),
        ];
        SightPlayer[] players =
        [
            new(11, Known: true, "Abcd", CharacterClass.Ranger, IsEnemy: true),
            new(12, Known: true, "Efgh", CharacterClass.Sorcerer, IsEnemy: true),
            new(21, Known: true, "Ijkl", CharacterClass.Cleric),
            new(22, Known: true, "Mnop", CharacterClass.Templar, InYourGroup: true),
            new(99),
        ];

        map.UpdateMarks(Me, false, 2_000, seen, players);
        Assert.Equal([new(MapMarkKind.EnemyPlayer, 10, 0, 1, Class: CharacterClass.Ranger, EntityId: 11), new(MapMarkKind.EnemyPlayer, -10, 0, Class: CharacterClass.Sorcerer, EntityId: 12)],
            map.Marks);

        frame.Settings.MapShowAllies = true;
        map.UpdateMarks(Me, false, 2_000, seen, players);
        Assert.Equal([MapMarkKind.EnemyPlayer, MapMarkKind.EnemyPlayer, MapMarkKind.AllyPlayer], map.Marks.Select(static mark => mark.Kind));
        Assert.Equal(new MapMark(MapMarkKind.AllyPlayer, 0, -5, Class: CharacterClass.Cleric, EntityId: 21), map.Marks[2]);

        frame.Settings.MapShowEnemies = false;
        map.UpdateMarks(Me, false, 2_000, seen, players);
        Assert.Equal([MapMarkKind.AllyPlayer], map.Marks.Select(static mark => mark.Kind));

        map.UpdateMarks(null, false, 2_000, seen, players);
        Assert.Empty(map.Marks);
    }

    // Party and force (the user's wishes, 3 Dec 2026; shown at first): your party and force members in sight drawn as allies
    // (green) with a blue ring, over everyone but enemies aiming at you, then your legion's allies, then the rest, the nearer
    // over the farther; the players of your legion (InYourLegion, which the scene works out: see DeathRecapTests) with a green
    // ring, enemies too, while Legion rings are shown (at first); the blue ring wins for a member of both and stays with
    // Legion rings hidden. Each kind only as shown; the players are read while any of the three is shown, also your party
    // and force alone.
    [Fact]
    public void Your_Party_And_Force_Show_With_A_Blue_Ring_And_Your_Legion_With_A_Green_One()
    {
        using var frame = new MapFrame();
        var map = frame.ViewModel;
        PlayerPositions.Seen[] seen =
        [
            new(11, Me + new Vector3(1_000, 0, 0), 0),
            new(12, Me + new Vector3(2_000, 0, 0), 0),
            new(21, Me + new Vector3(-1_000, 0, 0), 0),
            new(22, Me + new Vector3(-2_000, 0, 0), 0),
            new(23, Me + new Vector3(-3_000, 0, 0), 0),
            new(24, Me + new Vector3(-4_000, 0, 0), 0),
        ];
        SightPlayer[] players =
        [
            new(11, Known: true, "Abcd", CharacterClass.Ranger, IsEnemy: true, InYourLegion: true),
            new(12, Known: true, "Efgh", CharacterClass.Sorcerer, IsEnemy: true),
            new(21, Known: true, "Ijkl", CharacterClass.Cleric),
            new(22, Known: true, "Mnop", CharacterClass.Templar, InYourGroup: true),
            new(23, Known: true, "Qrst", CharacterClass.Chanter, InYourGroup: true, InYourLegion: true),
            new(24, Known: true, Class: CharacterClass.Gladiator, InYourLegion: true),
        ];

        // At first enemies and your party and force: your legion's enemy in a green ring, Qrst (of both) in the blue one.
        Assert.Equal((true, true, true, false), (frame.Settings.MapShowGroup, frame.Settings.MapShowLegion, frame.Settings.MapShowEnemies, frame.Settings.MapShowAllies));
        map.UpdateMarks(Me, false, 2_000, seen, players);
        Assert.Equal<(MapMarkKind, float, MapRing)>([(MapMarkKind.EnemyPlayer, 20, MapRing.None), (MapMarkKind.EnemyPlayer, 10, MapRing.Legion),
            (MapMarkKind.AllyPlayer, -30, MapRing.Group), (MapMarkKind.AllyPlayer, -20, MapRing.Group)], map.Marks.Select(static mark => (mark.Kind, mark.East, mark.Ring)));
        Assert.Equal(new MapMark(MapMarkKind.AllyPlayer, -20, 0, Class: CharacterClass.Templar, Ring: MapRing.Group, EntityId: 22), map.Marks[3]);

        // With the allies: your legion's ally (-40) over the rest, Abcd (10 m) over Ijkl (10 m too) by the lower id.
        frame.Settings.MapShowAllies = true;
        map.UpdateMarks(Me, false, 2_000, seen, players);
        Assert.Equal<(float, MapRing)>([(20, MapRing.None), (-10, MapRing.None), (10, MapRing.Legion), (-40, MapRing.Legion), (-30, MapRing.Group), (-20, MapRing.Group)],
            map.Marks.Select(static mark => (mark.East, mark.Ring)));

        // Legion rings hidden: the same players in the same order, none in a green ring, your party and force still in the
        // blue one; kept.
        frame.Settings.MapShowLegion = false;
        map.UpdateMarks(Me, false, 2_000, seen, players);
        Assert.Equal<(float, MapRing)>([(20, MapRing.None), (-10, MapRing.None), (10, MapRing.None), (-40, MapRing.None), (-30, MapRing.Group), (-20, MapRing.Group)],
            map.Marks.Select(static mark => (mark.East, mark.Ring)));
        Assert.False(new SettingsService(frame.SettingsService.FilePath).Current.MapShowLegion);

        // Party and force hidden: the allies without them.
        frame.Settings.MapShowGroup = false;
        map.UpdateMarks(Me, false, 2_000, seen, players);
        Assert.Equal([20f, -10f, 10f, -40f], map.Marks.Select(static mark => mark.East));

        (frame.Settings.MapShowEnemies, frame.Settings.MapShowAllies) = (false, false);
        Assert.False(map.ReadsPlayers);
        frame.Settings.MapShowGroup = true;
        Assert.True(map.ReadsPlayers);
        Assert.True(new SettingsService(frame.SettingsService.FilePath).Current.MapShowGroup);

        // As saved at the next start (party and force and the legion rings hidden), the pets' creatures' rings' width and the
        // players' rings' too.
        using var next = new MapFrame(static saved => (saved.MapShowGroup, saved.MapShowLegion, saved.MapPetRingWidth, saved.MapRingWidth) = (false, false, 6, 5));
        Assert.Equal((false, false, 6, 5), (next.Settings.MapShowGroup, next.Settings.MapShowLegion, next.Settings.MapPetRingWidth, next.Settings.MapRingWidth));
    }

    // One who left your party or force (LeftGroup, as GroupLeaves.Mark sets it; the scene still has them in your group) shows
    // as anyone else: only with Allied players shown, without the blue ring, in the green one if of your legion (and drawn
    // as your legion's ally); Party and force no longer covers them. Efgh, still in your group, keeps the blue ring.
    [Fact]
    public void A_Player_Who_Left_Your_Group_Shows_As_Anyone_Else()
    {
        using var frame = new MapFrame();
        var map = frame.ViewModel;
        PlayerPositions.Seen[] seen =
        [
            new(21, Me + new Vector3(-1_000, 0, 0), 0),
            new(22, Me + new Vector3(-2_000, 0, 0), 0, LeftGroup: true),
            new(23, Me + new Vector3(-3_000, 0, 0), 0, LeftGroup: true),
            new(24, Me + new Vector3(-4_000, 0, 0), 0),
        ];
        SightPlayer[] players =
        [
            new(21, Known: true, "Ijkl", CharacterClass.Cleric),
            new(22, Known: true, "Mnop", CharacterClass.Templar, InYourGroup: true),
            new(23, Known: true, "Qrst", CharacterClass.Chanter, InYourGroup: true, InYourLegion: true),
            new(24, Known: true, "Efgh", CharacterClass.Sorcerer, InYourGroup: true),
        ];

        map.UpdateMarks(Me, false, 2_000, seen, players);
        Assert.Equal([new MapMark(MapMarkKind.AllyPlayer, -40, 0, Class: CharacterClass.Sorcerer, Ring: MapRing.Group, EntityId: 24)], map.Marks);

        frame.Settings.MapShowAllies = true;
        map.UpdateMarks(Me, false, 2_000, seen, players);
        Assert.Equal<(float, MapRing)>([(-20, MapRing.None), (-10, MapRing.None), (-30, MapRing.Legion), (-40, MapRing.Group)],
            map.Marks.Select(static mark => (mark.East, mark.Ring)));

        frame.Settings.MapShowLegion = false;
        map.UpdateMarks(Me, false, 2_000, seen, players);
        Assert.Equal<(float, MapRing)>([(-20, MapRing.None), (-10, MapRing.None), (-30, MapRing.None), (-40, MapRing.Group)],
            map.Marks.Select(static mark => (mark.East, mark.Ring)));

        frame.Settings.MapShowGroup = false;
        map.UpdateMarks(Me, false, 2_000, seen, players);
        Assert.Equal([-20f, -10f, -30f], map.Marks.Select(static mark => mark.East));
    }

    // With Ranks on player icons each player's mark has their rank in short (made-up players, the grades as the spawn
    // carries them): a Commander (2) "C", a General (4) "G", a 3★ Officer (7) "3★", a Soldier 6 (15) "6", none for a trainee
    // (19) or a rank not known (0); gold (HighRank) for an enemy of the rank Players in sight alerts from (7 at first) or
    // higher, never for an ally. Off (at first): no ranks at all. Every grade in short, the four highest in English here.
    // The higher rank is drawn over the lower, the ally's too (none of them is of your group or legion).
    [Fact]
    public void Ranks_Go_Into_The_Players_Marks_When_Shown()
    {
        using var frame = new MapFrame();
        var map = frame.ViewModel;
        frame.Settings.MapShowAllies = true;
        PlayerPositions.Seen[] seen =
        [
            new(11, Me + new Vector3(1_000, 0, 0), 0),
            new(12, Me + new Vector3(2_000, 0, 0), 0),
            new(13, Me + new Vector3(3_000, 0, 0), 0),
            new(14, Me + new Vector3(4_000, 0, 0), 0),
            new(15, Me + new Vector3(5_000, 0, 0), 0),
            new(21, Me + new Vector3(-1_000, 0, 0), 0),
        ];
        SightPlayer[] players =
        [
            new(11, Known: true, "Abcd", CharacterClass.Ranger, IsEnemy: true, Rank: 4),
            new(12, Known: true, "Efgh", CharacterClass.Sorcerer, IsEnemy: true, Rank: 7),
            new(13, Known: true, "Ijkl", CharacterClass.Cleric, IsEnemy: true, Rank: 15),
            new(14, Known: true, "Mnop", CharacterClass.Templar, IsEnemy: true, Rank: 19),
            new(15, Known: true, "Qrst", CharacterClass.Gladiator, IsEnemy: true),
            new(21, Known: true, Class: CharacterClass.Chanter, Rank: 2),
        ];

        map.UpdateMarks(Me, false, 2_000, seen, players);
        Assert.Equal(6, map.Marks.Count);
        Assert.All(map.Marks, static mark => Assert.Equal(((string?)null, false), (mark.Rank, mark.HighRank)));

        frame.Settings.MapShowRanks = true;
        map.UpdateMarks(Me, false, 2_000, seen, players);
        Assert.Equal<(string?, bool)>([(null, false), (null, false), ("6", false), ("3★", true), ("G", true), ("C", false)], map.Marks.Select(static mark => (mark.Rank, mark.HighRank)));
        Assert.Equal(new MapMark(MapMarkKind.EnemyPlayer, 20, 0, Class: CharacterClass.Sorcerer, Rank: "3★", HighRank: true, EntityId: 12), map.Marks[3]);

        // Players in sight alerting from General up: the 3★ Officer is no longer gold.
        frame.Settings.PlayerListAlertRank = 4;
        map.UpdateMarks(Me, false, 2_000, seen, players);
        Assert.Equal([false, false, false, false, true, false], map.Marks.Select(static mark => mark.HighRank));

        Assert.Equal<string?>([null, "SC", "C", "M", "G", "5★", "4★", "3★", "2★", "1★", "1", "2", "3", "4", "5", "6", "7", "8", "9", null],
            Enumerable.Range(0, 20).Select(rank => MapViewModel.RankLabel(rank, frame.Settings.Localization)));
    }

    // In the Abyss Outland the level in the match with the gear's points in brackets takes the rank's place, never in gold; a
    // higher level is drawn over a lower one, whoever isn't known (no label) under both. Off, nothing there either.
    [Fact]
    public void In_The_Outland_The_Marks_Have_Level_And_Gear()
    {
        using var frame = new MapFrame();
        var map = frame.ViewModel;
        PlayerPositions.Seen[] seen = [new(11, Me + new Vector3(3_000, 0, 0), 0), new(12, Me + new Vector3(2_000, 0, 0), 0), new(13, Me + new Vector3(1_000, 0, 0), 0)];
        SightPlayer[] players = [.. seen.Select(static one => new SightPlayer(one.EntityId, Known: true, Class: CharacterClass.Ranger, IsEnemy: true, Rank: one.EntityId - 10))];
        try
        {
            Outland.Clear();
            Outland.Entering(190);
            Outland.Spawned(11, PlayerListViewModelTests.Spawn(level: 9, 118_030_001, 118_140_002));
            Outland.Spawned(12, PlayerListViewModelTests.Spawn(level: 12, 218_350_001));
            map.UpdateMarks(Me, false, 2_000, seen, players);
            Assert.All(map.Marks, static mark => Assert.Null(mark.Rank));

            frame.Settings.MapShowRanks = true;
            map.UpdateMarks(Me, false, 2_000, seen, players);
            Assert.Equal<(string?, bool)>([(null, false), ("9 (7)", false), ("12 (2)", false)], map.Marks.Select(static mark => (mark.Rank, mark.HighRank)));
        }
        finally
        {
            Outland.Clear();
        }
    }

    // Who's drawn over whom (the user's wish, 3 Dec 2026; MapView paints the marks in their order, so the most important
    // come last): an enemy whose last aimed skill went at you over everyone, then your party and force, then your legion's
    // allies, then everyone else, enemies and allies alike: your legion's enemy among them (keeping its green ring) and an
    // ally whose aimed skill went at you (a heal or a buff). Within each the higher rank over the lower, a rank not known
    // lowest; at equal rank the nearer over the farther.
    [Fact]
    public void The_More_Important_Players_Are_Drawn_Over_The_Others()
    {
        using var frame = new MapFrame();
        var map = frame.ViewModel;
        frame.Settings.MapShowAllies = true;
        const int self = 7_001;
        PlayerPositions.Seen[] seen =
        [
            new(31, Me + new Vector3(-2_000, 0, 0), self),
            new(41, Me + new Vector3(-3_000, 0, 0), 0),
            new(51, Me + new Vector3(-4_000, 0, 0), 0),
            new(61, Me + new Vector3(0, 5_000, 0), 0),
            new(11, Me + new Vector3(1_000, 0, 0), 0),
            new(21, Me + new Vector3(-1_000, 0, 0), 0),
            new(16, Me + new Vector3(6_000, 0, 0), 0),
            new(17, Me + new Vector3(1_500, 0, 0), 0),
            new(22, Me + new Vector3(0, -2_500, 0), self),
        ];
        SightPlayer[] players =
        [
            new(31, Known: true, "Abcd", CharacterClass.Assassin, IsEnemy: true),
            new(41, Known: true, "Efgh", CharacterClass.Templar, InYourGroup: true),
            new(51, Known: true, "Ijkl", CharacterClass.Chanter, InYourLegion: true),
            new(61, Known: true, "Mnop", CharacterClass.Ranger, IsEnemy: true, InYourLegion: true),
            new(11, Known: true, "Qrst", CharacterClass.Sorcerer, IsEnemy: true, Rank: 4),
            new(21, Known: true, Class: CharacterClass.Cleric, Rank: 2),
            new(16, Known: true, Class: CharacterClass.Gladiator, IsEnemy: true, Rank: 10),
            new(17, Known: true, Class: CharacterClass.Ranger, IsEnemy: true, Rank: 10),
            new(22, Known: true, Class: CharacterClass.Chanter, Rank: 19),
        ];

        map.UpdateMarks(Me, false, 2_000, seen, players, self);
        Assert.Equal<(MapMarkKind, float, float, MapRing)>([(MapMarkKind.EnemyPlayer, 0, 50, MapRing.Legion), (MapMarkKind.AllyPlayer, 0, -25, MapRing.None),
                (MapMarkKind.EnemyPlayer, 60, 0, MapRing.None), (MapMarkKind.EnemyPlayer, 15, 0, MapRing.None), (MapMarkKind.EnemyPlayer, 10, 0, MapRing.None),
                (MapMarkKind.AllyPlayer, -10, 0, MapRing.None), (MapMarkKind.AllyPlayer, -40, 0, MapRing.Legion), (MapMarkKind.AllyPlayer, -30, 0, MapRing.Group),
                (MapMarkKind.EnemyPlayer, -20, 0, MapRing.None)],
            map.Marks.Select(static mark => (mark.Kind, mark.East, mark.South, mark.Ring)));
    }

    // Players shown (50 at first; the user's wish, 3 Dec 2026): with more players around than that, only that many of the
    // highest rank stay (a rank not known last; at equal rank the nearer, then the lower id); an enemy aiming at you, your
    // party and force and your legion's allies always stay and don't count. Who stays and the order are worked out as the
    // players are read (readAnew), not at every frame between; kept once let go.
    [Fact]
    public void Over_Players_Shown_Only_The_Highest_Ranked_Stay()
    {
        using var frame = new MapFrame();
        var map = frame.ViewModel;
        frame.Settings.MapShowAllies = true;
        const int self = 7_001;
        PlayerPositions.Seen[] seen =
        [
            new(21, Me + new Vector3(-1_000, 0, 0), 0),
            new(11, Me + new Vector3(1_000, 0, 0), 0),
            new(12, Me + new Vector3(2_000, 0, 0), 0),
            new(17, Me + new Vector3(1_500, 0, 0), 0),
            new(18, Me + new Vector3(0, 1_500, 0), 0),
            new(16, Me + new Vector3(6_000, 0, 0), 0),
            new(13, Me + new Vector3(3_000, 0, 0), 0),
            new(15, Me + new Vector3(5_000, 0, 0), 0),
            new(31, Me + new Vector3(-2_000, 0, 0), self),
            new(41, Me + new Vector3(-3_000, 0, 0), 0),
            new(51, Me + new Vector3(-4_000, 0, 0), 0),
        ];
        SightPlayer[] players =
        [
            new(21, Known: true, "Abcd", CharacterClass.Cleric, Rank: 2),
            new(11, Known: true, "Efgh", CharacterClass.Ranger, IsEnemy: true, Rank: 4),
            new(12, Known: true, "Ijkl", CharacterClass.Sorcerer, IsEnemy: true, Rank: 7),
            new(17, Known: true, "Mnop", CharacterClass.Templar, IsEnemy: true, Rank: 10),
            new(18, Known: true, "Qrst", CharacterClass.Gladiator, IsEnemy: true, Rank: 10),
            new(16, Known: true, Class: CharacterClass.Chanter, IsEnemy: true, Rank: 10),
            new(13, Known: true, Class: CharacterClass.Assassin, IsEnemy: true, Rank: 15),
            new(15, Known: true, Class: CharacterClass.Ranger, IsEnemy: true),
            new(31, Known: true, Class: CharacterClass.Sorcerer, IsEnemy: true),
            new(41, Known: true, Class: CharacterClass.Templar, InYourGroup: true),
            new(51, Known: true, Class: CharacterClass.Cleric, InYourLegion: true),
        ];

        Assert.Equal(50, frame.Settings.MapMaxPlayers);
        map.UpdateMarks(Me, false, 2_000, seen, players, self);
        Assert.Equal(11, map.Marks.Count);

        // 5: the rank 10 farther off, the rank 15 and the one not known go; 17 and 18 are both 15 m off: by id.
        frame.Settings.MapMaxPlayers = 5;
        map.UpdateMarks(Me, false, 2_000, seen, players, self, readAnew: false);
        Assert.Equal(11, map.Marks.Count);
        map.UpdateMarks(Me, false, 2_000, seen, players, self);
        Assert.Equal<(float, float)>([(0, 15), (15, 0), (20, 0), (10, 0), (-10, 0), (-40, 0), (-30, 0), (-20, 0)],
            map.Marks.Select(static mark => (mark.East, mark.South)));

        frame.Settings.SaveOverlayOpacity();
        Assert.Equal(5, new SettingsService(frame.SettingsService.FilePath).Current.MapMaxPlayers);
    }

    // Lowest HP on top (the user's wish, 16 Dec 2026): with it on, your party is drawn by their HP share as the group frame
    // has it (PartyHp), the lowest over the others: Efgh (20 %) over Ijkl (60 %) over Abcd and Mnop (full; Abcd's HP hasn't
    // come, which counts as full), those two by rank as before, and all of them over Qrst of your force (not in the group
    // frame's party), who by rank alone would be over them all; the enemy aiming at you over everyone. Auto (at first) is on
    // while your character is a Cleric and off for a Templar or before the class is known (the order by rank as before); On
    // and Off whatever the class, each kept.
    [Fact]
    public void With_Lowest_HP_On_Top_Your_Party_Is_Drawn_By_Their_HP()
    {
        using var frame = new MapFrame();
        var map = frame.ViewModel;
        var settings = frame.Settings;
        const int self = 7_001;
        PlayerPositions.Seen[] seen =
        [
            new(11, Me + new Vector3(1_000, 0, 0), self),
            new(21, Me + new Vector3(-1_000, 0, 0), 0),
            new(22, Me + new Vector3(-2_000, 0, 0), 0),
            new(23, Me + new Vector3(-3_000, 0, 0), 0),
            new(24, Me + new Vector3(-4_000, 0, 0), 0),
            new(25, Me + new Vector3(-5_000, 0, 0), 0),
        ];
        SightPlayer[] players =
        [
            new(11, Known: true, Class: CharacterClass.Ranger, IsEnemy: true),
            new(21, Known: true, "Abcd", CharacterClass.Templar, InYourGroup: true, Rank: 9),
            new(22, Known: true, "Efgh", CharacterClass.Sorcerer, InYourGroup: true, Rank: 15),
            new(23, Known: true, "Ijkl", CharacterClass.Chanter, InYourGroup: true),
            new(24, Known: true, "Mnop", CharacterClass.Gladiator, InYourGroup: true, Rank: 12),
            new(25, Known: true, "Qrst", CharacterClass.Assassin, InYourGroup: true, Rank: 2),
        ];
        var partyHp = new Dictionary<int, double> { [21] = 1, [22] = 0.2, [23] = 0.6, [24] = 1 };
        // The marks from the bottom up: the last is drawn over the others.
        int[] byRank = [23, 22, 24, 21, 25, 11], byHp = [25, 24, 21, 23, 22, 11];

        Assert.Equal((AggroColumnMode.Auto, (CharacterClass?)null, false), (settings.MapPartyByHp, settings.LocalPlayerClass, settings.MapOrdersPartyByHp));
        Assert.Equal(byRank, Drawn());
        settings.LocalPlayerClass = CharacterClass.Cleric;
        Assert.Equal(byHp, Drawn());
        settings.LocalPlayerClass = CharacterClass.Templar;
        Assert.Equal(byRank, Drawn());

        settings.MapPartyByHp = AggroColumnMode.Show;
        Assert.Equal(byHp, Drawn());
        Assert.Equal(AggroColumnMode.Show, new SettingsService(frame.SettingsService.FilePath).Current.MapPartyByHp);
        (settings.MapPartyByHp, settings.LocalPlayerClass) = (AggroColumnMode.Hide, CharacterClass.Cleric);
        Assert.Equal(byRank, Drawn());
        Assert.Equal(AggroColumnMode.Hide, new SettingsService(frame.SettingsService.FilePath).Current.MapPartyByHp);

        int[] Drawn()
        {
            map.UpdateMarks(Me, false, 2_000, seen, players, self, partyHp: partyHp);
            return [.. map.Marks.Select(static mark => mark.EntityId)];
        }
    }

    // The Low HP ring (the user's wish, 16 Dec 2026; 50 % at first): a party member below that share of their HP has a red
    // ring instead of the blue one, Abcd at 49 % and Ijkl dead (0 %); Efgh at exactly 50 % keeps the blue one, as do Mnop,
    // whose HP hasn't come on this map (full), Qrst of your force (not in the group frame's party) and everyone while no HP
    // was read; one who left your group (26, at 10 % in the group frame still) shows as anyone else, without a ring. At 95 %
    // Efgh's turns red too; at 0 none is red. Saved once let go, and read with Lowest HP on top at the next start.
    [Fact]
    public void A_Party_Member_Below_The_Low_HP_Share_Has_A_Red_Ring()
    {
        using var frame = new MapFrame();
        var map = frame.ViewModel;
        frame.Settings.MapShowAllies = true;
        PlayerPositions.Seen[] seen =
        [
            new(21, Me + new Vector3(-1_000, 0, 0), 0),
            new(22, Me + new Vector3(-2_000, 0, 0), 0),
            new(23, Me + new Vector3(-3_000, 0, 0), 0),
            new(24, Me + new Vector3(-4_000, 0, 0), 0),
            new(25, Me + new Vector3(-5_000, 0, 0), 0),
            new(26, Me + new Vector3(-6_000, 0, 0), 0, LeftGroup: true),
        ];
        SightPlayer[] players =
        [
            new(21, Known: true, "Abcd", CharacterClass.Templar, InYourGroup: true),
            new(22, Known: true, "Efgh", CharacterClass.Sorcerer, InYourGroup: true),
            new(23, Known: true, "Ijkl", CharacterClass.Chanter, InYourGroup: true),
            new(24, Known: true, "Mnop", CharacterClass.Gladiator, InYourGroup: true),
            new(25, Known: true, "Qrst", CharacterClass.Assassin, InYourGroup: true),
            new(26, Known: true, Class: CharacterClass.Cleric, InYourGroup: true),
        ];
        var partyHp = new Dictionary<int, double> { [21] = 0.49, [22] = 0.5, [23] = 0, [24] = 1, [26] = 0.1 };
        var (low, blue, none) = (MapRing.LowHp, MapRing.Group, MapRing.None);

        Assert.Equal(50, frame.Settings.MapLowHpPercent);
        Assert.Equal([low, blue, low, blue, blue, none], Rings(partyHp));
        Assert.Equal([blue, blue, blue, blue, blue, none], Rings(null));
        frame.Settings.MapLowHpPercent = 95;
        Assert.Equal([low, low, low, blue, blue, none], Rings(partyHp));
        frame.Settings.MapLowHpPercent = 0;
        Assert.Equal([blue, blue, blue, blue, blue, none], Rings(partyHp));

        frame.Settings.SaveOverlayOpacity();
        Assert.Equal(0, new SettingsService(frame.SettingsService.FilePath).Current.MapLowHpPercent);
        using var next = new MapFrame(static saved => (saved.MapPartyByHp, saved.MapLowHpPercent) = (AggroColumnMode.Show, 35));
        Assert.Equal((AggroColumnMode.Show, true, 35), (next.Settings.MapPartyByHp, next.Settings.MapOrdersPartyByHp, next.Settings.MapLowHpPercent));

        // Each player's ring, by their id (21-26).
        MapRing[] Rings(Dictionary<int, double>? hp)
        {
            map.UpdateMarks(Me, false, 2_000, seen, players, partyHp: hp);
            return [.. map.Marks.OrderBy(static mark => mark.EntityId).Select(static mark => mark.Ring)];
        }
    }

    // The red rings breathe (the user's wish, 16 Dec 2026): their opacity (Pulse, which MapView draws them with) is 1 at each
    // whole second of the capture clock, 0.65 a quarter on and 0.3 half a second on, taken at the start of the map's frame
    // (Map frame rate, 10 a second at first), so two reads in one frame agree and the map is drawn anew no more often than
    // that; at 60 a second the frames are 16 ms long. Without a red ring (no one low, the ring off, no position) it is 1, so
    // nothing is drawn anew for it.
    [Fact]
    public void The_Red_Rings_Breathe_Once_A_Second_In_The_Maps_Frames()
    {
        using var frame = new MapFrame();
        var map = frame.ViewModel;
        PlayerPositions.Seen[] seen = [new(21, Me + new Vector3(-1_000, 0, 0), 0)];
        SightPlayer[] players = [new(21, Known: true, "Abcd", CharacterClass.Templar, InYourGroup: true)];
        var (low, fine) = (new Dictionary<int, double> { [21] = 0.3 }, new Dictionary<int, double> { [21] = 0.8 });

        Assert.Equal<double>([1, 0.65, 0.3, 0.65, 1], new long[] { 2_000, 2_250, 2_500, 2_750, 3_000 }.Select(static t => Math.Round(MapViewModel.PulseAt(t), 9)));
        Assert.Equal(1, Pulse(2_099, low), 9);
        Assert.Equal(0.3, Pulse(2_500, low), 9);
        Assert.Equal(0.3, Pulse(2_599, low), 9);
        Assert.Equal(MapViewModel.PulseAt(2_200), Pulse(2_250, low));
        Assert.Equal(1, Pulse(2_550, fine));
        map.UpdateMarks(null, false, 2_550, seen, players, partyHp: low);
        Assert.Equal(1, map.Pulse);

        frame.Settings.MapFramesPerSecond = 60;
        Assert.Equal(Pulse(2_496, low), Pulse(2_511, low));
        Assert.NotEqual(Pulse(2_511, low), Pulse(2_512, low));
        frame.Settings.MapLowHpPercent = 0;
        Assert.Equal(1, Pulse(2_500, low));

        double Pulse(long now, Dictionary<int, double> partyHp)
        {
            map.UpdateMarks(Me, false, now, seen, players, partyHp: partyHp);
            return map.Pulse;
        }
    }

    // The party's HP shares as the group frame shows them (PartyHp): you left out (you have no mark); 300 of 1,000 HP 0.3;
    // HP over the max HP (a heal before the max came) and HP without a max HP as full; HP that hasn't come on this map as
    // full too; a dead member 0. What was there before goes.
    [Fact]
    public void Your_Partys_HP_Shares_Are_Read_As_The_Group_Frame_Shows_Them()
    {
        var shares = new Dictionary<int, double> { [99] = 0.5 };
        MapViewModel.PartyHp(
        [
            new(7_001, "Abcd", IsLocalPlayer: true, CurrentHp: 100, MaxHp: 1_000),
            new(21, "Efgh", IsLocalPlayer: false, CurrentHp: 300, MaxHp: 1_000),
            new(22, "Ijkl", IsLocalPlayer: false, CurrentHp: 1_200, MaxHp: 1_000),
            new(23, "Mnop", IsLocalPlayer: false, CurrentHp: 500, MaxHp: null),
            new(24, "Qrst", IsLocalPlayer: false, CurrentHp: null, MaxHp: 1_000),
            new(25, "", IsLocalPlayer: false, CurrentHp: 0, MaxHp: 1_000),
        ], shares);
        Assert.Equal<(int, double)>([(21, 0.3), (22, 1), (23, 1), (24, 1), (25, 0)], shares.OrderBy(static share => share.Key).Select(static share => (share.Key, share.Value)));
    }

    // The name shown while the cursor is on a player's icon (the user's wish, 7 Dec 2026), as Players in sight names them: by
    // name with names shown; else by class and a number the map gives as each is first named, kept as they come and go, new
    // on another map (your entity changed). None for a player not in the last read (gone from sight, in stealth).
    [Fact]
    public void A_Drawn_Player_Is_Named_As_Players_In_Sight_Names_Them()
    {
        using var frame = new MapFrame();
        var map = frame.ViewModel;
        PlayerPositions.Seen[] seen = [new(11, Me + new Vector3(1_000, 0, 0), 0), new(12, Me + new Vector3(2_000, 0, 0), 0)];
        SightPlayer[] players = [new(11, Known: true, "Abcd", CharacterClass.Ranger, IsEnemy: true), new(12, Known: true, "Efgh", CharacterClass.Ranger, IsEnemy: true)];

        map.UpdateMarks(Me, false, 2_000, seen, players, self: 7_001);
        Assert.Equal([12, 11], map.Marks.Select(static mark => mark.EntityId));
        Assert.Equal("Abcd", map.NameOf(11));

        frame.Settings.ShowPlayerNames = false;
        Assert.Equal(("Ranger 1", "Ranger 2", "Ranger 1"), (map.NameOf(12), map.NameOf(11), map.NameOf(12)));
        Assert.Null(map.NameOf(13));
        map.UpdateMarks(Me, false, 2_000, seen[..1], players[..1], self: 7_001);
        Assert.Equal(("Ranger 2", (string?)null), (map.NameOf(11), map.NameOf(12)));

        map.UpdateMarks(Me, false, 2_000, seen, players, self: 7_002);
        Assert.Equal("Ranger 1", map.NameOf(11));

        // With the servers, here by the map's own setting: behind the names of those who aren't on yours.
        frame.Settings.ShowPlayerNames = true;
        frame.Settings.RememberLocalPlayer(1_301, "Self");
        frame.Settings.ServerNamesByFrame = new Dictionary<string, AggroColumnMode> { [SettingsFlyoutViewModel.MapKey] = AggroColumnMode.Show };
        map.UpdateMarks(Me, false, 2_000, seen, [players[0] with { OriginServerId = 1_001 }, players[1] with { OriginServerId = 1_301 }], self: 7_002);
        Assert.Equal(("Abcd[SIE]", "Efgh"), (map.NameOf(11), map.NameOf(12)));
    }

    // Where MapView draws a mark: from the middle, east to the right and south down, at the body's width over the metres
    // across (the small minimap's 350 px for 299 m: 1.17 px a metre; the largest one's 582 px: 1.95), then stretched
    // left-right and up-down each on its own.
    [Fact]
    public void A_Mark_Goes_East_Right_And_South_Down_From_The_Middle()
    {
        var small = new Size(350, 233);
        var zoom = new MapScale(299, 100, 100);
        var scale = 350 / 299d;
        Assert.Equal(new Point(175, 116.5), MapView.ToScreen(0, 0, zoom, small));
        Assert.Equal(new Point(175 + 10 * scale, 116.5), MapView.ToScreen(10, 0, zoom, small));
        Assert.Equal(new Point(175, 116.5 + 10 * scale), MapView.ToScreen(0, 10, zoom, small));
        Assert.Equal(new Point(175 - 20 * scale, 116.5 - 5 * scale), MapView.ToScreen(-20, -5, zoom, small));
        Assert.Equal(1.9465, MapView.ToScreen(1, 0, zoom, new Size(582, 388)).X - 291, 4);
        Assert.Equal(new Point(175 + 10 * (350 / 450d), 116.5), MapView.ToScreen(10, 0, zoom with { MetersAcross = 450 }, small));

        // Stretched 110 % left-right and 80 % up-down: each axis on its own, the middle where it was.
        var stretched = zoom with { StretchXPercent = 110, StretchYPercent = 80 };
        Assert.Equal(new Point(175, 116.5), MapView.ToScreen(0, 0, stretched, small));
        var at = MapView.ToScreen(10, 10, stretched, small);
        Assert.Equal(175 + 11 * scale, at.X, 9);
        Assert.Equal(116.5 + 8 * scale, at.Y, 9);
    }

    // A scene keeps the map frame like the others: on or off and its place, put back when applied.
    [Fact]
    public void A_Scene_Keeps_The_Map_Frame_And_Its_Place()
    {
        using var frame = new MapFrame();
        var settings = frame.Settings;
        frame.SettingsService.Update(static s => s.MapPosition = new System.Drawing.Point(50, 60));
        var scene = Assert.IsType<SceneViewModel>(settings.AddScene("Farm"));
        var kept = scene.ToModel().Frames[SettingsFlyoutViewModel.MapKey];
        Assert.Equal((SceneFrameState.Open, (System.Drawing.Point?)new System.Drawing.Point(50, 60)), (kept.State, kept.Position));
        Assert.Equal("Map", settings.Localization[SettingsFlyoutViewModel.FrameLabelKey(SettingsFlyoutViewModel.MapKey)]);

        settings.MapEnabled = false;
        frame.SettingsService.Update(static s => s.MapPosition = new System.Drawing.Point(1, 2));
        settings.ApplyScene(scene);
        Assert.Equal((true, (System.Drawing.Point?)new System.Drawing.Point(50, 60)), (settings.MapEnabled, frame.SettingsService.Current.MapPosition));
    }

    // The map reads your position once in each of its frames (Map frame rate, 10 a second at first) and keeps it in
    // between: you (7915, made up) run on east at 5 m/s from B (Use momentum on), so a cube 10 m east of B comes nearer as
    // the frames go. The frames start at whole multiples of their length on the capture clock (1000 / the rate, in whole
    // ms). At 10 a second two reads 80 ms apart in one tenth show the same and the next tenth 0.5 m on; at 60 a second the
    // frames are 16 ms long, so reads 20 ms apart differ (at t + 1,104 and t + 1,120); at 15 a second 66 ms (t + 1,160 to
    // t + 1,225 one frame), at 30 a second 33 ms (t + 1,226 to t + 1,258). With Use momentum off, B as the game sent it.
    [Fact]
    public void The_Map_Reads_Your_Position_Once_In_Each_Of_Its_Frames()
    {
        using var frame = new MapFrame();
        var map = frame.ViewModel;
        // A whole number of tenths and of 16 ms frames.
        const long t = 1_600_000;
        var b = Me + new Vector3(500, 0, 0);
        HiddenCubes.Saw(60_011, Cube, b + new Vector3(1_000, 0, 0), t);
        PlayerPositions.Momentum = true;
        try
        {
            PlayerPositions.UpdateEntity(7_915, Me, t);
            map.ProcessUiFrame(t, 7_915);
            PlayerPositions.UpdateEntity(7_915, b, t + 1_000);
            Assert.Equal(10, East(t + 1_010), 3);
            Assert.Equal(10, East(t + 1_090), 3);
            Assert.Equal(9.5, East(t + 1_100), 3);

            frame.Settings.MapFramesPerSecond = 60;
            Assert.Equal(9.48, East(t + 1_110), 3);
            Assert.Equal(9.4, East(t + 1_130), 3);

            frame.Settings.MapFramesPerSecond = 15;
            Assert.Equal(9.2, East(t + 1_160), 3);
            Assert.Equal(9.2, East(t + 1_225), 3);
            Assert.Equal(8.87, East(t + 1_226), 3);

            frame.Settings.MapFramesPerSecond = 30;
            Assert.Equal(8.87, East(t + 1_258), 3);
            Assert.Equal(8.705, East(t + 1_259), 3);

            PlayerPositions.Momentum = false;
            Assert.Equal(10, East(t + 1_300), 3);
        }
        finally
        {
            PlayerPositions.Momentum = false;
        }

        // The cube's mark, metres east of where the map shows you, as of a read at `now`.
        float East(long now)
        {
            map.ProcessUiFrame(now, 7_915);
            return map.Marks.Single(static mark => mark.Kind == MapMarkKind.Cube).East;
        }
    }

    // Use momentum (off at first, your own position) and Smooth player movement (on at first, the other players') each reach
    // the capture as they're set, kept, and as settings that have them otherwise load.
    [Fact]
    public void Use_Momentum_And_Smooth_Player_Movement_Reach_The_Capture()
    {
        try
        {
            using (var frame = new MapFrame())
            {
                Assert.Equal((false, true), (PlayerPositions.Momentum, PlayerPositions.SmoothPlayerMovement));
                frame.Settings.SmoothPlayerMovement = false;
                Assert.Equal((false, false), (PlayerPositions.Momentum, PlayerPositions.SmoothPlayerMovement));
                frame.Settings.UseMomentum = true;
                Assert.Equal((true, false), (PlayerPositions.Momentum, PlayerPositions.SmoothPlayerMovement));
                var saved = new SettingsService(frame.SettingsService.FilePath).Current;
                Assert.Equal((true, false), (saved.UseMomentum, saved.SmoothPlayerMovement));
            }

            (PlayerPositions.Momentum, PlayerPositions.SmoothPlayerMovement) = (false, true);
            using (new MapFrame(static saved => (saved.UseMomentum, saved.SmoothPlayerMovement) = (true, false)))
                Assert.Equal((true, false), (PlayerPositions.Momentum, PlayerPositions.SmoothPlayerMovement));
        }
        finally
        {
            (PlayerPositions.Momentum, PlayerPositions.SmoothPlayerMovement) = (false, true);
        }
    }

    // Whether you're in a dungeon, for the zoom the map frame keeps for them (MapWindow; the user's report, 20 Dec 2026), by
    // the map you're on (WorkflowTriggerTracker.IsDungeon): not before a map is known (none here), on Cradle of Nihility's
    // map (600121) and a tiered instance's (910033) yes, in a town (1110) no; a map not known yet (0, between maps) keeps
    // the last, as a frame without capture reads it (0). Each frame reads the capture's map, and a view model made on
    // a dungeon's map (the frame opened there) knows it at once.
    [Fact]
    public void The_Map_Knows_Whether_You_Are_In_A_Dungeon()
    {
        using var frame = new MapFrame();
        var map = frame.ViewModel;
        Assert.False(map.InDungeon);

        map.OnMap(600_121);
        Assert.True(map.InDungeon);
        map.OnMap(0);
        map.ProcessUiFrame();
        Assert.True(map.InDungeon);
        map.OnMap(1_110);
        Assert.False(map.InDungeon);
        map.OnMap(0);
        Assert.False(map.InDungeon);
        map.OnMap(910_033);
        Assert.True(map.InDungeon);

        var boundary = frame.Capture.Scene.Owner.Boundary;
        boundary.SetCurrentMap(1_110);
        map.ProcessUiFrame();
        Assert.False(map.InDungeon);
        boundary.SetCurrentMap(600_121);
        Assert.True(new MapViewModel(frame.Capture, frame.Settings).InDungeon);
    }

    private static MapMark[] Sorted(MapViewModel map) => [.. map.Marks.OrderBy(static mark => mark.East).ThenBy(static mark => mark.South)];

    // The frame's view model with settings of its own (saved: as a settings file had them) and English texts; the capture's
    // stores emptied before and after.
    private sealed class MapFrame : IDisposable
    {
        private readonly string _folder = Path.Combine(Path.GetTempPath(), $"aion2flow-map-{Guid.NewGuid():N}");
        private readonly LanguageService _language = new();
        private readonly LocalizationService _localization;
        private readonly UiScaleService _uiScale;
        private readonly PlayerNameDisplayService _names;
        private readonly GameResourceService _resources;
        private readonly ProcessForegroundWatcher _watcher = new();
        private int _corpse = 30_000;

        public MapFrame(Action<AppSettings>? saved = null)
        {
            Clear();
            _language.SetLanguage(LanguageService.English);
            _localization = new LocalizationService(_language);
            SettingsService = new SettingsService(Path.Combine(_folder, "settings.json"));
            if (saved is not null)
                SettingsService.Update(saved);
            _uiScale = new UiScaleService(SettingsService);
            _names = new PlayerNameDisplayService(SettingsService, _localization);
            _resources = new GameResourceService(_language);
            Settings = new SettingsFlyoutViewModel(_localization, _language, SettingsService, _names, _uiScale,
                new AppUpdateService(), _watcher, new GlobalHotkeyService()) { MapEnabled = true };
            Capture = new WinDivertCaptureService(new ProcessPortDiscoveryService());
            ViewModel = new MapViewModel(Capture, Settings, _names, _resources);
        }

        public SettingsService SettingsService { get; }

        public SettingsFlyoutViewModel Settings { get; }

        public WinDivertCaptureService Capture { get; }

        public MapViewModel ViewModel { get; }

        // A point for the pet from a corpse of that creature, which it learns so.
        public void Point(int pet, int code, long at) => Feed(pet, code, ++_corpse, at);

        public void Dispose()
        {
            Clear();
            _uiScale.Dispose();
            _names.Dispose();
            _resources.Dispose();
            _watcher.Dispose();
            _localization.Dispose();
            if (Directory.Exists(_folder))
                Directory.Delete(_folder, recursive: true);
        }

        private static void Clear()
        {
            PetProgress.Clear();
            NpcSight.Clear();
            HiddenCubes.Clear();
        }
    }
}
