using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Cloris.Aion2Flow.Assets.Icons;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Overlay;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.ViewModels;
using Cloris.Aion2Flow.Views;

namespace Cloris.Aion2Flow.Tests.App;

// Open details in own frame: the frames' windows (DetailsPopOutWindowController) beside a stand-in meter (the meter itself
// isn't built in tests), with the details of two made-up players. The details hold the timing-flaky AnimatedItemsView.
[Collection(AvaloniaTestCollection.Name)]
public sealed partial class DetailsPopOutWindowTests
{
    private static readonly PixelPoint OffScreen = new(-30_000, -30_000);

    // Beside the meter on the side with more room, top edges level, each further frame 24 px further out and down, all on the
    // meter's screen; the same row again gives its frame rather than a new one.
    [Fact]
    public void Opens_Beside_The_Meter_And_Cascades_On_Screen()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new PopOutServices();
            foreach (var atLeft in new[] { true, false })
            {
                var meter = services.ShowMeter(atLeft);
                var area = meter.Screens.ScreenFromWindow(meter)!.WorkingArea;
                var first = services.Open(300);
                var second = services.Open(301);
                Assert.Same(first, services.Open(300));
                Assert.Equal(2, services.Controller.Windows.Count);

                var (left, top, meterWidth, _) = Rect(meter);
                var step = (int)Math.Round(24 * meter.DesktopScaling);
                foreach (var (frame, index) in new[] { (first, 0), (second, 1) })
                {
                    var (x, y, width, height) = Rect(frame);
                    var expected = atLeft ? Math.Min(left + meterWidth + index * step, area.Right - width) : Math.Max(left - width - index * step, area.X);
                    Assert.InRange(x, expected - 1, expected + 1);
                    Assert.Equal(Math.Min(top + index * step, area.Bottom - height), y);
                    Assert.True(x >= area.X && x + width <= area.Right && y >= area.Y && y + height <= area.Bottom, $"{x},{y} {width}x{height} in {area}");
                }

                services.Controller.CloseAll();
                Dispatcher.UIThread.RunJobs();
                Assert.Empty(services.Controller.Windows);
                Assert.Empty(services.Fixture.ViewModel.DetailsPopOuts);
            }
        });
    }

    // The cross closes its frame alone: the other stays open, and the closed one's details are let go. A frame opened next
    // doesn't land on the one still open.
    [Fact]
    public void Its_Cross_Closes_Only_It()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new PopOutServices();
            services.ShowMeter(atLeft: true);
            var first = services.Open(300);
            var second = services.Open(301);

            Cross(first).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();

            Assert.False(first.IsVisible);
            Assert.True(second.IsVisible);
            Assert.Equal([second], services.Controller.Windows);
            Assert.Equal([second.Details!], services.Fixture.ViewModel.DetailsPopOuts);
            Assert.Equal(0, first.Details!.CombatantId);

            var third = services.Open(300);
            Assert.NotSame(first, third);
            Assert.NotEqual(Rect(second), Rect(third));
        });
    }

    // Hidden with the meter (MeterShown off: Windows alone hides the meter, which leaves the windows it owns shown) and not
    // built meanwhile; shown again with it, built anew.
    [Fact]
    public void Hides_And_Shows_With_The_Meter()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new PopOutServices();
            services.ShowMeter(atLeft: true);
            var frame = services.Open(300);
            var details = frame.Details!;

            services.Controller.SetShown(false);
            Dispatcher.UIThread.RunJobs();
            Assert.False(IsWindowVisible(Handle(frame)));
            Assert.False(details.Shown);

            services.Fixture.AppendSceneDamage(300, 900_002, 11000010, 200, 5_000, 3);
            details.BuiltAt -= 500;
            services.Fixture.ViewModel.RefreshCombatStatsForTesting();
            Assert.Equal(400, details.View.OutgoingDamage.Total);

            services.Controller.SetShown(true);
            Dispatcher.UIThread.RunJobs();
            Assert.True(IsWindowVisible(Handle(frame)));
            Assert.True(details.Shown);
            Assert.Equal(600, details.View.OutgoingDamage.Total);
        });
    }

    // The details' opacity slider, as it moves: the frame's content fades and its card's backdrop fills in, as the flyout's.
    [Fact]
    public void Follows_The_Detail_Opacity_Slider()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new PopOutServices();
            services.ShowMeter(atLeft: true);
            var frame = services.Open(300);
            var settings = services.Settings;
            Assert.True(frame.FrameRoot.TryFindResource("OverlayBrush.DetailBackdrop", out var value));
            var backdrop = ((ISolidColorBrush)value!).Color;

            foreach (var percent in new[] { 30, 80, 100, 60 })
            {
                settings.DetailOpacityPercent = percent;
                Assert.Equal(settings.DetailContentOpacity, frame.FrameRoot.Opacity);
                var expected = (byte)Math.Round(backdrop.A + (255 - backdrop.A) * settings.DetailBackdropFill);
                Assert.Equal(expected, ((ISolidColorBrush)frame.FrameRoot.Background!).Color.A);
            }
        });
    }

    // While the game has focus the frame takes the mouse as the meter does: its hand, then "Title line always clickable"
    // (the title line takes clicks, the body lets them through); the cross and the grip only show while the overlay has focus.
    // Off the screen, away from the cursor.
    [Fact]
    public void Lets_The_Mouse_Through_As_The_Meter_Does()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new PopOutServices();
            services.ShowMeter(atLeft: true);
            var frame = services.Open(300);
            var settings = services.Settings;
            const string meter = SettingsFlyoutViewModel.MeterKey;
            if (settings.IsClickableWithoutFocus(meter))
                settings.ToggleClickableWithoutFocus(meter);
            if (!settings.IsTitleClickable(meter))
                settings.ToggleTitleClickable(meter);
            frame.Position = OffScreen;
            Dispatcher.UIThread.RunJobs();
            var clickThrough = FrameClickThrough.Of(frame)!;
            // It opened beside the meter, under the cursor on a small screen (CI's): the cursor watch looks again off it.
            clickThrough.WatchCursor();

            frame.SetAppFocusPresentation(false);
            Assert.Equal(OverlayWindowInputState.ClickThroughArmed, clickThrough.State);
            Assert.False(Cross(frame).IsHitTestVisible);
            Assert.False(frame.CanResize);

            settings.ToggleTitleClickable(meter);
            Assert.Equal((OverlayWindowInputState.ClickThrough, true), (clickThrough.State, IsInputTransparent(frame)));

            settings.ToggleTitleClickable(meter);
            Assert.Equal((OverlayWindowInputState.ClickThroughArmed, false), (clickThrough.State, IsInputTransparent(frame)));

            settings.ToggleClickableWithoutFocus(meter);
            Assert.Equal((OverlayWindowInputState.Interactive, false), (clickThrough.State, IsInputTransparent(frame)));

            frame.SetAppFocusPresentation(true);
            Assert.True(Cross(frame).IsHitTestVisible);
            Assert.True(frame.CanResize);
        });
    }

    private static Button Cross(DetailsPopOutWindow frame) =>
        frame.GetVisualDescendants().OfType<Button>().Single(static button => button.Classes.Contains("DetailsPopOutChrome"));

    private static bool IsInputTransparent(Window window)
    {
        Assert.True(NativeOverlayWindowStyles.TryGetInputTransparentStyles(window, out _, out var isTransparent));
        return isTransparent;
    }

    private static nint Handle(Window window) => window.TryGetPlatformHandle()!.Handle;

    // Where a window is and how big, in pixels, as Windows has it.
    private static (int X, int Y, int Width, int Height) Rect(Window window)
    {
        Assert.True(GetWindowRect(Handle(window), out var rect));
        return (rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowRect
    {
        public int Left, Top, Right, Bottom;
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsWindowVisible(nint hwnd);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetWindowRect(nint hwnd, out WindowRect rect);

    // A live scene with Abcd (400 damage) and Efgh (600), the frames' controller and a stand-in meter.
    private sealed class PopOutServices : IDisposable
    {
        private readonly IconGeometries _icons = new();
        private Window? _meter;

        public PopOutServices()
        {
            (Localization, _) = ViewTestServices.Get();
            Application.Current!.Resources.MergedDictionaries.Add(_icons);
            Fixture = MainViewModelCombatantFilterTests.MainViewModelFixture.Create();
            Fixture.AppendSceneIdentity(300, "Abcd");
            Fixture.AppendSceneIdentity(301, "Efgh");
            Fixture.AppendSceneDamage(300, 900_002, 11000010, 400, 3_000, 1);
            Fixture.AppendSceneDamage(301, 900_002, 11000010, 600, 4_000, 2);
            Fixture.ViewModel.RefreshCombatStatsForTesting();
            UiScale = new UiScaleService(new SettingsService(MainViewModelCombatantFilterTests.MainViewModelFixture.NewSettingsPath()));
            Controller = new DetailsPopOutWindowController(Fixture.ViewModel, UiScale);
        }

        public LocalizationService Localization { get; }

        public MainViewModelCombatantFilterTests.MainViewModelFixture Fixture { get; }

        public SettingsFlyoutViewModel Settings => Fixture.Settings;

        public UiScaleService UiScale { get; }

        public DetailsPopOutWindowController Controller { get; }

        // A meter 100 by 80 at the left or the right edge of the primary screen's working area, near its top.
        public Window ShowMeter(bool atLeft)
        {
            _meter?.Close();
            var meter = _meter = new Window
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
            meter.Position = new PixelPoint(atLeft ? area.X : area.Right - (int)Math.Round(100 * meter.DesktopScaling), area.Y + 10);
            meter.Show();
            Dispatcher.UIThread.RunJobs();
            return meter;
        }

        // A row's frame, as its menu opens it (for what the meter shows at the right-click).
        public DetailsPopOutWindow Open(int id)
        {
            var window = Controller.Open(Fixture.ViewModel.DetailsTargetOf(Fixture.ViewModel.Combatants.Single(row => row.Id == id)), _meter!);
            Dispatcher.UIThread.RunJobs();
            return window;
        }

        public void Dispose()
        {
            Controller.CloseAll();
            _meter?.Close();
            Dispatcher.UIThread.RunJobs();
            Application.Current!.Resources.MergedDictionaries.Remove(_icons);
            UiScale.Dispose();
        }
    }
}
