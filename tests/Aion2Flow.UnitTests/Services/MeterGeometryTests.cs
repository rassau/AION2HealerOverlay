using Avalonia;
using Avalonia.Controls;
using Cloris.Aion2Flow.ViewModels;
using Cloris.Aion2Flow.Views;

namespace Cloris.Aion2Flow.Tests.Services;

// The meter under its grip or the room above it: which way the grip drags, the width it sets, the rows that fit (the
// same for every player list), the bottom right corner it keeps while it grows upward, and its corner from one
// direction to the other.
public sealed class MeterGeometryTests
{
    // Each axis of the grip's drag: nothing while the pointer is less than 4 pixels along it from where it was
    // pressed (a click, the first of a double-click), either way; dragged from 4 on, and from then on wherever the
    // pointer goes, back within the 4 too. So a drag sideways leaves an automatic height automatic, and one up or down
    // the width as it was (and past the 4, the release's rule below).
    [Fact]
    public void An_Axis_Of_The_Grip_Counts_From_4_Pixels_On()
    {
        Assert.False(MeterGeometry.Dragged(null, 500, 503));
        Assert.False(MeterGeometry.Dragged(null, 500, 497));
        Assert.True(MeterGeometry.Dragged(null, 500, 504));
        Assert.True(MeterGeometry.Dragged(null, 500, 496));
        Assert.True(MeterGeometry.Dragged(612.5, 500, 501));
        Assert.True(MeterGeometry.Dragged(612.5, 500, 500));
    }

    // At the grip's release an axis is kept only if the pointer went at least a third as far along it as across it:
    // 6 pixels sideways on a drag 150 down are the hand's drift (the width stays as it was) and 49 too, 50 are meant;
    // a diagonal drag keeps both.
    [Fact]
    public void A_Drift_Across_A_Drag_The_Other_Way_Is_Dropped_At_The_Release()
    {
        Assert.Equal((false, true), (MeterGeometry.Meant(6, 150), MeterGeometry.Meant(150, 6)));
        Assert.Equal((false, true), (MeterGeometry.Meant(49, 150), MeterGeometry.Meant(50, 150)));
        Assert.Equal((true, true), (MeterGeometry.Meant(80, 100), MeterGeometry.Meant(100, 80)));
    }

    // The meter's width at 100 % UI scale. Automatic (0, at first) as before: as its columns make it (334 with the
    // two shown at first, 40 more for each further compact one), or its title line (464) where that's wider. Set with
    // the grip: as set, wider or narrower than the columns make it (the names squeezed), and kept as columns come and
    // go; but never narrower than the title line, or than the shown columns as laid out (MetricColumnsWidth) with 90
    // beside them for the names (a row's margins, the class icon, the gap after it and a few letters). 0 makes it
    // automatic again.
    [Fact]
    public void A_Width_Set_With_The_Grip_Stays_Within_The_Title_Line_And_The_Columns()
    {
        var columns = new CombatantColumnLayoutViewModel(new UiFrameBatchService()) { TitleWidth = 464 };
        // The first count of the seventeen columns, compact; the boss column, which shows only while a boss bar is up and
        // isn't counted, on.
        void Show(int count)
        {
            bool On(int column) => column < count;
            columns.ApplyMetricDisplaySettings(On(0), On(1), On(2), On(3), On(4), On(5), On(6), On(7), On(8), On(9), On(10), On(11), On(12), On(13), On(14), On(15), On(16),
                showBossShareColumn: true, showTotalDamagePerSecond: true, useCompactMainMetrics: true);
        }

        Show(2);
        Assert.Equal(464d, columns.OverlayWidth);
        Show(6);
        Assert.Equal(494d, columns.OverlayWidth);

        // Six columns that take 250 as laid out: 470 squeezes their names, and 600 stays with two columns.
        columns.MetricColumnsWidth = 250;
        columns.GripWidth = 470;
        Assert.Equal((470d, 464d), (columns.OverlayWidth, columns.LeastWidth));
        columns.GripWidth = 600;
        Show(2);
        Assert.Equal(600d, columns.OverlayWidth);

        // Not narrower than the title line, nor than twelve columns taking 560 and the names' 90; 700 stays with them.
        columns.GripWidth = 300;
        Assert.Equal(464d, columns.OverlayWidth);
        Show(12);
        columns.MetricColumnsWidth = 560;
        Assert.Equal((650d, 650d), (columns.OverlayWidth, columns.LeastWidth));
        columns.GripWidth = 700;
        Assert.Equal(700d, columns.OverlayWidth);

        // Automatic again: as the twelve columns make it (334 + 10 × 40).
        columns.GripWidth = 0;
        Assert.Equal(734d, columns.OverlayWidth);
    }

    // The party number's box before the class icons (build 124) brings its own room, as every further column does: the
    // automatic width 18 more (734 → 752 with the twelve columns above), and a width set with the grip never narrower than
    // the columns beside the names' least room with the box's (650 → 668). Gone with the box.
    [Fact]
    public void The_Party_Number_Box_Brings_Its_Own_Room()
    {
        var columns = new CombatantColumnLayoutViewModel(new UiFrameBatchService()) { TitleWidth = 464 };
        bool On(int column) => column < 12;
        columns.ApplyMetricDisplaySettings(On(0), On(1), On(2), On(3), On(4), On(5), On(6), On(7), On(8), On(9), On(10), On(11), On(12), On(13), On(14), On(15), On(16),
            showBossShareColumn: true, showTotalDamagePerSecond: true, useCompactMainMetrics: true);
        columns.MetricColumnsWidth = 560;
        Assert.Equal(734d, columns.OverlayWidth);

        columns.ShowPartyNumbers = true;
        Assert.Equal(752d, columns.OverlayWidth);
        columns.GripWidth = 300;
        Assert.Equal((668d, 668d), (columns.OverlayWidth, columns.LeastWidth));

        columns.ShowPartyNumbers = false;
        Assert.Equal((650d, 650d), (columns.OverlayWidth, columns.LeastWidth));
    }

    // Pins the floor of build 138: with the title-bar buttons of the features switched off hidden, the title line can need
    // less than the 334 the meter starts with, and two columns little room; a width set with the grip still never goes
    // under 334, and a title line wider than that still counts.
    [Fact]
    public void A_Width_Set_With_The_Grip_Never_Goes_Under_334()
    {
        var columns = new CombatantColumnLayoutViewModel(new UiFrameBatchService()) { TitleWidth = 250, MetricColumnsWidth = 100 };
        columns.GripWidth = 200;
        Assert.Equal((334d, 334d), (columns.OverlayWidth, columns.LeastWidth));

        columns.TitleWidth = 360;
        Assert.Equal((360d, 360d), (columns.OverlayWidth, columns.LeastWidth));
    }

    // The bottom bar (build 142) brings its own room as the title line does: the automatic width is never under what the bar
    // needs (FooterWidth, as the meter measures it), nor is a width set with the grip; a narrower bar leaves the rest.
    [Fact]
    public void The_Bottom_Bar_Brings_Its_Own_Room()
    {
        var columns = new CombatantColumnLayoutViewModel(new UiFrameBatchService()) { TitleWidth = 300 };
        Assert.Equal(334d, columns.OverlayWidth);
        columns.FooterWidth = 420;
        Assert.Equal((420d, 420d), (columns.OverlayWidth, columns.LeastWidth));
        columns.GripWidth = 380;
        Assert.Equal(420d, columns.OverlayWidth);
        columns.GripWidth = 500;
        Assert.Equal(500d, columns.OverlayWidth);
        columns.FooterWidth = 200;
        Assert.Equal(500d, columns.OverlayWidth);
        columns.GripWidth = 0;
        Assert.Equal((334d, 334d), (columns.OverlayWidth, columns.LeastWidth));
    }

    // The bottom bar's own values (build 142) as the settings show them, the boss share only while a boss bar is up, as its
    // column; a new list only when they change, so the bar's cells aren't asked again for nothing; the starred ones (build
    // 145) likewise. Each cell shows while its list has its column (MainWindow.InFooter), the cells' row while either list
    // has any (ShowsFooterColumns).
    [Fact]
    public void The_Bottom_Bar_Shows_The_Boss_Share_Only_With_A_Boss_Bar()
    {
        var columns = new CombatantColumnLayoutViewModel(new UiFrameBatchService());
        Assert.Empty(columns.FooterColumns);
        Assert.False(columns.ShowsFooterColumns);
        columns.SetFooterColumns([CombatantSortMetric.Kills, CombatantSortMetric.BossShare], []);
        Assert.Equal([CombatantSortMetric.Kills], columns.FooterColumns);
        var shown = columns.FooterColumns;
        columns.SetBossShareColumnVisibility(false);
        Assert.Same(shown, columns.FooterColumns);

        columns.SetBossShareColumnVisibility(true);
        Assert.Equal([CombatantSortMetric.Kills, CombatantSortMetric.BossShare], columns.FooterColumns);
        shown = columns.FooterColumns;
        columns.SetFooterColumns([CombatantSortMetric.Kills, CombatantSortMetric.BossShare], []);
        Assert.Same(shown, columns.FooterColumns);
        columns.SetBossShareColumnVisibility(false);
        Assert.Equal([CombatantSortMetric.Kills], columns.FooterColumns);

        bool In(CombatantSortMetric[] list, CombatantSortMetric column) =>
            Assert.IsType<bool>(MainWindow.InFooter.Convert(list, typeof(bool), column, System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal((true, false, true), (In(columns.FooterColumns, CombatantSortMetric.Kills), In(columns.FooterColumns, CombatantSortMetric.BossShare),
            columns.ShowsFooterColumns));

        columns.SetFooterColumns([], [CombatantSortMetric.UnhealedHealth]);
        var party = columns.FooterPartyColumns;
        columns.SetFooterColumns([], [CombatantSortMetric.UnhealedHealth]);
        Assert.Same(party, columns.FooterPartyColumns);
        Assert.Equal((true, false, true), (In(party, CombatantSortMetric.UnhealedHealth), In(columns.FooterColumns, CombatantSortMetric.UnhealedHealth),
            columns.ShowsFooterColumns));
        columns.SetFooterColumns([], []);
        Assert.False(columns.ShowsFooterColumns);
    }

    // The width kept for the bottom bar (build 142, MainWindow.FooterWidthAfter): only ever wider while the bar's makeup stays
    // (a ping of fewer digits leaves it as it is), what it needs once the makeup changed, narrower too; half a pixel either
    // way changes nothing.
    [Fact]
    public void The_Bottom_Bars_Width_Only_Grows_Until_Its_Makeup_Changes()
    {
        Assert.Equal(300d, MainWindow.FooterWidthAfter(0, 300, anew: false));
        Assert.Equal(300d, MainWindow.FooterWidthAfter(300, 280, anew: false));
        Assert.Equal(300d, MainWindow.FooterWidthAfter(300, 300.4, anew: false));
        Assert.Equal(320d, MainWindow.FooterWidthAfter(300, 320, anew: false));
        Assert.Equal(280d, MainWindow.FooterWidthAfter(300, 280, anew: true));
        Assert.Equal(300d, MainWindow.FooterWidthAfter(300, 299.6, anew: true));
    }

    // While a width is set the meter measures its columns on the first table that shows: only a Grid with the class
    // MeterTable (or SkillTable, the solo meter's), so no other Grid is asked for its columns. Asked, a Grid without any (a boss name's marquee) threw at its
    // next arrange at another width (Avalonia#13509, the crash of 10 Dec 2026); this one, walked over first, still
    // arranges wider. Plain layout, no window.
    [Fact]
    public void Only_The_Meters_Tables_Are_Asked_For_Their_Columns()
    {
        var plain = new Grid { Children = { new Border { Width = 10, Height = 10 } } };
        var table = new Grid
        {
            Classes = { "MeterTable" },
            ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) { SharedSizeGroup = "CombatantMetricPrimary" }]
        };
        // The solo meter's (build 144) by their own class.
        var skills = new Grid
        {
            Classes = { "SkillTable" },
            ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) { SharedSizeGroup = "SkillColumn1" }]
        };
        var body = new StackPanel { Children = { plain, skills, table } };
        body.Measure(Size.Infinity);
        body.Arrange(new Rect(body.DesiredSize));

        Assert.Same(table, MeterGeometry.FirstTable(body));
        Assert.Same(skills, MeterGeometry.FirstTable(body, "SkillTable"));
        plain.Arrange(new Rect(0, 0, 50, 10));
        Assert.Equal(new Rect(0, 0, 50, 10), plain.Bounds);
    }

    // Once the columns move, a table that doesn't show gets its columns anew (as wide and in the same shared size groups,
    // none of the widths it had where it last showed); one that shows keeps its own and measures anew. Plain layout, no
    // window.
    [Fact]
    public void A_Hidden_Table_Gets_Its_Columns_Anew_Once_They_Move()
    {
        static Grid Table(string kind = "MeterTable") => new()
        {
            Classes = { kind },
            ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) { SharedSizeGroup = "MeterColumn1" }]
        };
        // A hidden table of the solo meter's (build 144) too.
        var (shown, hidden, skills) = (Table(), Table(), Table("SkillTable"));
        (hidden.IsVisible, skills.IsVisible) = (false, false);
        var body = new StackPanel { Children = { shown, hidden, skills } };
        var (kept, old, oldSkill) = (shown.ColumnDefinitions[1], hidden.ColumnDefinitions[1], skills.ColumnDefinitions[1]);

        MeterGeometry.ForgetHiddenWidths(body);

        Assert.Same(kept, shown.ColumnDefinitions[1]);
        Assert.NotSame(old, hidden.ColumnDefinitions[1]);
        Assert.NotSame(oldSkill, skills.ColumnDefinitions[1]);
        Assert.Equal([GridLength.Star, GridLength.Auto], hidden.ColumnDefinitions.Select(static column => column.Width));
        Assert.Equal("MeterColumn1", hidden.ColumnDefinitions[1].SharedSizeGroup);
    }

    // The table's rows (36 high, 3 apart) and a pull's (22 high, 2 apart), as the meter has them.
    private static (int, double, double) Table(int players) => (players, 36, 3);

    private static (int, double, double) Pull(int players) => (players, 22, 2);

    // 100 for the rest: a row more of each list is 63 (39 + 24), the first 58 (36 + 22). 400 holds 4 rows (100 + 58 + 3 × 63
    // = 347), not 5 (410); 410 holds 5; 2,000 all 20 and room for 10 more (1,985).
    [Theory]
    [InlineData(400, 4)]
    [InlineData(409, 4)]
    [InlineData(410, 5)]
    [InlineData(2_000, 30)]
    public void As_Many_Rows_As_Fit_For_Every_List(double max, int rows) =>
        Assert.Equal(rows, MeterGeometry.FitRows(100, [Table(20), Pull(20)], max));

    // At least one row each, though even that is too tall (the rest is cut then). Fewer players than fit leave the rows as
    // they are (room for those to come); a short list doesn't hold a longer one back: 2 in the table (75) leave a pull of 30
    // 12 rows in 461. No list of players (a reset's rows leaving): none, the rows stay as they were.
    [Fact]
    public void At_Least_One_Row_And_Room_For_Players_To_Come()
    {
        Assert.Equal(1, MeterGeometry.FitRows(500, [Table(20), Pull(20)], 300));
        Assert.Equal(4, MeterGeometry.FitRows(100, [Table(3), Pull(3)], 400));
        Assert.Equal(4, MeterGeometry.FitRows(100, [Table(20), Pull(20)], 400));
        Assert.Equal(12, MeterGeometry.FitRows(100, [Table(2), Pull(30)], 100 + 75 + 12 * 24 - 2));
        Assert.Null(MeterGeometry.FitRows(100, [], 300));
    }

    // With automatic height under the room above a meter that grows upward (100 for the rest, as above): while the meter
    // with Visible rows fits, nothing changes (null, Visible rows count): 5 rows of each list in 410. In 409 they don't and
    // each list shows the 4 that fit; in 150 not even one (158): one, the rest cut. Visible rows above the longest list count
    // its players only: 8 with 3 players each fit in 284 (100 + 3 × 63 - 5, though 8 full rows would take 599), and that
    // clears rows fitted before; in 283 they show 2. Without a list of players the rows stay as they are, but for a grip's 7
    // (double-clicked away before a pull), more than Visible rows: Visible rows then.
    [Fact]
    public void Automatic_Height_Changes_Nothing_While_Visible_Rows_Fit()
    {
        Assert.Null(MeterGeometry.FitAutomaticRows(100, [Table(20), Pull(20)], 410, 5, null));
        Assert.Equal(4, MeterGeometry.FitAutomaticRows(100, [Table(20), Pull(20)], 409, 5, null));
        Assert.Equal(1, MeterGeometry.FitAutomaticRows(100, [Table(20), Pull(20)], 150, 5, null));
        Assert.Null(MeterGeometry.FitAutomaticRows(100, [Table(3), Pull(3)], 284, 8, 2));
        Assert.Equal(2, MeterGeometry.FitAutomaticRows(100, [Table(3), Pull(3)], 283, 8, null));
        Assert.Equal(4, MeterGeometry.FitAutomaticRows(100, [], 300, 5, 4));
        Assert.Null(MeterGeometry.FitAutomaticRows(100, [], 300, 5, null));
        Assert.Null(MeterGeometry.FitAutomaticRows(100, [], 300, 5, 7));
    }

    // A resize where the window is (how Avalonia sizes it: SetWindowPlacement with its top left corner, or SetWindowPos
    // without a move) keeps the bottom right corner, in whole pixels: through a fold, an unfold, a size that comes and goes
    // again and a wider meter the corner stays at 1920,1040 and never creeps. A move, with a resize or without, is left as it
    // is.
    [Fact]
    public void A_Resize_Keeps_The_Bottom_Right_Corner()
    {
        const uint noMove = 0x0002, noSize = 0x0001, noZOrder = 0x0004, noActivate = 0x0010;
        var window = new PixelRect(1_586, 640, 334, 400);
        foreach (var (width, height, flags) in new[] { (334, 58, noZOrder | noActivate), (334, 400, noMove | noZOrder | noActivate), (334, 401, noZOrder),
            (334, 400, noZOrder), (494, 400, noZOrder | noActivate), (334, 58, noMove), (334, 400, noZOrder | noActivate) })
        {
            var topLeft = Assert.IsType<PixelPoint>(MeterGeometry.KeepBottomRight(flags, window, (flags & noMove) != 0 ? default : window.Position, width, height));
            window = new PixelRect(topLeft, new PixelSize(width, height));
            Assert.Equal((1_920, 1_040), (window.Right, window.Bottom));
        }

        Assert.Equal(new PixelPoint(1_586, 640), window.Position);
        Assert.Null(MeterGeometry.KeepBottomRight(noSize | noZOrder | noActivate, window, new PixelPoint(100, 100), 0, 0));
        Assert.Null(MeterGeometry.KeepBottomRight(noZOrder, window, new PixelPoint(100, 100), 334, 58));
        Assert.Null(MeterGeometry.KeepBottomRight(noMove | noSize, window, default, 0, 0));
    }

    // Back from the taskbar with 200 more pixels (rows that came while it was minimized): Windows brings it back at its top
    // left corner from before; it goes up by them instead, its bottom right corner where it was. Going to the taskbar, or
    // a change without a move or a size meanwhile, is left as it is.
    [Fact]
    public void Back_From_The_Taskbar_At_The_Bottom_Right_Corner_From_Before()
    {
        const uint noMove = 0x0002, noSize = 0x0001, noZOrder = 0x0004;
        var corner = new PixelPoint(1_920, 1_040);

        Assert.Equal(new PixelPoint(1_586, 440), MeterGeometry.Restored(noZOrder, new PixelPoint(1_586, 640), 334, 600, corner));
        Assert.Null(MeterGeometry.Restored(noZOrder, new PixelPoint(-32_000, -32_000), 160, 28, corner));
        Assert.Null(MeterGeometry.Restored(noMove | noSize | noZOrder, default, 0, 0, corner));
        Assert.Null(MeterGeometry.Restored(noSize, new PixelPoint(100, 100), 0, 0, corner));
    }

    // The meter's corner from growing downward (its top left one) to growing upward (its bottom right one) and back, by its
    // size in pixels; the same direction leaves it.
    [Fact]
    public void The_Corner_Moves_By_The_Size_Between_The_Directions()
    {
        var size = new System.Drawing.Size(334, 400);
        var topLeft = new System.Drawing.Point(1_586, 640);
        var bottomRight = FramePlacement.MoveCorner(topLeft, size, bottomRight: false, toBottomRight: true);

        Assert.Equal(new System.Drawing.Point(1_920, 1_040), bottomRight);
        Assert.Equal(topLeft, FramePlacement.MoveCorner(bottomRight, size, bottomRight: true, toBottomRight: false));
        Assert.Equal(topLeft, FramePlacement.MoveCorner(topLeft, size, bottomRight: false, toBottomRight: false));
        Assert.Equal(bottomRight, FramePlacement.MoveCorner(bottomRight, size, bottomRight: true, toBottomRight: true));
    }
}
