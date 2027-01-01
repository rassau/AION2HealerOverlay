using System.Collections.ObjectModel;
using System.Globalization;
using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.SceneRuntime.Runtime;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Settings;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Cloris.Aion2Flow.ViewModels;

// The world bosses and when each comes back (build 159, the user's wish, 30 Dec 2026), one row each for the settings' list
// (WorldBossListView: Regions) and for the frame "World bosses" (WorldBossesWindow: Shown). Its step once a second takes what
// the game told since the last (WorldBossTimes), works out each boss's next time (WorldBosses.Next) and writes the rows' texts.
// Each boss has two ticks: a notice in the frame before it comes, and always in the frame. The ticks and what the game told
// last are kept in the settings, so an overlay started anew still knows the times. Three events stand in the same list
// (WorldBosses.Festival, Invasion, Outland). The frame's map has the bosses of your home map (Spots, WorldBossMap).
// ponytail: one server's times at a time, those of the last one told; two characters on different servers take turns.
public sealed class WorldBossesViewModel : ObservableObject
{
    private readonly SettingsService _settingsService;
    private readonly GameResourceService _resources;
    private readonly LocalizationService _localization;
    private readonly WorldBossRow[] _rows;
    private readonly Dictionary<uint, WorldBossReport> _reports;
    // The time each boss's reminders were heard for, by its code and whether it's the second one (Rings).
    private readonly Dictionary<(int Code, bool Second), long> _heard = [];
    private WorldBossReport? _taken;
    private long _now;

    public WorldBossesViewModel(SettingsService settingsService, GameResourceService resources, LocalizationService localization)
    {
        (_settingsService, _resources, _localization, _now) = (settingsService, resources, localization, WorldBossTimes.Now);
        _rows = [.. WorldBosses.All.Select(boss => new WorldBossRow(boss, this))];
        _reports = settingsService.Current.WorldBossReports.DistinctBy(static report => report.Map).ToDictionary(static report => report.Map);
        resources.ResourcesChanged += (_, _) => Build();
        localization.LanguageChanged += (_, _) => Build();
        Build();
    }

    // The bosses by map: your side's own, both sides' until the game told the times of one, then the Abyss's; the events last.
    public IReadOnlyList<WorldBossRegion> Regions { get; private set => SetProperty(ref field, value); } = [];

    // Those in the frame, the next to come on top (Show).
    public ObservableCollection<WorldBossRow> Shown { get; } = [];

    // Your side's home map, the one the game last told the times of; 0 until it told one's.
    internal uint Home { get; private set; }

    // Its bosses on the frame's map, by their time, and what's written below it: the next one to come and the teleport point to
    // go there by, or those of the next three; empty while no time is known (Show).
    internal IReadOnlyList<WorldBossSpot> Spots { get; private set; } = [];

    internal string Route { get; private set; } = string.Empty;

    // After each step, for the frame.
    internal event Action? Stepped;

    // now: the server's clock.
    internal void Step(long now)
    {
        _now = now;
        Take();
        foreach (var row in _rows)
        {
            row.Tell(Next(row.Boss), now, _localization, _resources);
            if (row.Boss == WorldBosses.Invasion)
                row.Name = NameOf(row);
        }

        Stepped?.Invoke();
    }

    // For the frame, at each step: which bosses it lists. Those ticked for a notice from so many minutes before they come until
    // they're killed, or gone by for a while (an invasion only once it's open: before that nobody knows whether there is one); and
    // those ticked to always show. second: how many minutes before the second reminder is (the user's wish, 31 Dec 2026), 0: there's
    // none; the longer of the two times counts for the frame. three: also the next three to come on your home map, ticked or not
    // (build 162, the user's wish, 31 Dec 2026); gold is then what's ticked, not only what has its notice. Returns which of the
    // reminders is to be heard now.
    internal (bool First, bool Second) Show(int minutes, int second = 0, bool three = false)
    {
        Chart(three);
        var (first, again) = (false, false);
        foreach (var row in Regions.SelectMany(static region => region.Rows))
        {
            row.IsDue = IsDue(row, Math.Max(minutes, second));
            row.IsGold = row.IsDue || three && row.IsTicked;
            first |= Rings(row, minutes, second: false);
            again |= Rings(row, second, second: true);
        }

        WorldBossRow[] shown = [.. Regions.SelectMany(static region => region.Rows).Where(static row => row.IsDue || row.Always || row.Number > 0)
            .OrderBy(static row => row.Spawn.State switch { WorldBossState.Up => 0, WorldBossState.Unknown => 2, _ => 1 }).ThenBy(static row => row.Spawn.At)];
        if (!Shown.SequenceEqual(shown))
        {
            Shown.Clear();
            foreach (var row in shown)
                Shown.Add(row);
        }

        return (first, again);
    }

    private bool IsDue(WorldBossRow row, int minutes) => minutes > 0 && row.Notify &&
        (row.Spawn.State == WorldBossState.Up || row.Spawn.State != WorldBossState.Unknown && row.Spawn.At - _now <= minutes * WorldBosses.Minute);

    // Whether a boss's reminder is to be heard now. Once each time it comes, however often it's in the frame for that: a time that
    // was only worked out moves by some minutes once the game tells it. Not one that's been up for a while already (at 0: nobody
    // knows for how long).
    private bool Rings(WorldBossRow row, int minutes, bool second)
    {
        var (key, at) = ((row.Boss.Code, second), row.Spawn.At);
        // Heard while more minutes were set, to try it out: anew once it's due by the fewer. A minute's leeway, as the server's
        // clock is measured anew every 10 s.
        if (at - _now > (minutes + 1) * WorldBosses.Minute && _heard.GetValueOrDefault(key) == at)
            _heard.Remove(key);
        if (!IsDue(row, minutes) || at == 0 || _heard.TryGetValue(key, out var heard) && Math.Abs(at - heard) < 15 * WorldBosses.Minute)
            return false;

        _heard[key] = at;
        return at > _now - 5 * WorldBosses.Minute;
    }

    // The map (build 161, the user's wish, 31 Dec 2026). The next to come is the first of the ticked bosses, with either tick, or of
    // all while none has one: those without a tick are ignored, on the map too, where they're only faint. three: the first three of
    // all, numbered, gold with a tick and white without, and each boss that's up is green, ticked or not.
    private void Chart(bool three)
    {
        Home = _reports.Values.Where(static report => WorldBosses.Homes.Contains(report.Map)).MaxBy(static report => report.ReadAt)?.Map ?? 0;
        WorldBossRow[] rows = Home == 0 ? [] : [.. _rows.Where(row => row.Boss.Map == Home).OrderBy(static row => row.Spawn.At)];
        var ticked = Array.Exists(rows, static row => row.IsTicked);
        WorldBossRow[] next = [.. rows.Where(row => (three || row.IsTicked || !ticked) && row.Spawn.State is WorldBossState.About or WorldBossState.Exact && row.Spawn.At > _now).Take(three ? 3 : 1)];
        foreach (var row in _rows)
            row.Number = three ? Array.IndexOf(next, row) + 1 : 0;
        Spots = [.. rows.Select(row =>
        {
            var place = WorldBosses.PlaceOf(row.Boss)!;
            var mark = next.Contains(row) ? WorldBossMark.Next : row.IsUp && (three || row.IsTicked) ? WorldBossMark.Up : row.IsTicked ? WorldBossMark.Ticked : WorldBossMark.Plain;
            var left = mark == WorldBossMark.Plain || row.Spawn.State == WorldBossState.Unknown ? string.Empty : mark == WorldBossMark.Next && !three ? row.Left : row.Numbered(row.Short);
            return new WorldBossSpot(place.X, place.Y, mark, three ? row.IsTicked : mark == WorldBossMark.Next, left, Lines(row.Name, $"{row.Time}   {row.Left}", TeleportOf(row.Boss)));
        })];
        Route = three ? Lines(next.Select(row => row.Numbered(TeleportOf(row.Boss)!)))
            : next is [var only] ? Lines(string.Format(CultureInfo.CurrentCulture, _localization["WorldBosses_Next"], only.Name), TeleportOf(only.Boss)) : string.Empty;
    }

    internal static string Lines(params IEnumerable<string?> lines) => string.Join(Environment.NewLine, lines.Where(static line => line is not null));

    // "Teleport: 9. Marsh Outpost (120 m NNW)", in the language of the game's names: how far the boss is from there, and in which of
    // 16 directions (build 164, the user's wish, 31 Dec 2026); null for one that's on no home map.
    internal string? TeleportOf(WorldBoss boss) => WorldBosses.PlaceOf(boss) is { } place
        ? string.Format(CultureInfo.CurrentCulture, _localization["WorldBosses_Teleport"], place.Teleport.GetValueOrDefault(_resources.CurrentLanguage[..2]) ?? place.Teleport["en"],
            (place.Away + 5) / 10 * 10, _localization["WorldBosses_Directions"].Split(' ')[(int)Math.Round(place.Bearing / 22.5) % 16])
        : null;

    internal bool IsTicked(int code, bool always) => Ticks(_settingsService.Current, always).Contains(code);

    // A tick counts at once: the frame has the boss with it, not a second later.
    internal void Tick(int code, bool always, bool on)
    {
        if (IsTicked(code, always) == on)
            return;

        _settingsService.Update(settings =>
        {
            var ticks = Ticks(settings, always);
            if (on)
                ticks.Add(code);
            else
                ticks.Remove(code);
        });
        Stepped?.Invoke();
    }

    private static List<int> Ticks(AppSettings settings, bool always) => always ? settings.WorldBossesAlways : settings.WorldBossesNotified;

    private WorldBossSpawn Next(WorldBoss boss)
    {
        var (lower, middle) = (_settingsService.Current.LowerAbyssSiege, _settingsService.Current.MiddleAbyssSiege);
        return boss.Map == 0 ? WorldBosses.NextEvent(boss, WorldBossTimes.Invasion, lower != 0 ? lower : middle, _now)
            : WorldBosses.Next(boss, _reports.GetValueOrDefault(boss.Map), boss.Map == WorldBossTimes.MiddleAbyss ? middle : lower, _now);
    }

    // What the game told since the last step; into the settings only when a boss was killed or came back, not every 3 s.
    private void Take()
    {
        var (lower, middle) = WorldBossTimes.Sieges;
        if (lower != 0 && lower != _settingsService.Current.LowerAbyssSiege || middle != 0 && middle != _settingsService.Current.MiddleAbyssSiege)
            _settingsService.Update(settings => (settings.LowerAbyssSiege, settings.MiddleAbyssSiege) =
                (lower != 0 ? lower : settings.LowerAbyssSiege, middle != 0 ? middle : settings.MiddleAbyssSiege));

        if (WorldBossTimes.Newest is not { Bosses.Length: > 0 } report || ReferenceEquals(report, _taken))
            return;

        _taken = report;
        if (Array.TrueForAll(_rows, row => row.Boss.Map != report.Map))
            return;

        var known = _reports.GetValueOrDefault(report.Map);
        _reports[report.Map] = report;
        if (known is not null && known.Bosses.AsSpan().SequenceEqual(report.Bosses))
            return;

        _settingsService.Update(settings => settings.WorldBossReports = [.. _reports.Values]);
        if (known is null)
            Build();
    }

    // An invasion that's open by which it is.
    private string NameOf(WorldBossRow row) => row.Boss.Map != 0 ? _resources.ResolveNpcName(row.Boss.Code)
        : row.Boss == WorldBosses.Festival ? _localization["WorldBosses_Festival"]
        : row.Boss == WorldBosses.Outland ? _resources.ResolveMapName(SceneMapIdClassifier.AbyssOutland)
        : row.IsUp && _localization[$"WorldBosses_Invasion{WorldBossTimes.Invasion?.Kind}"] is { Length: > 0 } which
            ? string.Format(CultureInfo.CurrentCulture, _localization["WorldBosses_InvasionOpen"], which)
        : _localization["WorldBosses_Invasion"];

    // The rows by map, named in the game's language.
    private void Build()
    {
        foreach (var row in _rows)
            row.Name = NameOf(row);
        var homes = WorldBosses.Homes.Where(_reports.ContainsKey).ToArray();
        Regions = [.. _rows.Where(row => !WorldBosses.Homes.Contains(row.Boss.Map) || homes.Length == 0 || homes.Contains(row.Boss.Map))
            .GroupBy(static row => row.Boss.Map).Select(map => new WorldBossRegion(map.Key == 0 ? _localization["WorldBosses_Events"] : _resources.ResolveMapName(map.Key), [.. map]))];
        foreach (var row in _rows)
            row.Tell(Next(row.Boss), _now, _localization, _resources, anew: true);
    }
}

public sealed record WorldBossRegion(string Name, IReadOnlyList<WorldBossRow> Rows);

// How a boss is marked on the map, the last drawn over the others: one without a tick, one with, one that's up, and the next to come
// (or the next three).
public enum WorldBossMark : byte
{
    Plain,
    Ticked,
    Up,
    Next,
}

// A boss on the map of your side (WorldBossMap): where on its picture, 0 to 1 across and down, whether its mark is gold instead of
// white, what's beside its dot (how long until it comes, empty for none), and its hover text.
public sealed record WorldBossSpot(double X, double Y, WorldBossMark Mark, bool Gold, string Left, string Tip);

public sealed partial class WorldBossRow : ObservableObject
{
    private readonly WorldBossesViewModel _bosses;

    internal WorldBossRow(WorldBoss boss, WorldBossesViewModel bosses) => (Boss, _bosses) = (boss, bosses);

    internal WorldBoss Boss { get; }

    internal WorldBossSpawn Spawn { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Line))]
    public partial string Name { get; internal set; } = string.Empty;

    // Which of the next three to come it is while the frame shows those, 1 to 3; 0 for none (WorldBossesViewModel.Show).
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Line))]
    public partial int Number { get; internal set; }

    // Its name in the frame, with that number: "1. Gartua".
    public string Line => Numbered(Name);

    internal string Numbered(string text) => Number == 0 ? text : $"{Number}. {text}";

    // When it comes, by your PC's clock, or came: "21:00", on another day "Fri 21:00" (in the overlay's language, not Windows's),
    // "≈" before one that's only worked out; a dash while it isn't known.
    [ObservableProperty]
    public partial string Time { get; private set; } = string.Empty;

    // How long until then: "1h 23m", in the last hour to the second, or that it's up; of an event that's open, how long you can
    // still join.
    [ObservableProperty]
    public partial string Left { get; private set; } = string.Empty;

    // The same without seconds, for the map.
    internal string Short { get; private set; } = string.Empty;

    // By what it comes back, why its time isn't exact or known, and the teleport point to go there by.
    [ObservableProperty]
    public partial string Tip { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsUp { get; private set; }

    // It has a notice in the frame now (WorldBossesViewModel.Show).
    [ObservableProperty]
    public partial bool IsDue { get; internal set; }

    // In gold in the frame: it has a notice, or it's ticked while the frame shows the next three.
    [ObservableProperty]
    public partial bool IsGold { get; internal set; }

    internal bool IsTicked => Notify || Always;

    public bool Notify { get => _bosses.IsTicked(Boss.Code, always: false); set => _bosses.Tick(Boss.Code, always: false, value); }

    public bool Always { get => _bosses.IsTicked(Boss.Code, always: true); set => _bosses.Tick(Boss.Code, always: true, value); }

    // anew: its hover text too, in another language.
    internal void Tell(WorldBossSpawn spawn, long now, LocalizationService localization, GameResourceService resources, bool anew = false)
    {
        var (before, about) = (Spawn, spawn.State == WorldBossState.About);
        (Spawn, IsUp) = (spawn, spawn.State == WorldBossState.Up);
        var (at, today) = (DateTimeOffset.FromUnixTimeMilliseconds(spawn.At).LocalDateTime, DateTimeOffset.FromUnixTimeMilliseconds(now).LocalDateTime.Date);
        Time = spawn.At == 0 ? "–" : (about ? "≈" : string.Empty) + at.ToString(at.Date == today ? "HH:mm" : "ddd HH:mm", CultureInfo.GetCultureInfo(localization.CurrentLanguage));
        (Left, Short) = (Until(seconds: !about), Until(seconds: false));
        if (anew || before.State != spawn.State)
            Tip = Describe(spawn.State, localization, resources);

        // One that's worked out may still be a little early or late: "up?".
        string Until(bool seconds) => spawn.State == WorldBossState.Unknown ? "–" : IsUp && Boss.Map == 0 ? Span(spawn.At + Boss.Stays - now, seconds: true)
            : IsUp ? localization["WorldBosses_Up"] : spawn.At <= now ? localization["WorldBosses_Up"] + "?" : Span(spawn.At - now, seconds);
    }

    private string Describe(WorldBossState state, LocalizationService localization, GameResourceService resources)
    {
        if (Boss.Map == 0)
            return localization[Boss == WorldBosses.Festival ? "WorldBosses_FestivalTip" : Boss == WorldBosses.Invasion ? "WorldBosses_InvasionTip" : "WorldBosses_OutlandTip"];

        var rule = Boss.Comes is not null ? localization["WorldBosses_Scheduled"]
            : string.Format(CultureInfo.CurrentCulture, localization["WorldBosses_Cycle"], Span(Boss.Cycle * WorldBosses.Minute, seconds: false));
        var why = state switch
        {
            WorldBossState.About => localization["WorldBosses_About"],
            WorldBossState.Unknown when Boss.Comes is not null => localization["WorldBosses_UnknownAbyss"],
            WorldBossState.Unknown => string.Format(CultureInfo.CurrentCulture, localization["WorldBosses_Unknown"], resources.ResolveMapName(Boss.Map)),
            _ => null
        };
        return WorldBossesViewModel.Lines(rule, why, _bosses.TeleportOf(Boss));
    }

    // "2d 3h", "1h 23m", "11h", "23m 05s", "45s"; without seconds "23m".
    private static string Span(long milliseconds, bool seconds)
    {
        var span = TimeSpan.FromSeconds(Math.Ceiling(milliseconds / 1_000d));
        return span switch
        {
            { Days: > 0 } => $"{span.Days}d {span.Hours}h",
            { Hours: > 0, Minutes: 0 } => $"{span.Hours}h",
            { Hours: > 0 } => $"{span.Hours}h {span.Minutes}m",
            _ when !seconds => $"{Math.Max(1, span.Minutes)}m",
            { Minutes: > 0 } => $"{span.Minutes}m {span.Seconds:00}s",
            _ => $"{span.Seconds}s"
        };
    }
}
