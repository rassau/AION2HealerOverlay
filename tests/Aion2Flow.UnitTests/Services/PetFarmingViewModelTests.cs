using System.Numerics;
using Cloris.Aion2Flow.Capture;
using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Audio;
using Cloris.Aion2Flow.Services.Hotkeys;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.Tests.Support;
using Cloris.Aion2Flow.ViewModels;

using static Cloris.Aion2Flow.Tests.Capture.PetProgressTests;

namespace Cloris.Aion2Flow.Tests.Services;

// The pet farming frame's lines (PetFarmingViewModel), updated as each animation frame does (UpdatePets) from the pets'
// points and the NPCs in sight as the capture keeps them (PetProgress, NpcSight; see their tests). Pet ids and creature
// codes as in the pet-farm recordings of 1 Dec 2026, the counts made up. It opens no window, so it runs with the
// windowless tests.
[Collection(CaptureStoresCollection.Name)]
public sealed class PetFarmingViewModelTests
{
    private const int Kalgolem = 2_400_471, Crasaur = 2_400_809, Slink = 2_400_819, Flyer = 2_400_814;
    private static readonly Vector3 Me = new(50_000, 50_000, 1_000);

    // A line per pet with points in the last 5 minutes: the creature that gave its last point (its number until one is
    // known) and its count towards the next level, "max" at the last; this session's points while the counts aren't
    // known. Without pets, no line at all.
    [Fact]
    public void Each_Pet_Shows_Its_Creature_And_Its_Count()
    {
        using var frame = new PetFrame();
        frame.ViewModel.UpdatePets(Me, false, 0);
        Assert.Empty(frame.ViewModel.Pets);

        PetProgress.ReadList(ListFrame([(1022, 1), (1110, 2)], [(1022, 13), (1040, 2), (1110, 74)]));
        frame.Point(1040, Crasaur, 1_000);
        Looted(1022, 1, 2_000);
        frame.Point(1110, Slink, 3_000);
        frame.ViewModel.UpdatePets(Me, false, 4_000);

        Assert.Equal([$"{frame.Name(Crasaur)} 3/5", "Pet 1022 14/25", $"{frame.Name(Slink)} max"], frame.Lines());

        PetProgress.Clear();
        Looted(1049, 2, 5_000);
        frame.ViewModel.UpdatePets(Me, false, 5_000);
        Assert.Equal(["Pet 1049 +2"], frame.Lines());
    }

    // In the order they came in: a pet keeps its place while its points come; one without points for 5 minutes leaves the
    // frame and comes back at the bottom with its next point.
    [Fact]
    public void Pets_Keep_Their_Order_Until_Five_Minutes_After_Their_Last_Point()
    {
        using var frame = new PetFrame();
        Looted(1022, 1, 1_000);
        Looted(1110, 1, 2_000);
        Looted(1040, 1, 100_000);
        Looted(1022, 1, 250_000);

        frame.ViewModel.UpdatePets(null, false, 302_000);
        Assert.Equal([1022, 1110, 1040], frame.Ids());
        frame.ViewModel.UpdatePets(null, false, 302_001);
        Assert.Equal([1022, 1040], frame.Ids());

        Looted(1110, 1, 303_000);
        frame.ViewModel.UpdatePets(null, false, 303_001);
        Assert.Equal([1022, 1040, 1110], frame.Ids());

        frame.ViewModel.UpdatePets(null, false, 553_001);
        Assert.Equal([1110], frame.Ids());
    }

    // As long as set (here 2 minutes, from the settings file; 5 at first): a pet keeps its place while its points come
    // within 2 minutes of each other, leaves the frame 2 minutes after its last one, and comes back at the bottom with its
    // next. The setting is saved once its slider is let go, kept through the frames' own saves, 1-60 only, and 5 in a
    // settings file from before it.
    [Fact]
    public void Pets_Stay_Listed_As_Long_As_Set()
    {
        using var frame = new PetFrame(static saved => saved.PetFarmingListedMinutes = 2);
        Assert.Equal(2, frame.Settings.PetFarmingListedMinutes);
        Looted(1022, 1, 1_000);
        Looted(1110, 1, 2_000);
        Looted(1022, 1, 121_000);

        frame.ViewModel.UpdatePets(null, false, 122_000);
        Assert.Equal([1022, 1110], frame.Ids());
        frame.ViewModel.UpdatePets(null, false, 122_001);
        Assert.Equal([1022], frame.Ids());

        Looted(1110, 1, 123_000);
        Looted(1022, 1, 241_001);
        frame.ViewModel.UpdatePets(null, false, 241_001);
        Assert.Equal([1110, 1022], frame.Ids());

        frame.Settings.PetFarmingListedMinutes = 3;
        frame.Settings.SaveOverlayOpacity();
        new SettingsService(frame.SettingsPath).Update(static s => s.PetFarmingPosition = new System.Drawing.Point(1, 2));
        Assert.Equal(3, new SettingsService(frame.SettingsPath).Current.PetFarmingListedMinutes);
        Assert.Equal((1, 60), (new AppSettings { PetFarmingListedMinutes = 0 }.PetFarmingListedMinutes, new AppSettings { PetFarmingListedMinutes = 61 }.PetFarmingListedMinutes));
        var before = Path.Combine(Path.GetDirectoryName(frame.SettingsPath)!, "before.json");
        File.WriteAllText(before, """{ "PetFarmingTrackedPets": 4 }""");
        var old = new SettingsService(before).Current;
        Assert.Equal((4, 5), (old.PetFarmingTrackedPets, old.PetFarmingListedMinutes));
    }

    // At most as many pets as set stay, those whose points came last, in their order; one left out comes back with its next
    // point, in its place.
    [Fact]
    public void Only_The_Pets_Whose_Points_Came_Last_Stay()
    {
        using var frame = new PetFrame();
        Looted(1022, 1, 1_000);
        Looted(1110, 1, 2_000);
        Looted(1040, 1, 3_000);
        frame.Settings.PetFarmingTrackedPets = 2;

        frame.ViewModel.UpdatePets(null, false, 4_000);
        Assert.Equal([1110, 1040], frame.Ids());

        Looted(1022, 1, 5_000);
        frame.ViewModel.UpdatePets(null, false, 5_001);
        Assert.Equal([1022, 1040], frame.Ids());
    }

    // The distance (in gold) and the arrow go to the nearest living creature in sight of any of the pet's: not its dead,
    // nor other creatures. None for a pet at max, one whose creature isn't known, or without your own position; a few
    // seconds old, it's a guess (faded). Heading north, a creature east of you is to your right.
    [Fact]
    public void The_Arrow_Points_To_The_Nearest_Creature_Of_The_Pet()
    {
        using var frame = new PetFrame();
        PetProgress.ReadList(ListFrame([(1110, 2)], [(1110, 74)]));
        frame.Point(1022, Crasaur, 1_000);
        frame.Point(1022, Slink, 2_000);
        frame.Point(1110, Kalgolem, 3_000);
        Looted(1049, 1, 4_000);
        NpcSight.Saw(40_001, Crasaur, Me + new Vector3(3_000, 0, 0), 4_000, dead: false);
        NpcSight.Saw(40_002, Slink, Me + new Vector3(0, 2_000, 0), 4_000, dead: false);
        NpcSight.Saw(40_003, Slink, Me + new Vector3(500, 0, 0), 4_000, dead: true);
        NpcSight.Saw(40_004, Kalgolem, Me + new Vector3(300, 0, 0), 4_000, dead: false);
        NpcSight.Saw(40_005, Flyer, Me + new Vector3(100, 0, 0), 4_000, dead: false);

        frame.ViewModel.UpdatePets(Me, false, 5_000);
        var (crasaurs, maxed, unknown) = (frame.Row(1022), frame.Row(1110), frame.Row(1049));
        Assert.Equal((true, "20 m", false), (crasaurs.HasArrow, crasaurs.DistanceText, crasaurs.IsPlacementGuessed));
        Assert.Same(HiddenCubesViewModel.CubeBrush, crasaurs.DistanceBrush);
        Assert.False(maxed.HasArrow);
        Assert.False(unknown.HasArrow);

        NpcSight.Left(40_002);
        frame.ViewModel.TrackHeading(new PlayerPositions.Fix(Me + new Vector3(0, 400, 0), 4_000));
        frame.ViewModel.TrackHeading(new PlayerPositions.Fix(Me, 5_000));
        frame.ViewModel.UpdatePets(Me, true, 5_100);
        Assert.Equal((true, "30 m", true), (crasaurs.HasArrow, crasaurs.DistanceText, crasaurs.IsPlacementGuessed));
        Assert.Equal(90, crasaurs.ArrowYaw, 3);

        frame.ViewModel.UpdatePets(null, false, 5_200);
        Assert.False(crasaurs.HasArrow);
    }

    // The sound (off at first) plays when a creature of a listed pet (not at max) comes into sight while none was: not at the
    // frame's first update, not while another stays in sight, nor for one already in sight when its pet joins the frame or
    // learns it, not with the sound off.
    [Fact]
    public void The_Sound_Plays_When_A_Creature_Comes_Into_Sight_While_None_Was()
    {
        using var frame = new PetFrame();
        var viewModel = frame.ViewModel;
        Assert.False(frame.Settings.PetFarmingSoundEnabled);
        frame.Settings.PetFarmingSoundEnabled = true;
        PetProgress.ReadList(ListFrame([(1110, 2)], [(1110, 74)]));
        frame.Point(1022, Crasaur, 1_000);
        frame.Point(1110, Kalgolem, 2_000);
        NpcSight.Saw(40_001, Crasaur, Me, 2_000, dead: false);

        Assert.False(viewModel.UpdatePets(Me, false, 3_000));
        NpcSight.Left(40_001);
        Assert.False(viewModel.UpdatePets(Me, false, 3_100));
        NpcSight.Saw(40_004, Kalgolem, Me, 3_150, dead: false);
        Assert.False(viewModel.UpdatePets(Me, false, 3_200));
        NpcSight.Saw(40_002, Crasaur, Me, 3_250, dead: false);
        Assert.True(viewModel.UpdatePets(Me, false, 3_300));
        NpcSight.Saw(40_003, Crasaur, Me, 3_350, dead: false);
        Assert.False(viewModel.UpdatePets(Me, false, 3_400));

        NpcSight.Died(40_002);
        NpcSight.Died(40_003);
        Assert.False(viewModel.UpdatePets(Me, false, 3_500));
        NpcSight.Saw(40_006, Slink, Me, 3_500, dead: false);
        frame.Point(1040, Slink, 3_510);
        Assert.False(viewModel.UpdatePets(Me, false, 3_570));
        NpcSight.Died(40_006);
        Assert.False(viewModel.UpdatePets(Me, false, 3_580));
        frame.Settings.PetFarmingSoundEnabled = false;
        NpcSight.Saw(40_005, Crasaur, Me, 3_550, dead: false);
        Assert.False(viewModel.UpdatePets(Me, false, 3_600));
    }

    // "Add from file…" in the frame's list makes the new sound the frame's, not the boss alert's (the pling is the frame's at
    // first). The sixth sound takes the oldest's place, and the frame left with that one plays the chime again, kept as the
    // chime (written as null, which left out would read back as the pling).
    [Fact]
    public void A_Sound_Added_For_The_Frame_Is_The_Frames()
    {
        using var frame = new PetFrame();
        var settings = frame.Settings;
        Assert.Equal(AlertSounds.PlingName, settings.PetFarmingSound);
        var clip = new AudioClip([1, 2, 3], 8_000);

        Assert.Equal("Gong", settings.AddAlertSound(clip, "Gong", sound => settings.PetFarmingSound = sound));
        settings.AddAlertSound(clip, "Bell");
        Assert.Equal(("Gong", "Bell"), (settings.PetFarmingSound, settings.GroupFrameAlertSound));

        for (var i = 0; i < 4; i++)
            settings.AddAlertSound(clip, "Horn", static _ => { });
        Assert.Equal(["Horn 4", "Horn 3", "Horn 2", "Horn", "Bell"], settings.GroupFrameAlertSounds);
        Assert.Equal(((string?)null, "Bell"), (settings.PetFarmingSound, settings.GroupFrameAlertSound));
        Assert.Null(new SettingsService(frame.SettingsPath).Current.PetFarmingSound);
    }

    // The frame's view model with settings of its own (saved: what the settings file has before it starts), English texts
    // and the game data; the capture's stores and the speakers kept quiet while it runs.
    private sealed class PetFrame : IDisposable
    {
        private readonly string _folder = Path.Combine(Path.GetTempPath(), $"aion2flow-pets-{Guid.NewGuid():N}");
        private readonly LanguageService _language = new();
        private readonly LocalizationService _localization;
        private readonly UiScaleService _uiScale;
        private readonly ProcessForegroundWatcher _watcher = new();
        private int _corpse = 30_000;

        public PetFrame(Action<AppSettings>? saved = null)
        {
            PetProgress.Clear();
            NpcSight.Clear();
            AlertSoundPlayer.Muted = true;
            _language.SetLanguage(LanguageService.English);
            _localization = new LocalizationService(_language);
            var settingsService = new SettingsService(SettingsPath);
            if (saved is not null)
                settingsService.Update(saved);
            _uiScale = new UiScaleService(settingsService);
            Settings = new SettingsFlyoutViewModel(_localization, _language, settingsService, new PlayerNameDisplayService(settingsService, _localization), _uiScale,
                new AppUpdateService(), _watcher, new GlobalHotkeyService()) { PetFarmingEnabled = true };
            Resources = new GameResourceService(_language);
            ViewModel = new PetFarmingViewModel(new WinDivertCaptureService(new ProcessPortDiscoveryService()), _localization, Settings, Resources);
        }

        public string SettingsPath => Path.Combine(_folder, "settings.json");

        public SettingsFlyoutViewModel Settings { get; }

        public GameResourceService Resources { get; }

        public PetFarmingViewModel ViewModel { get; }

        // A point for the pet from a corpse of that creature, which it learns so.
        public void Point(int pet, int code, long at) => Feed(pet, code, ++_corpse, at);

        public string Name(int code) => Resources.ResolveNpcName(code);

        public string[] Lines() => [.. ViewModel.Pets.Select(static row => $"{row.Name} {row.HpText}")];

        public int[] Ids() => [.. ViewModel.Pets.Select(static row => row.EntityId)];

        public GroupFrameMemberRow Row(int pet) => ViewModel.Pets.Single(row => row.EntityId == pet);

        public void Dispose()
        {
            PetProgress.Clear();
            // The listing time is the process's, like the capture's stores: back to its first 5 minutes.
            PetProgress.ListedMinutes = 5;
            NpcSight.Clear();
            AlertSoundPlayer.Muted = false;
            Resources.Dispose();
            _uiScale.Dispose();
            _watcher.Dispose();
            _localization.Dispose();
            if (Directory.Exists(_folder))
                Directory.Delete(_folder, recursive: true);
        }
    }
}
