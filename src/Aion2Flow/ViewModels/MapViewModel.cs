using System.Numerics;
using Cloris.Aion2Flow.Capture;
using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.SceneRuntime.Combat;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.SceneRuntime.Projection;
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
    // A player in sight of your side, not of your party or force, as their class icon in green; an enemy one in red.
    AllyPlayer,
    EnemyPlayer,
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
// player's Rank in short (RankLabel; null: none) and HighRank for an enemy of the rank Alert from is set to or higher,
// whose rank goes gold as in Players in sight.
internal readonly record struct MapMark(MapMarkKind Kind, float East, float South, int Level = 0, bool Faded = false, CharacterClass? Class = null,
    string? Rank = null, bool HighRank = false);

// The map frame laid over the game's minimap (MapWindow, drawn by MapView): from where you are (OwnHeading: as it is up to
// 2 s old, a guess up to 10 s, then none), the living creatures in sight whose loot feeds a pet the pet farming frame lists
// (not at max), the Hidden Cubes, the players in sight as Players in sight has them (enemies, and allies if set, with their
// ranks if set; never your party or force, which the minimap marks, nor anyone in stealth: PlayerPositions.CopyInSight
// never has them) and, while calibrating, every living monster in sight that the minimap shows a dot for (not level 1), to
// line the frame up with the minimap's own dots. The capture keeps all of them (PetProgress, NpcSight, HiddenCubes,
// PlayerPositions), whatever frames are open.
public sealed partial class MapViewModel(WinDivertCaptureService captureService, SettingsFlyoutViewModel settings) : ObservableObject
{
    // ponytail: the players are read every 100 ms at most, kept in between (critic gap 3): a zerg's 400+ are copied and
    // read from the scene each time, and they move about every 100 ms; the marks follow your own position every frame.
    private const long ReadPlayersEveryMilliseconds = 100;
    // The ranks in short of grades 5-18 (RankLabel), the same in every language.
    private static readonly string[] ShortRanks = ["5★", "4★", "3★", "2★", "1★", "1", "2", "3", "4", "5", "6", "7", "8", "9"];
    private readonly OwnHeading _heading = new();
    private readonly HashSet<int> _codes = [];
    private readonly List<NpcSight.Npc> _npcs = [];
    private readonly List<HiddenCubes.Cube> _cubes = [];
    private readonly List<PlayerPositions.Seen> _seen = [];
    private readonly List<int> _ids = [];
    private readonly List<SightPlayer> _players = [];
    private long? _playersReadAt;

    // As of the last frame, in the order they're drawn: the monsters under the pets' creatures (those are monsters too).
    internal List<MapMark> Marks { get; } = [];

    // Your position is 2-10 s old: all of it a guess (faded).
    internal bool IsFaded { get; private set; }

    // None at all: no marks (with the overlay's focus or while calibrating a line says why).
    internal bool HasPosition { get; private set; }

    // Calibrate (the crosshair in the title line): every monster with a minimap dot as well, where you stand and the map's
    // edge, and the zoom and the stretch; not kept.
    [ObservableProperty]
    public partial bool IsCalibrating { get; set; }

    public SettingsFlyoutViewModel Settings => settings;

    public void ProcessUiFrame()
    {
        if (!captureService.IsDriverActive)
        {
            UpdateMarks(null, false, 0);
            return;
        }

        // The capture clock's, which stamps the positions and the pets' points.
        var now = captureService.CaptureNow.ToUnixTimeMilliseconds();
        var (me, guessed) = _heading.Locate(captureService.Scene.Owner.MetadataRegistry.LocalPlayerEntityId, now);
        if (!settings.MapShowEnemies && !settings.MapShowAllies)
        {
            _seen.Clear();
            _players.Clear();
            _playersReadAt = null;
        }
        else if (_playersReadAt is not { } last || now - last is < 0 or >= ReadPlayersEveryMilliseconds)
        {
            _playersReadAt = now;
            PlayerPositions.CopyInSight(now, _seen);
            _ids.Clear();
            foreach (var seen in _seen)
                _ids.Add(seen.EntityId);
            captureService.Scene.CopySightPlayersTo(_ids, 0, _players, out _);
        }

        UpdateMarks(me, guessed, now, _seen, _players);
    }

    // seen and players: the same players in the same order (CopyInSight's, and the scene's for their ids), or none.
    internal void UpdateMarks(Vector3? me, bool guessed, long now, IReadOnlyList<PlayerPositions.Seen>? seen = null, IReadOnlyList<SightPlayer>? players = null)
    {
        Marks.Clear();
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
            NpcSight.CopyAlive(_codes, _npcs);
            foreach (var npc in _npcs)
                Add(MapMarkKind.PetCreature, npc.Position);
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
            // Allies first, so enemies are drawn over them; each as set. Never your party or force (the minimap marks them)
            // nor one the scene doesn't know (you among them).
            foreach (var enemies in (bool[])[false, true])
            {
                if (!(enemies ? settings.MapShowEnemies : settings.MapShowAllies))
                    continue;

                for (var i = 0; i < players.Count; i++)
                {
                    var player = players[i];
                    if (!player.Known || player.InYourGroup || player.IsEnemy != enemies)
                        continue;

                    var (_, _, rise) = PlayerPositions.Between(mine, seen[i].Position);
                    var rank = settings.MapShowRanks ? RankLabel(player.Rank, settings.Localization) : null;
                    Add(enemies ? MapMarkKind.EnemyPlayer : MapMarkKind.AllyPlayer, seen[i].Position, Level(rise), characterClass: player.Class, rank: rank,
                        highRank: rank is not null && enemies && PlayerListViewModel.IsHighRank(player.Rank, settings.PlayerListAlertRank));
                }
            }
        }

        // From cm: x points east, y south (PlayerPositions).
        void Add(MapMarkKind kind, Vector3 at, int level = 0, bool faded = false, CharacterClass? characterClass = null, string? rank = null, bool highRank = false) =>
            Marks.Add(new MapMark(kind, (at.X - mine.X) / 100, (at.Y - mine.Y) / 100, level, faded, characterClass, rank, highRank));

        static int Level(double rise) => rise > OwnHeading.SameLevelMeters ? 1 : rise < -OwnHeading.SameLevelMeters ? -1 : 0;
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
}
