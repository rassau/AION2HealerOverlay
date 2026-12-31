using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Cloris.Aion2Flow.Assets.Icons;
using Cloris.Aion2Flow.Capture;
using Cloris.Aion2Flow.SceneRuntime.Archive;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Hotkeys;
using Cloris.Aion2Flow.Services.Overlay;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.ViewModels;
using Cloris.Aion2Flow.Views;
using CommunityToolkit.Mvvm.DependencyInjection;

namespace Cloris.Aion2Flow.Tests.App;

// Where a frame takes the mouse while the game has focus (FrameClickThrough). The windows sit far off the screen, away from
// the cursor, which the tests leave where it is: a body under it would let the mouse through at once.
[Collection(AvaloniaTestCollection.Name)]
public sealed class FrameClickThroughTests
{
    private static readonly PixelPoint OffScreen = new(-30_000, -30_000);

    // The meter's way with its settings as they start out, on a window laid out like it (a title line over a body): it
    // takes clicks while the game has focus until it's no longer clickable without focus. Then its title line takes them
    // (the window doesn't let the mouse through) until the cursor comes over the body, which lets the mouse through while
    // the cursor is watched; with the cursor gone from the body the window takes clicks again. With "Title line always
    // clickable" off the mouse goes through all of the meter at once; with the overlay in focus it takes clicks. Closed,
    // the cursor is no longer watched.
    [Fact]
    public void The_Meter_Takes_Clicks_On_Its_Title_Line_Until_Its_Setting_Is_Off()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new FrameServices();
            var settings = services.Settings;
            var (window, root, titleLine) = Frame();
            try
            {
                window.Show();
                Dispatcher.UIThread.RunJobs();
                var meter = FrameClickThrough.Attach(window, settings, SettingsFlyoutViewModel.MeterKey, root, titleLine);

                meter.SetAppFocused(false);
                Assert.Equal((OverlayWindowInputState.Interactive, false), (meter.State, IsInputTransparent(window)));

                settings.ToggleClickableWithoutFocus(SettingsFlyoutViewModel.MeterKey);
                Assert.Equal((OverlayWindowInputState.ClickThroughArmed, false), (meter.State, IsInputTransparent(window)));

                MoveOver(root, new Point(10, 40));
                Assert.Equal((OverlayWindowInputState.ClickThroughActive, true, true), (meter.State, IsInputTransparent(window), meter.WatchesCursor));
                // Told again that the game has focus, it stays so.
                meter.SetAppFocused(false);
                Assert.Equal(OverlayWindowInputState.ClickThroughActive, meter.State);

                meter.WatchCursor();
                Assert.Equal((OverlayWindowInputState.ClickThroughArmed, false, false), (meter.State, IsInputTransparent(window), meter.WatchesCursor));
                MoveOver(root, new Point(10, 10));
                Assert.Equal(OverlayWindowInputState.ClickThroughArmed, meter.State);

                settings.ToggleTitleClickable(SettingsFlyoutViewModel.MeterKey);
                Assert.Equal((OverlayWindowInputState.ClickThrough, true), (meter.State, IsInputTransparent(window)));
                MoveOver(root, new Point(10, 40));
                Assert.Equal((OverlayWindowInputState.ClickThrough, false), (meter.State, meter.WatchesCursor));

                settings.ToggleTitleClickable(SettingsFlyoutViewModel.MeterKey);
                Assert.Equal((OverlayWindowInputState.ClickThroughArmed, false), (meter.State, IsInputTransparent(window)));
                meter.SetAppFocused(true);
                Assert.Equal((OverlayWindowInputState.Interactive, false), (meter.State, IsInputTransparent(window)));

                meter.SetAppFocused(false);
                MoveOver(root, new Point(10, 40));
                Assert.True(meter.WatchesCursor);
                window.Close();
                Assert.False(meter.WatchesCursor);
            }
            finally
            {
                if (window.IsVisible)
                    window.Close();
                Dispatcher.UIThread.RunJobs();
            }
        });
    }

    // Where the body is on the screen goes by the frame as it's laid out, with the screen's DPI and the frame's scale (here
    // 150%): its title line ends at 30 rather than 20, and it's 300 by 180. A folded frame (FrameChrome's "minimized") has
    // no body.
    [Fact]
    public void The_Body_On_The_Screen_Follows_The_Frames_Scale_And_Folding()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new FrameServices();
            var (window, root, titleLine) = Frame();
            try
            {
                window.Show();
                services.UiScale.RegisterWindow(window, static () => 150);
                Dispatcher.UIThread.RunJobs();
                var frame = FrameClickThrough.Attach(window, services.Settings, SettingsFlyoutViewModel.GroupFrameKey, root, titleLine);
                var origin = window.PointToScreen(default);
                PixelPoint At(double x, double y) =>
                    new(origin.X + (int)Math.Round(x * window.RenderScaling), origin.Y + (int)Math.Round(y * window.RenderScaling));

                Assert.False(frame.IsOverBody(At(10, 25)));
                Assert.True(frame.IsOverBody(At(10, 35)));
                Assert.True(frame.IsOverBody(At(295, 175)));
                Assert.False(frame.IsOverBody(At(305, 100)));
                Assert.False(frame.IsOverBody(At(10, 185)));

                root.Classes.Add("minimized");
                Assert.False(frame.IsOverBody(At(10, 35)));
            }
            finally
            {
                window.Close();
                Dispatcher.UIThread.RunJobs();
            }
        });
    }

    // Each frame as the overlay shows it, with the game in focus (as its controller or FocusClickThrough passes that on)
    // and the frame not clickable without focus (the twin library is at first): the mouse goes through all of it while its
    // "Title line always clickable" is off, as it is at first; on, its title line takes clicks (the window doesn't let the
    // mouse through while the cursor is elsewhere); either way at once. Clickable without focus, it takes clicks all over.
    [Theory]
    [InlineData(SettingsFlyoutViewModel.GroupFrameKey)]
    [InlineData(SettingsFlyoutViewModel.SkillMonitorKey)]
    [InlineData(SettingsFlyoutViewModel.FightGraphsKey)]
    [InlineData(SettingsFlyoutViewModel.HiddenCubesKey)]
    [InlineData(SettingsFlyoutViewModel.PetFarmingKey)]
    [InlineData(SettingsFlyoutViewModel.MapKey)]
    [InlineData(SettingsFlyoutViewModel.PvpRecapKey)]
    [InlineData(SettingsFlyoutViewModel.PlayerListKey)]
    [InlineData(SettingsFlyoutViewModel.TwinLibraryKey)]
    [InlineData(SettingsFlyoutViewModel.RotationExplorerKey)]
    public void Each_Frame_Takes_Clicks_On_Its_Title_Line_While_Its_Setting_Is_On(string frame)
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new FrameServices();
            var settings = services.Settings;
            var icons = new IconGeometries();
            Application.Current!.Resources.MergedDictionaries.Add(icons);
            var owner = new Window { Width = 40, Height = 40, ShowActivated = false, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.Manual, Position = OffScreen };
            var capture = new WinDivertCaptureService(new ProcessPortDiscoveryService());
            var resources = new GameResourceService(services.Language);
            var frameClock = new AvaloniaFrameClockService();
            var twinFolder = Path.Combine(Path.GetTempPath(), $"aion2flow-clickthrough-twins-{Guid.NewGuid():N}");
            using var twins = new DigitalTwinService();
            SkillMonitorWindowController? skillMonitor = null;
            try
            {
                owner.Show();
                Window window;
                Action gameFocused;
                switch (frame)
                {
                    case SettingsFlyoutViewModel.GroupFrameKey:
                        var group = new GroupFrameWindow(frameClock, services.Localization, services.UiScale, services.SettingsService)
                        {
                            DataContext = new GroupFrameViewModel(capture, resources, services.Localization, settings)
                        };
                        group.Show(owner);
                        (window, gameFocused) = (group, () => group.SetAppFocusPresentation(false));
                        break;
                    case SettingsFlyoutViewModel.SkillMonitorKey:
                        skillMonitor = new SkillMonitorWindowController(capture, resources, services.Localization, services.SettingsService, services.UiScale, settings,
                            services.Watcher);
                        skillMonitor.ShowOrActivate(owner);
                        var monitor = Assert.Single(owner.OwnedWindows.OfType<SkillMonitorWindow>());
                        (window, gameFocused) = (monitor, () => monitor.SetAppFocusPresentation(false));
                        break;
                    case SettingsFlyoutViewModel.FightGraphsKey:
                        capture.Scene.Reset(DateTimeOffset.Now);
                        var frameBatch = new UiFrameBatchService();
                        var main = new MainViewModel(capture, new ProcessPortDiscoveryService(), services.Language, resources, new EncounterArchiveService(),
                            new CombatantDetailsFlyoutViewModel(services.Localization, frameBatch), services.Localization, settings, frameBatch);
                        var graphs = new FightGraphsWindow(frameClock, services.UiScale, services.SettingsService)
                        {
                            DataContext = new FightGraphsViewModel(main, settings, new PlayerNameDisplayService(services.SettingsService, services.Localization), services.SettingsService)
                        };
                        graphs.Show(owner);
                        (window, gameFocused) = (graphs, () => graphs.SetAppFocusPresentation(false));
                        break;
                    case SettingsFlyoutViewModel.HiddenCubesKey:
                        var cubes = new HiddenCubesWindow { DataContext = new HiddenCubesViewModel(capture, services.Localization, settings) };
                        cubes.Show(owner);
                        (window, gameFocused) = (cubes, () => cubes.SetAppFocusPresentation(false));
                        break;
                    case SettingsFlyoutViewModel.PetFarmingKey:
                        var pets = new PetFarmingWindow { DataContext = new PetFarmingViewModel(capture, services.Localization, settings, resources) };
                        pets.Show(owner);
                        (window, gameFocused) = (pets, () => pets.SetAppFocusPresentation(false));
                        break;
                    case SettingsFlyoutViewModel.MapKey:
                        var map = new MapWindow { DataContext = new MapViewModel(capture, settings) };
                        map.Show(owner);
                        (window, gameFocused) = (map, () => map.SetAppFocusPresentation(false));
                        break;
                    case SettingsFlyoutViewModel.PvpRecapKey:
                        var recap = new PvpRecapWindow
                        {
                            DataContext = new PvpRecapViewModel(capture, services.Localization, settings, resources, new PlayerNameDisplayService(services.SettingsService, services.Localization))
                        };
                        recap.Show(owner);
                        (window, gameFocused) = (recap, () => recap.SetAppFocusPresentation(false));
                        break;
                    case SettingsFlyoutViewModel.PlayerListKey:
                        var players = new PlayerListWindow
                        {
                            DataContext = new PlayerListViewModel(capture, services.Localization, settings, resources, new PlayerNameDisplayService(services.SettingsService, services.Localization))
                        };
                        players.Show(owner);
                        (window, gameFocused) = (players, () => players.SetAppFocusPresentation(false));
                        break;
                    case SettingsFlyoutViewModel.RotationExplorerKey:
                        RotationExplorerWindow.Open(resources, services.Localization, new DigitalTwinLibrary(twinFolder), twins, settings, services.SettingsService,
                            services.UiScale, owner, activate: false);
                        var explorer = Assert.Single(owner.OwnedWindows.OfType<RotationExplorerWindow>());
                        // FocusClickThrough's part, which has no services here.
                        (window, gameFocused) = (explorer, () => FrameClickThrough.Of(explorer)!.SetAppFocused(false));
                        break;
                    default:
                        DigitalTwinLibraryWindow.Open(new DigitalTwinLibrary(twinFolder), twins, services.Localization, new Dictionary<int, string>(), null, settings,
                            services.UiScale, owner, activate: false);
                        var library = Assert.Single(owner.OwnedWindows.OfType<DigitalTwinLibraryWindow>());
                        // FocusClickThrough's part, which has no services here.
                        (window, gameFocused) = (library, () => FrameClickThrough.Of(library)!.SetAppFocused(false));
                        break;
                }

                window.Position = OffScreen;
                // No frame ticks from here on.
                frameClock.Dispose();
                Dispatcher.UIThread.RunJobs();
                gameFocused();
                if (settings.IsClickableWithoutFocus(frame))
                    settings.ToggleClickableWithoutFocus(frame);
                var clickThrough = FrameClickThrough.Of(window)!;
                Assert.False(settings.IsTitleClickable(frame));
                Assert.Equal((OverlayWindowInputState.ClickThrough, true), (clickThrough.State, IsInputTransparent(window)));

                settings.ToggleTitleClickable(frame);
                // Off the screen the frame is never under the cursor; should it count as under it, where both were.
                Assert.True((clickThrough.State, IsInputTransparent(window)) == (OverlayWindowInputState.ClickThroughArmed, false),
                    $"{clickThrough.State}: the frame at {window.Position}, {window.Bounds.Size}; the cursor at "
                    + (NativeOverlayWindowStyles.TryGetCursorPosition(out var cursor) ? cursor.ToString() : "?"));

                settings.ToggleTitleClickable(frame);
                Assert.Equal((OverlayWindowInputState.ClickThrough, true), (clickThrough.State, IsInputTransparent(window)));

                settings.ToggleClickableWithoutFocus(frame);
                Assert.Equal((OverlayWindowInputState.Interactive, false), (clickThrough.State, IsInputTransparent(window)));
            }
            finally
            {
                skillMonitor?.Close();
                DigitalTwinLibraryWindow.CloseOpen();
                RotationExplorerWindow.CloseOpen();
                foreach (var owned in owner.OwnedWindows.ToArray())
                    owned.Close();
                owner.Close();
                Dispatcher.UIThread.RunJobs();
                Application.Current.Resources.MergedDictionaries.Remove(icons);
                if (Directory.Exists(twinFolder))
                    Directory.Delete(twinFolder, recursive: true);
            }
        });
    }

    // Avalonia's Shutdown() ("Update now", Windows shutting down) closes each frame once more after the meter closed it, when
    // the gone window's Position reads 0,0: the frame keeps the place it saved as it closed (the next start put them all in the
    // top left corner), the skill monitor at 150 % its width (the gone window's scale reads 1) and the rotation explorer its
    // body's width. The group frame's is in GroupFrameSidesTests.
    [Theory]
    [InlineData(SettingsFlyoutViewModel.SkillMonitorKey)]
    [InlineData(SettingsFlyoutViewModel.FightGraphsKey)]
    [InlineData(SettingsFlyoutViewModel.HiddenCubesKey)]
    [InlineData(SettingsFlyoutViewModel.PetFarmingKey)]
    [InlineData(SettingsFlyoutViewModel.MapKey)]
    [InlineData(SettingsFlyoutViewModel.PvpRecapKey)]
    [InlineData(SettingsFlyoutViewModel.PlayerListKey)]
    [InlineData(SettingsFlyoutViewModel.RotationExplorerKey)]
    [InlineData(SettingsFlyoutViewModel.LudraTrialKey)]
    [InlineData(SettingsFlyoutViewModel.NextMechanicKey)]
    [InlineData(SettingsFlyoutViewModel.WorldBossesKey)]
    [InlineData(SettingsFlyoutViewModel.BattleRoyaleKey)]
    [InlineData(SettingsFlyoutViewModel.LeaderBoardKey)]
    public void A_Frame_Closed_Once_More_Keeps_Its_Place(string frame)
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new FrameServices();
            var settings = services.Settings;
            var icons = new IconGeometries();
            Application.Current!.Resources.MergedDictionaries.Add(icons);
            var owner = new Window { Width = 40, Height = 40, ShowActivated = false, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.Manual, Position = OffScreen };
            var capture = new WinDivertCaptureService(new ProcessPortDiscoveryService());
            var resources = new GameResourceService(services.Language);
            var frameClock = new AvaloniaFrameClockService();
            using var twins = new DigitalTwinService();
            SkillMonitorWindowController? skillMonitor = null;
            // The skill monitor saves where the overlay's services are (its own constructor's), shared by the tests: put back.
            var shared = Ioc.Default.GetRequiredService<SettingsService>();
            var sharedBefore = (shared.Current.SkillMonitorPosition, shared.Current.SkillMonitorWidth, shared.Current.SkillMonitorScalePercent);
            try
            {
                owner.Show();
                Window window;
                Func<System.Drawing.Point?> saved;
                Func<int> width = static () => 0;
                switch (frame)
                {
                    case SettingsFlyoutViewModel.SkillMonitorKey:
                        shared.Update(static s => s.SkillMonitorScalePercent = 150);
                        skillMonitor = new SkillMonitorWindowController(capture, resources, services.Localization, services.SettingsService, services.UiScale, settings,
                            services.Watcher);
                        skillMonitor.ShowOrActivate(owner);
                        window = Assert.Single(owner.OwnedWindows.OfType<SkillMonitorWindow>());
                        saved = () => shared.Current.SkillMonitorPosition;
                        width = () => shared.Current.SkillMonitorWidth;
                        break;
                    case SettingsFlyoutViewModel.FightGraphsKey:
                        capture.Scene.Reset(DateTimeOffset.Now);
                        var frameBatch = new UiFrameBatchService();
                        var main = new MainViewModel(capture, new ProcessPortDiscoveryService(), services.Language, resources, new EncounterArchiveService(),
                            new CombatantDetailsFlyoutViewModel(services.Localization, frameBatch), services.Localization, settings, frameBatch);
                        window = new FightGraphsWindow(frameClock, services.UiScale, services.SettingsService)
                        {
                            DataContext = new FightGraphsViewModel(main, settings, new PlayerNameDisplayService(services.SettingsService, services.Localization), services.SettingsService)
                        };
                        window.Show(owner);
                        saved = () => services.SettingsService.Current.FightGraphsPosition;
                        break;
                    case SettingsFlyoutViewModel.RotationExplorerKey:
                        var twinFolder = Path.Combine(Path.GetDirectoryName(services.SettingsService.FilePath)!, "twins");
                        RotationExplorerWindow.Open(resources, services.Localization, new DigitalTwinLibrary(twinFolder), twins, settings, services.SettingsService,
                            services.UiScale, owner);
                        window = Assert.Single(owner.OwnedWindows.OfType<RotationExplorerWindow>());
                        saved = () => services.SettingsService.Current.RotationExplorerPosition;
                        width = () => services.SettingsService.Current.RotationExplorerWidth;
                        break;
                    case SettingsFlyoutViewModel.PetFarmingKey:
                        window = new PetFarmingWindow(frameClock, services.Localization, services.UiScale, services.SettingsService)
                        {
                            DataContext = new PetFarmingViewModel(capture, services.Localization, settings, resources)
                        };
                        window.Show(owner);
                        saved = () => services.SettingsService.Current.PetFarmingPosition;
                        break;
                    case SettingsFlyoutViewModel.MapKey:
                        window = new MapWindow(frameClock, services.UiScale, services.SettingsService) { DataContext = new MapViewModel(capture, settings) };
                        window.Show(owner);
                        saved = () => services.SettingsService.Current.MapPosition;
                        break;
                    case SettingsFlyoutViewModel.PvpRecapKey:
                        window = new PvpRecapWindow(frameClock, services.UiScale, services.SettingsService)
                        {
                            DataContext = new PvpRecapViewModel(capture, services.Localization, settings, resources, new PlayerNameDisplayService(services.SettingsService, services.Localization))
                        };
                        window.Show(owner);
                        saved = () => services.SettingsService.Current.PvpRecapPosition;
                        break;
                    case SettingsFlyoutViewModel.PlayerListKey:
                        window = new PlayerListWindow(frameClock, services.UiScale, services.SettingsService)
                        {
                            DataContext = new PlayerListViewModel(capture, services.Localization, settings, resources, new PlayerNameDisplayService(services.SettingsService, services.Localization))
                        };
                        window.Show(owner);
                        saved = () => services.SettingsService.Current.PlayerListPosition;
                        break;
                    case SettingsFlyoutViewModel.LudraTrialKey:
                        window = new LudraTrialWindow(settings, services.SettingsService, services.UiScale, capture);
                        window.Show(owner);
                        saved = () => services.SettingsService.Current.LudraTrialPosition;
                        break;
                    case SettingsFlyoutViewModel.NextMechanicKey:
                        window = new NextMechanicWindow(settings, services.SettingsService, services.UiScale, capture, BossMechanics.Load(resources, services.SettingsService));
                        window.Show(owner);
                        saved = () => services.SettingsService.Current.NextMechanicPosition;
                        break;
                    case SettingsFlyoutViewModel.WorldBossesKey:
                        window = new WorldBossesWindow(settings, services.SettingsService, services.UiScale, new WorldBossesViewModel(services.SettingsService, resources, services.Localization));
                        window.Show(owner);
                        saved = () => services.SettingsService.Current.WorldBossesPosition;
                        break;
                    case SettingsFlyoutViewModel.BattleRoyaleKey or SettingsFlyoutViewModel.LeaderBoardKey:
                        var isBoard = frame == SettingsFlyoutViewModel.LeaderBoardKey;
                        window = new BattleRoyaleWindow(settings, services.SettingsService, services.UiScale, capture, resources,
                            new PlayerNameDisplayService(services.SettingsService, services.Localization), isBoard);
                        window.Show(owner);
                        saved = () => isBoard ? services.SettingsService.Current.LeaderBoardPosition : services.SettingsService.Current.BattleRoyalePosition;
                        break;
                    default:
                        window = new HiddenCubesWindow(frameClock, services.Localization, services.UiScale, services.SettingsService)
                        {
                            DataContext = new HiddenCubesViewModel(capture, services.Localization, settings)
                        };
                        window.Show(owner);
                        saved = () => services.SettingsService.Current.HiddenCubesPosition;
                        break;
                }

                // On the screen (these two frames don't stay far off it), away from its corner.
                var screen = window.Screens.Primary!.WorkingArea;
                window.Position = new PixelPoint(screen.X + screen.Width / 2, screen.Y + 100);
                frameClock.Dispose();
                Dispatcher.UIThread.RunJobs();
                var spot = new System.Drawing.Point(window.Position.X, window.Position.Y);
                Assert.NotEqual(new System.Drawing.Point(0, 0), spot);

                window.Close();
                Dispatcher.UIThread.RunJobs();
                var (place, widthThen) = (saved(), width());
                Assert.Equal(spot, place);

                window.Close();
                Dispatcher.UIThread.RunJobs();
                Assert.Equal((place, widthThen), (saved(), width()));
            }
            finally
            {
                skillMonitor?.Close();
                foreach (var owned in owner.OwnedWindows.ToArray())
                    owned.Close();
                owner.Close();
                Dispatcher.UIThread.RunJobs();
                Application.Current.Resources.MergedDictionaries.Remove(icons);
                shared.Update(s => (s.SkillMonitorPosition, s.SkillMonitorWidth, s.SkillMonitorScalePercent) = sharedBefore);
            }
        });
    }

    // A frame not clickable without focus whose title line takes clicks: the click there that brings the overlay to the
    // front from the game only gives it focus, also on the eye, which shows up with that focus (Windows activates the frame
    // before the press reaches it). The next press on the eye presses it.
    [Fact]
    public void The_Click_On_A_Title_Line_That_Gives_Focus_Presses_No_Button()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new FrameServices();
            var settings = services.Settings;
            var icons = new IconGeometries();
            Application.Current!.Resources.MergedDictionaries.Add(icons);
            var frameClock = new AvaloniaFrameClockService();
            var window = new GroupFrameWindow(frameClock, services.Localization, services.UiScale, services.SettingsService)
            {
                DataContext = new GroupFrameViewModel(new WinDivertCaptureService(new ProcessPortDiscoveryService()), new GameResourceService(services.Language),
                    services.Localization, settings)
            };
            try
            {
                window.Show();
                window.Position = OffScreen;
                frameClock.Dispose();
                settings.ToggleTitleClickable(SettingsFlyoutViewModel.GroupFrameKey);
                window.SetAppFocusPresentation(false);
                Assert.Equal(OverlayWindowInputState.ClickThroughArmed, FrameClickThrough.Of(window)!.State);

                // WM_MOUSEACTIVATE with the game in front, the frame activated, then the button-down.
                var focusPress = FocusPress.Of(window);
                focusPress.Message(0x0021, static () => false);
                window.SetAppFocusPresentation(true);
                Dispatcher.UIThread.RunJobs();
                var eye = window.GetVisualDescendants().OfType<Button>().Single(button => Equals(ToolTip.GetTip(button), services.Localization["Frame_MinimizeTip"]));
                focusPress.Message(0x0201, static () => true);
                Press(window, eye);
                Assert.False(eye.IsPressed);

                focusPress.Message(0x0201, static () => true);
                Press(window, eye);
                Assert.True(eye.IsPressed);
            }
            finally
            {
                window.Close();
                Dispatcher.UIThread.RunJobs();
                Application.Current.Resources.MergedDictionaries.Remove(icons);
            }
        });
    }

    // A window laid out like a frame, far off the screen: a title line of 20 over a body of 100, 200 wide.
    private static (Window Window, StackPanel Root, Border TitleLine) Frame()
    {
        var titleLine = new Border { Height = 20, Background = Brushes.Transparent };
        var root = new StackPanel { Width = 200, Children = { titleLine, new Border { Height = 100, Background = Brushes.Transparent } } };
        var window = new Window
        {
            Content = root,
            SizeToContent = SizeToContent.WidthAndHeight,
            ShowActivated = false,
            ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.Manual,
            Position = OffScreen,
        };
        return (window, root, titleLine);
    }

    // The mouse moving over the frame at a point of it, as Avalonia passes that on while the window takes the mouse.
    private static void MoveOver(Control root, Point at)
    {
        var window = TopLevel.GetTopLevel(root)!;
        root.RaiseEvent(new PointerEventArgs(InputElement.PointerMovedEvent, root, new Pointer(Pointer.GetNextFreeId(), PointerType.Mouse, true), window,
            root.TranslatePoint(at, window)!.Value, 0, new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.Other), KeyModifiers.None));
    }

    // A left press in the middle of the target, as the mouse sends it.
    private static void Press(Window window, Control target)
    {
        var pointer = new Pointer(Pointer.GetNextFreeId(), PointerType.Mouse, true);
        var at = target.TranslatePoint(new Point(target.Bounds.Width / 2, target.Bounds.Height / 2), window)!.Value;
        target.RaiseEvent(new PointerPressedEventArgs(target, pointer, window, at, 0,
            new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed), KeyModifiers.None));
    }

    private static bool IsInputTransparent(Window window)
    {
        Assert.True(NativeOverlayWindowStyles.TryGetInputTransparentStyles(window, out _, out var isTransparent));
        return isTransparent;
    }

    // A frame's settings, in a folder of their own (the rotation explorer keeps its file next to them).
    private sealed class FrameServices : IDisposable
    {
        public FrameServices()
        {
            (Localization, _) = ViewTestServices.Get();
            SettingsService = new SettingsService(Path.Combine(Path.GetTempPath(), $"aion2flow-clickthrough-{Guid.NewGuid():N}", "settings.json"));
            UiScale = new UiScaleService(SettingsService);
            Settings = new SettingsFlyoutViewModel(Localization, Language, SettingsService, new PlayerNameDisplayService(SettingsService, Localization), UiScale,
                new AppUpdateService(), Watcher, new GlobalHotkeyService());
        }

        public LocalizationService Localization { get; }

        public LanguageService Language { get; } = new();

        public SettingsService SettingsService { get; }

        public UiScaleService UiScale { get; }

        public ProcessForegroundWatcher Watcher { get; } = new();

        public SettingsFlyoutViewModel Settings { get; }

        public void Dispose()
        {
            UiScale.Dispose();
            Watcher.Dispose();
            var folder = Path.GetDirectoryName(SettingsService.FilePath)!;
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }
}
