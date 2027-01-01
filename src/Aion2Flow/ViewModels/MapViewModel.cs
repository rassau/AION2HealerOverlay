using System.Numerics;
using Cloris.Aion2Flow.Capture;
using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.SceneRuntime.Combat;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.SceneRuntime.Projection;
using Cloris.Aion2Flow.SceneRuntime.Stores;
using Cloris.Aion2Flow.Services;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Cloris.Aion2Flow.ViewModels;

internal enum MapMarkKind
{
    // While calibrating: a monster or boss in sight.
    Monster,
    // A creature whose loot feeds a pet the pet farming frame lists.
    PetCreature,
    Cube,
    // A Large Hidden Cube (HiddenCubes.IsLarge): the same diamond, a bit larger.
    LargeCube,
    // A player in sight of your side (your party and force too) as their class icon in green; an enemy one in red.
    AllyPlayer,
    EnemyPlayer,
    // The floor's squares at Ludra's Trial (MapViewModel.Squares): the 35 others, and the one that saves you.
    Square,
    SafeSquare,
}

// The ring round a player's icon (the user's wish, 3 Dec 2026): green for one of your legion (with Legion rings shown), blue
// for your party or force (blue wins; not for one who left them: GroupLeaves), none for the others; red instead of blue
// for a member of your party below the Low HP ring's share of their HP (the user's wish, 16 Dec 2026; MapView pulses it).
internal enum MapRing
{
    None,
    Legion,
    Group,
    LowHp,
}

// Where a player's rank goes on the map (Settings → Map → Rank placement): under the icon (at first), over it, left or
// right of it, or on it.
public enum MapRankPlacement
{
    Below,
    Above,
    Left,
    Right,
    OnTop,
}

// A mark on the map, in metres east and south of you; a cube's or a player's Level is +1 more than 3 m above you, -1 more
// than 3 m below, else 0 (the arrows' rule, OwnHeading.SameLevelMeters), a cube's Faded while out of your range (it may be
// taken unseen then, see HiddenCubes), and a player's Class their icon (null: not known); with Ranks on player icons, a
// player's Rank in short (RankLabel; null: none), in the Abyss Outland the level and the gear's points as in Players in sight
// (LevelText), and HighRank for an enemy of the rank Alert from is set to or higher, whose rank goes gold as in Players in
// sight; a player's Ring round their icon, and their EntityId for the name shown while the cursor is on their icon (0 for the
// other marks).
internal readonly record struct MapMark(MapMarkKind Kind, float East, float South, int Level = 0, bool Faded = false, CharacterClass? Class = null,
    string? Rank = null, bool HighRank = false, MapRing Ring = MapRing.None, int EntityId = 0);

// The map frame laid over the game's minimap (MapWindow, drawn by MapView): from where you are (OwnHeading: as it is up to
// 2 s old, run on while you move with Use momentum on, a guess up to 10 s, then none), the living creatures in sight whose
// loot feeds a pet the pet farming frame lists (not at max), the Hidden Cubes, the players in sight as Players in sight
// has them (enemies, allies and your party and force each if set, with their ranks if set, your legion's in a green ring
// if set and your party's and force's in a blue one, not one who left them, who shows as anyone else (GroupLeaves); a party
// member low on HP in a red one, by the group frame's HP; never anyone in stealth: PlayerPositions.CopyInSight never has
// them; as many as Players shown, the more important drawn over the others: Order), the floor's squares at Ludra's Trial
// if set (Squares), over all of them, and, while calibrating, every living monster in sight that the minimap shows a dot for
// (not level 1), to line the frame up with the minimap's own dots. The capture keeps all of them (PetProgress, NpcSight,
// HiddenCubes, PlayerPositions, GroupLeaves), whatever frames are open; the players' speeds only while this or Players in
// sight is (PlayerPositions.ShowsSight) and Smooth player movement is on. A drawn player's name, for the cursor on their
// icon, as Players in sight names them (NameOf; names and resources, none in tests that need no names).
public sealed partial class MapViewModel(WinDivertCaptureService captureService, SettingsFlyoutViewModel settings, PlayerNameDisplayService? names = null,
    GameResourceService? resources = null) : ObservableObject
{
    // The ranks in short of grades 5-18 (RankLabel), the same in every language.
    private static readonly string[] ShortRanks = ["5★", "4★", "3★", "2★", "1★", "1", "2", "3", "4", "5", "6", "7", "8", "9"];
    // Ludra's Trial (the user's wish, 23 Dec 2026): Eternal Ludra casts it at about 50 % and again at about 24 % of his HP; the
    // floor splits into 6 x 6 squares, 36 NPCs that spawn at once and leave sight 19 s later with a hit that kills everyone not
    // on the safe one (which protects only once a wave has hit it: NpcSight.SquareUnderYou). That one has a code of its own
    // and a random place. So at all 23 of three raid evenings (24 Nov to 6 Dec 2026) and at 89 more in Season 2, normal and
    // hard (22 to 27 Dec 2026); neither code comes anywhere else in 78 recordings. Its own frame shows them too
    // (LudraTrialViewModel).
    internal static readonly HashSet<int> Squares = [NpcSight.Square], SafeSquare = [NpcSight.SafeSquare];
    private readonly OwnHeading _heading = new();
    private readonly HashSet<int> _codes = [];
    private readonly List<NpcSight.Npc> _npcs = [];
    private readonly List<HiddenCubes.Cube> _cubes = [];
    private readonly List<PlayerPositions.Seen> _seen = [];
    private readonly List<int> _ids = [];
    private readonly List<SightPlayer> _players = [];
    // Your party as the group frame has it, read with the players while the map shows your party, Lowest HP on top or the
    // Low HP ring is on and one of your group is among them, and their HP shares by entity (PartyHp) of that while HP is
    // recorded; none otherwise.
    private readonly List<GroupFrameMember> _partyMembers = [];
    private readonly List<GroupFrameAura> _partyAuras = [];
    private readonly Dictionary<int, double> _partyHp = [];
    // The players drawn, the most important first (Order), and whether that's of the players read last.
    private readonly List<Drawn> _drawn = [];
    private bool _ordered;
    private long? _playersReadAt;
    // The players the marks were made from (NameOf), and with names hidden each one's number as first named on this map and
    // the last number given per class, as Players in sight keeps them; new with your entity (another map).
    private IReadOnlyList<SightPlayer>? _read;
    private readonly Dictionary<int, int> _ordinals = [];
    private readonly Dictionary<CharacterClass, int> _lastOrdinal = [];
    private int _self;

    // As of the last frame, in the order they're drawn: the monsters under the pets' creatures (those are monsters too),
    // then the players (Order), the squares of Ludra's Trial over everything, the safe one last.
    internal List<MapMark> Marks { get; } = [];

    // Your position is 2-10 s old: all of it a guess (faded).
    internal bool IsFaded { get; private set; }

    // None at all: no marks (with the overlay's focus or while calibrating a line says why).
    internal bool HasPosition { get; private set; }

    // The red rings' opacity as of the last frame (MapView; the user's wish, 16 Dec 2026): while one shows it breathes
    // between 0.3 and 1 once a second, stepped at the map's frames (PulseAt), so the map is drawn anew at each of them then
    // and no more often (Map frame rate); 1 without one, so nothing is drawn anew for it.
    internal double Pulse { get; private set; } = 1;

    // Calibrate (the crosshair in the title line): every monster with a minimap dot as well, where you stand and the map's
    // edge, and the zoom and the stretch; not kept.
    [ObservableProperty]
    public partial bool IsCalibrating { get; set; }

    // On a dungeon's map (WorkflowTriggerTracker.IsDungeon) as of the last frame, for the zoom the map frame keeps for them
    // (MapWindow; the user's report, 20 Dec 2026); from the map you're on as the frame opens.
    // ponytail: an overlay started inside a dungeon may go by the other zoom until the game names the map, at the next
    // map change at the latest (WorkflowTriggerTracker saw the Abyss unnamed for minutes).
    internal bool InDungeon { get; private set; } = WorkflowTriggerTracker.IsDungeon(captureService.Scene.Owner.Boundary.CurrentMapId);

    public SettingsFlyoutViewModel Settings => settings;

    // Any players to draw: the players in sight are read only then.
    internal bool ReadsPlayers => settings.MapShowEnemies || settings.MapShowAllies || settings.MapShowGroup;

    public void ProcessUiFrame()
    {
        OnMap(captureService.Scene.Owner.Boundary.CurrentMapId);
        if (!captureService.IsDriverActive)
        {
            UpdateMarks(null, false, 0);
            return;
        }

        // The capture clock's, which stamps the positions and the pets' points.
        ProcessUiFrame(captureService.CaptureNow.ToUnixTimeMilliseconds(), captureService.Scene.Owner.MetadataRegistry.LocalPlayerEntityId);
    }

    // now: the capture clock's; self: your entity.
    // ponytail: the players are read once in each of the map's frames on the capture clock (1000 / Map frame rate ms: 100
    // at 10 a second, at first; 16 at 60), kept in between (critic gap 3): a zerg's 400+ are copied, read from the scene
    // and ordered (Order) each time, and they move about every 100 ms. Your position runs on in the same frames
    // (OwnHeading.RunOn), so the marks change, and the map is drawn anew (MapView.Show), that often at most, not at every
    // frame of the screen.
    internal void ProcessUiFrame(long now, int self)
    {
        var frame = Frame(now);
        var (me, guessed) = _heading.Locate(self, frame, settings.SmoothPositionUpdates);
        var readAnew = true;
        if (!ReadsPlayers)
        {
            _seen.Clear();
            _players.Clear();
            _playersReadAt = null;
        }
        else if (_playersReadAt != frame)
        {
            _playersReadAt = frame;
            PlayerPositions.CopyInSight(now, _seen);
            GroupLeaves.Mark(_seen);
            _ids.Clear();
            foreach (var seen in _seen)
                _ids.Add(seen.EntityId);
            captureService.Scene.CopySightPlayersTo(_ids, 0, _players, out _);
            // Your party's HP as the group frame has it (its HP rules, its 2 s hold on status HP), only while it's needed: with
            // a member of your party or force among the players just read (none solo). The group frame is read then even while
            // no HP is recorded, so it keeps up with map starts; its HP shares are taken only while HP is recorded (RecordsHp:
            // with Boss battles only not between pulls, where the group frame keeps the last pull's, so no ring is red and the
            // order is as without HP). Looked up only for players already drawn, so it adds no one (none in stealth).
            // ponytail: the group frame's read copies their auras too, for nothing here; an HP-only read in SceneSinkFactory
            // if the map at 60 a second ever shows it.
            _partyHp.Clear();
            if (settings.MapShowGroup && (settings.MapOrdersPartyByHp || settings.MapLowHpPercent > 0) &&
                _players.Exists(static player => player.Known && player.InYourGroup))
            {
                captureService.Scene.CopyGroupFrameTo(_partyMembers, _partyAuras);
                if (captureService.Scene.RecordsHp)
                    PartyHp(_partyMembers, _partyHp);
            }
        }
        else
        {
            readAnew = false;
        }

        UpdateMarks(me, guessed, now, _seen, _players, self, readAnew, _partyHp);
    }

    // The map you're on (InDungeon); 0, not known yet or between maps, keeps the last.
    internal void OnMap(uint mapId)
    {
        if (mapId != 0)
            InDungeon = WorkflowTriggerTracker.IsDungeon(mapId);
    }

    // The start of the map frame `now` is in, on the capture clock: whole multiples of 1000 / Map frame rate ms.
    private long Frame(long now) => now - now % (1_000 / settings.MapFramesPerSecond);

    // seen and players: the same players in the same order (CopyInSight's, and the scene's for their ids), or none; self:
    // your entity (0: not known); readAnew: whether they're new since the last call (who's drawn, and in which order, is
    // worked out only then: Order); partyHp: your party's HP shares by entity as read with them (PartyHp; none: not read).
    internal void UpdateMarks(Vector3? me, bool guessed, long now, IReadOnlyList<PlayerPositions.Seen>? seen = null, IReadOnlyList<SightPlayer>? players = null,
        int self = 0, bool readAnew = true, IReadOnlyDictionary<int, double>? partyHp = null)
    {
        Marks.Clear();
        Pulse = 1;
        if (readAnew)
            _ordered = false;
        _read = players;
        if (self != _self)
        {
            _self = self;
            _ordinals.Clear();
            _lastOrdinal.Clear();
        }

        (HasPosition, IsFaded) = (me is not null, me is not null && guessed);
        if (me is not { } mine)
            return;

        if (IsCalibrating)
        {
            NpcSight.CopyAlive(null, _npcs);
            foreach (var npc in _npcs)
            {
                // Not level 1: the minimap has no dot for the Shadow Spiders (2400031), which their 0x4136 says are level 1
                // (every other monster of 63 recordings 13 or more; 0 is unknown and keeps its ring).
                if (IsMonster(npc.Code) && npc.Level != 1)
                    Add(MapMarkKind.Monster, npc.Position);
            }
        }

        if (settings.MapShowPets)
        {
            PetProgress.CopyListed(now, null, _codes, settings.PetFarmingTrackedPets);
            AddAlive(MapMarkKind.PetCreature, _codes);
        }

        if (settings.MapShowCubes)
        {
            HiddenCubes.CopyTo(_cubes);
            foreach (var cube in _cubes)
            {
                // None past 250 m, as in the Hidden Cubes frame: zoomed far out the map would reach cubes it drops.
                var (meters, _, rise) = PlayerPositions.Between(mine, cube.Position);
                if (meters <= HiddenCubesViewModel.CubeDropMeters)
                    Add(HiddenCubes.IsLarge(cube.Code) ? MapMarkKind.LargeCube : MapMarkKind.Cube, cube.Position, Level(rise), cube.OutOfRangeSince is not null);
            }
        }

        if (seen is not null && players is not null)
        {
            if (!_ordered)
            {
                Order(mine, seen, players, self, partyHp);
                _ordered = true;
            }

            // The least important first, so the more important are drawn over them.
            var (low, outland) = (false, Outland.Match is not null);
            for (var at = _drawn.Count - 1; at >= 0; at--)
            {
                var i = _drawn[at].Index;
                var player = players[i];
                var (_, _, rise) = PlayerPositions.Between(mine, seen[i].Position);
                var rank = !settings.MapShowRanks ? null
                    : !outland ? RankLabel(player.Rank, settings.Localization)
                    : Outland.TryGetFighter(player.EntityId, out var fighter) ? PlayerListViewModel.LevelText(fighter) : null;
                var ring = player.InYourGroup && !seen[i].LeftGroup ? GroupRing(player.EntityId) : player.InYourLegion && settings.MapShowLegion ? MapRing.Legion : MapRing.None;
                low |= ring == MapRing.LowHp;
                Add(player.IsEnemy ? MapMarkKind.EnemyPlayer : MapMarkKind.AllyPlayer, seen[i].Position, Level(rise), characterClass: player.Class, rank: rank,
                    highRank: rank is not null && !outland && player.IsEnemy && PlayerListViewModel.IsHighRank(player.Rank, settings.PlayerListAlertRank), ring: ring,
                    entityId: player.EntityId);
            }

            if (low)
                Pulse = PulseAt(Frame(now));
        }

        // Over the players: their icons cover the whole floor once your force stands on it.
        if (settings.MapShowSafeSquare)
        {
            AddAlive(MapMarkKind.Square, Squares);
            AddAlive(MapMarkKind.SafeSquare, SafeSquare);
        }

        void AddAlive(MapMarkKind kind, HashSet<int> codes)
        {
            NpcSight.CopyAlive(codes, _npcs);
            foreach (var npc in _npcs)
                Add(kind, npc.Position);
        }

        // From cm: x points east, y south (PlayerPositions).
        void Add(MapMarkKind kind, Vector3 at, int level = 0, bool faded = false, CharacterClass? characterClass = null, string? rank = null, bool highRank = false,
            MapRing ring = MapRing.None, int entityId = 0) =>
            Marks.Add(new MapMark(kind, (at.X - mine.X) / 100, (at.Y - mine.Y) / 100, level, faded, characterClass, rank, highRank, ring, entityId));

        static int Level(double rise) => rise > OwnHeading.SameLevelMeters ? 1 : rise < -OwnHeading.SameLevelMeters ? -1 : 0;

        // Your party's and force's blue ring, red for a party member below the Low HP ring's share of their HP (0: none);
        // never for your force's other members (not in the group frame's party) nor one whose HP isn't known (full).
        MapRing GroupRing(int entityId) =>
            partyHp is not null && partyHp.TryGetValue(entityId, out var share) && share < settings.MapLowHpPercent / 100d ? MapRing.LowHp : MapRing.Group;
    }

    // The red rings' opacity at a map frame's start (Pulse): 1 at each whole second of the capture clock, 0.3 half a second
    // on, a cosine between.
    internal static double PulseAt(long frame) => 0.65 + 0.35 * Math.Cos(2 * Math.PI * (frame % 1_000) / 1_000);

    // Your party's HP shares as the group frame shows them (the HP over the larger of it and the max HP), by entity, you left
    // out (you have no mark); a member whose HP hasn't come on this map yet counts as full (the group frame's grey HP from
    // another map isn't used), a dead one as 0.
    internal static void PartyHp(List<GroupFrameMember> members, Dictionary<int, double> into)
    {
        into.Clear();
        foreach (var member in members)
        {
            if (!member.IsLocalPlayer)
                into[member.EntityId] = member.CurrentHp is long hp ? hp / (double)Math.Max(1, Math.Max(hp, member.MaxHp ?? hp)) : 1;
        }
    }

    // Who of the players read the map draws, the most important first (the user's wishes, 3 Dec 2026): (1) enemies whose
    // last aimed skill went at you (Players in sight's red frame), (2) your party and force, (3) your legion's allies, (4)
    // everyone else, enemies and allies alike (your legion's enemies too); within each the higher rank (RankOrder; in the Abyss
    // Outland the level), then the nearer (whole metres), then the lower id, so it holds from read to read. With Lowest HP on
    // top (the user's wish, 16 Dec 2026) (2) starts with your party by their HP share (partyHp), the lowest first, a member
    // whose HP isn't known as full, ties as above, then your force's other members as before. Of (4) only as many as Players
    // shown stay; (1)-(3) always do and don't count. Each kind as set (your party and force are never enemies: IsOnYourSide);
    // never one the scene doesn't know (you among them).
    private void Order(Vector3 mine, IReadOnlyList<PlayerPositions.Seen> seen, IReadOnlyList<SightPlayer> players, int self, IReadOnlyDictionary<int, double>? partyHp)
    {
        _drawn.Clear();
        var byHp = settings.MapOrdersPartyByHp;
        var outland = Outland.Match is not null;
        var always = 0;
        for (var i = 0; i < players.Count; i++)
        {
            var player = players[i];
            // One who left your party or force shows as anyone else here, at once and on later maps until they join again
            // (GroupLeaves); the scene keeps them only for the meter on the map they left.
            // ponytail: on that map their side still goes by the scene's relation (IsOnYourSide): an ex-member who turns on
            // you there is drawn as an ally.
            var inGroup = player.InYourGroup && !seen[i].LeftGroup;
            if (!player.Known || !(player.IsEnemy ? settings.MapShowEnemies : inGroup ? settings.MapShowGroup : settings.MapShowAllies))
                continue;

            var level = player.IsEnemy ? (self > 0 && seen[i].AimedAt == self ? 1 : 4)
                : inGroup ? 2
                : player.InYourLegion ? 3
                : 4;
            always += level < 4 ? 1 : 0;
            // A party member's HP share, 2 for your force's other members (below the party); 0 for all without Lowest HP on top.
            var hp = inGroup && byHp ? partyHp?.GetValueOrDefault(player.EntityId, 2) ?? 2 : 0;
            var rank = !outland ? player.Rank : Outland.TryGetFighter(player.EntityId, out var fighter) ? fighter.Rank : 0;
            _drawn.Add(new Drawn(i, level, hp, PlayerListViewModel.RankOrder(rank), (int)Math.Round(PlayerPositions.Between(mine, seen[i].Position).Meters),
                player.EntityId));
        }

        _drawn.Sort();
        var kept = always + settings.MapMaxPlayers;
        if (_drawn.Count > kept)
            _drawn.RemoveRange(kept, _drawn.Count - kept);
    }

    // The name shown while the cursor is on a drawn player's icon (the user's wish, 7 Dec 2026), as Players in sight names them
    // (PlayerListViewModel.NameOf), with the server by the map's own setting; null for one not in the last read (gone from sight, in stealth) or without
    // the naming services.
    // ponytail: with names hidden the map numbers the players in its own order ("Ranger 1"), as the PvP recap does, so the
    // numbers can differ from Players in sight's; share theirs if that ever matters.
    internal string? NameOf(int entityId)
    {
        if (names is null || resources is null || _read is null)
            return null;

        foreach (var player in _read)
        {
            if (player.EntityId == entityId)
            {
                var (name, server) = PlayerListViewModel.NameOf(player, SettingsFlyoutViewModel.MapKey, names, resources, _ordinals, _lastOrdinal);
                return name + server;
            }
        }

        return null;
    }

    // A player's rank in short on the map, from the grade their spawn carries (as PlayerListViewModel.RankName reads it, not
    // confirmed): an officer's stars ("3★" for 7), a soldier's number ("6" for 15), the four highest a short form of their
    // name in the language ("SC", "C", "M", "G"); none for a trainee (19) or a grade not known (0).
    internal static string? RankLabel(int rank, LocalizationService localization) => rank switch
    {
        >= 1 and <= 4 => localization[$"Map_Rank_{rank}"],
        >= 5 and <= 18 => ShortRanks[rank - 5],
        _ => null,
    };

    // Monsters and bosses by the game data's kind; friendly NPCs, summons and objects get no ring.
    private static bool IsMonster(int code) =>
        CombatResourceRegistry.TryResolveNpcCatalogEntry(code, out var entry) && CombatResourceRegistry.ResolveNpcKind(entry.Kind) is NpcKind.Monster or NpcKind.Boss;

    // A player the map draws (Order): where in the lists read, and what orders them.
    private readonly record struct Drawn(int Index, int Level, double Hp, int Rank, int Meters, int EntityId) : IComparable<Drawn>
    {
        public int CompareTo(Drawn other) => (Level, Hp, Rank, Meters, EntityId).CompareTo((other.Level, other.Hp, other.Rank, other.Meters, other.EntityId));
    }
}
