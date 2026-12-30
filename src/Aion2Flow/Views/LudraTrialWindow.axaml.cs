using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Cloris.Aion2Flow.Capture;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.ViewModels;
using CommunityToolkit.Mvvm.DependencyInjection;

namespace Cloris.Aion2Flow.Views;

// The frame for Ludra's Trial (build 153, the user's wish, 28 Dec 2026): the floor's 36 squares large, the safe one in green,
// and you (LudraTrialView). Turned on by its button in the meter's title line (off at first) it's open and armed, and shows
// nothing while the game has focus until the safe square comes into sight: then its body shows by itself, folded or not,
// until that square leaves (Refresh); no window opens or takes the focus for it. While the overlay has focus it shows an
// empty floor, to place it and set its size (LudraTrialSize: its corner grip and its settings tab). The mouse always goes
// through it while the game has focus, so that it never takes a click in a fight: it has no hand and none of the settings
// for that (it isn't in SettingsFlyoutViewModel.ClickableFrames).
public partial class LudraTrialWindow : Window
{
    private readonly SettingsFlyoutViewModel _settings;
    private readonly SettingsService _settingsService;
    private readonly UiScaleService _uiScale;
    private readonly DispatcherTimer _persistPositionTimer = new() { Interval = TimeSpan.FromMilliseconds(300) };
    private Point _gripOffset;

    public LudraTrialWindow()
        : this(Ioc.Default.GetRequiredService<SettingsFlyoutViewModel>(), Ioc.Default.GetRequiredService<SettingsService>(), Ioc.Default.GetRequiredService<UiScaleService>(),
            Ioc.Default.GetRequiredService<WinDivertCaptureService>())
    {
    }

    public LudraTrialWindow(SettingsFlyoutViewModel settings, SettingsService settingsService, UiScaleService uiScale, WinDivertCaptureService captureService)
    {
        _settings = settings;
        _settingsService = settingsService;
        _uiScale = uiScale;
        Trial = new LudraTrialViewModel(captureService, settings);
        _persistPositionTimer.Tick += (_, _) =>
        {
            _persistPositionTimer.Stop();
            PersistPosition();
        };
        // The next step is set first: a DispatcherTimer stops for good once a handler of its throws.
        Clock.Tick += (_, _) =>
        {
            Clock.Stop();
            Clock.Start();
            Step();
        };
        DataContext = settings;
        InitializeComponent();
        // Where it was last, while that's on a screen.
        if (settingsService.Current.LudraTrialPosition is { } corner && settings.IsOnScreen?.Invoke(corner) != false)
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Position = new PixelPoint(corner.X, corner.Y);
        }
    }

    internal LudraTrialViewModel Trial { get; }

    // While the window is open, folded or not (the tests stop it: they have no capture, so its steps would end their trial).
    internal DispatcherTimer Clock { get; } = new() { Interval = TimeSpan.FromMilliseconds(100) };

    // Open while LudraTrialEnabled is on and its feature isn't switched off, for as long as owner (the meter) is open.
    public static void Follow(Window owner, SettingsFlyoutViewModel settings, SettingsService settingsService, UiScaleService uiScale, WinDivertCaptureService captureService) =>
        FocusClickThrough.Follow(owner, settings, SettingsFlyoutViewModel.LudraTrialKey, () => new LudraTrialWindow(settings, settingsService, uiScale, captureService));

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        PositionChanged += (_, _) =>
        {
            _persistPositionTimer.Stop();
            _persistPositionTimer.Start();
        };
        FrameLook.Attach(this, _settings, static s => s.LudraTrialOpacityPercent);
        FrameChrome.Attach(this, FrameRoot, TitleLine, _settings, SettingsFlyoutViewModel.LudraTrialKey);
        // After the chrome: it takes over the chrome's FrameClickThrough.
        FocusClickThrough.Attach(this, SettingsFlyoutViewModel.LudraTrialKey);
        TopmostFollower.Attach(this, _settings);
        Clock.Start();
        Step();
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        _persistPositionTimer.Stop();
        PersistPosition();
        // Closed by Alt+F4 it's turned off, once it's gone: its button is gold only while it's armed.
        if (e is { CloseReason: WindowCloseReason.WindowClosing, IsProgrammatic: false })
            Dispatcher.UIThread.Post(() => _settings.LudraTrialEnabled = false);
        base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        Clock.Stop();
        base.OnClosed(e);
    }

    private void Step()
    {
        Trial.ProcessUiFrame();
        Refresh();
    }

    // The body shows while a trial runs (the "trial" class) and is never folded then, whatever the eye, a click on the title
    // line or "minimize all" says (FrameChrome puts the class back on at each of them, so this looks after it at every step);
    // folded again once it's over. The window goes by its content again at every step too: a drag may stop that (WindowDrag),
    // and the floor would be cut off as the frame unfolds or is made larger.
    internal void Refresh()
    {
        var trial = Trial.Shown;
        Classes.Set("trial", trial is not null);
        FrameRoot.Classes.Set("minimized", trial is null && _settings.IsMinimized(SettingsFlyoutViewModel.LudraTrialKey));
        WindowDrag.SizeToContentAgain(this, SizeToContent.WidthAndHeight);
        Floor.Show(trial);
    }

    private void SettingsClicked(object? sender, RoutedEventArgs e) => SettingsWindow.Open(_settings, SettingsTab.LudraTrial, _uiScale);

    private void EyeClicked(object? sender, RoutedEventArgs e) => _settings.ToggleMinimized(SettingsFlyoutViewModel.LudraTrialKey);

    private void CloseClicked(object? sender, RoutedEventArgs e) => _settings.LudraTrialEnabled = false;

    // The corner grip: the Size setting follows the mouse by the larger of its two directions, as the floor is square, and is
    // saved once let go, like its slider.
    private void GripPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            return;

        var at = e.GetPosition(Body);
        _gripOffset = new Point(Body.Width - at.X, Body.Height - at.Y);
        e.Pointer.Capture(Grip);
        e.Handled = true;
    }

    private void GripMoved(object? sender, PointerEventArgs e)
    {
        if (!ReferenceEquals(e.Pointer.Captured, Grip))
            return;

        var at = e.GetPosition(Body) + _gripOffset;
        _settings.LudraTrialSize = (int)Math.Clamp(Math.Round(Math.Max(at.X, at.Y)), 100, 1_000);
    }

    private void GripReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (!ReferenceEquals(e.Pointer.Captured, Grip))
            return;

        e.Pointer.Capture(null);
        _settings.SaveOverlayOpacity();
    }

    // Not once it's closed (see GroupFrameWindow.PersistPosition).
    private void PersistPosition()
    {
        if (PlatformImpl is null)
            return;

        var corner = new System.Drawing.Point(Position.X, Position.Y);
        _settingsService.Update(settings => settings.LudraTrialPosition = corner);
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
