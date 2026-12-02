using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Cloris.Aion2Flow.Controls;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.ViewModels;
using CommunityToolkit.Mvvm.DependencyInjection;

namespace Cloris.Aion2Flow.Views;

// The map frame, laid over the game's minimap (see MapViewModel, MapView): its body sized with the corner grip, its zoom
// (how many metres the body's width spans) and its stretch left-right and up-down set in the rows Calibrate shows under
// it, all kept once let go, like its place. It has its own opacity but no scale of its own: that would scale the map's
// metres with the frame and undo the calibration. Like the other frames see-through for the mouse while the game has focus.
public partial class MapWindow : Window
{
    private const double MinBodySize = 80, MaxBodySize = 2_000;
    private readonly AvaloniaFrameClockService _frameClock;
    private readonly UiScaleService _uiScale;
    private readonly SettingsService _settingsService;
    private readonly DispatcherTimer _persistPositionTimer = new() { Interval = TimeSpan.FromMilliseconds(300) };
    private bool _frameClockAttached;
    private Point _gripOffset;
    // Zoom and stretch: the sliders' as they move, each kept once let go.
    private MapScale _scale;

    public MapWindow()
        : this(
            Ioc.Default.GetRequiredService<AvaloniaFrameClockService>(),
            Ioc.Default.GetRequiredService<UiScaleService>(),
            Ioc.Default.GetRequiredService<SettingsService>())
    {
    }

    public MapWindow(AvaloniaFrameClockService frameClock, UiScaleService uiScale, SettingsService settingsService)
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
        var kept = settingsService.Current;
        (MapBody.Width, MapBody.Height) = (kept.MapWidth, kept.MapHeight);
        TitleLine.MinWidth = MapBody.Width;
        _scale = new MapScale(kept.MapMetersAcross, kept.MapStretchXPercent, kept.MapStretchYPercent);
        Calibration(ZoomSlider, ZoomValue, "m", _scale.MetersAcross, v => _scale = _scale with { MetersAcross = v }, static (s, v) => s.MapMetersAcross = v);
        Calibration(StretchXSlider, StretchXValue, "%", _scale.StretchXPercent, v => _scale = _scale with { StretchXPercent = v }, static (s, v) => s.MapStretchXPercent = v);
        Calibration(StretchYSlider, StretchYValue, "%", _scale.StretchYPercent, v => _scale = _scale with { StretchYPercent = v }, static (s, v) => s.MapStretchYPercent = v);
    }

    // A calibration slider: its value beside it, the marks following it as it moves (Draw), kept once let go.
    private void Calibration(Slider slider, TextBlock shown, string unit, int value, Action<int> moved, Action<AppSettings, int> keep)
    {
        slider.Value = value;
        shown.Text = string.Create(CultureInfo.InvariantCulture, $"{value} {unit}");
        slider.ValueChanged += (_, _) =>
        {
            var now = (int)Math.Round(slider.Value);
            moved(now);
            shown.Text = string.Create(CultureInfo.InvariantCulture, $"{now} {unit}");
        };
        SettingsRows.OnLetGo(slider, () => _settingsService.Update(s => keep(s, (int)Math.Round(slider.Value))));
    }

    public new MapViewModel DataContext
    {
        get => (MapViewModel)base.DataContext!;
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
        if (_settingsService.Current.MapPosition is { } position)
            Position = new PixelPoint(position.X, position.Y);
        PositionChanged += (_, _) =>
        {
            _persistPositionTimer.Stop();
            _persistPositionTimer.Start();
        };
        var settings = DataContext.Settings;
        FrameLook.Attach(this, settings, static s => s.MapOpacityPercent);
        FrameChrome.Attach(this, FrameRoot, TitleLine, settings, SettingsFlyoutViewModel.MapKey, showing: Refresh);
        FrameChrome.AttachHand(this, HandButton, settings, SettingsFlyoutViewModel.MapKey);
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

    // Not while folded: nothing shows then.
    private void OnAnimationFrame(object? sender, AvaloniaFrameEventArgs e)
    {
        if (!FrameRoot.Classes.Contains("minimized"))
            Refresh();
    }

    // The marks as of now (drawn anew only when they changed) and, while the overlay has focus or you calibrate, why there
    // are none when your position is missing.
    private void Refresh()
    {
        DataContext.ProcessUiFrame();
        Draw();
    }

    // The view model's marks to the view, at the zoom and stretch as the sliders have them, so they move as those do.
    internal void Draw()
    {
        var map = DataContext;
        View.Show(map.Marks, _scale, map.IsFaded, map.IsCalibrating);
        NoPositionHint.IsVisible = !map.HasPosition && (map.IsCalibrating || FrameRoot.Classes.Contains("interactive"));
    }

    private void CalibrateClicked(object? sender, RoutedEventArgs e) => DataContext.IsCalibrating ^= true;

    private void SettingsClicked(object? sender, RoutedEventArgs e) => SettingsWindow.Open(DataContext.Settings, SettingsTab.Map, _uiScale);

    private void EyeClicked(object? sender, RoutedEventArgs e) => DataContext.Settings.ToggleMinimized(SettingsFlyoutViewModel.MapKey);

    private void CloseClicked(object? sender, RoutedEventArgs e) => DataContext.Settings.MapEnabled = false;

    // The corner grip, as the rotation explorer's: the body's size follows the mouse and is kept once let go; the window
    // sizes to its content, so the eye still folds it.
    private void GripPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is not IInputElement grip || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            return;

        var at = e.GetPosition(MapBody);
        _gripOffset = new Point(MapBody.Width - at.X, MapBody.Height - at.Y);
        e.Pointer.Capture(grip);
        e.Handled = true;
    }

    private void GripMoved(object? sender, PointerEventArgs e)
    {
        if (!ReferenceEquals(e.Pointer.Captured, sender))
            return;

        var at = e.GetPosition(MapBody);
        MapBody.Width = Math.Clamp(Math.Round(at.X + _gripOffset.X), MinBodySize, MaxBodySize);
        MapBody.Height = Math.Clamp(Math.Round(at.Y + _gripOffset.Y), MinBodySize, MaxBodySize);
        TitleLine.MinWidth = MapBody.Width;
    }

    private void GripReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (!ReferenceEquals(e.Pointer.Captured, sender))
            return;

        e.Pointer.Capture(null);
        var size = ((int)MapBody.Width, (int)MapBody.Height);
        _settingsService.Update(s => (s.MapWidth, s.MapHeight) = size);
    }

    // Not once it's closed (see GroupFrameWindow.PersistPosition).
    private void PersistPosition()
    {
        if (PlatformImpl is null)
            return;

        var corner = new System.Drawing.Point(Position.X, Position.Y);
        _settingsService.Update(settings => settings.MapPosition = corner);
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
