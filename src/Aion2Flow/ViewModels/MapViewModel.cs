using System.Numerics;
using Cloris.Aion2Flow.Capture;
using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.SceneRuntime.Combat;
using Cloris.Aion2Flow.SceneRuntime.Model;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Cloris.Aion2Flow.ViewModels;

internal enum MapMarkKind
{
    // While calibrating: a monster or boss in sight.
    Monster,
    // A creature whose loot feeds a pet the pet farming frame lists.
    PetCreature,
    Cube,
}

// A mark on the map, in metres east and south of you; a cube's Level is +1 more than 3 m above you, -1 more than 3 m
// below, else 0 (the arrows' rule, OwnHeading.SameLevelMeters), and it's Faded while out of your range (it may be taken
// unseen then, see HiddenCubes).
internal readonly record struct MapMark(MapMarkKind Kind, float East, float South, int Level = 0, bool Faded = false);

// The map frame laid over the game's minimap (MapWindow, drawn by MapView): from where you are (OwnHeading: as it is up to
// 2 s old, a guess up to 10 s, then none), the living creatures in sight whose loot feeds a pet the pet farming frame lists
// (not at max), the Hidden Cubes and, while calibrating, every living monster in sight that the minimap shows a dot for
// (not level 1), to line the frame up with the minimap's own dots. The capture keeps all of them (PetProgress, NpcSight,
// HiddenCubes), whatever frames are open.
public sealed partial class MapViewModel(WinDivertCaptureService captureService, SettingsFlyoutViewModel settings) : ObservableObject
{
    private readonly OwnHeading _heading = new();
    private readonly HashSet<int> _codes = [];
    private readonly List<NpcSight.Npc> _npcs = [];
    private readonly List<HiddenCubes.Cube> _cubes = [];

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
        UpdateMarks(me, guessed, now);
    }

    internal void UpdateMarks(Vector3? me, bool guessed, long now)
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
                    Add(MapMarkKind.Cube, cube.Position, rise > OwnHeading.SameLevelMeters ? 1 : rise < -OwnHeading.SameLevelMeters ? -1 : 0, cube.OutOfRangeSince is not null);
            }
        }

        // From cm: x points east, y south (PlayerPositions).
        void Add(MapMarkKind kind, Vector3 at, int level = 0, bool faded = false) =>
            Marks.Add(new MapMark(kind, (at.X - mine.X) / 100, (at.Y - mine.Y) / 100, level, faded));
    }

    // Monsters and bosses by the game data's kind; friendly NPCs, summons and objects get no ring.
    private static bool IsMonster(int code) =>
        CombatResourceRegistry.TryResolveNpcCatalogEntry(code, out var entry) && CombatResourceRegistry.ResolveNpcKind(entry.Kind) is NpcKind.Monster or NpcKind.Boss;
}
