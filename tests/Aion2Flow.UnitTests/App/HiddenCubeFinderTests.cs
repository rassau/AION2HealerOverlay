using System.Numerics;
using Avalonia;
using Avalonia.Media;
using Cloris.Aion2Flow.Capture;
using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.Controls;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Audio;
using Cloris.Aion2Flow.Services.Hotkeys;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.Tests.Capture;
using Cloris.Aion2Flow.ViewModels;

namespace Cloris.Aion2Flow.Tests.App;

[Collection(AvaloniaTestCollection.Name)]
public sealed class HiddenCubeFinderTests
{
    // The cube from the 11 Nov 2026 recording: announced (0x3436) about 172 m away, opened, then its state (0x3536) went to
    // 04 03 00 and 0x058D took it away.
    private static readonly byte[] Spawn = TransportTestData.BuildFrame(0x34, 0x36, Convert.FromHexString(
        "fa ff 01 04 00 cf da 13 00 6c 0f a5 47 74 36 39 48 00 6c 51 46 00 00 00 00 00 50 20 43 01 01 01 7b 44 29 cc a1 01 00 00 00 00 00 00 00 00 00 00 30 9f 28 93 07 00 00".Replace(" ", "")));
    private static readonly byte[] GoneState = TransportTestData.BuildFrame(0x35, 0x36, [0xfa, 0xff, 0x01, 0x04, 0x03, 0x00]);
    private static readonly byte[] Removed = TransportTestData.BuildFrame(0x05, 0x8d, [0xfa, 0xff, 0x01]);

    [Fact]
    public void A_Cube_Is_Known_From_Its_Spawn_Until_It_Is_Used_Up()
    {
        Assert.True(PacketObjectHandler.TryReadSpawn(Spawn, out var entityId, out var code, out var position));
        Assert.Equal((32_762, 1_301_199), (entityId, code));
        Assert.Equal(new Vector3(84_510.84375f, 189_657.8125f, 13_403f), position);

        var cubes = new List<HiddenCubes.Cube>();
        HiddenCubes.Saw(entityId, code, position, 1_000);
        HiddenCubes.Saw(900_009, 1_234_567, position, 1_000);
        HiddenCubes.CopyTo(cubes);
        Assert.Contains(cubes, static cube => cube.EntityId == 32_762);
        Assert.DoesNotContain(cubes, static cube => cube.EntityId == 900_009);

        Assert.True(PacketObjectHandler.TryReadState(GoneState, out var stateId, out var state));
        Assert.Equal((32_762, (byte)4), (stateId, state));
        Assert.True(PacketObjectHandler.TryReadRemoved(Removed, out var removedId));
        Assert.Equal(32_762, removedId);
        Assert.False(PacketObjectHandler.TryReadRemoved(GoneState, out _));

        HiddenCubes.Remove(removedId);
        HiddenCubes.CopyTo(cubes);
        Assert.DoesNotContain(cubes, static cube => cube.EntityId == 32_762);
    }

    // Nearest first, with the distance; past 250 m a cube is dropped; without your own position just the lines; off, none.
    [Fact]
    public void Cube_Lines_Show_The_Nearest_First()
    {
        AvaloniaTestHost.Run(() =>
        {
            var (localization, _) = ViewTestServices.Get();
            var (viewModel, settings, uiScale) = CreateViewModel(localization);
            using var _ = uiScale;
            var me = new Vector3(50_000, 50_000, 1_000);
            HiddenCubes.Clear();
            try
            {
                HiddenCubes.Saw(900_001, 1_301_199, me + new Vector3(0, 17_200, 0), 1_000);
                HiddenCubes.Saw(900_002, 1_301_199, me + new Vector3(5_000, 0, 0), 1_000);
                HiddenCubes.Saw(900_003, 1_301_199, me + new Vector3(0, -30_000, 0), 1_000);

                viewModel.UpdateCubes(me, false, 2_000);
                Assert.Equal([900_002, 900_001], viewModel.Cubes.Select(static row => row.EntityId));
                Assert.Equal(["50 m", "172 m"], viewModel.Cubes.Select(static row => row.DistanceText));
                Assert.All(viewModel.Cubes, row => Assert.Equal(localization["GroupFrame_HiddenCube"], row.Name));
                Assert.All(viewModel.Cubes, static row => Assert.False(row.IsOutOfRange));

                // Out of your range a line is faded (it may be taken unseen then) until the server announces the cube again.
                HiddenCubes.LeftRange(900_001, 1_500);
                viewModel.UpdateCubes(me, false, 2_000);
                Assert.Equal([false, true], viewModel.Cubes.Select(static row => row.IsOutOfRange));
                HiddenCubes.Saw(900_001, 1_301_199, me + new Vector3(0, 17_200, 0), 1_800);
                viewModel.UpdateCubes(me, false, 2_000);
                Assert.All(viewModel.Cubes, static row => Assert.False(row.IsOutOfRange));

                viewModel.UpdateCubes(null, false, 2_000);
                Assert.Equal(3, viewModel.Cubes.Count);
                Assert.All(viewModel.Cubes, static row => Assert.False(row.HasArrow));

                // Without your position a cube in range stays, however long ago it was announced (the server doesn't
                // announce it again while it stays); one out of your range shows faded and goes 10 minutes after it left.
                HiddenCubes.LeftRange(900_003, 3_000);
                viewModel.UpdateCubes(null, false, 603_000);
                Assert.Equal(3, viewModel.Cubes.Count);
                Assert.True(viewModel.Cubes.Single(static row => row.EntityId == 900_003).IsOutOfRange);
                viewModel.UpdateCubes(null, false, 603_001);
                Assert.Equal([900_001, 900_002], viewModel.Cubes.Select(static row => row.EntityId).Order());

                settings.HiddenCubesEnabled = false;
                viewModel.UpdateCubes(me, false, 2_000);
                Assert.Empty(viewModel.Cubes);
            }
            finally
            {
                HiddenCubes.Clear();
            }
        });
    }

    // Pins the direction arrows' setting (build 138): hidden, and with Auto before a Cleric's or a Chanter's class is known,
    // the cube lines show no arrow and no distance and still go nearest first; for a Cleric both are back.
    [Fact]
    public void Hidden_Direction_Arrows_Leave_The_Cube_Lines_Without_Arrow_Or_Distance()
    {
        AvaloniaTestHost.Run(() =>
        {
            var (localization, _) = ViewTestServices.Get();
            var (viewModel, settings, uiScale) = CreateViewModel(localization);
            using var _ = uiScale;
            var me = new Vector3(50_000, 50_000, 1_000);
            HiddenCubes.Clear();
            try
            {
                HiddenCubes.Saw(900_001, 1_301_199, me + new Vector3(0, 17_200, 0), 1_000);
                HiddenCubes.Saw(900_002, 1_301_199, me + new Vector3(5_000, 0, 0), 1_000);

                settings.DirectionArrows = AggroColumnMode.Auto;
                viewModel.UpdateCubes(me, false, 2_000);
                Assert.Equal([900_002, 900_001], viewModel.Cubes.Select(static row => row.EntityId));
                Assert.All(viewModel.Cubes, static row => Assert.False(row.HasArrow));

                settings.LocalPlayerClass = Cloris.Aion2Flow.SceneRuntime.Model.CharacterClass.Cleric;
                viewModel.UpdateCubes(me, false, 2_000);
                Assert.All(viewModel.Cubes, static row => Assert.True(row.HasArrow));
                Assert.Equal(["50 m", "172 m"], viewModel.Cubes.Select(static row => row.DistanceText));

                settings.DirectionArrows = AggroColumnMode.Hide;
                viewModel.UpdateCubes(me, false, 2_000);
                Assert.All(viewModel.Cubes, static row => Assert.False(row.HasArrow));
            }
            finally
            {
                HiddenCubes.Clear();
            }
        });
    }

    // A cube's line follows a language switch on the next frame, staying the same line (its arrow keeps its state).
    [Fact]
    public void Cube_Lines_Follow_The_Language()
    {
        AvaloniaTestHost.Run(() =>
        {
            var language = new LanguageService();
            language.SetLanguage(LanguageService.English);
            using var localization = new LocalizationService(language);
            var (viewModel, _, uiScale) = CreateViewModel(localization);
            using var _ = uiScale;
            HiddenCubes.Clear();
            try
            {
                HiddenCubes.Saw(900_001, 1_301_199, new Vector3(50_000, 50_000, 1_000), 1_000);
                viewModel.UpdateCubes(null, false, 2_000);
                var row = Assert.Single(viewModel.Cubes);
                Assert.Equal("Hidden Cube", row.Name);

                language.SetLanguage(LanguageService.German);
                viewModel.UpdateCubes(null, false, 2_000);

                Assert.Same(row, Assert.Single(viewModel.Cubes));
                Assert.Equal(localization["GroupFrame_HiddenCube"], row.Name);
                Assert.NotEqual("Hidden Cube", row.Name);
            }
            finally
            {
                HiddenCubes.Clear();
                language.SetLanguage(LanguageService.English);
            }
        });
    }

    // A Large Hidden Cube's line (2 Dec 2026, 5 keys to open) says so, nearest first among the others, in the language
    // shown.
    [Fact]
    public void A_Large_Cubes_Line_Says_So()
    {
        AvaloniaTestHost.Run(() =>
        {
            var language = new LanguageService();
            language.SetLanguage(LanguageService.English);
            using var localization = new LocalizationService(language);
            var (viewModel, _, uiScale) = CreateViewModel(localization);
            using var _ = uiScale;
            var me = new Vector3(50_000, 50_000, 1_000);
            HiddenCubes.Clear();
            try
            {
                HiddenCubes.Saw(900_001, 1_301_199, me + new Vector3(0, 17_200, 0), 1_000);
                HiddenCubes.Saw(900_002, 1_301_466, me + new Vector3(5_000, 0, 0), 1_000);
                HiddenCubes.Saw(900_003, 1_301_199, me + new Vector3(0, -3_000, 0), 1_000);
                viewModel.UpdateCubes(me, false, 2_000);
                Assert.Equal([(900_003, "Hidden Cube"), (900_002, "Large Hidden Cube"), (900_001, "Hidden Cube")],
                    viewModel.Cubes.Select(static row => (row.EntityId, row.Name)));

                language.SetLanguage(LanguageService.German);
                viewModel.UpdateCubes(me, false, 2_000);
                Assert.Equal(localization["GroupFrame_LargeHiddenCube"], viewModel.Cubes[1].Name);
                Assert.NotEqual("Large Hidden Cube", viewModel.Cubes[1].Name);
                Assert.Equal(localization["GroupFrame_HiddenCube"], viewModel.Cubes[0].Name);
            }
            finally
            {
                HiddenCubes.Clear();
                language.SetLanguage(LanguageService.English);
            }
        });
    }

    // A cube new to the session plays its sound once with that on, a new Large Hidden Cube its own: one sound a frame, the
    // large cube's when a new one is large and its sound is on, else the cube's, though not while the large cube's still
    // plays (it would stop it). Settings from before the cubes had sounds of their own play as before: the blip at the boss
    // alert's volume; a large cube the triple blip, on with the cube's, as loud.
    [Fact]
    public void A_New_Cube_Plays_Its_Sound_A_Large_One_Its_Own()
    {
        AvaloniaTestHost.Run(() =>
        {
            var (localization, _) = ViewTestServices.Get();
            var (viewModel, settings, uiScale) = CreateViewModel(localization, """{"HiddenCubesSound":true,"GroupFrameAlertVolumePercent":140}""");
            using var _ = uiScale;
            var me = new Vector3(50_000, 50_000, 1_000);
            var (id, now) = (900_000, 2_000L);
            HiddenCubes.Clear();
            AlertSoundPlayer.Muted = true;
            try
            {
                Assert.Equal((AlertSounds.BlipName, 140), New(1_301_199));
                Assert.Null(viewModel.UpdateCubes(me, false, now += 100));
                Assert.Equal((AlertSounds.BlipTripleName, 140), New(1_301_199, 1_301_466));
                // The triple blip plays 0.65 s: a cube new 0.1 s after it gets none, one 0.7 s after it the blip.
                Assert.Null(New(1_301_199));
                now += 500;
                Assert.Equal((AlertSounds.BlipName, 140), New(1_301_199));

                (settings.HiddenCubesSoundName, settings.HiddenCubesVolumePercent) = (AlertSounds.KnockName, 60);
                (settings.HiddenCubesLargeSoundName, settings.HiddenCubesLargeVolumePercent) = (null, 180);
                Assert.Equal(((string?)null, 180), New(1_301_466));
                // After the chime (0.75 s).
                now += 1_000;
                Assert.Equal((AlertSounds.KnockName, 60), New(1_301_199));

                // The large cube's sound off: none for it, the cube's for a cube new with it.
                settings.HiddenCubesLargeSound = false;
                Assert.Null(New(1_301_466));
                Assert.Equal((AlertSounds.KnockName, 60), New(1_301_466, 1_301_199));
                settings.HiddenCubesSound = false;
                Assert.Null(New(1_301_199));
            }
            finally
            {
                AlertSoundPlayer.Muted = false;
                HiddenCubes.Clear();
            }

            // New cubes of these kinds 10 m apart, then what the next frame plays.
            (string?, int)? New(params int[] codes)
            {
                foreach (var code in codes)
                    HiddenCubes.Saw(++id, code, me + new Vector3((id - 900_000) * 1_000, 0, 0), now);
                return viewModel.UpdateCubes(me, false, now += 100);
            }
        });
    }

    // The arrow is turned to the way you head: none until you've gone 3 m, then where the cube is from there, tipped up as
    // steeply as the cube lies above you; a jump no one can run (a teleport) forgets the way again.
    [Fact]
    public void Cube_Arrows_Point_From_The_Way_You_Head()
    {
        AvaloniaTestHost.Run(() =>
        {
            var (localization, _) = ViewTestServices.Get();
            var (viewModel, _, uiScale) = CreateViewModel(localization);
            using var _ = uiScale;
            var start = new Vector3(50_000, 50_000, 1_000);
            var north = start - new Vector3(0, 400, 0);
            var east = north + new Vector3(1_000, 0, 0);
            HiddenCubes.Clear();
            try
            {
                HiddenCubes.Saw(900_001, 1_301_199, north + new Vector3(5_000, 0, 0), 1_000);
                HiddenCubes.Saw(900_002, 1_301_199, north + new Vector3(0, 8_000, 4_000), 1_000);

                viewModel.TrackHeading(new PlayerPositions.Fix(start, 1_000));
                viewModel.TrackHeading(new PlayerPositions.Fix(start - new Vector3(0, 200, 0), 2_000));
                viewModel.UpdateCubes(start, false, 2_000);
                Assert.All(viewModel.Cubes, static row => Assert.True(double.IsNaN(row.ArrowYaw)));

                // Heading north: the cube east of you is to your right, the other behind you and up.
                viewModel.TrackHeading(new PlayerPositions.Fix(north, 3_000));
                viewModel.UpdateCubes(north, false, 3_000);
                Assert.Equal([90d, 180d], viewModel.Cubes.Select(static row => Math.Round(row.ArrowYaw)));
                Assert.Equal([0d, 26.6], viewModel.Cubes.Select(static row => Math.Round(row.ArrowPitch, 1)));

                // Heading east: that cube is straight ahead.
                viewModel.TrackHeading(new PlayerPositions.Fix(east, 4_000));
                viewModel.UpdateCubes(east, false, 4_000);
                Assert.Equal(0, viewModel.Cubes[0].ArrowYaw, 3);

                viewModel.TrackHeading(new PlayerPositions.Fix(east + new Vector3(100_000, 0, 0), 5_000));
                viewModel.UpdateCubes(east, false, 5_000);
                Assert.All(viewModel.Cubes, static row => Assert.True(double.IsNaN(row.ArrowYaw)));
            }
            finally
            {
                HiddenCubes.Clear();
            }
        });
    }

    // Seen from just behind and 20° above you (the user's choice, 18 Nov 2026): ahead points up the box, right to the
    // right, behind down; a tilt shows about as steep as it is, to the left as to the right, all the way (no cap at 30°
    // any more): someone straight above you, whichever way, makes it point straight up, straight below straight down.
    // Shaded, and always inside its box.
    [Fact]
    public void The_Cube_Arrow_Points_The_Way_It_Is_Turned()
    {
        var size = new Size(28, 24);
        Point Farthest(double yaw, double pitch, Func<Point, double> by) =>
            Arrow3D.Project(yaw, pitch, size, Colors.SteelBlue).SelectMany(static face => face.Points).MaxBy(by);
        // How steeply a point lies above (+) or below (-) the box's middle on the screen, in degrees.
        static double Slope(Point point) => Math.Atan2(12 - point.Y, Math.Abs(point.X - 14)) * 180 / Math.PI;

        Assert.Equal(14, Farthest(0, 0, static point => -point.Y).X, 1);
        Assert.Equal(12, Farthest(90, 0, static point => point.X).Y, 1);
        Assert.Equal(14, Farthest(180, 0, static point => point.Y).X, 1);
        // The tip, farthest out: 30° shows as about 28° (16° from 60° above), 80° as about 79° (capped at 30° before).
        Assert.InRange(Slope(Farthest(90, 30, static point => point.X)), 25, 30);
        Assert.InRange(Slope(Farthest(270, -30, static point => -point.X)), -30, -25);
        Assert.InRange(Slope(Farthest(90, 80, static point => -point.Y)), 75, 85);
        Assert.InRange(Slope(Farthest(270, -80, static point => point.Y)), -85, -75);
        for (var yaw = 0; yaw < 360; yaw += 15)
        {
            var (top, bottom) = (Farthest(yaw, 90, static point => -point.Y), Farthest(yaw, -90, static point => point.Y));
            Assert.True(Math.Abs(top.X - 14) < 0.05 && top.Y < 6, $"{yaw}° straight above: {top}");
            Assert.True(Math.Abs(bottom.X - 14) < 0.05 && bottom.Y > 18, $"{yaw}° straight below: {bottom}");
        }

        Assert.True(Arrow3D.Project(0, 0, size, Colors.SteelBlue).Select(static face => face.Color).Distinct().Count() > 1);
        Assert.Empty(Arrow3D.Project(double.NaN, 0, size, Colors.SteelBlue));
        for (var yaw = 0; yaw < 360; yaw += 15)
        {
            foreach (var pitch in new[] { -90, -30, 0, 30, 90 })
            {
                Assert.All(Arrow3D.Project(yaw, pitch, size, Colors.SteelBlue).SelectMany(static face => face.Points),
                    point => Assert.True(point.X is >= 0 and <= 28 && point.Y is >= 0 and <= 24, $"{yaw}/{pitch}: {point}"));
            }
        }
    }

    // json: the settings file as the overlay finds it at its start (one an older version saved).
    private static (HiddenCubesViewModel ViewModel, SettingsFlyoutViewModel Settings, UiScaleService UiScale) CreateViewModel(LocalizationService localization,
        string? json = null)
    {
        var path = Path.Combine(Path.GetTempPath(), $"aion2flow-cubes-{Guid.NewGuid():N}.json");
        if (json is not null)
            File.WriteAllText(path, json);
        var settingsService = new SettingsService(path);
        var language = new LanguageService();
        var uiScale = new UiScaleService(settingsService);
        var settings = new SettingsFlyoutViewModel(localization, language, settingsService, new PlayerNameDisplayService(settingsService, localization), uiScale,
            new AppUpdateService(), new ProcessForegroundWatcher(), new GlobalHotkeyService()) { HiddenCubesEnabled = true };
        return (new HiddenCubesViewModel(new WinDivertCaptureService(new ProcessPortDiscoveryService()), localization, settings), settings, uiScale);
    }
}
