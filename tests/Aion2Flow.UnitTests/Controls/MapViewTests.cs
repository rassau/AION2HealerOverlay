using Avalonia;
using Avalonia.Media.Imaging;
using Cloris.Aion2Flow.Controls;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.Tests.Support;
using Cloris.Aion2Flow.ViewModels;
using SkiaSharp;

namespace Cloris.Aion2Flow.Tests.Controls;

// A Hidden Cube's arrow beside its diamond on the map: green and pointing up for a cube above you, red and pointing down
// for one below, none about level; at the map's right edge it goes left of the diamond. On a 100 × 100 map spanning
// 100 m, a cube in the middle has its 12 px wide arrow centred 14 px right of it (the 12 px diamond's half, 2 px and the
// arrow's half). And the players in sight as their class icons, with the same arrows and their ranks in short; the sizes
// and the ranks' place as Settings → Map sets them (made-up marks; the icons are the game data's, the ranks' text the
// system's bold font).
[Collection(AvaloniaTestCollection.Name)]
public sealed class MapViewTests
{
    private static readonly SKColor Green = new(0x2E, 0x8B, 0x3A), Red = new(0xB3, 0x26, 0x1E), Gold = new(0xE6, 0xC6, 0x5A);
    // As at first (AppSettings): 22 px icons, 12 px diamonds and arrows, ranks below the icons.
    private static readonly MapLook Look = new(PlayerIconSize: 22, CubeIconSize: 12, ArrowSize: 12, RankPlacement: MapRankPlacement.Below);

    [Fact]
    public void A_Cube_Above_Or_Below_You_Gets_Its_Arrow()
    {
        AvaloniaTestHost.Run(() =>
        {
            // Pixel (64, 50) is the arrow's middle; (61, 52) lies in an up arrow's wide end, (61, 47) in a down arrow's.
            using (var up = Render(new MapMark(MapMarkKind.Cube, 0, 0, 1)))
                Assert.Equal((Green, Green, false), (up.GetPixel(64, 50), up.GetPixel(61, 52), up.GetPixel(61, 47) == Green));
            using (var down = Render(new MapMark(MapMarkKind.Cube, 0, 0, -1)))
                Assert.Equal((Red, Red, false), (down.GetPixel(64, 50), down.GetPixel(61, 47), down.GetPixel(61, 52) == Red));
            using (var level = Render(new MapMark(MapMarkKind.Cube, 0, 0)))
                Assert.Equal(0, level.GetPixel(64, 50).Alpha);
            // 40 m east the diamond sits at x 90: no room right of it, so the arrow goes left of it, to 76.
            using (var edge = Render(new MapMark(MapMarkKind.Cube, 40, 0, 1)))
                Assert.Equal(Green, edge.GetPixel(76, 50));
        });
    }

    // Out of your range a cube's diamond and arrow are faded to 45 % (about 115 of 255), the diamond's middle (50, 50) and
    // the arrow's (64, 50) alike.
    [Fact]
    public void A_Cube_Out_Of_Your_Range_Is_Faded()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var shown = Render(new MapMark(MapMarkKind.Cube, 0, 0, 1));
            using var faded = Render(new MapMark(MapMarkKind.Cube, 0, 0, 1, Faded: true));
            Assert.Equal(((byte)255, (byte)255), (shown.GetPixel(50, 50).Alpha, shown.GetPixel(64, 50).Alpha));
            Assert.InRange(faded.GetPixel(50, 50).Alpha, 105, 125);
            Assert.InRange(faded.GetPixel(64, 50).Alpha, 105, 125);
        });
    }

    // A Large Hidden Cube's diamond is 1.4 times a cube's, in the same gold: 5 px right of the middle, (55, 50) lies inside
    // it but on a cube's dark rim (the pixel's centre, 5.5 px right and 0.5 down, lies on the 12 px diamond's edge, where
    // |x| + |y| = 6). Its arrow keeps 2 px off the larger diamond too (its middle at 66.4 rather than 64), and out of your
    // range it's faded alike.
    [Fact]
    public void A_Large_Cube_Has_A_Larger_Diamond()
    {
        AvaloniaTestHost.Run(() =>
        {
            using (var cube = Render(new MapMark(MapMarkKind.Cube, 0, 0)))
                Assert.Equal((Gold, false), (cube.GetPixel(50, 50), cube.GetPixel(55, 50) == Gold));
            using (var large = Render(new MapMark(MapMarkKind.LargeCube, 0, 0, 1)))
                Assert.Equal((Gold, Gold, Green), (large.GetPixel(50, 50), large.GetPixel(55, 50), large.GetPixel(66, 50)));
            using (var faded = Render(new MapMark(MapMarkKind.LargeCube, 0, 0, Faded: true)))
                Assert.InRange(faded.GetPixel(55, 50).Alpha, 105, 125);
        });
    }

    // Cube icon size: a diamond as wide corner to corner as set. At 20 px (its edge where |x| + |y| = 10 from the middle) the
    // pixel (56, 50), whose |x| + |y| runs 6-8, lies wholly in the gold, short of the 1.5 px rim (from 8.94 in); at the 12 px
    // at first it lies on the rim (6 ± 1.06) and past it. Its arrow keeps 2 px off the larger corner: centred 10 + 2 + 6 px
    // right, (68, 50). Arrow size: the arrows as wide as set, cubes' and players' alike, 7/8 as tall. At 24 px a cube's is
    // centred 6 + 2 + 12 px right, (70, 50), and reaches (61, 57) with its wide end (its foot 9 px below the middle, the
    // pixel 1.6 px inside its edge), which a 12 px arrow centred at 64 wouldn't (its foot at 54.5); a player's is centred
    // 12 + 2 + 12 px right (76, 50), and at the map's right edge as far left of the icon (64, 50).
    [Fact]
    public void Diamonds_And_Arrows_Are_As_Large_As_Set()
    {
        AvaloniaTestHost.Run(() =>
        {
            using (var small = Render(new MapMark(MapMarkKind.Cube, 0, 0)))
                Assert.NotEqual(Gold, small.GetPixel(56, 50));
            using (var large = Render(new MapMark(MapMarkKind.Cube, 0, 0, 1), Look with { CubeIconSize = 20 }))
                Assert.Equal((Gold, Green), (large.GetPixel(56, 50), large.GetPixel(68, 50)));

            var wide = Look with { ArrowSize = 24 };
            using (var cube = Render(new MapMark(MapMarkKind.Cube, 0, 0, 1), wide))
                Assert.Equal((Green, Green), (cube.GetPixel(70, 50), cube.GetPixel(61, 57)));
            using (var cube = Render(new MapMark(MapMarkKind.Cube, 0, 0, 1)))
                Assert.NotEqual(Green, cube.GetPixel(61, 57));
            using (var player = Render(new MapMark(MapMarkKind.EnemyPlayer, 0, 0, 1, Class: CharacterClass.Ranger), wide))
                Assert.Equal(Green, player.GetPixel(76, 50));
            using (var edge = Render(new MapMark(MapMarkKind.EnemyPlayer, 40, 0, 1, Class: CharacterClass.Ranger), wide))
                Assert.Equal(Green, edge.GetPixel(64, 50));
        });
    }

    // A player is their class's icon (the game data's sprite, made into a mask) filled red for an enemy, green for an ally,
    // on a dark disc: in the 22 px icon round the middle (39-61, 529 pixels) red pixels where the icon is, more than 20 and
    // less than half (the sprites' top halves are 15-27 % opaque: the icon's shape, not a filled square), and no green ones
    // for an enemy Ranger; the other way round for an allied Cleric. An enemy whose class isn't known is a red dot.
    [Fact]
    public void Players_Are_Their_Class_Icon_In_Red_Or_Green_On_A_Dark_Disc()
    {
        AvaloniaTestHost.Run(() =>
        {
            using (var enemy = Render(new MapMark(MapMarkKind.EnemyPlayer, 0, 0, Class: CharacterClass.Ranger)))
            {
                Assert.InRange(Count(enemy, IsRed), 21, 264);
                Assert.Equal(0, Count(enemy, IsGreen));
            }

            using (var ally = Render(new MapMark(MapMarkKind.AllyPlayer, 0, 0, Class: CharacterClass.Cleric)))
            {
                Assert.InRange(Count(ally, IsGreen), 21, 264);
                Assert.Equal(0, Count(ally, IsRed));
            }

            // Without a class, a dot of half the icon's radius: red in the middle, the dark disc 8 px out.
            using (var unknown = Render(new MapMark(MapMarkKind.EnemyPlayer, 0, 0)))
                Assert.Equal((true, false), (IsRed(unknown.GetPixel(50, 50)), IsRed(unknown.GetPixel(58, 50))));
        });

        static bool IsRed(SKColor pixel) => pixel.Alpha > 128 && pixel.Red > pixel.Green + 50 && pixel.Red > pixel.Blue + 50;
        static bool IsGreen(SKColor pixel) => pixel.Alpha > 128 && pixel.Green > pixel.Red + 50 && pixel.Green > pixel.Blue + 50;
        static int Count(SKBitmap map, Func<SKColor, bool> which)
        {
            var count = 0;
            for (var x = 39; x <= 61; x++)
                for (var y = 39; y <= 61; y++)
                    count += which(map.GetPixel(x, y)) ? 1 : 0;
            return count;
        }
    }

    // A player more than 3 m above you has a cube's green arrow up beside the icon, one below a red arrow down, as large as a
    // cube's, centred half the icon, 1 px of disc, 2 px and the arrow's half (6 px) right of the middle: (70, 50); none
    // about level; at the map's right edge on the left. At 40 px icons the arrow stays 12 px wide (Arrow size sets it),
    // centred 20 + 1 + 2 + 6 px right (79, 50), so (84, 45), in the upper half of an arrow 40 / 22 times as large there,
    // stays clear.
    [Fact]
    public void A_Player_Above_Or_Below_You_Has_A_Cubes_Arrow_Beside_The_Icon()
    {
        AvaloniaTestHost.Run(() =>
        {
            using (var above = Render(new MapMark(MapMarkKind.EnemyPlayer, 0, 0, 1, Class: CharacterClass.Ranger)))
                Assert.Equal(Green, above.GetPixel(70, 50));
            using (var below = Render(new MapMark(MapMarkKind.AllyPlayer, 0, 0, -1, Class: CharacterClass.Cleric)))
                Assert.Equal(Red, below.GetPixel(70, 50));
            using (var level = Render(new MapMark(MapMarkKind.EnemyPlayer, 0, 0, Class: CharacterClass.Ranger)))
                Assert.Equal(0, level.GetPixel(70, 50).Alpha);
            // 40 m east the icon sits at x 90: the arrow goes left of it, to 70.
            using (var edge = Render(new MapMark(MapMarkKind.EnemyPlayer, 40, 0, 1, Class: CharacterClass.Ranger)))
                Assert.Equal(Green, edge.GetPixel(70, 50));

            using var large = Render(new MapMark(MapMarkKind.EnemyPlayer, 0, 0, 1, Class: CharacterClass.Ranger), Look with { PlayerIconSize = 40 });
            Assert.Equal((Green, false), (large.GetPixel(79, 50), large.GetPixel(84, 45) == Green));
        });
    }

    // The look is part of what's drawn: the same marks at another icon size draw anew, the dark disc reaching 16 px out at
    // 30 px rather than 12 at 22 (so (64, 50) is covered only then).
    [Fact]
    public void Another_Icon_Size_Draws_Anew()
    {
        AvaloniaTestHost.Run(() =>
        {
            var view = View();
            MapMark[] marks = [new(MapMarkKind.EnemyPlayer, 0, 0, Class: CharacterClass.Ranger)];
            view.Show([.. marks], new MapScale(100, 100, 100), faded: false, calibrating: false, Look);
            using (var small = Snapshot(view))
                Assert.Equal(0, small.GetPixel(64, 50).Alpha);

            view.Show([.. marks], new MapScale(100, 100, 100), faded: false, calibrating: false, Look with { PlayerIconSize = 30 });
            Assert.Equal(30, view.Drawn.Look.PlayerIconSize);
            using var large = Snapshot(view);
            Assert.NotEqual(0, large.GetPixel(64, 50).Alpha);
        });
    }

    // A player's rank in short (here a made-up "3★") where Rank placement puts it, 2 px off the 24 px disc (the 22 px icon
    // and 1 px of disc round it) of an enemy in the middle. Its fill's wholly white pixels (the icon is red, the rank's edge
    // dark) lie only below the disc from y 64 on (50 + 12 + 2), only above it up to y 35, only right of it from x 64, only
    // left of it up to x 35, or on the icon, within the disc's square; none at all without a rank. The text is half the
    // icon's size: at 40 px icons it starts 2 px below the larger disc (y 73) and stands taller.
    [Fact]
    public void A_Players_Rank_Goes_Where_Set()
    {
        AvaloniaTestHost.Run(() =>
        {
            var ranked = new MapMark(MapMarkKind.EnemyPlayer, 0, 0, Class: CharacterClass.Ranger, Rank: "3★");
            foreach (var placement in Enum.GetValues<MapRankPlacement>())
            {
                using var map = Render(ranked, Look with { RankPlacement = placement });
                var (left, right, top, bottom) = Box(Pixels(map, SKColors.White));
                var where = $"{placement}: x {left}-{right}, y {top}-{bottom}";
                Assert.True(placement switch
                {
                    MapRankPlacement.Below => top >= 64 && bottom <= 82 && left >= 36 && right <= 64,
                    MapRankPlacement.Above => bottom <= 35 && top >= 18 && left >= 36 && right <= 64,
                    MapRankPlacement.Right => left >= 64 && right <= 86 && top >= 40 && bottom <= 60,
                    MapRankPlacement.Left => right <= 35 && left >= 14 && top >= 40 && bottom <= 60,
                    _ => left >= 38 && right <= 62 && top >= 38 && bottom <= 62,
                }, where);
            }

            using (var plain = Render(ranked with { Rank = null }))
                Assert.Empty(Pixels(plain, SKColors.White));

            using var small = Render(ranked);
            using var large = Render(ranked, Look with { PlayerIconSize = 40 });
            var (_, _, smallTop, smallBottom) = Box(Pixels(small, SKColors.White));
            var (_, _, largeTop, largeBottom) = Box(Pixels(large, SKColors.White));
            Assert.True(largeTop >= 73 && largeBottom - largeTop >= smallBottom - smallTop + 3, $"y {smallTop}-{smallBottom} at 22 px, {largeTop}-{largeBottom} at 40 px");
        });
    }

    // A rank right of the icon and an arrow both: the arrow 2 px outside the rank (all its green right of all the white).
    // 40 m east (the icon at x 90) the rank goes left, ending 2 px off the disc at x 76, and the arrow, with no room right of
    // the icon either, left of the rank; 40 m west (at x 10) a rank set left goes right, from x 24, the arrow right of it.
    [Fact]
    public void A_Rank_Beside_The_Icon_Turns_At_The_Edge_And_The_Arrow_Goes_Outside_It()
    {
        AvaloniaTestHost.Run(() =>
        {
            var mark = new MapMark(MapMarkKind.EnemyPlayer, 0, 0, 1, Class: CharacterClass.Ranger, Rank: "3★");
            var right = Look with { RankPlacement = MapRankPlacement.Right };
            using (var middle = Render(mark, right))
            {
                var (rank, arrow) = (Box(Pixels(middle, SKColors.White)), Box(Pixels(middle, Green)));
                Assert.True(rank.Left >= 64 && rank.Right < arrow.Left, $"rank {rank}, arrow {arrow}");
            }

            using (var east = Render(mark with { East = 40 }, right))
            {
                var (rank, arrow) = (Box(Pixels(east, SKColors.White)), Box(Pixels(east, Green)));
                Assert.True(rank.Right <= 75 && arrow.Right < rank.Left, $"rank {rank}, arrow {arrow}");
            }

            using var west = Render(mark with { East = -40 }, Look with { RankPlacement = MapRankPlacement.Left });
            var (turned, beside) = (Box(Pixels(west, SKColors.White)), Box(Pixels(west, Green)));
            Assert.True(turned.Left >= 24 && turned.Right < beside.Left, $"rank {turned}, arrow {beside}");
        });
    }

    // A rank below, above, left of or on the icon leaves the arrow where it is without one, its middle at (70, 50), as
    // long as the rank is no wider than the disc ("3★" is about 14.5 px wide at 11 px, the disc 24). One wider than the
    // disc below, above or on the icon (as a 2-glyph CJK short form on the smallest icons; here a made-up "88888888",
    // about 50 px wide) keeps the arrow 2 px off its ink instead, all the arrow's green right of all the white: centred
    // 25 + 2 + 6 px right (x 83) rather than at 70, where the rank's ink, reaching to x 75, would run past its left side.
    [Fact]
    public void A_Rank_Moves_The_Arrow_Only_On_Its_Side_Or_When_Wider_Than_The_Disc()
    {
        AvaloniaTestHost.Run(() =>
        {
            var mark = new MapMark(MapMarkKind.EnemyPlayer, 0, 0, 1, Class: CharacterClass.Ranger, Rank: "3★");
            foreach (var placement in Enum.GetValues<MapRankPlacement>().Where(static where => where != MapRankPlacement.Right))
            {
                using var map = Render(mark, Look with { RankPlacement = placement });
                Assert.Equal((placement, Green), (placement, map.GetPixel(70, 50)));
            }

            foreach (var placement in (MapRankPlacement[])[MapRankPlacement.Below, MapRankPlacement.Above, MapRankPlacement.OnTop])
            {
                using var map = Render(mark with { Rank = "88888888" }, Look with { RankPlacement = placement });
                var (rank, arrow) = (Box(Pixels(map, SKColors.White)), Box(Pixels(map, Green)));
                Assert.True(rank.Right < arrow.Left, $"{placement}: rank {rank}, arrow {arrow}");
            }
        });
    }

    // An enemy of the rank Players in sight alerts from or higher (HighRank; see MapViewModelTests) has their rank in the
    // cubes' gold, as the list shows it: gold pixels and no white ones; without it the rank is white and nowhere gold.
    [Fact]
    public void A_High_Ranked_Enemys_Rank_Is_Gold()
    {
        AvaloniaTestHost.Run(() =>
        {
            var ranked = new MapMark(MapMarkKind.EnemyPlayer, 0, 0, Class: CharacterClass.Ranger, Rank: "3★");
            using (var high = Render(ranked with { HighRank = true }))
                Assert.Equal((true, 0), (Pixels(high, Gold).Count > 0, Pixels(high, SKColors.White).Count));
            using var plain = Render(ranked);
            Assert.Equal((true, 0), (Pixels(plain, SKColors.White).Count > 0, Pixels(plain, Gold).Count));
        });
    }

    private static SKBitmap Render(MapMark mark) => Render(mark, Look);

    private static SKBitmap Render(MapMark mark, MapLook look)
    {
        var view = View();
        view.Show([mark], new MapScale(100, 100, 100), faded: false, calibrating: false, look);
        return Snapshot(view);
    }

    // The pixels of exactly that colour: where a fill of it covers the whole pixel.
    private static List<(int X, int Y)> Pixels(SKBitmap map, SKColor color)
    {
        List<(int X, int Y)> found = [];
        for (var y = 0; y < map.Height; y++)
            for (var x = 0; x < map.Width; x++)
                if (map.GetPixel(x, y) == color)
                    found.Add((x, y));
        return found;
    }

    // Their bounds; there have to be some (a rank's thin strokes may cover no pixel wholly, its star's middle does).
    private static (int Left, int Right, int Top, int Bottom) Box(List<(int X, int Y)> pixels)
    {
        Assert.NotEmpty(pixels);
        return (pixels.Min(static p => p.X), pixels.Max(static p => p.X), pixels.Min(static p => p.Y), pixels.Max(static p => p.Y));
    }

    // A 100 × 100 map spanning 100 m: a metre a pixel, you at (50, 50).
    private static MapView View()
    {
        var view = new MapView { Width = 100, Height = 100 };
        view.Measure(new Size(100, 100));
        view.Arrange(new Rect(0, 0, 100, 100));
        return view;
    }

    private static SKBitmap Snapshot(MapView view)
    {
        using var target = new RenderTargetBitmap(new PixelSize(100, 100));
        target.Render(view);
        using var stream = new MemoryStream();
        target.Save(stream, PngBitmapEncoderOptions.Default);
        stream.Position = 0;
        return SKBitmap.Decode(stream);
    }
}
