using Avalonia.Controls;
using Avalonia.Threading;
using Cloris.Aion2Flow.Capture;
using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Overlay;
using Cloris.Aion2Flow.ViewModels;

namespace Cloris.Aion2Flow.Views;

// Shows the map frame while it's turned on (settings, the meter's navigation); on top and click-through like the group
// frame. What it shows the capture keeps (NpcSight, PetProgress, HiddenCubes), so it's there however long the frame was
// closed. Its view model is made only as it opens, so nothing of the map runs while it's closed (the user's wish, 3 Dec
// 2026), and the capture keeps the players' speeds only while it or Players in sight is open (PlayerPositions.ShowsSight).
internal sealed class MapWindowController
{
    private readonly WinDivertCaptureService _captureService;
    private readonly SettingsFlyoutViewModel _settings;
    // For the names shown while the cursor is on a player's icon (MapViewModel.NameOf).
    private readonly PlayerNameDisplayService _names;
    private readonly GameResourceService _resources;
    private MapWindow? _window;
    private Window? _owner;

    public MapWindowController(WinDivertCaptureService captureService, SettingsFlyoutViewModel settings, ProcessForegroundWatcher foregroundWatcher,
        PlayerNameDisplayService names, GameResourceService resources)
    {
        _captureService = captureService;
        _settings = settings;
        _names = names;
        _resources = resources;
        _settings.PropertyChanged += OnSettingsPropertyChanged;
        foregroundWatcher.ForegroundChanged += () => Dispatcher.UIThread.Post(SynchronizeWindowState);
    }

    public void ShowOrActivate(Window owner)
    {
        if (!ReferenceEquals(_owner, owner))
        {
            DetachOwner();
            _owner = owner;
            owner.Activated += WindowFocusChanged;
            owner.Deactivated += WindowFocusChanged;
        }

        if (!_settings.MapEnabled || !_settings.MapFeatureEnabled)
        {
            CloseWindow();
            return;
        }

        if (_window is { IsVisible: true })
            return;

        var window = new MapWindow { DataContext = new MapViewModel(_captureService, _settings, _names, _resources) };
        _window = window;
        window.Closed += WindowClosed;
        window.Activated += WindowFocusChanged;
        window.Deactivated += WindowFocusChanged;
        window.Show(owner);
        PlayerPositions.ShowsSight(this, true);
        SynchronizeWindowState();
    }

    public void Close()
    {
        CloseWindow();
        DetachOwner();
    }

    private void CloseWindow()
    {
        if (_window is not { } window)
            return;

        Untrack(window);
        if (window.IsVisible)
            window.Close();
    }

    private void DetachOwner()
    {
        if (_owner is { } owner)
        {
            owner.Activated -= WindowFocusChanged;
            owner.Deactivated -= WindowFocusChanged;
        }

        _owner = null;
    }

    private void WindowClosed(object? sender, EventArgs e)
    {
        if (sender is MapWindow window)
            Untrack(window);
    }

    private void Untrack(MapWindow window)
    {
        window.Closed -= WindowClosed;
        window.Activated -= WindowFocusChanged;
        window.Deactivated -= WindowFocusChanged;
        if (ReferenceEquals(_window, window))
        {
            _window = null;
            PlayerPositions.ShowsSight(this, false);
        }
    }

    private void OnSettingsPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(SettingsFlyoutViewModel.MapEnabled) or nameof(SettingsFlyoutViewModel.MapFeatureEnabled))
        {
            if (_settings.MapEnabled && _settings.MapFeatureEnabled && _owner is { } owner)
                ShowOrActivate(owner);
            else
                CloseWindow();
        }
        else if (e.PropertyName == nameof(SettingsFlyoutViewModel.IsAlwaysOnTop))
        {
            SynchronizeWindowState();
        }
    }

    // Focus has only settled once the event is through.
    private void WindowFocusChanged(object? sender, EventArgs e)
    {
        SynchronizeWindowState();
        Dispatcher.UIThread.Post(SynchronizeWindowState);
    }

    // On top, and whether the overlay has focus; the frame follows its settings for the mouse itself (FrameClickThrough).
    private void SynchronizeWindowState()
    {
        if (_window is not { } window)
            return;

        NativeOverlayWindowStyles.SetTopmostBand(window, _settings.IsAlwaysOnTop);
        window.SetAppFocusPresentation(NativeOverlayWindowStyles.IsCurrentProcessForeground() || _owner?.IsActive == true || window.IsActive);
    }
}
