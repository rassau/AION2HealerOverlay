using System.Collections.ObjectModel;
using System.Globalization;
using Avalonia.Media;
using Cloris.Aion2Flow.Capture;
using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.Controls;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.SceneRuntime.Projection;
using Cloris.Aion2Flow.Services;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Cloris.Aion2Flow.ViewModels;

// What the frames "Battle royale" and "Leader board" show of a match in the Abyss Outland (build 160, the user's wishes, 30 Dec
// 2026; BattleRoyaleWindow), read at each step of their window's clock (Outland). The first: how many are left, what comes next
// on each of the map's three levels and how long until then, and your level and gear; in gold from half a minute before the
// poison comes to the level you're on, in red while it's there, with what it takes from you. The second: everyone who killed
// someone, the most kills first, with their class, their level (build 165, the user's wish, 31 Dec 2026) and whether they're out.
// The game tells the phase that runs with its end, and how strong the poison is on each level. The rest is the timetable, the
// same in all seven matches recorded: the lower level opens with phase 2, the middle one with 3, the upper one with 5; the poison
// comes to the lower one with phase 4, to the middle one with 6 and to the upper one a minute later (by the game's warnings:
// nobody has recorded that yet), and gets stronger after 30 s and after 60 s; the elite monsters come 3 minutes into phase 2.
public sealed partial class BattleRoyaleViewModel(WinDivertCaptureService captureService, SettingsFlyoutViewModel settings, GameResourceService resources,
    PlayerNameDisplayService names) : ObservableObject
{
    // How long each phase takes, in seconds.
    private static readonly int[] Phases = [20, 300, 60, 180, 30, 90];
    // In ms: how long before the poison the frame says so, which is also how long each of its first two stages takes; when the
    // elite monsters come in phase 2; how long a hit of the poison, which comes once a second, counts as being in it; how old
    // your position may be to tell the level you're on (at most 29 s in the matches recorded).
    private const long Soon = 30_000, Elites = 180_000, HitCounts = 3_000, PositionCounts = 30_000;
    // With names off, each killer's number, as Players in sight numbers those it lists.
    private readonly Dictionary<(string Name, int ServerId), int> _numbers = [];
    private readonly Dictionary<int, int> _ordinals = [];
    private readonly Dictionary<CharacterClass, int> _lastOrdinal = [];

    // From the match's waiting room on, once the game told when it begins, until you leave the map.
    [ObservableProperty]
    public partial bool IsShown { get; private set; }

    // The phase; in the waiting room when the match begins; near or in the poison of the level you're on that.
    [ObservableProperty]
    public partial string Head { get; private set; } = string.Empty;

    // "37 left"; nothing in the waiting room, and once the match is decided: the game sends no count after the last kill.
    [ObservableProperty]
    public partial string Left { get; private set; } = string.Empty;

    // The poison comes to the level you're on within half a minute; you're in it.
    [ObservableProperty]
    public partial bool IsSoon { get; private set; }

    [ObservableProperty]
    public partial bool IsPoisoned { get; private set; }

    // The upper, the middle and the lower level, as they lie, then the elite monsters.
    public IReadOnlyList<BattleRoyaleLine> Lines { get; } = [new(), new(), new(), new()];

    // Your level and gear in the match (its points as in Players in sight), once you're out your place.
    [ObservableProperty]
    public partial string? You { get; private set; }

    public ObservableCollection<LeaderBoardRow> Killers { get; } = [];

    public void ProcessUiFrame()
    {
        var registry = captureService.Scene.Owner.MetadataRegistry;
        var self = registry.LocalPlayerEntityId;
        Step(captureService.IsDriverActive ? Outland.Match : null, WorldBossTimes.Now, self,
            registry.TryGetPcMetadata(self, out var pc) ? (pc.Nickname, pc.OriginServerId ?? 0) : default,
            PlayerPositions.TryGet(self, out var fix) && captureService.CaptureNow.ToUnixTimeMilliseconds() - fix.AtMilliseconds <= PositionCounts ? fix.Position.Z : null);
    }

    // now: the server's clock. self, you: your entity, and your name and server as the kill feed has them. height: how high you
    // stand (cm), null while it isn't known.
    internal void Step(OutlandMatch? match, long now, int self, (string Name, int ServerId) you, float? height)
    {
        if (match is null)
        {
            (IsShown, Left, IsSoon, IsPoisoned) = (false, string.Empty, false, false);
            Killers.Clear();
            _numbers.Clear();
            _ordinals.Clear();
            _lastOrdinal.Clear();
            return;
        }

        var text = settings.Localization;
        // Before the first count the match's players.
        var left = match.IsOver ? 0 : match.Left > 0 ? match.Left : match.Players;
        Left = left > 0 ? Format("BattleRoyale_Left", left) : string.Empty;

        // No timetable without a phase: the overlay came into the middle of one.
        var isTimed = (match.Phase > 0 || match.Until > 0) && !match.IsOver;
        var isIn = match.Place == 0 && !match.IsOver;
        var yours = isIn && height is { } at ? LevelAt(match.Phase, at) : 0;
        Tell(3, "BattleRoyale_Upper", opens: 5, Begins(match, 6) + 60_000, match.Upper);
        Tell(2, "BattleRoyale_Middle", opens: 3, Begins(match, 6), match.Middle);
        Tell(1, "BattleRoyale_Lower", opens: 2, Begins(match, 4), match.Lower);
        var (elites, come) = (Lines[3], Begins(match, 2) + Elites);
        (elites.IsShown, elites.Name, elites.What, elites.Left) = (isTimed && now < come, text["BattleRoyale_Elites"], text["BattleRoyale_Come"], Time(come - now));

        var mine = yours > 0 ? Lines[3 - yours] : null;
        var isHit = isIn && now - match.HitAt < HitCounts;
        IsPoisoned = isHit || mine is { IsPoisoned: true };
        IsSoon = !IsPoisoned && mine is { IsSoon: true };
        Head = match.IsOver ? text["BattleRoyale_Over"]
            : isHit ? Format("BattleRoyale_Hit", match.Hit.ToString("N0", CultureInfo.CurrentCulture))
            : IsPoisoned ? text["BattleRoyale_PoisonNow"]
            : IsSoon ? Format("BattleRoyale_PoisonSoon", mine!.Left)
            : match.Phase > 0 ? Format("BattleRoyale_Phase", match.Phase)
            : match.Until > 0 ? Format("BattleRoyale_Begins", Time(match.Until - now)) : string.Empty;
        // The next level has always opened by then.
        if ((IsPoisoned || IsSoon) && yours is 1 or 2)
            Head += " · " + text["BattleRoyale_GoUp"];
        IsShown = Head.Length + Left.Length > 0;

        // All start at level 1 without gear, so none seen on you is none, if the overlay saw the match begin.
        int? gear = Outland.TryGetFighter(self, out var fighter) ? fighter.Points : match.Players > 0 ? 0 : null;
        You = match.Place > 0 ? Format("BattleRoyale_Place", match.Place)
            : Outland.OwnLevel == 0 ? null
            : gear is { } points ? Format("BattleRoyale_YouGear", Outland.OwnLevel, points) : Format("BattleRoyale_YouLevel", Outland.OwnLevel);

        // Your own line below those shown, if you aren't among them.
        LeaderBoardRow[] rows = [.. Outland.Killers().Select(Row).Where((row, place) => place < settings.LeaderBoardRows || row.IsYou)];
        if (!Killers.SequenceEqual(rows))
        {
            Killers.Clear();
            foreach (var row in rows)
                Killers.Add(row);
        }

        // Of you the feed has the level as of your last kill, the game tells you each one you gain.
        LeaderBoardRow Row(OutlandKiller one)
        {
            var isYou = (one.Name, one.ServerId) == you;
            return new LeaderBoardRow(NameOf(one), one.Class, isYou ? Math.Max(one.Level, Outland.OwnLevel) : one.Level, one.Kills, one.IsOut, isYou);
        }

        // A level's line. poison: when it comes; stage: how strong it is there, 1 to 3, 0 for none.
        void Tell(int level, string name, int opens, long poison, int stage)
        {
            var (line, isOpen) = (Lines[3 - level], match.Phase >= opens || stage > 0);
            var next = (isOpen ? poison + stage * Soon : Begins(match, opens)) - now;
            (line.IsShown, line.IsYours, line.IsShut) = (isTimed, yours == level, !isOpen);
            (line.IsSoon, line.IsPoisoned) = (isOpen && stage == 0 && next <= Soon, stage > 0);
            line.Name = yours == level ? Format("BattleRoyale_YouAreHere", text[name]) : text[name];
            line.What = stage switch { 0 => text[isOpen ? "BattleRoyale_PoisonIn" : "BattleRoyale_Opens"], 3 => text["BattleRoyale_Poison"], _ => Format("BattleRoyale_Stronger", stage) };
            line.Left = stage == 3 ? "3/3" : Time(next);
        }
    }

    // The level of the map you're on by your height in cm, 1 the lower to 3 the upper: they lie at 66,000 to 73,000, at 96,500 to
    // 98,000 and at 112,000, the platform you start on (0) at 148,700. Never one that's still closed: you glide down past those.
    private static int LevelAt(int phase, float height) =>
        height >= 130_000 ? 0 : Math.Min(height < 85_000 ? 1 : height < 105_000 ? 2 : 3, phase switch { >= 5 => 3, >= 3 => 2, 2 => 1, _ => 0 });

    // When a phase begins, or began, by the one that runs; in the waiting room (0) by when the match begins.
    private static long Begins(OutlandMatch match, int phase) => match.Phase >= phase
        ? match.From - 1_000L * Phases[(phase - 1)..(match.Phase - 1)].Sum()
        : match.Until + 1_000L * Phases[match.Phase..(phase - 1)].Sum();

    private static string Time(long milliseconds) => FightGraph.Time((int)Math.Ceiling(Math.Max(0, milliseconds) / 1_000d));

    private string Format(string key, params object[] values) => string.Format(CultureInfo.CurrentCulture, settings.Localization[key], values);

    // As Players in sight names them.
    private string NameOf(OutlandKiller one)
    {
        if (!_numbers.TryGetValue((one.Name, one.ServerId), out var number))
            _numbers[(one.Name, one.ServerId)] = number = _numbers.Count + 1;
        var (name, server) = PlayerListViewModel.NameOf(new SightPlayer(number, true, one.Name, one.Class, one.ServerId), SettingsFlyoutViewModel.LeaderBoardKey, names, resources,
            _ordinals, _lastOrdinal);
        return name + server;
    }
}

// A line of the frame "Battle royale": a level of the map, or the elite monsters, what comes next there and how long until then.
public sealed partial class BattleRoyaleLine : ObservableObject
{
    [ObservableProperty]
    public partial bool IsShown { get; internal set; }

    [ObservableProperty]
    public partial string Name { get; internal set; } = string.Empty;

    [ObservableProperty]
    public partial string What { get; internal set; } = string.Empty;

    [ObservableProperty]
    public partial string Left { get; internal set; } = string.Empty;

    // You're on it.
    [ObservableProperty]
    public partial bool IsYours { get; internal set; }

    [ObservableProperty]
    public partial bool IsShut { get; internal set; }

    // The poison comes within half a minute; it's there.
    [ObservableProperty]
    public partial bool IsSoon { get; internal set; }

    [ObservableProperty]
    public partial bool IsPoisoned { get; internal set; }
}

// A line of the leader board: a player who killed someone. Level: 0 while it isn't known. IsOut: they're no longer in the match.
public sealed record LeaderBoardRow(string Name, CharacterClass? Class, int Level, int Kills, bool IsOut, bool IsYou)
{
    public string LevelText => Level > 0 ? Level.ToString(CultureInfo.InvariantCulture) : "–";

    public IImage? ClassIcon => DisplayIconCache.ResolveClassIcon(Class);
}
