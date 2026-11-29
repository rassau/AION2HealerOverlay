using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Cloris.Aion2Flow.Assets.Icons;
using Cloris.Aion2Flow.Capture;
using Cloris.Aion2Flow.SceneRuntime.Archive;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Hotkeys;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.ViewModels;
using Cloris.Aion2Flow.Views;

namespace Cloris.Aion2Flow.Tests.App;

// The fight graphs' grip sets the frame's height, the same on every tab (FightGraphsHeight); the frame grows downward from
// its top edge or upward from its bottom right corner (FightGraphsGrowsUp), kept with the kind of corner its place is, and
// never runs past the screen's working area. Small frames (CI's screen is 1024x768): the overview off, the graphs folded,
// with the overlay's focus (the folded graphs' heads show then).
[Collection(AvaloniaTestCollection.Name)]
public sealed partial class FightGraphsGripTests
{
    private const uint WmEnterSizeMove = 0x0231;
    private const uint WmExitSizeMove = 0x0232;
    private const uint SwpNoMoveNoZOrderNoActivate = 0x0002 | 0x0004 | 0x0010;

    // Growing downward: the bottom right grip (the top left one hidden) drags the height, which the banner, the focus, the
    // tabs and a fold and unfold leave as it is; neither moves the frame nor folds it. Without the overlay's focus the grip
    // keeps its room but can't be seen or hit; minimized it's gone. A double-click makes the height automatic again: the
    // frame follows its banner again.
    [Fact]
    public void Growing_Downward_The_Grip_Sets_A_Height_Kept_On_Every_Tab()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var frame = new Frame();
            var (window, settings) = (frame.Open(), frame.Settings);
            var area = window.Screens.Primary!.WorkingArea;
            window.Position = new PixelPoint(area.X + 40, area.Y + 40);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal((true, false), (window.BottomGrip.IsEffectivelyVisible, window.TopGrip.IsEffectivelyVisible));
            Assert.Equal((1d, true), (window.BottomGrip.Opacity, window.BottomGrip.IsHitTestVisible));
            Assert.Equal(3, window.GetVisualDescendants().OfType<Button>().Count(static button => button.Classes.Contains("FightGraphsChrome")));
            var (start, at) = (window.ClientSize.Height, window.Position);

            var press = RotationExplorerWindowTests.Drag(window, window.BottomGrip, new Vector(0, 60));
            Dispatcher.UIThread.RunJobs();
            Assert.True(press.Handled);
            Assert.InRange((double)settings.FightGraphsHeight, start + 59, start + 61);
            Assert.Equal(settings.FightGraphsHeight, new SettingsService(frame.SettingsService.FilePath).Current.FightGraphsHeight);
            Assert.InRange(window.ClientSize.Height, settings.FightGraphsHeight - 1, settings.FightGraphsHeight + 1);
            Assert.Equal((at, false), (window.Position, settings.IsMinimized(SettingsFlyoutViewModel.FightGraphsKey)));
            var set = window.ClientSize.Height;

            frame.Graphs.BannerText = "★ First complete kill of the boss: kept as your best pull.";
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(set, window.ClientSize.Height);
            window.SetAppFocusPresentation(false);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(set, window.ClientSize.Height);
            Assert.Equal((0d, false), (window.BottomGrip.Opacity, window.BottomGrip.IsHitTestVisible));
            window.SetAppFocusPresentation(true);
            // On no tab does the grip cover a button, a box or a list (the runs' scroll bars run down the right edge).
            Rect In(Control control) => new(control.TranslatePoint(default, window)!.Value, control.Bounds.Size);
            foreach (var tab in (FightGraphsTab[])[FightGraphsTab.Compare, FightGraphsTab.Best, FightGraphsTab.Stored, FightGraphsTab.Fight])
            {
                frame.Graphs.Tab = tab;
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(set, window.ClientSize.Height);
                Assert.DoesNotContain(window.GetVisualDescendants().OfType<Control>(), control => control is Button or ToggleButton or CheckBox or ComboBox or ScrollViewer
                    && control.IsEffectivelyVisible && In(control).Intersects(In(window.BottomGrip)));
            }

            settings.ToggleMinimized(SettingsFlyoutViewModel.FightGraphsKey);
            Dispatcher.UIThread.RunJobs();
            Assert.True(window.ClientSize.Height < 60, $"{window.ClientSize.Height}: just the title line");
            Assert.False(window.BottomGrip.IsEffectivelyVisible);
            settings.ToggleMinimized(SettingsFlyoutViewModel.FightGraphsKey);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal((set, at), (window.ClientSize.Height, window.Position));

            Press(window, window.BottomGrip, clickCount: 2);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(0, settings.FightGraphsHeight);
            var withBanner = window.ClientSize.Height;
            frame.Graphs.BannerText = null;
            Dispatcher.UIThread.RunJobs();
            Assert.True(window.ClientSize.Height < withBanner - 20, $"{window.ClientSize.Height} after {withBanner}");
        });
    }

    // Growing upward: the top left grip (the bottom right one hidden), and the bottom right corner stays through the banner
    // (automatic height), the focus showing and hiding the folded graphs' heads, a drag of the grip and a fold and unfold
    // (the minimized frame is less than Windows' least height). A size Windows' move loop puts back is left as it is (the
    // drag of the title line moves the frame meanwhile). The press that brought the overlay to the front from the game is
    // the title line's there too. A larger scale widens it to the left, though not off the working area.
    [Fact]
    public void Growing_Upward_The_Frame_Keeps_Its_Bottom_Right_Corner()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var frame = new Frame(growsUp: true);
            var (window, settings) = (frame.Open(), frame.Settings);
            var area = window.Screens.Primary!.WorkingArea;
            window.Position = new PixelPoint(area.X + 40, area.Bottom - 40 - Rect(window).Height);
            Dispatcher.UIThread.RunJobs();
            var (right, bottom) = (Rect(window).Right, Rect(window).Bottom);
            Assert.Equal((area.X + 40 + Rect(window).Width, area.Bottom - 40), (right, bottom));
            Assert.Equal((false, true), (window.BottomGrip.IsEffectivelyVisible, window.TopGrip.IsEffectivelyVisible));
            var start = window.ClientSize.Height;
            void CornerStays(string when)
            {
                Dispatcher.UIThread.RunJobs();
                Assert.True((right, bottom) == (Rect(window).Right, Rect(window).Bottom), $"{when}: {Rect(window)}, not ending at {right},{bottom}");
            }

            frame.Graphs.BannerText = "★ First complete kill of the boss: kept as your best pull.";
            CornerStays("the banner");
            Assert.True(window.ClientSize.Height > start + 20);
            window.SetAppFocusPresentation(false);
            CornerStays("the game's focus");
            Assert.True(window.ClientSize.Height < start - 20, "the folded graphs' heads hidden");
            window.SetAppFocusPresentation(true);
            CornerStays("the overlay's focus");

            // In Windows' move loop: the size put back keeps the top left corner, as Windows sends it.
            var before = Rect(window);
            var hwnd = window.TryGetPlatformHandle()!.Handle;
            SendMessage(hwnd, WmEnterSizeMove, 0, 0);
            SetWindowPos(hwnd, 0, 0, 0, before.Width, before.Height - 40, SwpNoMoveNoZOrderNoActivate);
            var inLoop = Rect(window);
            SendMessage(hwnd, WmExitSizeMove, 0, 0);
            Assert.Equal((before.X, before.Y, before.Bottom - 40), (inLoop.X, inLoop.Y, inLoop.Bottom));
            WindowDrag.SizeToContentAgain(window, SizeToContent.Height);
            (right, bottom) = (inLoop.Right, inLoop.Bottom);
            CornerStays("its size after the loop");

            var height = window.ClientSize.Height;
            var press = RotationExplorerWindowTests.Drag(window, window.TopGrip, new Vector(0, -60));
            CornerStays("the grip's drag");
            Assert.True(press.Handled);
            Assert.InRange((double)settings.FightGraphsHeight, height + 59, height + 61);
            Assert.InRange(window.ClientSize.Height, settings.FightGraphsHeight - 1, settings.FightGraphsHeight + 1);
            settings.ToggleMinimized(SettingsFlyoutViewModel.FightGraphsKey);
            CornerStays("the fold");
            Assert.False(window.TopGrip.IsEffectivelyVisible);
            settings.ToggleMinimized(SettingsFlyoutViewModel.FightGraphsKey);
            CornerStays("the unfold");
            Assert.InRange(window.ClientSize.Height, settings.FightGraphsHeight - 1, settings.FightGraphsHeight + 1);

            // WM_MOUSEACTIVATE with the game in front, then the button-down: the title line takes the press (a drag moves
            // the frame, the release folds nothing); the next press with the overlay's focus is the grip's.
            var focusPress = FocusPress.Of(window);
            focusPress.Message(0x0021, static () => false);
            focusPress.Message(0x0201, static () => true);
            var pointer = Press(window, window.TopGrip);
            Assert.Same(window.TitleLine, pointer.Captured);
            window.TitleLine.RaiseEvent(new PointerReleasedEventArgs(window.TitleLine, pointer, window, default, 1,
                new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.LeftButtonReleased), KeyModifiers.None, MouseButton.Left));
            Assert.False(settings.IsMinimized(SettingsFlyoutViewModel.FightGraphsKey));
            focusPress.Message(0x0201, static () => true);
            pointer = Press(window, window.TopGrip);
            Assert.Same(window.TopGrip, pointer.Captured);
            pointer.Capture(null);

            // A larger scale widens it to the left, its left edge kept on the working area: its right edge goes along.
            window.Position = new PixelPoint(area.X + 10, window.Position.Y);
            Dispatcher.UIThread.RunJobs();
            var width = Rect(window).Width;
            settings.FightGraphsScalePercent = 120;
            settings.SaveOverlayOpacity();
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(area.X, Rect(window).X);
            Assert.InRange(Rect(window).Width, width * 1.2 - 1, width * 1.2 + 1);
        });
    }

    // Switched the other way while open, the frame stays where it is and its place is kept as the other corner. Closed
    // (Alt+F4 leaves the frame on) and switched back meanwhile, it opens where it was by the kind of corner kept with its
    // place, which is kept anew as the other kind; either way round, under a height from the grip and with automatic height
    // (it opens with its focus look, as the controller shows it, so the folded graphs' heads count). A place partly past a
    // screen's edge (its corner off it, the one across from it on it) is used; one on no screen (a screen since gone) isn't.
    [Theory]
    [InlineData(300)]
    [InlineData(0)]
    public void A_Direction_Switch_Leaves_The_Frame_Where_It_Is_Also_While_It_Is_Closed(int height)
    {
        AvaloniaTestHost.Run(() =>
        {
            using var frame = new Frame();
            frame.Settings.FightGraphsHeight = height;
            var (window, settings) = (frame.Open(), frame.Settings);
            var area = window.Screens.Primary!.WorkingArea;
            window.Position = new PixelPoint(area.X + 60, area.Y + 60);
            Dispatcher.UIThread.RunJobs();
            var place = Rect(window);
            System.Drawing.Point? Saved(bool bottomRight)
            {
                var saved = frame.SettingsService.Current;
                Assert.Equal(bottomRight, saved.FightGraphsBottomCorner);
                return saved.FightGraphsPosition;
            }

            settings.FightGraphsGrowsUp = true;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(place, Rect(window));
            Assert.Equal(new System.Drawing.Point(place.Right, place.Bottom), Saved(bottomRight: true));

            foreach (var growsUp in (bool[])[false, true])
            {
                // Closed where its place is kept already: the settings aren't saved again.
                var saves = 0;
                EventHandler saved = (_, _) => saves++;
                frame.SettingsService.Changed += saved;
                window.Close();
                Dispatcher.UIThread.RunJobs();
                frame.SettingsService.Changed -= saved;
                Assert.Equal(0, saves);
                settings.FightGraphsGrowsUp = growsUp;
                Assert.Equal(new System.Drawing.Point(growsUp ? place.X : place.Right, growsUp ? place.Y : place.Bottom), Saved(bottomRight: !growsUp));
                window = frame.Open();
                Assert.Equal(place, Rect(window));
                Assert.Equal(new System.Drawing.Point(growsUp ? place.Right : place.X, growsUp ? place.Bottom : place.Y), Saved(bottomRight: growsUp));
            }

            var kept = frame.SettingsService.Current.FightGraphsPosition;
            settings.IsOnScreen = corner => corner != kept;
            window = frame.Open();
            Assert.Equal(place, Rect(window));
            settings.IsOnScreen = static _ => false;
            window = frame.Open();
            Assert.NotEqual(place.Position, Rect(window).Position);
        });
    }

    // A corner of the other kind (kept while the frame grew the other way: closed and switched since, or a scene's) places
    // it as tall as it was there, cut to the room from that corner, however tall what it shows (the overview and every graph
    // open, automatic height): its title line never above the working area, its bottom edge never below it, and from there
    // it grows into the room on its other side. Closed or open alike.
    [Fact]
    public void A_Corner_Of_The_Other_Kind_Keeps_The_Frame_On_The_Screen()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var frame = new Frame(small: false);
            var (window, settings) = (frame.Open(), frame.Settings);
            var area = window.Screens.Primary!.WorkingArea;
            var width = Rect(window).Width;
            void Keep(int x, int y, bool bottomRight) =>
                frame.SettingsService.Update(saved => (saved.FightGraphsPosition, saved.FightGraphsBottomCorner) = (new System.Drawing.Point(x, y), bottomRight));
            (System.Drawing.Point?, bool) Saved() => (frame.SettingsService.Current.FightGraphsPosition, frame.SettingsService.Current.FightGraphsBottomCorner);

            // Its bottom edge kept 300 px below the working area's top, opened growing downward: its title line at the top.
            window.Close();
            Keep(area.X + 40 + width, area.Y + 300, bottomRight: true);
            window = frame.Open();
            Assert.Equal(area.X + 40, Rect(window).X);
            Assert.InRange(Rect(window).Y, area.Y, area.Y + 1);
            Assert.InRange(Rect(window).Bottom, area.Y + 300, area.Bottom);
            Assert.Equal((new System.Drawing.Point(Rect(window).X, Rect(window).Y), false), Saved());

            // Its top edge kept 300 px above the working area's bottom, opened growing upward: its bottom edge at the bottom.
            window.Close();
            Keep(area.X + 40, area.Bottom - 300, bottomRight: false);
            settings.FightGraphsGrowsUp = true;
            window = frame.Open();
            Assert.Equal(area.X + 40 + width, Rect(window).Right);
            Assert.InRange(Rect(window).Bottom, area.Bottom - 1, area.Bottom);
            Assert.InRange(Rect(window).Y, area.Y, area.Bottom - 300);
            Assert.Equal((new System.Drawing.Point(Rect(window).Right, Rect(window).Bottom), true), Saved());

            // Open, a scene's corner of the other kind: the same, either way.
            settings.ApplyFrames(Scene(area.X + 60, area.Bottom - 300, bottomRight: false));
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(area.X + 60 + width, Rect(window).Right);
            Assert.InRange(Rect(window).Bottom, area.Bottom - 1, area.Bottom);
            Assert.InRange(Rect(window).Y, area.Y, area.Bottom - 300);
            Assert.Equal((new System.Drawing.Point(Rect(window).Right, Rect(window).Bottom), true), Saved());
            settings.FightGraphsGrowsUp = false;
            settings.ApplyFrames(Scene(area.X + 60 + width, area.Y + 300, bottomRight: true));
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(area.X + 60, Rect(window).X);
            Assert.InRange(Rect(window).Y, area.Y, area.Y + 1);
            Assert.InRange(Rect(window).Bottom, area.Y + 300, area.Bottom);
            Assert.Equal((new System.Drawing.Point(Rect(window).X, Rect(window).Y), false), Saved());
        });
    }

    // Under a low height the curves and options right of the graphs scroll too (the overview on, the graphs open), ending
    // above the grip: their last option can be scrolled into view, and on no tab does a list run under the grip.
    [Fact]
    public void Under_A_Low_Height_The_Legends_Scroll_Clear_Of_The_Grip()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var frame = new Frame(small: false);
            var (window, settings) = (frame.Open(), frame.Settings);
            var area = window.Screens.Primary!.WorkingArea;
            window.Position = new PixelPoint(area.X + 40, area.Y + 20);
            settings.FightGraphsHeight = 330;
            Dispatcher.UIThread.RunJobs();
            Rect In(Control control) => new(control.TranslatePoint(default, window)!.Value, control.Bounds.Size);
            var legends = window.GetVisualDescendants().OfType<ScrollViewer>().Single(static viewer => viewer.Classes.Contains("FightGraphsLegends") && viewer.IsEffectivelyVisible);
            Assert.True(legends.Extent.Height > legends.Viewport.Height + 20, $"{legends.Extent.Height} in {legends.Viewport.Height}");
            legends.Offset = new Vector(0, legends.Extent.Height);
            Dispatcher.UIThread.RunJobs();
            var last = legends.GetVisualDescendants().OfType<CheckBox>().Last(static box => box.IsEffectivelyVisible);
            Assert.InRange(In(last).Bottom, In(legends).Top, In(legends).Bottom + 0.5);
            foreach (var tab in (FightGraphsTab[])[FightGraphsTab.Compare, FightGraphsTab.Best, FightGraphsTab.Stored, FightGraphsTab.Fight])
            {
                frame.Graphs.Tab = tab;
                Dispatcher.UIThread.RunJobs();
                Assert.DoesNotContain(window.GetVisualDescendants().OfType<ScrollViewer>(), viewer => viewer.IsEffectivelyVisible && In(viewer).Intersects(In(window.BottomGrip)));
            }
        });
    }

    // Growing downward the frame ends at the working area's bottom, growing upward at its top, its own height (the overview
    // and every graph open) and a height set by the grip alike: what doesn't fit scrolls.
    [Fact]
    public void The_Frame_Stays_On_The_Screen_Growing_Either_Way()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var frame = new Frame(small: false);
            var (window, settings) = (frame.Open(), frame.Settings);
            var area = window.Screens.Primary!.WorkingArea;
            window.Position = new PixelPoint(area.X + 40, area.Bottom - 300);
            Dispatcher.UIThread.RunJobs();
            foreach (var height in (int[])[0, 2_000])
            {
                settings.FightGraphsHeight = height;
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(area.Bottom - 300, Rect(window).Y);
                Assert.InRange(Rect(window).Bottom, area.Bottom - 1, area.Bottom);
            }

            settings.FightGraphsGrowsUp = true;
            window.Position = new PixelPoint(area.X + 40, area.Y + 300 - Rect(window).Height);
            foreach (var height in (int[])[2_000, 0])
            {
                settings.FightGraphsHeight = height;
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(area.Y + 300, Rect(window).Bottom);
                Assert.InRange(Rect(window).Y, area.Y, area.Y + 1);
            }
        });
    }

    // Without a place of its own (the first time, or one on a screen since gone) the frame starts where it's shown, moved
    // onto the working area: shown with its title line above the screen (CenterOwner keeps only a frame that fits), it comes
    // down to the working area's top, no taller than the room there, and keeps that place as the corner it grows from.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Without_A_Place_It_Starts_On_The_Working_Area(bool growsUp)
    {
        AvaloniaTestHost.Run(() =>
        {
            using var frame = new Frame(growsUp);
            var area = frame.Open().Screens.Primary!.WorkingArea;
            // Its place forgotten once the first frame has closed (and kept its place), as it's shown.
            var window = frame.Open(shown =>
            {
                frame.SettingsService.Update(static s => s.FightGraphsPosition = null);
                (shown.WindowStartupLocation, shown.Position) = (WindowStartupLocation.Manual, new PixelPoint(area.X + 40, area.Y - 200));
            });
            var rect = Rect(window);
            Assert.Equal((area.X + 40, area.Y), (rect.X, rect.Y));
            Assert.True(rect.Bottom <= area.Bottom, $"{rect} on {area}");
            var (saved, kept) = (frame.SettingsService.Current, growsUp ? (X: rect.Right, Y: rect.Bottom) : (X: rect.X, Y: rect.Y));
            Assert.Equal(growsUp, saved.FightGraphsBottomCorner);
            Assert.InRange(saved.FightGraphsPosition!.Value.X, kept.X - 1, kept.X + 1);
            Assert.InRange(saved.FightGraphsPosition!.Value.Y, kept.Y - 1, kept.Y + 1);
        });
    }

    // Moved off every screen (or on a screen since gone), the frame stays there as it is, no taller than the working area:
    // its room counted there, it grew to its own height (the overview and every graph open, at 120 % taller than the
    // screen), and Windows put it back onto the screen as Avalonia resized it, under the cursor (CI's 1024x768 screen).
    [Fact]
    public void Off_The_Screen_The_Frame_Stays_There_No_Taller_Than_The_Working_Area()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var frame = new Frame(small: false);
            var (window, settings) = (frame.Open(), frame.Settings);
            var area = window.Screens.Primary!.WorkingArea;
            settings.FightGraphsScalePercent = 120;
            settings.SaveOverlayOpacity();
            Dispatcher.UIThread.RunJobs();
            var off = new PixelPoint(-30_000, -30_000);
            window.Position = off;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(off, window.Position);
            Assert.True(Rect(window).Height <= area.Height, $"{Rect(window)} on {area}");
        });
    }

    // The runs tables: as tall as their rows up to 420 with automatic height; under a height from the grip they take what's
    // left of it, past 420 too, and scroll to their last row.
    [Fact]
    public void Under_A_Height_The_Runs_Take_What_Is_Left_And_Scroll()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var frame = new Frame(runs: true);
            var (window, settings) = (frame.Open(), frame.Settings);
            var area = window.Screens.Primary!.WorkingArea;
            window.Position = new PixelPoint(area.X + 40, area.Y + 20);
            frame.Graphs.Tab = FightGraphsTab.Stored;
            Dispatcher.UIThread.RunJobs();
            var runs = frame.Graphs.Runs!;
            var run = new BestRun { Boss = "Abcd", At = DateTimeOffset.Now, Milliseconds = 90_000, Custom = true };
            for (var row = 0; row < 40; row++)
                runs.StoredRows.Add(new FightRunRow(runs, run, run.Boss, [], highlight: false, canTick: true));
            Dispatcher.UIThread.RunJobs();
            var list = window.GetVisualDescendants().OfType<ScrollViewer>().Single(static viewer => viewer.Classes.Contains("FightRunsList") && viewer.IsEffectivelyVisible);
            Assert.Equal(420, list.Bounds.Height);

            settings.FightGraphsHeight = 300;
            Dispatcher.UIThread.RunJobs();
            Assert.InRange(list.Bounds.Height, 100, 200);
            list.Offset = new Vector(0, list.Extent.Height);
            Dispatcher.UIThread.RunJobs();
            var last = list.GetVisualDescendants().OfType<Border>().Last(static border => border.Classes.Contains("FightRunRow"));
            var end = last.TranslatePoint(new Point(0, last.Bounds.Height), list)!.Value.Y;
            Assert.InRange(end, list.Bounds.Height - 1, list.Bounds.Height + 1);

            settings.FightGraphsHeight = 600;
            Dispatcher.UIThread.RunJobs();
            Assert.True(list.Bounds.Height > 420, $"{list.Bounds.Height}");
        });
    }

    // A left press in the middle of the target, as the mouse sends it; its pointer.
    private static Pointer Press(Window window, Control target, int clickCount = 1)
    {
        var pointer = new Pointer(Pointer.GetNextFreeId(), PointerType.Mouse, true);
        var at = target.TranslatePoint(new Point(target.Bounds.Width / 2, target.Bounds.Height / 2), window)!.Value;
        target.RaiseEvent(new PointerPressedEventArgs(target, pointer, window, at, 0,
            new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed), KeyModifiers.None, clickCount));
        return pointer;
    }

    // A scene with the fight graphs open at a corner of either kind.
    private static FrameScene Scene(int x, int y, bool bottomRight) => new()
    {
        Frames = { [SettingsFlyoutViewModel.FightGraphsKey] = new SceneFrame { Position = new System.Drawing.Point(x, y), BottomCorner = bottomRight } }
    };

    // The window's rectangle on the screen, in pixels.
    private static PixelRect Rect(Window window)
    {
        Assert.True(GetWindowRect(window.TryGetPlatformHandle()!.Handle, out var rect));
        return new PixelRect(rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top);
    }

    // The frame's services over an empty live scene, with settings of its own (and with runs, an empty run store); each Open
    // a frame anew, as the controller makes one (the last one is closed with the rest).
    private sealed class Frame : IDisposable
    {
        private readonly IconGeometries _icons = new();
        private readonly LocalizationService _localization;
        private readonly LanguageService _language = new();
        private readonly ProcessForegroundWatcher _watcher = new();
        private readonly UiScaleService _uiScale;
        private readonly PlayerNameDisplayService _names;
        private readonly MainViewModel _main;
        private readonly BestRunRecorder? _runs;
        private readonly GameResourceService _resources;
        private readonly string _runsFolder = Path.Combine(Path.GetTempPath(), $"aion2flow-graphs-{Guid.NewGuid():N}");
        private readonly bool _small;
        private FightGraphsWindow? _window;

        public Frame(bool growsUp = false, bool small = true, bool runs = false)
        {
            (_localization, _) = ViewTestServices.Get();
            Application.Current!.Resources.MergedDictionaries.Add(_icons);
            SettingsService = new SettingsService(Path.Combine(Path.GetTempPath(), $"aion2flow-graphs-{Guid.NewGuid():N}.json"));
            _uiScale = new UiScaleService(SettingsService);
            _names = new PlayerNameDisplayService(SettingsService, _localization);
            Settings = new SettingsFlyoutViewModel(_localization, _language, SettingsService, _names, _uiScale, new AppUpdateService(), _watcher, new GlobalHotkeyService());
            var capture = new WinDivertCaptureService(new ProcessPortDiscoveryService());
            capture.Scene.Reset(DateTimeOffset.Now);
            var frameBatch = new UiFrameBatchService();
            _resources = new GameResourceService(_language);
            _main = new MainViewModel(capture, new ProcessPortDiscoveryService(), _language, _resources, new EncounterArchiveService(),
                new CombatantDetailsFlyoutViewModel(_localization, frameBatch), _localization, Settings, frameBatch);
            _runs = runs ? new BestRunRecorder(new BestRunStore(_runsFolder), capture.Scene, _resources) : null;
            (_small, Settings.FightGraphsGrowsUp) = (small, growsUp);
            Settings.FightGraphsShowOverview = !small;
        }

        public SettingsService SettingsService { get; }

        public SettingsFlyoutViewModel Settings { get; }

        public FightGraphsViewModel Graphs => _window!.DataContext;

        // Shown with the overlay's focus as the controller shows it (its look first, so it opens as tall as it shows), no frame
        // ticks (no refresh that finds no pull).
        public FightGraphsWindow Open(Action<FightGraphsWindow>? beforeShow = null)
        {
            _window?.Close();
            var graphs = new FightGraphsViewModel(_main, Settings, _names, SettingsService, _runs, _runs is null ? null : _resources);
            foreach (var graph in graphs.Graphs)
                graph.IsFolded = _small;
            var frameClock = new AvaloniaFrameClockService();
            _window = new FightGraphsWindow(frameClock, _uiScale, SettingsService) { DataContext = graphs };
            beforeShow?.Invoke(_window);
            _window.SetAppFocusPresentation(true);
            _window.Show();
            Dispatcher.UIThread.RunJobs();
            frameClock.Dispose();
            _window.SetAppFocusPresentation(true);
            Dispatcher.UIThread.RunJobs();
            return _window;
        }

        public void Dispose()
        {
            _window?.Close();
            Dispatcher.UIThread.RunJobs();
            _uiScale.Dispose();
            _watcher.Dispose();
            Application.Current!.Resources.MergedDictionaries.Remove(_icons);
            File.Delete(SettingsService.FilePath);
            if (Directory.Exists(_runsFolder))
                Directory.Delete(_runsFolder, recursive: true);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowRect
    {
        public int Left, Top, Right, Bottom;
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetWindowRect(nint hwnd, out WindowRect rect);

    [LibraryImport("user32.dll", EntryPoint = "SendMessageW")]
    private static partial nint SendMessage(nint hwnd, uint message, nint wParam, nint lParam);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowPos(nint hwnd, nint insertAfter, int x, int y, int width, int height, uint flags);
}
