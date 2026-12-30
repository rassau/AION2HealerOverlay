using Avalonia;
using Avalonia.Controls;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Overlay;
using Cloris.Aion2Flow.ViewModels;

namespace Cloris.Aion2Flow.Views;

// The details frames (Open details in own frame; MainViewModel.OpenDetailsPopOut) and the bosses' reviews
// (MainViewModel.OpenBossReview; the attacks' names are read once the first one opens): each opens beside the meter, owned by it,
// on top and taking the mouse as the meter does. They hide and show with the meter: Windows alone hides it
// (NativeOverlayWindowStyles.SetShown), and that leaves the windows it owns shown. Made by MainWindow; nothing is saved.
internal sealed class DetailsPopOutWindowController(MainViewModel main, UiScaleService uiScale, Func<BossMechanics> mechanics)
{
    private readonly List<DetailsPopOutWindow> _windows = [];
    // Frames opened since none was open, so a new one never lands on one still open.
    private int _opened;

    internal IReadOnlyList<DetailsPopOutWindow> Windows => _windows;

    // A row's frame, for what the meter showed at its right-click (MainViewModel.DetailsTargetOf): the one open for that
    // entry, fight and player brought to the front, else a new one.
    public DetailsPopOutWindow Open(DetailsTarget target, Window meter)
    {
        var details = main.OpenDetailsPopOut(target);
        return ToFront(open => open.Details == details)
            ?? Show(new DetailsPopOutWindow(details, main.SettingsFlyout, uiScale), meter, () => main.CloseDetailsPopOut(details));
    }

    // A boss's review, for the title bar right-clicked (MainViewModel.ReviewTargetOf): the one open for it, else a new one.
    public DetailsPopOutWindow Open(BossReviewTarget target, Window meter)
    {
        var review = main.OpenBossReview(target, mechanics());
        return ToFront(open => open.Review == review)
            ?? Show(new DetailsPopOutWindow(review, main.SettingsFlyout, uiScale), meter, () => main.CloseBossReview(review));
    }

    private DetailsPopOutWindow? ToFront(Predicate<DetailsPopOutWindow> isIt)
    {
        var window = _windows.Find(isIt);
        window?.Activate();
        return window;
    }

    private DetailsPopOutWindow Show(DetailsPopOutWindow window, Window meter, Action closed)
    {
        if (_windows.Count == 0)
            _opened = 0;
        Place(window, meter, _opened++);
        _windows.Add(window);
        window.Closed += (_, _) =>
        {
            _windows.Remove(window);
            closed();
        };
        window.Show(meter);
        Synchronize(window, NativeOverlayWindowStyles.IsCurrentProcessForeground() || meter.IsActive, main.SettingsFlyout.IsAlwaysOnTop);
        return window;
    }

    // On top as the meter, and whether the overlay has focus.
    public void Synchronize(bool appFocused, bool topmost)
    {
        foreach (var window in _windows)
            Synchronize(window, appFocused, topmost);
    }

    // With the meter (MeterShown): hidden by Windows alone like it, then built anew as they show again.
    public void SetShown(bool shown)
    {
        foreach (var window in _windows)
        {
            // What it holds keeps up only while it shows.
            window.Details?.Shown = shown;
            window.Review?.Shown = shown;
            NativeOverlayWindowStyles.SetShown(window, shown);
        }

        if (shown)
            main.RefreshDetailsPopOuts(force: true);
    }

    public void CloseAll()
    {
        foreach (var window in _windows.ToArray())
            window.Close();
    }

    private static void Synchronize(DetailsPopOutWindow window, bool appFocused, bool topmost)
    {
        NativeOverlayWindowStyles.SetTopmostBand(window, topmost);
        window.SetAppFocusPresentation(appFocused);
    }

    // Beside the meter on the side with more room, its top edge level with the meter's, each frame opened while others are
    // open 24 px further out and down than the last; on the meter's screen, and at most 92 % of it (in the UI scale, which
    // grows the frame as it opens), in whole pixels: a window opens with fractions cut off, and later rounds them up.
    private void Place(DetailsPopOutWindow window, Window meter, int index)
    {
        if (meter.Screens.ScreenFromWindow(meter) is not { WorkingArea: var area })
            return;

        var unit = meter.DesktopScaling * uiScale.Scale;
        (window.Width, window.Height) = (Math.Min(window.Width, Math.Floor(area.Width * 0.92) / unit), Math.Min(window.Height, Math.Floor(area.Height * 0.92) / unit));
        var (width, height) = ((int)Math.Round(window.Width * unit), (int)Math.Round(window.Height * unit));
        var (left, top, right) = (meter.Position.X, meter.Position.Y, meter.Position.X + (int)Math.Round(meter.Bounds.Width * meter.DesktopScaling));
        var step = (int)Math.Round(24 * meter.DesktopScaling) * index;
        var isLeft = area.Right - right < left - area.X;
        window.Put((isLeft, isLeft ? left - step : right + step, top + step), area, width, height);
    }
}
