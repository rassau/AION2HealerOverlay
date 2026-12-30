using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.Immutable;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.ViewModels;

namespace Cloris.Aion2Flow.Controls;

// The calibration: how many metres the map's width spans (the zoom) and, on top of it, its stretch left-right (X) and
// up-down (Y) in percent, for a minimap whose width and height don't fit the same zoom.
internal readonly record struct MapScale(int MetersAcross, int StretchXPercent, int StretchYPercent);

// How the marks look, as Settings → Map sets them: the players' icons, the Hidden Cubes' diamonds (corner to corner) and
// the arrows up and down, each so many px wide, where a player's rank goes, and how wide the line of a pet's creature's
// gold ring is and that of a ring round a player's disc (your legion's green, your party's and force's blue, the red).
internal readonly record struct MapLook(int PlayerIconSize, int CubeIconSize, int ArrowSize, MapRankPlacement RankPlacement, int PetRingWidth, int RingWidth);

// The map frame's marks (MapViewModel) top-down over the game's minimap: you in the middle, as many metres across its
// width as the zoom says, so a frame sized with the minimap keeps the minimap's scale. A pet's creature is a gold ring
// round the minimap's own dot, a Hidden Cube a gold diamond, a Large Hidden Cube's 1.4 times as large (an arrow beside it
// when it lies above or below you, both faded while the cube is out of your range), a player their class's icon in red (an
// enemy) or green on a dark disc (with the same arrow, their rank in short if set, and a green ring round the disc for
// your legion, a blue one for your party and force, a red one breathing for a party member low on HP); at Ludra's Trial the
// floor's squares in their true size, the safe one in green with an arrow from you to it; while calibrating a white ring
// round each monster with a minimap dot, a cross where you stand and the map's edge. While the cursor is on a player's icon
// (MapWindow looks where it is, PlayerAt), their name over it, over every mark (Hover). All of it faded while your position
// is a guess. Drawn anew only when something changed (Show, Hover).
public sealed class MapView : Control
{
    private const double MonsterRadius = 9, PetRingInside = 6, LargeCubeTimes = 1.4, CrossArm = 6;
    // Also the frame for Ludra's Trial's (LudraTrialView), as the brushes and pens marked internal below.
    internal const double FadedOpacity = 0.45;
    // How far an arrow or a rank keeps off what it belongs to: a diamond's corner, a player's disc or its ring.
    private const double Gap = 2;
    internal static readonly IImmutableBrush Dark = new ImmutableSolidColorBrush(Color.Parse("#C0101418"));
    private static readonly IImmutableBrush Gold = HiddenCubesViewModel.CubeBrush.ToImmutable();
    // An enemy player's icon in the frames' red, an ally's in their green.
    private static readonly IImmutableBrush EnemyRed = new ImmutableSolidColorBrush(Color.Parse("#F07C82")), AllyGreen = new ImmutableSolidColorBrush(Color.Parse("#6FD38A"));
    internal static readonly IImmutableBrush White = new ImmutableSolidColorBrush(Colors.White);
    // Each line with a dark edge either side, so it reads on light and dark ground alike: the pets' creatures' gold rings
    // (PetRingPens), the calibration's white, and the players' rings (RingPens), your legion's in the allies' green,
    // your party's and force's in a clear blue (the overlay had no group colour; the group frame's aura blue is paler) and a
    // party member's low on HP in the enemies' red, the group frame's low-HP red too.
    private static readonly IImmutableBrush GroupBlue = new ImmutableSolidColorBrush(Color.Parse("#4DA3FF"));
    private static readonly IPen WhiteLine = new ImmutablePen(White, 1.5), WhiteEdge = new ImmutablePen(Dark, 3.5);
    private static readonly IPen CubeRim = new ImmutablePen(Dark, 1.5);
    // Ludra's Trial (Square): the side of a square; the others' thin see-through outline; the safe one's line and arrow in a
    // brighter green than the allies' icons it lies on, and its tint.
    internal const float SquareMeters = 6;
    internal static readonly IPen SquareLine = new ImmutablePen(new ImmutableSolidColorBrush(Color.Parse("#70FFFFFF")), 1);
    internal static readonly IImmutableBrush SafeGreen = new ImmutableSolidColorBrush(Color.Parse("#39E07A")), SafeTint = new ImmutableSolidColorBrush(Color.Parse("#7039E07A"));
    private static readonly IPen SafeLine = new ImmutablePen(SafeGreen, 2), SafeEdge = new ImmutablePen(Dark, 4);
    // A player's rank: bold, white or gold on a dark edge so it reads on any ground (round at the corners: a mitred star
    // would spike).
    private static readonly Typeface RankFace = new(FontFamily.Default, weight: FontWeight.Bold);
    private static readonly IPen RankEdge = new ImmutablePen(Dark, 3, lineJoin: PenLineJoin.Round);
    // A hovered player's name: white text on the map's dark panel with its faint edge (MapWindow.axaml's map panel), 4 px
    // in from the sides and 1 px from the top and bottom.
    private const double NameSize = 12, NameSide = 4, NameTop = 1;
    private static readonly Typeface NameFace = new(FontFamily.Default);
    private static readonly IPen NameEdge = new ImmutablePen(new ImmutableSolidColorBrush(Color.Parse("#50FFFFFF")), 1);
    // The class icons as masks, the top half of each sprite sheet (the icon over its alternate); the arrows by their width;
    // the pets' and the players' rings' pens by their line's width (the dark edge 2 px wider); the ranks' outlines by text
    // and size, with their ink's bounds. Made once each, on the UI thread, which renders.
    private static readonly Dictionary<CharacterClass, IImmutableBrush> ClassMasks = [];
    private static readonly Dictionary<int, (Geometry Up, Geometry Down)> Arrows = [];
    private static readonly Dictionary<int, (IPen Edge, IPen Line)> PetRingPens = [];
    private static readonly Dictionary<int, (IPen Edge, IPen Legion, IPen Group, IPen Low)> RingPens = [];
    private static readonly Dictionary<(string Text, double Size), (Geometry Shape, Rect Ink)?> Ranks = [];
    private readonly List<MapMark> _marks = [];
    private MapScale _scale;
    private bool _faded, _calibrating;
    private MapLook _look;
    private double _pulse = 1;
    private (int EntityId, string Name)? _hover;

    // For the tests: the marks drawn, and how; the red rings' opacity; the name shown.
    internal IReadOnlyList<MapMark> Marks => _marks;

    internal (MapScale Scale, bool Faded, bool Calibrating, MapLook Look) Drawn => (_scale, _faded, _calibrating, _look);

    internal double Pulse => _pulse;

    internal (int EntityId, string Name)? Hovered => _hover;

    // What to draw, each frame: drawn anew only when it changed (the players are read, and your position runs on, in the
    // map's frames, 10-60 a second, MapViewModel; the creatures move about once a second). pulse: the red rings' opacity
    // (MapViewModel.Pulse), which changes at each map frame only while one shows.
    internal void Show(List<MapMark> marks, MapScale scale, bool faded, bool calibrating, MapLook look, double pulse = 1)
    {
        if ((scale, faded, calibrating, look, pulse) == (_scale, _faded, _calibrating, _look, _pulse) && marks.SequenceEqual(_marks))
            return;

        _marks.Clear();
        _marks.AddRange(marks);
        (_scale, _faded, _calibrating, _look, _pulse) = (scale, faded, calibrating, look, pulse);
        InvalidateVisual();
    }

    // The player whose disc (or its ring) is under the point, of a crowd the one drawn over the others; none elsewhere.
    internal MapMark? PlayerAt(Point point)
    {
        for (var i = _marks.Count - 1; i >= 0; i--)
        {
            if (_marks[i] is { Kind: MapMarkKind.EnemyPlayer or MapMarkKind.AllyPlayer } mark &&
                Point.Distance(point, ToScreen(mark.East, mark.South, _scale, Bounds.Size)) <= Reach(mark))
                return mark;
        }

        return null;
    }

    // The name over a player's icon (entity 0 or no name: none), drawn anew only when it changed; it goes by itself once
    // that player isn't drawn any more.
    internal void Hover(int entityId, string? name)
    {
        (int EntityId, string Name)? hover = entityId != 0 && name is not null ? (entityId, name) : null;
        if (hover == _hover)
            return;

        _hover = hover;
        InvalidateVisual();
    }

    // How far a player's disc reaches from its middle with its ring: the ring's line from the disc's edge out as wide as set
    // (so centred half that out), its dark edge 1 px further.
    private double Reach(in MapMark mark) => _look.PlayerIconSize / 2d + 1 + (mark.Ring != MapRing.None ? _look.RingWidth + 1 : 0);

    // The one place for the map's orientation and scale: metres east and south of you to a point of a map that size, from
    // its middle, its width spanning the zoom's metres, then stretched left-right and up-down as calibrated. North up, east
    // right, neither turned nor mirrored, as the game's minimap (measured on Dranactus, 1 Dec 2026).
    internal static Point ToScreen(float east, float south, MapScale scale, Size size)
    {
        var pixelsPerMeter = size.Width / scale.MetersAcross;
        return new Point(size.Width / 2 + east * pixelsPerMeter * (scale.StretchXPercent / 100d),
            size.Height / 2 + south * pixelsPerMeter * (scale.StretchYPercent / 100d));
    }

    public override void Render(DrawingContext context)
    {
        var size = Bounds.Size;
        using var faded = context.PushOpacity(_faded ? FadedOpacity : 1);
        if (_calibrating)
        {
            var middle = new Point(size.Width / 2, size.Height / 2);
            foreach (var pen in (IPen[])[WhiteEdge, WhiteLine])
            {
                context.DrawRectangle(null, pen, new Rect(size).Deflate(2));
                context.DrawLine(pen, middle - new Vector(CrossArm, 0), middle + new Vector(CrossArm, 0));
                context.DrawLine(pen, middle - new Vector(0, CrossArm), middle + new Vector(0, CrossArm));
            }
        }

        foreach (var mark in _marks)
        {
            var at = ToScreen(mark.East, mark.South, _scale, size);
            switch (mark.Kind)
            {
                case MapMarkKind.Monster:
                    Ring(context, at, MonsterRadius, WhiteEdge, WhiteLine);
                    break;
                case MapMarkKind.PetCreature:
                    // The gold line as wide as set from 6 px out, so it grows outward and the minimap's own dot shows
                    // inside at every width (the user's wish, 4 Dec 2026); 2 px at first, as before.
                    var wide = _look.PetRingWidth;
                    if (!PetRingPens.TryGetValue(wide, out var pens))
                        PetRingPens[wide] = pens = (new ImmutablePen(Dark, wide + 2), new ImmutablePen(Gold, wide));
                    Ring(context, at, PetRingInside + wide / 2d, pens.Edge, pens.Line);
                    break;
                case MapMarkKind.EnemyPlayer or MapMarkKind.AllyPlayer:
                    Player(context, mark, at, size);
                    break;
                case MapMarkKind.Square or MapMarkKind.SafeSquare:
                    Square(context, mark, size);
                    break;
                default:
                    // A Large Hidden Cube's diamond 1.4 times as large (the user's wish, 2 Dec 2026): a square turned 45°,
                    // as wide corner to corner as set, so its half side is that over 2√2; the arrow 2 px off its corner.
                    var across = mark.Kind == MapMarkKind.LargeCube ? _look.CubeIconSize * LargeCubeTimes : _look.CubeIconSize;
                    var half = across / (2 * Math.Sqrt(2));
                    using (context.PushOpacity(mark.Faded ? FadedOpacity : 1))
                    {
                        using (context.PushTransform(Matrix.CreateRotation(Math.PI / 4) * Matrix.CreateTranslation(at.X, at.Y)))
                            context.DrawRectangle(Gold, CubeRim, new Rect(-half, -half, 2 * half, 2 * half));
                        if (mark.Level != 0)
                            Arrow(context, mark.Level, at, across / 2, across / 2, size.Width);
                    }

                    break;
            }
        }

        if (_hover is { } hover)
            DrawName(context, hover, size);
    }

    // The hovered player's name, centred 2 px over their disc or its ring (under it where the map's top would cut it off) and
    // kept inside the map's width; nothing once they aren't drawn.
    private void DrawName(DrawingContext context, (int EntityId, string Name) hover, Size size)
    {
        foreach (var mark in _marks)
        {
            if (mark.EntityId != hover.EntityId)
                continue;

            var at = ToScreen(mark.East, mark.South, _scale, size);
            var text = new FormattedText(hover.Name, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, NameFace, NameSize, White);
            var (width, height) = (text.Width + 2 * NameSide, text.Height + 2 * NameTop);
            var reach = Reach(mark);
            var top = at.Y - reach - Gap - height;
            if (top < 0)
                top = at.Y + reach + Gap;
            var left = Math.Clamp(at.X - width / 2, 0, Math.Max(0, size.Width - width));
            context.DrawRectangle(Dark, NameEdge, new Rect(left, top, width, height), 3, 3);
            context.DrawText(text, new Point(left + NameSide, top + NameTop));
            return;
        }
    }

    // Hollow, so the minimap's own dot shows inside.
    private static void Ring(DrawingContext context, Point at, double radius, IPen edge, IPen line)
    {
        context.DrawEllipse(null, edge, at, radius, radius);
        context.DrawEllipse(null, line, at, radius, radius);
    }

    // A player: their class's icon filled red or green through the icon as a mask (a dot while the class isn't known) on a
    // disc of the map's dark, with a ring round the disc as wide as set (Ring width, 2 px at first) for one of your legion
    // (green) or your party or force (blue; red for a party member low on HP), its dark edge 1 px either side at every
    // width, as the pets' gold rings have; their rank in short where set, 2 px off the disc or its ring (beside it on the
    // other side where the map's edge would cut it off), its text half the icon's size and at least 9 px; and while they
    // stand above or below you a cube's green or red arrow, 2 px off the disc or its ring on its right, outside the rank
    // when that's on the right too or wider than the disc (both on the left at the map's right edge).
    // ponytail: an opacity mask per icon; with the players read ten times a second that's light even for a zerg's 400.
    // Tinted bitmaps made once per class and side are the upgrade if a big fight ever shows it.
    private void Player(DrawingContext context, MapMark mark, Point at, Size size)
    {
        var half = _look.PlayerIconSize / 2d;
        var disc = half + 1;
        var fill = mark.Kind == MapMarkKind.EnemyPlayer ? EnemyRed : AllyGreen;
        context.DrawEllipse(Dark, null, at, disc, disc);
        var outside = Reach(mark);
        if (mark.Ring != MapRing.None)
        {
            var wide = _look.RingWidth;
            if (!RingPens.TryGetValue(wide, out var pens))
                RingPens[wide] = pens = (new ImmutablePen(Dark, wide + 2), new ImmutablePen(AllyGreen, wide), new ImmutablePen(GroupBlue, wide), new ImmutablePen(EnemyRed, wide));
            var radius = disc + wide / 2d;
            if (mark.Ring == MapRing.LowHp)
            {
                // A party member low on HP (the user's wish, 16 Dec 2026): the red line breathes (Pulse), its dark edge stays.
                context.DrawEllipse(null, pens.Edge, at, radius, radius);
                using (context.PushOpacity(_pulse))
                    context.DrawEllipse(null, pens.Low, at, radius, radius);
            }
            else
                Ring(context, at, radius, pens.Edge, mark.Ring == MapRing.Group ? pens.Group : pens.Legion);
        }

        if (Mask(mark.Class) is { } mask)
        {
            var icon = new Rect(at.X - half, at.Y - half, 2 * half, 2 * half);
            using (context.PushOpacityMask(mask, icon))
                context.FillRectangle(fill, icon);
        }
        else
            context.DrawEllipse(fill, null, at, half / 2, half / 2);

        // How far the disc (or its ring) and its rank reach right and left of the middle, for the arrow: a rank beside it on
        // its side, one below, above or on it as far as it's wider than the disc (a 2-glyph CJK short form on the smallest
        // icons).
        var (right, left) = (outside, outside);
        // ponytail: each rank goes where it's set, so in a crowd ranks may cover each other or a neighbour's icon, and one
        // above or below isn't moved off the map's top or bottom edge; leave out or shift the ones that collide if that ever
        // reads badly.
        if (mark.Rank is { } text && Rank(text, Math.Max(9, half)) is { } rank)
        {
            var ink = rank.Ink;
            var placement = _look.RankPlacement switch
            {
                MapRankPlacement.Right when at.X + outside + Gap + ink.Width > size.Width => MapRankPlacement.Left,
                MapRankPlacement.Left when at.X - outside - Gap - ink.Width < 0 => MapRankPlacement.Right,
                _ => _look.RankPlacement,
            };
            // Where its ink's top left corner goes: centred under or over the disc, beside it centred up and down, or
            // centred on the icon.
            var corner = placement switch
            {
                MapRankPlacement.Above => new Point(at.X - ink.Width / 2, at.Y - outside - Gap - ink.Height),
                MapRankPlacement.Left => new Point(at.X - outside - Gap - ink.Width, at.Y - ink.Height / 2),
                MapRankPlacement.Right => new Point(at.X + outside + Gap, at.Y - ink.Height / 2),
                MapRankPlacement.OnTop => new Point(at.X - ink.Width / 2, at.Y - ink.Height / 2),
                _ => new Point(at.X - ink.Width / 2, at.Y + outside + Gap),
            };
            using (context.PushTransform(Matrix.CreateTranslation(corner.X - ink.X, corner.Y - ink.Y)))
            {
                context.DrawGeometry(null, RankEdge, rank.Shape);
                context.DrawGeometry(mark.HighRank ? Gold : White, null, rank.Shape);
            }

            if (placement == MapRankPlacement.Right)
                right += Gap + ink.Width;
            else if (placement == MapRankPlacement.Left)
                left += Gap + ink.Width;
            else
                right = left = Math.Max(outside, ink.Width / 2);
        }

        if (mark.Level != 0)
            Arrow(context, mark.Level, at, right, left, size.Width);
    }

    // A square of Ludra's Trial, as large as it is on the ground. The safe one with an arrow from you in the middle, from 4 px
    // out to 3 px off the square's side, or off the map's edge while the square lies beyond it; none where you stand on the
    // square or too near it for one (its middle within 12 m or so in a dungeon, at the map's first size).
    private void Square(DrawingContext context, MapMark mark, Size size)
    {
        const float half = SquareMeters / 2;
        var square = new Rect(ToScreen(mark.East - half, mark.South - half, _scale, size), ToScreen(mark.East + half, mark.South + half, _scale, size));
        if (mark.Kind == MapMarkKind.Square)
        {
            context.DrawRectangle(null, SquareLine, square);
            return;
        }

        context.DrawRectangle(SafeTint, SafeEdge, square);
        context.DrawRectangle(null, SafeLine, square);
        var middle = new Point(size.Width / 2, size.Height / 2);
        Vector way = square.Center - middle;
        var tip = way.Length * Math.Min(1 - Crossed(square.Width / 2, square.Height / 2), Crossed(middle.X, middle.Y)) - 3;
        var neck = tip - 8;
        // Not a number exactly in the square's middle.
        if (!(neck >= 4))
            return;

        // Drawn upwards, then turned towards the square.
        var arrow = new PolylineGeometry([new(0, -tip), new(5, -neck), new(1.5, -neck), new(1.5, -4), new(-1.5, -4), new(-1.5, -neck), new(-5, -neck)], isFilled: true);
        using (context.PushTransform(Matrix.CreateRotation(Math.Atan2(way.X, -way.Y)) * Matrix.CreateTranslation(middle.X, middle.Y)))
        {
            context.DrawGeometry(null, RankEdge, arrow);
            context.DrawGeometry(SafeGreen, null, arrow);
        }

        // The share of the way at which it has gone x px sideways or y px up or down.
        double Crossed(double x, double y) => Math.Min(x / Math.Abs(way.X), y / Math.Abs(way.Y));
    }

    // A cube's or a player's arrow, up in green while it lies above you, down in red below (MapMark.Level), as wide as set
    // and 2 px off what it belongs to, which reaches `right` px right of `at` and `left` px left of it: on the right, or on
    // the left where the map's edge would cut it off. Its tip half its width from its middle and its foot 3/8 of it the
    // other way, so 7/8 as tall as wide (as the first ones, 8 × 7 px).
    private void Arrow(DrawingContext context, int level, Point at, double right, double left, double width)
    {
        var wide = _look.ArrowSize;
        var x = at.X + right + Gap + wide <= width ? at.X + right + Gap + wide / 2d : at.X - left - Gap - wide / 2d;
        if (!Arrows.TryGetValue(wide, out var arrows))
            Arrows[wide] = arrows = (Shape(1), Shape(-1));
        using (context.PushTransform(Matrix.CreateTranslation(x, at.Y)))
            context.DrawGeometry(level > 0 ? OwnHeading.AboveBrush : OwnHeading.BelowBrush, CubeRim, level > 0 ? arrows.Up : arrows.Down);

        Geometry Shape(int up) => new PolylineGeometry([new(0, -up * wide / 2d), new(wide / 2d, up * wide * 3 / 8d), new(-wide / 2d, up * wide * 3 / 8d)], isFilled: true);
    }

    // A rank's outline at that size and its ink's bounds, made once per text and size (drawn twice: its dark edge, then its
    // fill); none for a text without glyphs. The text needs a brush, any: Avalonia leaves out a run without one, which
    // would leave no outline at all (the colour comes when it's drawn).
    private static (Geometry Shape, Rect Ink)? Rank(string text, double size)
    {
        if (Ranks.TryGetValue((text, size), out var rank))
            return rank;

        var shape = new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, RankFace, size, White).BuildGeometry(default);
        rank = shape is null ? null : (shape, shape.Bounds);
        Ranks[(text, size)] = rank;
        return rank;
    }

    private static IImmutableBrush? Mask(CharacterClass? characterClass)
    {
        if (characterClass is not { } known || DisplayIconCache.ResolveClassIcon(known) is not Bitmap icon)
            return null;

        if (!ClassMasks.TryGetValue(known, out var mask))
            ClassMasks[known] = mask = new ImageBrush(icon) { SourceRect = new RelativeRect(0, 0, 1, 0.5, RelativeUnit.Relative), Stretch = Stretch.Fill }.ToImmutable();
        return mask;
    }
}
