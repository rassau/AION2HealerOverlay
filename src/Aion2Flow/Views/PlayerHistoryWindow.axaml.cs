using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.ViewModels;
using CommunityToolkit.Mvvm.DependencyInjection;

namespace Cloris.Aion2Flow.Views;

// The player history (see PlayerHistoryViewModel); one at a time, opened from the meter's title bar, a scene, or a click on
// a player in the player recap frame. It opens where it was last.
public partial class PlayerHistoryWindow : Window
{
    private static PlayerHistoryWindow? _open;
    private readonly DispatcherTimer _persistPositionTimer = new() { Interval = TimeSpan.FromMilliseconds(300) };
    private SettingsService? _settingsService;

    public PlayerHistoryWindow()
    {
        InitializeComponent();
    }

    // Open (minimized too) or not, for the meter's navigation button, gold while it is.
    public static bool IsOpen => _open is not null;

    public static event Action? OpenChanged;

    // A scene or the nav button's second click.
    public static void CloseOpen() => _open?.Close();

    // The settings, for the eye (set by Open).
    internal SettingsFlyoutViewModel? Settings { get; private set; }

    // Opens the history (at a player: select), or brings the open one up (at that player); one folded with its eye unfolds for
    // the player, as the tour unfolds the twin library. activate: false when a scene opens it (a shortcut pressed in game,
    // which keeps the focus). What it needs comes from the app's services.
    public static void Open(Window? owner, (int ServerId, string Name)? select = null, bool activate = true)
    {
        var settings = Ioc.Default.GetRequiredService<SettingsFlyoutViewModel>();
        if (select is not null && settings.IsMinimized(SettingsFlyoutViewModel.PlayerHistoryKey))
            settings.ToggleMinimized(SettingsFlyoutViewModel.PlayerHistoryKey);
        if (_open is not null)
        {
            if (select is { } player && _open.DataContext is PlayerHistoryViewModel shown)
            {
                _open.KeepNote();
                shown.Select(player.ServerId, player.Name);
            }

            _open.Activate();
            return;
        }

        var resources = Ioc.Default.GetRequiredService<GameResourceService>();
        var settingsService = Ioc.Default.GetRequiredService<SettingsService>();
        var uiScale = Ioc.Default.GetRequiredService<UiScaleService>();
        var viewModel = new PlayerHistoryViewModel(Ioc.Default.GetRequiredService<PlayerHistoryStore>(), settings.Localization, resources.ResolveMapName,
            resources.ResolveServerName, settingsService);
        if (select is { } chosen)
            viewModel.Select(chosen.ServerId, chosen.Name);
        var window = _open = new PlayerHistoryWindow { DataContext = viewModel, Settings = settings, _settingsService = settingsService };
        // Where it was last, while that's on a screen.
        if (settingsService.Current.PlayerHistoryPosition is { } corner && settings.IsOnScreen?.Invoke(corner) != false)
        {
            window.WindowStartupLocation = WindowStartupLocation.Manual;
            window.Position = new PixelPoint(corner.X, corner.Y);
        }

        window._persistPositionTimer.Tick += (_, _) =>
        {
            window._persistPositionTimer.Stop();
            window.PersistPosition();
        };
        window.Closed += (_, _) =>
        {
            viewModel.Dispose();
            _open = null;
            OpenChanged?.Invoke();
        };
        window.ShowActivated = activate;
        if (owner is null)
            window.Show();
        else
            window.Show(owner);
        // As the twin library: FrameLook wraps the content first (its own size and opacity, the user's wish, 16 Dec 2026),
        // FocusClickThrough reuses the chrome's FrameClickThrough.
        FrameLook.Attach(window, settings, static s => s.PlayerHistoryOpacityPercent, static s => s.PlayerHistoryScalePercent, uiScale);
        FrameChrome.Attach(window, window.HistoryRoot, window.TitleLine, settings, SettingsFlyoutViewModel.PlayerHistoryKey);
        FrameChrome.AttachHand(window, window.HandButton, settings, SettingsFlyoutViewModel.PlayerHistoryKey);
        // The gear: the settings at the tab the history shares with the recap frame.
        window.GearButton.Click += (_, _) => SettingsWindow.Open(settings, SettingsTab.PlayerHistory, uiScale);
        FocusClickThrough.Attach(window, SettingsFlyoutViewModel.PlayerHistoryKey);
        TopmostFollower.Attach(window, settings);
        // After Show: the place it opened at isn't a move.
        window.PositionChanged += (_, _) =>
        {
            window._persistPositionTimer.Stop();
            window._persistPositionTimer.Start();
        };
        OpenChanged?.Invoke();
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        KeepNote();
        _persistPositionTimer.Stop();
        PersistPosition();
        base.OnClosing(e);
    }

    // A note still being typed (its box hasn't lost focus) is kept before the window closes or opens another player.
    private void KeepNote()
    {
        if (DataContext is PlayerHistoryViewModel { Opened: not null } viewModel)
            viewModel.OpenedNote = NoteBox.Text;
    }

    // Not once it's closed (see RotationExplorerWindow.PersistPosition).
    private void PersistPosition()
    {
        if (PlatformImpl is null || _settingsService is null)
            return;

        var corner = new System.Drawing.Point(Position.X, Position.Y);
        _settingsService.Update(settings => settings.PlayerHistoryPosition = corner);
    }

    private void CloseClicked(object? sender, RoutedEventArgs e) => Close();

    private void EyeClicked(object? sender, RoutedEventArgs e) => Settings?.ToggleMinimized(SettingsFlyoutViewModel.PlayerHistoryKey);

    private void DragWindow(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            WindowDrag.Move(this, e);
    }
}
