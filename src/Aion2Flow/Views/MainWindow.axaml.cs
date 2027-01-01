using System.Collections.Specialized;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data.Converters;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Cloris.Aion2Flow.Assets.Icons;
using Cloris.Aion2Flow.Capture;
using Cloris.Aion2Flow.Controls;
using Cloris.Aion2Flow.Presentation;
using Cloris.Aion2Flow.SceneRuntime.Archive;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Hotkeys;
using Cloris.Aion2Flow.Services.Overlay;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.ViewModels;
using CommunityToolkit.Mvvm.DependencyInjection;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Cloris.Aion2Flow.Views;

public partial class MainWindow : Window
{
    private const uint WmWindowPosChanging = 0x0046;
    private const uint WmEnterSizeMove = 0x0231;
    private const uint WmExitSizeMove = 0x0232;
    private const int MaxNativeStyleRetries = 3;
    private static readonly object LiveSceneMenuItemTag = new();

    private Task _exportTask = Task.CompletedTask;
    private readonly GlobalHotkeyService _globalHotkeyService;
    private readonly SettingsService _settingsService;
    private readonly AvaloniaFrameClockService _frameClock;
    private readonly UiScaleService _uiScale;
    // Where the meter is, for the scenes: where it was last shown (minimized to the taskbar Windows puts it far off).
    private readonly FramePlacement _meterPlacement;
    private PixelPoint _shownPosition;
    private readonly SkillMonitorWindowController _skillMonitorWindowController;
    private readonly GroupFrameWindowController _groupFrameWindowController;
    private readonly FightGraphsWindowController _fightGraphsWindowController;
    private readonly HiddenCubesWindowController _hiddenCubesWindowController;
    private readonly PetFarmingWindowController _petFarmingWindowController;
    private readonly MapWindowController _mapWindowController;
    private readonly PvpRecapWindowController _pvpRecapWindowController;
    private readonly PlayerListWindowController _playerListWindowController;
    private readonly MvpWindowController _mvpWindowController;
    private readonly PlayerRecapWindowController _playerRecapWindowController;
    private readonly ProcessForegroundWatcher _foregroundWatcher;
    private readonly PlaybackWindowController _playbackWindowController = new();
    // Open details in own frame: the frames of a row's details.
    private readonly DetailsPopOutWindowController _detailsPopOuts;
    private readonly Control? _overlayRoot;
    // Where the meter takes clicks while the game has focus: all of it, its title line or none.
    private readonly FrameClickThrough _clickThrough;
    private bool _hotkeyAttached;
    private bool _frameClockAttached;
    // In place (OnOpened): from then on a meter that grows upward keeps its bottom right corner.
    private bool _opened;
    // The grip pressed: where, the window's edges and the pointer's distance from the edges it drags, on the screen;
    // and once it moves along an axis (MeterGeometry.Dragged), the width or height dragged, in the meter's own units.
    private (PixelPoint Press, PixelRect Window, PixelPoint Offset)? _grip;
    private double? _gripWidth;
    private double? _gripHeight;
    // The farthest the pointer went from the press along each axis, on the screen (MeterGeometry.Meant).
    private PixelPoint _gripTravel;
    // Growing upward, how tall the meter may be at most, in its own units (UpdateRoom); infinite growing downward.
    private double _room = double.PositiveInfinity;
    private bool _isNativeSizeMoveActive;
    private bool _autoHeightRefreshQueued;
    private bool _nativeStyleRefreshQueued;
    private int _nativeStyleRetryCount;

    public new MainViewModel DataContext { get => (MainViewModel)base.DataContext!; set => base.DataContext = value; }

    // A metric column's place in the meter's tables (the names in column 0), as CombatantColumns.Order has it: the column
    // the ConverterParameter names.
    public static readonly IValueConverter ColumnOf =
        new FuncValueConverter<CombatantSortMetric[], CombatantSortMetric, int>(static (order, column) => 1 + Array.IndexOf(order!, column));

    // Whether the bottom bar shows the metric the ConverterParameter names (CombatantColumns.FooterColumns, or the starred
    // FooterPartyColumns).
    public static readonly IValueConverter InFooter =
        new FuncValueConverter<CombatantSortMetric[], CombatantSortMetric, bool>(static (shown, column) => Array.IndexOf(shown!, column) >= 0);

    // Whether the solo meter shows the column the ConverterParameter names (CombatantColumns.SkillColumns).
    public static readonly IValueConverter InSkills =
        new FuncValueConverter<SkillColumn[], SkillColumn, bool>(static (shown, column) => Array.IndexOf(shown!, column) >= 0);

    // "/s" after your DPS and HPS in the bottom bar, none after "–" (you not in what it counts), as DPS alive has it.
    public static readonly IValueConverter PerSecond = new FuncValueConverter<double, string?>(static value => double.IsNaN(value) ? null : "/s");

    public MainWindow()
    {
        DataContext = Ioc.Default.GetRequiredService<MainViewModel>();
        _globalHotkeyService = Ioc.Default.GetRequiredService<GlobalHotkeyService>();
        _settingsService = Ioc.Default.GetRequiredService<SettingsService>();
        _frameClock = Ioc.Default.GetRequiredService<AvaloniaFrameClockService>();
        _uiScale = Ioc.Default.GetRequiredService<UiScaleService>();
        _skillMonitorWindowController = Ioc.Default.GetRequiredService<SkillMonitorWindowController>();
        _groupFrameWindowController = Ioc.Default.GetRequiredService<GroupFrameWindowController>();
        _fightGraphsWindowController = Ioc.Default.GetRequiredService<FightGraphsWindowController>();
        _hiddenCubesWindowController = Ioc.Default.GetRequiredService<HiddenCubesWindowController>();
        _petFarmingWindowController = Ioc.Default.GetRequiredService<PetFarmingWindowController>();
        _mapWindowController = Ioc.Default.GetRequiredService<MapWindowController>();
        _pvpRecapWindowController = Ioc.Default.GetRequiredService<PvpRecapWindowController>();
        _playerListWindowController = Ioc.Default.GetRequiredService<PlayerListWindowController>();
        _mvpWindowController = Ioc.Default.GetRequiredService<MvpWindowController>();
        _playerRecapWindowController = Ioc.Default.GetRequiredService<PlayerRecapWindowController>();
        _foregroundWatcher = Ioc.Default.GetRequiredService<ProcessForegroundWatcher>();
        _detailsPopOuts = new DetailsPopOutWindowController(DataContext, _uiScale, Ioc.Default.GetRequiredService<BossMechanics>);
        DataContext.InitializeAsync().ConfigureAwait(false);
        InitializeComponent();
        ApplyGraphsScale();
        AttachTitleBar();
        _clickThrough = FrameClickThrough.Attach(this, DataContext.SettingsFlyout, SettingsFlyoutViewModel.MeterKey, MainHudShell, TitleLine);
        _overlayRoot = Content as Control;
        DataContext.EncounterHistory.CollectionChanged += OnEncounterHistoryCollectionChanged;
        DataContext.SettingsFlyout.PropertyChanged += OnSettingsFlyoutPropertyChanged;
        DataContext.SettingsFlyout.TwinLibraryWanted += OnTwinLibraryWanted;
        DataContext.SettingsFlyout.RotationExplorerWanted += OnRotationExplorerWanted;
        DataContext.SettingsFlyout.PlayerHistoryWanted += OnPlayerHistoryWanted;
        DataContext.SettingsFlyout.TutorialWanted += StartTutorial;
        _foregroundWatcher.ForegroundChanged += OnForegroundChanged;
        _meterPlacement = new FramePlacement(() => Corner(_shownPosition), corner =>
        {
            if (WindowState != WindowState.Minimized)
                Position = TopLeft(corner);
        }, SizeInPixels);
        DataContext.SettingsFlyout.IsOnScreen = corner => Screens.All.Any(screen =>
            corner.X >= screen.Bounds.X - 8 && corner.X <= screen.Bounds.Right + 8 && corner.Y >= screen.Bounds.Y - 8 && corner.Y <= screen.Bounds.Bottom + 8);
        DataContext.CombatantColumns.PropertyChanged += OnCombatantColumnsPropertyChanged;
        DataContext.PropertyChanged += OnNewFightWidths;
        AppFont.Changed += OnTextSizeChanged;
        ApplyMeterWidth();
        Width = DataContext.CombatantColumns.OverlayWidth;
        TitleBarLeft.SizeChanged += OnTitleBarSizeChanged;
        TitleBarRight.SizeChanged += OnTitleBarSizeChanged;
        DataContext.IsMeterFolded = DataContext.SettingsFlyout.IsMinimized(SettingsFlyoutViewModel.MeterKey);
        ApplyMeterHeight();
        LayoutUpdated += (_, _) =>
        {
            FitRows();
            if (DataContext.CombatantColumns.GripWidth > 0)
                MeasureColumns();
            MeasureFooter();
        };
        FrameChrome.AttachHand(this, HandButton, DataContext.SettingsFlyout, SettingsFlyoutViewModel.MeterKey);
        MeterGeometry.AttachColumnDrag(this, DataContext.SettingsFlyout.MoveMeterColumn);
        RebuildEncounterHistoryMenuItems();
        _globalHotkeyService.Triggered += OnGlobalHotkeyTriggered;
        DigitalTwinLibraryWindow.OpenChanged += OnTwinLibraryOpenChanged;
        RotationExplorerWindow.OpenChanged += OnRotationExplorerOpenChanged;
        PlayerHistoryWindow.OpenChanged += OnPlayerHistoryOpenChanged;
        Activated += OnFocusChanged;
        Deactivated += OnFocusChanged;
        PositionChanged += OnWindowPositionChanged;
        Screens.Changed += OnScreensChanged;
        // Not a place off every screen: older versions saved -32000,-32000 for a meter closed while minimized, and a screen can
        // be gone since. With no screen known yet, as saved. Its bottom right corner (growing upward) waits for its size.
        if (SavedCorner() is { } saved && !DataContext.SettingsFlyout.MeterGrowsUp)
            Position = new(saved.X, saved.Y);
    }

    private System.Drawing.Point? SavedCorner() =>
        _settingsService.Current.MainWindowPosition is { } saved && (Screens.All.Count == 0 || DataContext.SettingsFlyout.IsOnScreen!(saved)) ? saved : null;

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        _shownPosition = Position;
        DataContext.SettingsFlyout.AttachFramePlacement(SettingsFlyoutViewModel.MeterKey, _meterPlacement);
        DataContext.SettingsFlyout.RefreshTargetProcessForegroundState();
        _uiScale.RegisterWindow(this);
        // As wide as its title line needs (measured in the first layout) before it shows anything; growing upward, its bottom
        // right corner put back once it has its size, as the group frame does with its top right one.
        _uiScale.SetWindowBaseWidth(this, DataContext.CombatantColumns.OverlayWidth);
        if (DataContext.SettingsFlyout.MeterGrowsUp && SavedCorner() is { } corner)
        {
            UpdateLayout();
            var scaling = DesktopScaling;
            Position = TopLeft(corner);
            // Onto a screen with another scaling: its size changed on the way, so once more with that size.
            if (DesktopScaling != scaling)
            {
                UpdateLayout();
                Position = TopLeft(corner);
            }
        }

        // In place: growing upward, no taller from now on than the room above it there.
        _opened = true;
        UpdateRoom();
        RebuildEncounterHistoryMenuItems();
        AttachGlobalHotkeyHook();
        AttachFrameClock();
        if (!SynchronizeOverlayTopmostBand())
        {
            ScheduleNativeStyleRefresh();
        }
        _skillMonitorWindowController.ShowOrActivate(this);
        _groupFrameWindowController.ShowOrActivate(this);
        _fightGraphsWindowController.ShowOrActivate(this);
        _hiddenCubesWindowController.ShowOrActivate(this);
        _petFarmingWindowController.ShowOrActivate(this);
        _mapWindowController.ShowOrActivate(this);
        _pvpRecapWindowController.ShowOrActivate(this);
        _playerListWindowController.ShowOrActivate(this);
        _mvpWindowController.ShowOrActivate(this);
        _playerRecapWindowController.ShowOrActivate(this);
        CenterLineWindow.Follow(this, DataContext.SettingsFlyout, _foregroundWatcher);
        LudraTrialWindow.Follow(this, DataContext.SettingsFlyout, _settingsService, _uiScale, Ioc.Default.GetRequiredService<WinDivertCaptureService>());
        NextMechanicWindow.Follow(this, DataContext.SettingsFlyout, _settingsService, _uiScale, Ioc.Default.GetRequiredService<WinDivertCaptureService>(),
            Ioc.Default.GetRequiredService<BossMechanics>);
        WorldBossesWindow.Follow(this, DataContext.SettingsFlyout, _settingsService, _uiScale, Ioc.Default.GetRequiredService<WorldBossesViewModel>());
        BattleRoyaleWindow.Follow(this, DataContext.SettingsFlyout, _settingsService, _uiScale, Ioc.Default.GetRequiredService<WinDivertCaptureService>(),
            Ioc.Default.GetRequiredService<GameResourceService>(), Ioc.Default.GetRequiredService<PlayerNameDisplayService>());
        RestoreAfterTutorial();
        ApplyOpacity();
        ApplyFocusClickThrough();
    }

    private void AttachFrameClock()
    {
        if (_frameClockAttached)
        {
            return;
        }

        _frameClockAttached = true;
        _frameClock.Frame += OnAnimationFrame;
        _frameClock.Attach(this);
    }

    private void OnAnimationFrame(object? sender, AvaloniaFrameEventArgs e) => DataContext.ProcessUiFrame(e.Timestamp);

    private void AttachGlobalHotkeyHook()
    {
        if (_hotkeyAttached)
        {
            return;
        }

        var hwnd = TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;
        if (hwnd == IntPtr.Zero)
        {
            return;
        }

        Win32Properties.AddWndProcHookCallback(this, WndProcHook);
        _globalHotkeyService.AttachWindow(hwnd);
        DataContext.SettingsFlyout.RefreshHotkeyRegistrationState(_globalHotkeyService.IsAttachedTo(hwnd));
        _hotkeyAttached = true;
    }

    private nint WndProcHook(nint hWnd, uint msg, nint wParam, nint lParam, ref bool handled)
    {
        if (msg == GlobalHotkeyService.WmHotkey)
        {
            _globalHotkeyService.HandleWindowMessage(msg, wParam);
        }
        else if (msg == WmEnterSizeMove)
        {
            _isNativeSizeMoveActive = true;
        }
        else if (msg == WmExitSizeMove)
        {
            _isNativeSizeMoveActive = false;
            UpdateRoom();
            ScheduleOverlayAutoHeightRefresh();
        }
        else if (msg == WmWindowPosChanging && _opened && !_isNativeSizeMoveActive && DataContext.SettingsFlyout.MeterGrowsUp)
        {
            KeepBottomRight(hWnd, lParam);
        }

        return default;
    }

    // Growing upward the meter keeps its bottom right corner as it grows and shrinks (rows, sections, the fold, columns, the
    // UI scale, its grip): Avalonia's resize, which keeps the top left one, becomes one move-and-resize, so the bottom edge
    // never jumps (MeterGeometry.KeepBottomRight). Not in Windows' move loop, which puts the size back meanwhile. Coming back
    // from its spot while minimized (-32000; from the taskbar or the tutorial), at the bottom right corner it had before,
    // whatever size it got meanwhile (MeterGeometry.Restored).
    private unsafe void KeepBottomRight(nint hwnd, nint windowPos)
    {
        var change = (WINDOWPOS*)windowPos;
        if (!PInvoke.GetWindowRect(new HWND(hwnd), out var now))
            return;

        var (flags, to) = ((uint)change->flags, new PixelPoint(change->x, change->y));
        PixelPoint? topLeft = null;
        // ponytail: a minimized meter known by Windows' hidden spot (-32000, the shell's default); with minimized windows
        // arranged on the desktop it comes back at its top left corner as before. Track the minimize itself if that matters.
        if (now.left == -32000)
        {
            var corner = Corner(_shownPosition);
            topLeft = MeterGeometry.Restored(flags, to, change->cx, change->cy, new PixelPoint(corner.X, corner.Y));
        }
        else if (WindowState == WindowState.Normal)
            topLeft = MeterGeometry.KeepBottomRight(flags, new PixelRect(now.left, now.top, now.right - now.left, now.bottom - now.top), to, change->cx, change->cy);

        if (topLeft is not { } place)
            return;

        (change->x, change->y) = (place.X, place.Y);
        change->flags &= ~SET_WINDOW_POS_FLAGS.SWP_NOMOVE;
    }

    private void OnGlobalHotkeyTriggered(GlobalHotkeyAction action)
    {
        if (DataContext.SettingsFlyout.CapturingHotkeyAction is not null)
        {
            return;
        }

        // The meter's hand, from the game.
        if (action == GlobalHotkeyAction.CycleOverlayInteraction)
        {
            DataContext.SettingsFlyout.ToggleClickableWithoutFocus(SettingsFlyoutViewModel.MeterKey);
            return;
        }

        if (action == GlobalHotkeyAction.MinimizeAllFrames)
        {
            DataContext.SettingsFlyout.ToggleMinimizeAll();
            return;
        }

        // The tour keeps the frames where it shows them: no scene now.
        if (DataContext.SettingsFlyout.TutorialRunning && (action == GlobalHotkeyAction.SaveScene || GlobalHotkeyService.TryGetSceneId(action, out _)))
            return;

        if (action == GlobalHotkeyAction.SaveScene)
        {
            ScenePromptWindow.Ask(this, DataContext.SettingsFlyout, _uiScale);
            return;
        }

        if (GlobalHotkeyService.TryGetSceneId(action, out var sceneId))
        {
            DataContext.SettingsFlyout.ApplyScene(sceneId);
            return;
        }

        if (action == GlobalHotkeyAction.BattleReset && DataContext.IsCapturing && DataContext.ResetCommand.CanExecute(null))
        {
            DataContext.ResetCommand.Execute(null);
        }
    }

    protected override async void OnClosing(WindowClosingEventArgs e)
    {
        EndTutorial(done: false);
        if (!_exportTask.IsCompleted)
        {
            e.Cancel = true;
            try
            {
                await _exportTask;
            }
            catch
            {
                // The export shows its own failure.
            }

            Close();
            return;
        }

        DataContext.EncounterHistory.CollectionChanged -= OnEncounterHistoryCollectionChanged;
        DataContext.SettingsFlyout.PropertyChanged -= OnSettingsFlyoutPropertyChanged;
        DataContext.SettingsFlyout.TwinLibraryWanted -= OnTwinLibraryWanted;
        DataContext.SettingsFlyout.RotationExplorerWanted -= OnRotationExplorerWanted;
        DataContext.SettingsFlyout.PlayerHistoryWanted -= OnPlayerHistoryWanted;
        DataContext.SettingsFlyout.TutorialWanted -= StartTutorial;
        _foregroundWatcher.ForegroundChanged -= OnForegroundChanged;
        DataContext.SettingsFlyout.DetachFramePlacement(SettingsFlyoutViewModel.MeterKey, _meterPlacement);
        DataContext.CombatantColumns.PropertyChanged -= OnCombatantColumnsPropertyChanged;
        DataContext.PropertyChanged -= OnNewFightWidths;
        AppFont.Changed -= OnTextSizeChanged;
        _globalHotkeyService.Triggered -= OnGlobalHotkeyTriggered;
        Activated -= OnFocusChanged;
        Deactivated -= OnFocusChanged;
        PositionChanged -= OnWindowPositionChanged;
        Screens.Changed -= OnScreensChanged;
        _globalHotkeyService.DetachWindow();
        // Where it last showed (its bottom right corner while it grows upward): minimized, Windows puts it at -32000,-32000,
        // off every screen at the next start. Not once it's gone: Avalonia's Shutdown() ("Update now") closes it a second
        // time, when the gone window's Position reads 0,0 (see GroupFrameWindow.PersistPosition).
        if (PlatformImpl is not null)
        {
            var shown = Corner(WindowState == WindowState.Minimized ? _shownPosition : Position);
            _settingsService.Update(settings => settings.MainWindowPosition = shown);
        }

        _playbackWindowController.Close();
        _skillMonitorWindowController.Close();
        _groupFrameWindowController.Close();
        _fightGraphsWindowController.Close();
        _hiddenCubesWindowController.Close();
        _petFarmingWindowController.Close();
        _mapWindowController.Close();
        _pvpRecapWindowController.Close();
        _playerListWindowController.Close();
        _mvpWindowController.Close();
        _playerRecapWindowController.Close();
        _detailsPopOuts.CloseAll();
        base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        DigitalTwinLibraryWindow.OpenChanged -= OnTwinLibraryOpenChanged;
        RotationExplorerWindow.OpenChanged -= OnRotationExplorerOpenChanged;
        PlayerHistoryWindow.OpenChanged -= OnPlayerHistoryOpenChanged;
        if (_frameClockAttached)
        {
            _frameClock.Frame -= OnAnimationFrame;
            _frameClock.Detach(this);
            _frameClockAttached = false;
        }

        if (_hotkeyAttached)
        {
            Win32Properties.RemoveWndProcHookCallback(this, WndProcHook);
            _hotkeyAttached = false;
        }

        base.OnClosed(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == WindowStateProperty && WindowState != WindowState.Minimized)
        {
            // Back from the taskbar: its place came while it was still minimized (OnWindowPositionChanged), and growing upward
            // it can be another one than before (KeepBottomRight).
            _shownPosition = Position;
            ScheduleNativeStyleRefresh();
        }
    }

    // Moved (a scene, its corner put back as it opens, back from the taskbar), or a screen or its taskbar changed: the room
    // above it with it.
    private void OnWindowPositionChanged(object? sender, PixelPointEventArgs e)
    {
        if (WindowState != WindowState.Minimized && e.Point is not { X: -32000, Y: -32000 })
            _shownPosition = e.Point;
        UpdateRoom();
    }

    private void OnScreensChanged(object? sender, EventArgs e) => UpdateRoom();

    private void ScheduleNativeStyleRefresh()
    {
        _nativeStyleRetryCount = 0;
        QueueNativeStyleRefresh();
    }

    private void QueueNativeStyleRefresh()
    {
        if (_nativeStyleRefreshQueued)
        {
            return;
        }

        _nativeStyleRefreshQueued = true;
        Dispatcher.UIThread.Post(RefreshNativeWindowStyles, DispatcherPriority.Loaded);
    }

    private void RefreshNativeWindowStyles()
    {
        _nativeStyleRefreshQueued = false;
        if (PlatformImpl is null || WindowState == WindowState.Minimized)
        {
            return;
        }

        if (!NativeOverlayWindowStyles.SetInputTransparent(this, _clickThrough.State.RequiresInputTransparency()) || !SynchronizeOverlayTopmostBand())
        {
            ScheduleNativeStyleRetry();
            return;
        }

        _nativeStyleRetryCount = 0;
    }

    private void ScheduleNativeStyleRetry()
    {
        if (_nativeStyleRetryCount >= MaxNativeStyleRetries)
        {
            return;
        }

        _nativeStyleRetryCount++;
        QueueNativeStyleRefresh();
    }

    // Focus has only settled once the event is through (as for the frames).
    private void OnFocusChanged(object? sender, EventArgs e)
    {
        ApplyFocusClickThrough();
        Dispatcher.UIThread.Post(ApplyFocusClickThrough);
    }

    // While the overlay has focus, or the meter is clickable without focus, the meter takes clicks. Otherwise the mouse goes
    // through it to the game, except over its title line while "Title line always clickable" is on (a click there gives the
    // overlay focus; FrameClickThrough), and through the ping graph and the details. Its hand shows only while the overlay
    // has focus, like the frames' eye and cross. The details frames go along (on top again, as the frames raise themselves).
    private void ApplyFocusClickThrough()
    {
        if (PlatformImpl is null)
        {
            return;
        }

        var focused = NativeOverlayWindowStyles.IsCurrentProcessForeground() || IsActive;
        MainHudShell.Classes.Set("interactive", focused);
        // The graphs' hints only while the overlay has focus (their own window: the shell's class doesn't reach it).
        GraphsPresenter.Classes.Set("interactive", focused);
        _clickThrough.SetAppFocused(focused);
        ApplyPopupClickThrough();
        _detailsPopOuts.Synchronize(focused, DataContext.SettingsFlyout.IsAlwaysOnTop);
    }

    private bool SynchronizeOverlayTopmostBand()
    {
        if (PlatformImpl is null)
        {
            return false;
        }

        var isTopmost = DataContext.SettingsFlyout.IsAlwaysOnTop;
        if (!NativeOverlayWindowStyles.SetTopmostBand(this, isTopmost))
        {
            return false;
        }

        _detailsPopOuts.Synchronize(NativeOverlayWindowStyles.IsCurrentProcessForeground() || IsActive, isTopmost);
        // The open ping graph goes along, after the frames (its window is its own: the game or a frame would cover it).
        if (PingPopupHost is not null)
            Dispatcher.UIThread.Post(RaisePingPopup, DispatcherPriority.Background);

        return true;
    }

    private void OnSettingsFlyoutPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SettingsFlyoutViewModel.IsAlwaysOnTop))
        {
            if (!SynchronizeOverlayTopmostBand())
            {
                ScheduleNativeStyleRefresh();
            }
            return;
        }

        // Its hand, the shortcut, the settings or a scene: the ping graph and the details go along.
        if (e.PropertyName == nameof(SettingsFlyoutViewModel.ClickableWithoutFocus))
        {
            ApplyFocusClickThrough();
            return;
        }

        // Off (Settings → DPS meter, a scene): hidden by Windows alone, so its frames, the frame clock, the shortcuts (sent to
        // this window) and the workflows run on (NativeOverlayWindowStyles.SetShown); the ping graph and the details, windows
        // of their own, close with it. The details frames hide with it and come back with it.
        if (e.PropertyName == nameof(SettingsFlyoutViewModel.MeterShown))
        {
            var shown = DataContext.SettingsFlyout.MeterShown;
            if (!shown)
            {
                PingPopup.IsOpen = false;
                CloseTransientSurfaces();
            }

            NativeOverlayWindowStyles.SetShown(this, shown);
            _detailsPopOuts.SetShown(shown);
            return;
        }

        // Folded with its eye, or with every frame by the "minimize all" shortcut.
        if (e.PropertyName == nameof(SettingsFlyoutViewModel.MinimizedFrames))
        {
            var folded = DataContext.SettingsFlyout.IsMinimized(SettingsFlyoutViewModel.MeterKey);
            if (DataContext.IsMeterFolded != folded)
            {
                // Folding the meter closes the ping graph (the wifi icon opens it again, folded too).
                if (folded)
                    PingPopup.IsOpen = false;
                DataContext.IsMeterFolded = folded;
                ScheduleOverlayAutoHeightRefresh();
            }
            return;
        }

        if (e.PropertyName is nameof(SettingsFlyoutViewModel.OverlayOpacityPercent) or nameof(SettingsFlyoutViewModel.FooterGraphsOpacityPercent))
            ApplyOpacity();
        else if (e.PropertyName == nameof(SettingsFlyoutViewModel.FooterGraphsScalePercent))
            ApplyGraphsScale();
        // The grip let go, or a double-click on it: the height it may grow to and its width, or automatic again.
        else if (e.PropertyName == nameof(SettingsFlyoutViewModel.MeterMaxHeight))
            ApplyMeterHeight();
        else if (e.PropertyName == nameof(SettingsFlyoutViewModel.MeterWidth))
            ApplyMeterWidth();
        // Growing the other way from now on: the meter stays where it is, the corner it keeps is the other one, and only
        // growing upward the room above it counts.
        else if (e.PropertyName == nameof(SettingsFlyoutViewModel.MeterGrowsUp))
        {
            var corner = Corner(_shownPosition);
            _settingsService.Update(settings => settings.MainWindowPosition = corner);
            UpdateRoom();
        }
        // Fewer Visible rows can fit in the room above the meter where more didn't: no layout pass comes while it shows the
        // rows that fit.
        else if (e.PropertyName == nameof(SettingsFlyoutViewModel.MaxVisibleCombatantRows))
            FitRows();
    }

    // The opacity slider is all that changes the meter's opacity: its content fades, and its see-through panel fills in
    // until it's solid. The ping and FPS graphs have a slider of their own that works the same way; the flyouts are left
    // alone (the details panel has its own slider too).
    private void ApplyOpacity()
    {
        var settings = DataContext.SettingsFlyout;
        MainHudShell.Opacity = settings.OverlayContentOpacity;
        FrameLook.FillBackdrop(this, HeaderBackdrop, "OverlayBrush.MainHudBackdrop", settings.OverlayBackdropFill);
        FrameLook.FillBackdrop(this, ContentBackdrop, "OverlayBrush.MainHudContentBackdrop", settings.OverlayBackdropFill);
        GraphsPresenter.Opacity = settings.FooterGraphsContentOpacity;
        FrameLook.FillBackdrop(this, PingBackdrop, "OverlayBrush.MainHudContentBackdrop", settings.FooterGraphsBackdropFill);
    }

    // The ping and FPS graphs' own size: at 100 % both side by side are as wide as the meter, the card's padding and border
    // included (read once it's styled, as it opens), so they grow and shrink with its width; one alone is half that.
    private void ApplyGraphsScale()
    {
        var (row, chrome) = (GraphsRow, GraphsPresenter.Padding + GraphsPresenter.BorderThickness);
        var both = PingGraphPanel.Width + FrameRateGraphPanel.Width + row.Spacing + row.Margin.Left + row.Margin.Right + chrome.Left + chrome.Right;
        var scale = DataContext.CombatantColumns.OverlayWidth / both * DataContext.SettingsFlyout.FooterGraphsScalePercent / 100d;
        GraphsScale.LayoutTransform = new ScaleTransform(scale, scale);
    }

    // The details opacity slider works the same way on the details panel's card (its brush from the meter's theme: the
    // flyout isn't shown yet).
    private void ApplyDetailOpacity(CombatantDetailsFlyoutView flyoutView)
    {
        if (flyoutView.Content is Border card)
            FrameLook.ApplyDetailOpacity(flyoutView, card, DataContext.SettingsFlyout, this);
    }

    private void OnCombatantColumnsPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(CombatantColumnLayoutViewModel.OverlayWidth))
        {
            _uiScale.SetWindowBaseWidth(this, DataContext.CombatantColumns.OverlayWidth);
            ApplyGraphsScale();
        }
        else if (e.PropertyName is nameof(CombatantColumnLayoutViewModel.Order) or nameof(CombatantColumnLayoutViewModel.SkillColumns))
            MeterGeometry.ForgetHiddenWidths(MeterBody);
        else if (e.PropertyName is nameof(CombatantColumnLayoutViewModel.FooterColumns) or nameof(CombatantColumnLayoutViewModel.FooterPartyColumns)
                 or nameof(CombatantColumnLayoutViewModel.ShowTotalDamagePerSecond) or nameof(CombatantColumnLayoutViewModel.UseCompactMainMetrics))
            _footerAnew = true;
    }

    // Set when the bottom bar's makeup changes (its values, the total DPS, compact or not, a new fight's widths): measured
    // anew then, otherwise it only grows. Set by the change notices, which come with the bar's own (frame-batched), so the
    // next layout shows the new makeup.
    private bool _footerAnew;

    private void OnNewFightWidths(object? sender, PropertyChangedEventArgs e) => _footerAnew |= e.PropertyName == nameof(MainViewModel.NumericStableWidthScopeKey);

    // What the bottom bar needs at 100 % UI scale (CombatantColumns.FooterWidth, which the meter is never narrower than),
    // measured after every layout while the bar shows.
    private void MeasureFooter()
    {
        if (!BottomBar.IsEffectivelyVisible)
            return;

        var columns = DataContext.CombatantColumns;
        var width = FooterWidthAfter(columns.FooterWidth, FooterNeeds(BottomBar, BottomBarGrid, BottomBarLeft, BottomBarDots, PingButton, BottomBarRight, BottomBarGrip), _footerAnew);
        if (width != columns.FooterWidth)
            columns.FooterWidth = width;
        _footerAnew = false;
    }

    // The bar laid out as MainWindow.axaml has it: the status dots and the ping on the left (the FPS and the odyle may still be
    // cut off, as before), all on the right, and the grip's room while it's up in the title line too, as the title line
    // counts it (OnTitleBarSizeChanged).
    internal static double FooterNeeds(Border bar, Grid grid, StackPanel left, Control dots, Control ping, StackPanel right, Control grip) =>
        bar.Padding.Left + bar.Padding.Right + grid.Margin.Left + grid.Margin.Right + grid.ColumnSpacing
        + left.Margin.Left + dots.DesiredSize.Width + left.Spacing + ping.DesiredSize.Width
        + right.DesiredSize.Width
        + (grip.IsVisible ? 0 : grip.Margin.Left + grip.Width + grip.Margin.Right + right.Spacing);

    // The width kept for the bar: what it needs now once its makeup changed (anew), otherwise only ever wider, so the meter
    // doesn't twitch as the ping's digits come and go; half a pixel either way changes nothing.
    internal static double FooterWidthAfter(double kept, double needed, bool anew) =>
        (anew ? Math.Abs(needed - kept) > 0.5 : needed > kept + 0.5) ? needed : kept;

    // The title line's buttons and margins and 40 for the map's name (the one place to drag and fold the meter): the meter
    // is never narrower (CombatantColumns.TitleWidth). The buttons change with the tutorial's "?". The grip's room counts
    // while it's in the bottom bar too, so switching the direction leaves the meter as wide as it is and where it is.
    private void OnTitleBarSizeChanged(object? sender, SizeChangedEventArgs e) =>
        DataContext.CombatantColumns.TitleWidth = TitleBarLeft.DesiredSize.Width + TitleBarRight.DesiredSize.Width + 2 * TitleBar.ColumnSpacing
            + TitleBar.Margin.Left + TitleBar.Margin.Right + 40
            + (TitleGrip.IsVisible ? 0 : TitleGrip.Margin.Left + TitleGrip.Width + TitleGrip.Margin.Right + TitleBarLeft.Spacing);

    private void CloseTransientSurfaces()
    {
        EncounterHistoryButton.Flyout?.Hide();
        if (GetValue(FlyoutBase.AttachedFlyoutProperty) is Flyout detailsFlyout)
        {
            detailsFlyout.Hide();
        }
    }

    private void Minimize(object? sender, RoutedEventArgs e)
    {
        WindowState = WindowState.Minimized;
    }

    private void Exit(object? sender, RoutedEventArgs e)
    {
        Close();
    }

    // The title bar's navigation: a frame on or off, as in its tab of the settings.
    private void NavGroupFrameClicked(object? sender, RoutedEventArgs e) => DataContext.SettingsFlyout.GroupFrameEnabled ^= true;

    private void NavSkillMonitorClicked(object? sender, RoutedEventArgs e) => DataContext.SettingsFlyout.SkillMonitorEnabled ^= true;

    private void NavFightGraphsClicked(object? sender, RoutedEventArgs e) => DataContext.SettingsFlyout.FightGraphsEnabled ^= true;

    private void NavHiddenCubesClicked(object? sender, RoutedEventArgs e) => DataContext.SettingsFlyout.HiddenCubesEnabled ^= true;

    private void NavPetFarmingClicked(object? sender, RoutedEventArgs e) => DataContext.SettingsFlyout.PetFarmingEnabled ^= true;

    private void NavMapClicked(object? sender, RoutedEventArgs e) => DataContext.SettingsFlyout.MapEnabled ^= true;

    private void NavPvpRecapClicked(object? sender, RoutedEventArgs e) => DataContext.SettingsFlyout.PvpRecapEnabled ^= true;

    private void NavPlayerListClicked(object? sender, RoutedEventArgs e) => DataContext.SettingsFlyout.PlayerListEnabled ^= true;

    private void NavMvpClicked(object? sender, RoutedEventArgs e) => DataContext.SettingsFlyout.MvpEnabled ^= true;

    private void NavPlayerRecapClicked(object? sender, RoutedEventArgs e) => DataContext.SettingsFlyout.PlayerRecapEnabled ^= true;

    private void NavLudraTrialClicked(object? sender, RoutedEventArgs e) => DataContext.SettingsFlyout.LudraTrialEnabled ^= true;

    private void NavNextMechanicClicked(object? sender, RoutedEventArgs e) => DataContext.SettingsFlyout.NextMechanicEnabled ^= true;

    private void NavWorldBossesClicked(object? sender, RoutedEventArgs e) => DataContext.SettingsFlyout.WorldBossesEnabled ^= true;

    private void NavBattleRoyaleClicked(object? sender, RoutedEventArgs e) => DataContext.SettingsFlyout.BattleRoyaleEnabled ^= true;

    private void NavLeaderBoardClicked(object? sender, RoutedEventArgs e) => DataContext.SettingsFlyout.LeaderBoardEnabled ^= true;

    // The centre line (CenterLineWindow), which has no tab of its own.
    private void NavCenterLineClicked(object? sender, RoutedEventArgs e) => DataContext.SettingsFlyout.CenterLineShown ^= true;

    private void OnPlayerHistoryOpenChanged() => DataContext.IsPlayerHistoryOpen = PlayerHistoryWindow.IsOpen;

    // The title bar's book: opens the player history, a second click closes it again (like the twin library's people).
    private void PlayerHistoryClicked(object? sender, RoutedEventArgs e)
    {
        if (PlayerHistoryWindow.IsOpen)
            PlayerHistoryWindow.CloseOpen();
        else
            PlayerHistoryWindow.Open(this);
    }

    // A scene that has the player history open or closed.
    private void OnPlayerHistoryWanted(bool open)
    {
        if (open)
            PlayerHistoryWindow.Open(this, activate: false);
        else
            PlayerHistoryWindow.CloseOpen();
    }

    private void OnTwinLibraryOpenChanged() => DataContext.IsTwinLibraryOpen = DigitalTwinLibraryWindow.IsOpen;

    // The title bar's people: opens the library, a second click closes it again (like the explorer's tree).
    private void TwinLibraryClicked(object? sender, RoutedEventArgs e)
    {
        if (DigitalTwinLibraryWindow.IsOpen)
            DigitalTwinLibraryWindow.CloseOpen();
        else
            OpenTwinLibrary();
    }

    // A scene that has the twin library open or closed.
    private void OnTwinLibraryWanted(bool open)
    {
        if (open)
            OpenTwinLibrary(activate: false);
        else
            DigitalTwinLibraryWindow.CloseOpen();
    }

    // Not while its feature is switched off (build 138): its button is hidden then and no scene opens it, nor does the tour.
    private void OpenTwinLibrary(bool activate = true)
    {
        if (!DataContext.SettingsFlyout.TwinLibraryFeatureEnabled)
            return;

        DigitalTwinLibraryWindow.Open(
            Ioc.Default.GetRequiredService<DigitalTwinLibrary>(),
            Ioc.Default.GetRequiredService<DigitalTwinService>(),
            DataContext.Localization,
            Ioc.Default.GetRequiredService<GameResourceService>().ServerNames.ToDictionary(static server => server.Key, static server => server.Value.ServerName),
            DataContext.LocalPlayerServerId,
            DataContext.SettingsFlyout,
            _uiScale,
            this,
            activate,
            () => DataContext.LocalCharacter);
    }

    private void OnRotationExplorerOpenChanged() => DataContext.IsRotationExplorerOpen = RotationExplorerWindow.IsOpen;

    // The title bar's tree: opens the explorer, a second click closes it again (like the frames' buttons).
    private void RotationExplorerClicked(object? sender, RoutedEventArgs e)
    {
        if (RotationExplorerWindow.IsOpen)
            RotationExplorerWindow.CloseOpen();
        else
            OpenRotationExplorer();
    }

    // A scene that has the explorer open or closed.
    private void OnRotationExplorerWanted(bool open)
    {
        if (open)
            OpenRotationExplorer(activate: false);
        else
            RotationExplorerWindow.CloseOpen();
    }

    // No engine singleton: the window's view model makes its own worker; RotationData is static.
    private void OpenRotationExplorer(bool activate = true) =>
        RotationExplorerWindow.Open(
            Ioc.Default.GetRequiredService<GameResourceService>(),
            DataContext.Localization,
            Ioc.Default.GetRequiredService<DigitalTwinLibrary>(),
            Ioc.Default.GetRequiredService<DigitalTwinService>(),
            DataContext.SettingsFlyout,
            _settingsService,
            _uiScale,
            this,
            activate,
            () => DataContext.LocalCharacter,
            () => DataContext.ArrivalStats);

    // The wifi icon: the last hour's pings open below the meter, or closed again; the monitor icon the same for the game's
    // frame rate, beside the pings while they're open. Closed by the meter's folding, a graph opens alone again.
    private void PingButtonClicked(object? sender, RoutedEventArgs e) => ToggleGraph(PingGraphPanel, FrameRateGraphPanel);

    private void FrameRateButtonClicked(object? sender, RoutedEventArgs e) => ToggleGraph(FrameRateGraphPanel, PingGraphPanel);

    private void ToggleGraph(Control graph, Control other) =>
        (graph.IsVisible, other.IsVisible, PingPopup.IsOpen) = Toggled(PingPopup.IsOpen, graph.IsVisible, other.IsVisible);

    // A graph's icon clicked: its graph shown or not, the other left as it is; the popup open while either shows. Closed
    // (the meter folded), the popup opens with this graph alone.
    internal static (bool Graph, bool Other, bool Open) Toggled(bool open, bool graph, bool other)
    {
        var (shown, rest) = open ? (!graph, other) : (true, false);
        return (shown, rest, shown || rest);
    }

    // The overlay got or lost the focus to another program (the meter's clicks go by that). The frames raise themselves
    // when the game or the overlay comes to the front (at Default priority): the open ping graph after them.
    private void OnForegroundChanged()
    {
        Dispatcher.UIThread.Post(ApplyFocusClickThrough);
        Dispatcher.UIThread.Post(RaisePingPopup, DispatcherPriority.Background);
    }

    private void RaisePingPopup()
    {
        if (PingPopupHost is { } host)
            NativeOverlayWindowStyles.SetTopmostBand(host, DataContext.SettingsFlyout.IsAlwaysOnTop);
    }

    // The ping graph's own window (a new one each time it opens); null while it's closed.
    private TopLevel? PingPopupHost =>
        PingPopup is { IsOpen: true, Child: { } child } && TopLevel.GetTopLevel(child) is { } host && !ReferenceEquals(host, this) ? host : null;

    // The details' own window, like the ping graph's; null while they're closed.
    private TopLevel? DetailsHost =>
        GetValue(FlyoutBase.AttachedFlyoutProperty) is Flyout { IsOpen: true } && TopLevel.GetTopLevel(CombatantDetailsFlyoutView) is { } host
            && !ReferenceEquals(host, this) ? host : null;

    // The ping graph lets the mouse through to the game when the meter's body does. And it's on top like the meter: without
    // that, the game covered it whenever it came to the front.
    private void PingPopupOpened(object? sender, EventArgs e)
    {
        ApplyGraphsScale();
        ApplyPopupClickThrough();
        if (PingPopupHost is { } host)
            NativeOverlayWindowStyles.SetTopmostBand(host, DataContext.SettingsFlyout.IsAlwaysOnTop);
    }

    private void FlyoutOpened(object? sender, EventArgs e) => ApplyPopupClickThrough();

    // The ping graph and the details let the mouse through to the game when the meter's body does.
    private void ApplyPopupClickThrough()
    {
        var clickThrough = _clickThrough.State != OverlayWindowInputState.Interactive;
        if (PingPopupHost is { } ping)
            NativeOverlayWindowStyles.SetInputTransparent(ping, clickThrough);
        if (DetailsHost is { } details)
            NativeOverlayWindowStyles.SetInputTransparent(details, clickThrough);
    }

    // The eye: the meter folded to its title and bottom bar, or back.
    private void MeterEyeClicked(object? sender, RoutedEventArgs e) => DataContext.SettingsFlyout.ToggleMinimized(SettingsFlyoutViewModel.MeterKey);

    // The gear: the settings window (a frame's gear opens it at the frame's tab).
    private void SettingsClicked(object? sender, RoutedEventArgs e) => SettingsWindow.Open(DataContext.SettingsFlyout, uiScale: _uiScale);

    // The title bar's free part: a drag moves the meter, a click folds or unfolds it like its eye (but for the click that
    // gives the overlay focus, see WindowDrag.AttachTitleLine).
    private void AttachTitleBar() =>
        WindowDrag.AttachTitleLine(this, TitleBarDragRegion, () => MeterEyeClicked(this, new RoutedEventArgs()), e =>
        {
            BeginMoveDrag(e);
            ScheduleOverlayAutoHeightRefresh();
        });

    private void ScheduleOverlayAutoHeightRefresh()
    {
        if (_autoHeightRefreshQueued || WindowState == WindowState.Minimized)
        {
            return;
        }

        _autoHeightRefreshQueued = true;
        Dispatcher.UIThread.Post(RefreshOverlayAutoHeight, DispatcherPriority.Loaded);
    }

    private void RefreshOverlayAutoHeight()
    {
        _autoHeightRefreshQueued = false;
        if (_isNativeSizeMoveActive || WindowState == WindowState.Minimized || PlatformImpl is null)
        {
            return;
        }

        InvalidateOverlayLayout();

        if (TryMeasureOverlayContentHeight(out var contentHeight)
            && Math.Abs(Bounds.Height - contentHeight) > 0.5d)
        {
            SizeToContent = Avalonia.Controls.SizeToContent.Manual;
            Height = contentHeight;
        }

        SizeToContent = Avalonia.Controls.SizeToContent.Height;
    }

    private bool TryMeasureOverlayContentHeight(out double height)
    {
        height = 0;

        if (Content is not Control content)
        {
            return TryUseFiniteHeight(_overlayRoot?.DesiredSize.Height * _uiScale.Scale, out height);
        }

        var availableWidth = Bounds.Width > 0
            ? Bounds.Width
            : Width;
        if (!double.IsFinite(availableWidth) || availableWidth <= 0)
        {
            availableWidth = double.PositiveInfinity;
        }

        content.Measure(new Size(availableWidth, double.PositiveInfinity));
        if (!TryUseFiniteHeight(content.DesiredSize.Height, out height))
        {
            return TryUseFiniteHeight(content.Bounds.Height, out height);
        }

        return true;
    }

    private bool TryUseFiniteHeight(double? candidate, out double height)
    {
        height = 0;
        if (candidate is not { } value || !double.IsFinite(value) || value <= 0)
        {
            return false;
        }

        if (double.IsFinite(MinHeight) && MinHeight > 0)
        {
            value = Math.Max(MinHeight, value);
        }

        if (double.IsFinite(MaxHeight) && MaxHeight > 0)
        {
            value = Math.Min(MaxHeight, value);
        }

        height = value;
        return true;
    }

    private void InvalidateOverlayLayout()
    {
        InvalidateMeasure();
        InvalidateArrange();

        if (Content is Control content)
        {
            content.InvalidateMeasure();
            content.InvalidateArrange();
        }

        if (_overlayRoot is not null && !ReferenceEquals(Content, _overlayRoot))
        {
            _overlayRoot.InvalidateMeasure();
            _overlayRoot.InvalidateArrange();
        }
    }

    // The grip: drags how wide the meter is (SettingsFlyoutViewModel.MeterWidth) and how tall it may grow
    // (MeterMaxHeight), the meter exactly as wide and as tall as dragged meanwhile, with the rows that fit; each kept
    // once let go, or once the capture is lost. An axis only once the pointer went 4 pixels along it
    // (MeterGeometry.Dragged), and kept only if it went at least a third as far along it as across it
    // (MeterGeometry.Meant): a drag sideways leaves an automatic height automatic, one up or down the width as it
    // was, though the hand drifts. A double-click makes both automatic again. Pointer capture, not BeginResizeDrag,
    // which would end its sizing to its content (see WindowDrag). Each press is handled, so it never moves or folds
    // the meter, and one that only gave the overlay focus starts nothing.
    private void GripPressed(object? sender, PointerPressedEventArgs e)
    {
        e.Handled = true;
        if (sender is not IInputElement grip || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed || FocusPress.Of(this).GaveFocus)
            return;

        if (e.ClickCount == 2)
        {
            DataContext.SettingsFlyout.MeterWidth = 0;
            DataContext.SettingsFlyout.MeterMaxHeight = 0;
            return;
        }

        var (at, size) = (this.PointToScreen(e.GetPosition(this)), SizeInPixels());
        var window = new PixelRect(Position.X, Position.Y, size.Width, size.Height);
        // From the edges the grip drags: the left and top one growing upward (the grip top left), else the right and
        // bottom one.
        _grip = (at, window, DataContext.SettingsFlyout.MeterGrowsUp
            ? new PixelPoint(at.X - window.X, at.Y - window.Y)
            : new PixelPoint(window.Right - at.X, window.Bottom - at.Y));
        _gripTravel = default;
        // The columns as they're laid out now, for the least width (also while no width is set yet).
        MeasureColumns();
        e.Pointer.Capture(grip);
    }

    // On the screen, as the window moves under the pointer while it grows upward: the edges across from the grip stay,
    // the right one as it grows wider to the left.
    private void GripMoved(object? sender, PointerEventArgs e)
    {
        if (_grip is not { } grip || !ReferenceEquals(e.Pointer.Captured, sender))
            return;

        var at = this.PointToScreen(e.GetPosition(this));
        _gripTravel = new PixelPoint(Math.Max(_gripTravel.X, Math.Abs(at.X - grip.Press.X)), Math.Max(_gripTravel.Y, Math.Abs(at.Y - grip.Press.Y)));
        var up = DataContext.SettingsFlyout.MeterGrowsUp;
        if (MeterGeometry.Dragged(_gripWidth, grip.Press.X, at.X))
        {
            var pixels = up ? grip.Window.Right - at.X + grip.Offset.X : at.X + grip.Offset.X - grip.Window.X;
            // At least its title line, or its columns beside the least room for the names
            // (CombatantColumns.LeastWidth); at most what the settings keep (AppSettings.MeterWidth).
            _gripWidth = Math.Max(DataContext.CombatantColumns.LeastWidth, Math.Min(10_000, pixels / Unit));
            ApplyMeterWidth();
        }

        if (MeterGeometry.Dragged(_gripHeight, grip.Press.Y, at.Y))
        {
            var pixels = up ? grip.Window.Bottom - at.Y + grip.Offset.Y : at.Y + grip.Offset.Y - grip.Window.Y;
            // At most the room above it growing upward (its top edge stays on the screen), the screen's working area
            // growing downward; at least Least (kept so where the room is less, though shown no taller than the room:
            // ApplyMeterHeight).
            var most = up ? _room : Screens.ScreenFromWindow(this)?.WorkingArea.Height / Unit ?? double.PositiveInfinity;
            _gripHeight = Math.Max(Least, Math.Min(most, pixels / Unit));
            ApplyMeterHeight();
        }
    }

    private void GripReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (ReferenceEquals(e.Pointer.Captured, sender))
            e.Pointer.Capture(null);
    }

    private void GripCaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        _grip = null;
        // A hand's drift across a drag the other way leaves that axis as it was (MeterGeometry.Meant).
        if (!MeterGeometry.Meant(_gripTravel.X, _gripTravel.Y))
            _gripWidth = null;
        if (!MeterGeometry.Meant(_gripTravel.Y, _gripTravel.X))
            _gripHeight = null;

        if (_gripWidth is { } width)
        {
            _gripWidth = null;
            // Dragged to its least, which the title line's buttons hold at any text size, it's the least with another text too.
            var kept = AppFont.Unfitted(width, CombatantColumnLayoutViewModel.Gaps);
            DataContext.SettingsFlyout.MeterWidth = (int)Math.Round(width > DataContext.CombatantColumns.LeastWidth + 1 ? kept : Math.Min(width, kept));
        }

        if (_gripHeight is { } height)
        {
            _gripHeight = null;
            DataContext.SettingsFlyout.MeterMaxHeight = (int)Math.Round(30 + (height - 30) / RowFit);
        }

        // As set, also where the setting didn't change or the axis was dropped.
        ApplyMeterWidth();
        ApplyMeterHeight();
    }

    // The meter's width, in its own units: as dragged while the grip moves, otherwise as set with it (0: as its columns
    // and its title line make it), never narrower than CombatantColumns.LeastWidth; the window follows OverlayWidth
    // (OnCombatantColumnsPropertyChanged).
    private void ApplyMeterWidth() =>
        DataContext.CombatantColumns.GripWidth = _gripWidth ?? AppFont.Fitted(DataContext.SettingsFlyout.MeterWidth, CombatantColumnLayoutViewModel.Gaps);

    // Another text size or font (Settings → Visuals): the meter's width and height follow it, the bottom bar is measured anew,
    // and the tables that don't show forget the widths they'd hold in the shared size groups.
    private void OnTextSizeChanged()
    {
        ApplyMeterWidth();
        ApplyMeterHeight();
        MeterGeometry.ForgetHiddenWidths(MeterBody);
        _footerAnew = true;
    }

    // How a height set with the grip follows the text size, below the title line (30): as a row (36) with its gap (3) does.
    private static double RowFit => (Math.Ceiling(AppFont.Fitted(36)) + 3) / 39;

    // While a width is set or the grip is pressed: the shown metric columns as wide as laid out, from the first of the
    // meter's tables that shows (heads or rows; the shared size groups make them alike in all), the wider of the players'
    // and the skills' (the solo meter) where both show, so the width never cuts one off (CombatantColumns.LeastWidth). With
    // none showing (folded, no rows and no heads) the last measure stays.
    // ponytail: walks the meter's visuals after each layout pass while a width is set, up to the first table of each kind;
    // keep those grids at hand if it ever shows up in a profile.
    private void MeasureColumns()
    {
        // Half a unit to spare for the layout's rounding, so a meter at its least width never follows it to and fro.
        if (Math.Max(Width("MeterTable"), Width("SkillTable")) is var width and >= 0 && Math.Abs(width - DataContext.CombatantColumns.MetricColumnsWidth) > 0.5)
            DataContext.CombatantColumns.MetricColumnsWidth = width;

        double Width(string table) => MeterGeometry.FirstTable(MeterBody, table)?.ColumnDefinitions.Skip(1).Sum(static column => column.ActualWidth) ?? -1;
    }

    // The meter's height, in its own units: as dragged while the grip moves, otherwise as its content wants up to its
    // maximum, the grip's height; growing upward no more than the room above it either way (its body's row then a star row,
    // cut where even one row of each list doesn't fit, MainHudShell; growing upward a size from Windows' move loop taller
    // than the content leaves the bottom bar at the bottom too). Without either the body's row is as tall as the body, as
    // before: a window taller than its content (Windows' move loop puts the drag's first size back) is see-through below the
    // bottom bar.
    private void ApplyMeterHeight()
    {
        var max = DataContext.SettingsFlyout.MeterMaxHeight is var saved and > 0 ? Math.Ceiling(30 + (saved - 30) * RowFit) : 0;
        MainHudShell.Height = _gripHeight ?? double.NaN;
        MainHudShell.MaxHeight = Math.Min(_gripHeight ?? (max > 0 ? max : double.PositiveInfinity), _room);
        MainHudShell.RowDefinitions[1].Height = double.IsFinite(MainHudShell.MaxHeight) ? GridLength.Star : GridLength.Auto;
    }

    // After every layout pass (a player or a pull coming or going, a section opening, the fold, the scaling or the UI scale),
    // the room above it first: under a maximum (ApplyMeterHeight) every player list shows as many rows as fit
    // (MeterGeometry.FitRows), with automatic height under the room only once Visible rows don't fit
    // (MeterGeometry.FitAutomaticRows); otherwise Visible rows count.
    // ponytail: walks the meter's visuals after each layout pass under a grip height, and growing upward while the meter at
    // Visible rows doesn't fit in the room; keep its lists at hand if that ever shows up in a profile.
    private void FitRows()
    {
        UpdateRoom();
        var settings = DataContext.SettingsFlyout;
        if (!double.IsFinite(MainHudShell.MaxHeight))
            DataContext.FittedRows = null;
        else if (MeterBody.IsVisible)
            DataContext.FittedRows = MeterGeometry.FitRows(MeterBody, TitleLine.DesiredSize.Height + BottomBar.DesiredSize.Height, MainHudShell.MaxHeight,
                _gripHeight is null && settings.MeterMaxHeight <= 0 ? settings.MaxVisibleCombatantRows : null, DataContext.FittedRows);
    }

    // Growing upward the room above the meter: from its bottom edge up to the top of the working area of the screen with its
    // bottom right corner, in its own units, so its title line stays on the screen; at least its title line and bottom bar
    // (all a folded meter shows: right below the screen's top the part between them is cut to nothing). Its edges from the
    // window's rectangle (Windows sends WM_MOVE before WM_SIZE: Bounds can be older); through Windows' move loop the room
    // from before the drag. It never depends on the meter's height (its bottom edge stays as it grows upward), so it can't
    // loop with the layout. Infinite growing downward, and until the meter is in place (OnOpened).
    private void UpdateRoom()
    {
        if (_isNativeSizeMoveActive)
            return;

        var room = double.PositiveInfinity;
        if (_opened && DataContext.SettingsFlyout.MeterGrowsUp && TryGetPlatformHandle() is { } handle && PInvoke.GetWindowRect(new HWND(handle.Handle), out var rect))
        {
            // ponytail: minimized (Windows' spot, -32000) the room it had where it last showed stays; a screen's or the
            // scale's change meanwhile counts once it's back. Work it out from that corner if that ever matters.
            if (rect.left == -32000)
                return;

            if ((Screens.ScreenFromPoint(new PixelPoint(rect.right - 1, rect.bottom - 1)) ?? Screens.ScreenFromWindow(this)) is { } screen)
                room = Math.Max(TitleLine.DesiredSize.Height + BottomBar.DesiredSize.Height, (rect.bottom - screen.WorkingArea.Y) / Unit);
        }

        if (room == _room)
            return;

        _room = room;
        ApplyMeterHeight();
    }

    // The meter's own units in pixels of the screen: its scaling and its UI scale.
    private double Unit => DesktopScaling * _uiScale.GetWindowScale(this);

    // The least a maximum is: the meter's title line, the column headings (the players' or the skills'), a row and the bottom
    // bar.
    private double Least => TitleLine.DesiredSize.Height + ColumnHeads.DesiredSize.Height + SkillHeads.DesiredSize.Height + TableRows.ItemHeight + BottomBar.DesiredSize.Height;

    // The window's size in pixels (it has no frame).
    private System.Drawing.Size SizeInPixels() => new((int)Math.Round(Bounds.Width * DesktopScaling), (int)Math.Round(Bounds.Height * DesktopScaling));

    // The corner MainWindowPosition and the scenes keep for the window's top left one: that one, or its bottom right one
    // while the meter grows upward; and back.
    private System.Drawing.Point Corner(PixelPoint topLeft) =>
        FramePlacement.MoveCorner(new System.Drawing.Point(topLeft.X, topLeft.Y), SizeInPixels(), false, DataContext.SettingsFlyout.MeterGrowsUp);

    private PixelPoint TopLeft(System.Drawing.Point corner)
    {
        var topLeft = FramePlacement.MoveCorner(corner, SizeInPixels(), DataContext.SettingsFlyout.MeterGrowsUp, false);
        return new PixelPoint(topLeft.X, topLeft.Y);
    }

    // A row of the main table, or of a boss fight section (its detail then covers that fight); a party's Sum row opens none.
    private void CombatantRowTapped(object? sender, TappedEventArgs e)
    {
        if (sender is Control { DataContext: CombatantRowViewModel { IsPartySum: false } combatant })
            ShowCombatantDetails(combatant);
    }

    // A skill's row (the solo meter): your details for its table, a boss fight's for that fight.
    private void SkillRowTapped(object? sender, TappedEventArgs e)
    {
        if (sender is Control { DataContext: SkillMeterRowViewModel skill } && DataContext.OwnRowOf(skill) is { } own)
            ShowCombatantDetails(own);
    }

    // A party's Sum row selects nothing: AnimatedItemsViewItem selects what it holds on a left press (OnPointerPressed, a class
    // handler Avalonia skips for a press already handled on its way up), so the row handles its own. The pulls take no
    // selection.
    private void CombatantRowPressed(object? sender, PointerPressedEventArgs e) => IgnoreSumRowPress(sender, e);

    internal static void IgnoreSumRowPress(object? sender, PointerPressedEventArgs e) =>
        e.Handled |= sender is Control { DataContext: CombatantRowViewModel { IsPartySum: true } };

    // A right-click on such a row: its menu (OfferRowMenu), for what the meter shows at the right-click (it can go live or on
    // to the next fight while the menu is open).
    private void CombatantRowContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        if (sender is not Control { DataContext: CombatantRowViewModel row })
            return;

        var target = DataContext.DetailsTargetOf(row);
        OfferRowMenu(sender, e, DataContext.Localization, _ => _detailsPopOuts.Open(target, this));
    }

    // A row's menu at the pointer, one entry for now: Open details in own frame (the user's wish, 7 Dec 2026); none on a
    // party's Sum row, which has no player. The menu shown, for the tests.
    internal static MenuFlyout? OfferRowMenu(object? sender, ContextRequestedEventArgs e, LocalizationService localization, Action<CombatantRowViewModel> openInFrame)
    {
        return sender is Control { DataContext: CombatantRowViewModel { IsPartySum: false } row } anchor
            ? OfferMenu(anchor, e, (localization["Detail_OpenInFrame"], () => openInFrame(row))) : null;
    }

    // A right-click on a boss fight's title bar: its review, or that of all this boss's pulls in the run (the user's wish,
    // 29 Dec 2026), for what the meter shows at the right-click; nothing on a training dummy's.
    private void BossFightContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        if (sender is Control { DataContext: BossFightViewModel fight } anchor && DataContext.ReviewTargetOf(fight, allPulls: false) is { } pull
            && DataContext.ReviewTargetOf(fight, allPulls: true) is { } all)
            OfferReviewMenu(anchor, e, DataContext.Localization, DataContext.PullsOf(all).Count, allPulls => _detailsPopOuts.Open(allPulls ? all : pull, this));
    }

    internal static MenuFlyout OfferReviewMenu(Control anchor, ContextRequestedEventArgs e, LocalizationService localization, int pulls, Action<bool> open) =>
        OfferMenu(anchor, e, (localization["BossReview_Pull"], () => open(false)), (string.Format(localization["BossReview_AllPulls"], pulls), () => open(true)));

    private static MenuFlyout OfferMenu(Control anchor, ContextRequestedEventArgs e, params (string Text, Action Do)[] entries)
    {
        e.Handled = true;
        var menu = new MenuFlyout { FlyoutPresenterClasses = { "EncounterHistoryMenuFlyout" } };
        foreach (var (text, act) in entries)
        {
            var item = new MenuItem { Header = text, Classes = { "FlyoutMenuItem", "FlyoutPanelRow" } };
            item.Click += (_, _) => act();
            menu.Items.Add(item);
        }

        menu.ShowAt(anchor, showAtPointer: true);
        return menu;
    }

    private void ShowCombatantDetails(CombatantRowViewModel combatant)
    {
        DataContext.SelectCombatantRow(combatant);
        if (TryGetCombatantDetailsFlyout(out var flyout, out var flyoutView))
        {
            ConfigureCombatantDetailsFlyout(flyout, flyoutView);
            ApplyDetailOpacity(flyoutView);
            flyout.ShowAt(_overlayRoot ?? this);
        }
    }

    private void FlyoutClosed(object? sender, EventArgs e)
    {
        DataContext.SelectCombatantCommand.Execute(null);
    }

    private void OnEncounterHistoryCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        RebuildEncounterHistoryMenuItems();
    }

    private void RebuildEncounterHistoryMenuItems()
    {
        if (this.FindControl<Button>("EncounterHistoryButton")?.Flyout is not MenuFlyout menu)
        {
            return;
        }

        menu.Items.Clear();
        menu.Items.Add(CreateLiveSceneMenuItem());
        if (DataContext.EncounterHistory.Count == 0)
        {
            var placeholder = new MenuItem
            {
                Header = DataContext.Localization["Empty_History"],
                IsEnabled = false
            };
            placeholder.Classes.Add("FlyoutMenuItem");
            placeholder.Classes.Add("FlyoutPanelRow");
            placeholder.Classes.Add("FlyoutMenuItemPlaceholder");
            menu.Items.Add(placeholder);
        }

        foreach (var item in DataContext.EncounterHistory)
        {
            var header = new Grid
            {
                ColumnDefinitions =
                [
                    new ColumnDefinition(GridLength.Star),
                    new ColumnDefinition(GridLength.Auto),
                    new ColumnDefinition(GridLength.Auto),
                    new ColumnDefinition(GridLength.Auto),
                    new ColumnDefinition(GridLength.Auto),
                    new ColumnDefinition(GridLength.Auto)
                ],
                ColumnSpacing = 6,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Center
            };
            DisplayContextProvider.SetDisplayContext(header, item.DisplayContext);
            var sceneName = new TextBlock
            {
                Text = item.Title,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center
            };
            sceneName.Classes.Add("SettingsRowLabel");
            Grid.SetColumn(sceneName, 0);
            header.Children.Add(sceneName);

            var archivedAt = new TextBlock
            {
                Text = item.ArchivedAtText,
                VerticalAlignment = VerticalAlignment.Center
            };
            archivedAt.Classes.Add("SettingsRowValue");
            Grid.SetColumn(archivedAt, 1);
            header.Children.Add(archivedAt);

            // The tutorial's demo entry can only be played back: the tour removes it again.
            var demo = item.Record.Trigger == EncounterArchiveService.TutorialTrigger;
            var renameButton = CreateInlineButton(item, IconGeometries.Pencil, "History_Rename", EncounterHistoryRenameButtonClicked);
            renameButton.IsVisible = !demo;
            Grid.SetColumn(renameButton, 2);
            header.Children.Add(renameButton);

            var exportButton = CreateInlineButton(item, IconGeometries.Download, "History_Export", EncounterHistoryExportButtonClicked);
            exportButton.IsVisible = !demo;
            Grid.SetColumn(exportButton, 3);
            header.Children.Add(exportButton);

            var playbackButton = CreatePlaybackButton(item);
            Grid.SetColumn(playbackButton, 4);
            header.Children.Add(playbackButton);

            var removeButton = CreateInlineButton(item, IconGeometries.Trash, "History_Remove", EncounterHistoryRemoveButtonClicked);
            removeButton.IsVisible = !demo;
            Grid.SetColumn(removeButton, 5);
            header.Children.Add(removeButton);

            var menuItem = new MenuItem
            {
                Header = header,
                Tag = item
            };
            menuItem.Classes.Add("FlyoutMenuItem");
            menuItem.Classes.Add("FlyoutPanelRow");
            menuItem.Click += EncounterHistoryMenuItemClicked;
            menu.Items.Add(menuItem);
        }

        menu.Items.Add(CreateHistoryFileMenuItem("History_Import", ImportEncounterHistoryClicked));
        if (DataContext.EncounterHistory.Count > 0)
        {
            menu.Items.Add(CreateHistoryFileMenuItem("History_ExportAll", ExportAllEncounterHistoryClicked));
            menu.Items.Add(CreateHistoryFileMenuItem("History_ClearAll", (_, _) => DataContext.ClearEncounterHistory()));
        }
    }

    private MenuItem CreateHistoryFileMenuItem(string headerKey, EventHandler<RoutedEventArgs> click)
    {
        var menuItem = new MenuItem { Header = DataContext.Localization[headerKey] };
        menuItem.Classes.Add("FlyoutMenuItem");
        menuItem.Classes.Add("FlyoutPanelRow");
        menuItem.Click += click;
        return menuItem;
    }

    private MenuItem CreateLiveSceneMenuItem()
    {
        var header = new Grid
        {
            ColumnDefinitions =
            [
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Auto)
            ],
            ColumnSpacing = 6,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center
        };
        DisplayContextProvider.SetDisplayContext(header, DataContext.DisplayContext);

        var sceneName = new TextBlock
        {
            Text = DataContext.Localization["Action_Live"],
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center
        };
        sceneName.Classes.Add("SettingsRowLabel");
        Grid.SetColumn(sceneName, 0);
        header.Children.Add(sceneName);

        var playbackButton = CreatePlaybackButton(LiveSceneMenuItemTag);
        Grid.SetColumn(playbackButton, 1);
        header.Children.Add(playbackButton);

        var menuItem = new MenuItem
        {
            Header = header,
            Tag = LiveSceneMenuItemTag
        };
        menuItem.Classes.Add("FlyoutMenuItem");
        menuItem.Classes.Add("FlyoutPanelRow");
        menuItem.Click += EncounterHistoryMenuItemClicked;
        return menuItem;
    }

    private Button CreatePlaybackButton(object tag)
        => CreateInlineButton(tag, IconGeometries.Play, "Playback_Open", EncounterHistoryPlaybackButtonClicked);

    private Button CreateInlineButton(object tag, Geometry icon, string toolTipKey, EventHandler<RoutedEventArgs> click)
    {
        var glyph = new Avalonia.Controls.Shapes.Path
        {
            Data = icon
        };
        glyph.Classes.Add("Glyph");
        glyph.Classes.Add("GlyphSm");
        var button = new Button
        {
            Tag = tag,
            VerticalAlignment = VerticalAlignment.Center,
            Content = glyph
        };
        ToolTip.SetTip(button, DataContext.Localization[toolTipKey]);
        button.Classes.Add("FlyoutInlineButton");
        button.Click += click;
        return button;
    }

    private void EncounterHistoryMenuItemClicked(object? sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem menuItem)
        {
            return;
        }

        if (ReferenceEquals(menuItem.Tag, LiveSceneMenuItemTag))
        {
            if (DataContext.ReturnToLiveCommand.CanExecute(null))
            {
                DataContext.ReturnToLiveCommand.Execute(null);
            }
            return;
        }

        if (menuItem.Tag is EncounterHistoryItemViewModel item)
        {
            DataContext.SelectedEncounterHistory = item;
        }
    }

    private void EncounterHistoryPlaybackButtonClicked(object? sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (sender is not Button { Tag: var tag })
        {
            return;
        }

        if (ReferenceEquals(tag, LiveSceneMenuItemTag))
        {
            OpenPlayback(DataContext.CreateLivePlaybackContext());
            return;
        }

        if (tag is EncounterHistoryItemViewModel item)
        {
            OpenPlayback(MainViewModel.CreatePlaybackContext(item));
        }
    }

    private void EncounterHistoryRenameButtonClicked(object? sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (sender is not Button { Tag: EncounterHistoryItemViewModel item })
        {
            return;
        }

        EncounterHistoryButton.Flyout?.Hide();
        // Clicking elsewhere keeps the new name like Enter does; only Escape drops it. An empty name restores the scene name.
        CardFlyout.EditText(EncounterHistoryButton, item.Record.Name ?? item.SceneName, 80, name => DataContext.RenameEncounterHistory(item, name));
    }

    private void EncounterHistoryRemoveButtonClicked(object? sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (sender is Button { Tag: EncounterHistoryItemViewModel item })
            DataContext.RemoveEncounterHistory(item);
    }

    private async void EncounterHistoryExportButtonClicked(object? sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (sender is Button { Tag: EncounterHistoryItemViewModel item })
        {
            await ExportEncounterHistoryAsync([item], $"{item.Record.Name ?? item.SceneName} {item.Record.ArchivedAt.ToLocalTime():yyyy-MM-dd HH-mm}");
        }
    }

    private async void ExportAllEncounterHistoryClicked(object? sender, RoutedEventArgs e)
        => await ExportEncounterHistoryAsync([.. DataContext.EncounterHistory.Where(static item => item.Record.Trigger != EncounterArchiveService.TutorialTrigger)],
            $"Aion2Heal {DateTime.Now:yyyy-MM-dd HH-mm}");

    private async Task ExportEncounterHistoryAsync(IReadOnlyList<EncounterHistoryItemViewModel> items, string fileName)
    {
        EncounterHistoryButton.Flyout?.Hide();
        try
        {
            using var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = DataContext.Localization["History_Export"],
                SuggestedFileName = string.Join("_", fileName.Split(Path.GetInvalidFileNameChars())) + SceneArchiveFile.Extension,
                DefaultExtension = SceneArchiveFile.Extension.TrimStart('.'),
                FileTypeChoices = [CreateHistoryFileType(SceneArchiveFile.Extension)],
                ShowOverwritePrompt = true
            });
            if (file is null)
            {
                return;
            }

            var records = items.Select(static item => item.Record).ToArray();
            DataContext.AttachDigitalTwins(records);
            _exportTask = WriteHistoryFileAsync(file, records);
            await _exportTask;
        }
        catch (Exception ex)
        {
            ShowEncounterHistoryMessage(string.Format(DataContext.Localization["History_ExportFailed"], ex.Message));
        }
    }

    // Covers closing the stream too: OnClosing waits for it, so quitting mid-export doesn't leave a cut-off file.
    private static async Task WriteHistoryFileAsync(IStorageFile file, ArchivedEncounterRecord[] records)
    {
        await using var stream = await file.OpenWriteAsync();
        if (stream.CanSeek)
        {
            stream.SetLength(0);
        }

        await Task.Run(() => SceneArchiveFile.WriteAsync(stream, records));
    }

    private async void ImportEncounterHistoryClicked(object? sender, RoutedEventArgs e)
    {
        EncounterHistoryButton.Flyout?.Hide();
        var records = new List<ArchivedEncounterRecord>();
        var failures = new List<string>();
        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = DataContext.Localization["History_Import"],
                AllowMultiple = true,
                FileTypeFilter = [CreateHistoryFileType(SceneArchiveFile.Extension, SceneArchiveFile.LegacyExtension)]
            });
            foreach (var file in files)
            {
                using (file)
                {
                    try
                    {
                        await using var stream = await file.OpenReadAsync();
                        records.AddRange(await Task.Run(() => SceneArchiveFile.ReadAsync(stream)));
                    }
                    catch (SceneArchiveCutOffException ex)
                    {
                        records.AddRange(ex.Records);
                        failures.Add($"{file.Name}: {string.Format(DataContext.Localization["History_ImportCutOff"], ex.Records.Count)}");
                    }
                    catch (Exception ex)
                    {
                        failures.Add($"{file.Name}: {ex.Message}");
                    }
                }
            }
        }
        catch (Exception ex)
        {
            failures.Add(ex.Message);
        }

        DataContext.ImportEncounterHistory(records);
        if (failures.Count > 0)
        {
            ShowEncounterHistoryMessage(string.Join(Environment.NewLine, [DataContext.Localization["History_ImportFailed"], .. failures]));
        }
    }

    // Exports are .aion2heal; imports also take the .aion2flow files from before the rename.
    private FilePickerFileType CreateHistoryFileType(params string[] extensions)
        => new(DataContext.Localization["History_FileType"]) { Patterns = [.. extensions.Select(static extension => "*" + extension)] };

    private void ShowEncounterHistoryMessage(string message)
    {
        CardFlyout.Create(new TextBlock
        {
            Text = message,
            TextWrapping = TextWrapping.Wrap,
            MaxWidth = 320
        }).ShowAt(EncounterHistoryButton);
    }

    private void OpenPlayback(ScenePlaybackOpenContext context)
    {
        if (_playbackWindowController.TryActivate())
        {
            context.Source.Dispose();
            return;
        }

        ScenePlaybackViewModel viewModel;
        try
        {
            viewModel = new ScenePlaybackViewModel(
                context.Source,
                context.DisplayContext,
                DataContext.Localization,
                DataContext.SettingsFlyout);
        }
        catch
        {
            context.Source.Dispose();
            throw;
        }

        var window = new ScenePlaybackWindow(viewModel);
        _playbackWindowController.Show(window, this);
    }

    private void ConfigureCombatantDetailsFlyout(Flyout flyout, CombatantDetailsFlyoutView flyoutView)
    {
        var screen = Screens.ScreenFromWindow(this);
        if (screen is null)
        {
            return;
        }

        var topLeft = this.PointToScreen(new Point(0, 0));
        var bottomRight = this.PointToScreen(new Point(Bounds.Width, Bounds.Height));
        var workArea = screen.WorkingArea;

        var leftSpace = Math.Max(0, topLeft.X - workArea.X);
        var rightSpace = Math.Max(0, workArea.Right - bottomRight.X);
        var topSpace = Math.Max(0, topLeft.Y - workArea.Y);
        var bottomSpace = Math.Max(0, workArea.Bottom - bottomRight.Y);

        var placeRight = rightSpace >= leftSpace;
        var alignTop = bottomSpace >= topSpace;

        flyout.Placement = (placeRight, alignTop) switch
        {
            (true, true) => PlacementMode.RightEdgeAlignedTop,
            (true, false) => PlacementMode.RightEdgeAlignedBottom,
            (false, true) => PlacementMode.LeftEdgeAlignedTop,
            _ => PlacementMode.LeftEdgeAlignedBottom
        };

        var renderScale = (RenderScaling <= 0 ? 1d : RenderScaling) * _uiScale.Scale;
        var availableWidth = Math.Max(0d, (placeRight ? rightSpace : leftSpace) / renderScale - 16d);
        var availableHeight = Math.Max(
            0d,
            (alignTop ? workArea.Bottom - topLeft.Y : bottomRight.Y - workArea.Y) / renderScale - 16d);

        flyoutView.ConfigureViewport(availableWidth, availableHeight);
    }

    private bool TryGetCombatantDetailsFlyout(out Flyout flyout, out CombatantDetailsFlyoutView flyoutView)
    {
        if (GetValue(FlyoutBase.AttachedFlyoutProperty) is Flyout { Content: CombatantDetailsFlyoutView content } attachedFlyout)
        {
            flyout = attachedFlyout;
            flyoutView = content;
            return true;
        }

        flyout = null!;
        flyoutView = null!;
        return false;
    }
}
