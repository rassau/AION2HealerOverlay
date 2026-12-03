using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using Avalonia.Media;
using Avalonia.Threading;
using Cloris.Aion2Flow.Controls;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.SceneRuntime.Twins;
using Cloris.Aion2Flow.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Cloris.Aion2Flow.ViewModels;

// The twin library window: every digital twin snapshot kept (see DigitalTwinLibrary), the newest first; a twin looked up
// while it's open shows up right away. "Add manually" looks up any character by server and name, "Update myself" the
// player's own; like every lookup it goes into the library when done. Clicking a snapshot opens its cards on a tab of
// its own; ticking two to five and "Compare" puts them side by side on the comparison tab (see TwinComparisonViewModel),
// the trash beside it deletes every ticked one. A snapshot's heart marks it as a favourite, listed on the favourites tab
// too; its pencil gives it a note, shown in the list. Lookups waiting or running show above the list, with how far along
// they are (see TwinLookupRow). With "Use last battle's skill levels" (a setting, on at first), the twin and comparison
// tabs show each skill at the level the game sent for the snapshot's player in the last boss fight seen with them (see
// DigitalTwinLibrary.LoadSeenLevels), the website's where it sent none, for a stigma within the range the fight gave or
// at 0 where the fight showed another setup (see DigitalTwinSheet).
public sealed partial class DigitalTwinLibraryViewModel : ObservableObject, IDisposable
{
    private static readonly string[] RegionCodes = ["nae", "naw", "eu", "la", "as"];
    private const int ListTab = 0;
    private const int FavouritesTab = 1;
    private const int TwinTab = 2;
    private const int CompareTab = 3;
    internal const int MaxCompared = 5;
    private readonly DigitalTwinLibrary _library;
    private readonly DigitalTwinService _twins;
    private readonly LocalizationService _localization;
    private readonly IReadOnlyDictionary<int, string> _serverNames;
    private readonly Func<(int ServerId, string Name)?>? _myself;
    private readonly SettingsFlyoutViewModel? _settings;
    private (int ServerId, string Name)? _pending;
    // The snapshot on the twin tab, for its cards anew when the setting changes.
    private DigitalTwin? _openedTwin;
    // The snapshots ticked, by file, in the order ticked; kept while the list reloads.
    private readonly List<string> _picked = [];
    // The favourites, by file name (see DigitalTwinLibrary.LoadFavourites).
    private HashSet<string> _favourites = new(StringComparer.OrdinalIgnoreCase);
    // The notes, by file name (see DigitalTwinLibrary.LoadNotes).
    private Dictionary<string, string> _notes = new(StringComparer.OrdinalIgnoreCase);
    // 1 while a reload is posted and not begun (see OnLibraryChanged).
    private int _reloadPosted;
    // The snapshots of the last load: the next takes those whose files haven't changed instead of reading them again.
    private List<DigitalTwinLibrary.Entry>? _loaded;

    // serverNames: the game data's server names by id; homeServerId: the player's own server, chosen to start with;
    // myself: the player's character (as the game named it, or remembered), for "Update myself"; settings: for "Use last
    // battle's skill levels" (without them, on).
    public DigitalTwinLibraryViewModel(DigitalTwinLibrary library, DigitalTwinService twins, LocalizationService localization,
        IReadOnlyDictionary<int, string> serverNames, int? homeServerId, Func<(int ServerId, string Name)?>? myself = null, SettingsFlyoutViewModel? settings = null)
    {
        _library = library;
        _twins = twins;
        _localization = localization;
        _serverNames = serverNames;
        _myself = myself;
        _settings = settings;
        if (settings is not null)
            settings.PropertyChanged += OnSettingsChanged;
        Regions = [.. RegionCodes.Select(code => new TwinRegionOption(code, localization[$"TwinLibrary_Region_{code}"]))];
        SelectServer(homeServerId);
        CompareText = string.Format(CultureInfo.CurrentCulture, localization["TwinLibrary_Compare"], 0);
        OpenedName = localization["TwinLibrary_TwinTab"];
        NoteText = localization["TwinLibrary_Note"];
        _library.Changed += OnLibraryChanged;
        _twins.Changed += OnTwinChanged;
        _twins.Progressed += OnTwinProgressed;
    }

    public ObservableCollection<DigitalTwinLibraryRow> Twins { get; } = [];

    public ObservableCollection<TwinLookupRow> Lookups { get; } = [];

    // The tabs: the list, the favourites, the snapshot opened from either, the comparison.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsListTab), nameof(IsFavouritesTab), nameof(IsTwinTab), nameof(IsCompareTab), nameof(IsListShown))]
    public partial int SelectedTab { get; set; }

    public bool IsListTab { get => SelectedTab == ListTab; set => ShowTab(ListTab, value); }

    public bool IsFavouritesTab { get => SelectedTab == FavouritesTab; set => ShowTab(FavouritesTab, value); }

    // The list and the favourites are the same list, all of it or the favourites.
    public bool IsListShown => SelectedTab is ListTab or FavouritesTab;

    [ObservableProperty]
    public partial IReadOnlyList<DigitalTwinLibraryRow> ShownTwins { get; set; } = [];

    // Above the list: what it holds; in it, a word when it's empty.
    [ObservableProperty]
    public partial string? NoteText { get; set; }

    [ObservableProperty]
    public partial string? EmptyText { get; set; }

    // The trash beside "Compare", asking: "Delete 3 entries?".
    [ObservableProperty]
    public partial string? DeleteTickedText { get; set; }

    public bool IsTwinTab { get => SelectedTab == TwinTab; set => ShowTab(TwinTab, value); }

    public bool IsCompareTab { get => SelectedTab == CompareTab; set => ShowTab(CompareTab, value); }

    // The snapshot opened from the list: its cards, and its name for its tab.
    [ObservableProperty]
    public partial DigitalTwinSheet? OpenedTwin { get; set; }

    [ObservableProperty]
    public partial string? OpenedName { get; set; }

    [ObservableProperty]
    public partial TwinComparisonViewModel? Comparison { get; set; }

    // "Compare (3)": how many are ticked.
    [ObservableProperty]
    public partial string CompareText { get; set; }

    [ObservableProperty]
    public partial bool IsAddingManually { get; set; }

    public IReadOnlyList<TwinRegionOption> Regions { get; }

    [ObservableProperty]
    public partial TwinRegionOption? SelectedRegion { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<TwinServerOption> Servers { get; set; } = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddCommand))]
    public partial TwinServerOption? SelectedServer { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddCommand))]
    public partial string LookUpName { get; set; } = "";

    // How the lookup asked here goes (Update myself's or Add manually's).
    [ObservableProperty]
    public partial string? AddStatus { get; set; }

    public async Task LoadAsync()
    {
        var known = _loaded;
        var (entries, favourites, notes) = await Task.Run(() => (_library.Load(known), _library.LoadFavourites(), _library.LoadNotes()));
        (_loaded, _favourites, _notes) = (entries, favourites, notes);
        _picked.RemoveAll(path => !entries.Exists(entry => entry.Path == path));
        Twins.Clear();
        foreach (var entry in entries)
        {
            var file = System.IO.Path.GetFileName(entry.Path);
            Twins.Add(new DigitalTwinLibraryRow(entry, this) { IsPicked = _picked.Contains(entry.Path), IsFavourite = _favourites.Contains(file), Note = _notes.GetValueOrDefault(file) });
        }
        UpdatePicks();
        RefreshShown();
        ShowLookups(keepDone: false);
        // Without the player's own server: the server of the newest snapshot.
        if (SelectedServer is null && entries.Count > 0)
            SelectServer(entries[0].Twin.ServerId);
    }

    public void Dispose()
    {
        _library.Changed -= OnLibraryChanged;
        _twins.Changed -= OnTwinChanged;
        _twins.Progressed -= OnTwinProgressed;
        if (_settings is not null)
            _settings.PropertyChanged -= OnSettingsChanged;
    }

    // "Use last battle's skill levels" switched: the open snapshot's cards and the comparison anew, the comparison's
    // reference and boxes as they were.
    private void OnSettingsChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(SettingsFlyoutViewModel.UseSeenSkillLevels))
            return;

        var seenOf = SeenOf();
        if (_openedTwin is { } twin)
            OpenedTwin = DigitalTwinSheet.From(twin, _localization, seenOf?.Invoke(twin));
        if (Comparison is { } comparison)
            comparison.SeenOf = seenOf;
    }

    // The levels the game sent for a snapshot's player in the last boss fight seen with them, read anew; none while "Use
    // last battle's skill levels" is off.
    // ponytail: an open tab doesn't follow a fight that ends meanwhile (opening it again does); raise an event from
    // DigitalTwinLibrary.RememberSeenLevels if that's missed.
    private Func<DigitalTwin, SeenSkillLevels?>? SeenOf()
    {
        if (_settings is { UseSeenSkillLevels: false })
            return null;

        var seen = _library.LoadSeenLevels();
        return twin => seen.GetValueOrDefault(DigitalTwinLibrary.PlayerKey(twin.ServerId, twin.Name));
    }

    // A region's servers, by name; the thousands digit of the id is the side (1 Elyos, 2 Asmodian).
    internal static List<TwinServerOption> ServersOf(IReadOnlyDictionary<int, string> serverNames, string region, LocalizationService localization) =>
        [.. serverNames.Where(server => DigitalTwinService.RegionOf(server.Key) == region && server.Value.Length > 0)
            .Select(server => new TwinServerOption(server.Key, server.Value, localization[server.Key / 1000 == 1 ? "TwinLibrary_Elyos" : "TwinLibrary_Asmodian"]))
            .OrderBy(static server => server.Name, StringComparer.CurrentCultureIgnoreCase)];

    partial void OnSelectedRegionChanged(TwinRegionOption? value)
    {
        Servers = value is null ? [] : ServersOf(_serverNames, value.Code, _localization);
        if (SelectedServer is { } server && !Servers.Contains(server))
            SelectedServer = null;
    }

    private void SelectServer(int? serverId)
    {
        if (serverId is not { } id || DigitalTwinService.RegionOf(id) is not { } region)
            return;

        SelectedRegion = Regions.First(option => option.Code == region);
        SelectedServer = Servers.FirstOrDefault(server => server.Id == id);
    }

    [RelayCommand]
    private void ToggleAddManually() => IsAddingManually = !IsAddingManually;

    // A tab's button unticked by clicking it again: ticked again, as the tab stays open.
    private void ShowTab(int tab, bool show, [CallerMemberName] string? property = null)
    {
        if (show)
            SelectedTab = tab;
        else if (SelectedTab == tab)
            Dispatcher.UIThread.Post(() => OnPropertyChanged(property));
    }

    partial void OnSelectedTabChanged(int value)
    {
        DeleteTickedText = null;
        RefreshShown();
    }

    // The list tab shows the list itself (so it doesn't jump when a heart is clicked), the favourites tab the favourites,
    // unticking the others: nothing that isn't shown gets compared or deleted.
    private void RefreshShown()
    {
        var favourites = SelectedTab == FavouritesTab;
        if (favourites)
        {
            foreach (var row in Twins.Where(static row => row.IsPicked && !row.IsFavourite).ToList())
                row.IsPicked = false;
        }

        ShownTwins = favourites ? [.. Twins.Where(static row => row.IsFavourite)] : Twins;
        NoteText = _localization[favourites ? "TwinLibrary_FavouritesNote" : "TwinLibrary_Note"];
        EmptyText = ShownTwins.Count > 0 || !favourites && Lookups.Count > 0 ? null : _localization[favourites ? "TwinLibrary_NoFavourites" : "TwinLibrary_Empty"];
    }

    // A snapshot's heart: filled for a favourite; kept beside the snapshots.
    internal void ToggleFavourite(DigitalTwinLibraryRow row)
    {
        row.IsFavourite = !row.IsFavourite;
        var file = System.IO.Path.GetFileName(row.Path);
        if (row.IsFavourite)
            _favourites.Add(file);
        else
            _favourites.Remove(file);
        _library.SaveFavourites(_favourites);
        RefreshShown();
    }

    // A snapshot's pencil: its note, one line (line breaks and tabs become spaces); an empty one goes. The row is the
    // current one with that file, as the list may have reloaded while the note was being written.
    internal void SetNote(DigitalTwinLibraryRow row, string? text)
    {
        var note = (text ?? "").ReplaceLineEndings(" ").Replace('\t', ' ').Trim();
        var file = System.IO.Path.GetFileName(row.Path);
        if (note.Length > 0)
            _notes[file] = note;
        else
            _notes.Remove(file);
        _library.SaveNotes(_notes);
        foreach (var shown in Twins.Where(shown => shown.Path == row.Path))
            shown.Note = note.Length > 0 ? note : null;
    }

    // The tutorial's twin on the twin tab, or compared with the player's own (the made-up one first, as the reference);
    // the user's ticks stay as they are.
    internal void ShowTutorial(DigitalTwin twin, DigitalTwin? own)
    {
        var seenOf = SeenOf();
        _openedTwin = twin;
        OpenedTwin = DigitalTwinSheet.From(twin, _localization, seenOf?.Invoke(twin));
        OpenedName = twin.Name;
        if (own is not null)
            Comparison = new TwinComparisonViewModel([twin, own], _localization) { ShowDifference = true, SeenOf = seenOf };
        SelectedTab = own is null ? TwinTab : CompareTab;
    }

    // A click on a snapshot: its cards on the twin tab.
    internal void Open(DigitalTwinLibraryRow row)
    {
        _openedTwin = row.Twin;
        OpenedTwin = DigitalTwinSheet.From(row.Twin, _localization, SeenOf()?.Invoke(row.Twin));
        OpenedName = row.Name;
        SelectedTab = TwinTab;
    }

    internal void PickChanged(DigitalTwinLibraryRow row)
    {
        if (!row.IsPicked)
            _picked.Remove(row.Path);
        else if (!_picked.Contains(row.Path))
            _picked.Add(row.Path);
        DeleteTickedText = null;
        UpdatePicks();
    }

    private void UpdatePicks()
    {
        CompareText = string.Format(CultureInfo.CurrentCulture, _localization["TwinLibrary_Compare"], _picked.Count);
        CompareCommand.NotifyCanExecuteChanged();
        DeleteTickedCommand.NotifyCanExecuteChanged();
    }

    private bool CanCompare() => _picked.Count is >= 2 and <= MaxCompared;

    private bool CanDeleteTicked() => _picked.Count > 0;

    // The trash beside "Compare": the first click asks ("Delete 3 entries?"), the second deletes every ticked snapshot.
    [RelayCommand(CanExecute = nameof(CanDeleteTicked))]
    private void DeleteTicked()
    {
        if (DeleteTickedText is null)
        {
            DeleteTickedText = _picked.Count == 1 ? _localization["TwinLibrary_DeleteTickedOne"] : string.Format(CultureInfo.CurrentCulture, _localization["TwinLibrary_DeleteTicked"], _picked.Count);
            return;
        }

        foreach (var row in Twins.Where(static row => row.IsPicked).ToList())
            Remove(row);
        DeleteTickedText = null;
        UpdatePicks();
        RefreshShown();
    }

    [RelayCommand(CanExecute = nameof(CanCompare))]
    private void Compare()
    {
        Comparison = new TwinComparisonViewModel([.. _picked.Select(path => Twins.First(row => row.Path == path).Twin)], _localization) { SeenOf = SeenOf() };
        SelectedTab = CompareTab;
    }

    private bool CanAdd() => SelectedServer is not null && LookUpName.Trim().Length > 0;

    [RelayCommand(CanExecute = nameof(CanAdd))]
    private void Add() => LookUp(SelectedServer!.Id, LookUpName.Trim());

    // "Update myself": the player looked up again, like a character added manually; before the overlay knows who they play,
    // it says so.
    [RelayCommand]
    private void UpdateMyself()
    {
        if (_myself?.Invoke() is { } me)
            LookUp(me.ServerId, me.Name);
        else
            (_pending, AddStatus) = (null, _localization["OwnTwin_Unknown"]);
    }

    private void LookUp(int serverId, string name)
    {
        _pending = (serverId, name);
        _twins.Request(serverId, name, again: true);
        ShowPending();
    }

    // A row's trash button: the first click asks ("Delete?"), the second deletes the snapshot's file, and the snapshot
    // goes for this session too.
    internal void Delete(DigitalTwinLibraryRow row)
    {
        if (!row.IsDeleteArmed)
        {
            foreach (var other in Twins)
                other.IsDeleteArmed = false;
            row.IsDeleteArmed = true;
            return;
        }

        Remove(row);
        UpdatePicks();
        RefreshShown();
    }

    // A snapshot goes: its file, its favourite mark and its note, and for this session too.
    private void Remove(DigitalTwinLibraryRow row)
    {
        Twins.Remove(row);
        _picked.Remove(row.Path);
        if (_favourites.Remove(System.IO.Path.GetFileName(row.Path)))
            _library.SaveFavourites(_favourites);
        if (_notes.Remove(System.IO.Path.GetFileName(row.Path)))
            _library.SaveNotes(_notes);
        _library.Delete(row.Path);
        _twins.Remove(row.Twin);
    }

    private void OnTwinChanged(int serverId, string name)
    {
        if (_pending is { } pending && pending.ServerId == serverId && string.Equals(pending.Name, name.Trim(), StringComparison.OrdinalIgnoreCase))
            Dispatcher.UIThread.Post(ShowPending);
        Dispatcher.UIThread.Post(() => ShowLookups(keepDone: true));
    }

    private void OnTwinProgressed() => Dispatcher.UIThread.Post(() => ShowLookups(keepDone: true));

    // The lookups waiting or running, in the order asked. One done stays (full) until the list's reload brings its snapshot
    // in (keepDone), so the list doesn't jump.
    // ponytail: a snapshot the library couldn't save (disk full) leaves its row up until the next reload.
    private void ShowLookups(bool keepDone)
    {
        var fetches = _twins.Fetches();
        var shown = Lookups.Count;
        for (var i = Lookups.Count - 1; i >= 0; i--)
        {
            var row = Lookups[i];
            if (!fetches.Exists(row.Is) && !(keepDone && _twins.Get(row.ServerId, row.Name).State == DigitalTwinState.Ready))
                Lookups.RemoveAt(i);
        }

        foreach (var fetch in fetches)
        {
            var row = Lookups.FirstOrDefault(row => row.Is(fetch));
            if (row is null)
                Lookups.Add(row = new TwinLookupRow(fetch.ServerId, fetch.Name, _serverNames.GetValueOrDefault(fetch.ServerId, "?")));
            row.ClassName = fetch.ClassName;
            row.Progress = fetch.Progress;
        }

        if (Lookups.Count != shown)
            RefreshShown();
    }

    private void ShowPending()
    {
        if (_pending is not { } pending)
            return;

        var lookup = _twins.Get(pending.ServerId, pending.Name);
        var culture = CultureInfo.CurrentCulture;
        AddStatus = lookup.State switch
        {
            DigitalTwinState.Queued or DigitalTwinState.Loading => string.Format(culture, _localization["TwinLibrary_Looking"], pending.Name, _serverNames.GetValueOrDefault(pending.ServerId, "?"),
                _twins.EstimatedMinutes),
            DigitalTwinState.Ready => string.Format(culture, _localization["TwinLibrary_Added"], lookup.Twin?.Name ?? pending.Name),
            DigitalTwinState.NotFound => _localization["Twin_NotFound"],
            DigitalTwinState.Failed => string.Format(culture, _localization["Twin_Failed"], lookup.Error),
            DigitalTwinState.Unsupported => _localization["Twin_Unsupported"],
            _ => null
        };
    }

    // A reload posted but not begun yet covers the changes after it too, as it reads the folder later: deleting the ticked
    // snapshots (a change each) reloads once.
    private void OnLibraryChanged()
    {
        if (Interlocked.Exchange(ref _reloadPosted, 1) == 0)
            Dispatcher.UIThread.Post(() =>
            {
                Volatile.Write(ref _reloadPosted, 0);
                _ = LoadAsync();
            });
    }
}

public sealed record TwinRegionOption(string Code, string Name)
{
    public override string ToString() => Name;
}

// Shown as "Lumiel · Asmodian".
public sealed record TwinServerOption(int Id, string Name, string Side)
{
    public override string ToString() => $"{Name} · {Side}";
}

// A lookup waiting or running, above the snapshots: the character (and server), their class with its icon once the profile
// is in (or from their last snapshot), and how far along it is (0 to 1).
public sealed partial class TwinLookupRow(int serverId, string name, string server) : ObservableObject
{
    public int ServerId { get; } = serverId;

    public string Name { get; } = name;

    public string Server { get; } = server;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ClassIcon))]
    public partial string? ClassName { get; set; }

    public IImage? ClassIcon => DisplayIconCache.ResolveClassIcon(ClassName is null ? null : DigitalTwinLibraryRow.ClassOf(ClassName));

    [ObservableProperty]
    public partial double Progress { get; set; }

    internal bool Is(DigitalTwinFetch fetch) => fetch.ServerId == ServerId && string.Equals(fetch.Name, Name, StringComparison.OrdinalIgnoreCase);
}

// One snapshot: the character (and server), their class with its icon, gear score (the website's item level), combat
// power, when it was taken and the user's note. A click opens it, its box ticks it (to compare or delete together), its
// pencil gives it a note, its heart marks it as a favourite, its trash button asks once before it deletes.
public sealed partial class DigitalTwinLibraryRow(DigitalTwinLibrary.Entry entry, DigitalTwinLibraryViewModel library) : ObservableObject
{
    public DigitalTwin Twin { get; } = entry.Twin;

    public string Path { get; } = entry.Path;

    [ObservableProperty]
    public partial bool IsDeleteArmed { get; set; }

    [ObservableProperty]
    public partial bool IsPicked { get; set; }

    [ObservableProperty]
    public partial bool IsFavourite { get; set; }

    [ObservableProperty]
    public partial string? Note { get; set; }

    partial void OnIsPickedChanged(bool value) => library.PickChanged(this);

    [RelayCommand]
    private void ToggleFavourite() => library.ToggleFavourite(this);

    [RelayCommand]
    private void Delete() => library.Delete(this);

    [RelayCommand]
    private void Open() => library.Open(this);

    public string Name => Twin.Name;

    public string Server => Twin.ServerName;

    public string ClassName => Twin.ClassName;

    public IImage? ClassIcon => DisplayIconCache.ResolveClassIcon(ClassOf(Twin.ClassName));

    public int GearScore => Twin.ItemLevel;

    public int CombatPower => Twin.CombatPower;

    public string TakenAt => Twin.FetchedAt.ToLocalTime().ToString("g", CultureInfo.CurrentCulture);

    // The website's English class names; the Spiritmaster is the game data's Elementalist.
    internal static CharacterClass? ClassOf(string className) =>
        string.Equals(className, "Spiritmaster", StringComparison.OrdinalIgnoreCase) ? CharacterClass.Elementalist
        : Enum.TryParse<CharacterClass>(className, ignoreCase: true, out var characterClass) && characterClass != CharacterClass.None ? characterClass
        : null;
}
