using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Cloris.Aion2Flow.Assets.Icons;
using Cloris.Aion2Flow.Capture;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Hotkeys;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.ViewModels;
using Cloris.Aion2Flow.Views;

namespace Cloris.Aion2Flow.Tests.App;

[Collection(AvaloniaTestCollection.Name)]
public sealed class FrameChromeTests
{
    // A frame's eye folds it down to its title line (the members go, the window gets smaller), again brings it back; the
    // "minimize all" shortcut does the same; a click on the title line does what the eye does (a press that moves a pixel
    // or two still counts as a click); its cross turns the frame off.
    [Fact]
    public void The_Eye_Minimizes_The_Frame_And_The_Cross_Turns_It_Off()
    {
        AvaloniaTestHost.Run(() =>
        {
            var (localization, _) = ViewTestServices.Get();
            var icons = new IconGeometries();
            Application.Current!.Resources.MergedDictionaries.Add(icons);
            var settingsService = new SettingsService(Path.Combine(Path.GetTempPath(), $"aion2flow-chrome-{Guid.NewGuid():N}.json"));
            var language = new LanguageService();
            using var uiScale = new UiScaleService(settingsService);
            var settings = new SettingsFlyoutViewModel(localization, language, settingsService, new PlayerNameDisplayService(settingsService, localization), uiScale,
                new AppUpdateService(), new ProcessForegroundWatcher(), new GlobalHotkeyService())
            {
                GroupFrameEnabled = true,
            };
            var viewModel = new GroupFrameViewModel(new WinDivertCaptureService(new ProcessPortDiscoveryService()), new GameResourceService(language), localization, settings);
            var frameClock = new AvaloniaFrameClockService();
            var window = new GroupFrameWindow(frameClock, localization, uiScale, settingsService) { DataContext = viewModel };
            var screen = window.Screens.Primary!.WorkingArea;
            settingsService.Update(value => value.GroupFramePosition = new System.Drawing.Point(screen.X + screen.Width / 2, screen.Y + 100));
            try
            {
                window.Show();
                Dispatcher.UIThread.RunJobs();
                // Without capture every frame empties the rows: none from here on.
                frameClock.Dispose();
                viewModel.Members.Clear();
                for (var i = 1; i <= 4; i++)
                    viewModel.Members.Add(new GroupFrameMemberRow(i) { Name = "Member" });
                window.SetAppFocusPresentation(true);
                Dispatcher.UIThread.RunJobs();
                var height = window.Bounds.Height;
                // The frame's buttons, all in its title line: the gear, the hand, the eye and the cross, left to right as on
                // every frame.
                var chrome = window.GetVisualDescendants().OfType<Button>().ToArray();
                Assert.Equal(chrome, window.TitleLine.GetVisualDescendants().OfType<Button>());
                Assert.Equal(chrome.OrderBy(button => button.TranslatePoint(default, window)!.Value.X), chrome);
                Assert.Equal(4, chrome.Length);
                Assert.Same(window.HandButton, chrome[1]);
                var (gear, eye, cross) = (chrome[0], chrome[2], chrome[3]);
                Assert.Equal([localization["Settings_GroupFrame"], localization["Frame_MinimizeTip"], localization["Frame_CloseTip"]],
                    new[] { gear, eye, cross }.Select(static button => ToolTip.GetTip(button)));
                var rows = window.GetVisualDescendants().OfType<ItemsControl>().First(items => ReferenceEquals(items.ItemsSource, viewModel.Members));

                // Folded, the rows go; the gear, the hand, the eye and the cross stay where they were, so a second click on
                // the eye unfolds the frame (the title line sets the window's width here: without the gear the cross would
                // slide to where the eye was).
                var eyeAt = eye.TranslatePoint(default, window);
                eye.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                Assert.True(settings.IsMinimized(SettingsFlyoutViewModel.GroupFrameKey));
                Assert.Equal(eyeAt, eye.TranslatePoint(default, window));
                Assert.False(rows.IsEffectivelyVisible);
                Assert.True(gear.IsEffectivelyVisible);
                Assert.True(eye.IsEffectivelyVisible);
                Assert.True(window.HandButton.IsEffectivelyVisible);
                Assert.True(window.Bounds.Height < height - 50, $"{window.Bounds.Height} after {height}");

                eye.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                Assert.True(rows.IsEffectivelyVisible);

                settings.ToggleMinimizeAll();
                Dispatcher.UIThread.RunJobs();
                Assert.False(rows.IsEffectivelyVisible);
                settings.ToggleMinimizeAll();
                Dispatcher.UIThread.RunJobs();
                Assert.True(rows.IsEffectivelyVisible);

                Click(window, window.TitleLine, new Point(4, 4), new Point(4, 4));
                Dispatcher.UIThread.RunJobs();
                Assert.True(settings.IsMinimized(SettingsFlyoutViewModel.GroupFrameKey));
                Click(window, window.TitleLine, new Point(4, 4), new Point(6, 7));
                Dispatcher.UIThread.RunJobs();
                Assert.False(settings.IsMinimized(SettingsFlyoutViewModel.GroupFrameKey));
                Assert.True(rows.IsEffectivelyVisible);

                cross.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.False(settings.GroupFrameEnabled);
            }
            finally
            {
                window.Close();
                Dispatcher.UIThread.RunJobs();
                Application.Current.Resources.MergedDictionaries.Remove(icons);
                File.Delete(settingsService.FilePath);
            }
        });
    }

    // The eye of the Hidden Cubes', the pet farming frame and Players in sight stays under the mouse as it folds the frame, so
    // a second click there unfolds it rather than closing it (the cross came there where the title line set the frame's
    // width, as the gear went with the body). Folded, the gear stays and the frame keeps its width, with a line or without,
    // the pet frame at its widest (distance and arrow on) and at its narrowest (both off), in German's longer titles as in
    // English.
    [Theory]
    [InlineData(SettingsFlyoutViewModel.HiddenCubesKey, LanguageService.English, false)]
    [InlineData(SettingsFlyoutViewModel.HiddenCubesKey, LanguageService.German, true)]
    [InlineData(SettingsFlyoutViewModel.PetFarmingKey, LanguageService.English, true)]
    [InlineData(SettingsFlyoutViewModel.PetFarmingKey, LanguageService.German, false)]
    [InlineData(SettingsFlyoutViewModel.PlayerListKey, LanguageService.English, false)]
    [InlineData(SettingsFlyoutViewModel.PlayerListKey, LanguageService.German, false)]
    public void The_Eye_Stays_Under_The_Mouse_As_The_Frame_Folds(string frame, string shown, bool line)
    {
        AvaloniaTestHost.Run(() =>
        {
            // The tooltips' texts come from Ioc (ViewTestServices); the frame's title in the language of the test.
            var (tips, _) = ViewTestServices.Get();
            var icons = new IconGeometries();
            Application.Current!.Resources.MergedDictionaries.Add(icons);
            var language = new LanguageService();
            language.SetLanguage(shown);
            using var localization = new LocalizationService(language);
            var settingsService = new SettingsService(Path.Combine(Path.GetTempPath(), $"aion2flow-fold-{Guid.NewGuid():N}.json"));
            using var uiScale = new UiScaleService(settingsService);
            using var watcher = new ProcessForegroundWatcher();
            using var resources = new GameResourceService(language);
            var side = line ? GroupFrameSide.Right : GroupFrameSide.Off;
            var settings = new SettingsFlyoutViewModel(localization, language, settingsService, new PlayerNameDisplayService(settingsService, localization), uiScale,
                new AppUpdateService(), watcher, new GlobalHotkeyService())
            {
                PetFarmingArrowSide = side,
                PetFarmingDistanceSide = side,
            };
            var capture = new WinDivertCaptureService(new ProcessPortDiscoveryService());
            var frameClock = new AvaloniaFrameClockService();
            Window window;
            Control root, titleLine;
            Action<bool> focus;
            // The frame's lines (a Players in sight line is a group frame member's row too).
            System.Collections.IList lines;
            if (frame == SettingsFlyoutViewModel.HiddenCubesKey)
            {
                var viewModel = new HiddenCubesViewModel(capture, localization, settings);
                var cubes = new HiddenCubesWindow(frameClock, localization, uiScale, settingsService) { DataContext = viewModel };
                (window, root, titleLine, focus, lines) = (cubes, cubes.FrameRoot, cubes.TitleLine, cubes.SetAppFocusPresentation, viewModel.Cubes);
            }
            else if (frame == SettingsFlyoutViewModel.PlayerListKey)
            {
                var viewModel = new PlayerListViewModel(capture, localization, settings, resources, new PlayerNameDisplayService(settingsService, localization));
                var players = new PlayerListWindow(frameClock, uiScale, settingsService) { DataContext = viewModel };
                (window, root, titleLine, focus, lines) = (players, players.FrameRoot, players.TitleLine, players.SetAppFocusPresentation, viewModel.Enemies);
            }
            else
            {
                var viewModel = new PetFarmingViewModel(capture, localization, settings, resources);
                var pets = new PetFarmingWindow(frameClock, localization, uiScale, settingsService) { DataContext = viewModel };
                (window, root, titleLine, focus, lines) = (pets, pets.FrameRoot, pets.TitleLine, pets.SetAppFocusPresentation, viewModel.Pets);
            }

            // Mid-screen, so Windows doesn't push it back.
            var screen = window.Screens.Primary!.WorkingArea;
            var corner = new System.Drawing.Point(screen.X + screen.Width / 2, screen.Y + 100);
            settingsService.Update(value => (value.HiddenCubesPosition, value.PetFarmingPosition, value.PlayerListPosition) = (corner, corner, corner));
            try
            {
                window.Show();
                Dispatcher.UIThread.RunJobs();
                // Without capture every frame empties the lines: none from here on.
                frameClock.Dispose();
                lines.Clear();
                if (line)
                    lines.Add(new GroupFrameMemberRow(1) { Name = "Abcd", HpText = "3/5", HasArrow = true, DistanceText = "250 m", ArrowYaw = 90 });
                focus(true);
                Dispatcher.UIThread.RunJobs();
                // The gear, the hand, the eye and the cross, left to right.
                var chrome = titleLine.GetVisualDescendants().OfType<Button>().OrderBy(button => button.TranslatePoint(default, window)!.Value.X).ToArray();
                Assert.Equal(4, chrome.Length);
                var (gear, eye) = (chrome[0], chrome[2]);
                Assert.Equal(tips["Frame_MinimizeTip"], ToolTip.GetTip(eye));
                var (eyeAt, width) = (eye.TranslatePoint(default, window), window.Bounds.Width);

                eye.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                Assert.True(settings.IsMinimized(frame) && root.Classes.Contains("minimized"));
                Assert.Equal((eyeAt, width), (eye.TranslatePoint(default, window), window.Bounds.Width));
                Assert.True(gear.IsEffectivelyVisible);

                eye.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                Assert.False(settings.IsMinimized(frame));
            }
            finally
            {
                window.Close();
                Dispatcher.UIThread.RunJobs();
                language.SetLanguage(LanguageService.English);
                Application.Current.Resources.MergedDictionaries.Remove(icons);
                File.Delete(settingsService.FilePath);
            }
        });
    }

    // The skill monitor's width grip, the gold line at its right end while the overlay has focus, says what it does, lies
    // beside the cross rather than on its right end (where a press sized the frame instead of closing it), and goes while
    // the eye folds the frame (nothing to size then); unfolded, it's back and takes the mouse again.
    [Fact]
    public void The_Skill_Monitors_Width_Grip_Goes_While_It_Is_Folded()
    {
        AvaloniaTestHost.Run(() =>
        {
            // The window takes its services from Ioc (ViewTestServices); its frame's settings are its own.
            var (localization, _) = ViewTestServices.Get();
            var icons = new IconGeometries();
            Application.Current!.Resources.MergedDictionaries.Add(icons);
            var settingsService = new SettingsService(Path.Combine(Path.GetTempPath(), $"aion2flow-grip-{Guid.NewGuid():N}.json"));
            var language = new LanguageService();
            using var uiScale = new UiScaleService(settingsService);
            using var watcher = new ProcessForegroundWatcher();
            using var resources = new GameResourceService(language);
            var settings = new SettingsFlyoutViewModel(localization, language, settingsService, new PlayerNameDisplayService(settingsService, localization), uiScale,
                new AppUpdateService(), watcher, new GlobalHotkeyService());
            var window = new SkillMonitorWindow(new SkillMonitorViewModel(new WinDivertCaptureService(new ProcessPortDiscoveryService()), resources, localization, settingsService))
            {
                Settings = settings,
            };
            try
            {
                window.Show();
                FrameChrome.Attach(window, window.MonitorRoot, window.TitleLine, settings, SettingsFlyoutViewModel.SkillMonitorKey);
                window.SetAppFocusPresentation(true);
                Dispatcher.UIThread.RunJobs();
                var grip = window.GetVisualDescendants().OfType<Border>().Single(static border => border.Classes.Contains("MonitorWidthResizeGrip"));
                var eye = window.GetVisualDescendants().OfType<Button>().Single(button => Equals(ToolTip.GetTip(button), localization["Frame_MinimizeTip"]));
                var cross = window.GetVisualDescendants().OfType<Button>().Single(button => Equals(ToolTip.GetTip(button), localization["Frame_CloseTip"]));
                Assert.Equal((true, 1d, true), (grip.IsEffectivelyVisible, grip.Opacity, grip.IsHitTestVisible));
                Assert.Equal(localization["SkillMonitor_ResizeTip"], ToolTip.GetTip(grip));
                var (crossEnd, gripStart) = (cross.TranslatePoint(new Point(cross.Bounds.Width, 0), window)!.Value.X, grip.TranslatePoint(default, window)!.Value.X);
                Assert.True(crossEnd <= gripStart + 0.5, $"the cross ends at {crossEnd}, the grip starts at {gripStart}");

                eye.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                Assert.True(settings.IsMinimized(SettingsFlyoutViewModel.SkillMonitorKey));
                Assert.Equal((false, true), (grip.IsEffectivelyVisible, eye.IsEffectivelyVisible));

                eye.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                Assert.False(settings.IsMinimized(SettingsFlyoutViewModel.SkillMonitorKey));
                Assert.Equal((true, true), (grip.IsEffectivelyVisible, grip.IsHitTestVisible));
            }
            finally
            {
                window.Close();
                Dispatcher.UIThread.RunJobs();
                Application.Current.Resources.MergedDictionaries.Remove(icons);
                File.Delete(settingsService.FilePath);
            }
        });
    }

    // A frame's hand: a hand while the frame is clickable without focus, crossed out while it isn't, with a tooltip saying
    // so; a click turns the setting round (not the click that brought the overlay to the front from the game, which finds
    // the hand shown as Windows activates the overlay before the press), the settings and a new language show on it, and
    // the window closing lets go.
    [Fact]
    public void The_Hand_Shows_And_Turns_Clickable_Without_Focus()
    {
        AvaloniaTestHost.Run(() =>
        {
            var language = new LanguageService();
            language.SetLanguage(LanguageService.English);
            using var localization = new LocalizationService(language);
            var settingsService = new SettingsService(Path.Combine(Path.GetTempPath(), $"aion2flow-hand-{Guid.NewGuid():N}.json"));
            using var uiScale = new UiScaleService(settingsService);
            using var watcher = new ProcessForegroundWatcher();
            var settings = new SettingsFlyoutViewModel(localization, language, settingsService, new PlayerNameDisplayService(settingsService, localization), uiScale,
                new AppUpdateService(), watcher, new GlobalHotkeyService());
            var hand = new Button();
            var window = new Window { Content = hand };
            FrameChrome.AttachHand(window, hand, settings, SettingsFlyoutViewModel.GroupFrameKey);
            var glyph = Assert.IsType<Avalonia.Controls.Shapes.Path>(hand.Content);
            try
            {
                window.Show();
                Dispatcher.UIThread.RunJobs();
                Assert.Same(IconGeometries.HandOff, glyph.Data);
                Assert.Equal(localization["Frame_ClickableOffTip"], ToolTip.GetTip(hand));

                // WM_MOUSEACTIVATE while the game has the foreground, then the button-down.
                var focusPress = FocusPress.Of(window);
                focusPress.Message(0x0021, static () => false);
                focusPress.Message(0x0201, static () => true);
                hand.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.False(settings.IsClickableWithoutFocus(SettingsFlyoutViewModel.GroupFrameKey));
                focusPress.Message(0x0201, static () => true);

                hand.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.True(settings.IsClickableWithoutFocus(SettingsFlyoutViewModel.GroupFrameKey));
                Assert.Same(IconGeometries.Hand, glyph.Data);
                Assert.Equal(localization["Frame_ClickableOnTip"], ToolTip.GetTip(hand));

                settings.ToggleClickableWithoutFocus(SettingsFlyoutViewModel.GroupFrameKey);
                Assert.Same(IconGeometries.HandOff, glyph.Data);

                language.SetLanguage(LanguageService.German);
                Assert.Equal(localization["Frame_ClickableOffTip"], ToolTip.GetTip(hand));
                Assert.StartsWith("Klickbar ohne Fokus", (string)ToolTip.GetTip(hand)!);
            }
            finally
            {
                language.SetLanguage(LanguageService.English);
                window.Close();
                Dispatcher.UIThread.RunJobs();
            }

            settings.ToggleClickableWithoutFocus(SettingsFlyoutViewModel.GroupFrameKey);
            Assert.Same(IconGeometries.HandOff, glyph.Data);
            File.Delete(settingsService.FilePath);
        });
    }

    // A click on a title line that brings the overlay to the front from the game doesn't fold the frame: whether another
    // program had the foreground is asked as Windows activates the window (WM_MOUSEACTIVATE), and only then, and goes with
    // the press after it until the next press. A press on the active window, or one that came from another of the
    // overlay's windows, folds.
    [Fact]
    public void Only_The_Press_That_Brings_The_Overlay_To_The_Front_Gave_Focus()
    {
        const uint mouseActivate = 0x0021, activate = 0x0006, setFocus = 0x0007, mouseMove = 0x0200, leftDown = 0x0201, leftUp = 0x0202, rightDown = 0x0204;
        var focus = new FocusPress();
        void Send(Func<bool> overlayInFront, params uint[] messages)
        {
            foreach (var message in messages)
                focus.Message(message, overlayInFront);
        }

        static bool Game() => false;
        static bool Overlay() => true;
        static bool NotAsked() => throw new InvalidOperationException("asked outside WM_MOUSEACTIVATE");

        Send(NotAsked, mouseMove, leftDown, leftUp);
        Assert.False(focus.GaveFocus);

        Send(Game, mouseActivate);
        Send(NotAsked, activate, setFocus, leftDown);
        Assert.True(focus.GaveFocus);
        Send(NotAsked, mouseMove, leftUp);
        Assert.True(focus.GaveFocus);
        Send(NotAsked, leftDown);
        Assert.False(focus.GaveFocus);

        Send(Overlay, mouseActivate);
        Send(NotAsked, activate, leftDown);
        Assert.False(focus.GaveFocus);

        // The right button's press that gave focus is its own; the left press after it folds.
        Send(Game, mouseActivate);
        Send(NotAsked, rightDown);
        Assert.True(focus.GaveFocus);
        Send(NotAsked, leftDown);
        Assert.False(focus.GaveFocus);
    }

    // A drop-down box takes a press itself only on its arrow; a press anywhere else on it (the name shown in it, say) must
    // not move the window, or the move loop swallows the release the box opens on (the twin library's Reference box opened
    // only from its arrow). A press beside the box still moves the window.
    [Fact]
    public void A_Press_On_A_Drop_Down_Box_Doesn_t_Move_The_Window()
    {
        AvaloniaTestHost.Run(() =>
        {
            var box = new ComboBox { ItemsSource = new[] { "Aerwyn", "Dremora" }, SelectedIndex = 0, Width = 200 };
            var root = new Border { Padding = new Thickness(10), Child = box };
            var window = new Window { Content = root, SizeToContent = SizeToContent.WidthAndHeight };
            window.Show();
            Dispatcher.UIThread.RunJobs();
            try
            {
                var name = box.GetVisualDescendants().OfType<TextBlock>().Single(static text => text.Text == "Aerwyn");
                Assert.True(WindowDrag.InComboBox(name));
                Assert.True(WindowDrag.InComboBox(box));
                Assert.False(WindowDrag.InComboBox(root));
                Assert.False(WindowDrag.InComboBox(null));
            }
            finally
            {
                window.Close();
            }
        });
    }

    // A left press at one point of the target and its release at another, with a move between (as the mouse sends them).
    private static void Click(Window window, Control target, Point at, Point releasedAt)
    {
        var pointer = new Pointer(Pointer.GetNextFreeId(), PointerType.Mouse, true);
        var start = target.TranslatePoint(at, window)!.Value;
        var end = target.TranslatePoint(releasedAt, window)!.Value;
        target.RaiseEvent(new PointerPressedEventArgs(target, pointer, window, start, 0,
            new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed), KeyModifiers.None));
        target.RaiseEvent(new PointerEventArgs(InputElement.PointerMovedEvent, target, pointer, window, end, 1,
            new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.Other), KeyModifiers.None));
        target.RaiseEvent(new PointerReleasedEventArgs(target, pointer, window, end, 2,
            new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.LeftButtonReleased), KeyModifiers.None, MouseButton.Left));
    }
}
