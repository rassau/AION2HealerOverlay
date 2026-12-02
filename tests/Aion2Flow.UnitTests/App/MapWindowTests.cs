using System.Numerics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Cloris.Aion2Flow.Assets.Icons;
using Cloris.Aion2Flow.Capture;
using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.Controls;
using Cloris.Aion2Flow.Resources.Catalog;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Hotkeys;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.ViewModels;
using Cloris.Aion2Flow.Views;

namespace Cloris.Aion2Flow.Tests.App;

// The map frame's window: without your position (no capture here) a line says why while the overlay has focus; the corner
// grip sizes its body (kept once let go, there again when it opens anew) and the eye folds it to its title line and back
// to that size; Calibrate turns its button gold, puts a white ring on each monster in sight that the minimap shows a dot
// for (not level-1 creatures; see MapViewModelTests) and shows the zoom and the stretch under the map, which move the marks
// as they move and are kept once let go. The NPC codes are the game data's.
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
                Assert.Equal((new MapScale(299, 100, 100), false, true), window.View.Drawn);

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

        public MapServices()
        {
            (Localization, _) = ViewTestServices.Get();
            Application.Current!.Resources.MergedDictionaries.Add(_icons);
            SettingsService = new SettingsService(Path.Combine(Path.GetTempPath(), $"aion2flow-map-{Guid.NewGuid():N}", "settings.json"));
            UiScale = new UiScaleService(SettingsService);
            Settings = new SettingsFlyoutViewModel(Localization, new LanguageService(), SettingsService, new PlayerNameDisplayService(SettingsService, Localization), UiScale,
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
                DataContext = new MapViewModel(new WinDivertCaptureService(new ProcessPortDiscoveryService()), Settings)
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
            _watcher.Dispose();
            Application.Current!.Resources.MergedDictionaries.Remove(_icons);
            var folder = Path.GetDirectoryName(SettingsService.FilePath)!;
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }
}
