using System.Globalization;
using Cloris.Aion2Flow.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Cloris.Aion2Flow.ViewModels;

// The list of the bosses' attacks in the settings of the frame "Next mechanic" (build 156, the user's wish, 28 Dec 2026;
// BossAttacksView): by kind of dungeon, dungeon and boss, the bosses in the order they're killed in, all his versions
// (normal, hard) as one. A tick says whether the frame shows an attack; each can be renamed, and all of it passed on. The
// attacks and what the player did to them are BossMechanics'; attacks that come up in a fight join while the list is open.
public sealed partial class BossAttacksViewModel : ObservableObject, IDisposable
{
    private readonly BossMechanics _mechanics;
    private readonly GameResourceService _resources;
    private readonly LocalizationService _localization;
    // What the list was made of (Contents).
    private (int, int) _contents;

    internal BossAttacksViewModel(BossMechanics mechanics, GameResourceService resources, LocalizationService localization)
    {
        (_mechanics, _resources, _localization) = (mechanics, resources, localization);
        _mechanics.Changed += OnMechanicsChanged;
        _resources.ResourcesChanged += OnResourcesChanged;
        _localization.LanguageChanged += OnLanguageChanged;
        Build();
    }

    public LocalizationService Localization => _localization;

    // The kinds with bosses, each with its places (a dungeon's name is its own one's in the game's language).
    [ObservableProperty]
    public partial IReadOnlyList<BossAttacksKind> Kinds { get; private set; } = [];

    public void Dispose()
    {
        _mechanics.Changed -= OnMechanicsChanged;
        _resources.ResourcesChanged -= OnResourcesChanged;
        _localization.LanguageChanged -= OnLanguageChanged;
    }

    // To pass on; null while nothing was renamed, ticked or unticked.
    internal BossAttacksFile? Export() => _mechanics.Export() is { Bosses.Count: > 0 } file ? file : null;

    // What it returns takes it back.
    internal Action Import(BossAttacksFile file, bool ticks) => _mechanics.Import(file, ticks);

    // While a name is being typed, as its card hangs on a row: what's new meanwhile joins the list afterwards.
    internal bool IsHeld
    {
        get;
        set
        {
            field = value;
            OnMechanicsChanged(this, EventArgs.Empty);
        }
    }

    // The bosses in a file, by name; of many the first ten and how many there are: "Gelcos, Nazmun, … (49)".
    internal string BossesIn(BossAttacksFile file)
    {
        var names = file.Bosses.Select(boss => _resources.ResolveNpcName(boss.Code)).Distinct().ToArray();
        return names.Length > 10 ? $"{string.Join(", ", names[..10])}, … ({names.Length})" : string.Join(", ", names);
    }

    // How many attacks the bosses have in all, and how many of the bosses have no place yet: either changes with whatever
    // joins the list.
    private (int, int) Contents => (_mechanics.Bosses.Sum(boss => _mechanics.AttacksOf(boss).Count), _mechanics.Bosses.Count(boss => _mechanics.MapOf(boss) == 0));

    private void OnResourcesChanged(object? sender, string language) => Build();

    private void OnLanguageChanged(object? sender, EventArgs e) => Build();

    // Only the rows' texts and ticks, so nothing moves under the mouse; with something new the whole list, open where it was.
    private void OnMechanicsChanged(object? sender, EventArgs e)
    {
        if (_contents != Contents && !IsHeld)
        {
            Build();
            return;
        }

        foreach (var boss in Kinds.SelectMany(static kind => kind.Places).SelectMany(static place => place.Bosses))
            boss.Refresh();
    }

    private void Build()
    {
        _contents = Contents;
        var dungeons = _mechanics.Dungeons;
        var table = dungeons.SelectMany(static (dungeon, at) => dungeon.Bosses.Select((boss, order) => (boss, at, order)))
            .ToDictionary(boss => _resources.ResolveNpcName(boss.boss), static boss => (boss.at, boss.order));
        var bosses = _mechanics.Bosses.GroupBy(_resources.ResolveNpcName).Select(boss =>
        {
            // His place: by his name in the table, else by the map he was met on.
            var map = boss.Select(_mechanics.MapOf).FirstOrDefault(static map => map != 0);
            var (at, order) = table.TryGetValue(boss.Key, out var known) ? known : (DungeonOf(map), int.MaxValue);
            return (Name: boss.Key, Order: order, At: at < 0 ? int.MaxValue : at, Kind: at < 0 ? null : dungeons[at].Kind,
                Place: at >= 0 ? PlaceName(dungeons[at].Maps[0]) : map != 0 ? PlaceName(map) : _localization["BossAttacks_UnknownPlace"],
                Keys: boss.SelectMany(_mechanics.AttacksOf).Distinct().Order().ToArray());
        }).ToArray();
        var open = Kinds.SelectMany(static kind => kind.Places).Where(static place => place.IsExpanded).Select(static place => place.Name).ToHashSet();
        var openBosses = Kinds.SelectMany(static kind => kind.Places).SelectMany(static place => place.Bosses).Where(static boss => boss.IsExpanded).Select(static boss => boss.Name).ToHashSet();
        string?[] kinds = ["expedition", "transcendence", "sanctuary", null];
        string[] titles = ["BossAttacks_Expedition", "BossAttacks_Transcendence", "BossAttacks_Sanctuary", "BossAttacks_Elsewhere"];
        Kinds = [.. bosses.GroupBy(boss => Math.Max(0, Array.IndexOf(kinds, boss.Kind))).OrderBy(static kind => kind.Key).Select(kind => new BossAttacksKind(_localization[titles[kind.Key]],
            [.. kind.GroupBy(static boss => boss.Place).OrderBy(static place => place.Min(static boss => boss.At)).Select(place => new BossAttacksPlace(place.Key,
                [.. place.OrderBy(static boss => boss.Order).Select(boss => new BossAttacksBoss(boss.Name, Rows(boss.Name, boss.Keys), _mechanics) { IsExpanded = openBosses.Contains(boss.Name) })])
                { IsExpanded = open.Contains(place.Key) })]))];

        // The difficulty behind some places' names says nothing here: "Sanctum of Loathing (Challenge)". Behind others, on other
        // maps, it's the place itself (in German: "Schatzkammer (...)").
        string PlaceName(uint map) => _resources.ResolveMapName(map) is var name && map / 1_000 == 910 && name.EndsWith(')') && name.LastIndexOf('(') is > 0 and var bracket ? name[..bracket].TrimEnd() : name;

        // The dungeon a map is of, also one whose number isn't in the table yet but its name; -1: none.
        int DungeonOf(uint map)
        {
            if (map == 0)
                return -1;

            var at = dungeons.ToList().FindIndex(dungeon => dungeon.Maps.Contains(map));
            return at >= 0 ? at : dungeons.ToList().FindIndex(dungeon => PlaceName(dungeon.Maps[0]) == PlaceName(map));
        }
    }

    // A boss's rows, one for attacks that are one thing to the player (Ludra's crosses, his and his helpers'): first those the
    // overlay ticks, then his plain swings and what it doesn't know, each by name, those with only a number last.
    private BossAttackRow[] Rows(string boss, int[] keys) =>
        [.. keys.GroupBy(key => Array.Find(keys, first => _mechanics.AreAlike(first, key))).Select(row => new BossAttackRow([.. row], _mechanics, row => Describe(row, boss)))
            .OrderBy(row => _mechanics.IsPlain(row.Keys[0])).ThenBy(static row => row.Number is null).ThenBy(static row => row.Name, StringComparer.CurrentCulture).ThenBy(static row => row.Keys[0])];

    // What hovering an attack shows: its numbers, its original name if it was renamed, and the other bosses who have it too.
    private string Describe(BossAttackRow row, string boss)
    {
        List<string> lines = [string.Format(CultureInfo.CurrentCulture, _localization["BossAttacks_Id"], string.Join(", ", row.Keys))];
        if (_mechanics.FirstName(row.Keys[0]) is var first && first != row.Name)
            lines.Add(string.Format(CultureInfo.CurrentCulture, _localization["BossAttacks_FirstName"], first));
        var others = _mechanics.Bosses.Where(other => row.Keys.Any(_mechanics.AttacksOf(other).Contains)).Select(_resources.ResolveNpcName).Distinct().Where(other => other != boss).ToArray();
        if (others.Length > 0)
            lines.Add(string.Format(CultureInfo.CurrentCulture, _localization["BossAttacks_AlsoOf"], string.Join(", ", others)));
        return string.Join(Environment.NewLine, lines);
    }
}

public sealed record BossAttacksKind(string Name, IReadOnlyList<BossAttacksPlace> Places);

// A dungeon, or another place bosses were met at.
public sealed partial class BossAttacksPlace(string name, IReadOnlyList<BossAttacksBoss> bosses) : ObservableObject
{
    public string Name => name;

    public IReadOnlyList<BossAttacksBoss> Bosses => bosses;

    [ObservableProperty]
    public partial bool IsExpanded { get; set; }
}

public sealed partial class BossAttacksBoss : ObservableObject
{
    private readonly BossMechanics _mechanics;

    internal BossAttacksBoss(string name, IReadOnlyList<BossAttackRow> rows, BossMechanics mechanics) => (Name, Rows, _mechanics) = (name, rows, mechanics);

    public string Name { get; }

    public IReadOnlyList<BossAttackRow> Rows { get; }

    // How many of his attacks the frame shows, of how many.
    public string Count => $"{Rows.Count(static row => row.IsShown)}/{Rows.Count}";

    [ObservableProperty]
    public partial bool IsExpanded { get; set; }

    internal void Refresh()
    {
        foreach (var row in Rows)
            row.Refresh();
        OnPropertyChanged(nameof(Count));
    }

    [RelayCommand]
    private void SelectAll() => Show(true);

    [RelayCommand]
    private void ClearAll() => Show(false);

    // As the overlay ticks them at first.
    [RelayCommand]
    private void Reset() => Show(null);

    private void Show(bool? shown) => _mechanics.Show(Rows.SelectMany(static row => row.Keys), shown);
}

public sealed class BossAttackRow : ObservableObject
{
    private readonly BossMechanics _mechanics;
    private readonly Func<BossAttackRow, string> _describe;

    internal BossAttackRow(int[] keys, BossMechanics mechanics, Func<BossAttackRow, string> describe) => (Keys, _mechanics, _describe) = (keys, mechanics, describe);

    // The attack's number, its lowest cast's; several for attacks that are one thing to the player.
    internal int[] Keys { get; }

    public string Name => _mechanics.Name(Keys[0]);

    // Its number, null if its name has it already.
    public string? Number => Keys[0].ToString(CultureInfo.InvariantCulture) is var number && Name.EndsWith(number, StringComparison.Ordinal) ? null : number;

    public bool IsShown { get => Keys.All(_mechanics.IsShown); set => _mechanics.Show(Keys, value); }

    public string Tip => _describe(this);

    internal void Rename(string? name) => _mechanics.Rename(Keys, name);

    // All of it: the name, the number, the tick and the hover text.
    internal void Refresh() => OnPropertyChanged(string.Empty);
}
