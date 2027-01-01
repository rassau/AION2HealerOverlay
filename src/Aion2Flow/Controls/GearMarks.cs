using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace Cloris.Aion2Flow.Controls;

// What a player wears in the Abyss Outland (Players in sight; the user's wish, 31 Dec 2026): a small picture of each of the six
// slots, from the left weapon, guard, helm, breastplate, greaves and boots, in the colour of the piece in it, faint while it's
// empty, all as large as its MaxWidth makes them. Without a Gear, as everywhere else, it takes no room.
public sealed class GearMarks : Control
{
    // As OutlandFighter has it, 3 bits a slot from the lowest up: 5 green, 4 blue, 3 yellow, 0 empty.
    public static readonly StyledProperty<int?> GearProperty = AvaloniaProperty.Register<GearMarks, int?>(nameof(Gear));

    // Each slot 11 px square, 1 px between them.
    private const double Side = 11, Step = 12, Across = 6 * Step - 1;
    private static readonly Geometry[] Slots =
    [
        Geometry.Parse("M11 0V2.7L5.6 8.1 2.9 5.4 8.3 0ZM2.2 4.5 6.5 8.8 5.4 9.9 1.1 5.6ZM2.7 7.1 3.9 8.3 1.2 11 0 9.8Z"),
        Geometry.Parse("M5.5 0 10.5 1.6V5.4C10.5 8.2 8.4 10.1 5.5 11 2.6 10.1 .5 8.2 .5 5.4V1.6Z"),
        Geometry.Parse("M5.5 0C8.7 0 10.5 2.2 10.5 5.2V11H7.6V6.2H3.4V11H.5V5.2C.5 2.2 2.3 0 5.5 0Z"),
        Geometry.Parse("M3.4 .4C4 1.8 7 1.8 7.6 .4L11 2 9.9 5.3 8.8 4.8V10.6H2.2V4.8L1.1 5.3 0 2Z"),
        Geometry.Parse("M1.9 .4H9.1L10 10.6H6.8L5.5 4.6 4.2 10.6H1Z"),
        Geometry.Parse("M2.2 .4H6.6V5.8L9.6 7.2C10.5 7.6 10.8 8.4 10.8 10.6H2.2Z")
    ];
    private static readonly IImmutableBrush Green = Brush("#5FD85F"), Blue = Brush("#4DA8FF"), Yellow = Brush("#FFD33D"), Empty = Brush("#38FFFFFF");
    // Reads on the bar behind a line too, whatever its class's colour.
    private static readonly IPen Edge = new ImmutablePen(Brush("#E0101418"), 2, lineJoin: PenLineJoin.Round);

    static GearMarks()
    {
        AffectsRender<GearMarks>(GearProperty);
        AffectsMeasure<GearMarks>(GearProperty);
    }

    public int? Gear
    {
        get => GetValue(GearProperty);
        set => SetValue(GearProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize) => Gear is null ? default : new Size(Across, Side) * Scale;

    private double Scale => double.IsInfinity(MaxWidth) ? 1 : MaxWidth / Across;

    public override void Render(DrawingContext context)
    {
        if (Gear is not { } gear)
            return;

        // For the hover text between the pictures too.
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        for (var i = 0; i < Slots.Length; i++)
        {
            var brush = (gear >> 3 * i & 7) switch { 5 => Green, 4 => Blue, 3 => Yellow, _ => Empty };
            using (context.PushTransform(Matrix.CreateTranslation(i * Step, 0) * Matrix.CreateScale(Scale, Scale)))
            {
                if (brush != Empty)
                    context.DrawGeometry(null, Edge, Slots[i]);
                context.DrawGeometry(brush, null, Slots[i]);
            }
        }
    }

    private static ImmutableSolidColorBrush Brush(string color) => new(Color.Parse(color));
}
