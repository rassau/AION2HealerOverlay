using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Threading;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Overlay;
using Cloris.Aion2Flow.ViewModels;
using CommunityToolkit.Mvvm.DependencyInjection;

namespace Cloris.Aion2Flow.Views;

// For windows that otherwise take every click (the twin library, the playback, and the frames that come up by themselves: Ludra's
// Trial, Next mechanic, World bosses, Battle royale, Leader board): while the game has focus they let the mouse through
// (FrameClickThrough), the first two as their settings say, like the overlay's frames, those frames always; this tells them
// whether the overlay has focus. The window has the "interactive" class while the overlay has focus, for the twin library's
// gear and hand and what those frames show only then.
internal static class FocusClickThrough
{
    public static void Attach(Window window, string frame)
    {
        SettingsFlyoutViewModel? settings;
        ProcessForegroundWatcher? watcher;
        try
        {
            settings = Ioc.Default.GetService<SettingsFlyoutViewModel>();
            watcher = Ioc.Default.GetService<ProcessForegroundWatcher>();
        }
        catch (InvalidOperationException)
        {
            return; // no services (tests)
        }

        if (settings is null || watcher is null)
            return;

        // The others' came with their chrome (FrameChrome.Attach); the playback has none, so all of it lets the mouse through.
        var clickThrough = FrameClickThrough.Of(window) ?? FrameClickThrough.Attach(window, settings, frame);

        void Apply()
        {
            if (window.PlatformImpl is null)
                return;

            var appFocused = NativeOverlayWindowStyles.IsCurrentProcessForeground() || window.IsActive;
            window.Classes.Set("interactive", appFocused);
            clickThrough.SetAppFocused(appFocused);
        }

        // Focus has only settled once the event is through.
        void FocusChanged(object? sender, EventArgs e)
        {
            Apply();
            Dispatcher.UIThread.Post(Apply);
        }

        void ForegroundChanged() => Dispatcher.UIThread.Post(Apply);

        window.Activated += FocusChanged;
        window.Deactivated += FocusChanged;
        watcher.ForegroundChanged += ForegroundChanged;
        window.Closed += (_, _) =>
        {
            window.Activated -= FocusChanged;
            window.Deactivated -= FocusChanged;
            watcher.ForegroundChanged -= ForegroundChanged;
        };
        Apply();
    }

    // For the frames that show nothing until there's something to show (Ludra's Trial, Next mechanic, World bosses, Battle royale,
    // Leader board): open while the frame's switch is on and its feature isn't switched off, for as long as owner (the meter) is
    // open.
    public static void Follow(Window owner, SettingsFlyoutViewModel settings, string frame, Func<Window> open)
    {
        Window? window = null;

        void Update()
        {
            if (!settings.IsFrameOn(frame))
                window?.Close();
            else if (window is null)
            {
                window = open();
                window.Closed += (_, _) => window = null;
                window.Show(owner);
            }
        }

        void OnSettingsChanged(object? sender, PropertyChangedEventArgs e)
        {
            // Any feature's switch: the leader board goes with the battle royale's.
            if (e.PropertyName == frame + "Enabled" || e.PropertyName?.EndsWith("FeatureEnabled", StringComparison.Ordinal) == true)
                Update();
        }

        settings.PropertyChanged += OnSettingsChanged;
        owner.Closed += (_, _) => settings.PropertyChanged -= OnSettingsChanged;
        Update();
    }
}
