using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.ViewModels;

namespace Cloris.Aion2Flow.Views;

// A player's details in a frame of their own (Open details in own frame, the user's wish, 7 Dec 2026): what a left click on
// their row shows, kept on its entry, fight and player (MainViewModel.OpenDetailsPopOut) until its cross. It takes the mouse
// as the meter does (the meter's hand and Title line always clickable), fades with the details' opacity slider and is sized
// by its corner grip; DetailsPopOutWindowController places it, and hides and shows it with the meter.
public partial class DetailsPopOutWindow : Window
{
    private readonly SettingsFlyoutViewModel? _settings;
    private readonly UiScaleService? _uiScale;

    public DetailsPopOutWindow() => InitializeComponent();

    internal DetailsPopOutWindow(DetailsPanel details, SettingsFlyoutViewModel settings, UiScaleService uiScale) : this()
    {
        (Details, _settings, _uiScale) = (details, settings, uiScale);
        DataContext = details.View;
    }

    // The frame's details (none only in the XAML loader's window).
    internal DetailsPanel? Details { get; }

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
            BeginResizeDrag(WindowEdge.SouthEast, e);
        }
    }
}
