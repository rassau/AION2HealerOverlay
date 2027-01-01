using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Cloris.Aion2Flow.Markups;
using Cloris.Aion2Flow.Presentation;
using Cloris.Aion2Flow.ViewModels;

namespace Cloris.Aion2Flow.Views;

// A boss's review in its frame (DetailsPopOutWindow).
public partial class BossReviewView : UserControl
{
    // Scrolled sideways: what the rows are about moves along, and the cells end where it does.
    public static readonly StyledProperty<ITransform?> HeadShiftProperty = AvaloniaProperty.Register<BossReviewView, ITransform?>(nameof(HeadShift));
    public static readonly StyledProperty<Geometry?> CellClipProperty = AvaloniaProperty.Register<BossReviewView, Geometry?>(nameof(CellClip));

    public BossReviewView() => InitializeComponent();

    // The list of BossReviewColours.
    public static IReadOnlyList<LocalizedString> Colours { get; } =
        [LocalizedString.For("BossReview_MaxPerPlayer"), LocalizedString.For("BossReview_MapPerPlayer"), LocalizedString.For("BossReview_MapPerAttack"), LocalizedString.For("BossReview_MapOverAll")];

    public ITransform? HeadShift
    {
        get => GetValue(HeadShiftProperty);
        set => SetValue(HeadShiftProperty, value);
    }

    public Geometry? CellClip
    {
        get => GetValue(CellClipProperty);
        set => SetValue(CellClipProperty, value);
    }

    // A frame that shows the whole table, with its title line and margins. Beside it there's room for a scroll bar, or a frame
    // made lower would need one below too; below it only for one wider than most screens. No narrower than the choices above it.
    internal static Size SizeFor(BossReviewViewModel review)
    {
        var width = Fitted(review.PlayersDown ? 150 : 250, 10) + Fitted(84, 8) * review.Columns.Count + 44;
        return new Size(Math.Max(width, Fitted(600, 136)), (review.PlayersDown ? Fitted(192, 80) : Fitted(148, 84)) + Fitted(22) * (review.Top.Count + Math.Max(review.Rows.Count, 4)) + (width < 2_200 ? 0 : 20));

        // In whole pixels, as the boxes themselves.
        static double Fitted(double size, double fixedPart = 0) => Math.Ceiling(AppFont.Fitted(size, fixedPart) - 0.001);
    }

    // The rows' own scrolling comes here too, and changes nothing.
    private void OnScrolled(object? sender, ScrollChangedEventArgs e)
    {
        var x = ((ScrollViewer)sender!).Offset.X;
        if (x != (HeadShift?.Value.M31 ?? 0))
            (HeadShift, CellClip) = x > 0 ? (new TranslateTransform(x, 0), new RectangleGeometry(new Rect(x, 0, 100_000, 100_000))) : (null, null);
    }
}
