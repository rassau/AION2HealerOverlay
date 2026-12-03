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

// The Players in sight frame: placed anywhere, with its own size and opacity, and like the PvP death recap see-through for the
// mouse while the game has focus (its hand changes that, as its column heads and hover texts need the mouse).
public partial class PlayerListWindow : Window
{
    private readonly AvaloniaFrameClockService _frameClock;
    private readonly UiScaleService _uiScale;
    private readonly SettingsService _settingsService;
    private readonly DispatcherTimer _persistPositionTimer = new() { Interval = TimeSpan.FromMilliseconds(300) };
    private bool _frameClockAttached;

    public PlayerListWindow()
        : this(
            Ioc.Default.GetRequiredService<AvaloniaFrameClockService>(),
            Ioc.Default.GetRequiredService<UiScaleService>(),
            Ioc.Default.GetRequiredService<SettingsService>())
    {
    }

    public PlayerListWindow(AvaloniaFrameClockService frameClock, UiScaleService uiScale, SettingsService settingsService)
    {
        _frameClock = frameClock;
        _uiScale = uiScale;
        _settingsService = settingsService;
        _persistPositionTimer.Tick += (_, _) =>
        {
            _persistPositionTimer.Stop();
            PersistPosition();
        };
        InitializeComponent();
    }

    public new PlayerListViewModel DataContext
    {
        get => (PlayerListViewModel)base.DataContext!;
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
        if (_settingsService.Current.PlayerListPosition is { } position)
            Position = new PixelPoint(position.X, position.Y);
        PositionChanged += (_, _) =>
        {
            _persistPositionTimer.Stop();
            _persistPositionTimer.Start();
        };
        var settings = DataContext.Settings;
        FrameLook.Attach(this, settings, static s => s.PlayerListOpacityPercent, static s => s.PlayerListScalePercent, _uiScale);
        FrameChrome.Attach(this, FrameRoot, TitleLine, settings, SettingsFlyoutViewModel.PlayerListKey);
        FrameChrome.AttachHand(this, HandButton, settings, SettingsFlyoutViewModel.PlayerListKey);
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

    // Also while minimized (see PlayerListViewModel.ProcessUiFrame).
    private void OnAnimationFrame(object? sender, AvaloniaFrameEventArgs e) => DataContext.ProcessUiFrame();

    private void SettingsClicked(object? sender, RoutedEventArgs e) => SettingsWindow.Open(DataContext.Settings, SettingsTab.PlayerList, _uiScale);

    private void EyeClicked(object? sender, RoutedEventArgs e) => DataContext.Settings.ToggleMinimized(SettingsFlyoutViewModel.PlayerListKey);

    private void CloseClicked(object? sender, RoutedEventArgs e) => DataContext.Settings.PlayerListEnabled = false;

    // Not once it's closed (see GroupFrameWindow.PersistPosition).
    private void PersistPosition()
    {
        if (PlatformImpl is null)
            return;

        var corner = new System.Drawing.Point(Position.X, Position.Y);
        _settingsService.Update(settings => settings.PlayerListPosition = corner);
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
