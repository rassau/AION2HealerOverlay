using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.Immutable;
using Avalonia.Platform;
using Cloris.Aion2Flow.ViewModels;

namespace Cloris.Aion2Flow.Controls;

// Your side's home map with its world bosses, in the frame "World bosses" (build 161, the user's wish, 31 Dec 2026;
// WorldBossesViewModel.Spots): each a dot where it stands, faint for one without a tick, white with the time left for one with a
// tick, green while it's up, and the next to come in gold with a ring round it; or the next three with a ring and their number, gold
// being what's ticked (build 162). Drawn anew only when something changed (Show). While the overlay has focus a dot has a hover text.
// North is up, as on the game's map.
public sealed class WorldBossMap : Control
{
    private const double TextSize = 11, Side = 3, Ring = 4;
    private static readonly IImmutableBrush Gold = new ImmutableSolidColorBrush(Color.Parse("#FFD35C")), Green = new ImmutableSolidColorBrush(Color.Parse("#6FD38A"));
    private static readonly IImmutableBrush Faint = new ImmutableSolidColorBrush(Color.Parse("#90FFFFFF"));
    private static readonly IPen Edge = new ImmutablePen(MapView.Dark, 1.5), RingEdge = new ImmutablePen(MapView.Dark, 4), GoldRing = new ImmutablePen(Gold, 2), WhiteRing = new ImmutablePen(MapView.White, 2);
    private static readonly Typeface Face = new(FontFamily.Default, weight: FontWeight.SemiBold);
    // Each side's picture, once it's needed.
    private static readonly Dictionary<uint, Bitmap> Pictures = [];
    private uint _map;
    private Point? _mouse;

    public WorldBossMap() => RenderOptions.SetBitmapInterpolationMode(this, BitmapInterpolationMode.HighQuality);

    internal IReadOnlyList<WorldBossSpot> Spots { get; private set; } = [];

    // For the tests: the times it wrote at its last drawing, and where.
    internal List<(string Text, Rect Place)> Texts { get; } = [];

    // map: 1110 or 1010, whose pictures are Assets/Images/Maps/<map>.webp; 0: none, nothing is drawn.
    internal void Show(uint map, IReadOnlyList<WorldBossSpot> spots)
    {
        // The hover texts change every second, what's drawn only in the last hour before a boss comes.
        var same = map == _map && spots.Select(Drawn).SequenceEqual(Spots.Select(Drawn));
        (_map, Spots) = (map, spots);
        Hover();
        if (!same)
            InvalidateVisual();

        static WorldBossSpot Drawn(WorldBossSpot spot) => spot with { Tip = string.Empty };
    }

    internal Point At(WorldBossSpot spot) => new(spot.X * Bounds.Width, spot.Y * Bounds.Height);

    public override void Render(DrawingContext context)
    {
        Texts.Clear();
        if (_map == 0)
            return;

        if (!Pictures.TryGetValue(_map, out var picture))
            Pictures[_map] = picture = new Bitmap(AssetLoader.Open(new Uri($"avares://Aion2Heal/Assets/Images/Maps/{_map}.webp")));
        var all = new Rect(Bounds.Size);
        context.DrawImage(picture, all);
        foreach (var spot in Spots.OrderBy(static spot => spot.Mark))
        {
            var (at, radius) = (At(spot), Radius(spot.Mark));
            if (spot.Mark == WorldBossMark.Next)
            {
                context.DrawEllipse(null, RingEdge, at, radius + Ring, radius + Ring);
                context.DrawEllipse(null, spot.Gold ? GoldRing : WhiteRing, at, radius + Ring, radius + Ring);
            }

            context.DrawEllipse(Brush(spot), Edge, at, radius, radius);
        }

        // The times, the next one's or three's first, then those of the others by their time: each right of its dot, or else left of it,
        // below or above, wherever it lies on no other time and no marked dot; one without such a place is left out (its hover text has
        // it), but never the next ones'.
        List<Rect> taken = [.. Spots.Where(static spot => spot.Mark != WorldBossMark.Plain).Select(spot => new Rect(At(spot), default(Size)).Inflate(Reach(spot.Mark)))];
        foreach (var spot in Spots.Where(static spot => spot.Left.Length > 0).OrderByDescending(static spot => spot.Mark))
        {
            var text = new FormattedText(spot.Left, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Face, TextSize, Brush(spot));
            var (at, size, off) = (At(spot), new Size(text.Width + 2 * Side, text.Height), Reach(spot.Mark) + 1);
            Rect[] places =
            [
                new(new Point(at.X + off, at.Y - size.Height / 2), size), new(new Point(at.X - off - size.Width, at.Y - size.Height / 2), size),
                new(new Point(at.X - size.Width / 2, at.Y + off), size), new(new Point(at.X - size.Width / 2, at.Y - off - size.Height), size),
            ];
            var free = Array.FindIndex(places, place => all.Contains(place) && !taken.Exists(place.Intersects));
            // A next one's then hides as few dots as it can, and none of the times before it.
            if (free < 0 && spot.Mark == WorldBossMark.Next)
                free = Array.IndexOf(places, places.MinBy(place => !all.Contains(place) ? int.MaxValue
                    : taken.Count(dot => place.Contains(dot.Center)) + (Texts.Exists(text => text.Place.Intersects(place)) ? taken.Count : 0)));
            if (free < 0)
                continue;

            taken.Add(places[free]);
            Texts.Add((spot.Left, places[free]));
            context.DrawRectangle(MapView.Dark, null, places[free], 3, 3);
            context.DrawText(text, places[free].TopLeft + new Point(Side, 0));
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        _mouse = e.GetPosition(this);
        Hover();
    }

    // The hover text of the boss under the mouse, which goes on counting while it's open; elsewhere none.
    private void Hover() =>
        ToolTip.SetTip(this, _mouse is { } mouse && Spots.MinBy(spot => Point.Distance(mouse, At(spot))) is { } spot && Point.Distance(mouse, At(spot)) <= 8 ? spot.Tip : null);

    private static double Radius(WorldBossMark mark) => mark switch { WorldBossMark.Plain => 2.5, WorldBossMark.Next => 4.5, _ => 3.5 };

    private static double Reach(WorldBossMark mark) => Radius(mark) + (mark == WorldBossMark.Next ? Ring + 2 : 1);

    private static IImmutableBrush Brush(WorldBossSpot spot) => spot.Mark switch
    {
        WorldBossMark.Plain => Faint,
        WorldBossMark.Up => Green,
        _ => spot.Gold ? Gold : MapView.White,
    };
}
