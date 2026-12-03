using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Cloris.Aion2Flow.Services.Logging;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Cloris.Aion2Flow.Services.Overlay;

// What the screen shows in an area, as Windows' compositor (DWM) put it together: a GDI read of the desktop, the same as
// a screenshot, once per click of the map frame's Fit to minimap (MapWindow). Nothing in the game is opened, hooked or sent
// a message; the pixels stay in memory and are never saved or logged. A window of ours can be left out of it (LeaveOut)
// while it stays on the monitor.
// ponytail: one GDI read per click; Desktop Duplication or Windows.Graphics.Capture only if it ever runs every frame.
internal static unsafe class ScreenPixels
{
    // The window left out of every screen capture (ours, a screenshot, a recorder) while it still shows on the monitor, or
    // back in. False when Windows refused (logged) or is older than Windows 10 2004, which would grab it black instead: the
    // caller hides it for the read then.
    public static bool LeaveOut(TopLevel window, bool leaveOut)
    {
        var handle = window.TryGetPlatformHandle()?.Handle ?? 0;
        if (handle == 0 || !OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041))
            return false;

        // CsWin32's wrapper clears the last error before the call and keeps it after.
        if (PInvoke.SetWindowDisplayAffinity(new HWND(handle), leaveOut ? WINDOW_DISPLAY_AFFINITY.WDA_EXCLUDEFROMCAPTURE : WINDOW_DISPLAY_AFFINITY.WDA_NONE))
            return true;

        AppLog.Write(AppLogLevel.Warning, $"Failed to set the map frame's display affinity ({(leaveOut ? "left out" : "back in")}): Win32 error {Marshal.GetLastPInvokeError()}");
        return false;
    }

    // The area (screen pixels, any monitor) as the compositor shows it next: BGRA rows top-down, the alpha bytes undefined
    // (GDI leaves them 0). Null when Windows refused (logged).
    public static byte[]? Read(PixelRect area)
    {
        if (area.Width <= 0 || area.Height <= 0)
            return null;

        // One composition later a window just left out (or hidden) is out of the picture.
        _ = PInvoke.DwmFlush();
        var screen = PInvoke.GetDC(HWND.Null);
        var memory = PInvoke.CreateCompatibleDC(screen);
        var info = new BITMAPINFO();
        info.bmiHeader.biSize = (uint)sizeof(BITMAPINFOHEADER);
        info.bmiHeader.biWidth = area.Width;
        info.bmiHeader.biHeight = -area.Height; // top-down rows
        info.bmiHeader.biPlanes = 1;
        info.bmiHeader.biBitCount = 32;
        void* bits;
        var bitmap = PInvoke.CreateDIBSection(memory, &info, DIB_USAGE.DIB_RGB_COLORS, &bits, HANDLE.Null, 0);
        var old = PInvoke.SelectObject(memory, (HGDIOBJ)bitmap.Value);
        try
        {
            // GdiFlush: GDI may batch its drawing; the DIB's bits are only to be read once it's done (CreateDIBSection).
            if (!screen.IsNull && !bitmap.IsNull && PInvoke.BitBlt(memory, 0, 0, area.Width, area.Height, screen, area.X, area.Y, ROP_CODE.SRCCOPY) && PInvoke.GdiFlush())
                return new ReadOnlySpan<byte>(bits, area.Width * area.Height * 4).ToArray();

            AppLog.Write(AppLogLevel.Warning, $"Failed to read the screen under the map frame ({area.Width} x {area.Height} px): Win32 error {Marshal.GetLastPInvokeError()}");
            return null;
        }
        finally
        {
            PInvoke.SelectObject(memory, old);
            PInvoke.DeleteObject((HGDIOBJ)bitmap.Value);
            PInvoke.DeleteDC(memory);
            _ = PInvoke.ReleaseDC(HWND.Null, screen);
        }
    }
}
