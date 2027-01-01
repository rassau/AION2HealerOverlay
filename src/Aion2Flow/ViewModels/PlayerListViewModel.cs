using System.Collections.ObjectModel;
using System.Globalization;
using System.Numerics;
using Cloris.Aion2Flow.Capture;
using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.Presentation;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.SceneRuntime.Projection;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Audio;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Cloris.Aion2Flow.ViewModels;

// What the Players in sight frame goes by: a column each (a click on its head picks it, another turns the order round).
public enum PlayerListSort
{
    Distance,
    Name,
    Rank,
    CombatPower,
    Damage,
    // In the Abyss Outland alone, and never kept with the settings (PlayerListViewModel.ShowSort).
    Kills,
}

// The Players in sight frame: the players the game shows in sight, enemies first, then allies (your party and force left out
// at first: the group frame shows them; one who left them is listed again at once), as many of each as set; each with
// class, name, Abyss rank and combat power (from their spawn), their share of the damage you took and their distance as a
// group frame member's. The damage is the PvP death recap's walked hits in its "Damage counted" window, ending now
// (DeathRecapTracker.ReadLive), a summon's under its owner; the bar behind a line is that player's damage against the top
// attacker's in sight, as the meter's bars. A red frame round an enemy's line: their last aimed skill went at you
// (PlayerPositions.Aimed), until they target someone else or no one, leave sight or die; Enemies shown cuts such an enemy
// off only for another one (Fill). Every player comes from PlayerPositions.CopyInSight, which never has one in stealth: no
// line, no mark and no bar while hidden. Lines go by position: line i shows the i-th of the sorted players shown, filled
// anew at each read.
// Two sounds, each with a line at the top of the frame for 6 s: the high-rank alert, when an enemy of the rank set or higher
// comes into sight (each once per map, one sound every 5 s at most, none while you're dead; their rank in gold), and the
// stealth note, when an enemy listed in the last read goes into stealth in sight: their class only, never where they are
// (the game showed that moment too; nothing of them follows it).
// In the Abyss Outland (Outland; build 160, the user's wish, 30 Dec 2026), where all start with nothing, the rank and the combat
// power give way to the level in the match with the gear's points behind it and to the six slots, each in the colour of the piece
// in it (GearMarks; build 163), whoever killed someone has the number behind their name (the kill feed's; build 165, the user's
// wish, 31 Dec 2026), everyone is listed, and the alert is quiet.
public sealed partial class PlayerListViewModel(WinDivertCaptureService captureService, LocalizationService localization, SettingsFlyoutViewModel settings,
    GameResourceService resources, PlayerNameDisplayService names) : ObservableObject
{
    // ponytail: a read every 100 ms at most, not at the display's 144-240 Hz (critic gap 3): moves come about every 100 ms,
    // your own position about once a second, and a zerg's 400+ players are copied, read from the scene and sorted each time.
    private const long ReadEveryMilliseconds = 100;
    // One alert sound for a group coming into sight; a note stays this long.
    private const long AlertQuietMilliseconds = 5_000, NoteMilliseconds = 6_000;
    private readonly OwnHeading _heading = new();
    private readonly List<PlayerPositions.Seen> _seen = [];
    private readonly List<int> _ids = [];
    private readonly List<SightPlayer> _players = [];
    private readonly List<int> _stealthStarts = [];
    private long _stealthSequence;
    // Per map (its ids): the enemies alerted of, and every enemy of the last read, shown or not, by their class: a stealth
    // start counts only for one of them.
    private readonly HashSet<int> _alerted = [];
    private readonly Dictionary<int, CharacterClass?> _lastEnemies = [];
    // Capture clock (ms): the last alert sound, when its clip is over (the note's sound doesn't cut it off), the note's end.
    private long? _lastAlertAt;
    private long _alertSoundUntil, _noteUntil;
    // The players that may show, by section; lines are made only for those shown, a section's in its order (Fill).
    private readonly List<Candidate> _enemies = [];
    private readonly List<Candidate> _allies = [];
    private readonly List<Candidate> _shown = [];
    // With names off, each player's number as first named on this map ("Ranger 2" stays Ranger 2 as the order changes), and
    // the last number given per class.
    private readonly Dictionary<int, int> _ordinals = [];
    private readonly Dictionary<CharacterClass, int> _lastOrdinal = [];
    private int _self;
    private long? _readAt;
    // Whether the order the lines go by is turned round; the order by kills, once picked: true turned round. The latter is static, as
    // the frame has a new view model each time it's turned on, such as by a workflow's scene for each match.
    private bool _reversed = settings.PlayerListSortReversed;
    private static bool? _killsReversed;

    public ObservableCollection<PlayerListRow> Enemies { get; } = [];

    public ObservableCollection<PlayerListRow> Allies { get; } = [];

    // "Enemies · 12": every one in sight, shown or not.
    [ObservableProperty]
    public partial string EnemiesHead { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string AlliesHead { get; private set; } = string.Empty;

    // Allies shown 0 hides their section.
    [ObservableProperty]
    public partial bool ShowAllies { get; private set; } = settings.PlayerListMaxAllies > 0;

    // The list's width: 38 px more, a server's, while the names have them, so that they keep their room.
    [ObservableProperty]
    public partial double ListWidth { get; private set; } = WidthWith(names);

    // The arrows' column, while they're turned on and your position is known.
    [ObservableProperty]
    public partial bool ShowArrows { get; private set; }

    // The heads of the third and the fourth column with their hover texts: the Abyss rank and the combat power, in the Abyss
    // Outland the level and the gear.
    [ObservableProperty]
    public partial string RankHead { get; private set; } = localization["PlayerList_ColumnRank"];

    [ObservableProperty]
    public partial string RankHeadTip { get; private set; } = localization["PlayerList_ColumnRankTip"];

    [ObservableProperty]
    public partial string PowerHead { get; private set; } = localization["PlayerList_ColumnPower"];

    [ObservableProperty]
    public partial string PowerHeadTip { get; private set; } = localization["PlayerList_ColumnPowerTip"];

    // The kills' head, at the end of the name's column: in the Abyss Outland.
    [ObservableProperty]
    public partial bool ShowKills { get; private set; }

    // The column the lines go by, its head with the arrow: ▾ while the highest or most comes first, ▴ the nearest or A.
    [ObservableProperty]
    public partial PlayerListSort SortColumn { get; private set; } = settings.PlayerListSort;

    [ObservableProperty]
    public partial string SortArrow { get; private set; } = Arrow(settings.PlayerListSort, settings.PlayerListSortReversed);

    // "Damage taken: 12,345", all of it in the window, players' and NPCs': the sum the shares are of. None while you're dead
    // (the recap shows that).
    [ObservableProperty]
    public partial string? TotalDamage { get; private set; }

    // "Efgh (General) came into sight · 48 m", "An enemy Ranger went into stealth in sight": the last alert or stealth note,
    // for 6 s.
    [ObservableProperty]
    public partial string? Note { get; private set; }

    // The frame's own gear opens its part of these.
    public SettingsFlyoutViewModel Settings => settings;

    // A click on a column's head: the lines go by it in its own order (the nearest, A or the highest first); a click on the
    // column they go by already turns it round. Kept with the settings, and shown at the next frame.
    [RelayCommand]
    private void SortBy(PlayerListSort column)
    {
        var reversed = SortColumn == column && !_reversed;
        if (column == PlayerListSort.Kills)
            _killsReversed = reversed;
        else
            (_killsReversed, settings.PlayerListSort, settings.PlayerListSortReversed) = (null, column, reversed);
        ShowSort();
        _readAt = null;
    }

    // Also while folded: cheap at ten reads a second.
    public void ProcessUiFrame()
    {
        // The capture clock's, which stamps the positions and the recap's hits.
        var now = captureService.CaptureNow.ToUnixTimeMilliseconds();
        if (_readAt is { } last && now - last is >= 0 and < ReadEveryMilliseconds)
            return;

        _readAt = now;
        if (!captureService.IsDriverActive)
        {
            Update([], [], alive: false, 0, 0, null, false, now);
            return;
        }

        var self = captureService.Scene.Owner.MetadataRegistry.LocalPlayerEntityId;
        var (me, guessed) = _heading.Locate(self, now, settings.SmoothPositionUpdates);
        PlayerPositions.CopyInSight(now, _seen);
        // Who of them left your party or force: listed again at once, as on the map (GroupLeaves).
        GroupLeaves.Mark(_seen);
        // After the copy: a stealth starting between the two counts now, while that player still shows; the other way round
        // they'd be gone from this copy, so from the enemies the next read knows, and their note lost.
        PlayerPositions.CopyStealthStarts(ref _stealthSequence, _stealthStarts);
        _ids.Clear();
        foreach (var seen in _seen)
            _ids.Add(seen.EntityId);
        var scene = captureService.Scene;
        var alive = scene.CopySightPlayersTo(_ids, settings.PvpRecapWindowSeconds, _players, out var totalDamage);
        Update(_seen, _players, alive, totalDamage, self, me, guessed, now, _stealthStarts, scene.Kind != SceneKind.Boss || scene.BossState == BossSceneState.Recording);
    }

    internal void TrackHeading(PlayerPositions.Fix fix) => _heading.Track(fix);

    // seen and players: the same players in the same order (CopyInSight's, and the scene's for their ids); alive and
    // totalDamage: the live read's; self: your entity (0: not known), me: your position (null: not known), a guess while it's
    // a few seconds old; now: the capture clock's (Unix ms); stealthStarts: who went into stealth since the last read
    // (PlayerPositions.CopyStealthStarts); collecting: whether the scene journals your HP (with "Boss battles only", only
    // during a pull). Returns the sound it played and how loud, if any.
    internal (string? Sound, int VolumePercent)? Update(IReadOnlyList<PlayerPositions.Seen> seen, IReadOnlyList<SightPlayer> players, bool alive, long totalDamage, int self,
        Vector3? me, bool guessed, long now, IReadOnlyList<int>? stealthStarts = null, bool collecting = true)
    {
        // Between pulls with "Boss battles only" the scene journals no HP of yours, so it sees neither a death nor a revive
        // there, and a death in the pull would read as dead until the next pull or map. Not collecting counts as alive, as
        // the recap takes it as back from the death (PvpRecapViewModel.Update).
        alive |= !collecting;

        // Another map: its ids are new, so are the names' numbers, the alerts and the enemies last seen.
        if (self != _self)
        {
            _self = self;
            _ordinals.Clear();
            _lastOrdinal.Clear();
            _alerted.Clear();
            _lastEnemies.Clear();
        }

        _enemies.Clear();
        _allies.Clear();
        ShowSort();
        var byName = SortColumn == PlayerListSort.Name;
        var outland = Outland.Match is not null;
        var topDamage = 0L;
        for (var i = 0; i < players.Count; i++)
        {
            var player = players[i];
            if (!player.Known || player.InYourGroup && !seen[i].LeftGroup && settings.PlayerListHideGroup && !outland)
                continue;

            // Whole metres, as shown, so two players a few centimetres apart don't swap places at each read; not known last.
            var meters = me is { } mine ? (int)Math.Round(PlayerPositions.Between(mine, seen[i].Position).Meters) : int.MaxValue;
            // The red frame, enemies only: an ally's aimed skill at you is a heal or a buff.
            var targetsYou = player.IsEnemy && self > 0 && seen[i].AimedAt == self;
            // There the two columns sort by the level, the highest first as rank 1 is, and by the gear.
            OutlandFighter? fighter = outland && Outland.TryGetFighter(player.EntityId, out var known) ? known : null;
            (player.IsEnemy ? _enemies : _allies).Add(new Candidate(i, player.EntityId, meters, !outland ? player.Rank : fighter?.Rank ?? 0,
                !outland ? player.CombatPower : fighter?.Points ?? -1, player.Damage, byName ? Named(player).Name : null, targetsYou, fighter,
                outland ? Outland.KillsOf(player.EntityId) : 0));
            topDamage = Math.Max(topDamage, player.Damage);
        }

        _enemies.Sort(Compare);
        _allies.Sort(Compare);
        var culture = CultureInfo.CurrentCulture;
        Fill(Enemies, _enemies, settings.PlayerListMaxEnemies);
        Fill(Allies, _allies, settings.PlayerListMaxAllies);
        EnemiesHead = string.Format(culture, localization["PlayerList_Enemies"], _enemies.Count);
        AlliesHead = string.Format(culture, localization["PlayerList_Allies"], _allies.Count);
        ShowAllies = settings.PlayerListMaxAllies > 0;
        ListWidth = WidthWith(names);
        ShowArrows = settings.PlayerListShowArrows && settings.ShowDirectionArrows && me is not null;
        TotalDamage = alive ? string.Format(culture, localization["DamageTaken_Footer"], totalDamage.ToString("N0", culture)) : null;
        (RankHead, RankHeadTip) = (localization[outland ? "PlayerList_ColumnLevel" : "PlayerList_ColumnRank"], localization[outland ? "PlayerList_ColumnLevelTip" : "PlayerList_ColumnRankTip"]);
        (PowerHead, PowerHeadTip) = (localization[outland ? "PlayerList_ColumnGear" : "PlayerList_ColumnPower"], localization[outland ? "PlayerList_ColumnGearTip" : "PlayerList_ColumnPowerTip"]);
        ShowKills = outland;
        return Notes(players, alive, now, stealthStarts);

        // The section's lines, as many as shown, each filled from its player. An enemy who targets you is never cut
        // off, whatever the column sorted by: past the number shown, each takes the place of the last line of one who
        // doesn't, so the lines keep the sort's order; with more of them than shown, the first of them by it. No ally
        // targets you.
        void Fill(ObservableCollection<PlayerListRow> rows, List<Candidate> candidates, int max)
        {
            var targets = 0;
            foreach (var candidate in candidates)
                targets += candidate.TargetsYou ? 1 : 0;

            // The lines left for each kind, taken in the sort's order.
            var (framed, others) = (Math.Min(max, targets), max - Math.Min(max, targets));
            _shown.Clear();
            foreach (var candidate in candidates)
            {
                if (candidate.TargetsYou ? framed-- > 0 : others-- > 0)
                    _shown.Add(candidate);
            }

            var count = _shown.Count;
            while (rows.Count > count)
                rows.RemoveAt(rows.Count - 1);
            while (rows.Count < count)
                rows.Add(new PlayerListRow());

            for (var i = 0; i < count; i++)
            {
                var candidate = _shown[i];
                var player = players[candidate.Index];
                var row = rows[i];
                (row.Name, row.Server) = Named(player);
                row.KillsText = candidate.Kills > 0 ? candidate.Kills.ToString(CultureInfo.InvariantCulture) : null;
                row.Class = player.Class;
                row.RankText = !outland ? RankName(player.Rank, localization) : LevelText(candidate.Fighter) ?? "–";
                row.RankTip = !outland && player.Rank > 0 ? string.Format(culture, localization["PlayerList_RankTip"], row.RankText, player.Rank) : null;
                row.HighRank = !outland && player.IsEnemy && IsHighRank(player.Rank);
                row.PowerText = !outland ? Power(player.CombatPower) : string.Empty;
                row.Gear = candidate.Fighter?.Gear;
                row.GearTip = candidate.Fighter is { } worn ? GearTip(worn) : null;
                // The share as the recap's, of all the damage you took (NPCs' too); the bar against the top attacker's.
                row.ShareText = player.Damage > 0 && totalDamage > 0
                    ? string.Create(CultureInfo.InvariantCulture, $"{(long)Math.Round(100d * player.Damage / totalDamage, MidpointRounding.AwayFromZero)}%")
                    : string.Empty;
                row.Bar = player.Damage > 0 ? new ProgressSegment(player.Damage / (double)topDamage, MainViewModel.ClassBarBrushOf(player.Class)) : null;
                row.TargetsYou = candidate.TargetsYou;
                // No distance or arrow while the direction arrows are off (build 138); the order by distance stays.
                if (me is not { } mine || !settings.ShowDirectionArrows)
                {
                    row.DistanceText = string.Empty;
                    row.HasArrow = false;
                    continue;
                }

                var (meters, bearing, rise) = PlayerPositions.Between(mine, seen[candidate.Index].Position);
                row.DistanceText = string.Create(CultureInfo.InvariantCulture, $"{candidate.Meters} m");
                row.DistanceBrush = GroupFrameViewModel.DistanceBrush(candidate.Meters, settings.GroupFrameGreenMeters, settings.GroupFrameOrangeMeters,
                    settings.GroupFrameRangeMeters);
                row.IsPlacementGuessed = guessed;
                row.HasArrow = settings.PlayerListShowArrows;
                if (row.HasArrow)
                    _heading.Point(row, meters, bearing, rise);
            }
        }

        // The points, then a line per slot: "Weapon: yellow", "–" for an empty one.
        string GearTip(OutlandFighter worn) => string.Format(culture, localization["PlayerList_GearTip"],
            [worn.Points, .. Enumerable.Range(0, 6).Select(piece => worn.Quality(piece) is > 0 and var quality ? localization[$"PlayerList_GearColor_{quality}"] : "–")]);
    }

    // "12 (18)": the level in the Abyss Outland and in brackets the gear's points (the user's wish, 31 Dec 2026), on the map too; null
    // while the level isn't known.
    internal static string? LevelText(OutlandFighter? fighter) =>
        fighter is { Level: > 0 } known ? string.Create(CultureInfo.InvariantCulture, $"{known.Level} ({known.Points})") : null;

    // The stealth note and the high-rank alert of a read (see the class comment), one sound at most: the alert's, else the
    // note's unless the alert's still plays (a new sound stops the last). Returns the sound played and how loud.
    private (string? Sound, int VolumePercent)? Notes(IReadOnlyList<SightPlayer> players, bool alive, long now, IReadOnlyList<int>? stealthStarts)
    {
        if (Note is not null && now >= _noteUntil)
            Note = null;

        var culture = CultureInfo.CurrentCulture;
        // An enemy of the last read went into stealth: the note names the class only, as the list showed it. Where they went
        // and which way anyone faced, it never says (7 such in the Abyss recordings, 0.24-0.67 a minute; about 2 a minute
        // in battlefields).
        var stealth = false;
        if (alive && settings.PlayerListStealthNote && stealthStarts is not null)
        {
            foreach (var id in stealthStarts)
            {
                if (!_lastEnemies.TryGetValue(id, out var characterClass))
                    continue;

                stealth = true;
                ShowNote(characterClass is { } known && localization[$"CharacterClass_{known}"] is { Length: > 0 } name
                    ? string.Format(culture, localization["PlayerList_StealthNote"], name)
                    : localization["PlayerList_StealthNoteNoClass"], now);
            }
        }

        _lastEnemies.Clear();
        foreach (var enemy in _enemies)
            _lastEnemies[enemy.EntityId] = players[enemy.Index].Class;

        // High-ranked enemies new in sight: each marked, the strongest (then the nearest) named. Dead, none is, so one still
        // there after the respawn sounds then. In the Abyss Outland all are marked and none named: as you leave it they're in
        // sight until you arrive on the next map.
        Candidate? strongest = null;
        if (Outland.Match is not null)
        {
            foreach (var enemy in _enemies)
                _alerted.Add(enemy.EntityId);
        }
        else if (alive && settings.PlayerListAlert)
        {
            foreach (var enemy in _enemies)
            {
                if (IsHighRank(enemy.Rank) && _alerted.Add(enemy.EntityId) && (strongest is not { } best || (enemy.Rank, enemy.Meters).CompareTo((best.Rank, best.Meters)) < 0))
                    strongest = enemy;
            }
        }

        var alert = false;
        if (strongest is { } named)
        {
            alert = _lastAlertAt is not { } last || now - last >= AlertQuietMilliseconds;
            // Unless it sounds, a stealth start of the same read keeps the line: the line goes with the sound (the knock, or
            // none while the alert's clip plays).
            if (alert || !stealth)
            {
                var (name, server) = Named(players[named.Index]);
                var text = string.Format(culture, localization["PlayerList_AlertNote"], $"{name}{server} ({RankName(named.Rank, localization)})");
                ShowNote(named.Meters == int.MaxValue ? text : string.Create(CultureInfo.InvariantCulture, $"{text} · {named.Meters} m"), now);
            }
        }

        (string? Sound, int VolumePercent)? sound =
            alert ? (settings.PlayerListAlertSoundName, settings.PlayerListAlertVolumePercent)
            : stealth && now >= _alertSoundUntil ? (settings.PlayerListStealthSoundName, settings.PlayerListStealthVolumePercent)
            : null;
        if (sound is { } play)
        {
            var clip = settings.AlertSounds.Load(play.Sound);
            AlertSoundPlayer.Play(clip, play.VolumePercent);
            if (alert)
                (_lastAlertAt, _alertSoundUntil) = (now, now + clip.Samples.Length * 1_000L / clip.SampleRate);
        }

        return sound;
    }

    private void ShowNote(string text, long now) => (Note, _noteUntil) = (text, now + NoteMilliseconds);

    // The rank set under Alert from or higher: grade 1 the highest, 0 not known (the map's gold ranks go by it too).
    private bool IsHighRank(int rank) => IsHighRank(rank, settings.PlayerListAlertRank);

    internal static bool IsHighRank(int rank, int alertFrom) => rank >= 1 && rank <= alertFrom;

    // By the column picked (rank at first) in its own order, turned round while reversed; ties the nearest first, then by
    // id, so the order holds from read to read.
    private int Compare(Candidate left, Candidate right)
    {
        var order = SortColumn switch
        {
            PlayerListSort.Name => string.Compare(left.Name, right.Name, StringComparison.CurrentCultureIgnoreCase),
            // 1 is the highest; not known (0) after the lowest, 19.
            PlayerListSort.Rank => RankOrder(left.Rank).CompareTo(RankOrder(right.Rank)),
            PlayerListSort.CombatPower => right.CombatPower.CompareTo(left.CombatPower),
            PlayerListSort.Damage => right.Damage.CompareTo(left.Damage),
            PlayerListSort.Kills => right.Kills.CompareTo(left.Kills),
            _ => left.Meters.CompareTo(right.Meters),
        };
        if (_reversed)
            order = -order;
        if (order != 0)
            return order;

        order = left.Meters.CompareTo(right.Meters);
        return order != 0 ? order : left.EntityId.CompareTo(right.EntityId);
    }

    // A rank to sort by, the highest first: 1, then on to 19, a rank not known (0) last (the map goes by it too).
    internal static int RankOrder(int rank) => rank > 0 ? rank : 99;

    // By kills only in the Abyss Outland, as the column is nowhere else: there the settings' goes on. It isn't kept with them either:
    // a version before 165 doesn't know it and would start with new settings.
    private void ShowSort()
    {
        (SortColumn, _reversed) = _killsReversed is { } reversed && Outland.Match is not null ? (PlayerListSort.Kills, reversed) : (settings.PlayerListSort, settings.PlayerListSortReversed);
        SortArrow = Arrow(SortColumn, _reversed);
    }

    // Distance and name go the nearest and A first, the others the highest first.
    private static string Arrow(PlayerListSort column, bool reversed) => (column is PlayerListSort.Distance or PlayerListSort.Name) == reversed ? " ▾" : " ▴";

    private static double WidthWith(PlayerNameDisplayService names) => names.ShowPlayerNames && names.ShowsServerNames(SettingsFlyoutViewModel.PlayerListKey) ? 398 : 360;

    private (string Name, string Server) Named(in SightPlayer player) =>
        NameOf(player, SettingsFlyoutViewModel.PlayerListKey, names, resources, _ordinals, _lastOrdinal);

    // As the meter names players: by name ("Show player names") and apart from it the server, where the frame (its key) shows that; else
    // by class and a number of their own on this map ("Ranger 2"), given as each is first named (ordinals: each player's;
    // lastOrdinal: the last given per class). The map's hover and the leader board name them so too, with numbers of their own.
    internal static (string Name, string Server) NameOf(in SightPlayer player, string frame, PlayerNameDisplayService names, GameResourceService resources,
        Dictionary<int, int> ordinals, Dictionary<CharacterClass, int> lastOrdinal)
    {
        if (names.ShowPlayerNames && player.Nickname.Length > 0)
            return (player.Nickname, names.ServerTag(frame, player.OriginServerId, resources));

        if (!ordinals.TryGetValue(player.EntityId, out var ordinal))
        {
            var characterClass = player.Class ?? CharacterClass.None;
            ordinals[player.EntityId] = ordinal = lastOrdinal[characterClass] = lastOrdinal.GetValueOrDefault(characterClass) + 1;
        }

        return (names.FormatAnonymousName(player.Class, ordinal), string.Empty);
    }

    // The Abyss rank grade the spawn carries (Packet4536PcMetadataParser.ReadRank: 1 the highest, 19 a trainee, 0 not known)
    // by name, our reading of the game's data, not confirmed: 1-4 Supreme Commander to General, 5-9 the 5★ to the 1★
    // Officer, 10-18 Soldier 1 to 9, 19 Trainee.
    internal static string RankName(int rank, LocalizationService localization) => rank switch
    {
        >= 1 and <= 4 => localization[$"PlayerList_Rank_{rank}"],
        >= 5 and <= 9 => string.Format(CultureInfo.CurrentCulture, localization["PlayerList_Rank_Officer"], 10 - rank),
        >= 10 and <= 18 => string.Format(CultureInfo.CurrentCulture, localization["PlayerList_Rank_Soldier"], rank - 9),
        19 => localization["PlayerList_Rank_Trainee"],
        _ => "–",
    };

    // "192k", "1.2M": rounded down, so it never reads more than it is (the spawn's is 10,000-2,000,000); nothing while not
    // known.
    internal static string Power(int combatPower) => combatPower switch
    {
        >= 1_000_000 => string.Create(CultureInfo.InvariantCulture, $"{combatPower / 1_000_000}.{combatPower / 100_000 % 10}M"),
        > 0 => string.Create(CultureInfo.InvariantCulture, $"{combatPower / 1_000}k"),
        _ => string.Empty,
    };

    // A player that may show: where in the lists read, what the columns sort by (the name only while sorting by it),
    // whether they target you (the red frame), and in the Abyss Outland their level and gear and how many they killed.
    private readonly record struct Candidate(int Index, int EntityId, int Meters, int Rank, int CombatPower, long Damage, string? Name, bool TargetsYou, OutlandFighter? Fighter,
        int Kills);
}

// A line of Players in sight: its distance, arrow and class icon as a group frame member's (OwnHeading.Point fills the
// first two), with the player's rank, combat power and share of the damage you took, the bar for it, and the red frame while
// they target you. Lines go by position, so the base's EntityId stays 0.
public sealed partial class PlayerListRow() : GroupFrameMemberRow(0)
{
    // "[SIE]" behind the name of a player of another server, while the frame shows that (PlayerNameDisplayService.ServerTag).
    [ObservableProperty]
    public partial string Server { get; set; } = string.Empty;

    // Behind the name in the Abyss Outland: how many they killed, null for none.
    [ObservableProperty]
    public partial string? KillsText { get; set; }

    // "5★ Officer"; on hover, the grade it stands for (none while not known); in gold for an enemy of the rank the alert is
    // from or higher.
    [ObservableProperty]
    public partial string RankText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool HighRank { get; set; }

    [ObservableProperty]
    public partial string? RankTip { get; set; }

    [ObservableProperty]
    public partial string PowerText { get; set; } = string.Empty;

    // In the Abyss Outland in its place: the gear (OutlandFighter.Gear), and on hover the points and what's in each slot.
    [ObservableProperty]
    public partial int? Gear { get; set; }

    [ObservableProperty]
    public partial string? GearTip { get; set; }

    // "62%" of the damage you took.
    [ObservableProperty]
    public partial string ShareText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial ProgressSegment? Bar { get; set; }

    // An enemy whose last aimed skill went at you: the red frame.
    [ObservableProperty]
    public partial bool TargetsYou { get; set; }
}
