using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Cloris.Aion2Flow.Assets.Icons;
using Cloris.Aion2Flow.Capture;
using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Hotkeys;
using Cloris.Aion2Flow.Services.Overlay;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.Tests.Support;
using Cloris.Aion2Flow.ViewModels;
using Cloris.Aion2Flow.Views;
using Step = Cloris.Aion2Flow.Capture.Streams.BossCasts.Step;

namespace Cloris.Aion2Flow.Tests.App;

// The window of the frame "Next mechanic" (build 154, NextMechanicWindow) under a stand-in meter on the primary screen, with
// the casts of a made-up boss. There's no capture here, so its clock is stopped and its steps are the tests' (At).
// NextMechanicTests has its settings, its rule and what it tells of a fight.
[Collection(AvaloniaTestCollection.Name)]
public sealed class NextMechanicWindowTests
{
    private const int Boss = 601, Script = 2_990_003, Swing = 1_990_001, Stomp = 1_990_002, Breath = 1_990_005;
    private const long Now = 1_795_000_000_000;

    // On, with the game in focus and no fight, nothing of it is to be seen and the mouse goes through it; with the overlay in
    // focus its title, gear, eye and cross show and a note on what it's for. A boss's cast shows it with the game in focus:
    // in gold with a gold edge while it's cast, white while it's as good as certain, muted and with a question mark while it's
    // only likely, then what else it may be; the time, what follows (with a question mark by its own votes), what landed last
    // and the damage it did to you beside it. With "Show what comes next" off, a dash stands there between his casts.
    // The size stays the same all the while. The fight over, it's gone, also in the middle of a cast, and its gold with it.
    [Fact]
    public void A_Boss_Fight_Shows_It_By_Itself()
    {
        Run((meter, settings, _) =>
        {
            var frame = TurnOn(meter, settings);
            Control[] chrome = [.. frame.TitleLine.Children];
            Assert.Equal(4, chrome.Length);
            var clickThrough = FrameClickThrough.Of(frame)!;
            clickThrough.SetAppFocused(false);
            Assert.Equal((OverlayWindowInputState.ClickThrough, false), (clickThrough.State, frame.IsActive));
            At(frame, 0);
            var size = frame.Bounds.Size;
            AssertUnseen();

            frame.Classes.Set("interactive", true);
            At(frame, 0);
            Assert.All(chrome, static part => Assert.True(part.Opacity > 0 && part.IsHitTestVisible));
            Assert.Equal((1d, true), (frame.Body.Opacity, frame.Note.IsEffectivelyVisible));
            frame.Classes.Set("interactive", false);
            At(frame, 0);
            AssertUnseen();

            Add(Step.GoesOff, Swing, 0);
            At(frame, 0);
            Assert.Equal((1d, false), (frame.Body.Opacity, frame.Note.IsEffectivelyVisible));
            Assert.All(chrome, static part => Assert.Equal((0d, false), (part.Opacity, part.IsHitTestVisible)));
            AssertRows("Stomp: jump twice", "5s", Named("Then", "Breath"), "11s", null, null);
            Assert.Equal((false, false, 1d), (frame.Body.Classes.Contains("running"), frame.Body.Classes.Contains("maybe"), frame.LeftBar.Value));
            var white = frame.NextName.Foreground;

            Add(Step.Begins, Stomp, 3_500, 1_500);
            At(frame, 3_700);
            AssertRows("Stomp: jump twice", $"{1.3:0.0}s", Named("Then", "Breath"), "7s", null, null);
            Assert.Contains("running", frame.Body.Classes);
            Assert.Equal(0.26, frame.LeftBar.Value, 2);
            var gold = frame.NextName.Foreground;
            Assert.NotEqual(white, gold);
            Assert.Equal(gold, frame.Body.BorderBrush);

            Add(Step.GoesOff, Stomp, 5_000);
            Add(Step.HitsYou, Stomp, 5_050, 23_400);
            At(frame, 5_100);
            AssertRows("Breath", "6s", Named("Then", "Stomp: jump twice?"), "15s", Named("Last", "Stomp: jump twice"), $"−{23.4:0.0}K");
            Assert.NotEqual(gold, frame.Body.BorderBrush);
            settings.NextMechanicForecast = false;
            At(frame, 5_100);
            AssertRows("–", null, null, null, Named("Last", "Stomp: jump twice"), $"−{23.4:0.0}K");
            Assert.Equal(0d, frame.LeftBar.Value);
            settings.NextMechanicForecast = true;

            // After the breath he did one thing in half of the fights and another in the rest: a guess, while it's cast and after.
            Add(Step.Begins, Breath, 9_000, 2_000);
            At(frame, 9_000);
            AssertRows("Breath", $"{2:0.0}s", Named("Then", "Stomp: jump twice?"), "11s", Named("Last", "Stomp: jump twice"), $"−{23.4:0.0}K");
            Add(Step.GoesOff, Breath, 11_000);
            At(frame, 11_100);
            AssertRows("Stomp: jump twice?", "9s", Named("Or", "Breath"), null, Named("Last", "Breath"), null);
            Assert.Contains("maybe", frame.Body.Classes);
            Assert.NotEqual(white, frame.NextName.Foreground);
            Assert.Equal(size, frame.Bounds.Size);

            Add(Step.Begins, Stomp, 12_000, 1_500);
            At(frame, 12_000);
            Assert.Contains("running", frame.Body.Classes);
            NpcSight.Died(Boss);
            At(frame, 12_100);
            AssertUnseen();
            Assert.DoesNotContain("running", frame.Body.Classes);

            void AssertRows(string next, string? nextTime, string? then, string? thenTime, string? last, string? damage) => Assert.Equal(
                (next, nextTime, then, thenTime, last, damage),
                (frame.NextName.Text, frame.NextTime.Text, frame.ThenName.Text, frame.ThenTime.Text, frame.LastName.Text, frame.LastDamage.Text));

            string Named(string row, string name) => string.Format(settings.Localization["NextMechanic_" + row], name);

            void AssertUnseen()
            {
                Assert.All(chrome, static part => Assert.Equal((0d, false), (part.Opacity, part.IsHitTestVisible)));
                Assert.Equal(0d, frame.Body.Opacity);
            }
        });
    }

    // Off it isn't there, and nothing collects the bosses' casts for it. On, it opens by the meter, and closed again where it
    // was, but by the meter once that place is off every screen. The cross turns it off, and so does Alt+F4; its feature's
    // switch closes it and brings it back. Folded with its eye, it keeps its width and stays folded in a fight, like the
    // other frames. The gear opens its tab: "Show what comes next" and "Show only what to do" count at the frame's next step,
    // and the Scale slider scales it, its window too when a drag had stopped that.
    [Fact]
    public void Opens_While_It_Is_On_And_Keeps_Its_Place()
    {
        Run((meter, settings, settingsService) =>
        {
            Assert.Empty(meter.OwnedWindows);
            Assert.False(BossCasts.Wants(Swing));
            var frame = TurnOn(meter, settings);
            Assert.True(BossCasts.Wants(Swing));
            frame.Position += new PixelVector(40, 30);
            Dispatcher.UIThread.RunJobs();
            var place = frame.Position;
            frame.TitleLine.Children.OfType<Button>().Last().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            Assert.Equal((false, 0, false), (settings.NextMechanicEnabled, meter.OwnedWindows.Count, BossCasts.Wants(Swing)));
            Assert.Equal(new System.Drawing.Point(place.X, place.Y), settingsService.Current.NextMechanicPosition);

            frame = TurnOn(meter, settings);
            Assert.Equal(place, frame.Position);
            settings.NextMechanicFeatureEnabled = false;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal((true, 0), (settings.NextMechanicEnabled, meter.OwnedWindows.Count));
            settings.NextMechanicFeatureEnabled = true;
            frame = TurnOn(meter, settings);
            Assert.Equal(place, frame.Position);

            At(frame, 0);
            var open = frame.Bounds.Size;
            settings.ToggleMinimized(SettingsFlyoutViewModel.NextMechanicKey);
            Add(Step.Begins, Stomp, 0, 1_500);
            At(frame, 0);
            Assert.False(frame.Body.IsEffectivelyVisible);
            Assert.True(frame.Bounds.Height < open.Height && Math.Abs(frame.Bounds.Width - open.Width) < 1, $"{frame.Bounds.Size} folded, {open} open");
            settings.ToggleMinimized(SettingsFlyoutViewModel.NextMechanicKey);
            At(frame, 100);
            Assert.Equal((true, open), (frame.Body.IsEffectivelyVisible, frame.Bounds.Size));

            frame.TitleLine.Children.OfType<Button>().First().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(SettingsTab.NextMechanic, settings.Tab);
            var view = SettingsWindow.Open(settings).GetLogicalDescendants().OfType<SettingsFlyoutView>().Single();
            Assert.Equal(string.Format(settings.Localization["NextMechanic_Then"], "Breath"), frame.ThenName.Text);
            var rows = view.FindControl<Menu>("NextMechanicMenu")!.Items.Cast<MenuItem>().ToArray();
            rows[0].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            At(frame, 100);
            Assert.Equal(("Stomp: jump twice", null, false), (frame.NextName.Text, frame.ThenName.Text, settingsService.Current.NextMechanicForecast));
            rows[1].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            At(frame, 100);
            Assert.Equal((2, "jump twice", true), (rows.Length, frame.NextName.Text, settingsService.Current.NextMechanicToDoOnly));
            var slider = view.FindControl<Menu>("NextMechanicVisualsMenu")!.Items.Cast<MenuItem>().First().GetLogicalDescendants().OfType<Slider>().Single();
            Assert.Equal((100d, 50d, 200d), (slider.Value, slider.Minimum, slider.Maximum));
            frame.SizeToContent = SizeToContent.Manual;
            slider.Value = 150;
            At(frame, 100);
            At(frame, 100);
            Assert.Equal(open.Width * 1.5, frame.Bounds.Width, 3d);

            // As Windows closes it.
            var closing = (Func<WindowCloseReason, bool>)frame.PlatformImpl!.GetType().GetProperty("Closing")!.GetValue(frame.PlatformImpl)!;
            Assert.False(closing(WindowCloseReason.WindowClosing));
            Dispatcher.UIThread.RunJobs();
            Assert.Equal((false, 0), (settings.NextMechanicEnabled, meter.OwnedWindows.Count));

            settings.IsOnScreen = static _ => false;
            Assert.NotEqual(place, TurnOn(meter, settings).Position);
            settings.NextMechanicEnabled = false;
            meter.Close();
            Dispatcher.UIThread.RunJobs();
            settings.NextMechanicEnabled = true;
            Assert.Empty(meter.OwnedWindows);
        });
    }

    // The frame, on, its clock stopped.
    private static NextMechanicWindow TurnOn(Window meter, SettingsFlyoutViewModel settings)
    {
        settings.NextMechanicEnabled = true;
        Dispatcher.UIThread.RunJobs();
        var frame = Assert.IsType<NextMechanicWindow>(Assert.Single(meter.OwnedWindows));
        frame.Clock.Stop();
        return frame;
    }

    private static void Add(Step step, int skill, long at, int value = 0) => BossCasts.Add(new BossCasts.Cast(step, Boss, Script, IsBoss: true, skill, Now + at, value, 100));

    // What the frame's clock does with the capture running, and its layout.
    private static void At(NextMechanicWindow frame, long at)
    {
        frame.Mechanic.ProcessUiFrame(Now + at);
        frame.Refresh();
        Dispatcher.UIThread.RunJobs();
        frame.UpdateLayout();
    }

    // A meter on the primary screen the frame goes with (NextMechanicWindow.Follow), settings in a file of their own and a
    // boss of six fights, two ways three times each; all of it gone again afterwards.
    private static void Run(Action<Window, SettingsFlyoutViewModel, SettingsService> test)
    {
        AvaloniaTestHost.Run(() =>
        {
            var (localization, _) = ViewTestServices.Get();
            var folder = Path.Combine(Path.GetTempPath(), $"aion2flow-next-mechanic-{Guid.NewGuid():N}");
            var settingsService = new SettingsService(Path.Combine(folder, "settings.json"));
            using var uiScale = new UiScaleService(settingsService);
            using var names = new PlayerNameDisplayService(settingsService, localization);
            using var watcher = new ProcessForegroundWatcher();
            var language = new LanguageService();
            var settings = new SettingsFlyoutViewModel(localization, language, settingsService, names, uiScale, new AppUpdateService(), watcher, new GlobalHotkeyService());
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
            const string fights = """
                {"boss":2990003,"base":1990001,"casts":[0,0,100, 1,50,100, 4,60,100, 1,90,100, 0,30,100]},
                {"boss":2990003,"base":1990001,"casts":[0,0,100, 1,50,100, 4,60,100, 4,70,100, 0,30,100]}
                """;
            var mechanics = new BossMechanics(new MemoryStream(Encoding.UTF8.GetBytes($$$"""
                {"mechanics":[{"opens":[1990002],"cast":1.5,"show":true,"name":{"en":"Stomp: jump twice"}},{"opens":[1990005],"show":true,"name":{"en":"Breath"}}],
                "fights":[{{{string.Join(",", Enumerable.Repeat(fights, 3))}}}]}
                """)), new GameResourceService(language), settingsService);
            try
            {
                meter.Show();
                Dispatcher.UIThread.RunJobs();
                NextMechanicWindow.Follow(meter, settings, settingsService, uiScale, new WinDivertCaptureService(new ProcessPortDiscoveryService()), () => mechanics);
                test(meter, settings, settingsService);
            }
            finally
            {
                SettingsWindow.CloseOpen();
                meter.Close();
                Dispatcher.UIThread.RunJobs();
                BossCasts.Listen(null);
                Application.Current.Resources.MergedDictionaries.Remove(icons);
                if (Directory.Exists(folder))
                    Directory.Delete(folder, recursive: true);
            }
        });
    }
}
