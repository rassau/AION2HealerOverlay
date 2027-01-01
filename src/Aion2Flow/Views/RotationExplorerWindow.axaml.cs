using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Cloris.Aion2Flow.Presentation;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Rotation;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.ViewModels;

namespace Cloris.Aion2Flow.Views;

// The rotation explorer (see RotationExplorerViewModel); one at a time, opened from the meter's title bar. Its place and
// its body's size (the corner grip) are kept.
public partial class RotationExplorerWindow : Window
{
    // The smallest body: its top bar's fixed parts (target, loop length, Fit, Export, Import) fit the plane column.
    internal const double MinBodyWidth = 840, MinBodyHeight = 420;
    // Padding, border and title line around the body, for fitting a kept size onto a smaller screen.
    private const double ChromeWidth = 26, ChromeHeight = 64;
    private static RotationExplorerWindow? _open;
    private readonly DispatcherTimer _persistPositionTimer = new() { Interval = TimeSpan.FromMilliseconds(300) };
    private SettingsService? _settingsService;
    private Point _gripOffset;
    // A palette row pressed: where on the plane, and whether it's a drag yet.
    private (PaletteRow Row, Point Start, bool Dragging)? _paletteDrag;

    public RotationExplorerWindow()
    {
        InitializeComponent();
        // The path summary's place (PlaceSummary), again whenever its room or its text changes.
        PathSummaryInBar.SizeChanged += (_, e) => PlaceSummary(room: e.WidthChanged);
        PathSummaryInBar.PropertyChanged += (_, e) =>
        {
            if (e.Property == TextBlock.TextProperty)
                PlaceSummary(room: false);
        };
    }

    // Open (minimized too) or not, for the meter's navigation button, gold while it is.
    public static bool IsOpen => _open is not null;

    public static event Action? OpenChanged;

    // A scene or the nav button's second click.
    public static void CloseOpen() => _open?.Close();

    // For the tests.
    internal static RotationExplorerWindow? Current => _open;

    // The settings, for the eye (set by Open).
    internal SettingsFlyoutViewModel? Settings { get; private set; }

    // activate: false when a scene opens it (a shortcut pressed in game, which keeps the focus). myself: the player's
    // character (as the game named it, or remembered). arrivalStats: the game's stat table of the last map arrival with
    // its character, asked for each second while the explorer is open.
    public static void Open(GameResourceService resources, LocalizationService localization, DigitalTwinLibrary twinLibrary,
        DigitalTwinService twins, SettingsFlyoutViewModel settings, SettingsService settingsService, UiScaleService uiScale,
        Window? owner, bool activate = true, Func<(int ServerId, string Name)?>? myself = null, Func<StatsArrival?>? arrivalStats = null)
    {
        if (_open is not null)
        {
            _open.Activate();
            return;
        }

        var file = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(settingsService.FilePath)) ?? ".", "rotation-explorer", "explorer.json");
        var viewModel = new RotationExplorerViewModel(resources, localization, twinLibrary, twins, settings, file, myself, arrivalStats);
        var window = _open = new RotationExplorerWindow { DataContext = viewModel, Settings = settings, _settingsService = settingsService };
        // Before Show: a size kept from a bigger screen never flashes.
        window.FitOnScreen(settingsService.Current);
        window._persistPositionTimer.Tick += (_, _) =>
        {
            window._persistPositionTimer.Stop();
            window.PersistPosition();
        };
        // Another text size or font: the plane measures its texts as it's built.
        AppFont.Changed += window.Plane.Rebuild;
        window.Closed += (_, _) =>
        {
            AppFont.Changed -= window.Plane.Rebuild;
            viewModel.Dispose();                           // saves at once
            _open = null;
            OpenChanged?.Invoke();
        };
        // The game may name another character meanwhile.
        window.Activated += (_, _) => viewModel.FindCharacter();
        window.Plane.Explorer = viewModel;
        window.ShowActivated = activate;
        if (owner is null)
            window.Show();
        else
            window.Show(owner);
        // Order matters: FrameLook wraps the content in the scale's LayoutTransformControl; FocusClickThrough reuses the
        // FrameClickThrough the chrome made, so it comes after FrameChrome.Attach.
        FrameLook.Attach(window, settings, static s => s.RotationExplorerOpacityPercent, static s => s.RotationExplorerScalePercent, uiScale);
        FrameChrome.Attach(window, window.ExplorerRoot, window.TitleLine, settings, SettingsFlyoutViewModel.RotationExplorerKey);
        FrameChrome.AttachHand(window, window.HandButton, settings, SettingsFlyoutViewModel.RotationExplorerKey);
        // The gear: the settings at the explorer's tab.
        window.GearButton.Click += (_, _) => SettingsWindow.Open(settings, SettingsTab.RotationExplorer, uiScale);
        FocusClickThrough.Attach(window, SettingsFlyoutViewModel.RotationExplorerKey);
        TopmostFollower.Attach(window, settings);
        // After Show: the place it opened at isn't a move.
        window.PositionChanged += (_, _) =>
        {
            window._persistPositionTimer.Stop();
            window._persistPositionTimer.Start();
        };
        OpenChanged?.Invoke();
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        _persistPositionTimer.Stop();
        PersistPosition();
        base.OnClosing(e);
    }

    // Not once it's closed: Avalonia's Shutdown() ("Update now", Windows shutting down) closes owned windows a second time,
    // when the gone window's Position reads 0,0 (see GroupFrameWindow.PersistPosition).
    private void PersistPosition()
    {
        if (PlatformImpl is null || _settingsService is null)
            return;

        var corner = new System.Drawing.Point(Position.X, Position.Y);
        _settingsService.Update(s => s.RotationExplorerPosition = corner);
    }

    // The kept size and corner against the screen the corner is on (else the primary one, centred there), before Show. The
    // frame's own Scale percent is the window's scale (FrameLook): a unit is the screen's scaling × percent ÷ 100 pixels.
    // The body shrinks to the working area minus the chrome, never below 840 × 420; then the corner moves so the whole
    // window, the grip included, lies inside the working area.
    private void FitOnScreen(AppSettings kept)
    {
        var corner = kept.RotationExplorerPosition is { } at ? new PixelPoint(at.X, at.Y) : (PixelPoint?)null;
        var keptScreen = corner is { } point ? Screens.ScreenFromPoint(point) : null;
        (ExplorerBody.Width, ExplorerBody.Height) = (kept.RotationExplorerWidth, kept.RotationExplorerHeight);
        if ((keptScreen ?? Screens.Primary) is not { } screen)
            return;

        var unit = screen.Scaling * kept.RotationExplorerScalePercent / 100;
        var room = screen.WorkingArea;
        ExplorerBody.Width = Math.Max(MinBodyWidth, Math.Min(ExplorerBody.Width, Math.Floor(room.Width / unit - ChromeWidth)));
        ExplorerBody.Height = Math.Max(MinBodyHeight, Math.Min(ExplorerBody.Height, Math.Floor(room.Height / unit - ChromeHeight)));
        var (width, height) = ((int)Math.Ceiling((ExplorerBody.Width + ChromeWidth) * unit), (int)Math.Ceiling((ExplorerBody.Height + ChromeHeight) * unit));
        var (x, y) = keptScreen is not null && corner is { } keptCorner
            ? (keptCorner.X, keptCorner.Y)
            : (room.X + (room.Width - width) / 2, room.Y + (room.Height - height) / 2);
        WindowStartupLocation = WindowStartupLocation.Manual;
        Position = new PixelPoint(Math.Clamp(x, room.X, Math.Max(room.X, room.Right - width)), Math.Clamp(y, room.Y, Math.Max(room.Y, room.Bottom - height)));
    }

    // The corner grip: the body's size follows the mouse. The window sizes to its content, so folding still shrinks it to
    // its title line (no BeginResizeDrag, which would stop that, see WindowDrag). Kept once let go.
    private void GripPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is not IInputElement grip || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            return;

        var at = e.GetPosition(ExplorerBody);
        _gripOffset = new Point(ExplorerBody.Width - at.X, ExplorerBody.Height - at.Y);
        e.Pointer.Capture(grip);
        e.Handled = true;
    }

    // In the body's units: the window's scale is already out.
    private void GripMoved(object? sender, PointerEventArgs e)
    {
        if (!ReferenceEquals(e.Pointer.Captured, sender))
            return;

        var at = e.GetPosition(ExplorerBody);
        ExplorerBody.Width = Math.Max(MinBodyWidth, at.X + _gripOffset.X);
        ExplorerBody.Height = Math.Max(MinBodyHeight, at.Y + _gripOffset.Y);
    }

    private void GripReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (!ReferenceEquals(e.Pointer.Captured, sender))
            return;

        e.Pointer.Capture(null);
        var size = ((int)ExplorerBody.Width, (int)ExplorerBody.Height);
        _settingsService?.Update(s => (s.RotationExplorerWidth, s.RotationExplorerHeight) = size);
    }

    // The path summary in the top bar while its one line fits beside the buttons, else on a line of its own under the plane,
    // where it may wrap: under the plane, so its line coming never moves the plane's top, nor any node. The bar's copy stays
    // laid out across its column, only faded out, so its width is the room.
    // ponytail: only a change of room (the grip, the language, the loop length, Export and Import coming or going) brings it
    // back, never a shorter text, so a palette add ("example stats" until the new node's numbers come 150 ms later) doesn't
    // make the line come and go; a shorter text stays under the plane until the room changes.
    private void PlaceSummary(bool room)
    {
        var bar = PathSummaryInBar;
        var line = new FormattedText(bar.Text ?? "", CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            new Typeface(bar.FontFamily, bar.FontStyle, bar.FontWeight, bar.FontStretch), bar.FontSize, null).WidthIncludingTrailingWhitespace;
        var under = line > bar.Bounds.Width || (!room && PathSummaryUnder.IsVisible);
        (bar.Opacity, bar.IsHitTestVisible, PathSummaryUnder.IsVisible) = (under ? 0 : 1, !under, under);
    }

    // A palette row: a click puts the skill after the selected node, a drag of more than 4 px places it where it's let go
    // (RotationPlane.Drop); a right press on an active skill opens its specializations (ShowSpecs). Pointer capture, not
    // DragDrop: one window, no modal OLE loop (ux.md 2.1). Every press is handled, so none moves the window; a passive's
    // does nothing more.
    // ponytail: Esc ends only the plane's own drags; a palette drag ends by letting go outside the plane, or by losing the
    // capture (alt-tab). A tunnel KeyDown on the window that releases the capture if Esc is ever wanted here too.
    private void PaletteRowPressed(object? sender, PointerPressedEventArgs e)
    {
        e.Handled = true;
        if (sender is Control { DataContext: PaletteRow { CanPickSpecs: true } skill } anchor && e.GetCurrentPoint(anchor).Properties.IsRightButtonPressed
            && DataContext is RotationExplorerViewModel explorer)
            ShowSpecs(anchor, skill, explorer);
        if (sender is not Control { DataContext: PaletteRow { CanPlace: true } row } control || !e.GetCurrentPoint(control).Properties.IsLeftButtonPressed)
            return;

        e.Pointer.Capture(control);
        _paletteDrag = (row, e.GetPosition(Plane), false);
    }

    private void PaletteRowMoved(object? sender, PointerEventArgs e)
    {
        if (_paletteDrag is not { } drag || !ReferenceEquals(e.Pointer.Captured, sender))
            return;

        var at = e.GetPosition(Plane);
        if (!drag.Dragging && Math.Abs(at.X - drag.Start.X) <= 4 && Math.Abs(at.Y - drag.Start.Y) <= 4)
            return;

        _paletteDrag = drag with { Dragging = true };
        Plane.Preview(drag.Row, at);
    }

    private void PaletteRowReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_paletteDrag is not { } drag)
            return;

        _paletteDrag = null;
        e.Pointer.Capture(null);                           // its capture lost takes the preview away first
        if (drag.Dragging)
            Plane.Drop(drag.Row, e.GetPosition(Plane));
        else
            Plane.Append(drag.Row);
    }

    private void PaletteRowCaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        _paletteDrag = null;
        Plane.CancelPreview();
    }

    // An active skill's specializations at the pointer (4.5): how many count at its level, the five to tick (each from its
    // own level, one not ticked only while a slot is free), staying open while ticked, then the example's again. A tick
    // saves and works the numbers out anew (SetPicks).
    private static void ShowSpecs(Control anchor, PaletteRow skill, RotationExplorerViewModel explorer)
    {
        var specs = SkillSpecializations.Get(skill.SkillId)!.Specializations;
        var localization = explorer.Localization;
        var menu = new MenuFlyout { FlyoutPresenterClasses = { "EncounterHistoryMenuFlyout" } };
        MenuItem Item()
        {
            var item = new MenuItem { Classes = { "FlyoutMenuItem", "FlyoutPanelRow" } };
            menu.Items.Add(item);
            return item;
        }

        var title = Item();
        title.IsEnabled = false;
        title.Classes.Add("FlyoutMenuItemPlaceholder");
        var ticks = new MenuItem[specs.Length];
        for (var i = 0; i < ticks.Length; i++)
        {
            var number = i + 1;
            ticks[i] = Item();
            ticks[i].StaysOpenOnClick = true;
            ticks[i].Click += (_, _) =>
            {
                var picked = explorer.PicksOf(skill.SkillId).Picked;
                explorer.SetPicks(skill.SkillId, picked.Contains(number) ? picked.Where(pick => pick != number) : picked.Append(number));
                Show();
            };
        }

        menu.Items.Add(new Separator());
        var example = Item();
        example.Header = localization["RotationExplorer_SpecsBackToExample"];
        example.Click += (_, _) => explorer.SetPicks(skill.SkillId, null);
        Show();
        menu.ShowAt(anchor, showAtPointer: true);

        // A tick's glyph only where it comes or goes (as SettingsFlyoutView.RefreshTaggedMenuCheckmarks).
        void Show()
        {
            var (picked, counted, slots) = explorer.PicksOf(skill.SkillId);
            title.Header = string.Format(CultureInfo.CurrentCulture, localization["RotationExplorer_SpecsMenuTitle"], skill.Level, counted.Length, slots);
            for (var i = 0; i < ticks.Length; i++)
            {
                var (on, unlocked) = (picked.Contains(i + 1), skill.Level >= specs[i].SkillLevel);
                ticks[i].Header = $"{i + 1} · {specs[i].Effect}"
                    + (unlocked ? "" : string.Format(CultureInfo.CurrentCulture, localization["RotationExplorer_SpecsFromLevel"], specs[i].SkillLevel));
                ticks[i].IsEnabled = unlocked && (on || counted.Length < slots);
                if ((ticks[i].Icon is not null) != on)
                    ticks[i].Icon = SettingsFlyoutView.CreateCheckmark(on);
            }
        }
    }

    // A stat's value: type yours under it (Enter or a click elsewhere keeps it, Esc drops it).
    private void StatValueClicked(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: StatRow row } button && DataContext is RotationExplorerViewModel explorer)
            CardFlyout.EditText(button, row.Value, 16, text => explorer.SetStat(row, text), minWidth: 120);
    }

    // A skill's level: type it under the level.
    private void LevelClicked(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: PaletteRow row } button && DataContext is RotationExplorerViewModel explorer)
            CardFlyout.EditText(button, row.Level.ToString(CultureInfo.CurrentCulture), 3, text => explorer.TypeLevel(row, text), minWidth: 60);
    }

    // Fit, or Unfit while fitted.
    private void FitClicked(object? sender, RoutedEventArgs e) => Plane.Fit();

    // Export: with your stats or without (asked first), to a JSON file picked as the history's export picks one.
    private async void ExportClicked(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not RotationExplorerViewModel explorer)
            return;

        var localization = explorer.Localization;
        try
        {
            var answer = await CardFlyout.Ask(ExportButton, localization["RotationExplorer_ExportAsk"], localization["RotationExplorer_ExportWithStats"],
                localization["RotationExplorer_ExportWithout"], localization["RotationExplorer_Cancel"]);
            if (answer is not (0 or 1))
                return;

            var rotation = explorer.Export(withStats: answer == 0);
            using var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = localization["RotationExplorer_Export"],
                SuggestedFileName = string.Create(CultureInfo.InvariantCulture, $"rotation-{rotation.Class.ToString().ToLowerInvariant()}-{DateTime.Now:yyyy-MM-dd}.json"),
                DefaultExtension = "json",
                FileTypeChoices = [JsonFiles(localization)],
                ShowOverwritePrompt = true,
            });
            if (file is null)
                return;

            await using var stream = await file.OpenWriteAsync();
            if (stream.CanSeek)
                stream.SetLength(0);
            RotationExport.Write(stream, rotation);
        }
        catch (Exception ex)
        {
            Note(ExportButton, string.Format(CultureInfo.CurrentCulture, localization["History_ExportFailed"], ex.Message));
        }
    }

    // Import: a JSON file picked as the history's import picks one, read and checked (ImportRotation).
    private async void ImportClicked(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not RotationExplorerViewModel explorer)
            return;

        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = explorer.Localization["RotationExplorer_Import"],
                FileTypeFilter = [JsonFiles(explorer.Localization)],
            });
            if (files.Count == 0)
                return;

            RotationExport? rotation;
            using (var file = files[0])
            {
                await using var stream = await file.OpenReadAsync();
                rotation = RotationExport.Read(stream);
            }

            await ImportRotation(rotation);
        }
        catch (Exception ex)
        {
            Note(ImportButton, explorer.Localization["RotationExplorer_ImportRefused"] + Environment.NewLine + ex.Message);
        }
    }

    // A rotation read for the Import (null: refused) into the shown character: one the explorer can't read or for another
    // class only says so; with stats it can use it asks whether to use them or keep yours, without them (or with the
    // example's onto stats from the game, which it says afterwards) it asks before it replaces a plane with nodes.
    internal async Task ImportRotation(RotationExport? rotation)
    {
        if (DataContext is not RotationExplorerViewModel explorer)
            return;

        var localization = explorer.Localization;
        if (rotation is null)
        {
            Note(ImportButton, localization["RotationExplorer_ImportRefused"]);
            return;
        }

        if (explorer.ClassNote(rotation) is { } note)
        {
            Note(ImportButton, note);
            return;
        }

        // A file with the example's stats onto stats from the game comes in with yours, and says so once it's in.
        var useStats = false;
        if (rotation.Stats is not null && explorer.CanUseStats(rotation))
        {
            var answer = await CardFlyout.Ask(ImportButton, localization["RotationExplorer_ImportStatsAsk"], localization["RotationExplorer_ImportUseStats"],
                localization["RotationExplorer_ImportKeepStats"], localization["RotationExplorer_Cancel"]);
            if (answer is not (0 or 1))
                return;

            useStats = answer == 0;
        }
        else if (explorer.Tree is { Nodes.Count: > 0 } tree
            && await CardFlyout.Ask(ImportButton, string.Format(CultureInfo.CurrentCulture, localization["RotationExplorer_ImportReplaceAsk"], tree.Nodes.Count),
                localization["RotationExplorer_ImportReplace"], localization["RotationExplorer_Cancel"]) != 0)
        {
            return;
        }

        explorer.Import(rotation, useStats);
        if (rotation.Stats is not null && !useStats && !explorer.CanUseStats(rotation))
            Note(ImportButton, localization["RotationExplorer_ImportExampleStats"]);
    }

    private static FilePickerFileType JsonFiles(LocalizationService localization) =>
        new(localization["RotationExplorer_FileType"]) { Patterns = ["*.json"] };

    // A message on a card under the button, as the history's.
    private static void Note(Control anchor, string text) =>
        CardFlyout.Create(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, MaxWidth = 320 }).ShowAt(anchor);

    private void EyeClicked(object? sender, RoutedEventArgs e) => Settings?.ToggleMinimized(SettingsFlyoutViewModel.RotationExplorerKey);

    private void CloseClicked(object? sender, RoutedEventArgs e) => Close();

    private void DragWindow(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            WindowDrag.Move(this, e);
    }
}
