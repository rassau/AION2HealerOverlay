using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace Cloris.Aion2Flow.Controls;

// The pace line on a boss's HP bar (BossFocusViewModel.PaceRatio): upright where the bar's fill would end at Ratio, 0 for
// none. Laid over a BossFocusProgressBar of the same size.
public sealed class BossPaceLine : Control
{
    public static readonly StyledProperty<double> RatioProperty = AvaloniaProperty.Register<BossPaceLine, double>(nameof(Ratio));

    // Light blue: it runs behind the white HP numbers.
    private static readonly ImmutableSolidColorBrush LineBrush = new(Color.FromRgb(0x5C, 0xE1, 0xFF));
    private static readonly ImmutableSolidColorBrush EdgeBrush = new(Colors.Black, 0.75);

    static BossPaceLine() => AffectsRender<BossPaceLine>(RatioProperty);

    public double Ratio
    {
        get => GetValue(RatioProperty);
        set => SetValue(RatioProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        if (Ratio <= 0)
            return;

        // The bar's own frame and chamfer (the BossFocusHpBar style).
        var bar = BossFocusProgressBarGeometry.Create((float)Bounds.Width, (float)Bounds.Height, 8, 2);
        var x = Math.Round(bar.InnerLeft + bar.InnerWidth * Math.Min(Ratio, 1));
        context.FillRectangle(EdgeBrush, new Rect(x - 2, 0, 4, Bounds.Height));
        context.FillRectangle(LineBrush, new Rect(x - 1, 0, 2, Bounds.Height));
    }
}
