using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Threading;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Overlay;
using Cloris.Aion2Flow.ViewModels;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Cloris.Aion2Flow.Views;

// The centre line (build 146, the user's wish of 21 Dec 2026, likely to go again in a later version): a thin gold line from
// the top to the bottom of the game's screen through its middle, on top of the game like the frames; the mouse always goes
// through it, it never takes the focus and isn't in the taskbar or Alt+Tab. The meter's title line shows or hides it
// (CenterLineShown, off at first). To take it out again: this file; in MainWindow its button and its words in the comment
// above the buttons (axaml), NavCenterLineClicked and the Follow call in OnOpened; CenterLineShown in AppSettings,
// SettingsService's copy and SettingsFlyoutViewModel; the separator-vertical icon (IconGeometries); CenterLine_NavTip and
// the centre line in Tutorial_Frames_Text (all four Strings files); its words in README.md; CenterLineTests (Services) and
// CenterLineWindowTests (App).
internal sealed class CenterLineWindow : Window
{
    private const uint WmWindowPosChanging = 0x0046;

    private CenterLineWindow(IBrush brush)
    {
        WindowDecorations = WindowDecorations.None;
        TransparencyLevelHint = [WindowTransparencyLevel.Transparent];
        Background = brush;
        CanResize = false;
        CanMinimize = false;
        CanMaximize = false;
        ShowActivated = false;
        ShowInTaskbar = false;
        // DefWindowProc keeps a window like this one at least 32 px wide (at 100 %) whenever it's sized (in
        // WM_WINDOWPOSCHANGING, whatever WM_GETMINMAXINFO says), so the line skips it and gets the size it's given. Avalonia
        // acts on that message only for a maximized window.
        Win32Properties.AddWndProcHookCallback(this, static (nint _, uint msg, nint _, nint _, ref bool handled) =>
        {
            if (msg == WmWindowPosChanging)
                handled = true;
            return 0;
        });
    }

    // Shows the line while CenterLineShown is on, for as long as owner (the meter) is open: placed as it shows, and again
    // whenever the game comes to the front (another program in front leaves it where it is).
    public static void Follow(Window owner, SettingsFlyoutViewModel settings, ProcessForegroundWatcher watcher)
    {
        CenterLineWindow? line = null;

        void Update()
        {
            if (!settings.CenterLineShown)
            {
                line?.Close();
                line = null;
            }
            else if (line is null && ScreenNow() is { } screen)
            {
                var rect = LineRect(screen.Bounds, screen.Scaling);
                // Avalonia shows it there (exactly once the window has that screen's scaling); Place makes sure.
                var shown = line = new CenterLineWindow(owner.TryFindResource("OverlayBrush.MainHudGold", out var gold) && gold is IBrush brush ? brush : Brushes.Gold)
                {
                    Position = rect.Position,
                    Width = rect.Width / screen.Scaling,
                    Height = rect.Height / screen.Scaling,
                };
                shown.Show(owner);
                TopmostFollower.Attach(shown, settings);
                Place(shown, rect);
                if (!NativeOverlayWindowStyles.SetInputTransparent(shown, true))
                    Dispatcher.UIThread.Post(() => NativeOverlayWindowStyles.SetInputTransparent(shown, true), DispatcherPriority.Loaded);
            }
        }

        // The game came to the front: onto its screen (posted, as the frames' controllers do).
        void OnForegroundChanged() => Dispatcher.UIThread.Post(() =>
        {
            if (line is { } shown && watcher.IsTargetProcessForeground() && ScreenNow() is { } screen)
                Place(shown, LineRect(screen.Bounds, screen.Scaling));
        });

        // The screen holding the middle of the game's window while it's in front, else the meter's.
        Screen? ScreenNow()
        {
            var screens = owner.Screens;
            return watcher.IsTargetProcessForeground() && PInvoke.GetWindowRect(PInvoke.GetForegroundWindow(), out var game)
                && screens.ScreenFromPoint(new PixelPoint(game.left + (game.right - game.left) / 2, game.top + (game.bottom - game.top) / 2)) is { } screen
                ? screen
                : screens.ScreenFromWindow(owner) ?? screens.Primary;
        }

        void OnSettingsChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(SettingsFlyoutViewModel.CenterLineShown))
                Update();
        }

        settings.PropertyChanged += OnSettingsChanged;
        watcher.ForegroundChanged += OnForegroundChanged;
        // The meter closed: the line, its owned window, went with it.
        owner.Closed += (_, _) =>
        {
            settings.PropertyChanged -= OnSettingsChanged;
            watcher.ForegroundChanged -= OnForegroundChanged;
            line = null;
        };
        Update();
    }

    // The line on a screen, in pixels: 2 wide at 100 % (3 at 150 %, 4 at 200 %), through its middle from top to bottom (the
    // taskbar's part too: the game covers it in borderless full screen).
    internal static PixelRect LineRect(PixelRect screenBounds, double scaling)
    {
        var width = Math.Max(1, (int)Math.Round(2 * scaling));
        return new PixelRect(screenBounds.X + (screenBounds.Width - width) / 2, screenBounds.Y, width, screenBounds.Height);
    }

    // In pixels, natively: Avalonia's size goes by the scaling of the screen the window is on, not of the one it goes to.
    // Onto a screen with another scaling Windows sizes it anew on the way (WM_DPICHANGED), so once more there.
    private static void Place(Window line, PixelRect rect)
    {
        if (line.TryGetPlatformHandle() is not { } handle)
            return;

        var scaling = line.DesktopScaling;
        Move();
        if (line.DesktopScaling != scaling)
            Move();

        void Move() => PInvoke.SetWindowPos(new HWND(handle.Handle), HWND.Null, rect.X, rect.Y, rect.Width, rect.Height,
            SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE | SET_WINDOW_POS_FLAGS.SWP_NOZORDER | SET_WINDOW_POS_FLAGS.SWP_NOOWNERZORDER);
    }
}
