using System.Buffers.Binary;
using System.Runtime.InteropServices;
using Cloris.Aion2Flow.Protocol.Packets;
using Cloris.Aion2Flow.Protocol.Readers;
using Cloris.Aion2Flow.SceneRuntime.Identity;
using Cloris.Aion2Flow.SceneRuntime.Model;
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
// missing HP counts (UHS, recovery time) is only yours and your group's on your map (in a force every party of it, as
// 1.0.122 had it and again from build 124; build 123 counted only your own party of it). Since build 124 it also keeps
// each character's party in your force (1-4, Numbers, from the force's party blocks) and journals it for their entity
// with each tie here (a spawn, a status row, a heartbeat's claim), yours with your 0x3336 (OwnEntity); since build 125
// also for one joining a party of it later (a refill, a member moved: 0x0A96, by the party id a block numbered), and at
// once for one tied here whose number a row naming an entity of theirs changed. Since build 126 it keeps what the group
// packets say of each member (Details) and the rows sent before a teleport (Entering): at the arrival of the map they name
// it journals each member's tie, membership and name there (Enter), at a status row's tie the name too, and the group
// frame reads each member's last HP, combat power and gear score (MemberOf); since build 133 the meter their combat power
// and gear score while they're members (MemberPowerOf).
// ponytail: kicks, disbanding, logouts and leaving a force others stay in were never recorded: without one of the four, no
// mark and the ring stays, as do the numbers, which then go on to former members' ties on later maps.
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
    // Each character's party in your force (1-4), yours too, by the latest block naming them or 0x0A96 (a join or a move
    // into a party a block numbered: Parties); kept over map changes; journaled for their entity on each map when it's tied
    // there (Journal, Rejoined), at once for one tied here when it changes by a row naming an entity of theirs (ReadRows),
    // yours with your 0x3336 (OwnEntity); gone at the force's end (0x2E96), a member's leave (0x2296), and yours when you
    // leave or are moved out of your party (0x1F93), until a block or a 0x0A96 names them again.
    // ponytail: a number comes only with a party block (the force forming, a party joining, a member moved, a member list
    // after leaves) or a 0x0A96 of a party one numbered already: an overlay started mid-force has none until a block comes
    // (0 of 6 such recordings, 4.95 h, got one), and a 0x0A96 before its party's block leaves that joiner none until a
    // block names them (never recorded: rec#28's came after theirs, its roster 2.9 s later); keep such joins by party id
    // and number them when Parties gets it if that shows.
    private static readonly Dictionary<long, byte> Numbers = [];
    // Your force's parties by their id, as their blocks numbered them (a party id never changed its number: 0 of 51 blocks,
    // b124), for 0x0A96, which names only the id; gone with the numbers at the force's end.
    private static readonly Dictionary<long, byte> Parties = [];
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
    // for (Positioned): 0 for none; whether the one for a heartbeat's end was.
    private static uint s_ownMap;
    private static uint s_ownInstance;
    private static uint s_warnedMap;
    private static bool s_warnedPower;
    // The scene began a map since the last arrival, or none came yet: the next arrival wipes the ties again (Arrived).
    private static bool s_mapBegan = true;
    // What the group packets last said of each character (b126), kept for the session as Numbers: the name (a row's, a
    // spawn's: a leave names them by it), server and class (a row's), HP and max HP (a row's, their status rows' on any map:
    // Rejoined), the combat power and gear score (their heartbeats, wherever they are). The scene gets the name and class at
    // a tie that brings none (Rejoined, Enter); the group frame reads the rest (MemberOf).
    private static readonly Dictionary<long, Detail> Details = [];
    // The rows with an entity from a second before the last announcement (0x2136, Announced) on, or of the last second while
    // none came since the last arrival: at the arrival of a map the scene began, they name its entities (Enter). From 1 s
    // before the announcement on a row's entity was the next map's 45 of 45 times, an older one's never (0 of 54): the entry
    // rows came 0.15 s before to 0.9 s after it, the arrival 2.95-4.65 s after it (7 entries in 6 recordings, 6 Nov-6 Dec 2026).
    private static readonly List<(long At, int Entity, long Character, byte Slot)> Entering = [];
    private const long EnteringLeadMilliseconds = 1_000;
    // The last announcement's capture time since the last arrival; 0 for none.
    private static long s_announcedAt;
    // ponytail: a zerg's untied spawns fill Unclaimed; full, it starts over (a member's late first heartbeat then waits for
    // their status or next spawn).
    private const int MaxUnclaimed = 4_096;

    // What a spawn, a heartbeat or a leave tells the scene (Journal): nothing new, a member of your party or force, one who
    // left.
    internal enum Tie : byte { None, Party, Force, Left }

    // Written in place (CollectionsMarshal), each packet the part it tells.
    private record struct Detail(string? Name, int Server, CharacterClass? Class, long Hp, long MaxHp, int Power, int Gear);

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
                ReadRows(packet, Party, sink, in source);
                break;
            case (0x02, 0x96) or (0x0a, 0x96) or (0x1b, 0x96) or (0x1d, 0x96) or (0x1e, 0x96):
                ReadRows(packet, Force, sink, in source);
                break;
            case (0x1b, 0x92):
                if (PacketPlayerGroupParser.TryParsePartyStatusMember(packet, out var partyMember, out var partyHp))
                    Rejoined(partyMember.EntityId, partyHp, Party, sink, in source);
                break;
            case (0x2b, 0x96):
                if (PacketPlayerGroupParser.TryParseForceStatusMember(packet, out var forceMember, out var forceHp))
                    Rejoined(forceMember.EntityId, forceHp, Force, sink, in source);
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
    // heartbeat (Unclaimed). Returns what the scene must learn, once per entity and map, the entity this spawn took their
    // character's tie from, gone (0: none; Journal, before their name; a stranger's spawn on a member's entity here: that
    // entity), and their party's number in your force (0: none).
    // ponytail: a pass over every known id per player spawn (tens, a few hundred in a long session); key them by id if a
    // zerg shows it.
    internal static (Tie Tie, int Gone, byte Party) Spawned(int entityId, ReadOnlySpan<byte> spawn, string nickname = "")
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

                // An entity a member was tied to here is no longer theirs once someone else spawns on it (the game gave it on:
                // they left your copy, a channel switch): gone, or their beats would place the stranger in your sight as them
                // (UHS, the group frame's keep, b126).
                foreach (var (member, here) in Here)
                {
                    if (here == entityId)
                    {
                        Here.Remove(member);
                        Places.Remove(member);
                        return (Tie.None, entityId, 0);
                    }
                }

                return default;
            }

            CharacterOf[entityId] = character;
            if (nickname.Length > 0)
            {
                ref var known = ref CollectionsMarshal.GetValueRefOrAddDefault(Details, character, out _);
                known.Name = nickname;
            }

            return Here.GetValueOrDefault(character) == entityId ? default : (tie, TieHere(character, entityId), Numbers.GetValueOrDefault(character));
        }
    }

    // What the scene must learn, as journal entries (so replays, playback and archives have it too): an entity no longer
    // their character's here, gone (a MemberPlace on map 0: counted no more, as one between maps), then a member of your
    // party or force on this map from now (slot as a row gave it, else 0; group 0), or one who left
    // (StateCodes.PlayerGroupLeft). Their party's number in your force (b124) comes as a force row, for a member of your
    // party too, who is in your force as well (their party row keeps them PartyMember). slot: the row's place in its party,
    // from the rows before a teleport (Enter); the group frame orders by it.
    internal static void Journal(IRuntimeObservationSink sink, in PacketObservationSource source, int entityId, Tie tie, string name, int gone = 0, byte party = 0, byte slot = 0)
    {
        if (gone > 0)
            sink.AppendMemberPlace(in source, gone, 0, 0, false);
        switch (tie)
        {
            case Tie.Party:
                sink.AppendPlayerGroupMember(in source, entityId, PlayerGroupMembership.Party(slot));
                if (party != 0)
                    sink.AppendPlayerGroupMember(in source, entityId, PlayerGroupMembership.Force(0, party, 0));
                break;
            case Tie.Force:
                sink.AppendPlayerGroupMember(in source, entityId, PlayerGroupMembership.Force(0, party, 0));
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

    // A map-change announcement (0x2136, PacketStateHandler.ParseState2136Packet) at this capture time: rows from a second
    // before it on name the entities of the map it announces (Entering, Arrived).
    internal static void Announced(long atMilliseconds)
    {
        if (Probing)
            return;

        lock (Gate)
        {
            s_announcedAt = atMilliseconds;
            Entering.RemoveAll(entry => entry.At < atMilliseconds - EnteringLeadMilliseconds);
        }
    }

    // An arrival (PacketStateHandler.ConfirmMapArrival, after the scene's own map change): one of a map the scene began since
    // the last arrival wipes the ties again, as that map can begin at the announcement while the old map's spawns still
    // come. One keeping the scene's map (a respawn, a teleport, a boss room) keeps them, as the scene keeps its entities: a
    // leave right after it is journaled with the leaver's entity (once recorded; the group frame kept that leaver 2 minutes).
    // Since build 126 one of a map the scene began also ties the members the rows sent before its teleport named on it
    // (Entering): each one's membership, name, server and class, journaled into the new map's scene, which began before them
    // (ConfirmMapArrival), so the group frame and the meter have them at once, as the game's party window does (the user,
    // 11 Dec 2026: "?" or no bar until each came into sight or was hit).
    // ponytail: an arrival keeping the map drops the rows (its scene goes on with them), and a map whose scope begins at its
    // announcement after its arrival (never recorded) gets none.
    internal static void Arrived(IRuntimeObservationSink sink, in PacketObservationSource source)
    {
        if (Probing)
            return;

        lock (Gate)
        {
            if (s_mapBegan)
            {
                Here.Clear();
                Unclaimed.Clear();
                Places.Clear();
                s_mapBegan = false;
                if (s_announcedAt > 0)
                    Enter(sink, in source);
            }

            Entering.Clear();
            s_announcedAt = 0;
        }
    }

    // Under Gate. The rows before the teleport: the last one per character names their entity here (Arrived). Not yours, nor
    // of one who left since (in neither group any more).
    // ponytail: your own row, read while your character isn't known (an overlay started mid-map, before its first 0x3336),
    // counts as a member's: the registry takes it for you by the name it remembers, else your 0x3336 49-55 ms later does.
    private static void Enter(IRuntimeObservationSink sink, in PacketObservationSource source)
    {
        Dictionary<long, (int Entity, byte Slot)> last = [];
        foreach (var (_, entity, character, slot) in Entering)
            last[character] = (entity, slot);

        foreach (var (character, (entity, slot)) in last)
        {
            if (character == s_own || !Party.Contains(character) && !Force.Contains(character))
                continue;

            CharacterOf[entity] = character;
            Journal(sink, in source, entity, Party.Contains(character) ? Tie.Party : Tie.Force, string.Empty, TieHere(character, entity),
                Numbers.GetValueOrDefault(character), slot);
            Name(sink, in source, entity, character);
        }
    }

    // Under Gate. The name, server and class the group packets gave a character (Details), for their entity here, after its
    // membership (so the scene's carried memory of server and name is written for a member); nothing while no name is known.
    private static void Name(IRuntimeObservationSink sink, in PacketObservationSource source, int entity, long character)
    {
        if (Details.TryGetValue(character, out var known) && !string.IsNullOrEmpty(known.Name))
            sink.AppendNickname(in source, entity, known.Name, characterClass: known.Class, originServerId: known.Server > 0 ? known.Server : null);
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

    // Your place, as the 0x3336 that journaled it (StateCodes.OwnPlace) gave it: for the instance warning (Positioned) and
    // the player history (OwnPlace).
    internal static void SetOwnPlace(uint map, uint instance)
    {
        if (Probing)
            return;

        lock (Gate)
            (s_ownMap, s_ownInstance) = (map, instance);
    }

    // Your map and copy as your last 0x3336 from the stream gave them, (0, 0) before one: a new copy of the same dungeon is
    // a new run (PlayerHistoryRecorder, the UI thread; b135).
    internal static (uint Map, uint Instance) OwnPlace
    {
        get
        {
            lock (Gate)
                return (s_ownMap, s_ownInstance);
        }
    }

    // Your entity on this map as the 0x3336 that names it gives it, in a force with your party's number (b124): a party row
    // and a force row with the number, as Journal gives a member of your party. The party row matters: an id of yours that
    // stops being you (a re-log, a row naming your character on the next map's id) is then PartyMember and stays in the
    // healer values; with a force row alone it would be ForceMember and drop out of them (InHealerGroup). Your lists give
    // your id a party row today too; GroupFrameTracker reads no 0x3336 rows.
    // ponytail: your number reaches a map with its 0x3336, which came 49-55 ms after the map's start in every recording
    // checked; one before it, or one without your character number (0 of 128), leaves you without a number there.
    internal static void OwnEntity(int entityId, IRuntimeObservationSink sink, in PacketObservationSource source)
    {
        if (Probing || entityId <= 0)
            return;

        lock (Gate)
        {
            var party = Numbers.GetValueOrDefault(s_own);
            if (party != 0)
                Journal(sink, in source, entityId, Tie.Party, string.Empty, 0, party);
        }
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

    // The group frame's last known HP and hover text (the UI thread, never holding the scene's lock, as MvpViewModel reads
    // CharacterNumberOf): what Details has for the character a spawn, a group row, a heartbeat or a status row tied this
    // entity to; default when none.
    internal static (long Hp, long MaxHp, int Power, int Gear) MemberOf(int entityId)
    {
        lock (Gate)
            return CharacterOf.TryGetValue(entityId, out var character) && Details.TryGetValue(character, out var known)
                ? (known.Hp, known.MaxHp, known.Power, known.Gear)
                : default;
    }

    // The meter's combat power and gear score from the heartbeats (the UI thread, as MemberOf): only while the character this
    // entity is tied to is of your party or force; default for anyone else, one who left too, whose spawn's then apply
    // (MainViewModel.PowerOf), as Details keeps a leaver's last values for the session.
    // ponytail: one who joins again shows the values of their last heartbeat before they left until their next one comes
    // (about 2 s); clear Power and Gear at the join if that ever shows.
    internal static (int Power, int Gear) MemberPowerOf(int entityId)
    {
        lock (Gate)
            return CharacterOf.TryGetValue(entityId, out var character) && (Party.Contains(character) || Force.Contains(character)) &&
                Details.TryGetValue(character, out var known)
                ? (known.Power, known.Gear)
                : default;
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
            (s_ownMap, s_ownInstance, s_warnedMap, s_warnedPower) = (0, 0, 0, false);
        }
    }

    // 0x0092: when its count says every row was read, your party is its rows; sent again ending in 3, who of it is missing
    // left. A list without your row is of a party you're not in.
    private static void ReadList(ReadOnlySpan<byte> packet, IRuntimeObservationSink sink, in PacketObservationSource source)
    {
        var read = new PacketGroupRow[PacketPlayerGroupParser.MaxForceMemberRows];
        var rows = read.AsSpan(0, PacketPlayerGroupParser.ReadMemberRows(packet, read));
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

            Joined(rows, Party, source.CaptureTimestampMilliseconds);
            s_party = party;
        }
    }

    private static void ReadRows(ReadOnlySpan<byte> packet, HashSet<long> group, IRuntimeObservationSink sink, in PacketObservationSource source)
    {
        var read = new PacketGroupRow[PacketPlayerGroupParser.MaxForceMemberRows];
        var rows = read.AsSpan(0, PacketPlayerGroupParser.ReadMemberRows(packet, read));
        var joinedParty = PacketPlayerGroupParser.ReadJoinParty(packet);
        lock (Gate)
        {
            Joined(rows, group, source.CaptureTimestampMilliseconds);
            if (group != Force)
                return;

            // A force row's party number, yours too and one not on your map (their spawn brings it): its block's, else
            // (0x0A96: a refill, a member moved, 11 Dec 2026) the number a block gave the party joined. A new one for a
            // member tied here goes to the scene at once, as a force row, when the row names an entity of theirs; a row
            // naming none (entity 0: off your map, as the user's mover was) leaves the entity they left here its number
            // (their fights here were in that party; the game reuses ids), and their spawn back brings the new one. The
            // same again (a roster re-sent) journals nothing.
            // ponytail: any entity named counts (a roster naming their next-map entity too): one who left your map and is
            // named on their new id before their spawn here would give the id they left the new number (never recorded);
            // journal only when the row names Here's entity if that shows.
            // ponytail: yours goes with your next 0x3336 (OwnEntity: a new map or a respawn): moved to another party, you
            // show your old number until then; keep your entity in OwnEntity and journal yours here (with a party row) if
            // that shows.
            foreach (var row in rows)
            {
                var (character, number, party) = (row.CharacterId, row.Party, row.PartyId);
                if (number != 0 && party != 0)
                    Parties[party] = number;
                var now = number != 0 ? number : Parties.GetValueOrDefault(joinedParty);
                if (now == 0 || !PetProgress.IsCharacter(character) || Numbers.GetValueOrDefault(character) == now)
                    continue;

                Numbers[character] = now;
                if (character != s_own && row.EntityId != 0 && Here.TryGetValue(character, out var entity))
                    sink.AppendPlayerGroupMember(in source, entity, PlayerGroupMembership.Force(0, now, 0));
            }
        }
    }

    // 0x1C92 and 0x2C96, a member's heartbeat [u64 character][u32][u32 map][u32 instance][u32][x, y, z]...: in the group,
    // but never back in it: they stopped at every recorded leave (22 of 22, 31 of 31). Their place goes to the scene for
    // their entity here when it changed (Places); 0x2C96's position is kept nowhere. Their combat power and gear score go to
    // Details (b126).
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
            // New to the group, or of it but not tied here (b126: one invited while in sight, whose spawn came before the rows
            // made them a member, sits in Unclaimed, and the rows' entity ties no one here): its entity on this map, tied
            // already (a spawn, a status row) or an untied spawn holding the id, is a member from now; your party's over your
            // force's. An untied spawn only by a beat on your map (any while yours isn't known): Unclaimed keeps spawns to the
            // map's end, so one seen here who left before they joined would claim theirs from elsewhere, an id the game may
            // have given someone in your sight since.
            if (character != s_own && !Left.Contains(character) && (group.Add(character) | !Here.ContainsKey(character)) && (group == Party || !Party.Contains(character)) &&
                (Here.TryGetValue(character, out var entity) || (s_ownMap == 0 || map == s_ownMap) && Unclaimed.Remove(character, out entity)))
            {
                CharacterOf[entity] = character;
                Here[character] = entity;
                Journal(sink, in source, entity, group == Party ? Tie.Party : Tie.Force, string.Empty, party: Numbers.GetValueOrDefault(character));
            }

            s_partyKnown |= group == Party;
            // Their combat power and gear score, when the beat ends as recorded (b126, Details: the group frame's hover text).
            if (TryReadPower(body, group == Party, out var power, out var gear))
            {
                ref var known = ref CollectionsMarshal.GetValueRefOrAddDefault(Details, character, out _);
                (known.Power, known.Gear) = (power, gear);
            }
            // Every recorded one ends so: another end is a game update's, which app.log tells, once.
            else if (body.Length >= 49 && !s_warnedPower)
            {
                s_warnedPower = true;
                CaptureLog.Write(CaptureLogLevel.Warning, $"A group member's heartbeat (0x{(group == Party ? "1c92" : "2c96")}) of {body.Length} bytes doesn't end as recorded: no combat power or gear score in the group frame (a game update?).");
            }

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

    // A heartbeat's gear score (the item level, u32 @44) and combat power: after the legion's name ([u8 n][text] @48), a u32
    // (the faction, 0 without a legion) and in 0x1C92 a byte, [CP][u32 0][u8] end it (b126: 87,471 beats of 22 recordings, 0
    // bytes left over). Anything else is none.
    private static bool TryReadPower(ReadOnlySpan<byte> body, bool party, out int power, out int gear)
    {
        (power, gear) = (0, 0);
        if (body.Length < 49)
            return false;

        var at = 49 + body[48] + sizeof(uint) + (party ? 1 : 0);
        if (at + 9 != body.Length)
            return false;

        (power, gear) = (BinaryPrimitives.ReadInt32LittleEndian(body[at..]), BinaryPrimitives.ReadInt32LittleEndian(body[44..]));
        return true;
    }

    // A party or force status row of a tied entity: a member again, and their entity on this map (a leave names it then).
    // Every row counts, not only a map's first as for the scene (PacketPlayerGroupState). Their membership isn't journaled:
    // the scene never drops a member on their map, and on later maps their spawn's tie or the map's first status row tells
    // it. Only an entity it takes their tie from is (gone): members gone to town send their town entity's rows (the only 3
    // ties that moved within a map in 14 recordings, Dec 2026); and a tie new here brings their party's number (b124), as a
    // force row: an entry's roster names everyone's next-map entity before that map begins (Joined; map changes keep
    // CharacterOf), so a status row can tie a member here before their spawn, which then journals nothing (1 of 36 member
    // entries in 4 force entries, rec#27). Since build 126 also the HP the row gives, kept per character (Details) for the
    // group frame's last known HP, and for an entity tied here only now the name, server and class Details has, before the
    // row's own membership and HP: such a member was "?" in the group frame and digits in the meter until their spawn (23 of
    // 43 first statuses before the spawn were of an entity tied already, none wrongly; 0 of 101 member ids came back for
    // someone else, 6 Nov-6 Dec 2026).
    // ponytail: an id the game gave someone else on a later map, or a member's id on another map (rows name those too: 32,
    // none seen on yours) that is someone else's on yours, would give that player here the member's name, and their row in
    // the group frame the member's combat power, until their spawn; never recorded. Name only while the character's last
    // heartbeat says your map (keep its map in Details) if that shows; not now, as at an arrival a member's status row can
    // come before their first heartbeat on the new map.
    private static void Rejoined(int entityId, PacketNpcHpPair hp, HashSet<long> group, IRuntimeObservationSink sink, in PacketObservationSource source)
    {
        lock (Gate)
        {
            if (!CharacterOf.TryGetValue(entityId, out var character) || character == s_own)
                return;

            Left.Remove(character);
            group.Add(character);
            ref var known = ref CollectionsMarshal.GetValueRefOrAddDefault(Details, character, out _);
            (known.Hp, known.MaxHp) = (hp.CurrentHp, hp.MaxHp);
            var tiedNow = Here.GetValueOrDefault(character) != entityId;
            var number = tiedNow ? Numbers.GetValueOrDefault(character) : (byte)0;
            Journal(sink, in source, entityId, Tie.None, string.Empty, TieHere(character, entityId));
            if (number != 0)
                sink.AppendPlayerGroupMember(in source, entityId, PlayerGroupMembership.Force(0, number, 0));
            if (tiedNow)
                Name(sink, in source, entityId, character);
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

    // ponytail: a party's end (0x2396) ends no number: in all 3 recorded its members' leaves (0x2296) came first, and a
    // moved member's next block or 0x0A96 replaces theirs.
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
                    Numbers.Remove(character);
                    break;
                // 0x1F93, of the party you were in (before any list: any party); your number goes with it.
                case 0x1f when body.Length == 9 && body[8] is (3 or 0x0a) && (s_party == 0 || BinaryPrimitives.ReadInt64LittleEndian(body) == s_party):
                    foreach (var member in Party)
                    {
                        if (!Force.Contains(member))
                            Leave(member, sink, in source);
                    }

                    Party.Clear();
                    Numbers.Remove(s_own);
                    break;
                // 0x2E96. Whose force it was isn't checked; no one while your party isn't known.
                case 0x2e when body.Length == 9 && body[8] == 8:
                    foreach (var member in Force)
                    {
                        if (s_partyKnown && !Party.Contains(member))
                            Leave(member, sink, in source);
                    }

                    Force.Clear();
                    Numbers.Clear();
                    Parties.Clear();
                    break;
            }
        }
    }

    // Under Gate. One who left (the four signals): marked, and the scene told with their entity here (0: none) and the name
    // their spawn or a group row gave; with neither, the scene never met them while the overlay ran.
    private static void Leave(long character, IRuntimeObservationSink sink, in PacketObservationSource source)
    {
        if (!Left.Add(character))
            return;

        var entity = Here.GetValueOrDefault(character);
        var name = Details.GetValueOrDefault(character).Name ?? string.Empty;
        if (entity > 0 || name.Length > 0)
            Journal(sink, in source, entity, Tie.Left, name);
    }

    // Under Gate. Members a group packet names: in that group, back if they had left, tied to their entity on your map; what
    // the row says of them kept (Details), and a row with an entity kept for the next map's arrival (Entering), as it may
    // name that map's entity.
    private static void Joined(ReadOnlySpan<PacketGroupRow> rows, HashSet<long> group, long at)
    {
        var from = (s_announcedAt > 0 ? s_announcedAt : at) - EnteringLeadMilliseconds;
        Entering.RemoveAll(entry => entry.At < from);
        foreach (var row in rows)
        {
            var character = row.CharacterId;
            if (!PetProgress.IsCharacter(character) || character == s_own)
                continue;

            group.Add(character);
            Left.Remove(character);
            if (row.Name.Length > 0)
            {
                ref var known = ref CollectionsMarshal.GetValueRefOrAddDefault(Details, character, out _);
                (known.Name, known.Server) = (row.Name, row.Server > 0 ? row.Server : known.Server);
                known.Class = PacketCharacterClassMapper.ToCharacterClass(row.ClassCode) ?? known.Class;
                // Off your map a row says HP 0 of 0: the last known stays.
                if (row.MaxHp > 0)
                    (known.Hp, known.MaxHp) = (row.Hp, row.MaxHp);
            }

            if (row.EntityId > 0)
            {
                CharacterOf[row.EntityId] = character;
                Entering.Add((at, row.EntityId, character, row.Slot));
            }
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

    private static bool Holds(ReadOnlySpan<PacketGroupRow> rows, long character)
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
        Numbers.Clear();
        Parties.Clear();
        Here.Clear();
        Unclaimed.Clear();
        Places.Clear();
        Details.Clear();
        Entering.Clear();
        s_announcedAt = 0;
        s_party = 0;
        s_partyKnown = false;
        s_mapBegan = true;
    }
}
