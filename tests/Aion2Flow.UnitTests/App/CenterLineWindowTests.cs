using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Hotkeys;
using Cloris.Aion2Flow.Services.Overlay;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.ViewModels;
using Cloris.Aion2Flow.Views;

namespace Cloris.Aion2Flow.Tests.App;

// The centre line's window (build 146, CenterLineWindow) under a stand-in meter on the primary screen, with no game in front
// (the game in front on another screen would take the line there). CenterLineTests has its place on a screen and its setting.
[Collection(AvaloniaTestCollection.Name)]
public sealed partial class CenterLineWindowTests
{
    private const uint GwOwner = 4;
    private const int GwlExStyle = -20, WsExAppWindow = 0x00040000;

    // Turned on, it shows exactly on LineRect of the meter's screen (2 px wide at 100 %: nothing widens it), lets the mouse
    // through, isn't active, is the meter's own window without a taskbar button and goes by the Topmost mode like the frames;
    // turned off, it closes.
    [Fact]
    public void Shows_Through_The_Middle_Of_The_Meters_Screen_Until_Turned_Off()
    {
        AvaloniaTestHost.Run(() =>
        {
            var (localization, _) = ViewTestServices.Get();
            var folder = Path.Combine(Path.GetTempPath(), $"aion2flow-centre-line-{Guid.NewGuid():N}");
            var settingsService = new SettingsService(Path.Combine(folder, "settings.json"));
            using var uiScale = new UiScaleService(settingsService);
            using var names = new PlayerNameDisplayService(settingsService, localization);
            using var watcher = new ProcessForegroundWatcher();
            var settings = new SettingsFlyoutViewModel(localization, new LanguageService(), settingsService, names, uiScale, new AppUpdateService(), watcher,
                new GlobalHotkeyService());
            var meter = new Window
            {
                Width = 100,
                Height = 80,
                WindowDecorations = WindowDecorations.None,
                CanResize = false,
                ShowActivated = false,
                ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.Manual,
            };
            var area = meter.Screens.Primary!.WorkingArea;
            meter.Position = new PixelPoint(area.X + 10, area.Y + 10);
            try
            {
                meter.Show();
                Dispatcher.UIThread.RunJobs();
                CenterLineWindow.Follow(meter, settings, watcher);
                Assert.Empty(meter.OwnedWindows);

                settings.CenterLineShown = true;
                Dispatcher.UIThread.RunJobs();
                var line = Assert.IsType<CenterLineWindow>(Assert.Single(meter.OwnedWindows));
                var screen = meter.Screens.ScreenFromWindow(meter)!;
                Assert.Equal(CenterLineWindow.LineRect(screen.Bounds, screen.Scaling), Rect(line));
                Assert.True(NativeOverlayWindowStyles.TryGetInputTransparentStyles(line, out var isLayered, out var isTransparent));
                Assert.Equal((true, true, false), (isLayered, isTransparent, line.IsActive));
                var handle = line.TryGetPlatformHandle()!.Handle;
                Assert.Equal(meter.TryGetPlatformHandle()!.Handle, GetWindow(handle, GwOwner));
                Assert.Equal(0, GetWindowLong(handle, GwlExStyle) & WsExAppWindow);

                settings.TopmostMode = TopmostMode.Always;
                Assert.True(NativeOverlayWindowStyles.TryGetTopmostBand(line, out var isTopmost) && isTopmost);

                settings.CenterLineShown = false;
                Dispatcher.UIThread.RunJobs();
                Assert.Empty(meter.OwnedWindows);
                Assert.False(line.IsVisible);
            }
            finally
            {
                meter.Close();
                Dispatcher.UIThread.RunJobs();
                if (Directory.Exists(folder))
                    Directory.Delete(folder, recursive: true);
            }
        });
    }

    // Where a window is and how big, in pixels, as Windows has it.
    private static PixelRect Rect(Window window)
    {
        Assert.True(GetWindowRect(window.TryGetPlatformHandle()!.Handle, out var rect));
        return new PixelRect(rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowRect
    {
        public int Left, Top, Right, Bottom;
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetWindowRect(nint hwnd, out WindowRect rect);

    [LibraryImport("user32.dll")]
    private static partial nint GetWindow(nint hwnd, uint command);

    [LibraryImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static partial int GetWindowLong(nint hwnd, int index);
}
