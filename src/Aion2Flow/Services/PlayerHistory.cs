using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.SceneRuntime.Combat;
using Cloris.Aion2Flow.SceneRuntime.Identity;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.SceneRuntime.Projection;
using Cloris.Aion2Flow.Services.Logging;
using Cloris.Aion2Flow.ViewModels;

namespace Cloris.Aion2Flow.Services;

// A player you've been in a run with, by server and name (DigitalTwinLibrary.PlayerKey): their class as last seen, when
// first and last met (the starts of the runs with them) and your note.
public sealed class HistoryPlayer
{
    public int ServerId { get; set; }
    public string Name { get; set; } = "";
    public CharacterClass? Class { get; set; }
    public DateTimeOffset FirstMet { get; set; }
    public DateTimeOffset LastMet { get; set; }
    public string? Note { get; set; }
}

// One visit to an instance map with others (PlayerHistoryRecorder): the map, when you arrived (local time), its time (from
// the arrival to the clear, or to departure if it wasn't; runs kept before build 129 to departure), whether it was
// cleared, the boss pulls and how many of them were kills, and who was there.
public sealed class HistoryRun
{
    public uint MapId { get; set; }
    public DateTimeOffset Started { get; set; }
    public long Milliseconds { get; set; }
    public bool Cleared { get; set; }
    public int BossesKilled { get; set; }
    public int BossFights { get; set; }
    public List<HistoryMember> Members { get; set => field = value ?? []; } = [];
}

// A player in a run, as last seen in it: PartyMember when in your party at any time of it, else ForceMember (only in your
// force).
public sealed class HistoryMember
{
    public int ServerId { get; set; }
    public string Name { get; set; } = "";
    public CharacterClass? Class { get; set; }
    public PlayerGroupRelation Relation { get; set; }
}

public sealed class PlayerHistoryFile
{
    public int Version { get; set; } = 1;
    public List<HistoryPlayer> Players { get; set => field = value ?? []; } = [];
    public List<HistoryRun> Runs { get; set => field = value ?? []; } = [];
}

// A player as the views show them: what the history keeps of them, and the runs together, cleared, and as a party member
// (the rest as a force member only).
public sealed record PlayerSummary(int ServerId, string Name, CharacterClass? Class, DateTimeOffset FirstMet, DateTimeOffset LastMet, string? Note,
    int Runs, int Cleared, int Party)
{
    public int Force => Runs - Party;
}

// A run as one of its players' history shows it, with what they were in it.
public sealed record PlayerRun(uint MapId, DateTimeOffset Started, long Milliseconds, bool Cleared, int BossesKilled, int BossFights, PlayerGroupRelation Relation);

// The player history (build 128): everyone you've been in a dungeon run with, the runs, and your notes, in one file next
// to the settings (player-history.json), saved whenever a run ends, a note changes or a player is forgotten: written aside
// and moved over, as the best runs are, the session's first save keeping the file it found as .bak (the last session's),
// as the rotation explorer does. A save that fails (another program holds the file for a moment) is made by the next one
// too, as each writes everything, and tried again at the overlay's end (Flush). A file that can't be read as the history
// is moved aside (.unreadable, never overwritten: a later one gets the time in its name) and the history starts empty; one
// that can't be opened in half a second (another program holds it) is left alone, and nothing is saved over it this
// session. Changed comes on the thread that made the change (the UI thread, or the overlay's end).
// ponytail: the whole file is written at each save and read at each start; split it by year if it grows into the MBs.
public sealed class PlayerHistoryStore
{
    private readonly string _path;
    private readonly Lock _gate = new();
    private readonly Dictionary<(int ServerId, string Name), HistoryPlayer> _players = [];
    private readonly List<HistoryRun> _runs;
    private readonly bool _held;
    // The last save failed; the file this session found is kept as .bak.
    private bool _unsaved, _backedUp;
    private int _version;

    public PlayerHistoryStore(string path)
    {
        _path = path;
        var file = Load(path, out _held);
        foreach (var player in file.Players)
            _players.TryAdd(DigitalTwinLibrary.PlayerKey(player.ServerId, player.Name), player);
        _runs = file.Runs;
    }

    public event Action? Changed;

    // Goes up with every change, for a view that looks each frame (the recap frame).
    public int Version => Volatile.Read(ref _version);

    // A run with its players: each kept with their name, server and class as last seen in it, met then too.
    public void AddRun(HistoryRun run)
    {
        lock (_gate)
        {
            _runs.Add(run);
            foreach (var member in run.Members)
            {
                var key = DigitalTwinLibrary.PlayerKey(member.ServerId, member.Name);
                if (!_players.TryGetValue(key, out var player))
                    _players[key] = player = new HistoryPlayer { ServerId = member.ServerId, FirstMet = run.Started, LastMet = run.Started };
                player.Name = member.Name;
                player.Class = member.Class ?? player.Class;
                if (run.Started < player.FirstMet)
                    player.FirstMet = run.Started;
                if (run.Started > player.LastMet)
                    player.LastMet = run.Started;
            }

            Commit();
        }

        Changed?.Invoke();
    }

    // A player's note as typed (blank: none). False for a player the history doesn't have, or the same note.
    public bool SetNote(int serverId, string name, string? note)
    {
        note = string.IsNullOrWhiteSpace(note) ? null : note.TrimEnd();
        lock (_gate)
        {
            if (!_players.TryGetValue(DigitalTwinLibrary.PlayerKey(serverId, name), out var player) || player.Note == note)
                return false;

            player.Note = note;
            Commit();
        }

        Changed?.Invoke();
        return true;
    }

    // A player forgotten: gone from the history and from the runs they were in; a run left without anyone goes too.
    public bool Forget(int serverId, string name)
    {
        var key = DigitalTwinLibrary.PlayerKey(serverId, name);
        lock (_gate)
        {
            if (!_players.Remove(key))
                return false;

            foreach (var run in _runs)
                run.Members.RemoveAll(member => DigitalTwinLibrary.PlayerKey(member.ServerId, member.Name) == key);
            _runs.RemoveAll(static run => run.Members.Count == 0);
            Commit();
        }

        Changed?.Invoke();
        return true;
    }

    // Everyone in the history with their runs counted.
    public List<PlayerSummary> Summaries()
    {
        lock (_gate)
        {
            var counts = new Dictionary<(int ServerId, string Name), (int Runs, int Cleared, int Party)>();
            foreach (var run in _runs)
            {
                foreach (var member in run.Members)
                {
                    ref var count = ref CollectionsMarshal.GetValueRefOrAddDefault(counts, DigitalTwinLibrary.PlayerKey(member.ServerId, member.Name), out _);
                    count = (count.Runs + 1, count.Cleared + (run.Cleared ? 1 : 0), count.Party + (member.Relation == PlayerGroupRelation.PartyMember ? 1 : 0));
                }
            }

            List<PlayerSummary> summaries = [];
            foreach (var (key, player) in _players)
            {
                var (runs, cleared, party) = counts.GetValueOrDefault(key);
                summaries.Add(new PlayerSummary(player.ServerId, player.Name, player.Class, player.FirstMet, player.LastMet, player.Note, runs, cleared, party));
            }

            return summaries;
        }
    }

    // A player's runs, the newest first.
    public List<PlayerRun> RunsWith(int serverId, string name)
    {
        var key = DigitalTwinLibrary.PlayerKey(serverId, name);
        lock (_gate)
        {
            List<PlayerRun> runs = [];
            foreach (var run in _runs)
            {
                if (run.Members.Find(member => DigitalTwinLibrary.PlayerKey(member.ServerId, member.Name) == key) is { } member)
                    runs.Add(new PlayerRun(run.MapId, run.Started, run.Milliseconds, run.Cleared, run.BossesKilled, run.BossFights, member.Relation));
            }

            runs.Sort(static (left, right) => right.Started.CompareTo(left.Started));
            return runs;
        }
    }

    // At the overlay's end, after its last run: a save that failed is tried again, as such holds last milliseconds (see
    // SettingsService.Flush).
    public void Flush()
    {
        lock (_gate)
        {
            for (var attempt = 0; _unsaved && attempt < 5; attempt++)
            {
                Thread.Sleep(50);
                Save();
            }
        }
    }

    // A change made, under the lock: counted and saved.
    private void Commit()
    {
        Interlocked.Increment(ref _version);
        Save();
    }

    private void Save()
    {
        if (_held)
            return;

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_path))!);
            if (!_backedUp && File.Exists(_path))
                File.Copy(_path, _path + ".bak", overwrite: true);
            _backedUp = true;
            var temp = _path + ".tmp";
            using (var stream = File.Create(temp))
                JsonSerializer.Serialize(stream, new PlayerHistoryFile { Players = [.. _players.Values], Runs = _runs }, PlayerHistoryJsonContext.Default.PlayerHistoryFile);
            File.Move(temp, _path, overwrite: true);
            _unsaved = false;
        }
        catch (Exception ex)
        {
            // Not kept yet: the history still shows it, and the next save or Flush writes it.
            _unsaved = true;
            AppLog.Write(AppLogLevel.Warning, $"Saving the player history to '{_path}' failed: {ex}");
        }
    }

    // Entries without a server and name, and runs left without anyone, are dropped; held: the file couldn't be opened.
    private static PlayerHistoryFile Load(string path, out bool held)
    {
        held = false;
        try
        {
            if (!File.Exists(path))
                return new();

            PlayerHistoryFile file;
            using (var stream = OpenRead(path))
                file = JsonSerializer.Deserialize(stream, PlayerHistoryJsonContext.Default.PlayerHistoryFile) ?? new();
            file.Players.RemoveAll(static player => player is null || player.ServerId <= 0 || string.IsNullOrWhiteSpace(player.Name));
            file.Runs.RemoveAll(static run => run is null);
            foreach (var run in file.Runs)
                run.Members.RemoveAll(static member => member is null || member.ServerId <= 0 || string.IsNullOrWhiteSpace(member.Name));
            file.Runs.RemoveAll(static run => run.Members.Count == 0);
            return file;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            held = true;
            AppLog.Write(AppLogLevel.Warning, $"The player history leaves '{path}' alone and saves nothing over it this session, as it can't be read: {ex.Message}");
            return new();
        }
        catch (Exception ex)
        {
            var aside = File.Exists(path + ".unreadable")
                ? string.Create(CultureInfo.InvariantCulture, $"{path}.unreadable-{DateTime.UtcNow:yyyyMMdd-HHmmss}")
                : path + ".unreadable";
            try
            {
                File.Move(path, aside);
            }
            catch (Exception moveEx) when (moveEx is IOException or UnauthorizedAccessException)
            {
                held = true;
                AppLog.Write(AppLogLevel.Warning, $"Reading the player history from '{path}' failed and it couldn't be moved aside, so nothing is saved over it this session: {ex}");
                return new();
            }

            AppLog.Write(AppLogLevel.Warning, $"Reading the player history from '{path}' failed, it is kept as '{aside}': {ex}");
            return new();
        }
    }

    // Tried 5 times 100 ms apart: another program (OneDrive, a virus scanner) holds a file for moments, and a held file
    // leaves the history empty and unsaved for the session.
    private static FileStream OpenRead(string path)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return File.OpenRead(path);
            }
            catch (Exception ex) when (attempt < 5 && ex is IOException or UnauthorizedAccessException)
            {
                Thread.Sleep(100);
            }
        }
    }
}

// Watches the live frames (UI thread) for runs: a visit to an instance map (IsRunMap), from arriving on it from another map
// or in another copy of it, through teleports and wipes on it, until arriving on another map or in another copy of it, or
// the overlay's end (End); inside until then, or until its map's last frame when that came over a minute before (the game
// closed inside: the scene keeps its map, and the next frame is the next login's arrival). The copy is yours as your last
// 0x3336 gave it (GroupLeaves.OwnPlace), unknown (0) while that's of another map, so it changes nothing then (b135: on
// 16 Dec 2026 a group went into a new copy of the same dungeon three times, each right after a clear, and the map id alone
// left those runs out; in the recordings respawns and teleports kept your copy, 70 of 74 same-map arrivals on run maps,
// and a new one came only after a 0x2F92, 4 of 74). Its players are everyone of your party or force on that map at any
// time of it (the scene's registry, by their relation), never you: a party member at any time is one of your party in it,
// the others of your force. It's cleared when the game's "dungeon cleared" came meanwhile (DungeonCleared), and then it
// ends there (build 129): its time stops, it's kept at once, and the rest of the visit to that copy isn't a run (nor are
// players joining then of it). On the maps that never send it (all but 600000-699999: the tiered instances, the Abyss
// Corridor, the nightmare dungeon), it's cleared when its last boss pull was a kill, its time then to that kill. A run
// without anyone else isn't kept.
// ponytail: an overlay started inside an instance counts the run from then (the workflows' dungeon trigger fires then too),
// and knows its copy only from the 0x3336 of your next arrival in it: a new copy entered before that is no new run (as
// before b135), and after a clear that copy's run is lost. Go by the 0x2F92 before each new copy if that shows.
// ponytail: a minute without a frame on the map counts as the game closed; in a group the party's positions come every
// 2 s (0x1C92), so only a minute's silence while still playing cuts the time inside short. Make Quiet longer if that shows.
// ponytail: a new copy entered within ~12 s of a kill could be ended at once, as cleared, by that clear's late 0x0244
// (DungeonCleared counts both of its frames); never seen: new copies came 36 s or more after the kill. Count a clear once
// there if that shows.
public sealed class PlayerHistoryRecorder(PlayerHistoryStore store, Func<long>? clears = null, Func<(uint Map, uint Instance)>? place = null)
{
    private static readonly TimeSpan Quiet = TimeSpan.FromMinutes(1);
    // Of the game data's maps 200001-200006, five are named as dreams and only 200003 a nightmare (the Korean names alike):
    // the one the user calls the nightmare dungeon. No other map name holds "Nightmare" but the tiered "Nightmare Altar"
    // (9100xx, dungeons already).
    // ponytail: the five dream maps around it are left out, as nothing tells whether they're group dungeons (or maps for
    // many, story or solo instances); add them here if a visit shows they are.
    internal const uint NightmareMapId = 200_003;
    private readonly Func<long> _clears = clears ?? (static () => DungeonCleared.Count);
    private readonly Func<(uint Map, uint Instance)> _place = place ?? (static () => GroupLeaves.OwnPlace);
    private uint _mapId;
    // Your copy of that map as last known; 0 while not known.
    private uint _copy;
    private OpenRun? _run;

    // The maps a run is on: the dungeons (WorkflowTriggerTracker.IsDungeon) and the nightmare dungeon.
    public static bool IsRunMap(uint mapId) => WorkflowTriggerTracker.IsDungeon(mapId) || mapId == NightmareMapId;

    // Where the runs go, for the overlay's end (Flush).
    public PlayerHistoryStore Store => store;

    public void Observe(in SceneReadModelFrame frame) => Observe(frame, DateTimeOffset.Now);

    // now: the local time of the frame. A map not known yet (0) changes nothing, nor does a copy not known yet.
    internal void Observe(in SceneReadModelFrame frame, DateTimeOffset now)
    {
        var mapId = frame.Snapshot.MapId;
        var (placeMap, instance) = _place();
        var copy = mapId != 0 && placeMap == mapId ? instance : 0;
        if (mapId != 0 && (mapId != _mapId || (copy != 0 && _copy != 0 && copy != _copy)))
        {
            End(now);
            (_mapId, _copy) = (mapId, 0);
            if (IsRunMap(mapId))
                _run = new OpenRun(mapId, now, _clears());
        }

        if (copy != 0)
            _copy = copy;

        if (_run is not { } run || mapId != run.MapId)
            return;

        run.Seen = now;
        var fights = frame.BossFights;
        for (var i = 0; i < fights.Count; i++)
        {
            if (fights[i].IsTrainingDummy)
                continue;

            var key = (frame.Snapshot.EncounterId, i);
            if (!run.Fights.ContainsKey(key))
                run.LastFight = key;
            run.Fights[key] = fights[i].Outcome == BossFightOutcome.Killed ? run.Fights.GetValueOrDefault(key) ?? now : null;
        }

        See(run, frame.MetadataRegistry);
        if (_clears() > run.Clears)
            End(now);
    }

    // The run so far, as the game said it was cleared (Observe), you left its map or the overlay ends: until now, until its
    // last boss pull's kill when that cleared it (off 600000-699999), or until its map's last frame when that came over a
    // minute before. Each character once: what See kept of them folded by the server and name each was last seen with, of
    // your party when on any of them; never you as last known in it.
    public void End(DateTimeOffset now)
    {
        if (_run is not { } run)
            return;

        _run = null;
        Dictionary<(int ServerId, string Name), HistoryMember> players = [];
        foreach (var member in run.Members.Values)
        {
            var key = DigitalTwinLibrary.PlayerKey(member.ServerId, member.Name);
            if (players.TryGetValue(key, out var same))
            {
                same.Class ??= member.Class;
                if (member.Relation == PlayerGroupRelation.PartyMember)
                    same.Relation = PlayerGroupRelation.PartyMember;
            }
            else if (key != run.Me)
                players[key] = member;
        }

        if (players.Count == 0)
            return;

        var byGame = _clears() > run.Clears;
        var lastKill = run.MapId is >= 600_000 and <= 699_999 ? null : run.Fights.GetValueOrDefault(run.LastFight);
        var end = !byGame && lastKill is { } kill ? kill : now - run.Seen <= Quiet ? now : run.Seen;
        store.AddRun(new HistoryRun
        {
            MapId = run.MapId,
            Started = run.Started,
            Milliseconds = Math.Max(0, (long)(end - run.Started).TotalMilliseconds),
            Cleared = byGame || lastKill is not null,
            BossesKilled = run.Fights.Values.Count(static killed => killed is not null),
            BossFights = run.Fights.Count,
            Members = [.. players.Values],
        });
    }

    // Your party and force on the map as the registry has them, read again when it changes (a name comes after the relation):
    // each by their id and name, with the server, class and relation last seen (once of your party, always), so a member whose
    // spawn gave another server than the group rows (SceneIdentity.MarkPlayerGroupLeft) stays one player, and an id named as
    // another player is another. One marked as having left isn't taken (a registry kept from the map before keeps its
    // leavers), one taken stays in the run when they leave. You as last known, left out at the end: before the game names you,
    // your party's rows can take you for one of them. Its ids are gone through as the UI does (PcEntityIds, replaced when one
    // comes, never changed).
    private static void See(OpenRun run, RuntimeMetadataRegistry? registry)
    {
        if (registry is null || ReferenceEquals(registry, run.Registry) && registry.Revision == run.Revision)
            return;

        (run.Registry, run.Revision) = (registry, registry.Revision);
        if (registry.LocalPlayerIdentity is { } self)
            run.Me = DigitalTwinLibrary.PlayerKey(self.OriginServerId, self.Nickname);
        foreach (var id in registry.PcEntityIds)
        {
            if (id == registry.LocalPlayerEntityId || !registry.TryGetPcMetadata(id, out var pc) || pc.IsLocalPlayer || !pc.HasNickname || registry.IsLeftGroup(id) ||
                pc.GroupRelation is not (PlayerGroupRelation.PartyMember or PlayerGroupRelation.ForceMember) || pc.OriginServerId is not int serverId || serverId <= 0)
                continue;

            var name = pc.Nickname.Trim();
            run.Members.TryGetValue((id, name), out var seen);
            run.Members[(id, name)] = new HistoryMember
            {
                ServerId = serverId,
                Name = name,
                Class = pc.CharacterClass ?? seen?.Class,
                Relation = seen?.Relation == PlayerGroupRelation.PartyMember ? PlayerGroupRelation.PartyMember : pc.GroupRelation,
            };
        }
    }

    private sealed class OpenRun(uint mapId, DateTimeOffset started, long clears)
    {
        public uint MapId { get; } = mapId;
        public DateTimeOffset Started { get; } = started;
        // When its map's last frame came.
        public DateTimeOffset Seen { get; set; } = started;
        // DungeonCleared's count at the arrival.
        public long Clears { get; } = clears;
        // Each boss pull (by its scene and its place there; training dummies left out): when it was first seen a kill, null
        // while it isn't one; the one that started last.
        public Dictionary<(Guid Encounter, int Fight), DateTimeOffset?> Fights { get; } = [];
        public (Guid Encounter, int Fight) LastFight { get; set; }
        // Its players by id and name (See).
        public Dictionary<(int Id, string Name), HistoryMember> Members { get; } = [];
        // You (server and name) as last known in it.
        public (int ServerId, string Name) Me { get; set; }
        // The registry as last read.
        public RuntimeMetadataRegistry? Registry { get; set; }
        public long Revision { get; set; }
    }
}

[JsonSourceGenerationOptions(UseStringEnumConverter = true)]
[JsonSerializable(typeof(PlayerHistoryFile))]
internal sealed partial class PlayerHistoryJsonContext : JsonSerializerContext;
