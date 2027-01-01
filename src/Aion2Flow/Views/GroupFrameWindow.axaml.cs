using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Cloris.Aion2Flow.Presentation;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Overlay;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.ViewModels;
using CommunityToolkit.Mvvm.DependencyInjection;

namespace Cloris.Aion2Flow.Views;

public partial class GroupFrameWindow : Window
{
    private readonly AvaloniaFrameClockService _frameClock;
    private readonly LocalizationService _localization;
    private readonly UiScaleService _uiScale;
    private readonly SettingsService _settingsService;
    private readonly DispatcherTimer _persistPositionTimer;
    private bool _frameClockAttached;
    private bool _opened;
    private int _scalePercent = 100;
    private Control? _hovered;
    // The HP bars' size at the usual text size (see ApplyBarSize), and what of their width is no text: the gaps around the
    // name, the deaths, the shields and the HP.
    private double _barWidth, _barHeight;
    private const double BarGaps = 30;
    // The grip's press: where on the screen, the bars' size then and the rows shown (the height is shared out over them).
    private (PixelPoint At, double Width, double Height, int Rows)? _grip;

    public GroupFrameWindow()
        : this(
            Ioc.Default.GetRequiredService<AvaloniaFrameClockService>(),
            Ioc.Default.GetRequiredService<LocalizationService>(),
            Ioc.Default.GetRequiredService<UiScaleService>(),
            Ioc.Default.GetRequiredService<SettingsService>())
    {
    }

    public GroupFrameWindow(AvaloniaFrameClockService frameClock, LocalizationService localization, UiScaleService uiScale, SettingsService settingsService)
    {
        _frameClock = frameClock;
        _localization = localization;
        _uiScale = uiScale;
        _settingsService = settingsService;
        _persistPositionTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
        _persistPositionTimer.Tick += (_, _) =>
        {
            _persistPositionTimer.Stop();
            PersistPosition();
        };
        InitializeComponent();
        // Before it shows, so its first layout has the size.
        ApplyBarSize(settingsService.Current.GroupFrameBarWidth, settingsService.Current.GroupFrameBarHeight);
        _localization.LanguageChanged += OnLanguageChanged;
        AppFont.Changed += OnTextSizeChanged;
        OnLanguageChanged(null, EventArgs.Empty);
    }

    public GroupFrameWindow(GroupFrameViewModel viewModel) : this()
    {
        DataContext = viewModel;
    }

    public new GroupFrameViewModel DataContext
    {
        get => (GroupFrameViewModel)base.DataContext!;
        set => base.DataContext = value;
    }

    // Click-through while the game has focus as its settings say (FrameClickThrough, from its chrome); drag it around once
    // the overlay has focus.
    public void SetAppFocusPresentation(bool appFocused)
    {
        FrameRoot.Classes.Set("interactive", appFocused);
        FrameClickThrough.Of(this)?.SetAppFocused(appFocused);
    }

    // The frame's own size, apart from the main UI scale.
    public void SetScalePercent(int percent)
    {
        _scalePercent = percent;
        _uiScale.RefreshWindow(this);
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        ApplySides();
        ApplyOpacities();
        UpdateLayout();
        if (_settingsService.Current.GroupFramePosition is { } position)
            Position = new PixelPoint(AurasOnLeft ? position.X - PixelWidth(Bounds.Width) : position.X, position.Y);
        _opened = true;
        _uiScale.RegisterWindow(this, () => _scalePercent);
        PositionChanged += (_, _) => SchedulePersistPosition();
        DataContext.Settings.PropertyChanged += OnSettingsChanged;
        FrameChrome.Attach(this, FrameRoot, TitleLine, DataContext.Settings, SettingsFlyoutViewModel.GroupFrameKey, () => DataContext.ProcessUiFrame(),
            new FramePlacement(Corner, corner => Position = new PixelPoint(AurasOnLeft ? corner.X - PixelWidth(Bounds.Width) : corner.X, corner.Y)));
        FrameChrome.AttachHand(this, HandButton, DataContext.Settings, SettingsFlyoutViewModel.GroupFrameKey);
        if (_frameClockAttached)
            return;

        _frameClockAttached = true;
        _frameClock.Frame += OnAnimationFrame;
        _frameClock.Attach(this);
    }

    // With the auras on the left the frame grows to the left: whatever its width does, its right edge holds, and with it
    // the HP bars. Nor does it get narrower again, which would move them each time a HoT ran out (and back with the
    // next): the room stays for the next auras. Only once open, as it starts out at the system's default size.
    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        if (!_opened || !AurasOnLeft)
            return;

        FrameRoot.MinWidth = FrameRoot.DesiredSize.Width;
        var grown = PixelWidth(e.NewSize.Width) - PixelWidth(e.PreviousSize.Width);
        if (grown != 0)
            Position = new PixelPoint(Position.X - grown, Position.Y);
    }

    private bool AurasOnLeft => base.DataContext is GroupFrameViewModel { Settings.GroupFrameAuraSide: GroupFrameSide.Left };

    private int PixelWidth(double width) => (int)Math.Round(width * DesktopScaling);

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        _persistPositionTimer.Stop();
        PersistPosition();
        base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        _localization.LanguageChanged -= OnLanguageChanged;
        AppFont.Changed -= OnTextSizeChanged;
        if (base.DataContext is GroupFrameViewModel viewModel)
            viewModel.Settings.PropertyChanged -= OnSettingsChanged;
        if (_frameClockAttached)
        {
            _frameClock.Frame -= OnAnimationFrame;
            _frameClock.Detach(this);
            _frameClockAttached = false;
        }

        base.OnClosed(e);
    }

    private void OnAnimationFrame(object? sender, AvaloniaFrameEventArgs e)
    {
        DataContext.ProcessUiFrame(rowsShown: !FrameRoot.Classes.Contains("minimized"));
        ShowToolTipUnderCursor();
    }

    // While the game has focus the frame lets the mouse through and never hears of it, so look where the cursor is and
    // open the tool tip of what's under it (an aura's name, a member's HP). Once the overlay has focus, Avalonia does that
    // itself.
    private void ShowToolTipUnderCursor()
    {
        Control? hovered = null;
        if (!FrameRoot.Classes.Contains("interactive") && NativeOverlayWindowStyles.TryGetCursorPosition(out var cursor))
        {
            var point = this.PointToClient(cursor);
            if (new Rect(Bounds.Size).Contains(point) && this.InputHitTest(point) is Visual hit)
                hovered = hit.GetSelfAndVisualAncestors().OfType<Control>().FirstOrDefault(control => ToolTip.GetTip(control) is not null);
        }

        if (ReferenceEquals(hovered, _hovered))
            return;

        if (_hovered is not null)
            ToolTip.SetIsOpen(_hovered, false);
        _hovered = hovered;
        if (hovered is not null)
            ToolTip.SetIsOpen(hovered, true);
    }

    private void EyeClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => DataContext.Settings.ToggleMinimized(SettingsFlyoutViewModel.GroupFrameKey);

    private void CloseClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => DataContext.Settings.GroupFrameEnabled = false;

    // The gear: the settings at the frame's tab.
    private void SettingsClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => SettingsWindow.Open(DataContext.Settings, SettingsTab.GroupFrame, _uiScale);

    // The rows follow the sides and the class icons' switch. With the auras moved to or from the left the frame grows the
    // other way from now on, and the corner it keeps is the other one.
    private void OnSettingsChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(SettingsFlyoutViewModel.GroupFrameAuraSide) or nameof(SettingsFlyoutViewModel.GroupFrameArrowSide)
            or nameof(SettingsFlyoutViewModel.GroupFrameDistanceSide) or nameof(SettingsFlyoutViewModel.GroupFrameShowClassIcons)
            or nameof(SettingsFlyoutViewModel.ShowDirectionArrows))
            ApplySides();
        if (e.PropertyName is nameof(SettingsFlyoutViewModel.GroupFrameHpOpacityPercent) or nameof(SettingsFlyoutViewModel.GroupFrameAuraOpacityPercent)
            or nameof(SettingsFlyoutViewModel.GroupFrameArrowOpacityPercent) or nameof(SettingsFlyoutViewModel.GroupFrameDistanceOpacityPercent))
            ApplyOpacities();
        if (e.PropertyName == nameof(SettingsFlyoutViewModel.GroupFrameAuraSide))
        {
            FrameRoot.MinWidth = 0;
            SchedulePersistPosition();
        }
    }

    // Where the auras, the arrow and the distance go (see the window's styles): a class for each that's left or off; one
    // more while the class icons are off. The arrow and the distance are off while the direction arrows are (build 138).
    private void ApplySides()
    {
        var settings = DataContext.Settings;
        var arrows = settings.ShowDirectionArrows;
        Apply("auras", settings.GroupFrameAuraSide);
        Apply("arrow", arrows ? settings.GroupFrameArrowSide : GroupFrameSide.Off);
        Apply("distance", arrows ? settings.GroupFrameDistanceSide : GroupFrameSide.Off);
        FrameRoot.Classes.Set("classIconsOff", !settings.GroupFrameShowClassIcons);

        void Apply(string part, GroupFrameSide side)
        {
            FrameRoot.Classes.Set(part + "Left", side == GroupFrameSide.Left);
            FrameRoot.Classes.Set(part + "Off", side == GroupFrameSide.Off);
        }
    }

    // How see-through the rows' parts are, 100% being their own look: the resources their Opacity comes from.
    private void ApplyOpacities()
    {
        var settings = DataContext.Settings;
        Resources["GroupFrameHpOpacity"] = settings.GroupFrameHpOpacityPercent / 100d;
        Resources["GroupFrameAuraOpacity"] = settings.GroupFrameAuraOpacityPercent / 100d;
        Resources["GroupFrameArrowOpacity"] = settings.GroupFrameArrowOpacityPercent / 100d;
        Resources["GroupFrameDistanceOpacity"] = settings.GroupFrameDistanceOpacityPercent / 100d;
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        FrameTitle.Text = _localization["GroupFrame_Title"];
        FrameAlert.Text = _localization["GroupFrame_BossTarget"];
    }

    private void SchedulePersistPosition()
    {
        _persistPositionTimer.Stop();
        _persistPositionTimer.Start();
    }

    // Its top left corner, or with the auras on the left its top right one, which holds while it grows to the left. Not once
    // it's closed: Avalonia's Shutdown() ("Update now", Windows shutting down) closes the frame a second time after the meter
    // closed it, when the gone window's Position reads 0,0 (the next start put the frames in the top left corner).
    private void PersistPosition()
    {
        if (PlatformImpl is null)
            return;

        var corner = Corner();
        _settingsService.Update(settings => settings.GroupFramePosition = corner);
    }

    private System.Drawing.Point Corner() => new(AurasOnLeft ? Position.X + PixelWidth(Bounds.Width) : Position.X, Position.Y);

    private void DragWindow(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            e.Handled = true;
            WindowDrag.Move(this, e);
        }
    }

    // The HP bars' size in the frame's own units (the grip; AppSettings.GroupFrameBarWidth/Height): the resources every row's
    // HP panel and the title line's middle read. They follow the text size.
    private void ApplyBarSize(double width, double height)
    {
        _barWidth = Math.Clamp(Math.Round(width), AppSettings.GroupFrameBarMinWidth, AppSettings.GroupFrameBarMaxWidth);
        _barHeight = Math.Clamp(Math.Round(height), AppSettings.GroupFrameBarMinHeight, AppSettings.GroupFrameBarMaxHeight);
        Resources["GroupFrameBarWidth"] = AppFont.Fitted(_barWidth, BarGaps);
        Resources["GroupFrameBarHeight"] = AppFont.Fitted(_barHeight);
    }

    // With the auras on the left the frame never gets narrower by itself (OnSizeChanged); with a smaller text it does.
    private void OnTextSizeChanged()
    {
        ApplyBarSize(_barWidth, _barHeight);
        FrameRoot.MinWidth = 0;
    }

    // The grip: MapWindow's, measured on the screen as MainWindow's (the frame moves under the pointer while it grows to the
    // left). The width follows the pointer sideways; the height up and down, shared out over the rows shown, so the grip
    // stays under the pointer; kept once let go or once the capture is lost. Each press is handled, so it never moves the
    // frame (DragWindow).
    // ponytail: rows counted at the press; a member coming or going mid-drag moves the grip off the pointer until the next
    // press.
    private void GripPressed(object? sender, PointerPressedEventArgs e)
    {
        e.Handled = true;
        if (sender is not IInputElement grip || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            return;

        _grip = (this.PointToScreen(e.GetPosition(this)), _barWidth, _barHeight, DataContext.Members.Count);
        e.Pointer.Capture(grip);
    }

    private void GripMoved(object? sender, PointerEventArgs e)
    {
        if (_grip is not { } grip || !ReferenceEquals(e.Pointer.Captured, sender))
            return;

        var at = this.PointToScreen(e.GetPosition(this));
        // Screen pixels per frame unit: the screen's scaling and the frame's own size (GroupFrameScalePercent).
        var unit = DesktopScaling * _uiScale.GetWindowScale(this);
        var wider = (AurasOnLeft ? grip.At.X - at.X : at.X - grip.At.X) / unit;
        var taller = grip.Rows > 0 ? (at.Y - grip.At.Y) / unit / grip.Rows : 0;
        // With the auras on the left the frame never gets narrower by itself (OnSizeChanged); under the grip it may.
        FrameRoot.MinWidth = 0;
        ApplyBarSize(AppFont.Unfitted(AppFont.Fitted(grip.Width, BarGaps) + wider, BarGaps), AppFont.Unfitted(AppFont.Fitted(grip.Height) + taller));
    }

    private void GripReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (ReferenceEquals(e.Pointer.Captured, sender))
            e.Pointer.Capture(null);
    }

    private void GripCaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        if (_grip is null)
            return;

        _grip = null;
        var size = ((int)_barWidth, (int)_barHeight);
        _settingsService.Update(s => (s.GroupFrameBarWidth, s.GroupFrameBarHeight) = size);
    }
}
