using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.ViewModels;
using CommunityToolkit.Mvvm.DependencyInjection;

namespace Cloris.Aion2Flow.Views;

// The pet farming frame: placed anywhere, with its own size and opacity, its arrows and distances on the sides its
// settings say, and like the group frame see-through for the mouse while the game has focus.
public partial class PetFarmingWindow : Window
{
    private readonly AvaloniaFrameClockService _frameClock;
    private readonly LocalizationService _localization;
    private readonly UiScaleService _uiScale;
    private readonly SettingsService _settingsService;
    private readonly DispatcherTimer _persistPositionTimer;
    private bool _frameClockAttached;

    public PetFarmingWindow()
        : this(
            Ioc.Default.GetRequiredService<AvaloniaFrameClockService>(),
            Ioc.Default.GetRequiredService<LocalizationService>(),
            Ioc.Default.GetRequiredService<UiScaleService>(),
            Ioc.Default.GetRequiredService<SettingsService>())
    {
    }

    public PetFarmingWindow(AvaloniaFrameClockService frameClock, LocalizationService localization, UiScaleService uiScale, SettingsService settingsService)
    {
        _frameClock = frameClock;
        _localization = localization;
        _uiScale = uiScale;
        _settingsService = settingsService;
        _persistPositionTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
        _persistPositionTimer.Tick += (_, _) =>
        {
            _persistPositionTimer.Stop();
            PersistPosition();
        };
        InitializeComponent();
        _localization.LanguageChanged += OnLanguageChanged;
        OnLanguageChanged(null, EventArgs.Empty);
    }

    public new PetFarmingViewModel DataContext
    {
        get => (PetFarmingViewModel)base.DataContext!;
        set => base.DataContext = value;
    }

    // Click-through while the game has focus as its settings say (FrameClickThrough, from its chrome).
    public void SetAppFocusPresentation(bool appFocused)
    {
        FrameRoot.Classes.Set("interactive", appFocused);
        FrameClickThrough.Of(this)?.SetAppFocused(appFocused);
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        if (_settingsService.Current.PetFarmingPosition is { } position)
            Position = new PixelPoint(position.X, position.Y);
        PositionChanged += (_, _) =>
        {
            _persistPositionTimer.Stop();
            _persistPositionTimer.Start();
        };
        var settings = DataContext.Settings;
        ApplySides();
        settings.PropertyChanged += OnSettingsChanged;
        FrameLook.Attach(this, settings, static s => s.PetFarmingOpacityPercent, static s => s.PetFarmingScalePercent, _uiScale);
        FrameChrome.Attach(this, FrameRoot, TitleLine, settings, SettingsFlyoutViewModel.PetFarmingKey);
        FrameChrome.AttachHand(this, HandButton, settings, SettingsFlyoutViewModel.PetFarmingKey);
        if (_frameClockAttached)
            return;

        _frameClockAttached = true;
        _frameClock.Frame += OnAnimationFrame;
        _frameClock.Attach(this);
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        _persistPositionTimer.Stop();
        PersistPosition();
        base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        _localization.LanguageChanged -= OnLanguageChanged;
        if (base.DataContext is PetFarmingViewModel viewModel)
            viewModel.Settings.PropertyChanged -= OnSettingsChanged;
        if (_frameClockAttached)
        {
            _frameClock.Frame -= OnAnimationFrame;
            _frameClock.Detach(this);
            _frameClockAttached = false;
        }

        base.OnClosed(e);
    }

    // Also while minimized: the sound needs the creatures in sight.
    private void OnAnimationFrame(object? sender, AvaloniaFrameEventArgs e) => DataContext.ProcessUiFrame();

    private void SettingsClicked(object? sender, RoutedEventArgs e) => SettingsWindow.Open(DataContext.Settings, SettingsTab.PetFarming, _uiScale);

    private void EyeClicked(object? sender, RoutedEventArgs e) => DataContext.Settings.ToggleMinimized(SettingsFlyoutViewModel.PetFarmingKey);

    private void CloseClicked(object? sender, RoutedEventArgs e) => DataContext.Settings.PetFarmingEnabled = false;

    private void OnLanguageChanged(object? sender, EventArgs e) => FrameTitle.Text = _localization["PetFarming_Title"];

    private void OnSettingsChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(SettingsFlyoutViewModel.PetFarmingArrowSide) or nameof(SettingsFlyoutViewModel.PetFarmingDistanceSide)
            or nameof(SettingsFlyoutViewModel.ShowDirectionArrows))
            ApplySides();
    }

    // Where the arrow and the distance go (see the window's styles): a class for each that's left or off, as the group
    // frame does; both off while the direction arrows are (build 138). The name's width is fixed, so the frame keeps its
    // top left corner whatever the sides.
    private void ApplySides()
    {
        var settings = DataContext.Settings;
        var arrows = settings.ShowDirectionArrows;
        Apply("arrow", arrows ? settings.PetFarmingArrowSide : GroupFrameSide.Off);
        Apply("distance", arrows ? settings.PetFarmingDistanceSide : GroupFrameSide.Off);

        void Apply(string part, GroupFrameSide side)
        {
            FrameRoot.Classes.Set(part + "Left", side == GroupFrameSide.Left);
            FrameRoot.Classes.Set(part + "Off", side == GroupFrameSide.Off);
        }
    }

    // Not once it's closed (see GroupFrameWindow.PersistPosition).
    private void PersistPosition()
    {
        if (PlatformImpl is null)
            return;

        var corner = new System.Drawing.Point(Position.X, Position.Y);
        _settingsService.Update(settings => settings.PetFarmingPosition = corner);
    }

    private void DragWindow(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            e.Handled = true;
            WindowDrag.Move(this, e);
        }
    }
}
