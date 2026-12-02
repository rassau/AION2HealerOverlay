using System.Numerics;
using Avalonia;
using Cloris.Aion2Flow.Capture;
using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.Controls;
using Cloris.Aion2Flow.Resources.Catalog;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Hotkeys;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.Tests.Support;
using Cloris.Aion2Flow.ViewModels;

using static Cloris.Aion2Flow.Tests.Capture.PetProgressTests;

namespace Cloris.Aion2Flow.Tests.Services;

// The map frame's marks (MapViewModel), updated as each animation frame does (UpdateMarks) from your position and what the
// capture keeps (PetProgress, NpcSight, HiddenCubes); where MapView draws them; and the frame in the scenes. Pet ids and
// creature codes as in the pet-farm recordings of 1 Dec 2026, the monsters' and the friendly NPC's codes the game data's.
// It opens no window, so it runs with the windowless tests.
[Collection(CaptureStoresCollection.Name)]
public sealed class MapViewModelTests
{
    private const int Kalgolem = 2_400_471, Crasaur = 2_400_809, Slink = 2_400_819, Cube = 1_301_199;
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

    private static MapMark[] Sorted(MapViewModel map) => [.. map.Marks.OrderBy(static mark => mark.East).ThenBy(static mark => mark.South)];

    // The frame's view model with settings of its own and English texts; the capture's stores emptied before and after.
    private sealed class MapFrame : IDisposable
    {
        private readonly string _folder = Path.Combine(Path.GetTempPath(), $"aion2flow-map-{Guid.NewGuid():N}");
        private readonly LanguageService _language = new();
        private readonly LocalizationService _localization;
        private readonly UiScaleService _uiScale;
        private readonly ProcessForegroundWatcher _watcher = new();
        private int _corpse = 30_000;

        public MapFrame()
        {
            Clear();
            _language.SetLanguage(LanguageService.English);
            _localization = new LocalizationService(_language);
            SettingsService = new SettingsService(Path.Combine(_folder, "settings.json"));
            _uiScale = new UiScaleService(SettingsService);
            Settings = new SettingsFlyoutViewModel(_localization, _language, SettingsService, new PlayerNameDisplayService(SettingsService, _localization), _uiScale,
                new AppUpdateService(), _watcher, new GlobalHotkeyService()) { MapEnabled = true };
            ViewModel = new MapViewModel(new WinDivertCaptureService(new ProcessPortDiscoveryService()), Settings);
        }

        public SettingsService SettingsService { get; }

        public SettingsFlyoutViewModel Settings { get; }

        public MapViewModel ViewModel { get; }

        // A point for the pet from a corpse of that creature, which it learns so.
        public void Point(int pet, int code, long at) => Feed(pet, code, ++_corpse, at);

        public void Dispose()
        {
            Clear();
            _uiScale.Dispose();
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
