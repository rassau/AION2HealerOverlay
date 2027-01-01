using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Cloris.Aion2Flow.Capture;
using Cloris.Aion2Flow.Presentation;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.ViewModels;
using CommunityToolkit.Mvvm.DependencyInjection;

namespace Cloris.Aion2Flow.Views;

// The frames "Battle royale" and "Leader board" (build 160, the user's wishes, 30 Dec 2026) of a match in the Abyss Outland: what
// comes next on its levels, and who killed how many (BattleRoyaleViewModel). One class for the two, as they differ only in what
// the body has and in where their settings are kept. Each is turned on by its button in the meter's title line (off at first)
// and shows nothing outside the Abyss Outland while the game has focus; while the overlay has focus it shows an empty body, to
// place it. The mouse always goes through them while the game has focus, as through the frame "World bosses" (WorldBossesWindow,
// which they go by).
public partial class BattleRoyaleWindow : Window
{
    private readonly SettingsFlyoutViewModel _settings;
    private readonly SettingsService _settingsService;
    private readonly UiScaleService _uiScale;
    private readonly bool _isBoard;
    private readonly DispatcherTimer _persistPositionTimer = new() { Interval = TimeSpan.FromMilliseconds(300) };

    public BattleRoyaleWindow()
        : this(Ioc.Default.GetRequiredService<SettingsFlyoutViewModel>(), Ioc.Default.GetRequiredService<SettingsService>(), Ioc.Default.GetRequiredService<UiScaleService>(),
            Ioc.Default.GetRequiredService<WinDivertCaptureService>(), Ioc.Default.GetRequiredService<GameResourceService>(), Ioc.Default.GetRequiredService<PlayerNameDisplayService>(),
            isBoard: false)
    {
    }

    // isBoard: it's the leader board.
    internal BattleRoyaleWindow(SettingsFlyoutViewModel settings, SettingsService settingsService, UiScaleService uiScale, WinDivertCaptureService captureService,
        GameResourceService resources, PlayerNameDisplayService names, bool isBoard)
    {
        _settings = settings;
        _settingsService = settingsService;
        _uiScale = uiScale;
        _isBoard = isBoard;
        Match = new BattleRoyaleViewModel(captureService, settings, resources, names);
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
            Match.ProcessUiFrame();
            Refresh();
        };
        DataContext = Match;
        InitializeComponent();
        // With the body's border, 1 px on each side.
        Lines.SizeChanged += (_, e) => TitleLine.MinWidth = e.NewSize.Width + 2;
        FrameGrip.Attach(this, Grip, () => Scale(settings), percent =>
        {
            if (isBoard)
                settings.LeaderBoardScalePercent = percent;
            else
                settings.BattleRoyaleScalePercent = percent;
        }, settings.SaveOverlayOpacity);
        // Where it was last, while that's on a screen.
        if ((isBoard ? settingsService.Current.LeaderBoardPosition : settingsService.Current.BattleRoyalePosition) is { } corner && settings.IsOnScreen?.Invoke(corner) != false)
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Position = new PixelPoint(corner.X, corner.Y);
        }
    }

    internal BattleRoyaleViewModel Match { get; }

    // While the window is open, folded or not (the tests stop it: their steps go by times of their own).
    internal DispatcherTimer Clock { get; } = new() { Interval = TimeSpan.FromMilliseconds(250) };

    private string Key => _isBoard ? SettingsFlyoutViewModel.LeaderBoardKey : SettingsFlyoutViewModel.BattleRoyaleKey;

    // Each open while its own switch is on and the feature, one for both, isn't switched off, for as long as owner (the meter)
    // is open.
    internal static void Follow(Window owner, SettingsFlyoutViewModel settings, SettingsService settingsService, UiScaleService uiScale, WinDivertCaptureService captureService,
        GameResourceService resources, PlayerNameDisplayService names)
    {
        FocusClickThrough.Follow(owner, settings, SettingsFlyoutViewModel.BattleRoyaleKey, () => Open(isBoard: false));
        FocusClickThrough.Follow(owner, settings, SettingsFlyoutViewModel.LeaderBoardKey, () => Open(isBoard: true));

        BattleRoyaleWindow Open(bool isBoard) => new(settings, settingsService, uiScale, captureService, resources, names, isBoard);
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        PositionChanged += (_, _) =>
        {
            _persistPositionTimer.Stop();
            _persistPositionTimer.Start();
        };
        FrameLook.Attach(this, _settings, s => _isBoard ? s.LeaderBoardOpacityPercent : s.BattleRoyaleOpacityPercent, Scale, _uiScale);
        FrameChrome.Attach(this, FrameRoot, TitleLine, _settings, Key);
        // After the chrome: it takes over the chrome's FrameClickThrough.
        FocusClickThrough.Attach(this, Key);
        TopmostFollower.Attach(this, _settings);
        Clock.Start();
        Match.ProcessUiFrame();
        Refresh();
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        _persistPositionTimer.Stop();
        PersistPosition();
        // Closed by Alt+F4 it's turned off, once it's gone: its button is gold only while it's on.
        if (e is { CloseReason: WindowCloseReason.WindowClosing, IsProgrammatic: false })
            Dispatcher.UIThread.Post(TurnOff);
        base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        Clock.Stop();
        base.OnClosed(e);
    }

    // After each step. The leader board has something to show only once the match is on. The window goes by its content again
    // each time: a drag may stop that (WindowDrag).
    internal void Refresh()
    {
        TitleText.Text = _settings.Localization[SettingsFlyoutViewModel.FrameLabelKey(Key)];
        var shown = _isBoard ? Match.Left.Length > 0 || Match.Killers.Count > 0 : Match.IsShown;
        (Royale.IsVisible, Board.IsVisible, Note.IsVisible) = (shown && !_isBoard, shown && _isBoard, !shown);
        Classes.Set("match", shown);
        Body.Classes.Set("soon", !_isBoard && Match.IsSoon);
        Body.Classes.Set("poisoned", !_isBoard && Match.IsPoisoned);
        // While it can be moved it's as wide as its text gets, the middle level's line in the poison (with 36 of margins), so that
        // this isn't off the screen later when it was put at the right edge.
        Lines.MinWidth = !_isBoard && Classes.Contains("interactive") ? AppFont.Fitted(313, 36) : 0;
        WindowDrag.SizeToContentAgain(this, SizeToContent.WidthAndHeight);
    }

    private int Scale(SettingsFlyoutViewModel settings) => _isBoard ? settings.LeaderBoardScalePercent : settings.BattleRoyaleScalePercent;

    private void TurnOff()
    {
        if (_isBoard)
            _settings.LeaderBoardEnabled = false;
        else
            _settings.BattleRoyaleEnabled = false;
    }

    private void SettingsClicked(object? sender, RoutedEventArgs e) => SettingsWindow.Open(_settings, SettingsTab.BattleRoyale, _uiScale);

    private void EyeClicked(object? sender, RoutedEventArgs e) => _settings.ToggleMinimized(Key);

    private void CloseClicked(object? sender, RoutedEventArgs e) => TurnOff();

    // Not once it's closed (see GroupFrameWindow.PersistPosition).
    private void PersistPosition()
    {
        if (PlatformImpl is null)
            return;

        var corner = new System.Drawing.Point(Position.X, Position.Y);
        _settingsService.Update(settings =>
        {
            if (_isBoard)
                settings.LeaderBoardPosition = corner;
            else
                settings.BattleRoyalePosition = corner;
        });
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
