using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Cloris.Aion2Flow.Assets.Icons;
using Cloris.Aion2Flow.Capture;
using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Hotkeys;
using Cloris.Aion2Flow.Services.Overlay;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.Tests.Capture;
using Cloris.Aion2Flow.Tests.Support;
using Cloris.Aion2Flow.ViewModels;
using Cloris.Aion2Flow.Views;
using CommunityToolkit.Mvvm.DependencyInjection;

namespace Cloris.Aion2Flow.Tests.App;

// The windows of the frames "Battle royale" and "Leader board" (build 160, BattleRoyaleWindow) under a stand-in meter on the
// primary screen. Their clocks are stopped: the steps are the tests' (Step), with matches of their own. BattleRoyaleTests has what
// they tell.
[Collection(AvaloniaTestCollection.Name)]
public sealed class BattleRoyaleWindowTests
{
    private const long Began = 1_798_660_800_000;
    private const float Lower = 70_000;
    private static readonly OutlandMatch Opening = new(3, Began + 320_000, Began + 380_000, Players: 100, Left: 37);

    // On, with the game in focus and no match, nothing of the two is to be seen; with the overlay in focus their title, gear, eye,
    // cross and corner grip show, and a note on what they're for. In the waiting room the first one shows by itself, without its
    // title, the leader board only once the match is on. The level you're on and your own line are marked, whoever is out is dimmed
    // and has a gravestone, level and kills stand under their heads, and nothing is cut off. The first one's edge and the level's
    // line turn gold before the poison and red in it, the leader board's don't. Outside the match both are gone again. As the first
    // one can be moved it's as wide as it gets.
    [Fact]
    public void They_Show_By_Themselves_In_A_Match()
    {
        Run((meter, settings, _) =>
        {
            var (royale, board) = (TurnOn(meter, settings, isBoard: false), TurnOn(meter, settings, isBoard: true));
            BattleRoyaleWindow[] frames = [royale, board];
            Step(null);
            Assert.All(frames, static frame =>
            {
                Assert.Equal(0d, frame.Body.Opacity);
                Assert.Equal(5, Chrome(frame).Length);
                Assert.All(Chrome(frame), static part => Assert.Equal((0d, false), (part.Opacity, part.IsHitTestVisible)));
                frame.Classes.Set("interactive", true);
            });
            Step(null);
            Assert.All(frames, static frame =>
            {
                Assert.All(Chrome(frame), static part => Assert.True(part.Opacity > 0 && part.IsHitTestVisible));
                Assert.Equal((1d, true), (frame.Body.Opacity, frame.Note.IsEffectivelyVisible));
            });
            var movable = royale.Bounds.Width;
            Assert.All(frames, static frame => frame.Classes.Set("interactive", false));
            Assert.Equal((settings.Localization["BattleRoyale_Title"], settings.Localization["LeaderBoard_Title"]), (royale.TitleText.Text, board.TitleText.Text));

            Step(new OutlandMatch(Until: Began), -60);
            Assert.Equal((1d, 0d), (royale.Body.Opacity, board.Body.Opacity));

            OutlandTests.Kill(("Efgh", 3, 2_304), ("Mnop", 4, 1_301));
            OutlandTests.Kill(("Abcd", 6, 2_304), ("Efgh", 3, 2_304));
            Step(Opening, 340, Lower);
            Assert.Equal((1d, 1d, false, false), (royale.Body.Opacity, board.Body.Opacity, royale.Note.IsEffectivelyVisible, board.Note.IsEffectivelyVisible));
            Assert.All(frames, static frame => Assert.All(Chrome(frame), static part => Assert.Equal(0d, part.Opacity)));
            Assert.All(frames, AssertFits);
            var yours = Assert.Single(Marked(royale)).GetVisualDescendants().OfType<Grid>().Single();
            Assert.Equal(royale.Match.Lines[2], yours.DataContext);
            // As many kills each: the one still in the match comes first.
            Grid[] rows = [.. board.Board.GetVisualDescendants().OfType<Grid>().Where(static grid => grid.DataContext is LeaderBoardRow)];
            Assert.Equal([("Abcd", 1d, false), ("Efgh", 0.55, true)], rows.Select(static row => (((LeaderBoardRow)row.DataContext!).Name, row.Opacity, row.Children.OfType<Avalonia.Controls.Shapes.Path>().Single().IsVisible)));
            Assert.Equal(rows[0].DataContext, Assert.Single(Marked(board)).DataContext);
            var heads = board.Board.Children.OfType<Grid>().Single();
            Assert.All(rows, row => Assert.Equal(Ends(heads), Ends(row)));

            var (plain, white, quiet) = (royale.Body.BorderBrush, Colour(yours), board.Body.BorderBrush);
            Step(Opening, 355, Lower);
            var (gold, goldLine) = (royale.Body.BorderBrush, Colour(yours));
            Step(Opening with { Phase = 4, From = Began + 380_000, Until = Began + 560_000, Lower = 1, Hit = 1_346, HitAt = Began + 384_000 }, 385, Lower);
            Assert.Equal(3, ((IBrush?[])[plain, gold, royale.Body.BorderBrush]).Distinct().Count());
            Assert.Equal(3, ((IBrush?[])[white, goldLine, Colour(yours)]).Distinct().Count());
            Assert.Equal(quiet, board.Body.BorderBrush);
            Assert.All(frames, AssertFits);
            var poisoned = royale.Bounds.Width;
            Step(Opening with { Phase = 6, From = Began + 590_000, Until = Began + 680_000, Lower = 3, Middle = 2 }, 622, 100_000);
            Assert.True(Math.Max(poisoned, royale.Bounds.Width) <= movable, $"{poisoned}, then {royale.Bounds.Width}, {movable} while it can be moved");

            Step(null);
            Assert.Equal((0d, 0d), (royale.Body.Opacity, board.Body.Opacity));

            void Step(OutlandMatch? match, double second = 0, float? height = null)
            {
                foreach (var frame in frames)
                    BattleRoyaleWindowTests.Step(frame, match, second, height);
            }

            // Where a line's level and its kills end, in whole px.
            double[] Ends(Grid line) => [.. line.Children.OfType<TextBlock>().TakeLast(2).Select(text => Math.Round(text.TranslatePoint(new Point(text.Bounds.Width, 0), board.Board)!.Value.X))];
            static Control[] Chrome(BattleRoyaleWindow frame) => [.. frame.TitleLine.Children, frame.Grip];
            static Border[] Marked(BattleRoyaleWindow frame) => [.. frame.Body.GetVisualDescendants().OfType<Border>().Where(static border => border.Classes.Contains("yours") && border.Background is not null)];
            static IBrush? Colour(Grid line) => Assert.Single(line.Children.OfType<TextBlock>().Select(static text => text.Foreground).Distinct());
            static void AssertFits(BattleRoyaleWindow frame) => Assert.All(frame.Body.GetVisualDescendants().OfType<TextBlock>().Where(static text => text.IsEffectivelyVisible), text =>
            {
                var needs = Math.Max(text.DesiredSize.Width - text.Margin.Left - text.Margin.Right, text.TextLayout.WidthIncludingTrailingWhitespace);
                Assert.True(needs <= text.Bounds.Width + 0.5 && text.TranslatePoint(new Point(needs, 0), frame.Body)!.Value.X < frame.Body.Bounds.Width, $"{text.Text} needs {needs}, has {text.Bounds}, in {frame.Body.Bounds}");
            });
        });
    }

    // Off they aren't there. On, each opens by the meter, and again where it was; its cross turns it off, and so does Alt+F4.
    // Folded with its eye it keeps its width. Their feature has one switch: it closes both and brings both back. The gear of either
    // opens their tab, with the rows of both; size and rows count at once, and the corner grip sets the same size, which leaves the
    // frame where it is.
    [Fact]
    public void Each_Opens_While_It_Is_On_And_Both_Go_With_Their_Feature()
    {
        Run((meter, settings, settingsService) =>
        {
            Assert.Empty(meter.OwnedWindows);
            foreach (var isBoard in (bool[])[false, true])
            {
                var frame = TurnOn(meter, settings, isBoard);
                frame.Position += new PixelVector(40, 30);
                Dispatcher.UIThread.RunJobs();
                var place = frame.Position;
                frame.TitleLine.Children.OfType<Button>().Last().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                Assert.Equal((false, 0), (IsOn(isBoard), meter.OwnedWindows.Count));
                Assert.Equal(new System.Drawing.Point(place.X, place.Y), isBoard ? settingsService.Current.LeaderBoardPosition : settingsService.Current.BattleRoyalePosition);

                frame = TurnOn(meter, settings, isBoard);
                Assert.Equal(place, frame.Position);
                Step(frame, Opening, 340);
                var open = frame.Bounds.Size;
                var key = isBoard ? SettingsFlyoutViewModel.LeaderBoardKey : SettingsFlyoutViewModel.BattleRoyaleKey;
                settings.ToggleMinimized(key);
                Settle(frame);
                Assert.True(!frame.Body.IsEffectivelyVisible && frame.Bounds.Height < open.Height && Math.Abs(frame.Bounds.Width - open.Width) < 1, $"{frame.Bounds.Size} folded, {open} open");
                settings.ToggleMinimized(key);
                Settle(frame);
                Assert.Equal((true, open), (frame.Body.IsEffectivelyVisible, frame.Bounds.Size));

                foreach (var (share, percent) in ((double, int)[])[(0.2, 120), (9, 200), (-9, 50), (1, 100)])
                {
                    Assert.True(RotationExplorerWindowTests.Drag(frame, frame.Grip, new Vector(frame.Bounds.Width, frame.Bounds.Height) * share).Handled);
                    Step(frame, Opening, 340);
                    Settle(frame);
                    Assert.Equal((percent, place), (isBoard ? settingsService.Current.LeaderBoardScalePercent : settingsService.Current.BattleRoyaleScalePercent, frame.Position));
                    Assert.Equal(open.Width * percent / 100, frame.Bounds.Width, 3d);
                }

                settings.Tab = SettingsTab.General;
                frame.TitleLine.Children.OfType<Button>().First().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(SettingsTab.BattleRoyale, settings.Tab);

                // As Windows closes it.
                var closing = (Func<WindowCloseReason, bool>)frame.PlatformImpl!.GetType().GetProperty("Closing")!.GetValue(frame.PlatformImpl)!;
                Assert.False(closing(WindowCloseReason.WindowClosing));
                Dispatcher.UIThread.RunJobs();
                Assert.Equal((false, 0), (IsOn(isBoard), meter.OwnedWindows.Count));
            }

            TurnOn(meter, settings, isBoard: false);
            TurnOn(meter, settings, isBoard: true);
            settings.BattleRoyaleFeatureEnabled = false;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal((true, true, 0), (settings.BattleRoyaleEnabled, settings.LeaderBoardEnabled, meter.OwnedWindows.Count));
            settings.BattleRoyaleFeatureEnabled = true;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(2, meter.OwnedWindows.Count);

            var window = SettingsWindow.Open(settings);
            window.UpdateLayout();
            var view = window.GetLogicalDescendants().OfType<SettingsFlyoutView>().Single();
            Assert.Equal((2, 4), (view.FindControl<Menu>("BattleRoyaleMenu")!.Items.Count, view.FindControl<Menu>("LeaderBoardMenu")!.Items.Count));
            var rows = view.FindControl<Menu>("LeaderBoardMenu")!.Items.Cast<MenuItem>().First().GetLogicalDescendants().OfType<Slider>().Single();
            Assert.Equal((10d, 1d, 30d), (rows.Value, rows.Minimum, rows.Maximum));
            rows.Value = 4;
            Assert.Equal(4, settings.LeaderBoardRows);

            meter.Close();
            Dispatcher.UIThread.RunJobs();
            settings.LeaderBoardEnabled = false;
            settings.LeaderBoardEnabled = true;
            Assert.Empty(meter.OwnedWindows);

            bool IsOn(bool isBoard) => isBoard ? settings.LeaderBoardEnabled : settings.BattleRoyaleEnabled;
        });
    }

    // Turned on, with its clock stopped.
    private static BattleRoyaleWindow TurnOn(Window meter, SettingsFlyoutViewModel settings, bool isBoard)
    {
        Window[] before = [.. meter.OwnedWindows];
        if (isBoard)
            settings.LeaderBoardEnabled = true;
        else
            settings.BattleRoyaleEnabled = true;
        Dispatcher.UIThread.RunJobs();
        var frame = Assert.IsType<BattleRoyaleWindow>(Assert.Single(meter.OwnedWindows.Except(before)));
        frame.Clock.Stop();
        return frame;
    }

    // A step of the frame's clock, second after the match began; you are Abcd, at this height.
    private static void Step(BattleRoyaleWindow frame, OutlandMatch? match, double second, float? height = null)
    {
        frame.Match.Step(match, Began + (long)(1_000 * second), 7, ("Abcd", 2_304), height);
        frame.Refresh();
        Settle(frame);
    }

    private static void Settle(Window frame)
    {
        Dispatcher.UIThread.RunJobs();
        frame.UpdateLayout();
    }

    // A meter on the primary screen the frames go with (BattleRoyaleWindow.Follow), settings in a file of their own and no match
    // (Outland), all of it gone again afterwards.
    private static void Run(Action<Window, SettingsFlyoutViewModel, SettingsService> test)
    {
        AvaloniaTestHost.Run(() =>
        {
            var (localization, _) = ViewTestServices.Get();
            var folder = Path.Combine(Path.GetTempPath(), $"aion2flow-battle-royale-{Guid.NewGuid():N}");
            var settingsService = new SettingsService(Path.Combine(folder, "settings.json"));
            using var uiScale = new UiScaleService(settingsService);
            using var names = new PlayerNameDisplayService(settingsService, localization);
            using var watcher = new ProcessForegroundWatcher();
            var settings = new SettingsFlyoutViewModel(localization, new LanguageService(), settingsService, names, uiScale, new AppUpdateService(), watcher, new GlobalHotkeyService());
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
            Outland.Clear();
            try
            {
                meter.Show();
                Dispatcher.UIThread.RunJobs();
                BattleRoyaleWindow.Follow(meter, settings, settingsService, uiScale, new WinDivertCaptureService(new ProcessPortDiscoveryService()),
                    Ioc.Default.GetRequiredService<GameResourceService>(), names);
                test(meter, settings, settingsService);
            }
            finally
            {
                Outland.Clear();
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
