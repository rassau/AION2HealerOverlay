using System.Numerics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Cloris.Aion2Flow.Assets.Icons;
using Cloris.Aion2Flow.Capture;
using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Hotkeys;
using Cloris.Aion2Flow.Services.Overlay;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.Tests.Services;
using Cloris.Aion2Flow.Tests.Support;
using Cloris.Aion2Flow.ViewModels;
using Cloris.Aion2Flow.Views;
using SkiaSharp;
using Vector = Avalonia.Vector;

namespace Cloris.Aion2Flow.Tests.App;

// The window of the frame for Ludra's Trial (build 153, LudraTrialWindow) under a stand-in meter on the primary screen, with
// made-up squares in the capture's stores. There's no capture here, so its clock is stopped and its steps are the tests'
// (Step). LudraTrialTests has its settings, the scenes and what it reads of a trial, LudraTrialViewTests what it draws.
[Collection(AvaloniaTestCollection.Name)]
public sealed class LudraTrialWindowTests
{
    private static readonly SKColor SafeGreen = new(0x39, 0xE0, 0x7A);

    // Armed, with the game in focus and no trial, nothing of it is to be seen and the mouse goes through it. With the overlay
    // in focus its title, gear, eye, cross and grip show, and an empty floor with a note: no safe square. A trial shows its
    // body with the game in focus, unfolds the folded frame and keeps it unfolded, whatever folds it meanwhile; once it's
    // over the frame is folded again and nothing of it is to be seen.
    [Fact]
    public void A_Trial_Shows_It_By_Itself()
    {
        Run((meter, settings, _) =>
        {
            var frame = TurnOn(meter, settings);
            Control[] chrome = [.. frame.TitleLine.Children, frame.Grip];
            Assert.Equal(5, chrome.Length);
            // The game in focus, then the overlay, both FocusClickThrough's part, which has no services here.
            var clickThrough = FrameClickThrough.Of(frame)!;
            clickThrough.SetAppFocused(false);
            Assert.Equal((OverlayWindowInputState.ClickThrough, false), (clickThrough.State, frame.IsActive));
            AssertUnseen();

            frame.Classes.Set("interactive", true);
            Step(frame);
            Assert.All(chrome, static part => Assert.True(part.Opacity > 0 && part.IsHitTestVisible));
            Assert.Equal((1d, true), (frame.Body.Opacity, frame.Note.IsEffectivelyVisible));
            Assert.DoesNotContain(SafeGreen, Pixels(frame));

            frame.Classes.Set("interactive", false);
            Step(frame);
            AssertUnseen();
            LudraTrialTests.Cast(new Vector3(100_000, 40_000, 500), column: 3, row: 1, at: 1_000);
            Step(frame);
            var open = frame.Bounds.Size;
            Assert.Contains(SafeGreen, Pixels(frame));
            Assert.Equal((1d, false), (frame.Body.Opacity, frame.Note.IsEffectivelyVisible));
            Assert.All(chrome, static part => Assert.Equal((0d, false), (part.Opacity, part.IsHitTestVisible)));
            Assert.Equal(OverlayWindowInputState.ClickThrough, clickThrough.State);

            NpcSight.Clear();
            Step(frame);
            AssertUnseen();
            Eye();
            Step(frame);
            Assert.False(frame.Body.IsEffectivelyVisible);
            Assert.True(frame.Bounds.Height < 100, $"{frame.Bounds.Height} folded");
            LudraTrialTests.Cast(new Vector3(100_000, 40_000, 500), column: 3, row: 1, at: 1_000);
            foreach (var meanwhile in (Action[])[static () => { }, Eye, Eye, settings.ToggleMinimizeAll])
            {
                meanwhile();
                Step(frame);
                Assert.Equal((true, open), (frame.Body.IsEffectivelyVisible, frame.Bounds.Size));
                Assert.Contains(SafeGreen, Pixels(frame));
            }

            Assert.True(settings.IsMinimized(SettingsFlyoutViewModel.LudraTrialKey));
            NpcSight.Left(LudraTrialTests.Square(3, 1));
            Step(frame);
            Assert.False(frame.Body.IsEffectivelyVisible);
            AssertUnseen();

            void Eye() => settings.ToggleMinimized(SettingsFlyoutViewModel.LudraTrialKey);

            void AssertUnseen()
            {
                Assert.All(chrome, static part => Assert.Equal((0d, false), (part.Opacity, part.IsHitTestVisible)));
                Assert.Equal(0d, frame.Body.Opacity);
                Assert.DoesNotContain(Pixels(frame), static pixel => pixel.Alpha > 0);
            }
        });
    }

    // Its floor is as wide as tall, as Size says: the corner grip sets that by the larger of its two directions, from 100 to
    // 1000 px, and leaves the window where it is; its slider in Settings, whose tab the gear opens, stands at any size of the
    // grip's, and moved it sizes the frame at once, its window too when a drag had stopped that (WindowDrag). Kept once let go.
    // The folded frame keeps its width.
    [Fact]
    public void Its_Grip_And_Its_Slider_Set_The_Same_Size()
    {
        Run((meter, settings, settingsService) =>
        {
            var frame = TurnOn(meter, settings);
            frame.Classes.Set("interactive", true);
            Step(frame);
            var place = frame.Position;
            AssertSize(300);
            foreach (var (by, size) in ((Vector, int)[])[(new(100, 50), 400), (new(-40, 13), 413), (new(900, 100), 1_000), (new(-2_000, -2_000), 100), (new(337, 0), 437)])
            {
                Assert.True(RotationExplorerWindowTests.Drag(frame, frame.Grip, by).Handled);
                AssertSize(size);
                Assert.Equal((size, place), (settingsService.Current.LudraTrialSize, frame.Position));
            }

            // Laid out as set, within a pixel (Windows' scaling rounds it), and the window with it.
            Assert.Equal(437, frame.Body.Bounds.Width, 1d);
            Assert.Equal(437, frame.Body.Bounds.Height, 1d);
            Assert.True(frame.Bounds.Width >= 437 && frame.Bounds.Height >= 437, $"{frame.Bounds.Size}");

            frame.TitleLine.Children.OfType<Button>().First().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(SettingsTab.LudraTrial, settings.Tab);
            var view = SettingsWindow.Open(settings).GetLogicalDescendants().OfType<SettingsFlyoutView>().Single();
            var slider = view.FindControl<Menu>("LudraTrialVisualsMenu")!.Items.Cast<MenuItem>().First().GetLogicalDescendants().OfType<Slider>().Single();
            Assert.Equal((437d, 100d, 1_000d), (slider.Value, slider.Minimum, slider.Maximum));
            frame.SizeToContent = SizeToContent.Manual;
            slider.Value = 250;
            AssertSize(250);
            Assert.True(frame.Bounds.Height < 300, $"{frame.Bounds.Size} round a floor of 250");

            var width = frame.Bounds.Width;
            settings.ToggleMinimized(SettingsFlyoutViewModel.LudraTrialKey);
            Step(frame);
            Assert.Equal((false, width), (frame.Body.IsEffectivelyVisible, frame.Bounds.Width));

            void AssertSize(int size)
            {
                Step(frame);
                Assert.Equal((size, size, size), (settings.LudraTrialSize, (int)frame.Body.Width, (int)frame.Body.Height));
            }
        });
    }

    // Off it isn't there. On, it opens by the meter, and closed again where it was, but by the meter once that place is off
    // every screen. The cross turns it off, and so does Alt+F4 (its button is gold only while it's armed); its feature's
    // switch closes it and brings it back. With the meter gone nothing opens.
    [Fact]
    public void Opens_While_It_Is_On_And_Keeps_Its_Place()
    {
        Run((meter, settings, settingsService) =>
        {
            Assert.Empty(meter.OwnedWindows);
            var frame = TurnOn(meter, settings);
            frame.Position += new PixelVector(40, 30);
            Dispatcher.UIThread.RunJobs();
            var place = frame.Position;
            frame.TitleLine.Children.OfType<Button>().Last().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            Assert.Equal((false, 0), (settings.LudraTrialEnabled, meter.OwnedWindows.Count));
            Assert.Equal(new System.Drawing.Point(place.X, place.Y), settingsService.Current.LudraTrialPosition);

            frame = TurnOn(meter, settings);
            Assert.Equal(place, frame.Position);
            settings.LudraTrialFeatureEnabled = false;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal((true, 0), (settings.LudraTrialEnabled, meter.OwnedWindows.Count));
            settings.LudraTrialFeatureEnabled = true;
            frame = TurnOn(meter, settings);
            Assert.Equal(place, frame.Position);

            // As Windows closes it.
            var closing = (Func<WindowCloseReason, bool>)frame.PlatformImpl!.GetType().GetProperty("Closing")!.GetValue(frame.PlatformImpl)!;
            Assert.False(closing(WindowCloseReason.WindowClosing));
            Dispatcher.UIThread.RunJobs();
            Assert.Equal((false, 0), (settings.LudraTrialEnabled, meter.OwnedWindows.Count));

            settings.IsOnScreen = static _ => false;
            Assert.NotEqual(place, TurnOn(meter, settings).Position);
            settings.LudraTrialEnabled = false;
            meter.Close();
            Dispatcher.UIThread.RunJobs();
            settings.LudraTrialEnabled = true;
            Assert.Empty(meter.OwnedWindows);
        });
    }

    // The frame, on, its clock stopped.
    private static LudraTrialWindow TurnOn(Window meter, SettingsFlyoutViewModel settings)
    {
        settings.LudraTrialEnabled = true;
        Dispatcher.UIThread.RunJobs();
        var frame = Assert.IsType<LudraTrialWindow>(Assert.Single(meter.OwnedWindows));
        frame.Clock.Stop();
        return frame;
    }

    // What the frame's clock does with the capture running, and its layout.
    private static void Step(LudraTrialWindow frame)
    {
        frame.Trial.ProcessUiFrame(now: 1_000, self: 0);
        frame.Refresh();
        Dispatcher.UIThread.RunJobs();
        frame.UpdateLayout();
    }

    // The frame as it's drawn.
    private static SKColor[] Pixels(LudraTrialWindow frame)
    {
        using var target = new RenderTargetBitmap(PixelSize.FromSize(frame.FrameRoot.Bounds.Size, 1));
        target.Render(frame.FrameRoot);
        using var stream = new MemoryStream();
        target.Save(stream, PngBitmapEncoderOptions.Default);
        stream.Position = 0;
        using var bitmap = SKBitmap.Decode(stream);
        return bitmap.Pixels;
    }

    // A meter on the primary screen the frame goes with (LudraTrialWindow.Follow), settings in a file of their own and no
    // squares in sight; all of it gone again afterwards.
    private static void Run(Action<Window, SettingsFlyoutViewModel, SettingsService> test)
    {
        AvaloniaTestHost.Run(() =>
        {
            var (localization, _) = ViewTestServices.Get();
            var folder = Path.Combine(Path.GetTempPath(), $"aion2flow-ludra-trial-{Guid.NewGuid():N}");
            var settingsService = new SettingsService(Path.Combine(folder, "settings.json"));
            using var uiScale = new UiScaleService(settingsService);
            using var names = new PlayerNameDisplayService(settingsService, localization);
            using var watcher = new ProcessForegroundWatcher();
            var settings = new SettingsFlyoutViewModel(localization, new LanguageService(), settingsService, names, uiScale, new AppUpdateService(), watcher,
                new GlobalHotkeyService());
            var icons = new IconGeometries();
            Application.Current!.Resources.MergedDictionaries.Add(icons);
            var meter = new Window
            {
                Width = 100,
                Height = 80,
                WindowDecorations = WindowDecorations.None,
                CanResize = false,
                ShowActivated = false,
                ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.Manual,
            };
            var area = meter.Screens.Primary!.WorkingArea;
            meter.Position = new PixelPoint(area.X + 400, area.Y + 300);
            LudraTrialTests.ClearCapture();
            try
            {
                meter.Show();
                Dispatcher.UIThread.RunJobs();
                LudraTrialWindow.Follow(meter, settings, settingsService, uiScale, new WinDivertCaptureService(new ProcessPortDiscoveryService()));
                test(meter, settings, settingsService);
            }
            finally
            {
                LudraTrialTests.ClearCapture();
                SettingsWindow.CloseOpen();
                meter.Close();
                Dispatcher.UIThread.RunJobs();
                Application.Current.Resources.MergedDictionaries.Remove(icons);
                if (Directory.Exists(folder))
                    Directory.Delete(folder, recursive: true);
            }
        });
    }
}
