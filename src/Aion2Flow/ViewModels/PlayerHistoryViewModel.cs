using System.Globalization;
using System.Runtime.CompilerServices;
using Avalonia.Media;
using Avalonia.Threading;
using Cloris.Aion2Flow.Controls;
using Cloris.Aion2Flow.SceneRuntime.Identity;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Settings;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Cloris.Aion2Flow.ViewModels;

// The player history window (build 128): everyone you've been in a dungeon run with (PlayerHistoryStore), found by name or
// server and sorted by a click on a column's heading, when you last played together at first (build 133). A click opens a
// player on a tab of their own, as the twin library opens a snapshot: their server and class, when first and last met, the
// runs together (cleared, as a party or force member), your note (kept once its box loses focus) and each run, the newest
// first. Forget takes them out of the history, asked once. A run that ends while the window is open shows up at once.
public sealed partial class PlayerHistoryViewModel : ObservableObject, IDisposable
{
    private const int ListTab = 0;
    private const int PlayerTab = 1;
    private readonly PlayerHistoryStore _store;
    private readonly LocalizationService _localization;
    private readonly Func<uint, string> _mapName;
    private readonly Func<int, string> _serverName;
    private readonly SettingsService _settings;
    private List<PlayerHistoryRow> _rows = [];
    // 1 while a reload is posted and not begun (see OnStoreChanged).
    private int _reloadPosted;
    // While the opened player is shown anew: their note isn't a change of the user's.
    private bool _showing;

    // mapName, serverName: the game data's names (GameResourceService), the id where it has none; settings: where the
    // list's order is kept.
    public PlayerHistoryViewModel(PlayerHistoryStore store, LocalizationService localization, Func<uint, string> mapName, Func<int, string> serverName,
        SettingsService settings)
    {
        _store = store;
        _localization = localization;
        _mapName = mapName;
        _serverName = serverName;
        _settings = settings;
        (SortColumn, SortReversed) = (settings.Current.PlayerHistorySort, settings.Current.PlayerHistorySortReversed);
        _store.Changed += OnStoreChanged;
        Reload();
    }

    // The column the list goes by and whether that's turned round, kept for the next start (the user's wish, 16 Dec 2026);
    // the arrow beside its heading: ▾ while the newest or the most come first, ▴ while A does.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SortArrow))]
    public partial PlayerHistorySort SortColumn { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SortArrow))]
    public partial bool SortReversed { get; private set; }

    public string SortArrow => (SortColumn is PlayerHistorySort.LastPlayed or PlayerHistorySort.Runs or PlayerHistorySort.Cleared) != SortReversed ? " ▾" : " ▴";

    [ObservableProperty]
    public partial string? SearchText { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<PlayerHistoryRow> ShownPlayers { get; set; } = [];

    // In the list when it's empty: no one yet, or no one found.
    [ObservableProperty]
    public partial string? EmptyText { get; set; }

    // The tabs: the list, and the player opened from it.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsListTab), nameof(IsPlayerTab))]
    public partial int SelectedTab { get; set; }

    public bool IsListTab { get => SelectedTab == ListTab; set => ShowTab(ListTab, value); }

    public bool IsPlayerTab { get => SelectedTab == PlayerTab; set => ShowTab(PlayerTab, value); }

    // The player opened, with their tab's name, "Server · Class", when met, the runs together, the note and the runs.
    [ObservableProperty]
    public partial PlayerHistoryRow? Opened { get; set; }

    [ObservableProperty]
    public partial string? OpenedName { get; set; }

    [ObservableProperty]
    public partial string? OpenedDetails { get; set; }

    [ObservableProperty]
    public partial string? OpenedMet { get; set; }

    [ObservableProperty]
    public partial string? OpenedTogether { get; set; }

    [ObservableProperty]
    public partial string? OpenedNote { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<PlayerRunRow> OpenedRuns { get; set; } = [];

    // Forget asked once ("Forget? Click again").
    [ObservableProperty]
    public partial bool IsForgetArmed { get; set; }

    partial void OnSearchTextChanged(string? value) => RefreshShown();

    // A click on a column's heading: the list goes by it in its own order (the newest or the most first for Last played,
    // Runs and Cleared, A first for the others); a click on the heading it goes by turns it round. Kept with the settings.
    [RelayCommand]
    private void SortBy(PlayerHistorySort column)
    {
        var reversed = column == SortColumn && !SortReversed;
        (SortColumn, SortReversed) = (column, reversed);
        _settings.Update(s => (s.PlayerHistorySort, s.PlayerHistorySortReversed) = (column, reversed));
        RefreshShown();
    }

    // The box lost focus (or the window closes): the opened player's note is kept.
    partial void OnOpenedNoteChanged(string? value)
    {
        if (!_showing && Opened is { } row)
            _store.SetNote(row.Player.ServerId, row.Player.Name, value);
    }

    // A player opened from elsewhere (the recap frame), when the history has them.
    public void Select(int serverId, string name)
    {
        if (_rows.Find(row => row.Is(serverId, name)) is { } row)
            Open(row);
    }

    public void Dispose() => _store.Changed -= OnStoreChanged;

    // The history as it is now: the list, and the opened player anew (the list again once they're forgotten).
    internal void Reload()
    {
        _rows = [.. _store.Summaries().Select(player => PlayerHistoryRow.Of(player, _localization, _serverName, Open))];
        RefreshShown();
        if (Opened is not { } opened)
            return;

        if (_rows.Find(row => row.Is(opened.Player.ServerId, opened.Player.Name)) is { } again)
            Show(again);
        else
            (Opened, OpenedName, SelectedTab) = (null, null, ListTab);
    }

    private void Open(PlayerHistoryRow row)
    {
        Show(row);
        SelectedTab = PlayerTab;
    }

    private void Show(PlayerHistoryRow row)
    {
        var (player, culture) = (row.Player, CultureInfo.CurrentCulture);
        // The same player shown anew (a run ended, the note was kept) keeps what the note box holds, also what's still typed.
        var same = Opened?.Is(player.ServerId, player.Name) == true;
        _showing = true;
        try
        {
            Opened = row;
            OpenedName = player.Name;
            OpenedDetails = row.ClassName.Length > 0 ? $"{row.Server} · {row.ClassName}" : row.Server;
            OpenedMet = string.Format(culture, _localization["PlayerHistory_Met"], player.FirstMet.ToLocalTime().ToString("g", culture), player.LastMet.ToLocalTime().ToString("g", culture));
            OpenedTogether = string.Format(culture, _localization["PlayerHistory_Together"], player.Runs, player.Cleared, player.Party, player.Force);
            if (!same)
                OpenedNote = player.Note;
            OpenedRuns = [.. _store.RunsWith(player.ServerId, player.Name).Select(run => new PlayerRunRow(
                _mapName(run.MapId),
                run.Started.ToLocalTime().ToString("g", culture),
                TimeInside(run.Milliseconds, culture),
                _localization[run.Cleared ? "PlayerHistory_Cleared" : "PlayerHistory_NotCleared"],
                run.Cleared,
                string.Format(culture, _localization["PlayerHistory_Bosses"], run.BossesKilled, run.BossFights),
                _localization[run.Relation == PlayerGroupRelation.PartyMember ? "Settings_CombatantStatisticsScope_Party" : "Settings_CombatantStatisticsScope_Force"]))];
            IsForgetArmed = false;
        }
        finally
        {
            _showing = false;
        }
    }

    // "42:10", "1:02:03".
    internal static string TimeInside(long milliseconds, CultureInfo culture)
    {
        var inside = TimeSpan.FromMilliseconds(Math.Max(0, milliseconds));
        return inside.ToString(inside.TotalHours >= 1 ? @"h\:mm\:ss" : @"m\:ss", culture);
    }

    // Forget: the first click asks, the second takes the opened player out of the history (the list shows again once it's
    // read anew).
    [RelayCommand]
    private void Forget()
    {
        if (Opened is not { } row)
            return;

        if (!IsForgetArmed)
        {
            IsForgetArmed = true;
            return;
        }

        IsForgetArmed = false;
        _store.Forget(row.Player.ServerId, row.Player.Name);
    }

    // Found by name or server, then in the order picked: a character by name, then server; a server by its name, then the
    // characters' names; runs and cleared the most first, ties the last played with first; notes first, A to Z (the rest
    // the last played with first); at first the last played with first. Turned round: the whole list the other way.
    private void RefreshShown()
    {
        var search = SearchText?.Trim() ?? "";
        IEnumerable<PlayerHistoryRow> shown = search.Length == 0
            ? _rows
            : _rows.Where(row => row.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase) || row.Server.Contains(search, StringComparison.CurrentCultureIgnoreCase));
        var text = StringComparer.CurrentCultureIgnoreCase;
        shown = SortColumn switch
        {
            PlayerHistorySort.Name => shown.OrderBy(static row => row.Name, text).ThenBy(static row => row.Server, text),
            PlayerHistorySort.Server => shown.OrderBy(static row => row.Server, text).ThenBy(static row => row.Name, text),
            PlayerHistorySort.Runs => shown.OrderByDescending(static row => row.Player.Runs).ThenByDescending(static row => row.Player.LastMet),
            PlayerHistorySort.Cleared => shown.OrderByDescending(static row => row.Player.Cleared).ThenByDescending(static row => row.Player.LastMet),
            PlayerHistorySort.Note => shown.OrderBy(static row => string.IsNullOrEmpty(row.Note)).ThenBy(static row => row.Note, text)
                .ThenByDescending(static row => row.Player.LastMet),
            _ => shown.OrderByDescending(static row => row.Player.LastMet),
        };
        if (SortReversed)
            shown = shown.Reverse();
        ShownPlayers = [.. shown];
        EmptyText = ShownPlayers.Count > 0 ? null : _localization[_rows.Count == 0 ? "PlayerHistory_Empty" : "PlayerHistory_NoMatch"];
    }

    // A tab's button unticked by clicking it again: ticked again, as the tab stays open.
    private void ShowTab(int tab, bool show, [CallerMemberName] string? property = null)
    {
        if (show)
            SelectedTab = tab;
        else if (SelectedTab == tab)
            Dispatcher.UIThread.Post(() => OnPropertyChanged(property));
    }

    // A reload posted but not begun yet covers the changes after it too.
    private void OnStoreChanged()
    {
        if (Interlocked.Exchange(ref _reloadPosted, 1) == 0)
            Dispatcher.UIThread.Post(() =>
            {
                Volatile.Write(ref _reloadPosted, 0);
                Reload();
            });
    }
}

// What the history's list goes by: a column each (a click on its heading picks it, another turns the order round); kept by
// name in the settings.
public enum PlayerHistorySort
{
    LastPlayed,
    Name,
    Server,
    Runs,
    Cleared,
    Note,
}

// A player's line in the history's list and in the recap frame: name and server, class with its icon, the runs together and
// cleared ("5 runs, 3 cleared"), the day you last played together, and the note's first line (the whole note on hover). A
// click opens them (the list's; the recap frame's goes to the window).
public sealed partial class PlayerHistoryRow(PlayerSummary player, string server, string className, string runs, string lastPlayed, Action<PlayerHistoryRow>? open = null)
{
    public PlayerSummary Player { get; } = player;

    public string Name => Player.Name;

    public string Server { get; } = server;

    public string ClassName { get; } = className;

    // Class icons are sprite sheets (the icon over its alternate): the view shows the top half.
    public IImage? ClassIcon => DisplayIconCache.ResolveClassIcon(Player.Class);

    public string Runs { get; } = runs;

    public string LastPlayed { get; } = lastPlayed;

    public string? Note => Player.Note;

    public string? NoteLine => Player.Note?.Split('\n', 2)[0].TrimEnd('\r');

    [RelayCommand]
    private void Open() => open?.Invoke(this);

    internal bool Is(int serverId, string name) => DigitalTwinLibrary.PlayerKey(serverId, name) == DigitalTwinLibrary.PlayerKey(Player.ServerId, Player.Name);

    internal static PlayerHistoryRow Of(PlayerSummary player, LocalizationService localization, Func<int, string> serverName, Action<PlayerHistoryRow>? open = null)
    {
        var culture = CultureInfo.CurrentCulture;
        return new PlayerHistoryRow(
            player,
            serverName(player.ServerId),
            player.Class is { } known ? localization[$"CharacterClass_{known}"] : "",
            string.Format(culture, localization[player.Runs == 1 ? "PlayerHistory_RunsOne" : "PlayerHistory_Runs"], player.Runs, player.Cleared),
            player.LastMet.ToLocalTime().ToString("d", culture),
            open);
    }
}

// A run in a player's history: the dungeon, when it started, the time inside, Cleared or Not cleared, the bosses killed of
// its pulls ("2 of 3") and whether the player was of your party or only your force in it.
public sealed record PlayerRunRow(string Dungeon, string Started, string TimeInside, string Outcome, bool IsCleared, string Bosses, string Relation);
