using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Rendering.Composition;
using Avalonia.Threading;
using Cloris.Aion2Flow.Assets.Icons;
using Cloris.Aion2Flow.Capture;
using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.Controls;
using Cloris.Aion2Flow.Resources.Catalog;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.SceneRuntime.Projection;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Hotkeys;
using Cloris.Aion2Flow.Services.Overlay;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.Tests.Services;
using Cloris.Aion2Flow.ViewModels;
using Cloris.Aion2Flow.Views;

namespace Cloris.Aion2Flow.Tests.App;

// The map frame's window: without your position (no capture here) a line says why while the overlay has focus; the corner
// grip sizes its body (kept once let go, there again when it opens anew) and the eye folds it to its title line and back
// to that size; Calibrate turns its button gold, puts a white ring on each monster in sight that the minimap shows a dot
// for (not level-1 creatures; see MapViewModelTests) and shows the zoom and the stretch under the map, which move the marks
// as they move and are kept once let go; the marks look as Settings → Map sets them (MapViewTests draws them). Fit to
// minimap under them lays the frame over a minimap in a made-up read of the screen (MinimapFitTests.Scene) and keeps it;
// one test reads the real screen, only where its own windows are. Dungeons keep a zoom of their own. The NPC codes are
// the game data's.
[Collection(AvaloniaTestCollection.Name)]
public sealed class MapWindowTests
{
    private const int Monster = 2_400_350, Friendly = 2_950_194;
    private static readonly Vector3 Me = new(50_000, 50_000, 1_000);

    [Fact]
    public void The_Grip_Sizes_The_Body_And_The_Eye_Folds_It()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new MapServices();
            var window = services.Open();
            // No frame ticks from here on: only the unfold below brings the map up to date.
            services.StopFrames(window);
            try
            {
                Assert.Equal((350d, 233d), (window.MapBody.Width, window.MapBody.Height));
                Assert.Equal((false, false), (window.Grip.IsHitTestVisible, window.NoPositionHint.IsVisible));
                // The title line and the grip see-through while the game has focus, on the other frames' backdrop with the
                // overlay's; the map between them stays see-through either way.
                static Color? ColorOf(IBrush? brush) => (brush as ISolidColorBrush)?.Color;
                var backdrop = Color.Parse("#A80A0D0F");
                Assert.Equal((Colors.Transparent, Colors.Transparent), (ColorOf(window.TitleBar.Background), ColorOf(window.Grip.Background)));
                window.SetAppFocusPresentation(true);
                Dispatcher.UIThread.RunJobs();
                Assert.True(window.Grip.IsHitTestVisible);
                Assert.Equal((backdrop, backdrop, Colors.Transparent),
                    (ColorOf(window.TitleBar.Background), ColorOf(window.Grip.Background), ColorOf(window.FrameRoot.Background)));

                Assert.True(RotationExplorerWindowTests.Drag(window, window.Grip, new Avalonia.Vector(100, 50)).Handled);
                Assert.Equal((450d, 283d), (window.MapBody.Width, window.MapBody.Height));
                Assert.Equal((450, 283), (services.SettingsService.Current.MapWidth, services.SettingsService.Current.MapHeight));
                window.UpdateLayout();
                var open = window.Bounds.Size;
                Assert.True(open.Width >= 450 && open.Height >= 283, $"{open}");

                services.Settings.ToggleMinimized(SettingsFlyoutViewModel.MapKey);
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                Assert.False(window.MapBody.IsEffectivelyVisible);
                Assert.True(window.Bounds.Height < 100, $"{window.Bounds.Height} folded");
                // Folded, the title line keeps the width the grip gave the map.
                Assert.Equal(open.Width, window.Bounds.Width);
                // Unfolded, the map is brought up to date at once: no position here, so with the overlay's focus the line
                // says why.
                services.Settings.ToggleMinimized(SettingsFlyoutViewModel.MapKey);
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                Assert.Equal(open, window.Bounds.Size);
                Assert.True(window.NoPositionHint.IsEffectivelyVisible);

                window.Close();
                Dispatcher.UIThread.RunJobs();
                window = services.Open();
                Assert.Equal((450d, 283d), (window.MapBody.Width, window.MapBody.Height));
            }
            finally
            {
                window.Close();
                Dispatcher.UIThread.RunJobs();
            }
        });
    }

    [Fact]
    public void Calibrate_Rings_The_Monsters_And_Shows_The_Zoom()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new MapServices();
            CombatResourceRegistry.SetGameResources(ResourceCatalog.Load(ResourceLanguage.English));
            ClearCapture();
            var window = services.Open();
            // Without capture every frame empties the marks: none from here on.
            services.StopFrames(window);
            try
            {
                var map = window.DataContext;
                window.SetAppFocusPresentation(true);
                Dispatcher.UIThread.RunJobs();
                Assert.Equal((false, false), (window.CalibrateButton.Classes.Contains("active"), window.CalibrationRows.IsVisible));
                Assert.Equal(services.Localization["Map_CalibrateTip"], ToolTip.GetTip(window.CalibrateButton));

                window.CalibrateButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                Assert.Equal((true, true, true), (map.IsCalibrating, window.CalibrateButton.Classes.Contains("active"), window.CalibrationRows.IsEffectivelyVisible));
                Assert.Equal(("299 m", "100 %", "100 %"), (window.ZoomValue.Text, window.StretchXValue.Text, window.StretchYValue.Text));

                NpcSight.Saw(40_001, Monster, Me + new Vector3(1_000, 0, 0), 1_000, dead: false);
                NpcSight.Saw(40_002, Friendly, Me + new Vector3(-1_000, 0, 0), 1_000, dead: false);
                map.UpdateMarks(Me, false, 2_000);
                window.Draw();
                Assert.Equal([new MapMark(MapMarkKind.Monster, 10, 0)], window.View.Marks);
                Assert.Equal((new MapScale(299, 100, 100), false, true, new MapLook(22, 12, 12, MapRankPlacement.Below, 2, 2)), window.View.Drawn);
                // The marks' look as Settings → Map has it, as it's set.
                (services.Settings.MapCubeIconSize, services.Settings.MapArrowSize, services.Settings.MapRankPlacement, services.Settings.MapPetRingWidth,
                    services.Settings.MapRingWidth) = (20, 24, MapRankPlacement.OnTop, 6, 5);
                window.Draw();
                Assert.Equal(new MapLook(22, 20, 24, MapRankPlacement.OnTop, 6, 5), window.View.Drawn.Look);

                // The marks follow the zoom as the slider moves; it's kept once let go.
                window.ZoomSlider.Value = 450;
                window.Draw();
                Assert.Equal((450, 299), (window.View.Drawn.Scale.MetersAcross, services.SettingsService.Current.MapMetersAcross));
                window.ZoomSlider.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyUpEvent, Key = Key.Right });
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(("450 m", 450), (window.ZoomValue.Text, services.SettingsService.Current.MapMetersAcross));

                // So do the stretches, each on its own axis.
                window.StretchYSlider.Value = 90;
                window.Draw();
                Assert.Equal((new MapScale(450, 100, 90), 100), (window.View.Drawn.Scale, services.SettingsService.Current.MapStretchYPercent));
                window.StretchYSlider.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyUpEvent, Key = Key.Left });
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(("90 %", 90, 100), (window.StretchYValue.Text, services.SettingsService.Current.MapStretchYPercent, services.SettingsService.Current.MapStretchXPercent));
                window.StretchXSlider.Value = 110;
                window.Draw();
                Assert.Equal(new MapScale(450, 110, 90), window.View.Drawn.Scale);
                window.StretchXSlider.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyUpEvent, Key = Key.Right });
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(("110 %", 110, 90), (window.StretchXValue.Text, services.SettingsService.Current.MapStretchXPercent, services.SettingsService.Current.MapStretchYPercent));

                // Folded while calibrating, the rows go with the map (their wrapper; the binding alone would keep them).
                services.Settings.ToggleMinimized(SettingsFlyoutViewModel.MapKey);
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                Assert.False(window.CalibrationRows.IsEffectivelyVisible);
                Assert.True(window.Bounds.Height < 100, $"{window.Bounds.Height} folded");
                services.Settings.ToggleMinimized(SettingsFlyoutViewModel.MapKey);
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                Assert.True(window.CalibrationRows.IsEffectivelyVisible);

                window.CalibrateButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                Assert.Equal((false, false), (map.IsCalibrating, window.CalibrationRows.IsVisible));
            }
            finally
            {
                window.Close();
                Dispatcher.UIThread.RunJobs();
                ClearCapture();
            }
        });
    }

    // The zoom kept apart for dungeons (the user's report, 20 Dec 2026): on a dungeon's map (Cradle of Nihility's, 600121)
    // the marks at the dungeons' zoom, 200 m at first, the slider showing it and its row reading Dungeon zoom, nothing kept
    // by the switch; moved and let go there, kept as the dungeons' zoom only; a map not known yet (0) keeps it; in a town
    // (1110) the zoom there as it was, the row reading Zoom again, and moved and let go there, kept as that one only; back
    // in a dungeon the dungeons' zoom as kept.
    [Fact]
    public void Dungeons_Keep_A_Zoom_Of_Their_Own()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new MapServices();
            ClearCapture();
            var window = services.Open();
            services.StopFrames(window);
            try
            {
                var map = window.DataContext;
                window.CalibrateButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                window.Draw();
                Assert.Equal((false, "299 m", 299), (map.InDungeon, window.ZoomValue.Text, window.View.Drawn.Scale.MetersAcross));
                Assert.Equal((true, false), (window.ZoomLabel.IsVisible, window.DungeonZoomLabel.IsVisible));

                map.OnMap(600_121);
                window.Draw();
                Assert.Equal(("200 m", 200), (window.ZoomValue.Text, window.View.Drawn.Scale.MetersAcross));
                Assert.Equal((false, true, services.Localization["Map_DungeonZoom"]), (window.ZoomLabel.IsVisible, window.DungeonZoomLabel.IsVisible, window.DungeonZoomLabel.Text));
                Assert.Equal((299, 200), Kept());

                window.ZoomSlider.Value = 120;
                window.ZoomSlider.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyUpEvent, Key = Key.Left });
                Dispatcher.UIThread.RunJobs();
                window.Draw();
                Assert.Equal((120, (299, 120)), (window.View.Drawn.Scale.MetersAcross, Kept()));

                map.OnMap(0);
                window.Draw();
                Assert.Equal(("120 m", 120), (window.ZoomValue.Text, window.View.Drawn.Scale.MetersAcross));

                map.OnMap(1_110);
                window.Draw();
                Assert.Equal(("299 m", 299, true, false), (window.ZoomValue.Text, window.View.Drawn.Scale.MetersAcross, window.ZoomLabel.IsVisible, window.DungeonZoomLabel.IsVisible));
                Assert.Equal((299, 120), Kept());
                window.ZoomSlider.Value = 450;
                window.ZoomSlider.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyUpEvent, Key = Key.Right });
                Dispatcher.UIThread.RunJobs();
                Assert.Equal((450, 120), Kept());

                map.OnMap(600_121);
                window.Draw();
                Assert.Equal(("120 m", 120, (450, 120)), (window.ZoomValue.Text, window.View.Drawn.Scale.MetersAcross, Kept()));
            }
            finally
            {
                window.Close();
                Dispatcher.UIThread.RunJobs();
            }

            (int, int) Kept() => (services.SettingsService.Current.MapMetersAcross, services.SettingsService.Current.MapDungeonMetersAcross);
        });
    }

    // The name of the player under the cursor (the user's wish, 7 Dec 2026), looked up each frame from where the cursor is
    // (Hover): over Abcd's icon their name, off the map's body none; a name that comes while the cursor rests on the icon
    // shows at the next frame; once the player isn't drawn any more (not in the next read) the name goes. MapViewTests draws
    // it.
    [Fact]
    public void Hovering_A_Players_Icon_Names_Them()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new MapServices();
            ClearCapture();
            var window = services.Open();
            // Without capture every frame empties the marks: none from here on.
            services.StopFrames(window);
            try
            {
                var map = window.DataContext;
                PlayerPositions.Seen[] seen = [new(11, Me + new Vector3(1_000, 0, 0), 0)];
                SightPlayer[] players = [new(11, Known: true, "Abcd", CharacterClass.Ranger, IsEnemy: true)];
                map.UpdateMarks(Me, false, 2_000, seen, players);
                window.Draw();
                window.UpdateLayout();
                var icon = MapView.ToScreen(10, 0, window.View.Drawn.Scale, window.View.Bounds.Size);

                window.Hover(icon);
                Assert.Equal((11, "Abcd"), window.View.Hovered);
                window.Hover(new Point(-5, -5));
                Assert.Null(window.View.Hovered);
                window.Hover(icon);
                Assert.Equal((11, "Abcd"), window.View.Hovered);
                window.Hover(null);
                Assert.Null(window.View.Hovered);

                window.Hover(icon);
                map.UpdateMarks(Me, false, 2_000, seen, [new(11, Known: true, "Efgh", CharacterClass.Ranger, IsEnemy: true)]);
                window.Draw();
                window.Hover(icon);
                Assert.Equal((11, "Efgh"), window.View.Hovered);

                map.UpdateMarks(Me, false, 2_000, [], []);
                window.Draw();
                window.Hover(icon);
                Assert.Null(window.View.Hovered);
            }
            finally
            {
                window.Close();
                Dispatcher.UIThread.RunJobs();
                ClearCapture();
            }
        });
    }

    // Fit to minimap without your position: the screen read under the body and half its size round it; the body laid over
    // the minimap's map area (Snap, where Fit puts it), the zoom back to the minimap's default 299 m and the stretch to
    // 100 %, all kept, and a line says so; it wraps rather than widen the frame and goes with the next calibration. The
    // frame opens there again.
    [Fact]
    public void Fit_Lays_The_Frame_Over_The_Minimap()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new MapServices();
            ClearCapture();
            var window = services.Open();
            services.StopFrames(window);
            try
            {
                window.CalibrateButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                // A calibration by hand for Fit to undo.
                (window.ZoomSlider.Value, window.StretchXSlider.Value, window.StretchYSlider.Value) = (450, 110, 90);
                services.SettingsService.Update(static s => (s.MapMetersAcross, s.MapStretchXPercent, s.MapStretchYPercent) = (450, 110, 90));
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                var scaling = window.RenderScaling;
                var body = window.BodyOnScreen();
                // The minimap's map area 23 px right of the body and 17 px above it.
                var panel = body.Position + new PixelPoint(23, -17);
                var requested = new List<PixelRect>();
                MinimapFitResult? expected = null;
                window.GrabScreen = area =>
                {
                    requested.Add(area);
                    var grab = Minimap(area, panel);
                    expected = MinimapFit.Fit(grab, area, scaling, []);
                    return Task.FromResult<byte[]?>(grab);
                };

                ClickFit(window);
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();

                var screen = window.Screens.ScreenFromPoint(body.Center)!.Bounds;
                Assert.Equal([new PixelRect(body.X - body.Width / 2, body.Y - body.Height / 2, body.Width * 2, body.Height * 2).Intersect(screen)], requested);
                // Within a pixel of Snap on the true lines (Fit measures them).
                var (corner, width, height) = MinimapFit.Snap(new MinimapLines(panel.X, panel.Y, panel.X + 350, panel.Y + 233), scaling);
                Assert.True(expected is { } fit && Math.Abs(fit.Corner.X - corner.X) <= 1 && Math.Abs(fit.Corner.Y - corner.Y) <= 1 && Math.Abs(fit.Width - width) <= 1
                    && Math.Abs(fit.Height - height) <= 1 && fit is { Scale: { MetersAcross: 299, StretchXPercent: 100, StretchYPercent: 100 }, Dots: 0 },
                    $"{expected} against {corner}, {width} x {height}");
                var found = expected.Value;
                Assert.Equal((found.Width, found.Height, found.Width), ((int)window.MapBody.Width, (int)window.MapBody.Height, (int)window.TitleLine.MinWidth));
                Assert.Equal(found.Corner, window.BodyOnScreen().Position);
                Assert.Equal(("299 m", "100 %", "100 %"), (window.ZoomValue.Text, window.StretchXValue.Text, window.StretchYValue.Text));
                window.Draw();
                Assert.Equal(new MapScale(299, 100, 100), window.View.Drawn.Scale);
                var kept = services.SettingsService.Current;
                Assert.Equal((found.Width, found.Height, 299, 100, 100), (kept.MapWidth, kept.MapHeight, kept.MapMetersAcross, kept.MapStretchXPercent, kept.MapStretchYPercent));
                Assert.Equal((true, true, string.Format(CultureInfo.CurrentCulture, services.Localization["Map_FitDefault"], 299)),
                    (window.FitButton.IsEnabled, window.FitResult.IsVisible, window.FitResult.Text));

                // The line wraps: the frame is no wider with it.
                var wide = window.Bounds.Width;
                window.FitResult.IsVisible = false;
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                Assert.Equal(wide, window.Bounds.Width);
                window.FitResult.IsVisible = true;

                // Calibrate off and on again: the line is gone.
                window.CalibrateButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                window.CalibrateButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                Assert.Equal((true, false), (window.DataContext.IsCalibrating, window.FitResult.IsVisible));

                window.Close();
                Dispatcher.UIThread.RunJobs();
                window = services.Open();
                services.StopFrames(window);
                window.UpdateLayout();
                Assert.Equal((found.Width, found.Height), ((int)window.MapBody.Width, (int)window.MapBody.Height));
                Assert.Equal(found.Corner, window.BodyOnScreen().Position);
                Assert.Equal(("299 m", "100 %", "100 %"), (window.ZoomValue.Text, window.StretchXValue.Text, window.StretchYValue.Text));
            }
            finally
            {
                window.Close();
                Dispatcher.UIThread.RunJobs();
            }
        });
    }

    // With your position and monsters around, the minimap zoomed in to 150 m across: the zoom measured on their dots (2 of
    // them hidden, a stray dot without a monster), on the monsters as they were at the click (a frame during the read
    // empties the marks), and the line says on how many dots.
    [Fact]
    public void Fit_Measures_The_Zoom_On_The_Dots()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new MapServices();
            CombatResourceRegistry.SetGameResources(ResourceCatalog.Load(ResourceLanguage.English));
            ClearCapture();
            var window = services.Open();
            services.StopFrames(window);
            try
            {
                var map = window.DataContext;
                window.CalibrateButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                // 16 monsters whose dots lie 42 and 84 px left and right of you and 21 and 61 px above and below (jittered).
                const double PixelsPerMeter = 350 / 150d;
                var random = new Random(11);
                var id = 40_001;
                foreach (var x in (int[])[-84, -42, 42, 84])
                {
                    foreach (var y in (int[])[-61, -21, 21, 61])
                    {
                        var (east, south) = ((x + 6 * random.NextDouble() - 3) / PixelsPerMeter, (y + 6 * random.NextDouble() - 3) / PixelsPerMeter);
                        NpcSight.Saw(id++, Monster, Me + new Vector3((float)(100 * east), (float)(100 * south), 0), 1_000, dead: false);
                    }
                }

                map.UpdateMarks(Me, false, 2_000);
                List<MapMark> monsters = [.. map.Marks.Where(static m => m.Kind == MapMarkKind.Monster)];
                Assert.Equal(16, monsters.Count);
                // Each dot 0.85 px above its monster, as the minimap draws them.
                List<Point> dots = [.. monsters.Where(static (_, i) => i is not (3 or 10)).Select(static m => new Point(0.06 + PixelsPerMeter * m.East, -0.85 + PixelsPerMeter * m.South)), new(-63, 2)];
                var scaling = window.RenderScaling;
                var panel = window.BodyOnScreen().Position + new PixelPoint(23, -17);
                MinimapFitResult? expected = null;
                window.GrabScreen = area =>
                {
                    var grab = Minimap(area, panel, dots);
                    expected = MinimapFit.Fit(grab, area, scaling, monsters);
                    map.UpdateMarks(null, false, 0);
                    return Task.FromResult<byte[]?>(grab);
                };

                ClickFit(window);
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();

                Assert.True(expected is { Dots: >= 8 } fit && Math.Abs(fit.Scale.MetersAcross - 150) <= 1 && fit.Scale is { StretchXPercent: 100, StretchYPercent: 100 }, $"{expected}");
                var found = expected.Value;
                Assert.Equal(found.Corner, window.BodyOnScreen().Position);
                Assert.Equal(($"{found.Scale.MetersAcross} m", "100 %", "100 %"), (window.ZoomValue.Text, window.StretchXValue.Text, window.StretchYValue.Text));
                Assert.Equal(found.Scale.MetersAcross, services.SettingsService.Current.MapMetersAcross);
                Assert.Equal(string.Format(CultureInfo.CurrentCulture, services.Localization["Map_FitDots"], found.Scale.MetersAcross, found.Dots), window.FitResult.Text);
            }
            finally
            {
                window.Close();
                Dispatcher.UIThread.RunJobs();
                ClearCapture();
            }
        });
    }

    // Fit to minimap in a dungeon (the user's report, 20 Dec 2026), without your position: the dungeons' default zoom,
    // 200 m, kept as theirs only (the zoom everywhere else stays as kept), the body's place and size and the stretch (back to
    // 100 %) for both, as before; out of the dungeon the zoom there with Fit's stretch.
    [Fact]
    public void Fit_In_A_Dungeon_Keeps_The_Dungeons_Zoom()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new MapServices();
            ClearCapture();
            var window = services.Open();
            services.StopFrames(window);
            try
            {
                var map = window.DataContext;
                window.CalibrateButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                services.SettingsService.Update(static s => (s.MapMetersAcross, s.MapDungeonMetersAcross, s.MapStretchXPercent) = (450, 150, 110));
                window.StretchXSlider.Value = 110;
                map.OnMap(600_121);
                window.Draw();
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                Assert.Equal(new MapScale(150, 110, 100), window.View.Drawn.Scale);
                var scaling = window.RenderScaling;
                var panel = window.BodyOnScreen().Position + new PixelPoint(23, -17);
                MinimapFitResult? expected = null;
                window.GrabScreen = area =>
                {
                    var grab = Minimap(area, panel);
                    expected = MinimapFit.Fit(grab, area, scaling, [], MinimapFit.DungeonMetersAcross);
                    return Task.FromResult<byte[]?>(grab);
                };

                ClickFit(window);
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();

                Assert.True(expected is { Dots: 0, Scale: { MetersAcross: 200, StretchXPercent: 100, StretchYPercent: 100 } }, $"{expected}");
                var found = expected.Value;
                Assert.Equal(found.Corner, window.BodyOnScreen().Position);
                Assert.Equal(("200 m", "100 %", "100 %"), (window.ZoomValue.Text, window.StretchXValue.Text, window.StretchYValue.Text));
                window.Draw();
                Assert.Equal(new MapScale(200, 100, 100), window.View.Drawn.Scale);
                var kept = services.SettingsService.Current;
                Assert.Equal((found.Width, found.Height, 450, 200, 100, 100),
                    (kept.MapWidth, kept.MapHeight, kept.MapMetersAcross, kept.MapDungeonMetersAcross, kept.MapStretchXPercent, kept.MapStretchYPercent));
                Assert.Equal(string.Format(CultureInfo.CurrentCulture, services.Localization["Map_FitDefault"], 200), window.FitResult.Text);

                map.OnMap(1_110);
                window.Draw();
                Assert.Equal(("450 m", new MapScale(450, 100, 100)), (window.ZoomValue.Text, window.View.Drawn.Scale));
            }
            finally
            {
                window.Close();
                Dispatcher.UIThread.RunJobs();
            }
        });
    }

    // A read Windows refused, or one without a minimap in it: the frame, its calibration by hand and what's kept stay as
    // they were (not Fit's 299 m and 100 %); the line says no minimap was found.
    [Fact]
    public void Fit_Without_A_Minimap_Changes_Nothing()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new MapServices();
            ClearCapture();
            var window = services.Open();
            services.StopFrames(window);
            try
            {
                window.CalibrateButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                (window.MapBody.Width, window.MapBody.Height) = (300, 200);
                (window.ZoomSlider.Value, window.StretchXSlider.Value, window.StretchYSlider.Value) = (450, 110, 90);
                services.SettingsService.Update(static s => (s.MapWidth, s.MapHeight, s.MapMetersAcross, s.MapStretchXPercent, s.MapStretchYPercent) = (300, 200, 450, 110, 90));
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                var before = (window.Position, window.BodyOnScreen(), Kept());
                foreach (var noise in (bool[])[false, true])
                {
                    window.GrabScreen = area =>
                    {
                        var grab = new byte[area.Width * area.Height * 4];
                        new Random(5).NextBytes(grab);
                        return Task.FromResult<byte[]?>(noise ? grab : null);
                    };

                    ClickFit(window);
                    Dispatcher.UIThread.RunJobs();
                    window.UpdateLayout();

                    Assert.Equal(before, (window.Position, window.BodyOnScreen(), Kept()));
                    Assert.Equal(("450 m", "110 %", "90 %"), (window.ZoomValue.Text, window.StretchXValue.Text, window.StretchYValue.Text));
                    Assert.Equal((true, true, services.Localization["Map_FitNotFound"]), (window.FitButton.IsEnabled, window.FitResult.IsVisible, window.FitResult.Text));
                }
            }
            finally
            {
                window.Close();
                Dispatcher.UIThread.RunJobs();
            }

            (int, int, int, int, int) Kept()
            {
                var kept = services.SettingsService.Current;
                return (kept.MapWidth, kept.MapHeight, kept.MapMetersAcross, kept.MapStretchXPercent, kept.MapStretchYPercent);
            }
        });
    }

    // The frame dragged while Fit reads the screen and measures: the body still lands on the minimap's map area. Closed
    // meanwhile: nothing that's kept changes, neither its size nor its calibration by hand.
    [Fact]
    public void Fit_Follows_A_Frame_Dragged_Or_Closed_Meanwhile()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new MapServices();
            ClearCapture();
            var window = services.Open();
            services.StopFrames(window);
            try
            {
                window.CalibrateButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                var scaling = window.RenderScaling;
                var panel = window.BodyOnScreen().Position + new PixelPoint(23, -17);
                MinimapFitResult? expected = null;
                window.GrabScreen = area =>
                {
                    var grab = Minimap(area, panel);
                    expected = MinimapFit.Fit(grab, area, scaling, []);
                    // A drag of its title line during the read.
                    window.Position += new PixelPoint(40, 30);
                    return Task.FromResult<byte[]?>(grab);
                };

                ClickFit(window);
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                Assert.NotNull(expected);
                Assert.Equal(expected.Value.Corner, window.BodyOnScreen().Position);

                // A calibration by hand, then the frame closed during the next Fit's read (one that finds the minimap).
                (window.ZoomSlider.Value, window.StretchXSlider.Value, window.StretchYSlider.Value) = (450, 110, 90);
                services.SettingsService.Update(static s => (s.MapWidth, s.MapHeight, s.MapMetersAcross, s.MapStretchXPercent, s.MapStretchYPercent) = (300, 200, 450, 110, 90));
                expected = null;
                window.GrabScreen = area =>
                {
                    var grab = Minimap(area, panel);
                    expected = MinimapFit.Fit(grab, area, scaling, []);
                    window.Close();
                    return Task.FromResult<byte[]?>(grab);
                };

                ClickFit(window);
                Dispatcher.UIThread.RunJobs();
                Assert.NotNull(expected);
                var kept = services.SettingsService.Current;
                Assert.Equal((300, 200, 450, 110, 90), (kept.MapWidth, kept.MapHeight, kept.MapMetersAcross, kept.MapStretchXPercent, kept.MapStretchYPercent));
            }
            finally
            {
                window.Close();
                Dispatcher.UIThread.RunJobs();
            }
        });
    }

    // A real read of the screen (ScreenPixels), only where this test's own windows are: a magenta backdrop under the map
    // frame, calibrating without your position, so its dark line lies over the body. Once the backdrop shows: left out, the
    // read shows the backdrop where the body is, and so does Fit's own read (GrabScreen as the window has it); back in after
    // that, the line again, its top left corner on the body's (BodyOnScreen against real pixels). Decides whether Fit to
    // minimap can leave the frame out on this PC (else it has to hide it for the read). Nothing read is kept; run it while
    // the game is closed. Not on GitHub's runners: what their screen does says nothing about this PC.
    [Fact]
    public void The_Frame_Is_Left_Out_Of_A_Screen_Read()
    {
        Assert.SkipWhen(Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true", "A real read of the screen, for this PC only (run it while the game is closed).");
        AvaloniaTestHost.Run(() =>
        {
            using var services = new MapServices();
            ClearCapture();
            var window = services.Open();
            services.StopFrames(window);
            Window? backdrop = null;
            try
            {
                window.CalibrateButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                window.Draw();
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                Assert.True(window.NoPositionHint.IsEffectivelyVisible);

                // The backdrop 40 px beyond the frame all round, the frame over it (both in the topmost band).
                var scaling = window.RenderScaling;
                var frame = PixelSize.FromSize(window.Bounds.Size, scaling);
                backdrop = new Window
                {
                    WindowDecorations = WindowDecorations.None,
                    Background = Brushes.Magenta,
                    ShowActivated = false,
                    ShowInTaskbar = false,
                    Topmost = true,
                    Width = (frame.Width + 80) / scaling,
                    Height = (frame.Height + 80) / scaling,
                };
                backdrop.Show();
                backdrop.Position = window.Position - new PixelPoint(40, 40);
                Assert.True(NativeOverlayWindowStyles.SetTopmostBand(window, true));
                Dispatcher.UIThread.RunJobs();
                Rendered(backdrop);
                Rendered(window);
                // The backdrop on the screen (its margin left of the frame), else "not left out" below would mean nothing: a
                // window fading in, another one on top.
                var margin = new PixelRect(window.Position.X - 30, window.Position.Y, 20, frame.Height);
                var shown = Stopwatch.StartNew();
                while (ScreenPixels.Read(margin) is not { } read || Magenta(read) < 0.98)
                {
                    Assert.True(shown.Elapsed < TimeSpan.FromSeconds(2), "the backdrop isn't on the screen");
                    Dispatcher.UIThread.RunJobs();
                    Thread.Sleep(10);
                }

                var body = window.BodyOnScreen();
                Assert.True(ScreenPixels.LeaveOut(window, true), "Windows won't leave the frame out of a screen read here: Fit to minimap has to hide it");
                var left = ScreenPixels.Read(body);
                Assert.True(ScreenPixels.LeaveOut(window, false));
                Assert.NotNull(left);
                Assert.True(Magenta(left) >= 0.98, $"left out: {Magenta(left):P1} of the body is the backdrop");
                var fitRead = Done(window.GrabScreen(body));
                Assert.True(fitRead is { } grabbed && Magenta(grabbed) >= 0.98, $"Fit's read: {(fitRead is null ? "none" : $"{Magenta(fitRead):P1}")} of the body is the backdrop");

                // Back in after Fit's read: the line's inside (2 px in from its edge) ...
                var at = window.NoPositionHint.TranslatePoint(default, window) ?? default;
                var hint = new PixelRect(window.PointToScreen(default) + new PixelPoint((int)Math.Round(at.X * scaling) + 2, (int)Math.Round(at.Y * scaling) + 2),
                    new PixelSize((int)(window.NoPositionHint.Bounds.Width * scaling) - 4, (int)(window.NoPositionHint.Bounds.Height * scaling) - 4));
                var back = ScreenPixels.Read(hint);
                Assert.NotNull(back);
                Assert.True(Magenta(back) <= 0.1, $"back in: {Magenta(back):P1} of the line is the backdrop");
                // ... and its top left corner, the body's: in a read 3 px round the body, the first pixel that isn't the
                // backdrop 3 px in along the line's middle row and the body's middle column (round the body the frame's
                // padding and title bar are see-through while the game has focus).
                var (wide, high) = (body.Width + 6, body.Height + 6);
                var round = ScreenPixels.Read(new PixelRect(body.X - 3, body.Y - 3, wide, high));
                Assert.NotNull(round);
                var (row, column) = (3 + (int)(window.NoPositionHint.Bounds.Height * scaling / 2), wide / 2);
                Assert.Equal((3, 3), (Enumerable.Range(0, wide).First(x => !IsMagenta(round, 4 * (row * wide + x))),
                    Enumerable.Range(0, high).First(y => !IsMagenta(round, 4 * (y * wide + column)))));
            }
            finally
            {
                backdrop?.Close();
                window.Close();
                Dispatcher.UIThread.RunJobs();
            }
        });
    }

    // A read of the screen at `area` as the made-up GrabScreen gives it: the game's minimap at UI scale 1 (350 x 233 px), its
    // map area's top and left frame lines at `panel` (screen px, on whole pixels as at 100 %); the monsters' dots `dots` px
    // from your disc.
    private static byte[] Minimap(PixelRect area, PixelPoint panel, IReadOnlyList<Point>? dots = null)
    {
        var (cx, cy) = (panel.X - area.X + 175.4, panel.Y - area.Y + 116.9);
        return MinimapFitTests.Scene(area.Width, area.Height, cx, cy, dots?.Select(d => new Point(cx + d.X, cy + d.Y)).ToList()).Bgra;
    }

    // The share of a read's pixels (BGRA) that are the backdrop's magenta.
    private static double Magenta(byte[] bgra) => Enumerable.Range(0, bgra.Length / 4).Count(p => IsMagenta(bgra, 4 * p)) / (bgra.Length / 4d);

    private static bool IsMagenta(byte[] bgra, int i) => bgra[i] >= 200 && bgra[i + 1] <= 60 && bgra[i + 2] >= 200;

    // The task done, the UI thread's jobs run meanwhile (a read that hides the frame waits for a frame drawn without it).
    private static T Done<T>(Task<T> task)
    {
        var until = Stopwatch.StartNew();
        while (!task.IsCompleted)
        {
            Assert.True(until.Elapsed < TimeSpan.FromSeconds(10), "not done");
            Dispatcher.UIThread.RunJobs();
            Thread.Sleep(1);
        }

        return task.Result;
    }

    // Fit to minimap clicked and done: its analysis runs off the UI thread, so the UI thread's jobs run until the button is
    // back (the frame moved and the line set).
    private static void ClickFit(MapWindow window)
    {
        window.FitButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var until = Stopwatch.StartNew();
        while (!window.FitButton.IsEnabled)
        {
            Assert.True(until.Elapsed < TimeSpan.FromSeconds(10), "Fit not done");
            Dispatcher.UIThread.RunJobs();
            Thread.Sleep(1);
        }
    }

    // The window drawn as it is now and handed to Windows to show (the compositor's next batch rendered).
    internal static void Rendered(Window window)
    {
        var rendered = ElementComposition.GetElementVisual(window)!.Compositor.RequestCompositionBatchCommitAsync().Rendered;
        var until = Stopwatch.StartNew();
        while (!rendered.IsCompleted)
        {
            Assert.True(until.Elapsed < TimeSpan.FromSeconds(10), "not drawn");
            Dispatcher.UIThread.RunJobs();
            Thread.Sleep(1);
        }
    }

    // What the capture keeps, empty: no pets, NPCs or cubes from other tests.
    private static void ClearCapture()
    {
        PetProgress.Clear();
        NpcSight.Clear();
        HiddenCubes.Clear();
    }

    // The frame's settings in a folder of their own; it opens mid-screen, so Windows doesn't push it back.
    private sealed class MapServices : IDisposable
    {
        private readonly IconGeometries _icons = new();
        private readonly ProcessForegroundWatcher _watcher = new();
        private readonly AvaloniaFrameClockService _frameClock = new();
        private readonly PlayerNameDisplayService _names;
        private readonly GameResourceService _resources = new(new LanguageService());

        public MapServices()
        {
            (Localization, _) = ViewTestServices.Get();
            Application.Current!.Resources.MergedDictionaries.Add(_icons);
            SettingsService = new SettingsService(Path.Combine(Path.GetTempPath(), $"aion2flow-map-{Guid.NewGuid():N}", "settings.json"));
            UiScale = new UiScaleService(SettingsService);
            _names = new PlayerNameDisplayService(SettingsService, Localization);
            Settings = new SettingsFlyoutViewModel(Localization, new LanguageService(), SettingsService, _names, UiScale,
                new AppUpdateService(), _watcher, new GlobalHotkeyService()) { MapEnabled = true };
        }

        public LocalizationService Localization { get; }

        public SettingsService SettingsService { get; }

        public UiScaleService UiScale { get; }

        public SettingsFlyoutViewModel Settings { get; }

        public MapWindow Open()
        {
            var window = new MapWindow(_frameClock, UiScale, SettingsService)
            {
                DataContext = new MapViewModel(new WinDivertCaptureService(new ProcessPortDiscoveryService()), Settings, _names, _resources)
            };
            var screen = window.Screens.Primary!.WorkingArea;
            SettingsService.Update(s => s.MapPosition ??= new System.Drawing.Point(screen.X + screen.Width / 2 - 250, screen.Y + 100));
            window.Show();
            Dispatcher.UIThread.RunJobs();
            return window;
        }

        // No more frame ticks for that window; a window opened later gets them again.
        public void StopFrames(MapWindow window) => _frameClock.Detach(window);

        public void Dispose()
        {
            _frameClock.Dispose();
            UiScale.Dispose();
            _names.Dispose();
            _resources.Dispose();
            _watcher.Dispose();
            Application.Current!.Resources.MergedDictionaries.Remove(_icons);
            var folder = Path.GetDirectoryName(SettingsService.FilePath)!;
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }
}
