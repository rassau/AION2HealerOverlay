using Avalonia.Controls;
using Avalonia.Threading;
using Cloris.Aion2Flow.Capture;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Overlay;
using Cloris.Aion2Flow.ViewModels;

namespace Cloris.Aion2Flow.Views;

// Shows the player recap frame while it's turned on (the meter's navigation, a scene); on top and click-through like the
// group frame. Each window reads the history and the live scene's registry anew (PlayerRecapViewModel), so it's current
// however long it was closed.
internal sealed class PlayerRecapWindowController
{
    private readonly WinDivertCaptureService _captureService;
    private readonly SettingsFlyoutViewModel _settings;
    private readonly PlayerHistoryStore _store;
    private readonly GameResourceService _resources;
    private PlayerRecapWindow? _window;
    private Window? _owner;

    public PlayerRecapWindowController(WinDivertCaptureService captureService, SettingsFlyoutViewModel settings, PlayerHistoryStore store, GameResourceService resources,
        ProcessForegroundWatcher foregroundWatcher)
    {
        _captureService = captureService;
        _settings = settings;
        _store = store;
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

        if (!_settings.PlayerRecapEnabled || !_settings.PlayerHistoryFeatureEnabled)
        {
            CloseWindow();
            return;
        }

        if (_window is { IsVisible: true })
            return;

        var window = new PlayerRecapWindow
        {
            DataContext = new PlayerRecapViewModel(_store, _settings.Localization, _resources.ResolveServerName,
                () => _captureService.IsDriverActive ? _captureService.Scene.Owner.MetadataRegistry : null,
                shows: () => (_settings.PlayerRecapShowsForceMembers, _settings.PlayerRecapShowsJoinRequests))
        };
        _window = window;
        window.Closed += WindowClosed;
        window.Activated += WindowFocusChanged;
        window.Deactivated += WindowFocusChanged;
        window.Show(owner);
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
        if (sender is PlayerRecapWindow window)
            Untrack(window);
    }

    private void Untrack(PlayerRecapWindow window)
    {
        window.Closed -= WindowClosed;
        window.Activated -= WindowFocusChanged;
        window.Deactivated -= WindowFocusChanged;
        if (ReferenceEquals(_window, window))
            _window = null;
    }

    private void OnSettingsPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(SettingsFlyoutViewModel.PlayerRecapEnabled) or nameof(SettingsFlyoutViewModel.PlayerHistoryFeatureEnabled))
        {
            if (_settings.PlayerRecapEnabled && _settings.PlayerHistoryFeatureEnabled && _owner is { } owner)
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
