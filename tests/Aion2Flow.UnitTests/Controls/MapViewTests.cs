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
// arrow's half). And the players in sight as their class icons, with the same arrows, their ranks in short and the rings of
// your legion, party and force; the sizes (the pets' creatures' rings' width and the players' rings' too) and the ranks'
// place as Settings → Map sets them (made-up marks; the icons are the game data's, the ranks' text the system's bold font);
// and the squares of Ludra's Trial.
[Collection(AvaloniaTestCollection.Name)]
public sealed class MapViewTests
{
    private static readonly SKColor Green = new(0x2E, 0x8B, 0x3A), Red = new(0xB3, 0x26, 0x1E), Gold = new(0xE6, 0xC6, 0x5A);
    // The players' rings: your legion's in the allies' green, your party's and force's blue, a party member's low on HP in
    // the frames' low-HP red, their edges in the map's dark (#C0101418).
    private static readonly SKColor LegionGreen = new(0x6F, 0xD3, 0x8A), GroupBlue = new(0x4D, 0xA3, 0xFF), LowRed = new(0xF0, 0x7C, 0x82),
        MapDark = new(0x10, 0x14, 0x18, 0xC0), SafeGreen = new(0x39, 0xE0, 0x7A);
    // As at first (AppSettings): 22 px icons, 12 px diamonds and arrows, ranks below the icons, the pets' creatures' rings
    // and the players' rings 2 px wide.
    private static readonly MapLook Look = new(PlayerIconSize: 22, CubeIconSize: 12, ArrowSize: 12, RankPlacement: MapRankPlacement.Below, PetRingWidth: 2, RingWidth: 2);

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

    // A square of Ludra's Trial is as large as on the ground, 6 m: 12 px on a map spanning 50 m (2 px a metre). The safe one
    // 15 m east lies from (74, 44) to (86, 56): its green line 2 px wide on its sides, tinted inside, nothing past its dark
    // edge (from x 88); its arrow from 4 px off the middle to 3 px off its side (x 54-71, the head from 63). Another 15 m
    // west (x 14-26) is a thin see-through outline, clear inside, without an arrow.
    [Fact]
    public void A_Square_Of_Ludras_Trial_Has_Its_True_Size_And_The_Safe_One_An_Arrow_To_It()
    {
        AvaloniaTestHost.Run(() =>
        {
            using (var safe = Squares(MapMarkKind.SafeSquare, 15, 0))
            {
                Assert.All([(73, 50), (74, 50), (85, 50), (86, 50), (80, 43), (80, 44), (80, 55), (80, 56), (58, 50), (65, 50)],
                    (at) => Assert.Equal(SafeGreen, safe.GetPixel(at.Item1, at.Item2)));
                Assert.InRange(safe.GetPixel(80, 50).Alpha, 108, 116);
                Assert.Equal((0, 0, 0), (safe.GetPixel(88, 50).Alpha, safe.GetPixel(51, 50).Alpha, safe.GetPixel(58, 54).Alpha));
            }

            using (var other = Squares(MapMarkKind.Square, -15, 0))
            {
                Assert.InRange(other.GetPixel(14, 50).Alpha, 40, 72);
                Assert.Equal((0, 0), (other.GetPixel(20, 50).Alpha, other.GetPixel(42, 50).Alpha));
            }

            // Turned towards it: 15 m west and north, the head lies on the diagonal (32, 32), nothing on the other one.
            using (var turned = Squares(MapMarkKind.SafeSquare, -15, -15))
                Assert.Equal((SafeGreen, 0), (turned.GetPixel(32, 32), turned.GetPixel(67, 32).Alpha));

            // Beyond the map's edge (40 m east) it ends 3 px inside the edge, its head from x 89 to 97.
            using (var beyond = Squares(MapMarkKind.SafeSquare, 40, 0))
                Assert.Equal((SafeGreen, 0), (beyond.GetPixel(91, 50), beyond.GetPixel(99, 50).Alpha));

            // No room for one 9 m east (the square's edge from x 60 on), nor right on it (its edge up to x 58).
            using (var near = Squares(MapMarkKind.SafeSquare, 9, 0))
                Assert.Equal((SafeGreen, 0), (near.GetPixel(62, 50), near.GetPixel(57, 50).Alpha));
            using (var on = Squares(MapMarkKind.SafeSquare, 0, 0))
                Assert.Equal((SafeGreen, 0), (on.GetPixel(56, 50), on.GetPixel(60, 50).Alpha));
        });

        static SKBitmap Squares(MapMarkKind kind, float east, float south)
        {
            var view = View();
            view.Show([new MapMark(kind, east, south)], new MapScale(50, 100, 100), faded: false, calibrating: false, Look);
            return Snapshot(view);
        }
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

    // A player of your legion has a 2 px ring round the 24 px disc (the 22 px icon and 1 px of disc round it) in the allies'
    // green, your party and force a blue one, an enemy alike: the ring's line 12-14 px out from the middle, its dark edge
    // 11-15. The pixels (62, 50), (37, 50), (50, 37) and (50, 62), each 12-13.04 px out (nearest and farthest corner), lie
    // wholly in the line, right of, left of, above and below the icon (39-61 each way, which never reaches them); without a
    // ring nothing is drawn there. At 40 px icons the line runs 21-23 px out: (71, 50) and (28, 50), 21-22.02 px out.
    [Fact]
    public void A_Player_Of_Your_Legion_Party_Or_Force_Has_A_Ring_Round_The_Disc()
    {
        AvaloniaTestHost.Run(() =>
        {
            (int X, int Y)[] line = [(62, 50), (37, 50), (50, 37), (50, 62)];
            foreach (var kind in (MapMarkKind[])[MapMarkKind.AllyPlayer, MapMarkKind.EnemyPlayer])
            {
                var mark = new MapMark(kind, 0, 0, Class: CharacterClass.Ranger);
                using (var legion = Render(mark with { Ring = MapRing.Legion }))
                    Assert.All(line, at => Assert.Equal(LegionGreen, legion.GetPixel(at.X, at.Y)));
                using (var group = Render(mark with { Ring = MapRing.Group }))
                    Assert.All(line, at => Assert.Equal(GroupBlue, group.GetPixel(at.X, at.Y)));
                using var none = Render(mark);
                Assert.All(line, at => Assert.Equal(0, none.GetPixel(at.X, at.Y).Alpha));
            }

            using var large = Render(new MapMark(MapMarkKind.AllyPlayer, 0, 0, Class: CharacterClass.Cleric, Ring: MapRing.Legion), Look with { PlayerIconSize = 40 });
            Assert.Equal((LegionGreen, LegionGreen), (large.GetPixel(71, 50), large.GetPixel(28, 50)));
        });
    }

    // A party member low on HP (build 133, the user's wish of 16 Dec 2026) has the same ring in the frames' low-HP red, its
    // line as wide and in the same place: wholly red on the same four pixels at a pulse of 1 (MapViewModel.Pulse), fainter at
    // 0.3, where the dark edge under it shows through; the same marks at another pulse are taken (Show compares it too).
    [Fact]
    public void A_Party_Member_Low_On_HP_Has_A_Red_Ring_That_Breathes()
    {
        AvaloniaTestHost.Run(() =>
        {
            (int X, int Y)[] line = [(62, 50), (37, 50), (50, 37), (50, 62)];
            var mark = new MapMark(MapMarkKind.AllyPlayer, 0, 0, Class: CharacterClass.Ranger, Ring: MapRing.LowHp);
            using (var full = Render(mark))
                Assert.All(line, at => Assert.Equal(LowRed, full.GetPixel(at.X, at.Y)));

            var view = View();
            view.Show([mark], new MapScale(100, 100, 100), faded: false, calibrating: false, Look);
            view.Show([mark], new MapScale(100, 100, 100), faded: false, calibrating: false, Look, pulse: 0.3);
            Assert.Equal(0.3, view.Pulse);
            using var faint = Snapshot(view);
            Assert.All(line, at => Assert.InRange(faint.GetPixel(at.X, at.Y).Red, (byte)0, (byte)(LowRed.Red - 60)));
        });
    }

    // A ring 2 px wide (as at first) makes the disc reach 3 px further (the line 2 px, its dark edge 1), and the arrow and
    // the rank keep their 2 px off the ring's outside: the arrow centred 12 + 3 + 2 + 6 px right of the middle, (73, 50),
    // rather than at 70 (which then lies on its dark rim), also with the rank below, and 40 m east (the icon at x 90) as far
    // left of it, (67, 50); a rank below from y 67 (50 + 15 + 2) rather than 64, one above or left of the icon with its
    // ink's edge at 33 (50 - 15 - 2) rather than 36, so wholly white up to 32 (35 without a ring), one beside the icon on
    // the right from x 67, the arrow outside it.
    [Fact]
    public void A_Ring_Keeps_The_Arrow_And_The_Rank_Off_Its_Outside()
    {
        AvaloniaTestHost.Run(() =>
        {
            var mark = new MapMark(MapMarkKind.EnemyPlayer, 0, 0, 1, Class: CharacterClass.Ranger, Ring: MapRing.Group);
            using (var ringed = Render(mark))
                Assert.Equal((Green, false), (ringed.GetPixel(73, 50), ringed.GetPixel(70, 50) == Green));
            using (var plain = Render(mark with { Ring = MapRing.None }))
                Assert.Equal((Green, false), (plain.GetPixel(70, 50), plain.GetPixel(73, 50) == Green));
            using (var edge = Render(mark with { East = 40 }))
                Assert.Equal(Green, edge.GetPixel(67, 50));

            var ranked = mark with { Level = 0, Rank = "3★" };
            using (var below = Render(ranked))
            {
                var (_, _, top, _) = Box(Pixels(below, SKColors.White));
                Assert.True(top >= 67, $"the rank from y {top}");
            }

            using (var underneath = Render(ranked with { Level = 1 }))
                Assert.Equal((Green, false), (underneath.GetPixel(73, 50), underneath.GetPixel(70, 50) == Green));
            using (var above = Render(ranked, Look with { RankPlacement = MapRankPlacement.Above }))
            {
                var box = Box(Pixels(above, SKColors.White));
                Assert.True(box.Bottom <= 32, $"the rank above: {box}");
            }

            using (var left = Render(ranked, Look with { RankPlacement = MapRankPlacement.Left }))
            {
                var box = Box(Pixels(left, SKColors.White));
                Assert.True(box.Right <= 32, $"the rank left: {box}");
            }

            using var beside = Render(ranked with { Level = 1 }, Look with { RankPlacement = MapRankPlacement.Right });
            var (rank, arrow) = (Box(Pixels(beside, SKColors.White)), Box(Pixels(beside, Green)));
            Assert.True(rank.Left >= 67 && rank.Right < arrow.Left, $"rank {rank}, arrow {arrow}");
        });
    }

    // Ring width: the ring's line as wide as set from the disc's edge out, its dark edge 1 px either side, the arrow and the
    // rank 2 px off its outside at every width. At 8 px (the most) round the 24 px disc the line runs 12-20 px out from the
    // middle, its dark edge 11-21: the pixels (66, 50), (33, 50), (50, 33) and (50, 66), each 16-17.03 px out (nearest and
    // farthest corner), lie wholly in the line, and the 2 px ring (its dark edge 11-15) leaves them empty. The line's
    // innermost and outermost whole pixels right of the middle, (62, 50) and (69, 50), 12-13.04 and 19-20.02 px out, lie in
    // it too (a line as narrow as the 2 px ring's, centred where the 8 px one is, would leave both out), (70, 50),
    // 20-21.02 px out, in the dark edge, and (71, 50), 21-22.02 px out, is empty; round the 2 px ring the edge ends 15 px
    // out: (64, 50), 14-15.03 px out, dark, (65, 50), 15-16.03 px out, empty. Its outside 12 + 8 + 1 = 21 px out: the
    // arrow centred 21 + 2 + 6 px right of the middle, (79, 50), wholly green, and (73, 50), where it'd be centred round a
    // 2 px ring, empty (in row 50 the arrow with its rim starts at x 74.1: half its width there at most 4 px, the 1.5 px
    // rim 0.86 px across); a rank below from y 73 (50 + 21 + 2) rather than 67; 20 m west (the icon at x 30) a rank beside
    // it on the right from x 53, the arrow outside it (at the map's middle there'd be no room for it on the right).
    [Fact]
    public void A_Wider_Ring_Is_As_Wide_As_Set_And_Keeps_The_Arrow_And_The_Rank_Off_Its_Outside()
    {
        AvaloniaTestHost.Run(() =>
        {
            (int X, int Y)[] line = [(66, 50), (33, 50), (50, 33), (50, 66)], across = [.. line, (62, 50), (69, 50)];
            var wide = Look with { RingWidth = 8 };
            var mark = new MapMark(MapMarkKind.EnemyPlayer, 0, 0, Class: CharacterClass.Ranger, Ring: MapRing.Group);
            using (var group = Render(mark, wide))
            {
                Assert.All(across, at => Assert.Equal(GroupBlue, group.GetPixel(at.X, at.Y)));
                Assert.Equal((MapDark, (byte)0), (group.GetPixel(70, 50), group.GetPixel(71, 50).Alpha));
            }

            using (var legion = Render(mark with { Ring = MapRing.Legion }, wide))
                Assert.All(across, at => Assert.Equal(LegionGreen, legion.GetPixel(at.X, at.Y)));
            using (var narrow = Render(mark))
            {
                Assert.All(line, at => Assert.Equal(0, narrow.GetPixel(at.X, at.Y).Alpha));
                Assert.Equal((MapDark, (byte)0), (narrow.GetPixel(64, 50), narrow.GetPixel(65, 50).Alpha));
            }

            using (var above = Render(mark with { Level = 1 }, wide))
                Assert.Equal((Green, (byte)0), (above.GetPixel(79, 50), above.GetPixel(73, 50).Alpha));

            var ranked = mark with { Rank = "3★" };
            using (var below = Render(ranked, wide))
            {
                var (_, _, top, _) = Box(Pixels(below, SKColors.White));
                Assert.True(top >= 73, $"the rank from y {top}");
            }

            using var beside = Render(ranked with { East = -20, Level = 1 }, wide with { RankPlacement = MapRankPlacement.Right });
            var (rank, arrow) = (Box(Pixels(beside, SKColors.White)), Box(Pixels(beside, Green)));
            Assert.True(rank.Left >= 53 && rank.Right < arrow.Left, $"rank {rank}, arrow {arrow}");
        });
    }

    // Pet ring width: the gold line as wide as set from 6 px out (its dark edge 1 px either side, from 5 px out), so a wider
    // ring grows outward and keeps its inside, empty for the minimap's own dot. At the 2 px at first the line runs 6-8 px
    // out: the pixel (56, 50), 6-7.07 px out, lies wholly in it, and (60, 50), 10-11.05 px out, is empty. At 10 px (the
    // most) it runs 6-16: (56, 50) still wholly gold, (64, 50), 14-15.03 px out, too; the dark edge ends at 17: (66, 50),
    // 16-17.03 px out, is dark, and (67, 50), 17-18.03 px out, empty (a dark pen as wide as the line, or a 4 px one under
    // it, would leave (66, 50) empty). At both the middle and (53, 50), 3-4.12 px out, stay empty: a 10 px line centred
    // where the 2 px one is (2-12 px out) would cover (53, 50), one from 7 px out would leave (56, 50) in its dark edge.
    [Fact]
    public void A_Pet_Creatures_Ring_Grows_Outward_And_Keeps_Its_Inside()
    {
        AvaloniaTestHost.Run(() =>
        {
            var creature = new MapMark(MapMarkKind.PetCreature, 0, 0);
            using (var first = Render(creature))
                Assert.Equal((Gold, (byte)0, (byte)0, (byte)0), (first.GetPixel(56, 50), first.GetPixel(60, 50).Alpha, first.GetPixel(50, 50).Alpha, first.GetPixel(53, 50).Alpha));
            using var widest = Render(creature, Look with { PetRingWidth = 10 });
            Assert.Equal((Gold, Gold, (byte)0, (byte)0),
                (widest.GetPixel(56, 50), widest.GetPixel(64, 50), widest.GetPixel(50, 50).Alpha, widest.GetPixel(53, 50).Alpha));
            Assert.Equal((MapDark, (byte)0), (widest.GetPixel(66, 50), widest.GetPixel(67, 50).Alpha));
        });
    }

    // The name of the player under the cursor (the user's wish, 7 Dec 2026). A player's disc reaches half the icon and 1 px
    // of disc from the middle, 12 px for the 22 px icon: 13 px off is nothing, but a 2 px ring reaches 3 px further; a cube
    // is no player. The name's box in the map's dark (#C0101418) sits 2 px over the disc (wholly above y 37, the disc
    // reaching up to 38), under it at the map's top edge (from y 19: 5 + 12 + 2), as wide at the map's left edge as in the
    // middle (kept inside rather than cut off), none for a player not drawn, and gone with Hover(0, null).
    [Fact]
    public void A_Hovered_Players_Name_Shows_Over_Their_Icon()
    {
        AvaloniaTestHost.Run(() =>
        {
            var mark = new MapMark(MapMarkKind.EnemyPlayer, 0, 0, Class: CharacterClass.Ranger, EntityId: 11);
            var view = Shown(mark);
            Assert.Equal(mark, view.PlayerAt(new Point(50, 50)));
            Assert.Null(view.PlayerAt(new Point(63, 50)));
            Assert.Equal(11, Shown(mark with { Ring = MapRing.Group }).PlayerAt(new Point(63, 50))?.EntityId);
            Assert.Null(Shown(new MapMark(MapMarkKind.Cube, 0, 0)).PlayerAt(new Point(50, 50)));

            view.Hover(11, "Abcd");
            Assert.Equal((11, "Abcd"), view.Hovered);
            (int Left, int Right, int Top, int Bottom) middle;
            using (var named = Snapshot(view))
            {
                middle = Box([.. Pixels(named, MapDark).Where(static p => p.Y <= 37)]);
                Assert.True(middle.Bottom <= 36 && middle.Right - middle.Left >= 20, $"the name's box {middle}");
            }

            view.Hover(0, null);
            Assert.Null(view.Hovered);
            using (var plain = Snapshot(view))
                Assert.DoesNotContain(Pixels(plain, MapDark), static p => p.Y <= 37);

            var top = Shown(mark with { South = -45 });
            top.Hover(11, "Abcd");
            using (var below = Snapshot(top))
            {
                var box = Box([.. Pixels(below, MapDark).Where(static p => p.Y >= 18)]);
                Assert.True(box.Top >= 19 && box.Right - box.Left >= 20, $"the name's box at the top {box}");
            }

            var left = Shown(mark with { East = -45 });
            left.Hover(11, "Abcd");
            using (var kept = Snapshot(left))
            {
                var box = Box([.. Pixels(kept, MapDark).Where(static p => p.Y <= 37)]);
                Assert.InRange(box.Right - box.Left, middle.Right - middle.Left - 1, middle.Right - middle.Left + 1);
            }

            var other = Shown(mark);
            other.Hover(12, "Efgh");
            using var none = Snapshot(other);
            Assert.DoesNotContain(Pixels(none, MapDark), static p => p.Y <= 37);
        });

        static MapView Shown(MapMark mark)
        {
            var view = View();
            view.Show([mark], new MapScale(100, 100, 100), faded: false, calibrating: false, Look);
            return view;
        }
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
