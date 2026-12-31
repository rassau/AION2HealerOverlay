using Cloris.Aion2Flow.SceneRuntime.Combat;
using Cloris.Aion2Flow.SceneRuntime.Projection;
using Cloris.Aion2Flow.SceneRuntime.Runtime;
using Cloris.Aion2Flow.Services.Settings;

namespace Cloris.Aion2Flow.ViewModels;

// The live frames as the workflows' triggers (Settings → Workflows), whatever the meter shows meanwhile: a boss fight
// starting while none was on, the last one that was on ending, arriving on a dungeon's map from another map, and entering
// or leaving a PvP area or the battle royale map.
internal sealed class WorkflowTriggerTracker
{
    private uint _mapId;
    private bool _fightOn;
    private bool _inPvpArea;

    // Whether the boss fight that started last was in a PvP area (judged at its start; its end goes by that).
    public bool FightInPvpArea { get; private set; }

    // Which maps are dungeons. The game data has no map type, but the ids come in ranges: 600000-699999 are the dungeons
    // (Krao Cave to Vakron Sky Island with their hard modes, Abyssal Forge: Ludra, the 61xxxx temples and dens),
    // 910000-919999 the tiered instances ("Nightmare Altar (Easy)" to "(Hell)"), and between the Shugo Festival's maps
    // the Abyss Corridor (503001-503010, 504001-504014), a solo dungeon (the user, 10 Dec 2026). Towns and fields
    // (1000-1111), the Legion airships (901-905), the Shugo Festival's maps (500001-502001, 510001-510040), arenas and
    // battlefields are not.
    public static bool IsDungeon(uint mapId) =>
        mapId is >= 600_000 and <= 699_999 or >= 910_000 and <= 919_999 or >= 503_001 and <= 503_010 or >= 504_001 and <= 504_014;

    // Which maps are PvP areas (the user's wish for build 123), by the game data's map names, as the low ids mix tutorial,
    // test and story maps: the Abyss (20, 22 and 23 Chaotic Lower, Middle and Outer Reshanta, again as 130, 132 and 133;
    // 21 and 131 are unused), the arenas (60 Fire Temple Arena, 61 Impetusium Arena), the battlefields (62 Odyle Shard
    // Cradle) and the Abyss Outland (190), all against all. Not the Pantheon (50), a personal gallery, neither PvE nor PvP (the
    // user), counted like the open world, nor
    // the Abyss Rift Zone (160), which the user doesn't remember (the user, 10 Dec 2026), nor the Abyss Corridor (a
    // dungeon; a visit in the recordings saw no sides).
    // ponytail: 63 Stormslumber Snowfield and 64 Sandstorm Temple sit in the battlefields' block but were never recorded,
    // and the user doesn't know them, maybe maps still to come: PvP areas for now (the user, 10 Dec 2026); take them out
    // if a visit shows otherwise.
    public static bool IsPvpMap(uint mapId) => mapId is >= 20 and <= 23 or >= 60 and <= 64 or >= 130 and <= 133 or SceneMapIdClassifier.AbyssOutland;

    // A map not known yet (0) changes nothing; a teleport within the same map (a wipe, a portal) fires nothing either, nor
    // does going from one PvP area straight into another (Lower to Middle Reshanta, the Abyss to a battlefield). Departures
    // come first: a pull still on as the map is left ends, and a PvP area is left, before the arrival, so that the
    // arrival's scene is the one that stays. A PvP area goes by the map, not frame by frame by the sides seen, which start
    // over with each new owner of the map's scene (such a rule flapped 4 times in the recordings). The battle royale map is a
    // PvP area with triggers of its own (the user's wish, 31 Dec 2026): they come after the PvP areas', so that its own scene
    // stays, and back from it in the Abyss the PvP area is entered again, as the scene there would be that for leaving it.
    public void Observe(in SceneReadModelFrame frame, List<WorkflowTrigger> fired)
    {
        var fightOn = false;
        foreach (var fight in frame.BossFights)
            fightOn |= fight is { Outcome: BossFightOutcome.Ongoing, IsTrainingDummy: false };
        if (_fightOn && !fightOn)
            fired.Add(WorkflowTrigger.BossFightEnded);

        var mapId = frame.Snapshot.MapId;
        if (mapId != 0 && mapId != _mapId)
        {
            var (pvp, leftRoyale) = (IsPvpMap(mapId), _mapId == SceneMapIdClassifier.AbyssOutland);
            _mapId = mapId;
            if (_inPvpArea && !pvp)
                fired.Add(WorkflowTrigger.LeftPvpArea);
            if (leftRoyale)
                fired.Add(WorkflowTrigger.LeftBattleRoyale);
            if (IsDungeon(mapId))
                fired.Add(WorkflowTrigger.EnteredDungeon);
            if (pvp && (!_inPvpArea || leftRoyale))
                fired.Add(WorkflowTrigger.EnteredPvpArea);
            if (mapId == SceneMapIdClassifier.AbyssOutland)
                fired.Add(WorkflowTrigger.EnteredBattleRoyale);
            _inPvpArea = pvp;
        }
        // Until the first map id, the sides do: an overlay started inside the Abyss went without one for 12-430 s in 5
        // recordings and for the whole of 2 more, but saw a player's side within 0.1-2.6 s in 6 of them. Left at the first
        // map if that's no PvP area.
        else if (_mapId == 0 && !_inPvpArea && frame.MetadataRegistry?.SidesSeen == true)
        {
            _inPvpArea = true;
            fired.Add(WorkflowTrigger.EnteredPvpArea);
        }

        if (fightOn && !_fightOn)
        {
            FightInPvpArea = IsPvpArea(frame);
            fired.Add(WorkflowTrigger.BossFightStarted);
        }
        _fightOn = fightOn;
    }

    // A PvP area for the boss triggers (the user's wish, 7 Dec 2026): a PvP area's map, or one where the game gives the
    // players a side, so a spawn there carried one (the Abyss before the overlay knows the map). The map alone also
    // catches the 2 of 7 Abyss boss pulls in the recordings that restarted 0.1 s after the map id came, before any spawn
    // with a side.
    internal static bool IsPvpArea(in SceneReadModelFrame frame) =>
        IsPvpMap(frame.Snapshot.MapId) || frame.MetadataRegistry?.SidesSeen == true;
}
