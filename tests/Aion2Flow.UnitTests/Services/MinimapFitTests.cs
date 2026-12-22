using System.Diagnostics;
using Avalonia;
using Cloris.Aion2Flow.Controls;
using Cloris.Aion2Flow.ViewModels;

namespace Cloris.Aion2Flow.Tests.Services;

// Fit to minimap's image analysis (MinimapFit) on synthetic grabs of the game's minimap (Scene, the vision lane's synth.py
// ported): the player disc and the frame lines on dark and bright maps and outsides, at UI scale 1, 1.25 and 1.5 (a
// bilinear resize, as Windows or the game would scale it), with the lines across two pixels and with our own overlay's pens
// drawn on top as in the screenshots that show them; the monsters' dots and nothing else; a grab cut through the panel; the
// zoom measured on dots; where the body goes (Snap); and Fit end to end, also with monsters' dots crowding your disc (the
// frame lines alone, not a round icon's box nor a rectangle inside them) and on a screen of noise, in time. It opens no
// window, so it runs with the windowless tests; the window tests reuse Scene.
public sealed class MinimapFitTests
{
    private const int Width = 480, Height = 340;
    // The disc's centre at x.4 / y.9 puts the frame lines on whole pixels, as the game draws them at 100 %.
    private const double DiscX = 240.4, DiscY = 175.9;
    private static readonly Point[] Dots =
    [
        // In the disc, on its rim, a touching pair (may drop), in the open.
        new(DiscX + 40, DiscY - 25), new(DiscX - 52, DiscY + 12), new(DiscX + 8, DiscY - 18), new(DiscX - 30.55, DiscY + 3),
        new(DiscX + 61, DiscY + 40), new(DiscX + 69.5, DiscY + 40.6), new(DiscX - 20, DiscY + 55), new(DiscX + 25, DiscY + 70),
    ];

    // 30 monsters' dots on your rim, every 12 deg: they hide it all round.
    private static readonly Point[] RimCrowd =
        [.. Enumerable.Range(0, 30).Select(i => new Point(DiscX + MinimapFit.DiscRadius * Math.Cos(i * Math.PI / 15), DiscY + MinimapFit.DiscRadius * Math.Sin(i * Math.PI / 15)))];

    // The minimap's teal range rings round you, px.
    private static readonly double[] Rings = [71.7, 113.2, 154.6];

    // The disc within 0.25 s px and its radius within 3 % of the UI scale s; the four lines within 1 px, on dark and bright
    // maps and outsides, under our overlay's pens as in 135.png (the hint panel) and 136.png (the calibration rectangle, the
    // frame's borders, the rows' panel over the bottom line). At UI scale 1 also lines across two pixels (the panel at a part
    // pixel, as in 135.png). Known limits of the reference (the same on its own scenes, 2 Dec 2026, 12 textures each):
    // - lines across two pixels on a dark map with a bright outside come out 1.1-1.3 px off on most textures, once 2.1 px
    //   (the outside and the shadow pass the test just outside the right line; 135.png itself: 0.3 px), so 1.5 px there;
    // - on a bright map they're below the line test at the corners: the panel may be null. With a dark outside, on either
    //   map, no bottom line may pass and the top one fall under a lone line's 0.7, so the title bar's top border is mirrored
    //   instead: 70 px too tall (2 scenes of 24, the same before and after the build 105 review);
    // - the calibration rectangle's pen 7 px inside the side lines wins over them on 2 textures of 12 (seed 1 among them):
    //   a texture where it doesn't. The live grab leaves our frame out.
    [Theory]
    [InlineData(1.0)]
    [InlineData(1.25)]
    [InlineData(1.5)]
    public void The_Disc_And_The_Frame_Lines_Are_Found(double f)
    {
        List<(bool BrightMap, bool BrightOutside, double X, double Y, string? Overlay, int Seed, double Tolerance, bool Must)> cases =
        [
            (false, false, DiscX, DiscY, null, 1, 1.0, true), (false, true, DiscX, DiscY, null, 1, 1.0, true),
            (true, false, DiscX, DiscY, null, 1, 1.0, true), (true, true, DiscX, DiscY, null, 1, 1.0, true),
            (false, false, DiscX, DiscY, "136", 2, 1.0, true), (false, true, DiscX, DiscY, "135", 1, 1.0, true),
        ];
        if (f == 1.0)
            cases.AddRange([(false, true, DiscX + 0.5, DiscY + 0.5, null, 1, 1.5, true), (true, true, DiscX + 0.5, DiscY + 0.5, null, 1, 1.0, false)]);
        foreach (var (brightMap, brightOutside, x, y, overlay, seed, tolerance, must) in cases)
        {
            var name = $"x{f} map {(brightMap ? "bright" : "dark")} outside {(brightOutside ? "bright" : "dark")} disc ({x}, {y}) overlay {overlay}";
            var (scene, lines) = Scene(Width, Height, x, y, brightOutside: brightOutside, brightMap: brightMap, overlay: overlay, seed: seed);
            var (bgra, w, h) = Grab(scene, f);
            var disc = MinimapFit.FindDisc(bgra, w, h);
            Assert.True(disc is { } d && double.Hypot(d.X - At(x, f), d.Y - At(y, f)) <= 0.25 * f && Math.Abs(d.UiScale - f) < 0.03, $"{name}: disc {disc}");

            var panel = MinimapFit.FindPanel(bgra, w, h, disc!.Value);
            Assert.True(panel is not null || !must, $"{name}: no panel");
            if (panel is { } p)
                Assert.True(LineError(p, lines, f) <= tolerance, $"{name}: panel {p} against {lines}");
        }
    }

    // The dots inside the disc, on its rim and in the open each within 0.15 s px, with the arrow, the magnifier, the clock and
    // the rim around: nothing else is taken for a dot (a touching pair may drop).
    [Theory]
    [InlineData(1.0)]
    [InlineData(1.25)]
    [InlineData(1.5)]
    public void The_Monsters_Dots_Are_Found_And_Nothing_Else(double f)
    {
        var (bgra, w, h) = Grab(Scene(Width, Height, DiscX, DiscY, Dots, seed: 3).Bgra, f);
        var disc = MinimapFit.FindDisc(bgra, w, h)!.Value;
        var found = MinimapFit.FindDots(bgra, w, h, disc, MinimapFit.FindPanel(bgra, w, h, disc));

        var truth = Dots.Select(d => new Point(At(d.X, f), At(d.Y, f))).ToArray();
        foreach (var i in (int[])[0, 1, 2, 3, 6, 7])
            Assert.True(found.Count > 0 && found.Min(q => Distance(q, truth[i])) <= 0.15 * f, $"x{f}: dot {i} not found ({found.Count} found)");
        Assert.All(found, q => Assert.True(truth.Min(t => Distance(q, t)) <= 1.0, $"x{f}: false dot {q}"));
    }

    // A grab cut 20 px above the bottom line: the top line mirrored about the disc gives it within 1 px. A grab of the title
    // bar only holds no disc.
    [Theory]
    [InlineData(1.0)]
    [InlineData(1.25)]
    [InlineData(1.5)]
    public void A_Grab_Cut_Through_The_Panel_Mirrors_The_Lost_Line(double f)
    {
        var (scene, lines) = Scene(Width, Height, DiscX, DiscY, Dots, seed: 3);
        var (bgra, w, h) = Grab(scene, f);

        var cut = (int)(At(lines.Bottom, f) - 20 * f);
        var top = bgra.AsSpan(0, w * cut * 4);
        var panel = MinimapFit.FindPanel(top, w, cut, MinimapFit.FindDisc(top, w, cut)!.Value);
        Assert.True(panel is { Mirrored: true } p && Math.Abs(p.Bottom - At(lines.Bottom, f)) <= 1.0, $"x{f}: {panel}");

        var strip = (int)(At(lines.Top, f) - 2 * f);
        Assert.Null(MinimapFit.FindDisc(bgra.AsSpan(0, w * strip * 4), w, strip));
    }

    // The zoom on numbers: the minimap at its default zoom and zoomed in 1.6 times, at UI scale 1 and 1.5; the dots 0.85 s px
    // above their monsters with 0.15 s px of noise; 3 monsters without a dot, 2 dots hidden, 2 strays: px per metre within
    // 0.5 %. Monsters scrambled, or only 3 dots: refused.
    [Theory]
    [InlineData(1.0, 1.0)]
    [InlineData(1.0, 1.5)]
    [InlineData(1.6, 1.0)]
    [InlineData(1.6, 1.5)]
    public void FitScale_Measures_The_Zoom_And_Refuses_A_Wrong_Match(double zoom, double s)
    {
        var random = new Random(7);
        var k = 350 / 299d * s * zoom;
        var (x, y) = (240.4 * s, 175.7 * s);
        List<(double East, double South)> monsters = [.. Enumerable.Range(0, 16).Select(_ => (East: Uniform(random, -55, 55), South: Uniform(random, -55, 55)))
            .Where(static m => double.Hypot(m.East, m.South) <= 60)];
        List<Point> dots = [.. monsters.Skip(3).Select(m => new Point(x + 0.06 * s + k * m.East + Normal(random, 0.15 * s), y - 0.85 * s + k * m.South + Normal(random, 0.15 * s)))];
        dots = [.. dots.SkipLast(2), new(x + 33 * s, y - 47 * s), new(x - 61 * s, y + 20 * s)];

        var fit = MinimapFit.FitScale(dots, x, y, monsters, 350 / 299d * s, s);
        Assert.True(fit is { } found && Math.Abs(found.K / k - 1) < 0.005 && found.Pairs >= monsters.Count - 5, $"{fit} against k {k}, {monsters.Count} monsters");

        List<(double East, double South)> scrambled = [.. monsters.Zip(Enumerable.Reverse(monsters), static (a, b) => (a.East, b.South))];
        Assert.Null(MinimapFit.FitScale(dots, x, y, scrambled, 350 / 299d * s, s));
        Assert.Null(MinimapFit.FitScale(dots[..3], x, y, monsters, 350 / 299d * s, s));
    }

    // The body between the lines of 128.png and 136.png (the small panel, 350 x 233 px) at 100, 125 and 150 % display scale:
    // as wide and high as line to line in whole DIP, its middle 0.4 px right of and above theirs, where the dots centre.
    [Theory]
    [InlineData(12, 21, 362, 254, 1.0, 13, 21, 350, 233)]
    [InlineData(12, 21, 362, 254, 1.25, 13, 21, 280, 186)]
    [InlineData(12, 21, 362, 254, 1.5, 13, 21, 233, 155)]
    [InlineData(9, 36, 359, 269, 1.0, 10, 36, 350, 233)]
    [InlineData(9, 36, 359, 269, 1.25, 10, 36, 280, 186)]
    [InlineData(9, 36, 359, 269, 1.5, 10, 36, 233, 155)]
    public void Snap_Lays_The_Body_Between_The_Lines(int left, int top, int right, int bottom, double scaling, int x, int y, int width, int height) =>
        Assert.Equal((new PixelPoint(x, y), width, height), MinimapFit.Snap(new MinimapLines(left, top, right, bottom), scaling));

    // Without monsters (no fresh position): the body over the map area wherever the grab lies on the screen, the minimap's
    // default zoom, 299 m, stretch 100 / 100, no dots; at 150 % too, where whole DIP leave the body half a px short. In a
    // dungeon Fit is given its default, 200 m: the same but for that zoom.
    [Theory]
    [InlineData(1.0)]
    [InlineData(1.25)]
    [InlineData(1.5)]
    public void Fit_Without_Monsters_Takes_The_Default_Zoom(double f)
    {
        var (scene, lines) = Scene(Width, Height, DiscX, DiscY);
        var (bgra, w, h) = Grab(scene, f);

        var fit = MinimapFit.Fit(bgra, new PixelRect(-300, 50, w, h), f, []);

        Assert.NotNull(fit);
        var (corner, width, height) = MinimapFit.Snap(new MinimapLines(At(lines.Left, f) - 300, At(lines.Top, f) + 50, At(lines.Right, f) - 300, At(lines.Bottom, f) + 50), f);
        Assert.True(Math.Abs(fit.Value.Corner.X - corner.X) <= 1 && Math.Abs(fit.Value.Corner.Y - corner.Y) <= 1, $"x{f}: {fit} against {corner}");
        Assert.True(Math.Abs(fit.Value.Width - width) <= 1 && Math.Abs(fit.Value.Height - height) <= 1, $"x{f}: {fit} against {width} x {height}");
        Assert.Equal((new MapScale(299, 100, 100), 0), (fit.Value.Scale, fit.Value.Dots));
        Assert.Equal(fit.Value with { Scale = new MapScale(200, 100, 100) }, MinimapFit.Fit(bgra, new PixelRect(-300, 50, w, h), f, [], MinimapFit.DungeonMetersAcross));
    }

    // A dungeon's minimap zoomed in to its second step, 100 m across: measured on the dots with the dungeons' default zoom
    // (200 m), as the scan goes from half to twice its px per metre (400 m to 100 m); with the open world's, Fit's own
    // default, whose scan ends at 150 m, no dot matches and it takes 299 m.
    [Fact]
    public void Fit_In_A_Dungeon_Measures_Its_Second_Zoom_Step()
    {
        var (monsters, dots) = Monsters(100);
        var bgra = Scene(Width, Height, DiscX, DiscY, dots, seed: 5).Bgra;
        var area = new PixelRect(0, 0, Width, Height);

        var fit = MinimapFit.Fit(bgra, area, 1, monsters, MinimapFit.DungeonMetersAcross);

        Assert.True(fit is { Dots: >= 8 } found && Math.Abs(found.Scale.MetersAcross - 100) <= 1 && found.Scale is { StretchXPercent: 100, StretchYPercent: 100 }, $"{fit}");
        var open = MinimapFit.Fit(bgra, area, 1, monsters);
        Assert.True(open is { Dots: 0, Scale.MetersAcross: 299 }, $"{open}");
    }

    // With monsters around: the zoom measured on their dots (2 of them hidden, a stray dot without a monster), the minimap
    // zoomed in to 150 m across at UI scale 1, and at its default zoom at 125 %.
    [Theory]
    [InlineData(150, 1.0)]
    [InlineData(299, 1.25)]
    public void Fit_Measures_The_Zoom_On_The_Dots(int metersAcross, double f)
    {
        var (monsters, dots) = Monsters(metersAcross);
        var (bgra, w, h) = Grab(Scene(Width, Height, DiscX, DiscY, dots, seed: 5).Bgra, f);

        var fit = MinimapFit.Fit(bgra, new PixelRect(0, 0, w, h), f, monsters);

        Assert.True(fit is { Dots: >= 8 } found && Math.Abs(found.Scale.MetersAcross - metersAcross) <= 1 && found.Scale is { StretchXPercent: 100, StretchYPercent: 100 },
            $"x{f}: {fit}");
    }

    // No minimap: noise, a panel cut by the grab's edge (all of it must be in sight), a black grab.
    [Fact]
    public void Fit_Finds_Nothing_Without_A_Whole_Minimap()
    {
        var noise = new byte[400 * 300 * 4];
        new Random(5).NextBytes(noise);
        Assert.Null(MinimapFit.Fit(noise, new PixelRect(0, 0, 400, 300), 1, []));

        var (scene, lines) = Scene(Width, Height, DiscX, DiscY);
        var cut = (int)(lines.Bottom - 20);
        Assert.Null(MinimapFit.Fit(scene[..(Width * cut * 4)], new PixelRect(0, 0, Width, cut), 1, []));

        Assert.Null(MinimapFit.Fit(new byte[400 * 300 * 4], new PixelRect(0, 0, 400, 300), 1, []));
    }

    // A crowd all round your disc hides its rim (as in Black Claw Village, 2 Dec 2026): FindDisc sees no disc, yet Fit lays
    // the body over the frame lines as with it, their disc (FindDiscByPanel) within 1 px and its UI scale within 1 %. The
    // same grab cut 20 px above the bottom line (three lines): nothing.
    [Theory]
    [InlineData(1.0)]
    [InlineData(1.25)]
    [InlineData(1.5)]
    public void A_Crowd_On_The_Disc_Leaves_The_Frame_Lines(double f)
    {
        var (scene, lines) = Scene(Width, Height, DiscX, DiscY, RimCrowd, seed: 3);
        var (bgra, w, h) = Grab(scene, f);
        Assert.Null(MinimapFit.FindDisc(bgra, w, h));

        OnTheLines(MinimapFit.Fit(bgra, new PixelRect(0, 0, w, h), f, []), lines, f);
        var disc = MinimapFit.FindDiscByPanel(bgra, w, h);
        Assert.True(disc is { } d && double.Hypot(d.X - At(DiscX, f), d.Y - At(DiscY, f)) <= 1 && Math.Abs(d.UiScale / f - 1) < 0.01, $"x{f}: {disc}");

        var cut = (int)(At(lines.Bottom, f) - 20 * f);
        Assert.Null(MinimapFit.Fit(bgra[..(w * cut * 4)], new PixelRect(0, 0, w, cut), f, []));
    }

    // The four frame lines without your disc in their middle (no disc, no wedge; the arrow and the rest as ever) are no
    // minimap.
    [Theory]
    [InlineData(1.0)]
    [InlineData(1.25)]
    [InlineData(1.5)]
    public void Four_Frame_Lines_Without_Your_Disc_Are_No_Minimap(double f)
    {
        var (bgra, w, h) = Grab(Scene(Width, Height, DiscX, DiscY, discRadius: 0).Bgra, f);
        Assert.Null(MinimapFit.Fit(bgra, new PixelRect(0, 0, w, h), f, []));
    }

    // A window as wide for its height as the small panel (210 x 140 px, a 1-px light border, dark inside) beside the minimap
    // whose rim the crowd hides: the body goes over the minimap, not over the window, whose four lines alone pass for one.
    [Theory]
    [InlineData(1.0)]
    [InlineData(1.25)]
    [InlineData(1.5)]
    public void A_Window_Of_The_Minimaps_Shape_Beside_It_Is_Not_Taken(double f)
    {
        const int Wide = 900;
        var (scene, lines) = Scene(Wide, Height, DiscX, DiscY, RimCrowd, seed: 3);
        for (var y = 100; y <= 240; y++)
        {
            for (var x = 560; x <= 770; x++)
            {
                var i = 4 * (y * Wide + x);
                (scene[i], scene[i + 1], scene[i + 2]) = x is 560 or 770 || y is 100 or 240 ? ((byte)158, (byte)153, (byte)150)
                    : ((byte)(scene[i] * 0.4), (byte)(scene[i + 1] * 0.4), (byte)(scene[i + 2] * 0.4));
            }
        }

        var (bgra, w, h) = f == 1.0 ? (scene, Wide, Height) : Scaled(scene, Wide, Height, f);
        OnTheLines(MinimapFit.Fit(bgra, new PixelRect(0, 0, w, h), f, []), lines, f);
    }

    // 40 monsters round you (14 of them 0.7-1.3 disc radii out, the rest 0.6-2.5): FindDisc takes a circle through their
    // dots over 1 px off, about which a line comes out mirrored (both checked first). On a bright map (seed 13) the circle
    // is 2.9 px off and 9 % small, the left and top lines 2.4 and 5.4 px off, a panel of neither size; on a dark one (seed
    // 22) 1.3 px off, a panel of the right size, its right line 2.5 px off all the same. Fit takes the frame lines on their
    // own instead.
    [Theory]
    [InlineData(13, true)]
    [InlineData(22, false)]
    public void A_Circle_Through_The_Crowd_Gives_Way_To_The_Frame_Lines(int seed, bool brightMap)
    {
        var random = new Random(seed);
        List<Point> dots = [];
        for (var i = 0; i < 40; i++)
        {
            var angle = random.NextDouble() * 2 * Math.PI;
            var d = i < 14 ? 0.7 + 0.6 * random.NextDouble() : 0.6 + 1.9 * random.NextDouble();
            dots.Add(new Point(DiscX + d * MinimapFit.DiscRadius * Math.Cos(angle), DiscY + d * MinimapFit.DiscRadius * Math.Sin(angle)));
        }

        var (scene, lines) = Scene(Width, Height, DiscX, DiscY, dots, brightMap: brightMap, seed: seed);
        Assert.True(MinimapFit.FindDisc(scene, Width, Height) is { } disc && double.Hypot(disc.X - DiscX, disc.Y - DiscY) > 1
            && MinimapFit.FindPanel(scene, Width, Height, disc) is { Mirrored: true }, "FindDisc and FindPanel are right here: nothing to test");
        OnTheLines(MinimapFit.Fit(scene, new PixelRect(0, 0, Width, Height), 1, []), lines, 1);
    }

    // A round icon in a box beside the minimap whose rim the crowd hides (a quest marker in its frame): FindDisc takes the
    // icon and FindPanel the box's four lines about it (both checked first), a panel of neither of the minimap's sizes at
    // the icon's scale. Fit takes the frame lines on their own instead, not the box.
    [Theory]
    [InlineData(1.0)]
    [InlineData(1.25)]
    [InlineData(1.5)]
    public void A_Round_Icon_In_A_Box_Gives_Way_To_The_Frame_Lines(double f)
    {
        const int Wide = 900;
        var (scene, lines) = Scene(Wide, Height, DiscX, DiscY, RimCrowd, seed: 3);
        // The box 200 x 150 px, a 1-px light border, dark inside; the icon's white rim 26 px round a dark middle, its centre
        // 0.34 px right of and below the box's middle, as your disc's is of the minimap's.
        for (var y = 95; y <= 245; y++)
        {
            for (var x = 590; x <= 790; x++)
            {
                var (i, rho) = (4 * (y * Wide + x), double.Hypot(x - 690.34, y - 170.34));
                (scene[i], scene[i + 1], scene[i + 2]) = x is 590 or 790 || y is 95 or 245 ? ((byte)158, (byte)153, (byte)150)
                    : Math.Abs(rho - 26) <= 1 ? ((byte)242, (byte)245, (byte)245)
                    : rho < 26 ? ((byte)48, (byte)44, (byte)38)
                    : ((byte)(scene[i] * 0.4), (byte)(scene[i + 1] * 0.4), (byte)(scene[i + 2] * 0.4));
            }
        }

        var (bgra, w, h) = f == 1.0 ? (scene, Wide, Height) : Scaled(scene, Wide, Height, f);
        Assert.True(MinimapFit.FindDisc(bgra, w, h) is { } icon && icon.X > At(590, f) && MinimapFit.FindPanel(bgra, w, h, icon) is { Mirrored: false },
            $"x{f}: no icon in its box: nothing to test");
        OnTheLines(MinimapFit.Fit(bgra, new PixelRect(0, 0, w, h), f, []), lines, f);
    }

    // 136.png's overlay (our calibration rectangle, its sides 6.5 px inside the side lines) round the minimap whose rim the
    // crowd hides (checked first): the left frame line, the rectangle's right side and the top and bottom lines come back
    // about the disc they predict, but 2 % narrower for their height than the panel. Fit takes the frame lines, not those
    // 6.5 px narrower.
    [Fact]
    public void A_Rectangle_Inside_The_Frame_Lines_Does_Not_Pass_For_Them()
    {
        var (scene, lines) = Scene(Width, Height, DiscX, DiscY, RimCrowd, overlay: "136", seed: 4);
        Assert.Null(MinimapFit.FindDisc(scene, Width, Height));
        OnTheLines(MinimapFit.Fit(scene, new PixelRect(0, 0, Width, Height), 1, []), lines, 1);
    }

    // Random bytes the size of a 1920 x 1080 screen: no minimap, and Fit says so in well under 2 s (0.1-0.2 s here; the best
    // of three, as a busy machine may slow one). FindDiscByPanel tries the 16 strongest side lines a band and the 32 likeliest
    // pairs: without those caps it takes 8 s here, all that time with the button grey.
    [Fact]
    public void Fit_Gives_Up_On_A_Screen_Of_Noise_In_Time()
    {
        var noise = new byte[1920 * 1080 * 4];
        new Random(5).NextBytes(noise);
        var best = double.MaxValue;
        for (var i = 0; i < 3 && best >= 2; i++)
        {
            var watch = Stopwatch.StartNew();
            Assert.Null(MinimapFit.Fit(noise, new PixelRect(0, 0, 1920, 1080), 1, []));
            best = Math.Min(best, watch.Elapsed.TotalSeconds);
        }

        Assert.True(best < 2, $"{best:F1} s");
    }

    // The minimap flush with the grab's edge, as when the game draws it at the screen's edge (the grab is cut to the
    // screen): its four lines on the grab's first and last rows and columns are found where they are, not mirrored, and Fit
    // takes them, also with the disc over its 30.55 px (a hair over in 3 of the 5 screenshots), where a line's centre comes
    // out a hair beyond its pixel: here all four 0.03-0.04 px beyond, checked first, so the test can't pass without that.
    [Fact]
    public void Lines_On_The_Grabs_Edge_Are_In_Sight()
    {
        var (scene, lines) = Scene(Width, Height, DiscX, DiscY, discRadius: 33);
        var area = new PixelRect((int)lines.Left, (int)lines.Top, (int)(lines.Right - lines.Left) + 1, (int)(lines.Bottom - lines.Top) + 1);
        var crop = Crop(scene, area);

        var panel = MinimapFit.FindPanel(crop, area.Width, area.Height, MinimapFit.FindDisc(crop, area.Width, area.Height)!.Value);
        Assert.True(panel is { Mirrored: false } p && p.Left is < 0 and >= -1 && p.Top is < 0 and >= -1 && p.Right - (area.Width - 1) is > 0 and <= 1
            && p.Bottom - (area.Height - 1) is > 0 and <= 1, $"{panel}");
        Assert.True(MinimapFit.Fit(crop, area, 1, []) is { Width: 350, Height: 233 }, $"Fit refused the lines of {panel}");
    }

    // A small body beside the minimap's middle: its grab, cut close round the disc, leaves out the side lines, and the disc's
    // own fill passes the line test on the rows left, pairing into a "panel" about the disc's size (checked first; a
    // minimap's map area is 7.6 disc radii across or more): refused.
    [Fact]
    public void Fit_Refuses_A_Panel_About_The_Discs_Size()
    {
        var area = new PixelRect(100, 46, 160, 160);
        var crop = Crop(Scene(Width, Height, DiscX, DiscY, seed: 3).Bgra, area);
        Assert.True(MinimapFit.FindDisc(crop, area.Width, area.Height) is { } disc && MinimapFit.FindPanel(crop, area.Width, area.Height, disc) is { } fake
            && Math.Min(fake.Right - fake.Left, fake.Bottom - fake.Top) < 4 * disc.Radius, "no panel about the disc's size to refuse");
        Assert.Null(MinimapFit.Fit(crop, area, 1, []));
    }

    // Monsters along one row (south within 4 m of each other) leave the up-down scale loose: refused. Every dot 1.3 px
    // sideways of its monster (a turn no zoom or centre takes up; an rms over the 1 px trusted): refused; the same dots
    // without the turn: trusted.
    [Fact]
    public void FitScale_Refuses_A_Row_And_Dots_Off_Their_Monsters()
    {
        var random = new Random(3);
        var k = 350 / 299d;
        var (x, y) = (240.4, 175.7);
        List<(double East, double South)> row = [.. Enumerable.Range(0, 8).Select(i => (East: -40 + 11.0 * i, South: 2 + 4 * random.NextDouble()))];
        Assert.Null(MinimapFit.FitScale([.. row.Select(m => new Point(x + 0.06 + k * m.East, y - 0.85 + k * m.South))], x, y, row, k, 1));

        List<(double East, double South)> ring = [.. Enumerable.Range(0, 8).Select(i => (East: 30 * Math.Cos(i * Math.PI / 4), South: 30 * Math.Sin(i * Math.PI / 4)))];
        List<Point> turned = [.. ring.Select((m, i) => new Point(x + 0.06 + k * m.East - 1.3 * Math.Sin(i * Math.PI / 4), y - 0.85 + k * m.South + 1.3 * Math.Cos(i * Math.PI / 4)))];
        Assert.Null(MinimapFit.FitScale(turned, x, y, ring, k, 1));
        Assert.True(MinimapFit.FitScale([.. ring.Select(m => new Point(x + 0.06 + k * m.East, y - 0.85 + k * m.South))], x, y, ring, k, 1) is { Pairs: 8 });
    }

    // Lines at part pixels, 232.7 px apart up-down: 233 DIP, rounded, not cut.
    [Fact]
    public void Snap_Rounds_The_Size() =>
        Assert.Equal((new PixelPoint(13, 21), 350, 233), MinimapFit.Snap(new MinimapLines(12.3, 21.5, 362.6, 254.2), 1.0));

    // A game panel as wide as the minimap hanging under it (its side lines go on down) and a busy row 35 px under the
    // bottom line, where the title bar's top border mirrors about your disc, on 7 of the 10 corner columns: the frame lines
    // (on all of them) win over that wider pair, which would make the body 70 px too tall.
    [Theory]
    [InlineData(1.0)]
    [InlineData(1.25)]
    [InlineData(1.5)]
    public void A_Busy_Row_Under_The_Panel_Does_Not_Pair_With_The_Title_Bar(double f)
    {
        var (scene, lines) = Scene(Width, Height, DiscX, DiscY);
        var (l, r, b) = ((int)lines.Left, (int)lines.Right, (int)lines.Bottom);
        IEnumerable<(int X, int Y)> light = [.. Enumerable.Range(b + 1, 40).SelectMany(y => (int[])[l, r], (y, x) => (x, y)),
            .. ((int[])[l + 2, l + 3, l + 6, r - 6, r - 5, r - 3, r - 2]).Select(x => (x, b + 35))];
        foreach (var (x, y) in light)
        {
            var i = 4 * (y * Width + x);
            (scene[i], scene[i + 1], scene[i + 2]) = ((byte)Math.Min(scene[i] + 22, 255), (byte)Math.Min(scene[i + 1] + 20, 255), (byte)Math.Min(scene[i + 2] + 18, 255));
        }

        var (bgra, w, h) = Grab(scene, f);
        var fit = MinimapFit.Fit(bgra, new PixelRect(0, 0, w, h), f, []);
        var (corner, width, height) = MinimapFit.Snap(new MinimapLines(At(lines.Left, f), At(lines.Top, f), At(lines.Right, f), At(lines.Bottom, f)), f);
        Assert.True(fit is { } found && Math.Abs(found.Height - height) <= 1 && Math.Abs(found.Corner.Y - corner.Y) <= 1, $"x{f}: {fit} against {corner}, {width} x {height}");
    }

    // A disc whose rows miss the grab (not one found in it) leaves an empty sample: no panel, and no exception.
    [Fact]
    public void FindPanel_Without_Rows_Finds_Nothing() =>
        Assert.Null(MinimapFit.FindPanel(Scene(Width, Height, DiscX, DiscY).Bgra, Width, Height, new MinimapDisc(100, -500, MinimapFit.DiscRadius)));

    // synth.py's scene(): a grab of the game's minimap at UI scale 1 as the game draws it, 4 x 4 supersampled and averaged
    // (anti-aliased like the game); BGRA rows top-down. The frame lines are centred at the disc's centre - (0.4, 0.4) -+ the
    // panel / 2 (cx at x.4 and cy at y.9 put them on whole pixels as the game draws them at 100 %, x.9 / y.4 across two
    // pixels): the game's world outside (dark or bright value noise), the panel's map (dark or bright), a 15 px vignette
    // inside each frame line (x0.80 at the line), the 1-px lines = the vignetted map + (18, 20, 22), the side lines going on
    // up through the title bar, a 1-px shadow outside (x0.7), the dark title bar (35 px, a top border, white strokes), the
    // player disc (a cream fill, the white rim r 30.55 or discRadius but across a 113 deg wedge, the lighter wedge, a white
    // arrow), teal range rings, the monsters' dots (white core 3.5, white to the rim over 3.5-4.5, the rim (60, 62, 60) to
    // 5.5, faded out by 6.0), the white magnifier ring (top right), the clock's digits (bottom right) and, if asked, our own
    // overlay on top as in the screenshots that show it (the live grab leaves our frame out; other overlays may be there):
    // "136" the calibration rectangle (1.5 px white on 3.5 px dark; left and right 6.5 px inside the side lines, its top
    // 2.5 px ABOVE the top line, its bottom 9.5 px inside), the frame's borders 35 px above and 34 px below the panel across
    // the grab, and the rows' panel (dark, see-through, a light border) over the bottom line from 4 px above it; "135" the
    // hint panel (dark x0.35, a light border 3 px above the top line, 5 px inside the side lines, 56 px tall). Its own random
    // textures (not numpy's): the same kind of scene, not the same pixels.
    internal static (byte[] Bgra, MinimapLines Lines) Scene(int w, int h, double cx, double cy, IReadOnlyList<Point>? dots = null, bool brightOutside = false,
        bool brightMap = false, string? overlay = null, int seed = 1, double panelWidth = 350, double panelHeight = 233, double discRadius = MinimapFit.DiscRadius)
    {
        const int Ss = 4;
        var random = new Random(seed);
        var outside = Noise(brightOutside ? new Rgb(160, 135, 150) : new Rgb(70, 90, 45), 35, 9);
        var texture = Noise(brightMap ? new Rgb(190, 175, 130) : new Rgb(110, 115, 95), 40, 14);
        var (l, t) = (cx - 0.4 - panelWidth / 2, cy - 0.4 - panelHeight / 2);
        var (r, b) = (l + panelWidth, t + panelHeight);
        var sums = new double[w * h * 3];
        for (var j = 0; j < h * Ss; j++)
        {
            var y = (j + 0.5) / Ss - 0.5;
            for (var i = 0; i < w * Ss; i++)
            {
                var x = (i + 0.5) / Ss - 0.5;
                var c = Pixel(x, y);
                var at = (j / Ss * w + i / Ss) * 3;
                sums[at] += Math.Clamp(c.R, 0, 255);
                sums[at + 1] += Math.Clamp(c.G, 0, 255);
                sums[at + 2] += Math.Clamp(c.B, 0, 255);
            }
        }

        var bgra = new byte[w * h * 4];
        for (var p = 0; p < w * h; p++)
        {
            (bgra[4 * p], bgra[4 * p + 1], bgra[4 * p + 2], bgra[4 * p + 3]) =
                ((byte)Math.Round(sums[3 * p + 2] / (Ss * Ss)), (byte)Math.Round(sums[3 * p + 1] / (Ss * Ss)), (byte)Math.Round(sums[3 * p] / (Ss * Ss)), 255);
        }

        return (bgra, new MinimapLines(l, t, r, b));

        Rgb Pixel(double x, double y)
        {
            var inside = x > l - 0.5 && x < r + 0.5 && y > t - 0.5 && y < b + 0.5;
            var dist = Math.Min(Math.Min(x - l, r - x), Math.Min(y - t, b - y));
            var c = inside ? texture(x, y) * (0.80 + 0.20 * Math.Clamp(dist / 15, 0, 1)) : outside(x, y);
            var title = x > l && x < r && y < t - 0.5 && y > t - 35;
            if (title)
                c = new(20, 25, 27);
            if (x > l && x < r && Math.Abs(y - (t - 35)) <= 0.5)
                c = new(55, 56, 54);
            for (var i = 0; i < 9; i++)
            {
                // The title's "letters".
                var lx = l + 14 + 11 * i;
                if (x > lx && x < lx + 2 && y > t - 26 && y < t - 12 || x > lx && x < lx + 7 && y > t - 20 && y < t - 18)
                    c = new(245, 245, 245);
            }

            if (!inside && !title && dist > -1.5 && dist <= -0.5)
                c *= 0.7;
            if ((Math.Abs(x - l) <= 0.5 || Math.Abs(x - r) <= 0.5) && y > t - 35 && y < b + 0.5 || (Math.Abs(y - t) <= 0.5 || Math.Abs(y - b) <= 0.5) && x > l - 0.5 && x < r + 0.5)
                c += new Rgb(18, 20, 22);
            var rho = double.Hypot(x - cx, y - cy);
            foreach (var ring in Rings)
            {
                if (Math.Abs(rho - ring) <= 0.5 && inside)
                    c = c * 0.5 + new Rgb(80, 200, 190) * 0.5;
            }

            if (rho < 4 * discRadius)
            {
                // The wedge centred 9 deg right of up.
                var angle = (Math.Atan2(x - cx, -(y - cy)) * (180 / Math.PI) - 9.0 + 180) % 360;
                var wedge = Math.Abs((angle < 0 ? angle + 360 : angle) - 180) <= 56.5;
                if (wedge && rho > discRadius && inside)
                    c = c * 0.6 + new Rgb(250, 240, 215) * 0.4;
                if (rho < discRadius + (wedge ? 0.8 : 0))
                {
                    var fill = Math.Pow(Math.Clamp(rho / discRadius, 0, 1), 2);
                    c = new Rgb(140, 128, 100) * (1 - fill) + new Rgb(233, 211, 166) * fill;
                }

                if (Math.Abs(rho - discRadius) <= 0.8 && !wedge)
                    c = new(250, 248, 246);
            }

            if (y - cy > -9 && y - cy < 5 && Math.Abs(x - cx) < (y - cy + 9) * 0.55 && !(y - cy > 0 && Math.Abs(x - cx) < (y - cy) * 0.9))
                c = new(235, 240, 252);
            if (Math.Abs(double.Hypot(x - (r - 18), y - (t + 18)) - 7) <= 0.75)
                c = new(235, 235, 235);
            for (var i = 0; i < 4; i++)
            {
                // The clock's digits.
                var dx = r - 60 + 9 * i;
                if (x > dx && x < dx + 1.5 && y > b - 20 && y < b - 9)
                    c = new(240, 240, 240);
            }

            if (overlay == "136")
            {
                var (rx0, rx1, ry0, ry1) = (l + 6.5, r - 6.5, t - 2.5, b - 9.5);
                var e = Math.Min(Math.Min(Math.Abs(x - rx0), Math.Abs(x - rx1)), Math.Min(Math.Abs(y - ry0), Math.Abs(y - ry1)));
                var box = x > rx0 - 2 && x < rx1 + 2 && y > ry0 - 2 && y < ry1 + 2;
                if (box && e <= 1.75)
                    c = new(30, 34, 32);
                if (box && e <= 0.75)
                    c = new(198, 199, 200);
                if (Math.Abs(y - (t - 35)) <= 0.5 || Math.Abs(y - (b + 34)) <= 0.5)
                    c = new(110, 112, 115);
                c = PanelBox(c, x, y, l + 5, b - 4, r - 8, h + 5);
            }
            else if (overlay == "135")
            {
                c = PanelBox(c, x, y, l + 5, t - 3, r - 5, t + 53);
            }

            foreach (var dot in dots ?? [])
            {
                var rr = double.Hypot(x - dot.X, y - dot.Y);
                if (rr > 6)
                    continue;

                var a = Math.Clamp(rr - 3.5, 0, 1);
                var core = new Rgb(255, 255, 255) * (1 - a) + new Rgb(60, 62, 60) * a;
                var fade = Math.Clamp((rr - 5.5) / 0.5, 0, 1);
                c = core * (1 - fade) + c * fade;
            }

            return c;
        }

        // A dark see-through panel with a 1-px light border.
        static Rgb PanelBox(Rgb c, double x, double y, double x0, double y0, double x1, double y1)
        {
            if (!(x > x0 - 0.5 && x < x1 + 0.5 && y > y0 - 0.5 && y < y1 + 0.5))
                return c;

            return x > x0 + 0.5 && x < x1 - 0.5 && y > y0 + 0.5 && y < y1 - 0.5 ? c * 0.35 : new Rgb(105, 106, 111);
        }

        // Value noise (bilinear between random values every `cell` px), mostly brightness, a little hue. The grid is turned
        // by 27 deg: an upright one gives long straight edges at the same rows in both corners, which real maps don't have.
        Func<double, double, Rgb> Noise(Rgb basis, double amplitude, double cell)
        {
            var n = (int)(1.5 * Math.Max(w, h) / cell) + 4;
            var grey = Enumerable.Range(0, n * n).Select(_ => random.NextDouble() * 2 - 1).ToArray();
            var grid = Enumerable.Range(0, n * n * 3).Select(i => grey[i / 3] + 0.25 * (random.NextDouble() * 2 - 1)).ToArray();
            var (cos, sin) = (Math.Cos(27 * Math.PI / 180), Math.Sin(27 * Math.PI / 180));
            return (x, y) =>
            {
                var (gx, gy) = ((x * cos - y * sin) / cell + n / 3.0, (x * sin + y * cos) / cell + 1);
                var (x0, y0) = ((int)Math.Floor(gx), (int)Math.Floor(gy));
                var (fx, fy) = (gx - x0, gy - y0);
                return new Rgb(Value(0), Value(1), Value(2));

                double Value(int channel) => basis[channel] + amplitude * (grid[(y0 * n + x0) * 3 + channel] * (1 - fx) * (1 - fy) + grid[(y0 * n + x0 + 1) * 3 + channel] * fx * (1 - fy)
                    + grid[((y0 + 1) * n + x0) * 3 + channel] * (1 - fx) * fy + grid[((y0 + 1) * n + x0 + 1) * 3 + channel] * fx * fy);
            };
        }
    }

    // A bilinear resize by f (sizes rounded) as PIL's: x_src = (x + 0.5) / f - 0.5, held inside, rows first, each pass
    // rounded to bytes; for 125 % and 150 % stand-ins of the game's UI scale.
    internal static (byte[] Bgra, int W, int H) Scaled(byte[] bgra, int w, int h, double f)
    {
        var (w2, h2) = ((int)Math.Round(w * f), (int)Math.Round(h * f));
        var wide = new byte[w2 * h * 4];
        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w2; x++)
            {
                var (a, b, t) = Source(x, w, w2);
                for (var ch = 0; ch < 4; ch++)
                    wide[(y * w2 + x) * 4 + ch] = (byte)Math.Floor(bgra[(y * w + a) * 4 + ch] * (1 - t) + bgra[(y * w + b) * 4 + ch] * t + 0.5);
            }
        }

        var scaled = new byte[w2 * h2 * 4];
        for (var y = 0; y < h2; y++)
        {
            var (a, b, t) = Source(y, h, h2);
            for (var x = 0; x < w2 * 4; x++)
                scaled[y * w2 * 4 + x] = (byte)Math.Floor(wide[a * w2 * 4 + x] * (1 - t) + wide[b * w2 * 4 + x] * t + 0.5);
        }

        return (scaled, w2, h2);

        static (int A, int B, double T) Source(int x, int from, int to)
        {
            var at = Math.Clamp((x + 0.5) * from / to - 0.5, 0, from - 1);
            var a = (int)Math.Floor(at);
            return (a, Math.Min(a + 1, from - 1), at - a);
        }
    }

    // A grid of monsters (east and south of you) whose dots lie 42 and 84 px left and right of you and 21 and 61 px above and
    // below (jittered, well apart) with the minimap's zoom at metersAcross over its 350 px, the dots drawn 0.85 px above their
    // monster; 2 dots hidden and a stray dot without a monster.
    private static (List<MapMark> Monsters, List<Point> Dots) Monsters(int metersAcross)
    {
        var random = new Random(11);
        var k = 350d / metersAcross;
        var (monsters, dots) = (new List<MapMark>(), new List<Point>());
        foreach (var x in (int[])[-84, -42, 42, 84])
        {
            foreach (var y in (int[])[-61, -21, 21, 61])
            {
                var (east, south) = ((x + Uniform(random, -3, 3)) / k, (y + Uniform(random, -3, 3)) / k);
                monsters.Add(new MapMark(MapMarkKind.Monster, (float)east, (float)south));
                if (monsters.Count is not (3 or 10))
                    dots.Add(new Point(DiscX + 0.06 + k * east, DiscY - 0.85 + k * south));
            }
        }

        dots.Add(new Point(DiscX - 63, DiscY + 2));
        return (monsters, dots);
    }

    private static (byte[] Bgra, int W, int H) Grab(byte[] scene, double f) => f == 1.0 ? (scene, Width, Height) : Scaled(scene, Width, Height, f);

    // The part of a Width x Height scene under area.
    private static byte[] Crop(byte[] scene, PixelRect area)
    {
        var crop = new byte[area.Width * area.Height * 4];
        for (var y = 0; y < area.Height; y++)
            Array.Copy(scene, ((area.Y + y) * Width + area.X) * 4, crop, y * area.Width * 4, area.Width * 4);
        return crop;
    }

    // A UI-scale-1 position in the grab scaled by f.
    private static double At(double x, double f) => (x + 0.5) * f - 0.5;

    private static double LineError(MinimapLines found, MinimapLines lines, double f) =>
        new[] { found.Left - At(lines.Left, f), found.Top - At(lines.Top, f), found.Right - At(lines.Right, f), found.Bottom - At(lines.Bottom, f) }.Max(Math.Abs);

    // Fit's body within 1 px of where Snap lays it on the true lines (at UI scale 1; the grab scaled by f).
    private static void OnTheLines(MinimapFitResult? fit, MinimapLines lines, double f)
    {
        var (corner, width, height) = MinimapFit.Snap(new MinimapLines(At(lines.Left, f), At(lines.Top, f), At(lines.Right, f), At(lines.Bottom, f)), f);
        Assert.True(fit is { } found && Math.Abs(found.Corner.X - corner.X) <= 1 && Math.Abs(found.Corner.Y - corner.Y) <= 1 && Math.Abs(found.Width - width) <= 1
            && Math.Abs(found.Height - height) <= 1, $"x{f}: {fit} against {corner}, {width} x {height}");
    }

    private static double Distance(Point a, Point b) => double.Hypot(a.X - b.X, a.Y - b.Y);

    private static double Uniform(Random random, double from, double to) => from + (to - from) * random.NextDouble();

    private static double Normal(Random random, double sd) => sd * Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(2 * Math.PI * random.NextDouble());

    private readonly record struct Rgb(double R, double G, double B)
    {
        public double this[int channel] => channel switch { 0 => R, 1 => G, _ => B };

        public static Rgb operator *(Rgb c, double f) => new(c.R * f, c.G * f, c.B * f);

        public static Rgb operator +(Rgb a, Rgb b) => new(a.R + b.R, a.G + b.G, a.B + b.B);
    }
}
