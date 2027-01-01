using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Cloris.Aion2Flow.Presentation;

namespace Cloris.Aion2Flow.Controls;

// A font's name in that font, in the list of fonts (Settings > Visuals, build 167, the user's wish, 1 Jan 2027), as large as its Height makes it.
public sealed class FontName : Control
{
    public static readonly StyledProperty<string?> FontProperty = AvaloniaProperty.Register<FontName, string?>(nameof(Font));

    static FontName() => AffectsRender<FontName>(FontProperty, TextElement.ForegroundProperty);

    public string? Font
    {
        get => GetValue(FontProperty);
        set => SetValue(FontProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        if (Font is not { } name)
            return;

        // 15 px on a line of 22, where the tallest and the deepest of Windows' fonts stay within it.
        var (scale, brush) = (Bounds.Height / 22, TextElement.GetForeground(this));
        if (AppFont.Outline(name, 15 * scale) is { } outline)
            using (context.PushTransform(Matrix.CreateTranslation(0, 15.5 * scale)))
                context.DrawGeometry(brush, null, outline);
        else
            context.DrawText(AppFont.Text(name, 15, brush), default);
    }
}
