using Avalonia.Controls;
using Avalonia.Threading;
using Cloris.Aion2Flow.Capture;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Overlay;
using Cloris.Aion2Flow.ViewModels;

namespace Cloris.Aion2Flow.Views;

// Shows the PvP death recap frame while it's turned on (settings, the meter's navigation); on top and click-through like the
// group frame. The recap is the live scene's (DeathRecapTracker), so a frame turned on after a death still shows it.
internal sealed class PvpRecapWindowController
{
    private readonly WinDivertCaptureService _captureService;
    private readonly LocalizationService _localization;
    private readonly SettingsFlyoutViewModel _settings;
    private readonly GameResourceService _resources;
    private readonly PlayerNameDisplayService _names;
    private PvpRecapWindow? _window;
    private Window? _owner;

    public PvpRecapWindowController(WinDivertCaptureService captureService, LocalizationService localization, SettingsFlyoutViewModel settings,
        GameResourceService resources, PlayerNameDisplayService names, ProcessForegroundWatcher foregroundWatcher)
    {
        _captureService = captureService;
        _localization = localization;
        _settings = settings;
        _resources = resources;
        _names = names;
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

        if (!_settings.PvpRecapEnabled || !_settings.PvpRecapFeatureEnabled)
        {
            CloseWindow();
            return;
        }

        if (_window is { IsVisible: true })
            return;

        var window = new PvpRecapWindow { DataContext = new PvpRecapViewModel(_captureService, _localization, _settings, _resources, _names) };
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
        if (sender is PvpRecapWindow window)
            Untrack(window);
    }

    private void Untrack(PvpRecapWindow window)
    {
        window.Closed -= WindowClosed;
        window.Activated -= WindowFocusChanged;
        window.Deactivated -= WindowFocusChanged;
        if (ReferenceEquals(_window, window))
            _window = null;
    }

    private void OnSettingsPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(SettingsFlyoutViewModel.PvpRecapEnabled) or nameof(SettingsFlyoutViewModel.PvpRecapFeatureEnabled))
        {
            if (_settings.PvpRecapEnabled && _settings.PvpRecapFeatureEnabled && _owner is { } owner)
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
