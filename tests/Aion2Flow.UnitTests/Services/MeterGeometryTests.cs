using Avalonia;
using Cloris.Aion2Flow.ViewModels;
using Cloris.Aion2Flow.Views;

namespace Cloris.Aion2Flow.Tests.Services;

// The meter under its grip or the room above it: the rows that fit (the same for every player list), the bottom right corner
// it keeps while it grows upward, and its corner from one direction to the other.
public sealed class MeterGeometryTests
{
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
