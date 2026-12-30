using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Cloris.Aion2Flow.ViewModels;

namespace Cloris.Aion2Flow.Controls;

// The floor at Ludra's Trial from above (LudraTrialWindow), north up and east right like the game's minimap: its 6 x 6
// squares and, while a trial runs, the safe one in the map's green, a bit bolder than there as it's large here and filled in
// while it protects you, you as a white dot and a green line from you to its middle unless you stand on it. Dot and line
// faded while your position is a guess, neither while it isn't known. Drawn anew only when something changed (Show).
public sealed class LudraTrialView : Control
{
    private static readonly IPen SafeLine = new ImmutablePen(MapView.SafeGreen, 3, lineCap: PenLineCap.Round), SafeEdge = new ImmutablePen(MapView.Dark, 5, lineCap: PenLineCap.Round);
    private static readonly IPen DotEdge = new ImmutablePen(MapView.Dark, 2);
    private LudraTrial? _trial;

    // Null: the empty floor. True: it's drawn anew.
    internal bool Show(LudraTrial? trial)
    {
        if (trial == _trial)
            return false;

        _trial = trial;
        InvalidateVisual();
        return true;
    }

    public override void Render(DrawingContext context)
    {
        // Six squares with room round them for your dot (a sixth of a square) and its edge, so it isn't cut on the floor's edge;
        // their lines on whole pixels, so they stay thin.
        var square = (Math.Min(Bounds.Width, Bounds.Height) - 3) / (6 + 2 / 6d);
        var radius = Math.Max(3, square / 6);
        double At(float squares) => radius + 1.5 + squares * square;
        double Line(int index) => Math.Floor(At(index)) + 0.5;
        for (var i = 0; i <= 6; i++)
        {
            context.DrawLine(MapView.SquareLine, new Point(Line(i), Line(0) - 0.5), new Point(Line(i), Line(6) + 0.5));
            context.DrawLine(MapView.SquareLine, new Point(Line(0) - 0.5, Line(i)), new Point(Line(6) + 0.5, Line(i)));
        }

        if (_trial is not { } trial)
            return;

        var safe = new Rect(new Point(Line(trial.Column), Line(trial.Row)), new Point(Line(trial.Column + 1), Line(trial.Row + 1)));
        context.DrawRectangle(trial.Protected ? MapView.SafeGreen : MapView.SafeTint, SafeEdge, safe);
        context.DrawRectangle(null, SafeLine, safe);
        if (trial.You is not { } you)
            return;

        using var faded = context.PushOpacity(trial.Guessed ? MapView.FadedOpacity : 1);
        var at = new Point(At(you.X), At(you.Y));
        // Inside its four sides, not on them: at the floor's edge you may be anywhere beyond it.
        if (!(you.X > trial.Column && you.X < trial.Column + 1 && you.Y > trial.Row && you.Y < trial.Row + 1))
        {
            // From the dot's edge on, or it would show through the faded dot.
            Vector way = safe.Center - at;
            var from = at + way * ((radius + 2) / way.Length);
            context.DrawLine(SafeEdge, from, safe.Center);
            context.DrawLine(SafeLine, from, safe.Center);
        }

        context.DrawEllipse(MapView.White, DotEdge, at, radius, radius);
    }
}
