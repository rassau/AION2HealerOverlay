using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Cloris.Aion2Flow.Presentation;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.ViewModels;

namespace Cloris.Aion2Flow.Views;

// A player's details in a frame of their own (Open details in own frame, the user's wish, 7 Dec 2026): what a left click on
// their row shows, kept on its entry, fight and player (MainViewModel.OpenDetailsPopOut) until its cross; or a boss's review
// (BossReviewViewModel, build 157), as wide and high as its table (the screen permitting), also as that grows. It takes the mouse
// as the meter does (the meter's hand and Title line always clickable), fades with the details' opacity slider and is sized
// by its corner grip; DetailsPopOutWindowController places it, and hides and shows it with the meter.
public partial class DetailsPopOutWindow : Window
{
    private readonly SettingsFlyoutViewModel? _settings;
    private readonly UiScaleService? _uiScale;
    // By its grip.
    private bool _isSized;
    // The review's sides as the frame was last made to fit them.
    private bool _playersDown;
    // Where it belongs (Put), where that put it (anywhere else, it was dragged there), and whether that's over the meter.
    private (bool IsLeft, int Edge, int Top) _place;
    private PixelPoint _put;
    private bool _isOver;

    public DetailsPopOutWindow() => InitializeComponent();

    internal DetailsPopOutWindow(DetailsPanel details, SettingsFlyoutViewModel settings, UiScaleService uiScale) : this()
    {
        (Details, _settings, _uiScale) = (details, settings, uiScale);
        DataContext = details.View;
        Body.Content = new CombatantDetailsView();
        (MinWidth, Width, Height) = (Math.Round(AppFont.Fitted(680, 150)), Math.Round(AppFont.Fitted(920, 150)), Math.Round(AppFont.Fitted(720, 240)));
    }

    internal DetailsPopOutWindow(BossReviewViewModel review, SettingsFlyoutViewModel settings, UiScaleService uiScale) : this()
    {
        (Review, _settings, _uiScale) = (review, settings, uiScale);
        DataContext = review;
        Body.Content = new BossReviewView();
        var size = BossReviewView.SizeFor(review);
        (MinWidth, MinHeight, Width, Height, _playersDown) = (360, 190, size.Width, size.Height, review.PlayersDown);
        review.Built += () => Fit(review);
        AppFont.Changed += OnTextSizeChanged;
        Closed += (_, _) => AppFont.Changed -= OnTextSizeChanged;

        void OnTextSizeChanged() => Fit(review, anew: true);
    }

    // The frame's details, or the review it shows (neither only in the XAML loader's window).
    internal DetailsPanel? Details { get; }

    internal BossReviewViewModel? Review { get; }

    // Puts its edge at the meter (the right one, left of the meter) and its top where they belong, or as near as its size (in
    // pixels) has room on the screen.
    internal void Put((bool IsLeft, int Edge, int Top) place, PixelRect area, int width, int height)
    {
        _place = place;
        var x = place.IsLeft ? place.Edge - width : place.Edge;
        Position = new PixelPoint(Math.Clamp(x, area.X, Math.Max(area.X, area.Right - width)), Math.Clamp(place.Top, area.Y, Math.Max(area.Y, area.Bottom - height)));
        (_put, _isOver) = (Position, Position.X != x);
    }

    // A fight still going brings more attacks and players: the frame grows with its table until it's sized by its grip. To the
    // right and down, and where there's no room, away from the edge: the screen's or, left of the meter, the meter's. Not a side
    // that was dragged over such an edge. Anew (the sides switched, another text size) it takes the size it would open with,
    // smaller too, where it belongs: a table too wide for the room beside the meter lies over it (and grows there too), and the
    // next one is back at its edge, or where it was dragged.
    private void Fit(BossReviewViewModel review, bool anew = false)
    {
        if (_isSized || _uiScale is null || Screens.ScreenFromWindow(this) is not { WorkingArea: var area })
            return;

        var whole = BossReviewView.SizeFor(review) * _uiScale.GetWindowScale(this);
        var size = new Size(Math.Min(whole.Width, Math.Floor(area.Width * 0.92) / DesktopScaling), Math.Min(whole.Height, Math.Floor(area.Height * 0.92) / DesktopScaling));
        var (isLeft, isPut) = (Owner is Window owner && owner.Position.X > Position.X, Position == _put);
        if (anew || _playersDown != review.PlayersDown || (isPut && _isOver && size.Width > Width))
        {
            _playersDown = review.PlayersDown;
            var place = isPut ? _place : (isLeft, isLeft ? Position.X + Pixels(Width) : Position.X, Position.Y);
            (Width, Height) = (size.Width, size.Height);
            // By way of a place with room for it as it was and as it will be: else it could reach onto another screen for a moment,
            // and take that one's scale.
            Put(place, area, Pixels(Math.Max(size.Width, Bounds.Width)), Pixels(Math.Max(size.Height, Bounds.Height)));
            UpdateLayout();
            Put(place, area, Pixels(size.Width), Pixels(size.Height));
            return;
        }

        var (left, right) = isLeft ? (area.X, Math.Min(area.Right, ((Window)Owner!).Position.X)) : (Position.X, area.Right);
        var width = Math.Min(size.Width, (right - left) / DesktopScaling);
        if (width > Width && Position.X + Width * DesktopScaling <= right + 1)
            (Position, Width) = (Position.WithX(Math.Min(Position.X, right - Pixels(width))), width);
        if (size.Height > Height && Position.Y + Height * DesktopScaling <= area.Bottom + 1)
            (Position, Height) = (Position.WithY(Math.Min(Position.Y, area.Bottom - Pixels(size.Height))), size.Height);
        if (isPut)
            _put = Position;

        int Pixels(double side) => (int)Math.Round(side * DesktopScaling);
    }

    // Not FrameChrome: that would make this window the meter's place for the scenes.
    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        if (_settings is not { } settings)
            return;

        _uiScale?.RegisterWindow(this);
        // A size from the grip stays when the UI scale changes, as the skill monitor's.
        SizeChanged += (_, _) => _uiScale?.UpdateWindowBaseSize(this);
        FrameClickThrough.Attach(this, settings, SettingsFlyoutViewModel.MeterKey, FrameRoot, TitleLine);
        FrameLook.AttachDetail(this, FrameRoot, settings);
    }

    // Click-through while the game has focus as the meter's settings say (FrameClickThrough); the cross and the grip only
    // while the overlay has focus, and Windows sizes the frame only then (BeginResizeDrag needs it resizable).
    public void SetAppFocusPresentation(bool appFocused)
    {
        FrameRoot.Classes.Set("interactive", appFocused);
        CanResize = appFocused;
        FrameClickThrough.Of(this)?.SetAppFocused(appFocused);
    }

    private void CloseClicked(object? sender, RoutedEventArgs e) => Close();

    private void DragWindow(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            e.Handled = true;
            WindowDrag.Move(this, e);
        }
    }

    private void ResizeWindow(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            e.Handled = true;
            _isSized = true;
            BeginResizeDrag(WindowEdge.SouthEast, e);
        }
    }
}
