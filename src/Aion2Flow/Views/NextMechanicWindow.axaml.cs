using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Cloris.Aion2Flow.Capture;
using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.Controls;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.ViewModels;
using CommunityToolkit.Mvvm.DependencyInjection;

namespace Cloris.Aion2Flow.Views;

// The frame "Next mechanic" (build 154, the user's wish, 28 Dec 2026): what the boss casts now or casts next, what follows it
// and what landed last (NextMechanicViewModel). Turned on by its button in the meter's title line (off at first), it shows
// nothing while the game has focus until a boss casts something, and nothing again once the fight is over. While the overlay
// has focus it shows an empty body, to place it. The mouse always goes through it while the game has focus, as through the
// frame for Ludra's Trial (LudraTrialWindow, which this one goes by).
public partial class NextMechanicWindow : Window
{
    private readonly SettingsFlyoutViewModel _settings;
    private readonly SettingsService _settingsService;
    private readonly UiScaleService _uiScale;
    private readonly BossMechanics _mechanics;
    private readonly DispatcherTimer _persistPositionTimer = new() { Interval = TimeSpan.FromMilliseconds(300) };

    public NextMechanicWindow()
        : this(Ioc.Default.GetRequiredService<SettingsFlyoutViewModel>(), Ioc.Default.GetRequiredService<SettingsService>(), Ioc.Default.GetRequiredService<UiScaleService>(),
            Ioc.Default.GetRequiredService<WinDivertCaptureService>(), Ioc.Default.GetRequiredService<BossMechanics>())
    {
    }

    internal NextMechanicWindow(SettingsFlyoutViewModel settings, SettingsService settingsService, UiScaleService uiScale, WinDivertCaptureService captureService, BossMechanics mechanics)
    {
        _settings = settings;
        _settingsService = settingsService;
        _uiScale = uiScale;
        _mechanics = mechanics;
        Mechanic = new NextMechanicViewModel(captureService, mechanics, settings);
        _persistPositionTimer.Tick += (_, _) =>
        {
            _persistPositionTimer.Stop();
            PersistPosition();
        };
        // The next step is set first: a DispatcherTimer stops for good once a handler of its throws.
        Clock.Tick += (_, _) =>
        {
            Clock.Stop();
            Clock.Start();
            Step();
        };
        DataContext = settings;
        InitializeComponent();
        // Where it was last, while that's on a screen.
        if (settingsService.Current.NextMechanicPosition is { } corner && settings.IsOnScreen?.Invoke(corner) != false)
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Position = new PixelPoint(corner.X, corner.Y);
        }
    }

    internal NextMechanicViewModel Mechanic { get; }

    // While the window is open, folded or not, as the fights go on (the tests stop it: they have no capture, so its steps
    // would end their fight).
    internal DispatcherTimer Clock { get; } = new() { Interval = TimeSpan.FromMilliseconds(100) };

    // Open while NextMechanicEnabled is on and its feature isn't switched off, for as long as owner (the meter) is open. The
    // bosses' mechanics are asked for only then: the first one to (this frame or the settings' list) has them read.
    internal static void Follow(Window owner, SettingsFlyoutViewModel settings, SettingsService settingsService, UiScaleService uiScale, WinDivertCaptureService captureService,
        Func<BossMechanics> mechanics) =>
        FocusClickThrough.Follow(owner, settings, SettingsFlyoutViewModel.NextMechanicKey, () => new NextMechanicWindow(settings, settingsService, uiScale, captureService, mechanics()));

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        PositionChanged += (_, _) =>
        {
            _persistPositionTimer.Stop();
            _persistPositionTimer.Start();
        };
        FrameLook.Attach(this, _settings, static s => s.NextMechanicOpacityPercent, static s => s.NextMechanicScalePercent, _uiScale);
        FrameChrome.Attach(this, FrameRoot, TitleLine, _settings, SettingsFlyoutViewModel.NextMechanicKey);
        // After the chrome: it takes over the chrome's FrameClickThrough.
        FocusClickThrough.Attach(this, SettingsFlyoutViewModel.NextMechanicKey);
        TopmostFollower.Attach(this, _settings);
        BossCasts.Listen(_mechanics.Openers);
        Clock.Start();
        Step();
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        _persistPositionTimer.Stop();
        PersistPosition();
        // Closed by Alt+F4 it's turned off, once it's gone: its button is gold only while it's on.
        if (e is { CloseReason: WindowCloseReason.WindowClosing, IsProgrammatic: false })
            Dispatcher.UIThread.Post(() => _settings.NextMechanicEnabled = false);
        base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        Clock.Stop();
        BossCasts.Listen(null);
        base.OnClosed(e);
    }

    private void Step()
    {
        Mechanic.ProcessUiFrame();
        Refresh();
    }

    // What the frame says now. The window goes by its content again at every step too: a drag may stop that (WindowDrag), and
    // a frame made larger would be cut off.
    internal void Refresh()
    {
        var shown = Mechanic.Shown;
        Classes.Set("fight", shown is not null);
        Body.Classes.Set("running", shown?.Next is { Certainty: BossScript.Certainty.Running });
        Body.Classes.Set("maybe", shown?.Next is { Certainty: BossScript.Certainty.Maybe });
        WindowDrag.SizeToContentAgain(this, SizeToContent.WidthAndHeight);
        if (shown is not { } mechanic)
            return;

        NextName.Text = Name(mechanic.Next) ?? "–";
        NextTime.Text = Time(mechanic.Next);
        LeftBar.Value = mechanic.Left;
        ThenName.Text = Named("NextMechanic_Then", Name(mechanic.Then)) ?? Named("NextMechanic_Or", mechanic.Or);
        ThenTime.Text = Time(mechanic.Then);
        LastName.Text = Named("NextMechanic_Last", mechanic.Last);
        LastDamage.Text = mechanic.LastDamage > 0 ? "−" + FightGraph.Compact(mechanic.LastDamage) : null;

        string? Named(string text, string? name) => name is null ? null : string.Format(_settings.Localization[text], name);

        static string? Name(NextMechanic.Line? line) => line is { Certainty: BossScript.Certainty.Maybe } guess ? guess.Name + "?" : line?.Name;

        // To the tenth while it's cast, as the server tells that; whole seconds for what is only expected.
        static string? Time(NextMechanic.Line? line) => line is not { } it ? null
            : it.Certainty == BossScript.Certainty.Running ? FightGraph.Seconds(it.Tenths / 10d) : $"{(it.Tenths + 5) / 10}s";
    }

    private void SettingsClicked(object? sender, RoutedEventArgs e) => SettingsWindow.Open(_settings, SettingsTab.NextMechanic, _uiScale);

    private void EyeClicked(object? sender, RoutedEventArgs e) => _settings.ToggleMinimized(SettingsFlyoutViewModel.NextMechanicKey);

    private void CloseClicked(object? sender, RoutedEventArgs e) => _settings.NextMechanicEnabled = false;

    // Not once it's closed (see GroupFrameWindow.PersistPosition).
    private void PersistPosition()
    {
        if (PlatformImpl is null)
            return;

        var corner = new System.Drawing.Point(Position.X, Position.Y);
        _settingsService.Update(settings => settings.NextMechanicPosition = corner);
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
