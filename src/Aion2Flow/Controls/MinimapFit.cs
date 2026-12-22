using Avalonia;
using Cloris.Aion2Flow.ViewModels;

namespace Cloris.Aion2Flow.Controls;

// The player disc in a grab of the game's minimap: its centre (a pixel's centre at its integer index) and its white rim's
// radius, px. Every length on the minimap goes with the game's UI scale, the rim's radius over its 30.55 px at 100 %.
internal readonly record struct MinimapDisc(double X, double Y, double Radius)
{
    public double UiScale => Radius / MinimapFit.DiscRadius;
}

// The minimap's map area: the centres of its four 1-px frame lines (a pixel's centre at its integer index; in a grab or on
// the screen). Mirrored: one of them wasn't seen (off the grab or too faint) and lies mirrored about your disc.
internal readonly record struct MinimapLines(double Left, double Top, double Right, double Bottom, bool Mirrored = false);

// The minimap's zoom measured on its monsters' dots: px per metre, one for both axes (K) and each axis on its own (Kx, Ky:
// only to see the stretch, with a few dots they scatter by a few %); where you stand by the dots (X, Y: your disc's centre
// less the dots' lift of ~0.85 px); how many dots took part and how far they were off (rms px).
internal readonly record struct MinimapDotFit(double K, double Kx, double Ky, double X, double Y, int Pairs, double Rms);

// Where Fit to minimap lays the map frame (MapWindow): the body's top left corner on the screen (px) and its size in DIP,
// whole as the grip keeps it; the zoom and stretch; on how many dots the zoom was measured (0: the minimap's default zoom).
internal readonly record struct MinimapFitResult(PixelPoint Corner, int Width, int Height, MapScale Scale, int Dots);

// Fit to minimap without a window: MapWindow grabs the screen under its body and around it, this finds the game's minimap in
// the grab: the player disc first (FindDisc, the one shape always there and unique) and the frame lines around the map area
// paired symmetrically about it (FindPanel); where there is no disc, no panel about it, one with a lone line mirrored or one
// of neither of the minimap's two sizes (monsters' dots crowding your rim, as in Black Claw Village on 2 Dec 2026, hide it or
// pass for it), the four frame lines on their own and the disc they predict, checked on its rim (FindDiscByPanel); then the
// monsters' white dots on it (FindDots) and the zoom from those dots matched to the monsters in sight (FitScale). Fit puts it
// together and Snap lays the body over the map area. A 1:1 port of the vision lane's reference (minimap_fit.py, 2 Dec 2026:
// five screenshots at 100/125/150 % and synthetic grabs) with its thresholds; FindDiscByPanel came after it (b107).
// The grab: BGRA rows top-down; a pixel's centre at its integer index; lum = R + G + B (0-765), mn = the smallest of the
// three; every length goes with the UI scale s = the disc's radius / 30.55. Not found: null (no dots: an empty list).
internal static class MinimapFit
{
    // The minimap at the game's default zoom, the farthest of its three steps in the open world: 299 m across its width at
    // any panel size (Dranactus, Battlescar Mound; 1-2 Dec 2026), the same scale up-down; the other two aren't measured.
    internal const int DefaultMetersAcross = 299;

    // A dungeon's minimap at its farthest zoom, the first of only two steps there: about 200 m across, the second about
    // 100 m (Cradle of Nihility, 20 Dec 2026: the game's party markers at 2.86-2.95 px/m on the large panel's 582 px, ours
    // at 0.64-0.68 of that with 299 m; its second step doubled their distances).
    // ponytail: one dungeon measured, taken for all (WorkflowTriggerTracker.IsDungeon); a zoom per map if one differs.
    internal const int DungeonMetersAcross = 200;

    // The player disc's rim radius at the game's UI scale 1 (five screenshots: 30.44-30.68 px).
    internal const double DiscRadius = 30.55;

    // Your disc lies right of and below the middle between the frame lines: (0.4, 0.4) px at UI scale 1 (five screenshots:
    // +0.0 to +0.75, mostly 0.4).
    private const double DiscOffset = 0.4;

    // The minimap's two sizes: its map area between the frame lines at UI scale 1, px (the small panel in 126, 128, 135, 136,
    // 140 and 141.png, the large in 127.png). Width over height 1.50 and 1.06: the lines alone tell which, and the UI scale.
    private static readonly (double Width, double Height)[] Panels = [(350, 233), (582, 547)];

    // FindDiscByPanel: the 16 strongest side-line candidates a side in each band and the 32 pairs seen in the most bands (on
    // random noise thousands pair up: 153 s for a 4K grab without these caps); the rim of the disc the lines predict, or
    // monsters' white dots on it, seen on 24 of 360 rays (b107: windows and tables of lines shaped like the minimap 15 at
    // most, the minimap in a crowd 29 or more; anything from 20 to 30 gave the same).
    private const int BandCandidates = 16, PairsTried = 32, RimRaysMin = 24;

    // Where the minimap's dots centre, from the middle between its frame lines: (0.4, -0.4) px on both maps measured (your
    // disc 0.4 px right of and below it, the dots 0.85 px above your disc).
    // ponytail: measured on the small panel only; on the large one it may be a pixel off.
    private static readonly Vector DotsMiddle = new(0.4, -0.4);

    // FindDisc: the rim's radius from UI scale 0.52 to 2.1; white = every channel 200 or more (the rim, dots; the disc's cream
    // fill has 130-170); an edge = a Sobel magnitude of 240 or more on lum (a step of 60 or more).
    private const int RadiusMin = 16, RadiusMax = 64, White = 200, Edge = 240;

    // FindPanel. A frame line is the map under it darkened by a vignette (x0.77 at the edge, back to x1.0 ~15 px inside)
    // plus ~57 lum of light, so ~50 above its inner neighbour on any map; outside a 1-px shadow, then whatever the game
    // shows. Where the panel sits at a part pixel or the UI is scaled, line and shadow blend into 2-3 px and the line is no
    // brighter than a bright outside: only the inner drop is reliable. The test: the line pixel 15 above the pixel k inside
    // and 15 off the pixel k outside (it's thin, not a texture's edge), k = round(s) + 1; a line passes on half its sample;
    // a pair's middle within 1 s px of your disc - 0.4 s; candidates within 3.5 s px of each other collapse into one.
    private const int Drop = 15, Beyond = 15;
    private const double EvidenceMin = 0.5, PairTolerance = 1.0, Merge = 3.5;

    // FindDots: a core's pixels white as above (the core is 255, 255, 255, its edge ring ~165); the rim around it dark, its
    // darkest lum between 4 s and 6 s out 380 or less (seen 160-290), on 75 % of 32 rays (a touching neighbour or a pen may
    // cover the rest).
    private const int RimDark = 380;
    private const double RimShare = 0.75;

    // FitScale: a monster matches a dot within 3 s px while scanning (the dots sit ~0.9 s px above their monster), within
    // 1.5 s px once fitted; trusted with 4 pairs or more, an rms of 1 s px at most and none off by more than 2 s px.
    private const double MatchRadius = 3.0, RefitRadius = 1.5, MaxRms = 1.0, MaxResidual = 2.0;
    private const int MinPairs = 4;

    private const double RadiansPerDegree = Math.PI / 180, DegreesPerRadian = 180 / Math.PI;

    // The whole of Fit after the grab (area: where it lies on the screen, px; scaling: the window's render scaling): the
    // minimap in it, the body over its map area and the zoom from its dots matched to the monsters in sight (metres east and
    // south of you; none without a fresh position, which leaves the minimap's default zoom). The minimap: your disc first and
    // the frame lines about it; where there is no disc, no panel about it, a lone line mirrored (about a disc a pixel or two
    // off, twice that off) or a panel of neither of the minimap's two sizes, the four frame lines on their own if all four
    // are there, the disc they predict checked on its rim. Stretch 100 / 100: the dots only tell it to about +-1-2 %. Null
    // when the grab holds no minimap, or one not wholly in it (a line beyond the grab's edge pixels; one on them is in, its
    // centre may come out a hair beyond), or a "panel" under 4 disc radii across (in a grab cut close round the disc its fill
    // can pass for lines; a minimap's map area is 7.6 radii across or more). The default zoom: 299 m, a dungeon's 200 m
    // (DungeonMetersAcross), which the dots' scan goes by too (FitScale's k0).
    internal static MinimapFitResult? Fit(byte[] bgra, PixelRect area, double scaling, IReadOnlyList<MapMark> monsters,
        int defaultMetersAcross = DefaultMetersAcross)
    {
        var (w, h) = (area.Width, area.Height);
        var (found, lines) = (FindDisc(bgra, w, h), (MinimapLines?)null);
        if (found is { } first)
            lines = FindPanel(bgra, w, h, first);
        // No disc, no panel, a lone line mirrored or a panel of neither size at the disc's UI scale (a circle through
        // monsters' dots on your rim, a round icon taken for the disc): the frame lines alone instead, if all four are there.
        if ((lines is not { Mirrored: false } paired || !Sized(paired, found!.Value.UiScale)) && FindDiscByPanel(bgra, w, h) is { } byLines
            && FindPanel(bgra, w, h, byLines) is { } framed)
            (found, lines) = (byLines, framed);

        if (found is not { } disc || lines is not { } panel
            || panel.Left < -0.5 || panel.Top < -0.5 || panel.Right > w - 0.5 || panel.Bottom > h - 0.5
            || Math.Min(panel.Right - panel.Left, panel.Bottom - panel.Top) < 4 * disc.Radius)
            return null;

        var across = panel.Right - panel.Left;
        var (corner, width, height) = Snap(panel with { Left = panel.Left + area.X, Top = panel.Top + area.Y, Right = panel.Right + area.X, Bottom = panel.Bottom + area.Y }, scaling);
        // The body's own px: whole DIP at 150 % leave it half a px short of the lines, which the zoom makes up for.
        var bodyPixels = width * scaling;
        var (zoom, dots) = (defaultMetersAcross * bodyPixels / across, 0);
        if (monsters.Count > 0 && FitScale(FindDots(bgra, w, h, disc, panel), disc.X, disc.Y, [.. monsters.Select(static m => ((double)m.East, (double)m.South))],
                across / defaultMetersAcross, disc.UiScale) is { } fit)
            (zoom, dots) = (bodyPixels / fit.K, fit.Pairs);

        return new MinimapFitResult(corner, width, height, new MapScale(Math.Clamp((int)Math.Round(zoom), 50, 1_500), 100, 100), dots);
    }

    // The body over the map area between the lines (screen px): as wide and high as from line to line, in whole DIP as the
    // grip keeps them, its middle where the dots centre (a pixel's edges: the lines' middle +0.5).
    internal static (PixelPoint Corner, int Width, int Height) Snap(MinimapLines lines, double scaling)
    {
        var width = Math.Clamp((int)Math.Round((lines.Right - lines.Left) / scaling), 80, 2_000);
        var height = Math.Clamp((int)Math.Round((lines.Bottom - lines.Top) / scaling), 80, 2_000);
        var left = (lines.Left + lines.Right) / 2 + 0.5 + DotsMiddle.X - width * scaling / 2;
        var top = (lines.Top + lines.Bottom) / 2 + 0.5 + DotsMiddle.Y - height * scaling / 2;
        return (new PixelPoint((int)Math.Round(left), (int)Math.Round(top)), width, height);
    }

    // The player disc (cream fill, white rim 30.55 s px) anywhere in the grab, or null.
    internal static MinimapDisc? FindDisc(ReadOnlySpan<byte> bgra, int w, int h)
    {
        var (lum, mn) = Planes(bgra, w, h);
        // 1. White pixels on a strong edge (both edges of the rim; also dots, text, the wedge's lines: they vote elsewhere).
        var edges = new List<(int X, int Y, double Ux, double Uy, int Bin)>();
        for (var y = 1; y < h - 1; y++)
        {
            for (var x = 1; x < w - 1; x++)
            {
                var i = y * w + x;
                if (mn[i] < White)
                    continue;

                var gx = lum[i - w + 1] + 2 * lum[i + 1] + lum[i + w + 1] - (lum[i - w - 1] + 2 * lum[i - 1] + lum[i + w - 1]);
                var gy = lum[i + w - 1] + 2 * lum[i + w] + lum[i + w + 1] - (lum[i - w - 1] + 2 * lum[i - w] + lum[i - w + 1]);
                var squared = gx * gx + gy * gy;
                if (squared < Edge * Edge)
                    continue;

                var magnitude = Math.Sqrt(squared);
                var (ux, uy) = (gx / magnitude, gy / magnitude);
                var angle = Math.Atan2(uy, ux) * DegreesPerRadian % 180;
                if (angle < 0)
                    angle += 180;
                edges.Add((x, y, ux, uy, (int)Math.Floor(angle / 45) % 4));
            }
        }

        if (edges.Count < 20)
            return null;

        // 2. Each edge pixel votes along its gradient line, both ways, at every distance 16-64 (a radius-free centre Hough:
        //    all rim pixels' lines cross at the centre). One plane per gradient orientation (4 of 45 deg, direction ignored),
        //    so a peak needs edges facing every way: a row of title text piles up votes from its vertical strokes only.
        // ponytail: ushort holds it: an edge pixel votes at most twice into one place and only those within 64 px reach it.
        var plane = w * h;
        var votes = new ushort[4 * plane];
        foreach (var (x, y, ux, uy, bin) in edges)
        {
            for (var r = RadiusMin; r <= RadiusMax; r++)
            {
                for (var sign = 1; sign >= -1; sign -= 2)
                {
                    var vx = (int)Math.Round(x + sign * r * ux);
                    var vy = (int)Math.Round(y + sign * r * uy);
                    if (vx >= 0 && vx < w && vy >= 0 && vy < h)
                        votes[bin * plane + vy * w + vx]++;
                }
            }
        }

        // 3. The peak of the least of the four orientations' 3x3 sums, the first in row order; one that can't beat the best
        //    so far is left early.
        var (best, px, py) = (0, 0, 0);
        for (var y = 1; y < h - 1; y++)
        {
            for (var x = 1; x < w - 1; x++)
            {
                var score = int.MaxValue;
                for (var bin = 0; bin < 4 && score > best; bin++)
                {
                    var i = bin * plane + y * w + x;
                    score = Math.Min(score, votes[i - w - 1] + votes[i - w] + votes[i - w + 1] + votes[i - 1] + votes[i] + votes[i + 1]
                        + votes[i + w - 1] + votes[i + w] + votes[i + w + 1]);
                }

                if (score > best)
                    (best, px, py) = (score, x, y);
            }
        }

        // 4. The radius: the most common distance (1 px bins, 3 of them summed: the rim is ~2 px thick) of the edge pixels
        //    from the peak.
        var counts = new int[RadiusMax - RadiusMin + 1];
        foreach (var (x, y, _, _, _) in edges)
        {
            var d = (int)Math.Round(Math.Sqrt((x - px) * (x - px) + (y - py) * (y - py)));
            if (d >= RadiusMin && d <= RadiusMax)
                counts[d - RadiusMin]++;
        }

        var (r0, most) = (RadiusMin, -1);
        for (var j = 0; j < counts.Length; j++)
        {
            var sum = counts[j] + (j + 1 < counts.Length ? counts[j + 1] : 0) + (j > 0 ? counts[j - 1] : 0);
            if (sum > most)
                (most, r0) = (sum, RadiusMin + j);
        }

        // 5. Refine: the rim's ridge on 360 rays (Ridges), a circle fit, trimmed at 0.8 s.
        var s = r0 / DiscRadius;
        var points = Ridges(lum, w, h, px, py, r0);

        // The rim seen on a quarter of the rays at least, round enough, its radius in range.
        if (points.Count < 90 || CircleFit(points, 0.8 * s) is not { } fit || fit.Inliers < 90 || fit.Sd > 0.6 * s || fit.R < RadiusMin || fit.R > RadiusMax)
            return null;

        return new MinimapDisc(fit.X, fit.Y, fit.R);
    }

    // Your disc where FindDisc gives none, or one whose panel doesn't fit (monsters crowding its rim, as in Black Claw Village
    // on 2 Dec 2026), from the frame lines and what shows of the rim: FindPanel's line test (k = 2, which the lines pass at
    // 100-150 %) counted along every column and row; the side lines' candidates on bands of 64 rows, half overlapping, the 16
    // strongest a side in each, a left and a right one paired in two bands or more (a panel's sides are 121 px or more) and
    // as far apart as one of the two panels at a UI scale s from 0.52 to 2.1; for the 32 pairs seen in the most bands the top
    // and bottom lines' candidates on the corner columns as FindPanel samples them, as far apart as that panel at s (within
    // 2 px + 1.5 %), the side lines passing on half the rows between them. The best three by the four lines' least evidence
    // in turn: the disc their middle gives (30.55 s, 0.4 s right of and below it) must show its rim, or monsters' dots on it,
    // on 24 of 360 rays (RimRays: four lines alone, a window or a table as wide for its height, aren't a minimap); FindPanel
    // about it must find the lines again (within 2 s + 1 px), none mirrored, as wide for their height as that panel within
    // 1 %, and the disc from those lines show its rim as well. Null: no such four lines (here all four must be in the grab).
    internal static MinimapDisc? FindDiscByPanel(ReadOnlySpan<byte> bgra, int w, int h)
    {
        var (lum, _) = Planes(bgra, w, h);
        var (lefts, rights) = (Passes(lum, w, h, true, 1), Passes(lum, w, h, true, -1));
        var (tops, bottoms) = (Passes(lum, w, h, false, 1), Passes(lum, w, h, false, -1));
        var (sMin, sMax) = ((double)RadiusMin / DiscRadius, (double)RadiusMax / DiscRadius);

        // The side lines' pairs and in how many bands each was seen.
        var pairs = new SortedDictionary<(int L, int R), int>();
        var share = new double[w];
        for (var y0 = 0; y0 + 64 <= h; y0 += 32)
        {
            for (var x = 0; x < w; x++)
                share[x] = (lefts[(y0 + 64) * w + x] - lefts[y0 * w + x]) / 64.0;
            var left = Strongest(Candidates(share, 1, Merge), share);
            for (var x = 0; x < w; x++)
                share[x] = (rights[(y0 + 64) * w + x] - rights[y0 * w + x]) / 64.0;
            foreach (var r in Strongest(Candidates(share, -1, Merge), share))
            {
                foreach (var l in left)
                {
                    if (r - l >= Panels[0].Width * sMin)
                        pairs[(l, r)] = pairs.GetValueOrDefault((l, r)) + 1;
                }
            }
        }

        var found = new List<(double Score, int L, int T, int R, int B, double S, int Panel)>();
        var (top, bottom) = (new double[h], new double[h]);
        foreach (var ((l, r), _) in pairs.Where(static p => p.Value >= 2).OrderByDescending(static p => p.Value).Take(PairsTried))
        {
            for (var panel = 0; panel < Panels.Length; panel++)
            {
                var s = (r - l) / Panels[panel].Width;
                if (s < sMin || s > sMax)
                    continue;

                // The corner columns, 1.5 s to 6.5 s inside each side line.
                var (a0, a1) = ((int)Math.Ceiling(l + 1.5 * s), Math.Min((int)Math.Floor(l + 6.5 * s) + 1, w));
                var (b0, b1) = (Math.Max((int)Math.Ceiling(r - 6.5 * s), 0), (int)Math.Floor(r - 1.5 * s) + 1);
                var columns = (double)(a1 - a0 + b1 - b0);
                for (var y = 0; y < h; y++)
                {
                    var i = y * (w + 1);
                    top[y] = (tops[i + a1] - tops[i + a0] + tops[i + b1] - tops[i + b0]) / columns;
                    bottom[y] = (bottoms[i + a1] - bottoms[i + a0] + bottoms[i + b1] - bottoms[i + b0]) / columns;
                }

                var height = Panels[panel].Height * s;
                var bs = Candidates(bottom, -1, Merge * s);
                foreach (var t in Candidates(top, 1, Merge * s))
                {
                    foreach (var b in bs)
                    {
                        if (Math.Abs(b - t - height) > 2 + 0.015 * height)
                            continue;

                        // The side lines between them, 2 s clear of the corners.
                        var (y0, y1) = ((int)Math.Ceiling(t + 2 * s), (int)Math.Floor(b - 2 * s) + 1);
                        var sides = Math.Min(lefts[y1 * w + l] - lefts[y0 * w + l], rights[y1 * w + r] - rights[y0 * w + r]) / (double)(y1 - y0);
                        if (sides >= EvidenceMin)
                            found.Add((Math.Min(Math.Min(top[t], bottom[b]), sides), l, t, r, b, s, panel));
                    }
                }
            }
        }

        foreach (var (_, l, t, r, b, s, panel) in found.OrderByDescending(static f => f.Score).Take(3))
        {
            // The rim first: FindPanel about a guess in noise costs up to ~0.4 s (a 4K grab).
            var guess = new MinimapDisc((l + r) / 2.0 + DiscOffset * s, (t + b) / 2.0 + DiscOffset * s, DiscRadius * s);
            if (RimRays(lum, w, h, guess) < RimRaysMin || FindPanel(bgra, w, h, guess) is not { Mirrored: false } p
                || Math.Max(Math.Max(Math.Abs(p.Left - l), Math.Abs(p.Right - r)), Math.Max(Math.Abs(p.Top - t), Math.Abs(p.Bottom - b))) > 2 * s + 1)
                continue;

            var (width, height) = (p.Right - p.Left, p.Bottom - p.Top);
            if (Math.Abs(width / height / (Panels[panel].Width / Panels[panel].Height) - 1) > 0.01)
                continue;

            var scale = (width / Panels[panel].Width + height / Panels[panel].Height) / 2;
            var disc = new MinimapDisc((p.Left + p.Right) / 2 + DiscOffset * scale, (p.Top + p.Bottom) / 2 + DiscOffset * scale, DiscRadius * scale);
            if (RimRays(lum, w, h, disc) >= RimRaysMin)
                return disc;
        }

        return null;

        // The strongest candidates (by evidence, then inside first as Candidates gives them).
        static List<int> Strongest(List<int> candidates, double[] evidence) => [.. candidates.OrderByDescending(x => evidence[x]).Take(BandCandidates)];
    }

    // FindPanel's line test (k = 2) at every pixel, counted along the lines: vertical ones (d = +1: a left line, -1: a right
    // one) down each column, at y * w + x the passes of column x above row y; horizontal ones (top, bottom) along each row,
    // at y * (w + 1) + x those of row y left of column x. As in Evidence: an outside pixel off the grab passes.
    // ponytail: ushort holds a count along one line of a grab under 65,536 px each way, at half an int's memory.
    private static ushort[] Passes(ushort[] lum, int w, int h, bool vertical, int d)
    {
        var passes = new ushort[vertical ? (h + 1) * w : h * (w + 1)];
        var (n, step) = vertical ? (w, 1) : (h, w);
        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
            {
                var (i, at) = (y * w + x, vertical ? x : y);
                var pass = at + 2 * d >= 0 && at + 2 * d < n && lum[i] - lum[i + 2 * d * step] >= Drop
                    && (at - 2 * d < 0 || at - 2 * d >= n || Math.Abs(lum[i] - lum[i - 2 * d * step]) >= Beyond);
                var (from, to) = vertical ? (y * w + x, (y + 1) * w + x) : (y * (w + 1) + x, y * (w + 1) + x + 1);
                passes[to] = (ushort)(passes[from] + (pass ? 1 : 0));
            }
        }

        return passes;
    }

    // The panel as wide and high as one of the minimap's two at the UI scale s, within 3 %.
    private static bool Sized(MinimapLines panel, double s) =>
        Panels.Any(z => Math.Abs((panel.Right - panel.Left) / (z.Width * s) - 1) <= 0.03 && Math.Abs((panel.Bottom - panel.Top) / (z.Height * s) - 1) <= 0.03);

    // How many of the 360 rays from the disc's centre see its rim, or a monster's white dot on it, within 1.5 s px of its
    // radius (Ridges).
    private static int RimRays(ushort[] lum, int w, int h, MinimapDisc disc) =>
        Ridges(lum, w, h, disc.X, disc.Y, disc.Radius).Count(p => Math.Abs(double.Hypot(p.X - disc.X, p.Y - disc.Y) - disc.Radius) <= 1.5 * disc.UiScale);

    // The rim's ridge on 360 rays from (cx, cy), s = r0 / 30.55: the brightest point within r0 +- 3 s, sampled every 1/8 px,
    // with a parabola's peak; kept where it is white (lum 600 or more) and 2.5 s further out is 100 darker (rays through the
    // wedge or a dot have no rim, though a white dot's core on the rim can pass for it).
    private static List<(double X, double Y)> Ridges(ushort[] lum, int w, int h, double cx, double cy, double r0)
    {
        var s = r0 / DiscRadius;
        var radii = Arange(r0 - 3 * s, r0 + 3 * s + 1e-9, 0.125);
        var profile = new double[radii.Length];
        var points = new List<(double X, double Y)>();
        for (var k = 0; k < 360; k++)
        {
            var (c, si) = (Math.Cos(k * RadiansPerDegree), Math.Sin(k * RadiansPerDegree));
            for (var j = 0; j < radii.Length; j++)
                profile[j] = Bilinear(lum, w, h, cx + radii[j] * c, cy + radii[j] * si);
            var i = ArgMax(profile);
            if (profile[i] < 600 || i == 0 || i == radii.Length - 1)
                continue;

            if (Bilinear(lum, w, h, cx + (radii[i] + 2.5 * s) * c, cy + (radii[i] + 2.5 * s) * si) > profile[i] - 100)
                continue;

            var (before, peak, after) = (profile[i - 1], profile[i], profile[i + 1]);
            var bend = before - 2 * peak + after;
            var at = radii[i] + 0.125 * (bend < 0 ? 0.5 * (before - after) / bend : 0.0);
            points.Add((cx + at * c, cy + at * si));
        }

        return points;
    }

    // The minimap's four frame lines, paired symmetrically about the disc; a lone line mirrored about it. Or null.
    internal static MinimapLines? FindPanel(ReadOnlySpan<byte> bgra, int w, int h, MinimapDisc disc)
    {
        var (lum, _) = Planes(bgra, w, h);
        var s = disc.UiScale;
        var (mx, my) = (disc.X - DiscOffset * s, disc.Y - DiscOffset * s);
        var k = (int)Math.Floor(s + 0.5) + 1;

        // Vertical lines: sampled on the rows within 2 r of the disc (inside the panel at both sizes, below the title bar,
        // clear of the corner icons). A line's test column (its innermost pixel) by its centre, for the reach test.
        var rows = Range(Math.Max(0, (int)(disc.Y - 2 * disc.Radius)), Math.Min(h, (int)(disc.Y + 2 * disc.Radius) + 1));
        var columnOf = new Dictionary<double, (int X, int D)>();
        var sides = new List<(int X, int D)>();
        var (left, right) = (Lines(true, 1, rows, mx), Lines(true, -1, rows, mx));
        if (Pair(left, right, mx, s, static (_, _) => true) is not { } v)
            return null;

        foreach (var centre in (double[])[v.Lo, v.Hi])
        {
            if (columnOf.TryGetValue(centre, out var column))
                sides.Add(column);
        }

        // Horizontal lines: sampled just inside the two corners, from 1.5 s to 6.5 s inside each side line. The frame lines
        // meet there; overlay panels and their borders mostly stop short of the panel's sides.
        var columns = Span(v.Lo, 1, s, w, 1.5, 6.5);
        columns.AddRange(Span(v.Hi, -1, s, w, 1.5, 6.5));
        if (columns.Count == 0)
            return null;

        // A lone line is mirrored only if its mirror image is off the grab or the side lines reach it at least faintly (20 %;
        // a weak line's own corner stretch is mostly vignette); beyond the panel's end they don't.
        var (top, bottom) = (Lines(false, 1, columns, my), Lines(false, -1, columns, my));
        if (Pair(top, bottom, my, s, (y, d) => y < 0 || y >= h || Reaches((int)Math.Round(y), d, 0.2), loInnermost: true) is not { } z)
            return null;

        return new MinimapLines(v.Lo, z.Lo, v.Hi, z.Hi, v.Mirrored || z.Mirrored);

        // The candidates of one side (d = +1: left or top, the panel's inside at the higher index; -1: right or bottom): their
        // centres and evidence; a top or bottom one only where the side lines go on past it into the panel.
        List<(double Centre, double Evidence)> Lines(bool vertical, int d, List<int> sample, double middle)
        {
            var evidence = Evidence(lum, w, h, vertical, d, k, sample);
            var found = new List<(double, double)>();
            foreach (var x in Candidates(evidence, d, Merge * s))
            {
                if (x < middle != (d == 1) || !vertical && !Reaches(x, d))
                    continue;

                var centre = LineCentre(lum, w, h, vertical, d, x, sample, s);
                found.Add((centre, evidence[x]));
                if (vertical)
                    columnOf[centre] = (x, d);
            }

            return found;
        }

        // Reach test: the side lines go on past row y into the panel, rows y + d [1.5 s, 30 s], on 40 % of them (right at a
        // corner the two vignettes hide the side line for ~12 px, so most of the span is beyond). A border of a wider overlay
        // frame across the corners has no frame line on its far side.
        bool Reaches(int y, int d, double share = 0.4)
        {
            var reach = Span(y, d, s, h, 1.5, 30);
            if (sides.Count == 0 || reach.Count == 0)
                return true;

            var sum = 0.0;
            foreach (var (x, dx) in sides)
                sum += Evidence(lum, w, h, true, dx, k, reach)[x];
            return sum / sides.Count >= share;
        }
    }

    // The monsters' white dots (white core r 4 s, dark rim at 4.5-6 s): their centres, only inside the lines inset by 2 s
    // (title text, the clock's digits); none: an empty list.
    internal static List<Point> FindDots(ReadOnlySpan<byte> bgra, int w, int h, MinimapDisc disc, MinimapLines? panel)
    {
        var (lum, mn) = Planes(bgra, w, h);
        var s = disc.UiScale;
        var (x0, x1, y0, y1) = (0, w - 1, 0, h - 1);
        if (panel is { } lines)
        {
            (x0, x1) = (Math.Max((int)Math.Ceiling(lines.Left + 2 * s), 0), Math.Min((int)Math.Floor(lines.Right - 2 * s), w - 1));
            (y0, y1) = (Math.Max((int)Math.Ceiling(lines.Top + 2 * s), 0), Math.Min((int)Math.Floor(lines.Bottom - 2 * s), h - 1));
        }

        var rimRadii = Arange(4.0 * s, 6.0 * s + 1e-9, 0.25);
        var dots = new List<Point>();
        var seen = new bool[w * h];
        var stack = new Stack<int>();
        for (var y = y0; y <= y1; y++)
        {
            for (var x = x0; x <= x1; x++)
            {
                if (seen[y * w + x] || mn[y * w + x] < White)
                    continue;

                // One blob of white (8 neighbours): its size, box and mean.
                var (n, left, right, top, bottom, sumX, sumY) = (0, x, x, y, y, 0L, 0L);
                seen[y * w + x] = true;
                stack.Push(y * w + x);
                while (stack.TryPop(out var at))
                {
                    var (ax, ay) = (at % w, at / w);
                    (n, sumX, sumY) = (n + 1, sumX + ax, sumY + ay);
                    (left, right, top, bottom) = (Math.Min(left, ax), Math.Max(right, ax), Math.Min(top, ay), Math.Max(bottom, ay));
                    for (var ny = Math.Max(ay - 1, y0); ny <= Math.Min(ay + 1, y1); ny++)
                    {
                        for (var nx = Math.Max(ax - 1, x0); nx <= Math.Min(ax + 1, x1); nx++)
                        {
                            if (!seen[ny * w + nx] && mn[ny * w + nx] >= White)
                            {
                                seen[ny * w + nx] = true;
                                stack.Push(ny * w + nx);
                            }
                        }
                    }
                }

                // Size and shape of the white core (7 x 7 at UI scale 1: 37-45 px, here 20-95 s^2).
                var (bw, bh) = (right - left + 1, bottom - top + 1);
                if (n < 20 * s * s || n > 95 * s * s || bw < 4.5 * s || bw > 10.5 * s || bh < 4.5 * s || bh > 10.5 * s)
                    continue;

                if ((double)n / (bw * bh) < 0.65 || (double)Math.Max(bw, bh) / Math.Min(bw, bh) > 1.35)
                    continue;

                // Its centre: weighted by lum - 450 (the core and its soft edge, not the rim or the map), over the pixels
                // within 4.5 s of the blob's mean.
                var (mx, my) = ((double)sumX / n, (double)sumY / n);
                var reach = (int)Math.Ceiling(4.5 * s);
                var (weights, wx, wy) = (0L, 0L, 0L);
                for (var yy = Math.Max(0, (int)my - reach); yy < Math.Min(h, (int)my + reach + 2); yy++)
                {
                    for (var xx = Math.Max(0, (int)mx - reach); xx < Math.Min(w, (int)mx + reach + 2); xx++)
                    {
                        if (double.Hypot(xx - mx, yy - my) <= 4.5 * s && lum[yy * w + xx] > 450)
                            (weights, wx, wy) = (weights + lum[yy * w + xx] - 450, wx + (long)xx * (lum[yy * w + xx] - 450), wy + (long)yy * (lum[yy * w + xx] - 450));
                    }
                }

                if (weights <= 0)
                    continue;

                var (cx, cy) = ((double)wx / weights, (double)wy / weights);
                // A dark rim on 75 % of 32 rays.
                var dark = 0;
                for (var ray = 0; ray < 32; ray++)
                {
                    var (c, si) = (Math.Cos(ray * 11.25 * RadiansPerDegree), Math.Sin(ray * 11.25 * RadiansPerDegree));
                    var darkest = double.MaxValue;
                    foreach (var r in rimRadii)
                        darkest = Math.Min(darkest, Bilinear(lum, w, h, cx + r * c, cy + r * si));
                    if (darkest <= RimDark)
                        dark++;
                }

                if (dark >= RimShare * 32)
                    dots.Add(DotEdgeCentre(lum, w, h, cx, cy, s));
            }
        }

        return dots;
    }

    // The zoom from the dots (grab px) and the monsters (metres east and south of you), the player's point (cx, cy: the disc's
    // centre), k0 the px per metre expected (the lines' distance / the default zoom, 299 m or 200 m) and s the UI scale:
    // 1. One common k from 0.5 k0 to 2 k0 in 0.5 % steps, the centre at the disc: how many monsters land within 3 s px of a
    //    dot (one to one, closest first); the best has the most pairs, then the least sum of squares. Monsters without a dot
    //    (hidden, filtered) and dots without a monster just don't match.
    // 2. Least squares on those pairs with one k and a free centre (it takes up the dots' ~0.85 s px lift), matched anew
    //    within 1.5 s px of the fitted places and fitted again, three times.
    // 3. Trusted with 4 pairs or more spanning 10 m east and south, an rms of 1 s px at most, none off by more than 2 s px.
    // Null otherwise.
    internal static MinimapDotFit? FitScale(IReadOnlyList<Point> dots, double cx, double cy, IReadOnlyList<(double East, double South)> monsters, double k0, double s = 1)
    {
        // A k0 of 0 or infinity would scan forever.
        if (dots.Count < MinPairs || monsters.Count < MinPairs || k0 <= 0 || !double.IsFinite(k0))
            return null;

        var places = new Point[monsters.Count];
        List<(int Dot, int Monster, double Distance)>? pairs = null;
        var (most, least) = (-1, 0.0);
        for (var k = 0.5 * k0; k <= 2.0 * k0; k *= 1.005)
        {
            for (var j = 0; j < monsters.Count; j++)
                places[j] = new Point(cx + k * monsters[j].East, cy + k * monsters[j].South);
            var matched = Match(dots, places, MatchRadius * s);
            var squares = 0.0;
            foreach (var (_, _, distance) in matched)
                squares += distance * distance;
            if (matched.Count > most || matched.Count == most && -squares > least)
                (pairs, most, least) = (matched, matched.Count, -squares);
        }

        for (var round = 0; round < 3; round++)
        {
            if (!Enough(pairs!))
                return null;

            var (k, fx, fy, _) = FitCommon(pairs!);
            for (var j = 0; j < monsters.Count; j++)
                places[j] = new Point(fx + k * monsters[j].East, fy + k * monsters[j].South);
            pairs = Match(dots, places, RefitRadius * s);
        }

        if (!Enough(pairs!))
            return null;

        var (scale, x, y, residuals) = FitCommon(pairs!);
        var rms = Math.Sqrt(residuals.Sum(static r => r * r) / residuals.Length);
        if (rms > MaxRms * s || residuals.Max() > MaxResidual * s)
            return null;

        return new MinimapDotFit(scale, Slope(pairs!, static m => m.East, static d => d.X), Slope(pairs!, static m => m.South, static d => d.Y), x, y, pairs!.Count, rms);

        // 4 pairs or more spanning 10 m both ways (else a slope is loose).
        bool Enough(List<(int Dot, int Monster, double Distance)> found)
        {
            if (found.Count < MinPairs)
                return false;

            var east = found.Select(p => monsters[p.Monster].East).ToList();
            var south = found.Select(p => monsters[p.Monster].South).ToList();
            return east.Max() - east.Min() >= 10 && south.Max() - south.Min() >= 10;
        }

        // Least squares, one k and a free centre: x = cx + k east, y = cy + k south; and each pair's distance from it.
        (double K, double X, double Y, double[] Residuals) FitCommon(List<(int Dot, int Monster, double Distance)> found)
        {
            var n = found.Count;
            var (meanEast, meanSouth, meanX, meanY) = (0.0, 0.0, 0.0, 0.0);
            foreach (var (dot, monster, _) in found)
                (meanEast, meanSouth, meanX, meanY) = (meanEast + monsters[monster].East, meanSouth + monsters[monster].South, meanX + dots[dot].X, meanY + dots[dot].Y);
            (meanEast, meanSouth, meanX, meanY) = (meanEast / n, meanSouth / n, meanX / n, meanY / n);
            var (across, spread) = (0.0, 0.0);
            foreach (var (dot, monster, _) in found)
            {
                var (e, so) = (monsters[monster].East - meanEast, monsters[monster].South - meanSouth);
                across += e * (dots[dot].X - meanX) + so * (dots[dot].Y - meanY);
                spread += e * e + so * so;
            }

            var k = across / spread;
            var (fx, fy) = (meanX - k * meanEast, meanY - k * meanSouth);
            return (k, fx, fy, [.. found.Select(p => double.Hypot(dots[p.Dot].X - (fx + k * monsters[p.Monster].East), dots[p.Dot].Y - (fy + k * monsters[p.Monster].South)))]);
        }

        // Least squares per axis (only for the stretch): the slope of the dots' x over east, or y over south.
        double Slope(List<(int Dot, int Monster, double Distance)> found, Func<(double East, double South), double> metres, Func<Point, double> pixels)
        {
            var (meanM, meanP) = (found.Average(p => metres(monsters[p.Monster])), found.Average(p => pixels(dots[p.Dot])));
            var (across, spread) = (0.0, 0.0);
            foreach (var (dot, monster, _) in found)
            {
                across += (metres(monsters[monster]) - meanM) * (pixels(dots[dot]) - meanP);
                spread += (metres(monsters[monster]) - meanM) * (metres(monsters[monster]) - meanM);
            }

            return across / spread;
        }
    }

    // Greedy one-to-one matching, closest pairs first.
    private static List<(int Dot, int Monster, double Distance)> Match(IReadOnlyList<Point> dots, Point[] places, double radius)
    {
        var candidates = new List<(double Distance, int Dot, int Monster)>();
        for (var i = 0; i < dots.Count; i++)
        {
            for (var j = 0; j < places.Length; j++)
            {
                var distance = double.Hypot(dots[i].X - places[j].X, dots[i].Y - places[j].Y);
                if (distance <= radius)
                    candidates.Add((distance, i, j));
            }
        }

        candidates.Sort();
        var (dotUsed, monsterUsed) = (new bool[dots.Count], new bool[places.Length]);
        var pairs = new List<(int, int, double)>();
        foreach (var (distance, i, j) in candidates)
        {
            if (dotUsed[i] || monsterUsed[j])
                continue;

            (dotUsed[i], monsterUsed[j]) = (true, true);
            pairs.Add((i, j, distance));
        }

        return pairs;
    }

    // A dot's centre refined by its core's edge: on 32 rays from (cx, cy), back from the darkest point (the rim, within
    // 6.5 s) to where lum crosses half-way between the centre and the rim; a circle fit trimmed at 0.5 s. Keeps a partly
    // covered dot (a touching neighbour, a pen) centred; on clean dots the same as the centroid within 0.1 px. The centroid
    // with fewer than 12 edge points.
    private static Point DotEdgeCentre(ushort[] lum, int w, int h, double cx, double cy, double s)
    {
        var radii = Arange(1.5 * s, 6.5 * s, 0.125);
        var middle = Bilinear(lum, w, h, cx, cy);
        var profile = new double[radii.Length];
        var points = new List<(double X, double Y)>();
        for (var k = 0; k < 32; k++)
        {
            var (c, si) = (Math.Cos(k * 11.25 * RadiansPerDegree), Math.Sin(k * 11.25 * RadiansPerDegree));
            for (var j = 0; j < radii.Length; j++)
                profile[j] = Bilinear(lum, w, h, cx + radii[j] * c, cy + radii[j] * si);
            var darkest = ArgMin(profile);
            if (profile[darkest] > RimDark)
                continue;

            var half = 0.5 * (middle + profile[darkest]);
            var i = darkest;
            while (i > 0 && profile[i] < half)
                i--;
            if (i == darkest || profile[i] < half)
                continue;

            var at = radii[i] + 0.125 * (profile[i] - half) / (profile[i] - profile[i + 1]);
            points.Add((cx + at * c, cy + at * si));
        }

        if (points.Count < 12 || CircleFit(points, 0.5 * s) is not { } fit || fit.Inliers < 12 || double.Hypot(fit.X - cx, fit.Y - cy) > 1.5 * s)
            return new Point(cx, cy);

        return new Point(fit.X, fit.Y);
    }

    // For every line position (columns when vertical, else rows): the share of the sample (positions along the line) where
    // the line test passes there or, from UI scale 1.5 on (the line straddles 2 px), at the next position outwards. d = +1:
    // the panel's inside at the higher index (left or top line), -1: at the lower. A comparison pixel off the grab passes.
    private static double[] Evidence(ushort[] lum, int w, int h, bool vertical, int d, int k, List<int> sample)
    {
        var (n, m) = (vertical ? w : h, sample.Count);
        var ok = new bool[m * n];
        for (var x = 0; x < n; x++)
        {
            var (inside, outside) = (x + k * d, x - k * d);
            if (inside < 0 || inside >= n)
                continue;

            for (var a = 0; a < m; a++)
            {
                var here = At(a, x);
                ok[a * n + x] = here - At(a, inside) >= Drop && (outside < 0 || outside >= n || Math.Abs(here - At(a, outside)) >= Beyond);
            }
        }

        for (var j = 1; j < k - 1; j++)
        {
            for (var a = 0; a < m; a++)
            {
                // Each position also takes the test j further out, each round on the last round's (as the reference).
                if (d > 0)
                {
                    for (var x = n - 1; x >= j; x--)
                        ok[a * n + x] |= ok[a * n + x - j];
                }
                else
                {
                    for (var x = 0; x < n - j; x++)
                        ok[a * n + x] |= ok[a * n + x + j];
                }
            }
        }

        var evidence = new double[n];
        for (var x = 0; x < n; x++)
        {
            var passed = 0;
            for (var a = 0; a < m; a++)
            {
                if (ok[a * n + x])
                    passed++;
            }

            evidence[x] = (double)passed / m;
        }

        return evidence;

        int At(int along, int across) => vertical ? lum[sample[along] * w + across] : lum[across * w + sample[along]];
    }

    // Positions with evidence 0.5 or more; a run of them with gaps up to `merge` px collapses into its innermost member with
    // 0.8 x the run's best evidence or more: a bright outside or the 1-px shadow passes 1-3 px outside the true line about as
    // often as the line itself; the vignette's texture now and then passes just inside it, but weaker.
    private static List<int> Candidates(double[] evidence, int d, double merge)
    {
        var runs = new List<List<int>>();
        for (var q = 0; q < evidence.Length; q++)
        {
            // From the inside outwards.
            var x = d < 0 ? q : evidence.Length - 1 - q;
            // Negated: an empty sample's NaN passes nothing.
            if (!(evidence[x] >= EvidenceMin))
                continue;

            if (runs.Count > 0 && Math.Abs(x - runs[^1][^1]) <= merge)
                runs[^1].Add(x);
            else
                runs.Add([x]);
        }

        return [.. runs.Select(run => run.First(x => evidence[x] >= 0.8 * run.Max(y => evidence[y])))];
    }

    // A line's sub-pixel centre from its INNER edge, the only side that always looks the same (a dark vignette): on the
    // median profile over the sample, P = the brightest of x0 and the m = round(s) pixels outside it (the line), I = the
    // darkest of the m + 1 pixels inside it; the edge = where the profile, walked outwards from I's pixel, crosses
    // (I + P) / 2 (linear between pixels); the centre = edge - d s / 2 (the line is 1 px wide at UI scale 1).
    private static double LineCentre(ushort[] lum, int w, int h, bool vertical, int d, int x0, List<int> sample, double s)
    {
        var n = vertical ? w : h;
        var medians = new Dictionary<int, double>();
        var m = (int)Math.Floor(s + 0.5);
        var line = double.MinValue;
        for (var j = 0; j <= m; j++)
            line = Math.Max(line, Median(x0 - j * d));
        var (inner, j0) = (double.MaxValue, 0);
        for (var j = 1; j <= m + 1; j++)
        {
            if (Median(x0 + j * d) < inner)
                (inner, j0) = (Median(x0 + j * d), j);
        }

        var half = 0.5 * (inner + line);
        var x = x0 + d * j0;
        while (Median(x) < half && x != x0 - d * m)
            x -= d;
        var xin = x + d;
        var f = Median(x) != Median(xin) ? (half - Median(xin)) / (Median(x) - Median(xin)) : 0.5;
        return xin - d * f - d * 0.5 * s;

        double Median(int at)
        {
            at = Math.Clamp(at, 0, n - 1);
            if (medians.TryGetValue(at, out var known))
                return known;

            var values = sample.Select(a => vertical ? lum[a * w + at] : lum[at * w + a]).Order().ToArray();
            return medians[at] = values.Length % 2 == 1 ? values[values.Length / 2] : (values[values.Length / 2 - 1] + values[values.Length / 2]) / 2.0;
        }
    }

    // The frame-line pair from the candidates (centre, evidence): lo (left or top) and hi (right or bottom) symmetric about
    // `centre` within 1 s px; of those the outermost, for the top and bottom (loInnermost) the strongest first (its weaker
    // line's evidence in 0.1 steps): the title bar's top border and a busy row below the panel can pair up about the disc as
    // well (b105 review: 23 of 1,680 synthetic screens with a textured world round the minimap, 1 with this; the five
    // screenshots unchanged). With no pair, a lone line with evidence 0.7 or more whose mirror image passes partnerOk (its
    // partner off the grab, hidden or too faint) is mirrored about the centre: the strongest (evidence in 0.1 steps), then the
    // outermost; with loInnermost (the top line) the innermost lo line, as the title bar's top border 36 s px higher passes
    // the test as well.
    private static (double Lo, double Hi, bool Mirrored)? Pair(List<(double Centre, double Evidence)> lo, List<(double Centre, double Evidence)> hi, double centre, double s,
        Func<double, int, bool> partnerOk, bool loInnermost = false)
    {
        (double Strength, double Width, double Lo, double Hi)? best = null;
        foreach (var (a, ea) in lo)
        {
            foreach (var (b, eb) in hi)
            {
                if (Math.Abs((a + b) / 2 - centre) > PairTolerance * s)
                    continue;

                var key = (loInnermost ? Tenths(Math.Min(ea, eb)) : 0, b - a, a, b);
                if (best is null || key.CompareTo(best.Value) > 0)
                    best = key;
            }
        }

        if (best is { } pair)
            return (pair.Lo, pair.Hi, false);

        (double Evidence, double Reach, double X, int D)? lone = null;
        foreach (var (d, candidates) in (ReadOnlySpan<(int, List<(double Centre, double Evidence)>)>)[(1, lo), (-1, hi)])
        {
            foreach (var (x, e) in candidates)
            {
                if (e < 0.7 || !partnerOk(2 * centre - x, -d))
                    continue;

                var key = (Tenths(e), d == 1 && loInnermost ? -Math.Abs(x - centre) : Math.Abs(x - centre), x, d);
                if (lone is null || key.CompareTo(lone.Value) > 0)
                    lone = key;
            }
        }

        if (lone is not { } single)
            return null;

        return single.D == 1 ? (single.X, 2 * centre - single.X, true) : (2 * centre - single.X, single.X, true);
    }

    // Python's round(e, 1) for a share from 0.5 to 1, half to even on the double's exact value: 19/20, a hair under 0.95,
    // gives 0.9 where Math.Round would give 1.0.
    private static double Tenths(double share)
    {
        var bits = BitConverter.DoubleToInt64Bits(share);
        // share = mantissa / 2^shift: 53 below 1, 52 at 1.
        var shift = 1075 - (int)(bits >> 52);
        var scaled = 10 * ((bits & 0xF_FFFF_FFFF_FFFFL) | (1L << 52));
        var (whole, rest, half) = (scaled >> shift, scaled & ((1L << shift) - 1), 1L << (shift - 1));
        return (whole + (rest > half || rest == half && (whole & 1) == 1 ? 1 : 0)) / 10d;
    }

    // Integer positions from a + start s to a + end s (b = +1), or mirrored (b = -1), inside 0 to n - 1.
    private static List<int> Span(double a, int b, double s, int n, double start, double end)
    {
        var (lo, hi) = b > 0 ? (a + start * s, a + end * s) : (a - end * s, a - start * s);
        var span = new List<int>();
        for (var x = (int)Math.Ceiling(lo); x <= (int)Math.Floor(hi); x++)
        {
            if (x >= 0 && x < n)
                span.Add(x);
        }

        return span;
    }

    private static List<int> Range(int from, int to) => [.. Enumerable.Range(from, Math.Max(0, to - from))];

    // Kasa least-squares circle, then fitted anew on the points within `tolerance` px of it (up to 10 times): its centre,
    // radius, how many points lie within tolerance and their spread (sd). Null with fewer than 6 points.
    private static (double X, double Y, double R, int Inliers, double Sd)? CircleFit(List<(double X, double Y)> points, double tolerance)
    {
        var keep = Enumerable.Repeat(true, points.Count).ToArray();
        var off = new double[points.Count];
        (double, double, double, int, double)? result = null;
        for (var round = 0; round < 10; round++)
        {
            var kept = keep.Count(static k => k);
            if (kept < 6)
                return null;

            // u^2 + v^2 = 2a u + 2b v + c on the kept points, centred first (the same circle, better conditioned).
            var (meanX, meanY) = (0.0, 0.0);
            for (var i = 0; i < points.Count; i++)
            {
                if (keep[i])
                    (meanX, meanY) = (meanX + points[i].X, meanY + points[i].Y);
            }

            (meanX, meanY) = (meanX / kept, meanY / kept);
            double suu = 0, suv = 0, svv = 0, su = 0, sv = 0, suq = 0, svq = 0, sq = 0;
            for (var i = 0; i < points.Count; i++)
            {
                if (!keep[i])
                    continue;

                var (u, v) = (points[i].X - meanX, points[i].Y - meanY);
                var q = u * u + v * v;
                (suu, suv, svv, su, sv) = (suu + u * u, suv + u * v, svv + v * v, su + u, sv + v);
                (suq, svq, sq) = (suq + u * q, svq + v * q, sq + q);
            }

            // [4suu 4suv 2su] [a]   [2suq]
            // [4suv 4svv 2sv] [b] = [2svq]   by Cramer's rule.
            // [2su  2sv  n  ] [c]   [sq  ]
            var (m11, m12, m13, m22, m23, m33) = (4 * suu, 4 * suv, 2 * su, 4 * svv, 2 * sv, (double)kept);
            var (b1, b2, b3) = (2 * suq, 2 * svq, sq);
            var det = m11 * (m22 * m33 - m23 * m23) - m12 * (m12 * m33 - m23 * m13) + m13 * (m12 * m23 - m22 * m13);
            var a = (b1 * (m22 * m33 - m23 * m23) - m12 * (b2 * m33 - m23 * b3) + m13 * (b2 * m23 - m22 * b3)) / det;
            var bb = (m11 * (b2 * m33 - b3 * m23) - b1 * (m12 * m33 - m23 * m13) + m13 * (m12 * b3 - b2 * m13)) / det;
            var c = (m11 * (m22 * b3 - m23 * b2) - m12 * (m12 * b3 - b2 * m13) + b1 * (m12 * m23 - m22 * m13)) / det;
            var (cx, cy, r) = (a + meanX, bb + meanY, Math.Sqrt(Math.Max(c + a * a + bb * bb, 0.0)));
            var (inliers, sum, same) = (0, 0.0, true);
            for (var i = 0; i < points.Count; i++)
            {
                off[i] = double.Hypot(points[i].X - cx, points[i].Y - cy) - r;
                var within = Math.Abs(off[i]) <= tolerance;
                (inliers, sum, same) = within ? (inliers + 1, sum + off[i], same && keep[i]) : (inliers, sum, same && !keep[i]);
                keep[i] = within;
            }

            var spread = 0.0;
            for (var i = 0; i < points.Count; i++)
            {
                if (keep[i])
                    spread += (off[i] - sum / inliers) * (off[i] - sum / inliers);
            }

            result = (cx, cy, r, inliers, inliers > 1 ? Math.Sqrt(spread / inliers) : 9.9);
            if (same)
                break;
        }

        return result;
    }

    // np.arange(start, stop, step) as numpy makes it: ceil((stop - start) / step) values, start, start + step, then
    // start + i x ((start + step) - start).
    private static double[] Arange(double start, double stop, double step)
    {
        var values = new double[Math.Max(0, (int)Math.Ceiling((stop - start) / step))];
        var delta = start + step - start;
        for (var i = 0; i < values.Length; i++)
            values[i] = i == 1 ? start + step : start + i * delta;
        return values;
    }

    // lum at (x, y) between pixels, the position held inside the grab.
    private static double Bilinear(ushort[] lum, int w, int h, double x, double y)
    {
        (x, y) = (Math.Clamp(x, 0, w - 1.001), Math.Clamp(y, 0, h - 1.001));
        var (x0, y0) = ((int)Math.Floor(x), (int)Math.Floor(y));
        var (fx, fy) = (x - x0, y - y0);
        var i = y0 * w + x0;
        return lum[i] * (1 - fx) * (1 - fy) + lum[i + 1] * fx * (1 - fy) + lum[i + w] * (1 - fx) * fy + lum[i + w + 1] * fx * fy;
    }

    private static int ArgMax(double[] values)
    {
        var best = 0;
        for (var i = 1; i < values.Length; i++)
        {
            if (values[i] > values[best])
                best = i;
        }

        return best;
    }

    private static int ArgMin(double[] values)
    {
        var best = 0;
        for (var i = 1; i < values.Length; i++)
        {
            if (values[i] < values[best])
                best = i;
        }

        return best;
    }

    // lum (R + G + B) and mn (the least channel) of each pixel.
    private static (ushort[] Lum, byte[] Min) Planes(ReadOnlySpan<byte> bgra, int w, int h)
    {
        var (lum, mn) = (new ushort[w * h], new byte[w * h]);
        for (var i = 0; i < w * h; i++)
        {
            var (b, g, r) = (bgra[4 * i], bgra[4 * i + 1], bgra[4 * i + 2]);
            lum[i] = (ushort)(r + g + b);
            mn[i] = Math.Min(Math.Min(r, g), b);
        }

        return (lum, mn);
    }
}
