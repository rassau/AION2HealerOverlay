using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Cloris.Aion2Flow.ViewModels;

namespace Cloris.Aion2Flow.Controls;

// The calibration: how many metres the map's width spans (the zoom) and, on top of it, its stretch left-right (X) and
// up-down (Y) in percent, for a minimap whose width and height don't fit the same zoom.
internal readonly record struct MapScale(int MetersAcross, int StretchXPercent, int StretchYPercent);

// The map frame's marks (MapViewModel) top-down over the game's minimap: you in the middle, as many metres across its
// width as the zoom says, so a frame sized with the minimap keeps the minimap's scale. A pet's creature is a gold ring
// round the minimap's own dot, a Hidden Cube a gold diamond (an arrow beside it when it lies above or below you, both
// faded while the cube is out of your range); while calibrating a white ring round each monster with a minimap dot, a cross
// where you stand and the map's edge. All of it faded while your position is a guess. Drawn anew only when something
// changed (Show).
public sealed class MapView : Control
{
    private const double RingRadius = 7, MonsterRadius = 9, CubeHalf = 4, CrossArm = 6, FadedOpacity = 0.45, LevelArrowRight = 12;
    // A cube's arrow beside its diamond: up when it lies above you, down below (MapMark.Level), in the 3D arrows' green and red.
    private static readonly Geometry ArrowUp = Geometry.Parse("M0,-4 L4,3 L-4,3 Z"), ArrowDown = Geometry.Parse("M0,4 L4,-3 L-4,-3 Z");
    private static readonly IImmutableBrush Dark = new ImmutableSolidColorBrush(Color.Parse("#C0101418"));
    private static readonly IImmutableBrush Gold = HiddenCubesViewModel.CubeBrush.ToImmutable();
    // Each line with a dark edge either side, so it reads on light and dark ground alike.
    private static readonly IPen GoldLine = new ImmutablePen(Gold, 2), GoldEdge = new ImmutablePen(Dark, 4);
    private static readonly IPen WhiteLine = new ImmutablePen(new ImmutableSolidColorBrush(Colors.White), 1.5), WhiteEdge = new ImmutablePen(Dark, 3.5);
    private static readonly IPen CubeRim = new ImmutablePen(Dark, 1.5);
    private readonly List<MapMark> _marks = [];
    private MapScale _scale;
    private bool _faded, _calibrating;

    // For the tests: the marks drawn, and how.
    internal IReadOnlyList<MapMark> Marks => _marks;

    internal (MapScale Scale, bool Faded, bool Calibrating) Drawn => (_scale, _faded, _calibrating);

    // What to draw, each frame: drawn anew only when it changed (your position and the creatures move about once a second).
    internal void Show(List<MapMark> marks, MapScale scale, bool faded, bool calibrating)
    {
        if ((scale, faded, calibrating) == (_scale, _faded, _calibrating) && marks.SequenceEqual(_marks))
            return;

        _marks.Clear();
        _marks.AddRange(marks);
        (_scale, _faded, _calibrating) = (scale, faded, calibrating);
        InvalidateVisual();
    }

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
                    Ring(context, at, RingRadius, GoldEdge, GoldLine);
                    break;
                default:
                    using (context.PushOpacity(mark.Faded ? FadedOpacity : 1))
                    {
                        using (context.PushTransform(Matrix.CreateRotation(Math.PI / 4) * Matrix.CreateTranslation(at.X, at.Y)))
                            context.DrawRectangle(Gold, CubeRim, new Rect(-CubeHalf, -CubeHalf, 2 * CubeHalf, 2 * CubeHalf));
                        if (mark.Level != 0)
                        {
                            // Right of the diamond, or left of it where the map's edge would cut the arrow off.
                            var beside = at.X + LevelArrowRight + 6 <= size.Width ? LevelArrowRight : -LevelArrowRight;
                            using (context.PushTransform(Matrix.CreateTranslation(at.X + beside, at.Y)))
                                context.DrawGeometry(mark.Level > 0 ? OwnHeading.AboveBrush : OwnHeading.BelowBrush, CubeRim, mark.Level > 0 ? ArrowUp : ArrowDown);
                        }
                    }

                    break;
            }
        }
    }

    // Hollow, so the minimap's own dot shows inside.
    private static void Ring(DrawingContext context, Point at, double radius, IPen edge, IPen line)
    {
        context.DrawEllipse(null, edge, at, radius, radius);
        context.DrawEllipse(null, line, at, radius, radius);
    }
}
