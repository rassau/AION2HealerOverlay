using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Cloris.Aion2Flow.Controls;

namespace Cloris.Aion2Flow.Views;

// The DPS meter under its grip or the room above it (MainWindow): which way the grip drags, the rows that fit in how
// tall it may grow, and the bottom right corner it keeps while it grows upward.
internal static class MeterGeometry
{
    private const uint SwpNoSize = 0x0001, SwpNoMove = 0x0002;

    // An axis of the grip's drag, the meter's width or its height: dragged once the pointer is 4 pixels or more
    // along it from where the grip was pressed (fewer are still a click, the first of a double-click), and from then
    // on wherever it goes. dragged: what that axis has dragged so far (null: nothing yet); pressed, now: the pointer's
    // place along it on the screen.
    internal static bool Dragged(double? dragged, int pressed, int now) =>
        dragged is not null || Math.Abs(now - pressed) >= 4;

    // At the grip's release, whether an axis it dragged is kept: the pointer went at least a third as far along it as
    // across it (along, across: the farthest it went from where the grip was pressed, in pixels of the screen); less is
    // the hand's drift on a drag the other way, which leaves that axis as it was. A diagonal drag keeps both.
    internal static bool Meant(int along, int across) => along * 3 >= across;

    // The most rows each player list may show with which the rest (fixedHeight) and the lists stay within max, at least one:
    // as many as fit were every list full, so players coming and going change nothing; past that, as many as the lists'
    // players fit (a short list holds no longer one back), up to the longest. A list of Count players shows min(rows, Count)
    // of them, RowHeight high and Spacing apart. Null without a list of players (a reset's rows leaving, before a pull's
    // first player): the rows stay as they were, so the leaving ones slide out and the first one comes in with them.
    internal static int? FitRows(double fixedHeight, IReadOnlyList<(int Count, double RowHeight, double Spacing)> lists, double max)
    {
        if (lists.Count == 0)
            return null;

        var most = lists.Max(static list => list.Count);
        var rows = 1;
        while (Fits(fixedHeight, lists, rows + 1, full: true, max) || rows < most && Fits(fixedHeight, lists, rows + 1, full: false, max))
            rows++;
        return rows;
    }

    // With automatic height, under the room above a meter that grows upward: Visible rows (null) while the meter with them
    // fits in max, so players coming and going change nothing; otherwise the rows that fit (FitRows), fewer than Visible
    // rows. Without a list of players the rows stay as they are (fitted), unless that's Visible rows or more (a grip's,
    // double-clicked away before a pull): Visible rows then.
    internal static int? FitAutomaticRows(double fixedHeight, IReadOnlyList<(int Count, double RowHeight, double Spacing)> lists, double max, int visibleRows, int? fitted) =>
        lists.Count == 0 ? (fitted < visibleRows ? fitted : null) : Fits(fixedHeight, lists, visibleRows, full: false, max) ? null : FitRows(fixedHeight, lists, max);

    // Whether the rest and the lists stay within max with shown rows each (no more than its players, unless full). Half a
    // pixel to spare for the layout's rounding.
    private static bool Fits(double fixedHeight, IReadOnlyList<(int Count, double RowHeight, double Spacing)> lists, int shown, bool full, double max) =>
        fixedHeight + lists.Sum(list => (full ? shown : Math.Min(list.Count, shown)) * (list.RowHeight + list.Spacing) - list.Spacing) <= max + 0.5;

    // The same for the player lists in body (each AnimatedItemsView shown with players in it), the rest of body as laid out
    // (its parts one below the other, each as tall as it wants) and outside it (the title line and the bottom bar): the rows
    // each list shows from now on, fitted (as they are) without a list of players; with visibleRows (automatic height) as
    // FitAutomaticRows. The rows don't change what the rest needs, so the answer holds once the lists follow it.
    internal static int? FitRows(Panel body, double outside, double max, int? visibleRows = null, int? fitted = null)
    {
        // Automatic height at Visible rows (nothing fitted) with all of it within max: the lists are at least as tall as the
        // rows FitAutomaticRows counts, so they fit, and nothing needs a walk through body's visuals.
        var all = outside + body.Children.Sum(static part => part.DesiredSize.Height);
        if (visibleRows is not null && fitted is null && all <= max + 0.5)
            return null;

        var lists = body.GetVisualDescendants().OfType<AnimatedItemsView>().Where(static list => list.IsEffectivelyVisible && list.ItemCount > 0).ToArray();
        var rest = all - lists.Sum(static list => list.DesiredSize.Height);
        var rows = lists.Select(static list => (list.ItemCount, list.ItemHeight, list.ItemSpacing)).ToArray();
        return visibleRows is { } visible ? FitAutomaticRows(rest, rows, max, visible, fitted) : FitRows(rest, rows, max) ?? fitted;
    }

    // The first of the meter's tables in body that shows (MainWindow.MeasureColumns): a Grid with the class MeterTable (the
    // column heads, a pull's rows, its Sum row, the main table's rows). Only those are asked for their columns: on a Grid
    // without any that getter makes an empty list without a new measure (Avalonia#13509, open in 12.2.1), and its next
    // arrange at another width threw, the crash of 10 Dec 2026 (a boss name's marquee in the boss bar above the tables).
    internal static Grid? FirstTable(Visual body) =>
        body.GetVisualDescendants().OfType<Grid>().FirstOrDefault(static grid => grid.IsEffectivelyVisible && grid.Classes.Contains("MeterTable"));

    // A window being sized where it is (its top left corner kept: Avalonia's SetWindowPlacement, or SetWindowPos with
    // SWP_NOMOVE) as one move-and-resize that keeps its bottom right corner instead. now: its rectangle so far; to, width,
    // height: where Windows is about to put it. The top left corner for the new size, in whole pixels of the screen: nothing
    // to round, so the corner never creeps however often the meter folds or a size comes and goes. Null for a move, with a
    // resize or without.
    internal static PixelPoint? KeepBottomRight(uint flags, PixelRect now, PixelPoint to, int width, int height) =>
        (flags & SwpNoSize) == 0 && ((flags & SwpNoMove) != 0 || to == now.Position) ? new PixelPoint(now.Right - width, now.Bottom - height) : null;

    // A minimized window coming back (from the taskbar, or restored by the app): Windows puts it at its top left corner from
    // before with the size it got meanwhile (Avalonia sizes it keeping that corner); the top left corner that puts its bottom
    // right one at corner instead, where it was before. Null for anything else while it's minimized (to its spot at -32000,
    // no move or no size).
    internal static PixelPoint? Restored(uint flags, PixelPoint to, int width, int height, PixelPoint corner) =>
        (flags & (SwpNoSize | SwpNoMove)) == 0 && to.X != -32000 ? new PixelPoint(corner.X - width, corner.Y - height) : null;
}
