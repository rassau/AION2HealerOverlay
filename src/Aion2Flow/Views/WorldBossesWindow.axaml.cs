using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.ViewModels;
using CommunityToolkit.Mvvm.DependencyInjection;

namespace Cloris.Aion2Flow.Views;

// The frame "World bosses" (build 159, the user's wish, 30 Dec 2026): when the world bosses ticked in the settings come
// (WorldBossesViewModel). Those ticked for a notice show from a few minutes before, with a sound, and a second one shortly before;
// those ticked to always show all the time, and so do the next three to come on your side's home map unless that's turned off (build
// 162). Below them, while the game's own map window is open, that map has its bosses, the next one or three marked (WorldBossMap,
// build 161, the user's wishes of 31 Dec 2026). Turned on by its button in the meter's title line (off at first), it shows nothing
// while the game has focus and neither a boss nor the map is in it. The mouse always goes through it while the game has focus, as
// through the frame "Next mechanic" (NextMechanicWindow, which this one goes by).
public partial class WorldBossesWindow : Window
{
    private readonly SettingsFlyoutViewModel _settings;
    private readonly SettingsService _settingsService;
    private readonly UiScaleService _uiScale;
    private readonly WorldBossesViewModel _bosses;
    private readonly DispatcherTimer _persistPositionTimer = new() { Interval = TimeSpan.FromMilliseconds(300) };

    // Runs while the game's own map window is open: that long after the last sign of it (WorldBossTimes.MapWindowSeen) it counts as
    // closed, as the game tells nothing as you close it.
    internal DispatcherTimer GameMap { get; } = new() { Interval = TimeSpan.FromMilliseconds(1_400) };

    public WorldBossesWindow()
        : this(Ioc.Default.GetRequiredService<SettingsFlyoutViewModel>(), Ioc.Default.GetRequiredService<SettingsService>(), Ioc.Default.GetRequiredService<UiScaleService>(),
            Ioc.Default.GetRequiredService<WorldBossesViewModel>())
    {
    }

    internal WorldBossesWindow(SettingsFlyoutViewModel settings, SettingsService settingsService, UiScaleService uiScale, WorldBossesViewModel bosses)
    {
        _settings = settings;
        _settingsService = settingsService;
        _uiScale = uiScale;
        _bosses = bosses;
        _persistPositionTimer.Tick += (_, _) =>
        {
            _persistPositionTimer.Stop();
            PersistPosition();
        };
        GameMap.Tick += (_, _) =>
        {
            GameMap.Stop();
            ShowMap();
        };
        DataContext = bosses;
        InitializeComponent();
        MapPart.DataContext = settings;
        // With the body's border, 1 px on each side.
        Inside.SizeChanged += (_, e) => TitleLine.MinWidth = e.NewSize.Width + 2;
        FrameGrip.Attach(this, Grip, () => settings.WorldBossesScalePercent, percent => settings.WorldBossesScalePercent = percent, settings.SaveOverlayOpacity);
        // Where it was last, while that's on a screen.
        if (settingsService.Current.WorldBossesPosition is { } corner && settings.IsOnScreen?.Invoke(corner) != false)
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Position = new PixelPoint(corner.X, corner.Y);
        }
    }

    // Open while WorldBossesEnabled is on and its feature isn't switched off, for as long as owner (the meter) is open. The
    // bosses' clock runs all that time, the frame open or not: the settings' list shows the times too, and what the game told
    // is kept for later. Returns the clock, which the tests stop: their steps go by times of their own.
    internal static DispatcherTimer Follow(Window owner, SettingsFlyoutViewModel settings, SettingsService settingsService, UiScaleService uiScale, WorldBossesViewModel bosses)
    {
        var clock = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        clock.Tick += (_, _) =>
        {
            // The next step is set first: a DispatcherTimer stops for good once a handler of its throws.
            clock.Stop();
            clock.Start();
            if (settings.WorldBossesFeatureEnabled)
                bosses.Step(WorldBossTimes.Now);
        };
        clock.Start();
        owner.Closed += (_, _) => clock.Stop();
        FocusClickThrough.Follow(owner, settings, SettingsFlyoutViewModel.WorldBossesKey, () => new WorldBossesWindow(settings, settingsService, uiScale, bosses));
        return clock;
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        PositionChanged += (_, _) =>
        {
            _persistPositionTimer.Stop();
            _persistPositionTimer.Start();
        };
        FrameLook.Attach(this, _settings, static s => s.WorldBossesOpacityPercent, static s => s.WorldBossesScalePercent, _uiScale);
        FrameChrome.Attach(this, FrameRoot, TitleLine, _settings, SettingsFlyoutViewModel.WorldBossesKey);
        // After the chrome: it takes over the chrome's FrameClickThrough.
        FocusClickThrough.Attach(this, SettingsFlyoutViewModel.WorldBossesKey);
        TopmostFollower.Attach(this, _settings);
        _bosses.Stepped += Refresh;
        WorldBossTimes.MapWindowSeen += GameMapSeen;
        Refresh();
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        _persistPositionTimer.Stop();
        PersistPosition();
        // Closed by Alt+F4 it's turned off, once it's gone: its button is gold only while it's on.
        if (e is { CloseReason: WindowCloseReason.WindowClosing, IsProgrammatic: false })
            Dispatcher.UIThread.Post(() => _settings.WorldBossesEnabled = false);
        base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        _bosses.Stepped -= Refresh;
        WorldBossTimes.MapWindowSeen -= GameMapSeen;
        GameMap.Stop();
        base.OnClosed(e);
    }

    // Which bosses it has now, in its lines and on the map, and the sound for a reminder that's just due, with the frame folded too:
    // of both at once the second's, as only one sound plays at a time.
    private void Refresh()
    {
        var three = _settings.WorldBossesNextThree;
        var (first, second) = _bosses.Show(_settings.WorldBossesMinutes, _settings.WorldBossesSecondEnabled ? _settings.WorldBossesSecondMinutes : 0, three);
        if (second)
            _settings.PlayWorldBossesSecondSound();
        else if (first && _settings.WorldBossesSoundEnabled)
            _settings.PlayWorldBossesSound();
        Note.Text = _settings.Localization[three ? "WorldBosses_EmptyThree" : "WorldBosses_Empty"];
        Classes.Set("rows", _bosses.Shown.Count > 0);
        Map.Show(_bosses.Home, _bosses.Spots);
        (Route.Text, Route.IsVisible) = (_bosses.Route, _bosses.Route.Length > 0);
        ShowMap();
    }

    // Whether there's a map ("map") and whether it shows while the game has focus ("open"): with the game's own, or always, as set. The
    // window goes by its content again each time: a drag may stop that (WindowDrag).
    private void ShowMap()
    {
        Classes.Set("map", _bosses.Home != 0);
        Classes.Set("open", _bosses.Home != 0 && (_settings.WorldBossesMap == AggroColumnMode.Show || _settings.WorldBossesMap == AggroColumnMode.Auto && GameMap.IsEnabled));
        WindowDrag.SizeToContentAgain(this, SizeToContent.WidthAndHeight);
    }

    // Called on the capture's thread.
    private void GameMapSeen() => Dispatcher.UIThread.Post(() =>
    {
        GameMap.Stop();
        GameMap.Start();
        ShowMap();
    });

    private void SettingsClicked(object? sender, RoutedEventArgs e) => SettingsWindow.Open(_settings, SettingsTab.WorldBosses, _uiScale);

    private void EyeClicked(object? sender, RoutedEventArgs e) => _settings.ToggleMinimized(SettingsFlyoutViewModel.WorldBossesKey);

    private void CloseClicked(object? sender, RoutedEventArgs e) => _settings.WorldBossesEnabled = false;

    // Not once it's closed (see GroupFrameWindow.PersistPosition).
    private void PersistPosition()
    {
        if (PlatformImpl is null)
            return;

        var corner = new System.Drawing.Point(Position.X, Position.Y);
        _settingsService.Update(settings => settings.WorldBossesPosition = corner);
    }

    private void DragWindow(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            e.Handled = true;
            WindowDrag.Move(this, e);
        }
    }
}
