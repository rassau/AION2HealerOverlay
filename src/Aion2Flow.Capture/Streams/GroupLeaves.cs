using System.Buffers.Binary;
using Cloris.Aion2Flow.Protocol.Packets;
using Cloris.Aion2Flow.Protocol.Readers;
using Cloris.Aion2Flow.SceneRuntime.Identity;
using Cloris.Aion2Flow.SceneRuntime.Observation;

namespace Cloris.Aion2Flow.Capture.Streams;

// Who is of your party or force, by their character id as the group packets name them, and who left it. What the scene
// must know of it goes into the journal (b113): a player's spawn holding a group character's id, or a heartbeat naming a
// new one for an entity on this map, makes that entity a member from then on (StateCodes.PlayerGroupMembership, before
// their name); a leave, and a leaver's spawn met again, a PlayerGroupLeft. The scene keeps counting one who left on the map
// they left (the meter and its fights: the user's wish, 3 Dec 2026), carries them to no later map, and the group frame
// drops them; the map and Players in sight read who left here (Mark). Four messages tell a leave (22 recordings with a
// party or force, 6-29 Nov 2026: 56 of 56 leaves in the ms they came, none for anyone who stayed):
// - 0x2296 [u64 character][u64 party][u8 3]: they left the force, from your party or its other party (34 of 34 frames);
//   the only sign for that other party, which never gets a party list;
// - 0x0092 sent again ending in 3: someone left your party; its rows are those who stay (25 such lists; none of the other
//   17 ended in 3);
// - 0x1F93 [u64 party][u8 3 left, 0x0a moved]: you left your party (3 of 3);
// - 0x2E96 [u64 force][u8 8]: your force is over (5 of 5).
// Never a leave: status or positions going silent, a player leaving sight (0x4736), the party finder's listing (0x0297).
// A party's signals (the list, 0x1F93) leave the ring to whoever is still of your force, whose own signals tell for them;
// 0x2E96 leaves it to your party. Characters go by their id (the 6-byte number, the server's 2 bytes on top) as the group
// packets name them; a player on the map is tied to theirs by a group row naming their entity or by their spawn, which
// holds it (717 of 717 members' spawns). Kept over map changes, so one met again later has no ring and is no member;
// only a group packet naming them a member again (a list, join, detail or roster row, their party or force status) gives
// it back, never the scene's memory of their server and name. Only frames as the stream brings them count
// (PacketOpcodeDispatcher), as for the arrival's backup. The capture thread writes; the map and Players in sight read
// (Mark). Since build 122 the scene also learns where each member tied here is, from their heartbeats, whenever it
// changes (StateCodes.MemberPlace: map, copy, in your sight), and an entity a character's tie moved off as gone: whose
// missing HP counts (UHS, recovery time) is only yours and your party's on your map (in a force your own party of it,
// build 123).
// ponytail: kicks, disbanding, logouts and leaving a force others stay in were never recorded: without one of the four, no
// mark and the ring stays.
// ponytail: a party or force that ends without one of the four signals (never recorded) keeps its ids: their spawns are
// members on later maps, as the scene's server+name memory made them before b113.
// ponytail: Left and the ties are kept for the session (a few hundred after a long day); Force keeps a force's members
// until 0x2E96 or their 0x2296, so one that ended without either leaves them their ring at a later party's leave.
// ponytail: while your party isn't known (an overlay started mid-force, before a list or a 0x1C92 came; never so at the
// recorded ends), the force's end marks no one, as 0x2C96 names your party too: the ring stays, as before.
internal static class GroupLeaves
{
    // The capture thread calls in here holding the scene's lock (PacketStreamProcessor.AppendAndProcess), so the order is the
    // scene's lock, then Gate; Journal under Gate only re-enters the scene's lock on that thread. Never take the scene's lock
    // while holding Gate on another thread: Mark stays free of the scene.
    private static readonly Lock Gate = new();
    // A replay's probe pass (PacketLogReplayService.ProbeAndBuffer) parses a connection's first payloads into a journal it
    // throws away, and the scene's processor parses them again: only that second pass counts here.
    [ThreadStatic] internal static bool Probing;
    // Your party's characters, your force's (both parties: 0x2C96 names yours too), who left a group of yours since (until
    // named a member again), and whose character each entity on the map is.
    private static readonly HashSet<long> Party = [];
    private static readonly HashSet<long> Force = [];
    private static readonly HashSet<long> Left = [];
    private static readonly Dictionary<int, long> CharacterOf = [];
    // Your last list's party number (0x0092 @1), whether your party is known (a list whose rows were all read, or a 0x1C92),
    // and your character (0x3336; 0 while not known).
    private static long s_party;
    private static bool s_partyKnown;
    private static long s_own;
    // This map's entities of your group's characters, as the scene has them for this map (their spawn, a heartbeat that
    // claimed an untied spawn, a status row of an entity tied to them), and the character ids each untied player spawn of
    // this map holds (a member's first heartbeat can come after their spawn). Gone with the scene's map (MapChanged,
    // Arrived): entity ids and the scene's registry are the map's.
    private static readonly Dictionary<long, int> Here = [];
    private static readonly Dictionary<long, int> Unclaimed = [];
    // The place last journaled for each character tied here (MemberPlace), whichever heartbeat named it: only a change is
    // journaled (by map and copy 0.1-3.3 a minute in 14 recordings, against a beat per member every ~2 s). Gone with Here,
    // so each new map hears it anew.
    private static readonly Dictionary<long, (int Entity, uint Map, uint Instance, bool InSight)> Places = [];
    // Your place as your last 0x3336 from the stream gave it (SetOwnPlace), and the map an instance warning was written
    // for (Positioned): 0 for none.
    private static uint s_ownMap;
    private static uint s_ownInstance;
    private static uint s_warnedMap;
    // The scene began a map since the last arrival, or none came yet: the next arrival wipes the ties again (Arrived).
    private static bool s_mapBegan = true;
    // The name each group character's spawn gave: a leave names them for the scene's carried memory of server and name.
    private static readonly Dictionary<long, string> Names = [];
    // ponytail: a zerg's untied spawns fill Unclaimed; full, it starts over (a member's late first heartbeat then waits for
    // their status or next spawn).
    private const int MaxUnclaimed = 4_096;

    // What a spawn, a heartbeat or a leave tells the scene (Journal): nothing new, a member of your party or force, one who
    // left.
    internal enum Tie : byte { None, Party, Force, Left }

    internal static void Observe(byte opcode0, byte opcode1, ReadOnlySpan<byte> packet, IRuntimeObservationSink sink, in PacketObservationSource source)
    {
        if (Probing)
            return;

        switch ((opcode0, opcode1))
        {
            case (0x00, 0x92):
                ReadList(packet, sink, in source);
                break;
            // A join and a member's details.
            case (0x0d, 0x92) or (0x22, 0x92):
                ReadRows(packet, Party);
                break;
            case (0x02, 0x96) or (0x0a, 0x96) or (0x1b, 0x96) or (0x1d, 0x96) or (0x1e, 0x96):
                ReadRows(packet, Force);
                break;
            case (0x1b, 0x92):
                if (PacketPlayerGroupParser.TryParsePartyStatusMember(packet, out var partyMember, out _))
                    Rejoined(partyMember.EntityId, Party, sink, in source);
                break;
            case (0x2b, 0x96):
                if (PacketPlayerGroupParser.TryParseForceStatusMember(packet, out var forceMember, out _))
                    Rejoined(forceMember.EntityId, Force, sink, in source);
                break;
            case (0x1c, 0x92):
                Positioned(packet, Party, sink, in source);
                break;
            case (0x2c, 0x96):
                Positioned(packet, Force, sink, in source);
                break;
            case (0x22, 0x96) or (0x1f, 0x93) or (0x2e, 0x96):
                ReadLeave(opcode0, packet, sink, in source);
                break;
        }
    }

    // A player's spawn (0x4536): whose character they are, decided anew at each spawn, your group's first (a spawn holding
    // two would keep the ring); none, the tie goes (their id reused, a new map) and the character ids it holds wait for a
    // heartbeat (Unclaimed). Returns what the scene must learn, once per entity and map, and the entity this spawn took
    // their character's tie from, gone (0: none; Journal, before their name).
    // ponytail: a pass over every known id per player spawn (tens, a few hundred in a long session); key them by id if a
    // zerg shows it.
    internal static (Tie Tie, int Gone) Spawned(int entityId, ReadOnlySpan<byte> spawn, string nickname = "")
    {
        if (entityId <= 0 || Probing)
            return default;

        Span<byte> bytes = stackalloc byte[sizeof(long)];
        lock (Gate)
        {
            CharacterOf.Remove(entityId);
            var tie = Tie.Party;
            var character = FirstIdIn(spawn, Party, bytes);
            if (character == 0)
                (tie, character) = (Tie.Force, FirstIdIn(spawn, Force, bytes));
            if (character == 0)
                (tie, character) = (Tie.Left, FirstIdIn(spawn, Left, bytes));
            if (character == 0)
            {
                if (Unclaimed.Count >= MaxUnclaimed)
                    Unclaimed.Clear();
                for (var at = 0; at + sizeof(long) <= spawn.Length; at++)
                {
                    var id = BinaryPrimitives.ReadInt64LittleEndian(spawn[at..]);
                    if (id != s_own && PetProgress.IsCharacter(id))
                        Unclaimed[id] = entityId;
                }

                return default;
            }

            CharacterOf[entityId] = character;
            if (nickname.Length > 0)
                Names[character] = nickname;
            return Here.GetValueOrDefault(character) == entityId ? default : (tie, TieHere(character, entityId));
        }
    }

    // What the scene must learn, as journal entries (so replays, playback and archives have it too): an entity no longer
    // their character's here, gone (a MemberPlace on map 0: counted no more, as one between maps), then a member of your
    // party or force on this map from now (slot 0, group 0: no row said more), or one who left (StateCodes.PlayerGroupLeft).
    internal static void Journal(IRuntimeObservationSink sink, in PacketObservationSource source, int entityId, Tie tie, string name, int gone = 0)
    {
        if (gone > 0)
            sink.AppendMemberPlace(in source, gone, 0, 0, false);
        switch (tie)
        {
            case Tie.Party:
                sink.AppendPlayerGroupMember(in source, entityId, PlayerGroupMembership.Party(0));
                break;
            case Tie.Force:
                sink.AppendPlayerGroupMember(in source, entityId, PlayerGroupMembership.Force(0, 0, 0));
                break;
            case Tie.Left:
                sink.AppendPlayerGroupLeft(in source, entityId, name);
                break;
        }
    }

    // The scene's new map scope (PacketParseContext.ResetPlayerGroupStatus): entity ids and the scene's registry are the new
    // map's.
    internal static void MapChanged()
    {
        if (Probing)
            return;

        lock (Gate)
        {
            Here.Clear();
            Unclaimed.Clear();
            Places.Clear();
            s_mapBegan = true;
        }
    }

    // An arrival (PacketStateHandler.ConfirmMapArrival, after the scene's own map change): one of a map the scene began since
    // the last arrival wipes the ties again, as that map can begin at the announcement while the old map's spawns still
    // come. One keeping the scene's map (a respawn, a teleport, a boss room) keeps them, as the scene keeps its entities: a
    // leave right after it is journaled with the leaver's entity (once recorded; the group frame kept that leaver 2 minutes).
    internal static void Arrived()
    {
        if (Probing)
            return;

        lock (Gate)
        {
            if (!s_mapBegan)
                return;

            Here.Clear();
            Unclaimed.Clear();
            Places.Clear();
            s_mapBegan = false;
        }
    }

    // 0x3336, at log-in and every map change: your character (0, not found, changes nothing). Another one than before is
    // your character switch, as for the scene (SetLocalPlayerIdentity): who left the other one's group goes.
    internal static void SetOwnCharacter(long character)
    {
        if (character == 0 || Probing)
            return;

        lock (Gate)
        {
            if (s_own != 0 && character != s_own)
                ClearCore();
            s_own = character;
            // Rows read before it (an overlay started mid-session) named you too.
            Party.Remove(character);
            Force.Remove(character);
            Left.Remove(character);
        }
    }

    // Your place, as the 0x3336 that journaled it (StateCodes.OwnPlace) gave it: for the instance warning (Positioned).
    internal static void SetOwnPlace(uint map, uint instance)
    {
        if (Probing)
            return;

        lock (Gate)
            (s_ownMap, s_ownInstance) = (map, instance);
    }

    // The map's players in sight (CopyInSight's): who of them left your party or force.
    internal static void Mark(List<PlayerPositions.Seen> seen)
    {
        lock (Gate)
        {
            if (Left.Count == 0)
                return;

            for (var i = 0; i < seen.Count; i++)
            {
                if (CharacterOf.TryGetValue(seen[i].EntityId, out var character) && Left.Contains(character))
                    seen[i] = seen[i] with { LeftGroup = true };
            }
        }
    }

    // The MVP frame's pictures (the UI thread, never holding the scene's lock): your character if known, then your party's
    // and your force's.
    internal static void CopyCharacters(List<long> into)
    {
        lock (Gate)
        {
            if (s_own != 0)
                into.Add(s_own);
            into.AddRange(Party);
            into.AddRange(Force);
        }
    }

    // The character of a player on this map, as a spawn, a group row or a heartbeat tied them; 0 when not known.
    internal static long CharacterNumberOf(int entityId)
    {
        lock (Gate)
            return CharacterOf.GetValueOrDefault(entityId);
    }

    // Your character (0x3336); 0 until the game named it.
    internal static long OwnCharacter
    {
        get
        {
            lock (Gate)
                return s_own;
        }
    }

    internal static void Clear()
    {
        lock (Gate)
        {
            ClearCore();
            s_own = 0;
            (s_ownMap, s_ownInstance, s_warnedMap) = (0, 0, 0);
        }
    }

    // 0x0092: when its count says every row was read, your party is its rows; sent again ending in 3, who of it is missing
    // left. A list without your row is of a party you're not in.
    private static void ReadList(ReadOnlySpan<byte> packet, IRuntimeObservationSink sink, in PacketObservationSource source)
    {
        Span<(int EntityId, long CharacterId)> rows = stackalloc (int, long)[PacketPlayerGroupParser.MaxForceMemberRows];
        rows = rows[..PacketPlayerGroupParser.ReadMemberRows(packet, rows)];
        if (!PacketPlayerGroupParser.TryReadPartyListHeader(packet, out var party, out var count, out var reason))
            return;

        lock (Gate)
        {
            if (s_own != 0 && !Holds(rows, s_own))
                return;

            if (count == rows.Length)
            {
                if (reason == 3)
                {
                    foreach (var character in Party)
                    {
                        if (!Holds(rows, character) && !Force.Contains(character))
                            Leave(character, sink, in source);
                    }
                }

                Party.Clear();
                s_partyKnown = true;
            }

            Joined(rows, Party);
            s_party = party;
        }
    }

    private static void ReadRows(ReadOnlySpan<byte> packet, HashSet<long> group)
    {
        Span<(int EntityId, long CharacterId)> rows = stackalloc (int, long)[PacketPlayerGroupParser.MaxForceMemberRows];
        rows = rows[..PacketPlayerGroupParser.ReadMemberRows(packet, rows)];
        lock (Gate)
            Joined(rows, group);
    }

    // 0x1C92 and 0x2C96, a member's heartbeat [u64 character][u32][u32 map][u32 instance][u32][x, y, z]...: in the group,
    // but never back in it: they stopped at every recorded leave (22 of 22, 31 of 31). Their place goes to the scene for
    // their entity here when it changed (Places); 0x2C96's position is kept nowhere.
    private static void Positioned(ReadOnlySpan<byte> packet, HashSet<long> group, IRuntimeObservationSink sink, in PacketObservationSource source)
    {
        var reader = new PacketSpanReader(packet);
        if (!reader.TryReadVarInt(out _) || !reader.TryAdvance(2) || reader.Remaining < 36)
            return;

        var body = reader.RemainingSpan;
        var character = BinaryPrimitives.ReadInt64LittleEndian(body);
        if (!PetProgress.IsCharacter(character))
            return;

        var map = BinaryPrimitives.ReadUInt32LittleEndian(body[12..]);
        var instance = BinaryPrimitives.ReadUInt32LittleEndian(body[16..]);
        lock (Gate)
        {
            // New to the group: its entity on this map, tied already (a spawn, a status row) or an untied spawn holding the
            // id, is a member from now; your party's over your force's.
            if (character != s_own && !Left.Contains(character) && group.Add(character) && (group == Party || !Party.Contains(character)) &&
                (Here.TryGetValue(character, out var entity) || Unclaimed.Remove(character, out entity)))
            {
                CharacterOf[entity] = character;
                Here[character] = entity;
                Journal(sink, in source, entity, group == Party ? Tie.Party : Tie.Force, string.Empty);
            }

            s_partyKnown |= group == Party;
            if (!Here.TryGetValue(character, out var here))
                return;

            var inSight = PlayerPositions.IsInSight(here);
            if (!Places.TryGetValue(character, out var last) || last != (here, map, instance, inSight))
            {
                Places[character] = (here, map, instance, inSight);
                sink.AppendMemberPlace(in source, here, map, instance, inSight);
            }

            // In your sight they're in your copy of the map: another one than your 0x3336's on your map means yours changed
            // without a 0x3336 (a channel switch?), which the scene can't tell. Never recorded; app.log tells, once a map.
            if (inSight && map == s_ownMap && map != s_warnedMap && instance != s_ownInstance && s_ownMap != 0)
            {
                s_warnedMap = map;
                CaptureLog.Write(CaptureLogLevel.Warning, $"A group member in sight is in instance {instance} of map {map}, the last 0x3336 said {s_ownInstance}: a channel switch without a 0x3336?");
            }
        }
    }

    // A party or force status row of a tied entity: a member again, and their entity on this map (a leave names it then).
    // Every row counts, not only a map's first as for the scene (PacketPlayerGroupState). Not journaled: the scene never
    // drops a member on their map, and on later maps their spawn's tie or the map's first status row tells it. Only an
    // entity it takes their tie from is (gone): members gone to town send their town entity's rows (the only 3 ties that
    // moved within a map in 14 recordings, Dec 2026).
    private static void Rejoined(int entityId, HashSet<long> group, IRuntimeObservationSink sink, in PacketObservationSource source)
    {
        lock (Gate)
        {
            if (CharacterOf.TryGetValue(entityId, out var character) && character != s_own)
            {
                Left.Remove(character);
                group.Add(character);
                Journal(sink, in source, entityId, Tie.None, string.Empty, TieHere(character, entityId));
            }
        }
    }

    // Under Gate. The character's entity here from now on; returns the one before if another (0: none), no longer theirs
    // here, which the scene must learn is gone (Journal). The new one's place comes with their next heartbeat (Places).
    private static int TieHere(long character, int entity)
    {
        var was = Here.GetValueOrDefault(character);
        Here[character] = entity;
        if (was == entity)
            return 0;

        Places.Remove(character);
        return was;
    }

    private static void ReadLeave(byte opcode0, ReadOnlySpan<byte> packet, IRuntimeObservationSink sink, in PacketObservationSource source)
    {
        var reader = new PacketSpanReader(packet);
        if (!reader.TryReadVarInt(out _) || !reader.TryAdvance(2))
            return;

        var body = reader.RemainingSpan;
        lock (Gate)
        {
            switch (opcode0)
            {
                // 0x2296. The party isn't checked: the force's other party is never named to us otherwise.
                case 0x22 when body.Length == 17 && body[16] == 3:
                    var character = BinaryPrimitives.ReadInt64LittleEndian(body);
                    if (!PetProgress.IsCharacter(character) || character == s_own)
                        break;

                    Leave(character, sink, in source);
                    Party.Remove(character);
                    Force.Remove(character);
                    break;
                // 0x1F93, of the party you were in (before any list: any party).
                case 0x1f when body.Length == 9 && body[8] is (3 or 0x0a) && (s_party == 0 || BinaryPrimitives.ReadInt64LittleEndian(body) == s_party):
                    foreach (var member in Party)
                    {
                        if (!Force.Contains(member))
                            Leave(member, sink, in source);
                    }

                    Party.Clear();
                    break;
                // 0x2E96. Whose force it was isn't checked; no one while your party isn't known.
                case 0x2e when body.Length == 9 && body[8] == 8:
                    foreach (var member in Force)
                    {
                        if (s_partyKnown && !Party.Contains(member))
                            Leave(member, sink, in source);
                    }

                    Force.Clear();
                    break;
            }
        }
    }

    // Under Gate. One who left (the four signals): marked, and the scene told with their entity here (0: none) and the name
    // their spawn gave; with neither, the scene never met them while the overlay ran.
    private static void Leave(long character, IRuntimeObservationSink sink, in PacketObservationSource source)
    {
        if (!Left.Add(character))
            return;

        var entity = Here.GetValueOrDefault(character);
        var name = Names.GetValueOrDefault(character) ?? string.Empty;
        if (entity > 0 || name.Length > 0)
            Journal(sink, in source, entity, Tie.Left, name);
    }

    // Under Gate. Members a group packet names: in that group, back if they had left, tied to their entity on your map.
    private static void Joined(ReadOnlySpan<(int EntityId, long CharacterId)> rows, HashSet<long> group)
    {
        foreach (var (entity, character) in rows)
        {
            if (!PetProgress.IsCharacter(character) || character == s_own)
                continue;

            group.Add(character);
            Left.Remove(character);
            if (entity > 0)
                CharacterOf[entity] = character;
        }
    }

    // Under Gate. The first of the ids whose 8 bytes the spawn holds (as PlayerPositions.LinkSpawn finds them), else 0.
    private static long FirstIdIn(ReadOnlySpan<byte> spawn, HashSet<long> ids, Span<byte> bytes)
    {
        foreach (var id in ids)
        {
            BinaryPrimitives.WriteInt64LittleEndian(bytes, id);
            if (spawn.IndexOf(bytes) >= 0)
                return id;
        }

        return 0;
    }

    private static bool Holds(ReadOnlySpan<(int EntityId, long CharacterId)> rows, long character)
    {
        foreach (var row in rows)
        {
            if (row.CharacterId == character)
                return true;
        }

        return false;
    }

    // Under Gate.
    private static void ClearCore()
    {
        Party.Clear();
        Force.Clear();
        Left.Clear();
        CharacterOf.Clear();
        Here.Clear();
        Unclaimed.Clear();
        Places.Clear();
        Names.Clear();
        s_party = 0;
        s_partyKnown = false;
        s_mapBegan = true;
    }
}
