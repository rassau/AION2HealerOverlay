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

// The player recap frame (see PlayerRecapViewModel): placed anywhere, with its own size and opacity, and like the other
// frames see-through for the mouse while the game has focus as its hand says. It reads your group each animation frame (only
// a change does anything); a click on a player opens them in the player history.
public partial class PlayerRecapWindow : Window
{
    private readonly AvaloniaFrameClockService _frameClock;
    private readonly UiScaleService _uiScale;
    private readonly SettingsService _settingsService;
    private readonly SettingsFlyoutViewModel _settings;
    private readonly DispatcherTimer _persistPositionTimer = new() { Interval = TimeSpan.FromMilliseconds(300) };
    private bool _frameClockAttached;

    public PlayerRecapWindow()
        : this(
            Ioc.Default.GetRequiredService<AvaloniaFrameClockService>(),
            Ioc.Default.GetRequiredService<UiScaleService>(),
            Ioc.Default.GetRequiredService<SettingsService>(),
            Ioc.Default.GetRequiredService<SettingsFlyoutViewModel>())
    {
    }

    public PlayerRecapWindow(AvaloniaFrameClockService frameClock, UiScaleService uiScale, SettingsService settingsService, SettingsFlyoutViewModel settings)
    {
        _frameClock = frameClock;
        _uiScale = uiScale;
        _settingsService = settingsService;
        _settings = settings;
        _persistPositionTimer.Tick += (_, _) =>
        {
            _persistPositionTimer.Stop();
            PersistPosition();
        };
        InitializeComponent();
    }

    public new PlayerRecapViewModel DataContext
    {
        get => (PlayerRecapViewModel)base.DataContext!;
        set => base.DataContext = value;
    }

    // Click-through while the game has focus as its settings say (FrameClickThrough, from its chrome).
    public void SetAppFocusPresentation(bool appFocused)
    {
        FrameRoot.Classes.Set("interactive", appFocused);
        FrameClickThrough.Of(this)?.SetAppFocused(appFocused);
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        if (_settingsService.Current.PlayerRecapPosition is { } position)
            Position = new PixelPoint(position.X, position.Y);
        PositionChanged += (_, _) =>
        {
            _persistPositionTimer.Stop();
            _persistPositionTimer.Start();
        };
        // Its own size and opacity (the user's wish, 16 Dec 2026).
        FrameLook.Attach(this, _settings, static s => s.PlayerRecapOpacityPercent, static s => s.PlayerRecapScalePercent, _uiScale);
        FrameChrome.Attach(this, FrameRoot, TitleLine, _settings, SettingsFlyoutViewModel.PlayerRecapKey);
        FrameChrome.AttachHand(this, HandButton, _settings, SettingsFlyoutViewModel.PlayerRecapKey);
        if (_frameClockAttached)
            return;

        _frameClockAttached = true;
        _frameClock.Frame += OnAnimationFrame;
        _frameClock.Attach(this);
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        _persistPositionTimer.Stop();
        PersistPosition();
        base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        if (_frameClockAttached)
        {
            _frameClock.Frame -= OnAnimationFrame;
            _frameClock.Detach(this);
            _frameClockAttached = false;
        }

        base.OnClosed(e);
    }

    private void OnAnimationFrame(object? sender, AvaloniaFrameEventArgs e) => DataContext.ProcessUiFrame();

    // A player's card: their runs in the player history (not while it's switched off; the recap closes with it).
    private void RowClicked(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: PlayerHistoryRow row } && _settings.PlayerHistoryFeatureEnabled)
            PlayerHistoryWindow.Open(Owner as Window, (row.Player.ServerId, row.Player.Name));
    }

    private void SettingsClicked(object? sender, RoutedEventArgs e) => SettingsWindow.Open(_settings, SettingsTab.PlayerHistory, _uiScale);

    private void EyeClicked(object? sender, RoutedEventArgs e) => _settings.ToggleMinimized(SettingsFlyoutViewModel.PlayerRecapKey);

    private void CloseClicked(object? sender, RoutedEventArgs e) => _settings.PlayerRecapEnabled = false;

    // Not once it's closed (see GroupFrameWindow.PersistPosition).
    private void PersistPosition()
    {
        if (PlatformImpl is null)
            return;

        var corner = new System.Drawing.Point(Position.X, Position.Y);
        _settingsService.Update(settings => settings.PlayerRecapPosition = corner);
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
