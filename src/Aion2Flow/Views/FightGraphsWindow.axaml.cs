using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Cloris.Aion2Flow.Controls;
using Cloris.Aion2Flow.Presentation;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Overlay;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.ViewModels;
using CommunityToolkit.Mvvm.DependencyInjection;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Cloris.Aion2Flow.Views;

public partial class FightGraphsWindow : Window
{
    private const uint WmWindowPosChanging = 0x0046;
    private const uint WmEnterSizeMove = 0x0231;
    private const uint WmExitSizeMove = 0x0232;

    private readonly AvaloniaFrameClockService _frameClock;
    private readonly UiScaleService _uiScale;
    private readonly SettingsService _settingsService;
    private readonly DispatcherTimer _persistPositionTimer;
    private bool _frameClockAttached;
    private (FightGraph? Graph, int Second, FightGraphModel? Model) _hover = (null, -1, null);
    // The window's graphs, looked up again once a graph entered or left a visual tree (FightGraph.TreeVersion).
    private List<FightGraph> _graphs = [];
    private int _graphsVersion = -1;
    // In place (OnOpened): from then on a frame that grows upward keeps its bottom right corner, and the room counts.
    private bool _opened;
    // Windows' move loop (a drag of the title line) under way: it puts the size back meanwhile.
    private bool _sizeMoving;
    // Being put in place (Place): the room where it goes, its corner and the room where it is left alone meanwhile.
    private bool _placing;
    // The grip pressed: the window's top and bottom edge and the pointer's distance from the edge it drags, on the screen;
    // and once it moves, the height dragged (in the frame's own units).
    private (int Top, int Bottom, int Offset, int PressY)? _grip;
    private double? _gripHeight;
    // How tall the frame may be, in its own units, so it stays on the screen (UpdateRoom); infinite until it's in place.
    private double _room = double.PositiveInfinity;

    public FightGraphsWindow()
        : this(
            Ioc.Default.GetRequiredService<AvaloniaFrameClockService>(),
            Ioc.Default.GetRequiredService<UiScaleService>(),
            Ioc.Default.GetRequiredService<SettingsService>())
    {
    }

    public FightGraphsWindow(AvaloniaFrameClockService frameClock, UiScaleService uiScale, SettingsService settingsService)
    {
        _frameClock = frameClock;
        _uiScale = uiScale;
        _settingsService = settingsService;
        _persistPositionTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
        _persistPositionTimer.Tick += (_, _) =>
        {
            _persistPositionTimer.Stop();
            PersistPosition();
        };
        InitializeComponent();
        AppFont.Changed += OnTextSizeChanged;
        OnTextSizeChanged();
    }

    public FightGraphsWindow(FightGraphsViewModel viewModel) : this()
    {
        DataContext = viewModel;
    }

    public new FightGraphsViewModel DataContext
    {
        get => (FightGraphsViewModel)base.DataContext!;
        set => base.DataContext = value;
    }

    // Lets the mouse through while the game has focus as its settings say (FrameClickThrough, from its chrome); header,
    // legends and gear show in full once the overlay has focus.
    public void SetAppFocusPresentation(bool appFocused)
    {
        FrameRoot.Classes.Set("interactive", appFocused);
        FrameClickThrough.Of(this)?.SetAppFocused(appFocused);
    }

    // As the meter opens (MainWindow.OnOpened): its scale, look, chrome (the scenes keep its corner by where it grows, and
    // have it place itself by a corner of either kind: Place), the height, and what it shows; then in place, by its saved
    // place and the kind of corner kept with it (the other one where it grew the other way then: kept anew as this one).
    // Without a place (the first time, or one on a screen since gone) it starts where CenterOwner puts it, centred on the meter,
    // moved onto the working area: Avalonia keeps only a frame that fits there, so a taller one began with its title line
    // above the screen. In place, growing upward keeps its bottom right corner and the room counts.
    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        var settings = DataContext.Settings;
        _uiScale.RegisterWindow(this, () => _settingsService.Current.FightGraphsScalePercent);
        FrameLook.Attach(this, settings, s => s.FightGraphsOpacityPercent);
        FrameChrome.Attach(this, FrameRoot, TitleLine, settings, SettingsFlyoutViewModel.FightGraphsKey,
            placement: new FramePlacement(() => Corner(Position), corner => Place(corner, settings.FightGraphsGrowsUp), PlaceBy: Place));
        FrameChrome.AttachHand(this, HandButton, settings, SettingsFlyoutViewModel.FightGraphsKey);
        ApplyHeight();
        DataContext.Refresh();
        _opened = true;
        Win32Properties.AddWndProcHookCallback(this, WndProcHook);
        if (_settingsService.Current is { FightGraphsPosition: { } saved } current && OnAScreen(saved, current.FightGraphsBottomCorner))
            Place(saved, current.FightGraphsBottomCorner);
        else if ((Screens.ScreenFromWindow(this) ?? Screens.Primary)?.WorkingArea is { } area)
            Place(new System.Drawing.Point(Math.Clamp(Position.X, area.X, Math.Max(area.X, area.Right - SizeInPixels().Width)), Math.Clamp(Position.Y, area.Y, area.Bottom)),
                bottomRight: false);
        else
            UpdateRoom();
        _settingsService.Changed += OnSavedSettingsChanged;
        settings.PropertyChanged += OnSettingsChanged;
        PositionChanged += OnPositionChanged;
        ScalingChanged += OnRoomChanged;
        Screens.Changed += OnRoomChanged;
        TitleLine.SizeChanged += OnRoomChanged;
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
        AppFont.Changed -= OnTextSizeChanged;
        _settingsService.Changed -= OnSavedSettingsChanged;
        Screens.Changed -= OnRoomChanged;
        Win32Properties.RemoveWndProcHookCallback(this, WndProcHook);
        if (base.DataContext is FightGraphsViewModel viewModel)
        {
            viewModel.Settings.PropertyChanged -= OnSettingsChanged;
            viewModel.Dispose();
        }

        if (_frameClockAttached)
        {
            _frameClock.Frame -= OnAnimationFrame;
            _frameClock.Detach(this);
            _frameClockAttached = false;
        }

        base.OnClosed(e);
    }

    // The fight anew once a second; the hover with every frame.
    private void OnAnimationFrame(object? sender, AvaloniaFrameEventArgs e)
    {
        DataContext.RefreshIfDue(Environment.TickCount64);
        UpdateHover(NativeOverlayWindowStyles.TryGetCursorPosition(out var cursor) ? this.PointToClient(cursor) : null);
    }

    // Where the cursor is (in the frame; null: unknown), looked up rather than heard of, as the frame lets the mouse
    // through while the game has focus: the second under it marked in every graph, its values in the card beside it.
    internal void UpdateHover(Point? cursor)
    {
        // Graphs that left the tree aren't held until the next hover change looks the list up again.
        if (_graphsVersion != FightGraph.TreeVersion)
            _graphs.Clear();

        FightGraph? graph = null;
        var second = -1;
        var point = cursor ?? default;
        if (cursor is not null && new Rect(Bounds.Size).Contains(point) && this.InputHitTest(point) is Visual hit &&
            hit.GetSelfAndVisualAncestors().OfType<FightGraph>().FirstOrDefault() is { } hovered &&
            this.TranslatePoint(point, hovered) is { } inGraph)
        {
            second = hovered.SecondAt(inGraph);
            graph = second >= 0 ? hovered : null;
        }

        if (!ReferenceEquals(graph, _hover.Graph) || second != _hover.Second || !ReferenceEquals(graph?.Model, _hover.Model))
        {
            _hover = (graph, second, graph?.Model);
            if (_graphsVersion != FightGraph.TreeVersion)
                (_graphs, _graphsVersion) = ([.. this.GetVisualDescendants().OfType<FightGraph>()], FightGraph.TreeVersion);
            foreach (var each in _graphs)
                each.HoverSecond = second;
            HoverLines.ItemsSource = graph?.Describe(second);
            HoverCard.IsVisible = graph is not null;
            // The new lines' size for the place below: their change reaches only the panel holding them, so the card's own
            // Measure would give the old card's size; a layout pass measures them.
            if (graph is not null)
                HoverCard.UpdateLayout();
        }

        if (graph is null)
            return;

        // Right of the cursor, or left of it near the frame's right edge; kept inside the frame. All in the card's canvas, i.e.
        // in the frame's units inside its scale, like the card's size (the window's points are those times the scale).
        var at = this.TranslatePoint(point, HoverCanvas) ?? point;
        var frame = HoverCanvas.Bounds.Size;
        HoverCard.Measure(Size.Infinity);
        var size = HoverCard.DesiredSize;
        var x = at.X + 16 + size.Width <= frame.Width ? at.X + 16 : at.X - 16 - size.Width;
        Canvas.SetLeft(HoverCard, Math.Max(0, x));
        Canvas.SetTop(HoverCard, Math.Clamp(at.Y + 12, 0, Math.Max(0, frame.Height - size.Height)));
    }

    // The gear: the settings at the frame's tab.
    private void SettingsClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => SettingsWindow.Open(DataContext.Settings, SettingsTab.FightGraphs, _uiScale);

    private void EyeClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => DataContext.Settings.ToggleMinimized(SettingsFlyoutViewModel.FightGraphsKey);

    private void CloseClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => DataContext.Settings.FightGraphsEnabled = false;

    // As wide as the graphs, which stay as they are, with the labels beside them and the curves' names: 657 of it no text.
    private void OnTextSizeChanged() => _uiScale.SetWindowBaseWidth(this, AppFont.Fitted(850, 657));

    // The frame takes its scale as saved, i.e. once the slider is let go; its room in its units with it.
    private void OnSavedSettingsChanged(object? sender, EventArgs e)
    {
        _uiScale.RefreshWindow(this);
        UpdateRoom();
    }

    private void OnSettingsChanged(object? sender, PropertyChangedEventArgs e)
    {
        // The grip let go or double-clicked (automatic again), or folded with the eye: the height as set.
        if (e.PropertyName is nameof(SettingsFlyoutViewModel.FightGraphsHeight) or nameof(SettingsFlyoutViewModel.MinimizedFrames))
            ApplyHeight();
        // Growing the other way from now on: the frame stays where it is, the corner it keeps is the other one, and so is
        // the edge its room goes from.
        else if (e.PropertyName == nameof(SettingsFlyoutViewModel.FightGraphsGrowsUp))
        {
            PersistPosition();
            UpdateRoom();
        }
    }

    // Moved (a drag, a scene, its corner kept as it grows upward): the room there, its place kept a moment later.
    private void OnPositionChanged(object? sender, PixelPointEventArgs e)
    {
        UpdateRoom();
        SchedulePersistPosition();
    }

    // Its scaling, a screen or its working area (the taskbar), or the title line's height (the least room) changed.
    private void OnRoomChanged(object? sender, EventArgs e) => UpdateRoom();

    private void SchedulePersistPosition()
    {
        _persistPositionTimer.Stop();
        _persistPositionTimer.Start();
    }

    // Its corner as it grows now, with the kind it is; not when that's as saved (growing upward every change of height moves
    // its top left corner), nor once it's closed (see GroupFrameWindow.PersistPosition).
    private void PersistPosition()
    {
        if (PlatformImpl is null)
            return;

        var (corner, bottom) = (Corner(Position), DataContext.Settings.FightGraphsGrowsUp);
        if (_settingsService.Current is { } saved && saved.FightGraphsPosition == corner && saved.FightGraphsBottomCorner == bottom)
            return;

        _settingsService.Update(settings => (settings.FightGraphsPosition, settings.FightGraphsBottomCorner) = (corner, bottom));
    }

    // Windows' move loop under way, and growing upward the bottom right corner kept as the frame grows and shrinks (not while
    // it's put in place: Place).
    // ponytail: MainWindow.WndProcHook's move loop and WM_WINDOWPOSCHANGING part; a fix to either belongs in both.
    private nint WndProcHook(nint hWnd, uint msg, nint wParam, nint lParam, ref bool handled)
    {
        if (msg == WmEnterSizeMove)
            _sizeMoving = true;
        else if (msg == WmExitSizeMove)
        {
            _sizeMoving = false;
            UpdateRoom();
        }
        else if (msg == WmWindowPosChanging && _opened && !_sizeMoving && !_placing && DataContext.Settings.FightGraphsGrowsUp)
            KeepBottomRight(hWnd, wParam, lParam);

        return default;
    }

    // Growing upward the frame keeps its bottom right corner as it grows and shrinks (tabs, the banner, the fold, its grip,
    // its scale): Avalonia's resize, which keeps the top left one, becomes one move-and-resize, so the bottom edge never jumps
    // (MeterGeometry.KeepBottomRight). Not in Windows' move loop (WndProcHook). By the size Windows gives it: DefWindowProc
    // first, which holds a window like this one at least SM_CYMIN tall (39 px at 100 %; the minimized frame's title line is
    // less) and does nothing more when Avalonia calls it after this hook. Wider (a larger scale) it grows to the left, though
    // no further past the working area's left edge than it was.
    // ponytail: MainWindow.KeepBottomRight's twin without its taskbar branch (this frame, owned by the meter, is hidden
    // with it, never minimized itself); a fix to either belongs in both.
    private unsafe void KeepBottomRight(nint hwnd, nint wParam, nint windowPos)
    {
        var change = (WINDOWPOS*)windowPos;
        PInvoke.DefWindowProc(new HWND(hwnd), WmWindowPosChanging, new WPARAM((nuint)wParam), new LPARAM(windowPos));
        if (WindowState != WindowState.Normal || !PInvoke.GetWindowRect(new HWND(hwnd), out var now)
            || MeterGeometry.KeepBottomRight((uint)change->flags, new PixelRect(now.left, now.top, now.right - now.left, now.bottom - now.top),
                new PixelPoint(change->x, change->y), change->cx, change->cy) is not { } place)
            return;

        if (change->cx > now.right - now.left && Screens.ScreenFromPoint(new PixelPoint(now.right - 1, now.bottom - 1)) is { } screen)
            place = place.WithX(Math.Max(place.X, Math.Min(now.left, screen.WorkingArea.X)));
        (change->x, change->y) = (place.X, place.Y);
        change->flags &= ~SET_WINDOW_POS_FLAGS.SWP_NOMOVE;
    }

    // The grip: drags how tall the frame is (SettingsFlyoutViewModel.FightGraphsHeight), the frame exactly as tall as dragged
    // meanwhile; kept once let go, or once the capture is lost. A double-click makes it automatic again. Pointer capture,
    // not BeginResizeDrag, which would end its sizing to its content (see WindowDrag). A press with the overlay's focus is
    // handled, so it never moves or folds the frame; the one that brought the overlay to the front from the game is the
    // title line's, as anywhere on that line (a drag moves the frame).
    // ponytail: MainWindow's grip (GripPressed to GripCaptureLost) with this frame's height and room, without the
    // width (the meter's drags that too); a fix to either belongs in both.
    private void GripPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is not IInputElement grip || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed || FocusPress.Of(this).GaveFocus)
            return;

        e.Handled = true;
        if (e.ClickCount == 2)
        {
            DataContext.Settings.FightGraphsHeight = 0;
            return;
        }

        var (y, top, bottom) = (this.PointToScreen(e.GetPosition(this)).Y, Position.Y, Position.Y + SizeInPixels().Height);
        _grip = (top, bottom, DataContext.Settings.FightGraphsGrowsUp ? y - top : bottom - y, y);
        e.Pointer.Capture(grip);
    }

    // On the screen, as the window moves under the pointer while it grows upward: the edge across from the grip stays.
    private void GripMoved(object? sender, PointerEventArgs e)
    {
        if (_grip is not { } grip || !ReferenceEquals(e.Pointer.Captured, sender))
            return;

        var y = this.PointToScreen(e.GetPosition(this)).Y;
        // A few pixels are still a click (the first of a double-click), as on the meter's grip.
        if (!MeterGeometry.Dragged(_gripHeight, grip.PressY, y))
            return;

        var pixels = DataContext.Settings.FightGraphsGrowsUp ? grip.Bottom - y + grip.Offset : y + grip.Offset - grip.Top;
        // At most the room (it stays on the screen); at least Least, kept where the room is less, though shown no taller than
        // the room (ApplyHeight).
        _gripHeight = Math.Max(Least, Math.Min(_room, pixels / Unit));
        ApplyHeight();
    }

    private void GripReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (ReferenceEquals(e.Pointer.Captured, sender))
            e.Pointer.Capture(null);
    }

    private void GripCaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        _grip = null;
        if (_gripHeight is not { } height)
            return;

        _gripHeight = null;
        DataContext.Settings.FightGraphsHeight = (int)Math.Round(height);
        ApplyHeight();
    }

    // The frame's height, in its own units: as dragged while the grip moves, otherwise as set (the same on every tab, what
    // doesn't fit scrolling, a short tab leaving room below) or as tall as what it shows; no taller than the room either way.
    // Minimized, its title line. Under a height the lists drop their caps and take what's left ("sized", the XAML's styles).
    private void ApplyHeight()
    {
        var (settings, height) = (DataContext.Settings, DataContext.Settings.FightGraphsHeight);
        var set = settings.IsMinimized(SettingsFlyoutViewModel.FightGraphsKey) ? null : _gripHeight ?? (height > 0 ? height : (double?)null);
        FrameRoot.Height = set ?? double.NaN;
        FrameRoot.MaxHeight = _room;
        FrameRoot.Classes.Set("sized", set is not null);
    }

    // How tall the frame may be so it stays on the screen: the room from the corner it keeps as it grows now (RoomAt), its
    // edges from the window's rectangle (Bounds can be older); through Windows' move loop the room from before the drag, and
    // while it's put in place the room where it goes (Place). The edge it goes from stays as the frame grows, so it can't
    // loop with the layout. Infinite until the frame is in place (OnOpened).
    // ponytail: MainWindow.UpdateRoom's twin for both directions (the meter's counts only growing upward), without its
    // taskbar branch; a fix to either belongs in both.
    private void UpdateRoom()
    {
        if (_sizeMoving || _placing)
            return;

        var room = double.PositiveInfinity;
        if (_opened && TryGetPlatformHandle() is { } handle && PInvoke.GetWindowRect(new HWND(handle.Handle), out var rect))
        {
            // Off every screen (moved there, or a screen since gone) it stays as it is: resized there, Windows put it back onto
            // a screen (Avalonia sizes a window with SetWindowPlacement, which keeps one from being wholly off the screen).
            var bounds = new PixelRect(rect.left, rect.top, rect.right - rect.left, rect.bottom - rect.top);
            if (!Screens.All.Any(screen => screen.Bounds.Intersects(bounds)))
                return;

            var up = DataContext.Settings.FightGraphsGrowsUp;
            room = RoomAt(up ? new System.Drawing.Point(rect.right, rect.bottom) : new System.Drawing.Point(rect.left, rect.top), up);
        }

        SetRoom(room);
    }

    // The room from a corner of either kind (bottomRight) to the working area's edge across from it, in the frame's own units:
    // from its top left corner down to the bottom of the working area of the screen with that corner, from its bottom right
    // one up to the top; at least Floor (right by the screen's edge the rest is cut to nothing).
    private double RoomAt(System.Drawing.Point corner, bool bottomRight) =>
        (Screens.ScreenFromPoint(bottomRight ? new PixelPoint(corner.X - 1, corner.Y - 1) : new PixelPoint(corner.X, corner.Y)) ?? Screens.ScreenFromWindow(this)) is { } screen
            ? Math.Max(Floor, (bottomRight ? corner.Y - screen.WorkingArea.Y : screen.WorkingArea.Bottom - corner.Y) / Unit)
            : double.PositiveInfinity;

    private void SetRoom(double room)
    {
        if (room == _room)
            return;

        _room = room;
        ApplyHeight();
    }

    // In place by a corner of either kind (bottomRight; its saved place, a scene's): first as tall as it was there, cut to the
    // room from that corner (the hook and UpdateRoom waiting meanwhile), so the corner across from it lands where the frame
    // ended then, inside the working area, whichever way it grows now; then the room as it grows now, and its place kept as
    // that kind of corner.
    // ponytail: MainWindow.OnOpened's placing (once more onto a screen with another scaling), with the room first; a fix to
    // either belongs in both.
    private void Place(System.Drawing.Point corner, bool bottomRight)
    {
        _placing = true;
        try
        {
            SetRoom(RoomAt(corner, bottomRight));
            UpdateLayout();
            var scaling = DesktopScaling;
            Position = TopLeft(corner, bottomRight);
            // Onto a screen with another scaling: its size and its room in its units changed on the way, so once more.
            if (DesktopScaling != scaling)
            {
                SetRoom(RoomAt(corner, bottomRight));
                UpdateLayout();
                Position = TopLeft(corner, bottomRight);
            }
        }
        finally
        {
            _placing = false;
        }

        UpdateRoom();
        PersistPosition();
    }

    // A place on a screen: its corner, or the one across from it by the frame's size now (a frame partly past a screen's
    // edge); one on no screen (a screen since gone) stays unused.
    private bool OnAScreen(System.Drawing.Point corner, bool bottomRight) =>
        DataContext.Settings.IsOnScreen is not { } onScreen || onScreen(corner) || onScreen(FramePlacement.MoveCorner(corner, SizeInPixels(), bottomRight, !bottomRight));

    // The frame's own units in pixels of the screen: its scaling and its scale.
    // ponytail: MainWindow.Unit's twin, like SizeInPixels, Corner and TopLeft below (this TopLeft takes the corner's kind);
    // a fix to either belongs in both.
    private double Unit => DesktopScaling * _uiScale.GetWindowScale(this);

    // All a minimized frame shows: its title line, with its padding and border.
    private double Floor => TitleLine.DesiredSize.Height + FrameRoot.Padding.Top + FrameRoot.Padding.Bottom + FrameRoot.BorderThickness.Top + FrameRoot.BorderThickness.Bottom;

    // The least the grip makes it: the title line and what the Fight tab shows above its graphs, none of which scrolls (the
    // pull's row about 34, a banner's line 32, the overview 156), with a graph's head below.
    private double Least => Floor + 260;

    // The window's size in pixels (it has no frame).
    private System.Drawing.Size SizeInPixels() => new((int)Math.Round(Bounds.Width * DesktopScaling), (int)Math.Round(Bounds.Height * DesktopScaling));

    // The corner FightGraphsPosition and the scenes keep for the window's top left one: that one, or its bottom right one
    // while the frame grows upward; and back, from a corner of either kind (bottomRight), by the frame's size now.
    private System.Drawing.Point Corner(PixelPoint topLeft) =>
        FramePlacement.MoveCorner(new System.Drawing.Point(topLeft.X, topLeft.Y), SizeInPixels(), false, DataContext.Settings.FightGraphsGrowsUp);

    private PixelPoint TopLeft(System.Drawing.Point corner, bool bottomRight)
    {
        var topLeft = FramePlacement.MoveCorner(corner, SizeInPixels(), bottomRight, false);
        return new PixelPoint(topLeft.X, topLeft.Y);
    }

}
