using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;

namespace Cloris.Aion2Flow.Views;

// The grip in the bottom right corner of a frame that's as large as its content (build 160, the user's wish, 30 Dec 2026): it
// sets the frame's size in percent, the same as its slider in the settings (50 to 200), so that the corner goes with the mouse
// as far as the frame's shape lets it. Saved once let go, like the slider.
internal static class FrameGrip
{
    public static void Attach(Window window, Control grip, Func<int> percent, Action<int> set, Action save)
    {
        var (from, size, before) = (default(Point), default(Size), 0);
        grip.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(window).Properties.IsLeftButtonPressed)
                return;

            (from, size, before) = (e.GetPosition(window), window.Bounds.Size, percent());
            e.Pointer.Capture(grip);
            e.Handled = true;
        };
        grip.PointerMoved += (_, e) =>
        {
            if (!ReferenceEquals(e.Pointer.Captured, grip))
                return;

            // Where the mouse is along the frame's diagonal.
            var by = e.GetPosition(window) - from;
            var share = (by.X * size.Width + by.Y * size.Height) / (size.Width * size.Width + size.Height * size.Height);
            // A drag of the frame may have stopped it from going by its content (WindowDrag).
            WindowDrag.SizeToContentAgain(window, SizeToContent.WidthAndHeight);
            set((int)Math.Clamp(Math.Round(before * (1 + share)), 50, 200));
        };
        grip.PointerReleased += (_, e) =>
        {
            if (!ReferenceEquals(e.Pointer.Captured, grip))
                return;

            e.Pointer.Capture(null);
            save();
        };
    }
}
