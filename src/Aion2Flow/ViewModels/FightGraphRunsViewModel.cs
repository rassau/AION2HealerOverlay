using System.Collections.ObjectModel;
using System.Globalization;
using Avalonia.Layout;
using Avalonia.Threading;
using Cloris.Aion2Flow.Controls;
using Cloris.Aion2Flow.SceneRuntime.Archive;
using Cloris.Aion2Flow.SceneRuntime.Stores;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Logging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Cloris.Aion2Flow.ViewModels;

// A dungeon to pick in the runs tabs by its map (0: a scene the overlay didn't know); no map: all of them.
public sealed record FightRunDungeon(uint? MapId, string Name)
{
    public override string ToString() => Name;
}

// A metric's cell of a run: its value, marked where the run is the character's best of the boss.
public sealed record FightRunCell(string Text, bool IsBest);

// A column head of the runs tables: a click sorts by it, the best first; another click the other way round.
public sealed partial class FightRunColumn(FightGraphRunsViewModel owner, string key, double width, HorizontalAlignment alignment) : ObservableObject
{
    public string Key { get; } = key;

    [RelayCommand]
    private void Sort() => owner.SortBy(Key);

    public double Width { get; } = width;

    public HorizontalAlignment Alignment { get; } = alignment;

    [ObservableProperty]
    public partial string Text { get; set; } = string.Empty;

    // The hover text: what it is (as the meter's column says), an addition that stands out (a cleric's UHS), then how the
    // runs have it and the sorting.
    [ObservableProperty]
    public partial string? Tip { get; set; }

    [ObservableProperty]
    public partial string? Note { get; set; }

    [ObservableProperty]
    public partial string? Hint { get; set; }
}

// A run in a table: which boss, when, how long, its values per metric, and what can be done with it.
public sealed partial class FightRunRow(FightGraphRunsViewModel owner, BestRun run, string boss, IReadOnlyList<FightRunCell> cells, bool highlight, bool canTick = false,
    bool isTicked = false) : ObservableObject
{
    public BestRun Run { get; } = run;

    // The stored runs have a tick box: the ticked ones go into the comparison.
    public bool CanTick { get; } = canTick;

    [ObservableProperty]
    public partial bool IsTicked { get; set; } = isTicked;

    partial void OnIsTickedChanged(bool value) => owner.Tick(Run, value);

    public string Boss { get; } = boss;

    public string When { get; } = run.At.ToLocalTime().ToString("yy-MM-dd HH:mm", CultureInfo.CurrentCulture);

    public string Time { get; } = TimeSpan.FromMilliseconds(run.Milliseconds).ToString(@"m\:ss", CultureInfo.CurrentCulture);

    public IReadOnlyList<FightRunCell> Cells { get; } = cells;

    // In the stored runs, a best stands out from the user's own.
    public bool Highlight { get; } = highlight;

    // Only what the user stored goes in the trash; a best stays while it's one.
    public bool CanDelete => Run.Custom;

    [ObservableProperty]
    public partial bool IsDeleteArmed { get; set; }

    [RelayCommand]
    private void Delete() => owner.Delete(this);

    [RelayCommand]
    private Task Open() => owner.OpenAsync(this);
}

// The fight graphs' Best runs and Stored runs tabs: the character's best pulls of each boss (a column per metric, the ones
// a run is the best in marked) and the pulls they stored, with the bests among them in another colour.
public sealed partial class FightGraphRunsViewModel : ObservableObject, IDisposable
{
    private const string BossKey = "Boss";
    private const string WhenKey = "When";
    private const string TimeKey = "Time";
    private const int MaxCompared = 5;
    private static readonly FightMetric[] MetricColumns =
        [FightMetric.Damage, FightMetric.Healing, FightMetric.DamageTaken, FightMetric.UnhealedHealth, FightMetric.RecoveryTime, FightMetric.Aggro, FightMetric.Stagger];

    private readonly BestRunStore _store;
    private readonly SettingsFlyoutViewModel _settings;
    private readonly GameResourceService _resources;
    private readonly Func<(int ServerId, string Name)?> _character;
    private readonly Action<BestRun, ArchivedEncounterRecord> _show;
    private readonly Func<IReadOnlyList<BestRun>, Task> _compare;
    // The ticked runs in the order they were ticked: the first leads the comparison.
    private readonly List<Guid> _ticked = [];
    private string _sortKey = WhenKey;
    private bool _bestFirst = true;
    private bool _refreshing;

    internal FightGraphRunsViewModel(BestRunStore store, SettingsFlyoutViewModel settings, GameResourceService resources, Func<(int ServerId, string Name)?> character,
        Action<BestRun, ArchivedEncounterRecord> show, Func<IReadOnlyList<BestRun>, Task>? compare = null)
    {
        _store = store;
        _settings = settings;
        _resources = resources;
        _character = character;
        _show = show;
        _compare = compare ?? (static _ => Task.CompletedTask);
        Columns.Add(new FightRunColumn(this, BossKey, 140, HorizontalAlignment.Left));
        Columns.Add(new FightRunColumn(this, WhenKey, 92, HorizontalAlignment.Left));
        Columns.Add(new FightRunColumn(this, TimeKey, 40, HorizontalAlignment.Right));
        foreach (var metric in MetricColumns)
            Columns.Add(new FightRunColumn(this, metric.ToString(), 58, HorizontalAlignment.Right));
        _store.Changed += OnStoreChanged;
    }

    public ObservableCollection<FightRunDungeon> Dungeons { get; } = [];

    [ObservableProperty]
    public partial FightRunDungeon? SelectedDungeon { get; set; }

    public ObservableCollection<FightRunColumn> Columns { get; } = [];

    public ObservableCollection<FightRunRow> BestRows { get; } = [];

    public ObservableCollection<FightRunRow> StoredRows { get; } = [];

    [ObservableProperty]
    public partial string? BestEmptyText { get; set; }

    [ObservableProperty]
    public partial string? StoredEmptyText { get; set; }

    // While the overview shows the group's damage taken: the bests still go by the user's own.
    [ObservableProperty]
    public partial string? TakenNote { get; set; }

    // Why the last run couldn't be opened, if it couldn't.
    [ObservableProperty]
    public partial string? Status { get; set; }

    // "Compare (3)": two to five ticked runs.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CompareText))]
    [NotifyCanExecuteChangedFor(nameof(CompareCommand))]
    public partial int TickedCount { get; set; }

    public string CompareText => string.Format(CultureInfo.CurrentCulture, _settings.Localization["TwinLibrary_Compare"], TickedCount);

    private bool CanCompare => TickedCount is >= 2 and <= MaxCompared;

    [RelayCommand(CanExecute = nameof(CanCompare))]
    private Task Compare()
    {
        // A ticked best the store dropped on a worker (a better kill) is left out; the Refresh posted with it unticks it.
        var runs = _store.Runs;
        BestRun[] picked = [.. _ticked.Select(id => runs.FirstOrDefault(run => run.Id == id)).OfType<BestRun>()];
        return picked.Length >= 2 ? _compare(picked) : Task.CompletedTask;
    }

    internal void Tick(BestRun run, bool ticked)
    {
        _ticked.Remove(run.Id);
        if (ticked)
            _ticked.Add(run.Id);
        TickedCount = _ticked.Count;
    }

    // "Ultimate Berk · 25-11-12 22:10 · 3:12": a compared run's heading.
    internal string TitleOf(BestRun run) =>
        $"{BossName(run)} · {run.At.ToLocalTime().ToString("yy-MM-dd HH:mm", CultureInfo.CurrentCulture)} · {TimeSpan.FromMilliseconds(run.Milliseconds).ToString(@"m\:ss", CultureInfo.CurrentCulture)}";

    // A run's history entry as stored with it; null (and the reason in Status) when it can't be read.
    internal async Task<ArchivedEncounterRecord?> RecordOfAsync(BestRun run)
    {
        Status = null;
        try
        {
            await using var stream = File.OpenRead(_store.FileOf(run));
            // Off the UI thread like the history import: the entry's journal and stores are rebuilt in the read loop.
            var records = await Task.Run(() => SceneArchiveFile.ReadAsync(stream));
            if (records.Count > 0)
                return records[0];
        }
        catch (Exception ex)
        {
            AppLog.Write(AppLogLevel.Warning, $"Opening the run '{_store.FileOf(run)}' failed: {ex}");
        }

        Status = _settings.Localization["FightGraphs_OpenFailed"];
        return null;
    }

    // A click on a column head: by it, the best first (or the newest, the fastest, the boss's name), again the other way.
    internal void SortBy(string key)
    {
        _bestFirst = key != _sortKey || !_bestFirst;
        _sortKey = key;
        Refresh();
    }

    partial void OnSelectedDungeonChanged(FightRunDungeon? value)
    {
        if (!_refreshing)
            Refresh();
    }

    // Everything anew from the store: the character's runs, the dungeons they're in, the two tables.
    public void Refresh()
    {
        var localization = _settings.Localization;
        var includeOverhealing = _settings.IncludeOverhealing;
        var character = _character();
        var runs = _store.Runs
            .Where(run => character is not { } known || run.ServerId == known.ServerId && string.Equals(run.Character, known.Name, StringComparison.Ordinal))
            .ToArray();

        _refreshing = true;
        try
        {
            var picked = SelectedDungeon?.MapId;
            Dungeons.Clear();
            Dungeons.Add(new FightRunDungeon(null, localization["FightGraphs_AllDungeons"]));
            foreach (var mapId in runs.Select(static run => run.MapId).Distinct().Order())
                Dungeons.Add(new FightRunDungeon(mapId, DungeonName(mapId)));
            SelectedDungeon = Dungeons.FirstOrDefault(dungeon => dungeon.MapId == picked) ?? Dungeons[0];
        }
        finally
        {
            _refreshing = false;
        }

        var rows = runs
            .Where(run => SelectedDungeon?.MapId is not { } mapId || run.MapId == mapId)
            .Select(run =>
            {
                var bestKeys = _store.BestKeysOf(run);
                return (Run: run, Best: bestKeys.Intersect(KeysOf(run, includeOverhealing)).ToHashSet());
            })
            .ToArray();
        var sorted = Sorted(rows, includeOverhealing);

        // A deleted run is no longer ticked.
        _ticked.RemoveAll(id => !_store.Runs.Any(run => run.Id == id));
        TickedCount = _ticked.Count;
        OnPropertyChanged(nameof(CompareText));
        Fill(BestRows, sorted.Where(static row => row.Best.Count > 0), highlight: false, includeOverhealing);
        Fill(StoredRows, sorted.Where(static row => row.Run.Custom || row.Best.Count > 0), highlight: true, includeOverhealing, canTick: true);
        BestEmptyText = BestRows.Count == 0 ? localization["FightGraphs_NoBestRuns"] : null;
        StoredEmptyText = StoredRows.Count == 0 ? localization["FightGraphs_NoStoredRuns"] : null;
        // The overview shows the group's damage taken (Taken*), the runs still go by the user's own: said below the bests.
        TakenNote = runs.Any(run => BestRunKeys.UsesGroup(_settings.FightGraphsTaken, run.Class)) ? localization["FightGraphs_GroupTakenNote"] : null;

        // A cleric's runs go by the group's missing HP and recovery time (or anyone's, as the switches say): "UHS*" and
        // "Rec.*", the note standing out in their hover texts.
        foreach (var column in Columns)
        {
            var mode = column.Key switch
            {
                nameof(FightMetric.UnhealedHealth) => _settings.FightGraphsUhs,
                nameof(FightMetric.RecoveryTime) => _settings.FightGraphsRec,
                _ => (GroupValueMode?)null,
            };
            var group = mode is { } switched && runs.Any(run => BestRunKeys.UsesGroup(switched, run.Class));
            column.Text = HeaderOf(column.Key) + (group ? "*" : string.Empty) + (column.Key == _sortKey ? (_bestFirst ? " ▾" : " ▴") : string.Empty);
            var isMetric = column.Key is not (BossKey or WhenKey or TimeKey);
            column.Tip = isMetric ? localization[FightGraphsViewModel.ShortKeyOf(Enum.Parse<FightMetric>(column.Key)) + "Tip"] : null;
            // The cleric note names both values, so only while both switches are on Auto (this one is); else the note on this
            // value alone.
            column.Note = !group ? null
                : mode != GroupValueMode.Auto ? localization["FightGraphs_GroupNote"]
                : localization[_settings.FightGraphsUhs == _settings.FightGraphsRec ? "FightGraphs_ClericUhsNote" : "FightGraphs_ClericUhsOverviewNote"];
            column.Hint = isMetric
                ? localization["FightGraphs_RunValuesNote"] + Environment.NewLine + localization["FightGraphs_SortTip"]
                : localization["FightGraphs_SortTip"];
        }
    }

    // A run's value keys per metric column: healing as the meter shows it, a cleric's missing HP the group's (as the
    // switches say).
    private string[] KeysOf(BestRun run, bool includeOverhealing) => [.. MetricColumns.Select(metric => KeyOf(metric, run, includeOverhealing))];

    private string KeyOf(FightMetric metric, BestRun run, bool includeOverhealing) =>
        BestRunKeys.Of(metric, includeOverhealing, run.Class, _settings.FightGraphsUhs, _settings.FightGraphsRec);

    public void Dispose() => _store.Changed -= OnStoreChanged;

    // The trash: asks once, then the run leaves the stored ones (a best stays a best).
    internal void Delete(FightRunRow row)
    {
        if (!row.IsDeleteArmed)
        {
            foreach (var other in StoredRows)
                other.IsDeleteArmed = false;
            row.IsDeleteArmed = true;
            return;
        }

        _store.Remove(row.Run);
    }

    // The run's history entry in the meter, its pull in the fight graphs.
    internal async Task OpenAsync(FightRunRow row)
    {
        if (await RecordOfAsync(row.Run) is { } record)
            _show(row.Run, record);
    }

    private void OnStoreChanged() => Dispatcher.UIThread.Post(Refresh);

    private string DungeonName(uint mapId) =>
        _resources.ResolveMapName(mapId) is { Length: > 0 } name ? name : _settings.Localization["Scene_Unknown"];

    // Training dummies share their bests, so they go by one name.
    private string BossName(BestRun run) =>
        run.Dummy ? _settings.Localization["FightGraphs_TrainingDummy"] :
        _resources.ResolveNpcName(run.NpcCode) is { Length: > 0 } name && !name.StartsWith("NPC-", StringComparison.Ordinal) ? name : run.Boss;

    private string HeaderOf(string key) => key switch
    {
        BossKey => _settings.Localization["FightGraphs_ColumnBoss"],
        WhenKey => _settings.Localization["FightGraphs_ColumnWhen"],
        TimeKey => _settings.Localization["FightGraphs_ColumnTime"],
        _ => _settings.Localization[FightGraphsViewModel.ShortKeyOf(Enum.Parse<FightMetric>(key))],
    };

    // By the picked column: a metric's best first (more or less, as it counts for the character), the newest, the
    // fastest, the boss's name; the other way round after a second click.
    private (BestRun Run, HashSet<string> Best)[] Sorted((BestRun Run, HashSet<string> Best)[] rows, bool includeOverhealing)
    {
        IOrderedEnumerable<(BestRun Run, HashSet<string> Best)> ordered = _sortKey switch
        {
            BossKey => rows.OrderBy(row => BossName(row.Run), StringComparer.CurrentCulture),
            TimeKey => rows.OrderBy(static row => row.Run.Milliseconds),
            WhenKey => rows.OrderByDescending(static row => row.Run.At),
            _ => MetricOrder(rows, Enum.Parse<FightMetric>(_sortKey), includeOverhealing, _bestFirst),
        };
        var sorted = ordered.ThenByDescending(static row => row.Run.At).ToArray();
        if (!_bestFirst)
            Array.Reverse(sorted);
        return sorted;
    }

    // A run without the value ("–", one kept before the metric was, or the group's UHS and recovery time of one kept before
    // build 122: see ValueOf) goes last, either way round.
    private IOrderedEnumerable<(BestRun Run, HashSet<string> Best)> MetricOrder((BestRun Run, HashSet<string> Best)[] rows, FightMetric metric, bool includeOverhealing,
        bool bestFirst) =>
        rows.OrderByDescending(row =>
        {
            var key = KeyOf(metric, row.Run, includeOverhealing);
            if (ValueOf(row.Run, key) is not { } value)
                return bestFirst ? double.NegativeInfinity : double.PositiveInfinity;

            return BestRunKeys.HigherIsBetter(key, row.Run.Class) ? value : -value;
        });

    private void Fill(ObservableCollection<FightRunRow> target, IEnumerable<(BestRun Run, HashSet<string> Best)> rows, bool highlight, bool includeOverhealing,
        bool canTick = false)
    {
        target.Clear();
        foreach (var (run, best) in rows)
        {
            var cells = KeysOf(run, includeOverhealing)
                .Select(key => new FightRunCell(ValueOf(run, key) is { } value ? Format(key, value) : "–", best.Contains(key)))
                .ToArray();
            target.Add(new FightRunRow(this, run, BossName(run), cells, highlight && best.Count > 0, canTick, canTick && _ticked.Contains(run.Id)));
        }
    }

    // A run's value as the tables show it: none where it doesn't compare with the others', the group's UHS and recovery
    // time of a run kept before build 122, which counted players outside the group and members on other maps too
    // (BestRunStore.Ranks).
    private static double? ValueOf(BestRun run, string key) =>
        BestRunStore.Ranks(run, key) && run.Values.TryGetValue(key, out var value) ? value : null;

    // As the store has them: per second, missing HP on average, aggro as the share of the pull, the recovery time the pull's.
    private static string Format(string key, double value) => key switch
    {
        nameof(FightMetric.Aggro) => (value * 100).ToString("0", CultureInfo.CurrentCulture) + "%",
        nameof(FightMetric.Stagger) => value.ToString("0.0", CultureInfo.CurrentCulture),
        nameof(FightMetric.RecoveryTime) or BestRunKeys.GroupRecoveryTime => FightGraph.Seconds(value),
        _ => FightGraph.Compact(value),
    };
}
