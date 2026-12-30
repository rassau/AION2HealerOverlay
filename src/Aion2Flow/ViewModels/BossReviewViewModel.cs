using System.Collections.ObjectModel;
using System.Globalization;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Cloris.Aion2Flow.SceneRuntime.Archive;
using Cloris.Aion2Flow.SceneRuntime.Combat;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.SceneRuntime.Stores;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Settings;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Cloris.Aion2Flow.ViewModels;

// What a boss's review covers: a pull of an entry (null: the live scene; its history entry once that's over), or all of that
// boss's in the run, told by one of them.
internal sealed record BossReviewTarget(ArchivedEncounterRecord? Record, Guid EncounterId, int FightIndex, bool AllPulls);

// How a review's cells are coloured (build 158, the user's wish of 29 Dec 2026): the redder, the closer to the player's
// highest value; or from green over yellow to red, from the smallest value to the highest of each player, of each attack or
// of all together.
public enum BossReviewColours { MaxPerPlayer, MapPerPlayer, MapPerAttack, MapOverAll }

// What a row or a column is about: an attack, or a value of the players', with its hover text; or a player, by their number in
// the entry whose context names them.
public sealed record BossReviewLabel(string Text, string? Tip = null);

public sealed partial class BossReviewPlayer : ObservableObject
{
    // Changed in the one that's there: a live entry's context is a new one whenever anyone comes into sight, and a long name
    // made anew scrolls from its start again.
    [ObservableProperty]
    public partial SceneDisplayContext? Context { get; set; }

    [ObservableProperty]
    public partial int Id { get; set; }
}

// The damage a player took from an attack and beside it, in brackets, how often it killed them; or their DPS, or their time
// alive and beside it its share.
public sealed record BossReviewCell(string Value, string Beside = "", bool IsShare = false, IBrush? Colour = null, string? Tip = null);

public sealed partial class BossReviewRow : ObservableObject
{
    [ObservableProperty]
    public partial object? Head { get; set; }

    public ObservableCollection<BossReviewCell> Cells { get; } = [];
}

// A boss fight's review (the user's wish, 29 Dec 2026): who took how much from which attack in a pull, or in all of that
// boss's pulls in the run, and what killed whom, to see who needs help with what (BossReview); with each player's DPS and time
// alive as the meter has them. The attacks have their names from the list of the bosses' attacks, the player's own too
// (BossMechanics); those of one name are one. They go down the side and the players across, or the other way round. A
// right-click on the fight's title bar opens it (MainWindow.OfferReviewMenu) in a frame of its own (DetailsPopOutWindow).
public sealed partial class BossReviewViewModel : ObservableObject, IFrameContent, IDisposable
{
    // Nobody reads more of them, and each cell is a control: field bosses have had 339 players.
    private const int MaxPlayers = 24;
    // So many steps a colour has: with each hit of a fight still going, few cells get another one.
    private const int Shades = 20;

    // Up to a player's highest value; the red number of deaths still reads on it (contrast 4.5).
    private static readonly IBrush[] s_reds = [.. Enumerable.Range(0, Shades + 1).Select(static shade => new ImmutableSolidColorBrush(Color.Parse("#E66767"), 0.35 * shade / Shades))];
    // From green over yellow to red, dark enough for the text on them (contrast 6 on the frame alone, 4.3 with a bright game
    // behind it).
    private static readonly IBrush[] s_map = [.. Enumerable.Range(0, Shades + 1).Select(static shade => MapColour((double)shade / Shades))];

    private readonly LocalizationService _localization;
    private readonly BossMechanics _mechanics;
    private readonly Dictionary<Guid, DeathReader> _deaths = [];
    private Dictionary<SceneBossFight, (Dictionary<AttackKey, AttackSum> Attacks, Dictionary<int, PullSum> Players)> _sums = [];
    private Dictionary<(int Server, string Name), BossReviewPlayer> _players = [];
    private IReadOnlyList<(FightGraphSource Source, int Index)> _pulls = [];
    private CombatantStatisticsScope _scope;

    internal BossReviewViewModel(BossReviewTarget target, LocalizationService localization, BossMechanics mechanics)
    {
        (Target, _localization, _mechanics) = (target, localization, mechanics);
        var last = mechanics.Settings.Current;
        (PlayersDown, ColourIndex, ByDamage) = (last.BossReviewPlayersDown, (int)last.BossReviewColours, last.BossReviewByDamage);
        mechanics.Changed += OnNamesChanged;
    }

    internal BossReviewTarget Target { get; set; }

    // Not while it's hidden with the meter.
    internal bool Shown { get; set; } = true;

    internal long BuiltAt { get; set; }

    [ObservableProperty]
    public partial string? FrameTitle { get; private set; }

    // The players down the side and the attacks across, instead of the other way round.
    [ObservableProperty]
    public partial bool PlayersDown { get; set; }

    // The colours chosen (BossReviewColours), and whether they go by the damage instead of the deaths.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsMap))]
    public partial int ColourIndex { get; set; }

    [ObservableProperty]
    public partial bool ByDamage { get; set; }

    // Red text can't be read on every colour of a map.
    public bool IsMap => Colours != BossReviewColours.MaxPerPlayer;

    private BossReviewColours Colours => (BossReviewColours)ColourIndex;

    // What the columns are about.
    public ObservableCollection<object> Columns { get; } = [];

    // The rows that stay as the others scroll: the players' DPS, DPS alive and time alive and all attacks together; with the
    // players down the side, all of them together.
    public ObservableCollection<BossReviewRow> Top { get; } = [];

    // The attacks, those that killed most first, then by damage; or the players, your group first, then the same way.
    public ObservableCollection<BossReviewRow> Rows { get; } = [];

    // How many of the players it shows, if not all.
    [ObservableProperty]
    public partial string? PlayersShown { get; private set; }

    [ObservableProperty]
    public partial bool IsNobodyHit { get; private set; }

    // After each new table, for the frame that shows it.
    internal event Action? Built;

    public void Dispose() => _mechanics.Changed -= OnNamesChanged;

    [RelayCommand]
    private void SwitchSides() => PlayersDown = !PlayersDown;

    partial void OnPlayersDownChanged(bool value) => OnChosen();

    partial void OnColourIndexChanged(int value) => OnChosen();

    partial void OnByDamageChanged(bool value) => OnChosen();

    // The next review opens as this one was last set.
    private void OnChosen()
    {
        // Not the constructor's.
        if (_pulls.Count == 0)
            return;

        _mechanics.Settings.Update(last => (last.BossReviewPlayersDown, last.BossReviewColours, last.BossReviewByDamage) = (PlayersDown, Colours, ByDamage));
        Build();
    }

    // Works out the pulls it hasn't yet (a finished one keeps its SceneBossFight, one still going has a new one with every
    // change) and builds the table anew if there was one, or on force (another language).
    // ponytail: on the UI thread, and a live pull from its start each second; 72 ms for an entry of 1.3 million events, 23 ms
    // for a pull of 339 players. Off it, as the fight graphs do (FightEventsCheckpoint), if that's ever felt.
    internal void Show(IReadOnlyList<(FightGraphSource Source, int Index)> pulls, CombatantStatisticsScope scope, bool force)
    {
        var sums = new Dictionary<SceneBossFight, (Dictionary<AttackKey, AttackSum>, Dictionary<int, PullSum>)>(ReferenceEqualityComparer.Instance);
        foreach (var (source, index) in pulls)
        {
            var fight = source.Fights[index];
            if (_sums.TryGetValue(fight, out var known))
            {
                sums[fight] = known;
                continue;
            }

            if (!_deaths.TryGetValue(source.EncounterId, out var reader))
                _deaths[source.EncounterId] = reader = new DeathReader();
            // Also those of your group the meter has no row for in the pull, as they were hit before they did anything, or whose
            // class it didn't know yet: rare (6 in 601 pulls), but who falls to the first swing is whom this is for.
            // ponytail: not one who did nothing in the whole entry, whom no table lists; from the journal, if missed.
            int[] players = [.. BestRunRecorder.PlayersOf(fight).Union(source.Context is not { } context ? [] : context.Snapshot.Combatants.AsSpan().ToArray()
                .Where(row => row.Metrics.IsVisiblePlayerCombatant && !source.SamePlayers.ContainsKey(row.Id)
                    && MainViewModel.InStatisticsScope(row.Id, CombatantStatisticsScope.Force, context, source.SamePlayers))
                .Select(static row => row.Id))];
            var attacks = BossReview.Of(fight, players, (from, to) => source.EventsOf(players, from, to, null), reader.Read(source.Journal().Segment), source.SamePlayers);
            var (start, time, rows) = (fight.Snapshot.EncounterStartTime, fight.Snapshot.EncounterTime, fight.Snapshot.Combatants);
            sums[fight] = (attacks, players.ToDictionary(static id => id, id => new PullSum(rows.TryGetValue(id, out var row) ? row.DamageAmount : 0, time,
                reader.DeadMilliseconds(source.SamePlayers.Where(same => same.Value == id).Select(static same => same.Key).Prepend(id), start, start + time))));
            force = true;
        }

        // A reader holds its entry's journal, which is to go with the entry.
        foreach (var gone in _deaths.Keys.Except(pulls.Select(static pull => pull.Source.EncounterId)).ToArray())
            _deaths.Remove(gone);

        force |= sums.Count != _sums.Count || scope != _scope;
        (_sums, _pulls, _scope) = (sums, pulls, scope);
        if (force)
            Build();
    }

    private void OnNamesChanged(object? sender, EventArgs e) => Build();

    private void Build()
    {
        if (_pulls.Count == 0)
            return;

        var (own, at) = _pulls[0];
        // All pulls go by his name alone, if it's known: his number can be another one from pull to pull (MainViewModel.PullsOf).
        FrameTitle = !Target.AllPulls ? own.Titles[at]
            : string.Format(_localization["BossReview_AllPullsTitle"], own.Context?.ResolveNpcCatalogEntry(own.Fights[at].BossId) is { Name: { Length: > 0 } boss } ? boss
                : MainViewModel.BossFightTitle(own.Fights[at] with { Outcome = BossFightOutcome.Killed }, own.Context, _localization, archived: true), _pulls.Count);

        var players = new Dictionary<(int Server, string Name), (BossReviewPlayer Shown, bool InGroup, PullSum Part)>();
        var taken = new List<((int Server, string Name) Player, string Attack, string? By, AttackSum Sum)>();
        foreach (var (source, index) in _pulls)
        {
            var (fight, context) = (source.Fights[index], source.Context);
            var (attacks, parts) = _sums[fight];
            var ids = new Dictionary<int, (int Server, string Name)>();
            var hit = attacks.Keys.Where(static attack => attack.Skill != BossReview.NoHitSeen).Select(static attack => attack.PlayerId);
            foreach (var id in BestRunRecorder.PlayersOf(fight).Union(hit).Where(id => MainViewModel.InStatisticsScope(id, _scope, context, source.SamePlayers)))
            {
                // By name: the same character can have another number in the next entry, and another server: the group's rows
                // tell yours for a member from another one, their spawn tells their own (5 of 103 players: SceneIdentity).
                // ponytail: two of one name from two servers share a column in a dungeon; tell them apart by their numbers if
                // that ever shows.
                var player = context is not null && context.TryResolvePcMetadata(id, out var pc) && pc.HasNickname
                    ? (own.MapInstanceId == 0 ? pc.OriginServerId ?? 0 : 0, pc.Nickname) : (0, $"{source.EncounterId} {id}");
                // The pull's time counts once for two of one name.
                // ponytail: how long they were dead is the first one's alone, though a player who came back under a new number has
                // both, if the scene didn't take them for one (SameCharacterIds); in 0 of 601 pulls. Over both, if it shows.
                var part = ids.ContainsValue(player) ? parts[id] with { Time = 0, Dead = null } : parts[id];
                ids[id] = player;
                if (!players.TryGetValue(player, out var known))
                {
                    known = (_players.GetValueOrDefault(player) ?? new BossReviewPlayer(), MainViewModel.InStatisticsScope(id, CombatantStatisticsScope.Force, context, source.SamePlayers), default);
                    (known.Shown.Context, known.Shown.Id) = (context, id);
                }

                players[player] = known with { Part = known.Part + part };
            }

            foreach (var (attack, sum) in attacks)
            {
                if (ids.TryGetValue(attack.PlayerId, out var player))
                    taken.Add((player, NameOf(attack, fight.BossId, context, out var by), by, sum));
            }
        }

        _players = players.ToDictionary(static player => player.Key, static player => player.Value.Shown);
        // Your group, then the others, each by deaths and damage.
        var totals = taken.ToLookup(static hit => hit.Player, static hit => hit.Sum);
        var shown = players.Select(player => (player.Key, player.Value.Shown, player.Value.InGroup, player.Value.Part, Sum: Total(totals[player.Key])))
            .OrderByDescending(static player => player.InGroup).ThenByDescending(static player => player.Sum.Deaths).ThenByDescending(static player => player.Sum.Damage)
            .Take(MaxPlayers).ToArray();
        var attacksShown = taken.GroupBy(static hit => hit.Attack)
            .Select(attack => (Name: attack.Key, By: string.Join(", ", attack.Select(static hit => hit.By).OfType<string>().Distinct()),
                Sums: shown.Select(player => Total(attack.Where(hit => hit.Player == player.Key).Select(static hit => hit.Sum))).ToArray()))
            .Select(static attack => (attack.Name, attack.By, attack.Sums, Sum: Total(attack.Sums)))
            .Where(static attack => attack.Sum != default)
            .OrderByDescending(static attack => attack.Sum.Deaths).ThenByDescending(static attack => attack.Sum.Damage)
            .ToArray();
        // From which value to which the cells' colours go, by player, by attack or for all.
        var scales = attacksShown.SelectMany((attack, row) => attack.Sums.Select((sum, column) => (Scale: ScaleOf(row, column), Value: ValueOf(sum))))
            .Where(static cell => cell.Value is not null)
            .GroupBy(static cell => cell.Scale, static cell => cell.Value!.Value).ToDictionary(static scale => scale.Key, static scale => (Least: scale.Min(), Most: scale.Max()));

        // The attacks down and the players across, below what stays as they scroll; or with the sides switched.
        var time = _pulls.Sum(static pull => pull.Source.Fights[pull.Index].Snapshot.EncounterTime);
        var all = _localization["BossReview_AllAttacks"];
        List<object> columns = [new BossReviewLabel(_localization["BossFight_Sum"]), .. shown.Select(static player => player.Shown)];
        List<(object Head, BossReviewCell[] Cells)> rows =
        [
            (Label("ColumnHeader_Dps", "ColumnHeader_DpsTip"), PerSecond(static part => part.PerSecond)),
            (Label("ColumnHeader_DpsAlive", "ColumnHeader_DpsAliveTip"), PerSecond(static part => part.PerSecondAlive)),
            (Label("ColumnHeader_TimeAlive", "BossReview_TimeAliveTip"), [new BossReviewCell(string.Empty), .. shown.Select(static player => TimeAlive(player.Part))]),
            (new BossReviewLabel(all), [Cell(all, Total(shown.Select(static player => player.Sum))), .. shown.Select(player => Cell(all, player.Sum))]),
            .. attacksShown.Select((attack, row) => (Head: (object)new BossReviewLabel(attack.Name, TipOf(attack.Name, attack.By)),
                Cells: (BossReviewCell[])[Cell(attack.Name, attack.Sum), .. attack.Sums.Select((sum, column) => Cell(attack.Name, sum, ValueOf(sum) is { } value ? ColourOf(value, scales[ScaleOf(row, column)]) : null))])),
        ];
        var top = 4;
        if (PlayersDown)
            (columns, rows, top) = ([.. rows.Select(static row => row.Head)], [.. columns.Select((head, column) => (head, rows.Select(row => row.Cells[column]).ToArray()))], 1);

        PlayersShown = players.Count > shown.Length ? string.Format(_localization["BossReview_PlayersShown"], shown.Length, players.Count) : null;
        IsNobodyHit = attacksShown.Length == 0;
        Sync(Columns, columns);
        Sync(Top, rows[..top]);
        Sync(Rows, rows[top..]);
        Built?.Invoke();

        int ScaleOf(int attack, int player) => Colours switch { BossReviewColours.MapPerAttack => attack, BossReviewColours.MapOverAll => 0, _ => player };

        // None for a player the attack never hit, or whose damage wasn't seen: such a cell has no colour.
        long? ValueOf(AttackSum sum) => ByDamage ? sum.Damage > 0 ? sum.Damage : null : sum != default ? sum.Deaths : null;

        BossReviewLabel Label(string name, string tip) => new(_localization[name], Target.AllPulls ? $"{_localization[tip]}\n{_localization["BossReview_PullsTip"]}" : _localization[tip]);

        // All players' together as the meter's Sum row adds them up, also those there's no room for (the attacks' sums are of
        // the players shown); over several pulls each counts for the time of those they were in.
        BossReviewCell[] PerSecond(Func<PullSum, double> of)
        {
            var known = players.Values.Select(player => (Value: of(player.Part), player.Part.Time)).Where(static player => !double.IsNaN(player.Value)).ToArray();
            var sum = known.Length > 0 && time > 0 ? known.Sum(player => player.Value * player.Time / time) : double.NaN;
            return [.. shown.Select(player => of(player.Part)).Prepend(sum).Select(static value => new BossReviewCell(MainViewModel.FormatCompact(value, 3, null, null)))];
        }
    }

    // Only what differs, as it's a new table each second of a fight still going.
    private static void Sync<T>(ObservableCollection<T> shown, IReadOnlyList<T> now)
    {
        for (var i = 0; i < now.Count; i++)
        {
            if (i == shown.Count)
                shown.Add(now[i]);
            else if (!Equals(shown[i], now[i]))
                shown[i] = now[i];
        }

        while (shown.Count > now.Count)
            shown.RemoveAt(shown.Count - 1);
    }

    private static void Sync(ObservableCollection<BossReviewRow> shown, List<(object Head, BossReviewCell[] Cells)> now)
    {
        while (shown.Count > now.Count)
            shown.RemoveAt(shown.Count - 1);
        for (var i = 0; i < now.Count; i++)
        {
            if (i == shown.Count)
                shown.Add(new BossReviewRow());
            shown[i].Head = now[i].Head;
            Sync(shown[i].Cells, now[i].Cells);
        }
    }

    // The name of an attack, and who did it, if that's no player.
    private string NameOf(AttackKey attack, int bossId, SceneDisplayContext? context, out string? by)
    {
        var code = context is not null && context.TryResolveNpcCode(attack.SourceId, out var npc) ? npc : 0;
        by = code != 0 ? context!.ResolveNpcName(attack.SourceId) : null;
        if (attack.Skill == BossReview.NoHitSeen)
            return _localization["BossReview_NoHit"];

        var key = _mechanics.KeyOf(attack.Skill);
        var name = attack.Skill == 0 ? _localization["BossReview_Unknown"] : _mechanics.Name(key);
        // One without a name says more with its caster's, if that isn't the boss.
        return by is not null && attack.SourceId != bossId && (attack.Skill == 0 || name.EndsWith($" {key}", StringComparison.Ordinal)) ? $"{name} ({by})" : name;
    }

    private static AttackSum Total(IEnumerable<AttackSum> sums) => sums.Aggregate(default(AttackSum), static (total, sum) => total + sum);

    private string TipOf(string attack, string by) => attack == _localization["BossReview_NoHit"] ? $"{attack}\n{_localization["BossReview_NoHitTip"]}"
        : by.Length > 0 ? $"{attack}\n{string.Format(_localization["BossReview_By"], by)}" : attack;

    private BossReviewCell Cell(string attack, AttackSum sum, IBrush? colour = null)
    {
        if (sum == default)
            return new BossReviewCell(string.Empty);

        var hits = sum.Hits > 0 ? $"\n{string.Format(_localization["BossReview_HitsTip"], sum.Damage.ToString("N0"), sum.Hits, sum.Hardest.ToString("N0"))}" : null;
        var deaths = sum.Deaths > 0 ? $"\n{string.Format(_localization["BossReview_DeathsTip"], sum.Deaths)}" : null;
        return new BossReviewCell(sum.Damage > 0 ? MainViewModel.FormatCompact(sum.Damage, 3, null, null) : "–", sum.Deaths > 0 ? $"({sum.Deaths})" : string.Empty,
            Colour: colour, Tip: attack + hits + deaths);
    }

    // Written as the meter's Time alive column does.
    private static BossReviewCell TimeAlive(PullSum part) => double.IsNaN(part.Alive) ? new BossReviewCell("–")
        : new BossReviewCell(CombatantDetailsFlyoutViewModel.AliveSeconds(part.Dead!.Value, part.Time).ToString("#,##0' s'", CultureInfo.InvariantCulture),
            string.Create(CultureInfo.InvariantCulture, $"({part.Alive / part.Time:0%})"), IsShare: true);

    // Of equal values the map has only the ends: green if there's nothing, else red.
    private IBrush? ColourOf(long value, (long Least, long Most) scale) => !IsMap ? value > 0 ? s_reds[ShadeOf(Math.Sqrt((double)value / scale.Most))] : null
        : s_map[scale.Most > scale.Least ? ShadeOf((double)(value - scale.Least) / (scale.Most - scale.Least)) : value > 0 ? Shades : 0];

    private static int ShadeOf(double share) => (int)Math.Round(share * Shades);

    private static IBrush MapColour(double share)
    {
        var (from, to, part) = share < 0.5 ? (Color.Parse("#2E9E5B"), Color.Parse("#C9A227"), share * 2) : (Color.Parse("#C9A227"), Color.Parse("#D23B3B"), share * 2 - 1);
        return new ImmutableSolidColorBrush(Color.FromRgb(Mix(from.R, to.R), Mix(from.G, to.G), Mix(from.B, to.B)), 0.55);

        byte Mix(byte a, byte b) => (byte)Math.Round(a + (b - a) * part);
    }
}
