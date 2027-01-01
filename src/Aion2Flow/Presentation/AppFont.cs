using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Cloris.Aion2Flow.Controls;
using SkiaSharp;

namespace Cloris.Aion2Flow.Presentation;

// The font and the size of every text in the overlay (Settings > Visuals, build 166, the user's wishes, 1 Jan 2027): a font installed in Windows
// instead of the overlay's own, Segoe UI, and a text size apart from the frames' Scale. Both come in on the way into each text's own properties, so
// no style knows of them, and the open windows change at once. The boxes made for a text follow its size where they say so (Fits, Columns).
public static class AppFont
{
    internal const string Standard = "Segoe UI";
    private const string ResourceKey = "AppFont";

    // Family: null leaves each text its own. Size: by which every text's size is multiplied. Fit: by which the boxes' sizes are.
    internal sealed record Look(FontFamily? Family, double Size, double Fit);

    private static readonly AttachedProperty<Look?> LookProperty =
        AvaloniaProperty.RegisterAttached<StyledElement, StyledElement, Look?>("AppFont", inherits: true);

    // On a box made for a text: the sizes set on it follow the text size, but for so many pixels of them (pictures and gaps); also the row height of
    // an AnimatedItemsView and the icon size of an IconTextDisplay.
    public static readonly AttachedProperty<double> FitsProperty = AvaloniaProperty.RegisterAttached<Control, double>("Fits", typeof(AppFont), double.NaN);

    // A grid's columns as in ColumnDefinitions: those in pixels follow the text size, but for those with a "!" (pictures and buttons).
    public static readonly AttachedProperty<string?> ColumnsProperty = AvaloniaProperty.RegisterAttached<Grid, string?>("Columns", typeof(AppFont));

    private static readonly StyledProperty<double>[] BoxSizes =
    [
        Layoutable.WidthProperty, Layoutable.MinWidthProperty, Layoutable.MaxWidthProperty, Layoutable.HeightProperty, Layoutable.MinHeightProperty, Layoutable.MaxHeightProperty
    ];

    static AppFont()
    {
        TextElement.FontFamilyProperty.OverrideMetadata<StyledElement>(new StyledPropertyMetadata<FontFamily>(FontFamily.Default,
            coerce: static (element, family) => element.GetValue(LookProperty)?.Family ?? family));
        TextElement.FontSizeProperty.OverrideMetadata<StyledElement>(new StyledPropertyMetadata<double>(12,
            coerce: static (element, size) => size * (element.GetValue(LookProperty)?.Size ?? 1)));
        foreach (var property in BoxSizes)
            property.OverrideMetadata<Control>(new StyledPropertyMetadata<double>(coerce: Fitted));

        LookProperty.Changed.AddClassHandler<StyledElement>(static (element, _) =>
        {
            // Inherited values come coerced already.
            Coerce(element, TextElement.FontFamilyProperty);
            Coerce(element, TextElement.FontSizeProperty);
            if (element is not Control control)
                return;
            Refit(control);
            // The icons, smaller with the text: drawn as usual they would lose parts.
            if (control is Image)
                RenderOptions.SetBitmapInterpolationMode(control, control.GetValue(LookProperty) is { Fit: < 1 } ? BitmapInterpolationMode.MediumQuality : BitmapInterpolationMode.Unspecified);
            // The controls that draw their own text (Text below).
            control.InvalidateVisual();
        });
        FitsProperty.Changed.AddClassHandler<Control>(static (box, _) => Refit(box));
        ColumnsProperty.Changed.AddClassHandler<Grid>(static (grid, _) => Refit(grid));
    }

    public static double GetFits(Control box) => box.GetValue(FitsProperty);
    public static void SetFits(Control box, double fixedPart) => box.SetValue(FitsProperty, fixedPart);
    public static string? GetColumns(Grid grid) => grid.GetValue(ColumnsProperty);
    public static void SetColumns(Grid grid, string? columns) => grid.SetValue(ColumnsProperty, columns);

    // None: the overlay's own font at 100 %.
    internal static Look? Current { get; private set; }

    // After every change, with the windows' texts changed already.
    internal static event Action? Changed;

    // The same for a size worked out in code or dragged with a grip: as it is now (of its size at 100 % text), and back. The size set stays that at
    // 100 %, so it's the same again once the text is.
    internal static double Fitted(double size, double fixedPart = 0) => size > fixedPart ? fixedPart + (size - fixedPart) * (Current?.Fit ?? 1) : size;
    internal static double Unfitted(double size, double fixedPart = 0) => size > fixedPart ? fixedPart + (size - fixedPart) / (Current?.Fit ?? 1) : size;

    // A size set on a box, as its Fits says: in whole pixels, so that rows stay alike, and never less than its text needs.
    internal static double Fitted(AvaloniaObject box, double size) =>
        box.GetValue(LookProperty) is { } look && box.GetValue(FitsProperty) is var fixedPart && size > fixedPart ? Scaled(size, fixedPart, look.Fit) : size;

    private static double Scaled(double size, double fixedPart, double fit) => fit == 1 ? size : fixedPart + Math.Ceiling((size - fixedPart) * fit - 0.001);

    // For all windows, from the application's styles. A pop-up has the look from its window: with one of its own, one that's open (the ping and FPS
    // graphs) would keep it, as Avalonia doesn't tell it of the changed resource.
    internal static Style CreateTopLevelStyle() => new(static selector => selector.Is<Window>())
    {
        Setters = { new Setter(LookProperty, new DynamicResourceExtension(ResourceKey)) }
    };

    // name: one of Installed; any other, or one no longer installed, is the overlay's own.
    internal static void Choose(string? name, int percent)
    {
        var family = name is not null && Names.Contains(name) && HasText(name) ? new FontFamily(name) : null;
        Current = family is null && percent == 100 ? null : new Look(family, percent / 100d * (family is null ? 1 : Factor(family)), percent / 100d);
        Application.Current!.Resources[ResourceKey] = Current;
        Changed?.Invoke();
    }

    // The fonts installed in Windows that a text can have, by name.
    internal static string[] Installed() => [.. Names.Where(HasText).Order(StringComparer.CurrentCultureIgnoreCase)];

    // Those with a key are a font's other names, there once it's in use. Avalonia reads the list once a run.
    private static IEnumerable<string> Names => FontManager.Current.SystemFonts.Where(static family => family.Key is null).Select(static family => family.Name);

    // Not those without letters, digits and the dash of a missing number (NumericBlock takes none from another font). Nor symbol fonts (Wingdings and the
    // like), whose first character by their OS/2 table is in the private area and which Windows maps to the letters all the same. Nor those Avalonia
    // wouldn't find by their name again, as it takes a word like "Solid" in it for a weight.
    private static bool HasText(string name)
    {
        _ = new Typeface(name).Normalize(out var found);
        using var face = found == name ? SKFontManager.Default.MatchFamily(name) : null;
        return face is not null && face.ContainsGlyphs("0123456789AZaz%.,–") &&
            !(face.TryGetTableData(0x4F532F32, out var table) && table is { Length: > 65 } && table[64] >= 0xF0);
    }

    // A font's name in that font, as outlines on a baseline at 0 (Controls.FontName): a text would have the chosen font as every other, and Avalonia would
    // keep each font shown in memory until the overlay ends, some 200 MB for all of them. None for a name with letters its font doesn't have.
    internal static Geometry? Outline(string name, double size)
    {
        using var face = SKFontManager.Default.MatchFamily(name);
        if (face?.ContainsGlyphs(name) != true)
            return null;

        using var font = new SKFont(face, (float)size);
        using var outline = font.GetTextPath(name, new SKPoint(0, 0));
        // F1: where a letter's parts overlap it stays filled.
        return Geometry.Parse("F1" + outline.ToSvgPathData());
    }

    // A text a control draws itself.
    internal static FormattedText Text(string text, double size, IBrush? brush, FontWeight weight = FontWeight.Normal) =>
        new(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(Current?.Family ?? FontFamily.Default, weight: weight), size * (Current?.Size ?? 1), brush);

    // At most 1: how much smaller the font has to be for its digits and its letters to take no more room than Segoe UI's. Its bold ones may take more:
    // Verdana's are a tenth wider then, and every box has that to spare (measured in all windows).
    private static double Factor(FontFamily family)
    {
        return Math.Min(1, ((string[])["0123456789", "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ"])
            .Min(text => Width(new FontFamily(Standard), text) / Width(family, text)));

        static double Width(FontFamily family, string text) =>
            new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(family), 100, null).Width;
    }

    private static void Coerce(AvaloniaObject element, AvaloniaProperty property)
    {
        if (element.IsSet(property))
            element.CoerceValue(property);
    }

    private static void Refit(Control box)
    {
        if (box.IsSet(FitsProperty))
        {
            foreach (var property in BoxSizes)
                Coerce(box, property);
            Coerce(box, AnimatedItemsView.ItemHeightProperty);
            Coerce(box, IconTextDisplay.IconSizeProperty);
        }

        if (box is Grid grid && grid.GetValue(ColumnsProperty) is { } columns)
        {
            var fit = box.GetValue(LookProperty)?.Fit ?? 1;
            grid.ColumnDefinitions = [.. columns.Split(',').Select(column =>
            {
                var width = GridLength.Parse(column.TrimEnd('!'));
                return new ColumnDefinition(width.IsAbsolute && !column.EndsWith('!') ? new GridLength(Scaled(width.Value, 0, fit)) : width);
            })];
        }
    }
}
