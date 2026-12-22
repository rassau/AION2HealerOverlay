using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Rendering.Composition;
using Avalonia.Threading;
using Cloris.Aion2Flow.Controls;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Logging;
using Cloris.Aion2Flow.Services.Overlay;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.ViewModels;
using CommunityToolkit.Mvvm.DependencyInjection;

namespace Cloris.Aion2Flow.Views;

// The map frame, laid over the game's minimap (see MapViewModel, MapView): its body sized with the corner grip, its zoom
// (how many metres the body's width spans) and its stretch left-right and up-down set in the rows Calibrate shows under
// it, all kept once let go, like its place; or all of it at once by Fit to minimap in those rows (FitClicked). It has its
// own opacity but no scale of its own: that would scale the map's metres with the frame and undo the calibration. Like
// the other frames see-through for the mouse while the game has focus. Dungeons keep their own zoom (FollowMap).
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
    // Whether the zoom is the dungeons' (FollowMap).
    private bool _inDungeon;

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
        GrabScreen = GrabAsync;
        var kept = settingsService.Current;
        (MapBody.Width, MapBody.Height) = (kept.MapWidth, kept.MapHeight);
        TitleLine.MinWidth = MapBody.Width;
        _scale = new MapScale(kept.MapMetersAcross, kept.MapStretchXPercent, kept.MapStretchYPercent);
        Calibration(ZoomSlider, ZoomValue, "m", _scale.MetersAcross, v => _scale = _scale with { MetersAcross = v }, (s, v) => KeepZoom(s, _inDungeon, v));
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

    // The screen read Fit to minimap makes (GrabAsync); for the tests a made-up one.
    internal Func<PixelRect, Task<byte[]?>> GrabScreen { get; set; }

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
    // are none when your position is missing; the name of the player under the cursor, its point turned into the window's
    // units and then the map's, as FrameClickThrough.IsOverBody does.
    private void Refresh()
    {
        DataContext.ProcessUiFrame();
        Draw();
        Hover(NativeOverlayWindowStyles.TryGetCursorPosition(out var cursor) ? this.TranslatePoint(this.PointToClient(cursor), View) : null);
    }

    // The name of the player whose icon is under the cursor (in the map's units; null: not known), looked up each frame
    // rather than heard of: the frame lets the mouse through while the game has focus (as the group frame's tool tips and
    // the fight graphs' hover look), so the minimap below keeps its clicks. The name is asked for each frame too, so one that
    // comes or changes while the cursor rests there (a nickname, Name visibility) shows at once; drawn anew only on a change.
    internal void Hover(Point? cursor)
    {
        var id = cursor is { } at && new Rect(View.Bounds.Size).Contains(at) && View.PlayerAt(at) is { } mark ? mark.EntityId : 0;
        View.Hover(id, id == 0 ? null : DataContext.NameOf(id));
    }

    // The view model's marks to the view, at the zoom and stretch as the sliders have them, so they move as those do (the
    // marks' look likewise: Settings → Map's sliders and where the ranks go), and the red rings' pulse. The zoom's slider
    // follows where you are first (FollowMap).
    internal void Draw()
    {
        FollowMap();
        var map = DataContext;
        var settings = map.Settings;
        View.Show(map.Marks, _scale, map.IsFaded, map.IsCalibrating,
            new MapLook(settings.MapPlayerIconSize, settings.MapCubeIconSize, settings.MapArrowSize, settings.MapRankPlacement, settings.MapPetRingWidth,
                settings.MapRingWidth), map.Pulse);
        NoPositionHint.IsVisible = !map.HasPosition && (map.IsCalibrating || FrameRoot.Classes.Contains("interactive"));
    }

    // The zoom of where you are (the user's report, 20 Dec 2026): a dungeon's minimap shows less than the open world's
    // (MinimapFit.DungeonMetersAcross), so the dungeons keep a zoom of their own (MapDungeonMetersAcross), everywhere else
    // has the other (MapMetersAcross); switched as you enter or leave a dungeon (MapViewModel.InDungeon), the slider and
    // its row's label with it. That keeps nothing: only a let-go does (SettingsRows.OnLetGo: a hand's release or a key on
    // the slider), for where you are then (KeepZoom).
    private void FollowMap()
    {
        var dungeon = DataContext.InDungeon;
        if (dungeon == _inDungeon)
            return;

        _inDungeon = dungeon;
        var kept = _settingsService.Current;
        ZoomSlider.Value = dungeon ? kept.MapDungeonMetersAcross : kept.MapMetersAcross;
        (ZoomLabel.IsVisible, DungeonZoomLabel.IsVisible) = (!dungeon, dungeon);
    }

    // The zoom kept for the dungeons or for everywhere else (FollowMap).
    private static void KeepZoom(AppSettings settings, bool dungeon, int metersAcross)
    {
        if (dungeon)
            settings.MapDungeonMetersAcross = metersAcross;
        else
            settings.MapMetersAcross = metersAcross;
    }

    // An old Fit to minimap's line doesn't greet the next calibration.
    private void CalibrateClicked(object? sender, RoutedEventArgs e)
    {
        DataContext.IsCalibrating ^= true;
        FitResult.IsVisible = false;
    }

    // Fit to minimap: the screen under the body and half its size round it read once, the frame left out (GrabAsync); the
    // minimap's map area found in it (MinimapFit), the body laid over it, its zoom from the minimap's dots while your
    // position is fresh, else the minimap's default zoom (a dungeon's in one), the stretch back to 100 %; all kept at once,
    // the zoom for where you are at the click (KeepZoom), and a line under the button says what came of it. No minimap
    // found: nothing changes.
    // ponytail: a map change during the read (~0.4 s at most) keeps the zoom for where the click was, the slider showing it
    // until the next change; the game's loading screen shows no minimap to fit anyway.
    private async void FitClicked(object? sender, RoutedEventArgs e)
    {
        FitButton.IsEnabled = false;
        try
        {
            var scaling = RenderScaling;
            var body = BodyOnScreen();
            var area = new PixelRect(body.X - body.Width / 2, body.Y - body.Height / 2, body.Width * 2, body.Height * 2);
            if (Screens.ScreenFromPoint(body.Center) is { } screen)
                area = area.Intersect(screen.Bounds);
            // As of now: the marks are renewed each frame, and the read may take a frame or two.
            var map = DataContext;
            List<MapMark> monsters = map.HasPosition && !map.IsFaded ? [.. map.Marks.Where(static m => m.Kind == MapMarkKind.Monster)] : [];
            var dungeon = _inDungeon;
            var defaultZoom = dungeon ? MinimapFit.DungeonMetersAcross : MinimapFit.DefaultMetersAcross;
            // The analysis off the UI thread (up to ~0.4 s on a 4K grab where the frame lines have to find the minimap without
            // your disc): Fit is pure and its inputs are copies; what follows runs back on the UI thread.
            var fit = await GrabScreen(area) is { } pixels ? await Task.Run(() => MinimapFit.Fit(pixels, area, scaling, monsters, defaultZoom)) : null;
            // Closed meanwhile: nothing to lay or keep. Dragged meanwhile: the body moves from where it is now.
            if (PlatformImpl is null)
                return;

            body = BodyOnScreen();
            if (fit is { } found)
            {
                (MapBody.Width, MapBody.Height) = (found.Width, found.Height);
                TitleLine.MinWidth = found.Width;
                // The sliders move the marks and show the values (their ValueChanged); kept here, as no hand lets them go.
                (ZoomSlider.Value, StretchXSlider.Value, StretchYSlider.Value) = (found.Scale.MetersAcross, found.Scale.StretchXPercent, found.Scale.StretchYPercent);
                _settingsService.Update(s =>
                {
                    (s.MapWidth, s.MapHeight, s.MapStretchXPercent, s.MapStretchYPercent) = (found.Width, found.Height, found.Scale.StretchXPercent, found.Scale.StretchYPercent);
                    KeepZoom(s, dungeon, found.Scale.MetersAcross);
                });
                // The body's corner where the map area's is; kept by PositionChanged's timer, as after a drag.
                Position += found.Corner - body.Position;
            }

            var localization = map.Settings.Localization;
            FitResult.Text = fit switch
            {
                null => localization["Map_FitNotFound"],
                { Dots: 0 } fitted => string.Format(CultureInfo.CurrentCulture, localization["Map_FitDefault"], fitted.Scale.MetersAcross),
                { } fitted => string.Format(CultureInfo.CurrentCulture, localization["Map_FitDots"], fitted.Scale.MetersAcross, fitted.Dots),
            };
            // ponytail: wraps at the rows' width as it shows (less their padding and edge) instead of widening the frame; a
            // grip drag meanwhile keeps that width until the next Fit. Bind it to the rows' width if that ever matters.
            FitResult.MaxWidth = Math.Max(MapBody.Width, CalibrationRows.MinWidth) - 14;
            FitResult.IsVisible = true;
        }
        catch (Exception ex)
        {
            AppLog.Write(AppLogLevel.Error, $"Fit to minimap failed: {ex}");
            // No older "Fitted" line for this click.
            FitResult.IsVisible = false;
        }
        finally
        {
            FitButton.IsEnabled = true;
        }
    }

    // The body on the screen (px), its place in the window rounded here: PointToScreen truncates, which can put it a pixel
    // short at 125-175 %; the window's own corner (0, 0) needs no rounding.
    internal PixelRect BodyOnScreen()
    {
        var scaling = RenderScaling;
        var inWindow = MapBody.TranslatePoint(default, this) ?? default;
        return new PixelRect(this.PointToScreen(default) + new PixelPoint((int)Math.Round(inWindow.X * scaling), (int)Math.Round(inWindow.Y * scaling)),
            PixelSize.FromSize(MapBody.Bounds.Size, scaling));
    }

    // The screen under the frame and round it, the frame left out of the read (ScreenPixels) or, where Windows won't, hidden
    // for it (it blinks once).
    private async Task<byte[]?> GrabAsync(PixelRect area)
    {
        if (ScreenPixels.LeaveOut(this, true))
        {
            try
            {
                return ScreenPixels.Read(area);
            }
            finally
            {
                ScreenPixels.LeaveOut(this, false);
            }
        }

        // FrameLook's opacity, back after the read.
        // ponytail: a settings change in those 2-3 frames makes FrameLook show the frame again; hide the window's own
        // Opacity instead if that ever bites (only where Windows won't leave the frame out, older than Windows 10 2004).
        var opacity = FrameRoot.Opacity;
        FrameRoot.Opacity = 0;
        try
        {
            if (ElementComposition.GetElementVisual(FrameRoot)?.Compositor is { } compositor)
                await compositor.RequestCompositionBatchCommitAsync().Rendered;
            return ScreenPixels.Read(area);
        }
        finally
        {
            FrameRoot.Opacity = opacity;
        }
    }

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
