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

// The MVP frame: placed anywhere, with its own size and opacity, and like the PvP death recap see-through for the mouse
// while the game has focus (its hand changes that, as hovering a card's title needs the mouse). Nothing to do per frame: the
// view model sets what it shows.
public partial class MvpWindow : Window
{
    private readonly UiScaleService _uiScale;
    private readonly SettingsService _settingsService;
    private readonly DispatcherTimer _persistPositionTimer = new() { Interval = TimeSpan.FromMilliseconds(300) };

    public MvpWindow()
        : this(Ioc.Default.GetRequiredService<UiScaleService>(), Ioc.Default.GetRequiredService<SettingsService>())
    {
    }

    public MvpWindow(UiScaleService uiScale, SettingsService settingsService)
    {
        _uiScale = uiScale;
        _settingsService = settingsService;
        _persistPositionTimer.Tick += (_, _) =>
        {
            _persistPositionTimer.Stop();
            PersistPosition();
        };
        InitializeComponent();
    }

    public new MvpViewModel DataContext
    {
        get => (MvpViewModel)base.DataContext!;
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
        if (_settingsService.Current.MvpPosition is { } position)
            Position = new PixelPoint(position.X, position.Y);
        PositionChanged += (_, _) =>
        {
            _persistPositionTimer.Stop();
            _persistPositionTimer.Start();
        };
        var settings = DataContext.Settings;
        FrameLook.Attach(this, settings, static s => s.MvpOpacityPercent, static s => s.MvpScalePercent, _uiScale);
        FrameChrome.Attach(this, FrameRoot, TitleLine, settings, SettingsFlyoutViewModel.MvpKey);
        FrameChrome.AttachHand(this, HandButton, settings, SettingsFlyoutViewModel.MvpKey);
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        _persistPositionTimer.Stop();
        PersistPosition();
        base.OnClosing(e);
    }

    private void SettingsClicked(object? sender, RoutedEventArgs e) => SettingsWindow.Open(DataContext.Settings, SettingsTab.Mvp, _uiScale);

    private void EyeClicked(object? sender, RoutedEventArgs e) => DataContext.Settings.ToggleMinimized(SettingsFlyoutViewModel.MvpKey);

    private void CloseClicked(object? sender, RoutedEventArgs e) => DataContext.Settings.MvpEnabled = false;

    // Not once it's closed (see GroupFrameWindow.PersistPosition).
    private void PersistPosition()
    {
        if (PlatformImpl is null)
            return;

        var corner = new System.Drawing.Point(Position.X, Position.Y);
        _settingsService.Update(settings => settings.MvpPosition = corner);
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
