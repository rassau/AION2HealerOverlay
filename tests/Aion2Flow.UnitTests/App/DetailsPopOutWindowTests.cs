using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Cloris.Aion2Flow.Assets.Icons;
using Cloris.Aion2Flow.Controls;
using Cloris.Aion2Flow.Presentation;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Overlay;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.ViewModels;
using Cloris.Aion2Flow.Views;
using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;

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

    // A boss's review (build 157) opens in a frame of its own, as big as its table, with the title of its pull and a column for
    // each player; asked for again it's the same frame, and that of all his pulls another. In a fight still going it keeps
    // updating, and grows with its table: right of the meter to the right and down; left of it and low on the screen to the left
    // and up. While they're hidden with the meter nothing is worked out; the cross lets a review go.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Shows_A_Bosss_Review_In_A_Frame_Of_Its_Own(bool atLeft)
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new PopOutServices();
            var (fixture, main) = (services.Fixture, services.Fixture.ViewModel);
            var meter = services.ShowMeter(atLeft);
            fixture.AppendSceneBossFocus(900_002, "Scene Boss", 50_000, 50_000, 4_500);
            fixture.AppendSceneDamage(300, 900_002, 11000010, 1_000, 5_000, 3);
            fixture.AppendSceneDamage(301, 900_002, 11000010, 1_000, 5_100, 4);
            fixture.AppendSceneDamage(900_002, 300, 1802520, 700, 5_500, 5);
            fixture.AppendSceneDamage(301, 900_002, 11000010, 1_000, 6_000, 6);
            main.RefreshCombatStatsForTesting();

            var frame = services.Open(allPulls: false);
            Assert.Equal((main.CurrentBossFight.Title, 3, 1), (frame.Review!.FrameTitle, frame.Review.Columns.Count, frame.Review.Rows.Count));
            var view = Assert.Single(frame.GetVisualDescendants().OfType<BossReviewView>());
            Assert.Equal(["Abcd", "Efgh"], view.GetVisualDescendants().OfType<PcDisplay>().Select(static player => player.EntityId == 300 ? "Abcd" : "Efgh"));
            Assert.Contains(frame.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == frame.Review.FrameTitle);
            ShowsWhole(view);

            var all = services.Open(allPulls: true);
            Assert.NotSame(frame, all);
            Assert.Same(frame, services.Open(allPulls: false));
            Assert.Equal([frame, all], services.Controller.Windows);

            if (!atLeft)
                frame.Position = frame.Position.WithY(meter.Screens.ScreenFromWindow(meter)!.WorkingArea.Bottom - Rect(frame).Height);
            var (x, y, width, height) = Rect(frame);
            fixture.AppendSceneIdentity(302, "Ijkl");
            fixture.AppendSceneDamage(302, 900_002, 11000010, 1_000, 6_100, 7);
            for (var i = 0; i < 5; i++)
                fixture.AppendSceneDamage(900_002, 300, 1_990_001 + i, 20, 6_200, 8 + i);
            frame.Review.BuiltAt -= 1_000;
            main.RefreshCombatStatsForTesting();
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(("800", 4, 6), (TakenInAll(), frame.Review.Columns.Count, frame.Review.Rows.Count));
            var grown = Rect(frame);
            Assert.True(grown.Width > width && grown.Height > height, $"{grown} from {(x, y, width, height)}");
            Assert.InRange(atLeft ? grown.X - x : grown.X + grown.Width - x - width, -1, 1);
            Assert.InRange(atLeft ? grown.Y - y : grown.Y + grown.Height - y - height, -1, 1);
            ShowsWhole(view);

            // The sides switched it's as big as that table, wider and less high here, its edge at the meter in place where the
            // screen has room for it (CI's hasn't); and as before when they're switched back.
            try
            {
                frame.Review.SwitchSidesCommand.Execute(null);
                Dispatcher.UIThread.RunJobs();
                Assert.Equal((10, 1, 3), (frame.Review.Columns.Count, frame.Review.Top.Count, frame.Review.Rows.Count));
                var switched = Rect(frame);
                Assert.True(switched.Width > grown.Width && switched.Height < grown.Height, $"{switched} from {grown}");
                if (meter.Screens.ScreenFromWindow(meter)!.WorkingArea.Width >= 1_200 * frame.DesktopScaling)
                {
                    Assert.InRange(atLeft ? switched.X - grown.X : switched.X + switched.Width - grown.X - grown.Width, -1, 1);
                    ShowsWhole(view);
                }
            }
            finally
            {
                // The tests share the settings this is kept in.
                frame.Review.PlayersDown = false;
            }

            Dispatcher.UIThread.RunJobs();
            IsAt(grown, frame);
            ShowsWhole(view);

            // With a smaller text (build 166) it's smaller at once, and as before with the one it had.
            frame.Styles.Add(AppFont.CreateTopLevelStyle());
            try
            {
                AppFont.Choose(null, 60);
                Dispatcher.UIThread.RunJobs();
                var smaller = Rect(frame);
                Assert.True(smaller.Width < grown.Width * 0.8 && smaller.Height < grown.Height * 0.8, $"{smaller} from {grown}");
                ShowsWhole(view);
            }
            finally
            {
                AppFont.Choose(null, 100);
            }

            Dispatcher.UIThread.RunJobs();
            IsAt(grown, frame);
            ShowsWhole(view);

            services.Controller.SetShown(false);
            fixture.AppendSceneDamage(900_002, 300, 1802520, 300, 6_500, 13);
            frame.Review.BuiltAt -= 1_000;
            main.RefreshCombatStatsForTesting();
            Assert.Equal("800", TakenInAll());
            services.Controller.SetShown(true);
            Assert.Equal("1.1k", TakenInAll());

            Cross(frame).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            Assert.Equal([all], services.Controller.Windows);
            Assert.NotSame(frame.Review, services.Open(allPulls: false).Review);

            string TakenInAll() => frame.Review.Top[3].Cells[0].Value;
        });
    }

    // With its sides switched a table can be too wide for the room beside the meter: the frame then lies over it, grows there with
    // its fight up to 92 % of the screen, and is back beside the meter once it's narrow again, also if it opened like that. One
    // dragged elsewhere goes back there. Another colour neither moves nor sizes it, though this table is higher than the screen
    // as well.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_Review_Too_Wide_For_The_Screen_Comes_Back_Beside_The_Meter(bool atLeft)
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new PopOutServices();
            var fixture = services.Fixture;
            var meter = services.ShowMeter(atLeft);
            var area = meter.Screens.ScreenFromWindow(meter)!.WorkingArea;
            // Off the edge, so that the widest frame has no room beside it on either side.
            meter.Position = meter.Position.WithX(meter.Position.X + (atLeft ? area.Width : -area.Width) / 10);
            fixture.AppendSceneBossFocus(900_002, "Scene Boss", 50_000, 50_000, 4_500);
            fixture.AppendSceneDamage(300, 900_002, 11000010, 1_000, 5_000, 3);
            // As many columns as 92 % of the screen has room for, four of them not an attack's.
            var attacks = (int)((area.Width * 0.92 / meter.DesktopScaling - 194) / 84) - 4;
            for (var i = 0; i < attacks; i++)
                fixture.AppendSceneDamage(900_002, 300, 1_990_101 + i, 100, 5_500, 4 + i);
            fixture.ViewModel.RefreshCombatStatsForTesting();
            var (at, frame) = (Rect(meter), services.Open(allPulls: false));
            try
            {
                IsBeside();
                Switch();
                var over = Rect(frame);
                Assert.True(atLeft ? over.X < at.X + at.Width : over.X + over.Width > at.X, $"{over} beside {at}");
                for (var i = attacks; i < Math.Max(area.Width / 84, area.Height / 22) / meter.DesktopScaling; i++)
                    fixture.AppendSceneDamage(900_002, 300, 1_990_101 + i, 100, 5_600, 4 + i);
                frame.Review!.BuiltAt -= 1_000;
                fixture.ViewModel.RefreshCombatStatsForTesting();
                Dispatcher.UIThread.RunJobs();
                var wide = Rect(frame);
                Assert.True(wide.Width > over.Width, $"{wide} from {over}");
                Assert.InRange(wide.Width, area.Width * 0.92 - 2, area.Width * 0.92 + 2);
                Assert.True(wide.X >= area.X && wide.X + wide.Width <= area.Right, $"{wide} in {area}");

                Switch();
                IsBeside();
                var beside = Rect(frame);
                frame.Review.ByDamage = true;
                Dispatcher.UIThread.RunJobs();
                IsAt(beside, frame);

                Switch();
                IsAt(wide, frame);
                frame.Close();
                Dispatcher.UIThread.RunJobs();
                frame = services.Open(allPulls: false);
                Assert.True(frame.Review!.PlayersDown);
                IsAt(wide, frame);
                Switch();
                IsAt(beside, frame);

                frame.Position = new PixelPoint(area.X + 40, area.Y);
                Switch();
                Switch();
                IsAt((area.X + 40, area.Y, beside.Width, beside.Height), frame);
            }
            finally
            {
                // The tests share the settings these are kept in.
                (frame.Review!.PlayersDown, frame.Review.ByDamage) = (false, false);
            }

            void Switch()
            {
                frame.Review!.SwitchSidesCommand.Execute(null);
                Dispatcher.UIThread.RunJobs();
            }

            void IsBeside()
            {
                var now = Rect(frame);
                Assert.InRange(atLeft ? now.X - at.X - at.Width : now.X + now.Width - at.X, -1, 1);
            }
        });
    }

    // The choices above the table: the list's four colours, also once the language changes, and by deaths or by damage, the one
    // clicked. Made narrower than its table, what the rows are about stays in place as it's scrolled sideways, and the
    // cells end where it does.
    [Fact]
    public void A_Review_Is_Coloured_As_Chosen_And_Its_Names_Stay()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new PopOutServices();
            var fixture = services.Fixture;
            services.ShowMeter(atLeft: true);
            fixture.AppendSceneBossFocus(900_002, "Scene Boss", 50_000, 50_000, 4_500);
            fixture.AppendSceneDamage(300, 900_002, 11000010, 1_000, 5_000, 3);
            for (var i = 0; i < 9; i++)
                fixture.AppendSceneDamage(900_002, 300, 1_990_001 + i, 100, 5_500, 5 + i);
            fixture.ViewModel.RefreshCombatStatsForTesting();
            var frame = services.Open(allPulls: false);
            var (review, view) = (frame.Review!, Assert.Single(frame.GetVisualDescendants().OfType<BossReviewView>()));
            var language = Ioc.Default.GetRequiredService<LanguageService>();
            try
            {
                var list = Assert.Single(view.GetVisualDescendants().OfType<ComboBox>());
                Assert.Equal((4, 0), (list.ItemCount, list.SelectedIndex));
                list.SelectedIndex = (int)BossReviewColours.MapPerAttack;
                Dispatcher.UIThread.RunJobs();
                Assert.Equal((2, true), (review.ColourIndex, review.IsMap));
                foreach (var code in new[] { LanguageService.English, LanguageService.German })
                {
                    language.SetLanguage(code);
                    Dispatcher.UIThread.RunJobs();
                    Assert.Contains(list.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == services.Localization["BossReview_MapPerAttack"]);
                }

                var tabs = view.GetVisualDescendants().OfType<ToggleButton>().Where(static tab => tab.Classes.Contains("DetailDirectionTab")).ToArray();
                Assert.Equal([true, false], tabs.Select(static tab => tab.IsChecked));
                foreach (var (tab, byDamage) in new[] { (tabs[0], false), (tabs[1], true), (tabs[1], true), (tabs[0], false) })
                {
                    ControlAutomationPeer.CreatePeerForElement(tab).GetProvider<IToggleProvider>()!.Toggle();
                    Dispatcher.UIThread.RunJobs();
                    Assert.Equal((byDamage, !byDamage, byDamage), (review.ByDamage, tabs[0].IsChecked, tabs[1].IsChecked));
                }

                review.SwitchSidesCommand.Execute(null);
                Dispatcher.UIThread.RunJobs();
                frame.Width = 500;
                Dispatcher.UIThread.RunJobs();
                var player = Assert.Single(view.GetVisualDescendants().OfType<PcDisplay>(), static player => player.EntityId == 300);
                var across = view.GetVisualDescendants().OfType<ScrollViewer>().First(static scroll => scroll.Extent.Width > scroll.Viewport.Width + 1);
                var (place, first) = (player.TranslatePoint(default, view), Cells()[0].TranslatePoint(default, view)!.Value.X);
                across.Offset = new Vector(200, 0);
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(place, player.TranslatePoint(default, view));
                Assert.Equal(first - 200, Cells()[0].TranslatePoint(default, view)!.Value.X, 1.0);
                // Cut off at 200 px, where the names end.
                Assert.All(Cells(), static cells => Assert.Equal(200, cells.Clip!.Bounds.X));
                across.Offset = default;
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(place, player.TranslatePoint(default, view));
                Assert.All(Cells(), static cells => Assert.Null(cells.Clip));

                ItemsControl[] Cells() => [.. view.GetVisualDescendants().OfType<Border>().Where(static row => row.Classes.Contains("ReviewRow"))
                    .Select(static row => row.GetVisualDescendants().OfType<ItemsControl>().First())];
            }
            finally
            {
                // The tests share the settings these are kept in.
                (review.PlayersDown, review.ColourIndex, review.ByDamage) = (false, 0, false);
                language.SetLanguage(LanguageService.TraditionalChinese);
            }
        });
    }

    // There and as big, within a pixel.
    private static void IsAt((int X, int Y, int Width, int Height) place, Window frame)
    {
        var now = Rect(frame);
        Assert.True(Math.Abs(now.X - place.X) <= 1 && Math.Abs(now.Y - place.Y) <= 1 && Math.Abs(now.Width - place.Width) <= 1 && Math.Abs(now.Height - place.Height) <= 1, $"{now}, not {place}");
    }

    // Nothing in it needs to be scrolled.
    private static void ShowsWhole(BossReviewView view) => Assert.All(view.GetVisualDescendants().OfType<ScrollViewer>(), static scroll =>
        Assert.True(scroll.Extent.Width <= scroll.Viewport.Width + 1 && scroll.Extent.Height <= scroll.Viewport.Height + 1, $"{scroll.Extent} in {scroll.Viewport}"));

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
            Controller = new DetailsPopOutWindowController(Fixture.ViewModel, UiScale, Ioc.Default.GetRequiredService<BossMechanics>);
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

        // The review of the boss fight the meter shows, as its title bar's menu opens it.
        public DetailsPopOutWindow Open(bool allPulls)
        {
            var window = Controller.Open(Fixture.ViewModel.ReviewTargetOf(Fixture.ViewModel.CurrentBossFight, allPulls)!, _meter!);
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
