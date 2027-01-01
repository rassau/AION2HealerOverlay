using System.Runtime.InteropServices;
using Cloris.Aion2Flow.SceneRuntime.Model;

namespace Cloris.Aion2Flow.SceneRuntime.Identity;

public enum Faction : byte
{
    Unknown = 0,
    Light = 1,
    Dark = 2
}

// Side, Rank, CombatPower and GearScore as the player's latest spawn (0x4536) with them sent them (see
// StateCodes.PlayerIdentity), 0 until one did; yours from your own packets (0x5636, 0x3336; b133). Party: the party (1-4)
// of your force, from the latest force row naming this id with one (b124); 0 unknown; apart from GroupRelation: a row
// without one keeps it.
// ponytail: a number stays on the map it ended on (a leave, the force's end), as the leaver's membership does; a force
// formed anew on that map leaves the old one's leavers their old number there, and a member who was away at its roster
// and comes back with the same entity too (their spawn journals nothing then). A map that starts with no map scope and
// no combat yet keeps the whole registry (SceneSinkFactory's StartMapContext), the old ids' relations and numbers with
// it, as relations always did.
public readonly record struct PcMetadata(int EntityId, string Nickname, Faction Faction = Faction.Unknown, CharacterClass? CharacterClass = null, bool IsLocalPlayer = false, int? OriginServerId = null, string LegionName = "", PlayerGroupRelation GroupRelation = PlayerGroupRelation.Unknown,
    int Side = 0, int Rank = 0, int CombatPower = 0, byte Party = 0, int GearScore = 0)
{
    public bool HasNickname => !string.IsNullOrWhiteSpace(Nickname);
    public bool HasFaction => Faction != Faction.Unknown;
    public bool HasOriginServerId => OriginServerId is > 0;
    public bool HasLegionName => !string.IsNullOrWhiteSpace(LegionName);
    public bool HasGroupRelation => GroupRelation != PlayerGroupRelation.Unknown;
}

public readonly record struct PcMetadataEntry(int EntityId, PcMetadata Metadata);

public readonly record struct NpcCodeEntry(int InstanceId, int NpcCode);

public readonly record struct MapCodeEntry(uint InstanceId, uint MapCode);

internal readonly record struct PlayerIdentityProfileKey(int OriginServerId, string Nickname);

internal readonly record struct PlayerGroupProfileEntry(
    PlayerIdentityProfileKey Identity,
    PlayerGroupMembership Membership);

internal sealed class RuntimeMetadataContinuity(
    PcMetadata? localPlayer,
    PlayerIdentityProfileKey? localPlayerIdentity,
    PlayerGroupProfileEntry[] groupProfiles,
    bool localPlayerClaimedByIdAlone)
{
    private readonly PlayerGroupProfileEntry[] _groupProfiles = groupProfiles;

    public PcMetadata? LocalPlayer { get; } = localPlayer;
    public PlayerIdentityProfileKey? LocalPlayerIdentity { get; } = localPlayerIdentity;
    // The player is the next map's id, which a claim by id alone gave before the map ended.
    public bool LocalPlayerClaimedByIdAlone { get; } = localPlayerClaimedByIdAlone;
    public ReadOnlySpan<PlayerGroupProfileEntry> GroupProfiles => _groupProfiles;
}

public sealed class RuntimeMetadataRegistry
{
    private readonly Dictionary<int, PcMetadata> _pcMetadataByEntityId = [];
    private readonly Dictionary<int, PlayerGroupMembership> _partyMembershipByEntityId = [];
    private readonly Dictionary<int, PlayerGroupMembership> _forceMembershipByEntityId = [];
    private readonly Dictionary<PlayerIdentityProfileKey, PlayerGroupMembership> _profileMembershipByKey = [];
    // Who left your party or force on this map (StateCodes.PlayerGroupLeft): still members here, for this map's fights and
    // the meter (the user's wish, 3 Dec 2026); their server and name are carried to no later map, nor applied to them or
    // written back from them here, until a group packet names them a member again (UpsertPlayerGroupMembershipCore).
    private readonly HashSet<int> _leftGroupEntityIds = [];
    private readonly Dictionary<int, int> _npcCodesByInstanceId = [];
    private readonly Dictionary<uint, uint> _mapCodesByInstanceId = [];
    // Whom each player fought (ObserveFight). The registry is the map's (a new map gets a new one, ids change), so it holds
    // through meter resets and is gone with the map.
    private readonly Dictionary<int, HashSet<int>> _fights = [];
    private int[] _pcEntityIds = [];
    private int _localPlayerEntityId;
    private int _nextLocalPlayerEntityId;
    // The player as a claim by their id alone made them (0x4a36, 0x0138, or the next map's id CreateContinuity moved the mark
    // to), until a claim with a name (0x3336): their name and server are a guess, and a packet naming that id names them.
    private int _idClaimedPlayerEntityId;
    // The id the game's own-character packet (0x3336) named in this map: a claim by id alone for it, which a new connection
    // sends again (the capture keeps its last id per connection), doesn't make that name a guess again.
    private int _ownPacketPlayerEntityId;
    private PlayerIdentityProfileKey? _localPlayerIdentity;
    private long _revision;
    private long _groupRevision;

    public RuntimeMetadataRegistry()
    {
    }

    internal RuntimeMetadataRegistry(RuntimeMetadataContinuity continuity)
    {
        ArgumentNullException.ThrowIfNull(continuity);

        _localPlayerIdentity = continuity.LocalPlayerIdentity;
        foreach (var profile in continuity.GroupProfiles)
            _profileMembershipByKey[profile.Identity] = profile.Membership;

        if (continuity.LocalPlayer is not { } localPlayer)
            return;

        UpsertPcMetadata(
            localPlayer.EntityId,
            localPlayer.Nickname,
            localPlayer.Faction,
            localPlayer.CharacterClass,
            isLocalPlayer: true,
            originServerId: localPlayer.OriginServerId,
            legionName: localPlayer.LegionName);
        // The next map's id a claim gave is claimed here too; the map before's own id, carried without one, may be someone
        // else's in this map. Neither was named by this map's 0x3336.
        _idClaimedPlayerEntityId = continuity.LocalPlayerClaimedByIdAlone ? localPlayer.EntityId : 0;
        _ownPacketPlayerEntityId = 0;
    }

    public IReadOnlyDictionary<int, PcMetadata> PcMetadataByEntityId => _pcMetadataByEntityId;
    // The players' ids, for the UI to go through: the frame hands it this registry, which boss scenes (capture thread) and
    // archives (pool thread) apply the journal to meanwhile. Replaced, never changed, when one comes, so going through it
    // never meets an id being added, as going through the dictionary would ("Collection was modified").
    // ponytail: copies every id per new player, fine for the few thousand a map sees; an append-only array if it isn't.
    public ReadOnlySpan<int> PcEntityIds => Volatile.Read(ref _pcEntityIds);
    public IReadOnlyDictionary<int, int> NpcCodesByInstanceId => _npcCodesByInstanceId;
    public IReadOnlyDictionary<uint, uint> MapCodesByInstanceId => _mapCodesByInstanceId;
    public int LocalPlayerEntityId => _localPlayerEntityId;

    // This map's own-character packet (0x3336) named the player's id: their server and name are the game's for it, not
    // carried from the map before, claimed by the id alone or remembered from an earlier session.
    public bool LocalPlayerNamedByOwnPacket => _localPlayerEntityId > 0 && _ownPacketPlayerEntityId == _localPlayerEntityId;

    // Who the player is (server and name): set by the game's own-character packet (0x3336), by a packet naming the player's id
    // before or after a claim by that id alone (0x4a36, 0x0138), or remembered.
    public (int OriginServerId, string Nickname)? LocalPlayerIdentity =>
        _localPlayerIdentity is { } identity ? (identity.OriginServerId, identity.Nickname) : null;
    public long Revision => _revision;

    // Goes up whenever who is you or of your group changes: a player's IsLocalPlayer or group relation, the player's id, a
    // left mark. Names, servers and NPC codes (Revision, several a second in a crowd) don't move it: who counts (UHS,
    // GroupPresence) follows this.
    public long GroupRevision => _groupRevision;

    // Your party's and your force's members as their relations have them now, those who left too (IsLeftGroup): whose
    // missing HP counts (GroupPresence), every party of a force in its own rows (the user's wish, 10 Dec 2026: UHS and
    // recovery time per party, build 124, as 1.0.122 counted them; 1.0.123 took only your own party of it). The healer
    // values stay you and your party's (MainViewModel.InHealerGroup). A relation is only ever given to an id with a
    // membership, so the memberships are all there is to go through.
    public void CopyGroupMembers(HashSet<int> into)
    {
        foreach (var entityId in _partyMembershipByEntityId.Keys)
            Add(entityId);
        foreach (var entityId in _forceMembershipByEntityId.Keys)
            Add(entityId);

        void Add(int entityId)
        {
            if (_pcMetadataByEntityId.TryGetValue(entityId, out var metadata) && metadata.GroupRelation is PlayerGroupRelation.PartyMember or PlayerGroupRelation.ForceMember)
                into.Add(entityId);
        }
    }

    // Left your party or force on this map (MarkPlayerGroupLeft), until a group packet names them a member again.
    public bool IsLeftGroup(int entityId) => _leftGroupEntityIds.Contains(entityId);

    // A player's spawn on this map carried a side (PcMetadata.Side), so it is a PvP area (WorkflowTriggerTracker.IsPvpArea);
    // your own character never carries one. The registry is the map's, so the next map starts without. Only ever turns on:
    // a bool written where the journal is applied and read on the UI thread, no lock needed.
    // ponytail: an overlay started inside a PvP area that saw no combat there keeps this registry on the next map
    // (SceneSinkFactory's StartMapContext), so the flag too, for that one map; keep the map id with it if that ever bites.
    public bool SidesSeen { get; private set; }

    public bool UpsertPcMetadata(int entityId, string nickname, Faction faction = Faction.Unknown, CharacterClass? characterClass = null, bool isLocalPlayer = false, int? originServerId = null, string legionName = "",
        int side = 0, int rank = 0, int combatPower = 0, int gearScore = 0)
    {
        if (entityId <= 0)
            return false;

        nickname ??= string.Empty;
        legionName ??= string.Empty;
        var claimedByIdAlone = isLocalPlayer && string.IsNullOrWhiteSpace(nickname) && originServerId is null;
        // A claim by id alone (0x4a36, 0x0138) for another id while the scene has its player: the next map's id, sent on that
        // map's own connection before the packets that end this one. This scene keeps its player; the next one starts with
        // the id (CreateContinuity), and that map's 0x3336 names it.
        // ponytail: one that lands after the boundary waits for that map's 0x3336, which came right after the map's start in
        // every recording; take it after a few seconds if one ever doesn't come.
        if (claimedByIdAlone && _localPlayerEntityId > 0 && entityId != _localPlayerEntityId)
        {
            _nextLocalPlayerEntityId = entityId;
            return false;
        }

        if (isLocalPlayer)
        {
            if (!claimedByIdAlone)
                _ownPacketPlayerEntityId = entityId;
            _idClaimedPlayerEntityId = claimedByIdAlone && entityId != _ownPacketPlayerEntityId ? entityId : 0;
        }

        var exists = _pcMetadataByEntityId.TryGetValue(entityId, out var existing);
        var incomingClass = characterClass is CharacterClass.None ? null : characterClass;
        var resolvedNickname = !string.IsNullOrWhiteSpace(nickname)
            ? nickname
            : exists
                ? existing.Nickname
                : string.Empty;
        var resolvedFaction = faction != Faction.Unknown
            ? faction
            : exists
                ? existing.Faction
                : Faction.Unknown;
        var resolvedClass = incomingClass ?? (exists ? existing.CharacterClass : null);
        var resolvedOriginServerId = originServerId is > 0 ? originServerId : exists ? existing.OriginServerId : null;
        // The player known only by their id (0x4a36, the overlay started after the own-character packet went by): by the
        // server and name the game last gave them, remembered from an earlier session, until a packet names that id.
        if (isLocalPlayer && string.IsNullOrWhiteSpace(resolvedNickname) && resolvedOriginServerId is null && _localPlayerIdentity is { } remembered)
            (resolvedNickname, resolvedOriginServerId) = (remembered.Nickname, remembered.OriginServerId);
        // Such a guess, or the map before's server and name on the next map's id, goes as a whole: a packet with another
        // server or name for the player (0x2933 sends the server alone) leaves only what it says, not a mix of both.
        if (entityId == _idClaimedPlayerEntityId &&
            (originServerId is > 0 && existing.OriginServerId is > 0 && originServerId != existing.OriginServerId ||
             !string.IsNullOrWhiteSpace(nickname) && existing.HasNickname && nickname != existing.Nickname))
            (resolvedNickname, resolvedOriginServerId) = (nickname, originServerId is > 0 ? originServerId : null);
        var resolvedLegionName = !string.IsNullOrWhiteSpace(legionName) ? legionName : exists ? existing.LegionName : string.Empty;
        var hasIdentityProfile = TryCreateIdentityProfile(
            resolvedOriginServerId,
            resolvedNickname,
            out var identityProfile);
        var isKnownLocalIdentity = hasIdentityProfile &&
                                   _localPlayerIdentity is { } localIdentity &&
                                   localIdentity == identityProfile;
        // "You" named as someone other than the player the overlay knows (or as anyone, when it knows none): the map before's
        // id, carried over (CreateContinuity), is someone else's here. Not the id a claim by id alone made the player: a
        // packet naming that id names the player (their own kill message, 0x048D), who goes by that name from then on.
        var supersedesStaleLocalBinding = exists &&
                                          existing.IsLocalPlayer &&
                                          !isLocalPlayer &&
                                          hasIdentityProfile &&
                                          entityId != _idClaimedPlayerEntityId &&
                                          (_localPlayerIdentity is not { } persistedIdentity ||
                                           persistedIdentity != identityProfile);
        var resolvedIsLocalPlayer = isLocalPlayer ||
                                    isKnownLocalIdentity ||
                                    exists && existing.IsLocalPlayer && !supersedesStaleLocalBinding;
        var changed = false;
        var recalculateGroupRelations = false;

        if (resolvedIsLocalPlayer && hasIdentityProfile)
            changed |= SetLocalPlayerIdentity(identityProfile);

        if (resolvedIsLocalPlayer)
        {
            List<int>? previousLocalEntityIds = null;
            foreach (var (candidateId, candidate) in _pcMetadataByEntityId)
            {
                if (candidateId == entityId || !candidate.IsLocalPlayer)
                    continue;

                previousLocalEntityIds ??= [];
                previousLocalEntityIds.Add(candidateId);
            }

            if (previousLocalEntityIds is not null)
            {
                for (var i = 0; i < previousLocalEntityIds.Count; i++)
                {
                    var previousLocalEntityId = previousLocalEntityIds[i];
                    _pcMetadataByEntityId[previousLocalEntityId] = _pcMetadataByEntityId[previousLocalEntityId] with { IsLocalPlayer = false };
                }

                changed = true;
                _groupRevision++;
            }

            if (_localPlayerEntityId != entityId)
            {
                _localPlayerEntityId = entityId;
                _nextLocalPlayerEntityId = 0;
                recalculateGroupRelations = true;
                _groupRevision++;
            }
        }
        else if (supersedesStaleLocalBinding && _localPlayerEntityId == entityId)
        {
            _localPlayerEntityId = 0;
            recalculateGroupRelations = true;
            _groupRevision++;
        }

        // Named as another player than before, and not you: the group rows on the id go, and the new one's own profile
        // decides (ApplyProfileGroupMembership). A stranger on the map before's own id, carried over, kept your own list
        // row's membership (a member's relation once the 0x3336 named you on a new id), and their server and name were
        // carried to later maps as a member's. By name alone: until build 168 a spawn could give another server than the rows
        // (MarkPlayerGroupLeft). An id that only stops being you keeps them: the meter's party and force views show your
        // earlier id through them.
        // ponytail: a member's spawn journals their tie (GroupLeaves) just before their name, so on an id the registry knew
        // under another name (no such rename in 69 recordings) that tie goes too, and comes back only through their (server,
        // name) profile, or their next group row when the spawn's server differs from the rows'; re-apply the spawn's tie
        // after its name if that shows.
        var namedAsAnother = !resolvedIsLocalPlayer && exists && existing.HasNickname && !string.IsNullOrWhiteSpace(resolvedNickname) &&
                             !string.Equals(resolvedNickname, existing.Nickname, StringComparison.Ordinal);
        if (namedAsAnother)
        {
            _partyMembershipByEntityId.Remove(entityId);
            _forceMembershipByEntityId.Remove(entityId);
        }

        ref var current = ref CollectionsMarshal.GetValueRefOrAddDefault(_pcMetadataByEntityId, entityId, out var existed);
        var resolvedGroupRelation = resolvedIsLocalPlayer || namedAsAnother
            ? PlayerGroupRelation.Unknown
            : exists
                ? existing.GroupRelation
                : PlayerGroupRelation.Unknown;
        // Only a spawn sends them (combat power and gear score your own packets too); the other identity packets (0 for each)
        // leave the spawn's. The party number goes with the group rows of an id named as another player.
        var next = new PcMetadata(entityId, resolvedNickname, resolvedFaction, resolvedClass, resolvedIsLocalPlayer, resolvedOriginServerId, resolvedLegionName, resolvedGroupRelation,
            side > 0 ? side : existing.Side, rank > 0 ? rank : existing.Rank, combatPower > 0 ? combatPower : existing.CombatPower, namedAsAnother ? (byte)0 : existing.Party,
            gearScore > 0 ? gearScore : existing.GearScore);
        if (!exists || !current.Equals(next))
        {
            if (exists ? current.IsLocalPlayer != next.IsLocalPlayer || current.GroupRelation != next.GroupRelation : next.IsLocalPlayer || next.HasGroupRelation)
                _groupRevision++;
            current = next;
            changed = true;
        }

        if (side > 0)
            SidesSeen = true;

        if (!existed)
            Volatile.Write(ref _pcEntityIds, [.. _pcEntityIds, entityId]);

        if (hasIdentityProfile)
        {
            // One who left your group on this map: their server and name aren't applied to them nor carried on from them
            // (MarkPlayerGroupLeft).
            if (_leftGroupEntityIds.Contains(entityId))
                _profileMembershipByKey.Remove(identityProfile);
            else
            {
                changed |= ApplyProfileGroupMembership(entityId, identityProfile);
                changed |= PersistEntityGroupProfile(entityId, identityProfile);
            }
        }

        if (recalculateGroupRelations)
            changed |= RecalculateGroupRelations();

        if (changed)
            _revision++;
        return changed;
    }

    // Your combat power (a gear score too, should one come) by your id alone (0x5636, b133; StateCodes.IsOwnPowerOnly): for
    // the player this scene has, nothing else and no claim. A late one on the map before's connection, for its old id, is
    // dropped: the next 0x3336 brings the value along.
    internal bool SetLocalPlayerPower(int entityId, int combatPower, int gearScore)
    {
        if (entityId != _localPlayerEntityId || !_pcMetadataByEntityId.TryGetValue(entityId, out var player))
            return false;

        var next = player with { CombatPower = combatPower > 0 ? combatPower : player.CombatPower, GearScore = gearScore > 0 ? gearScore : player.GearScore };
        if (next == player)
            return false;

        _pcMetadataByEntityId[entityId] = next;
        _revision++;
        return true;
    }

    public bool UpsertPlayerGroupMembership(int entityId, PlayerGroupMembership membership)
    {
        if (entityId <= 0 || !membership.IsKnown)
            return false;

        var changed = UpsertPlayerGroupMembershipCore(entityId, membership);
        // A force row's party number (b124), apart from the kind: a row without one (status, a tie, a party row) keeps it. Only
        // here, never in UpsertPlayerGroupMembershipCore, which carried profiles go through: GroupLeaves carries numbers.
        if (membership is { Kind: PlayerGroupKind.Force, SubPartyIndex: > 0 } &&
            _pcMetadataByEntityId.TryGetValue(entityId, out var player) && player.Party != membership.SubPartyIndex)
        {
            _pcMetadataByEntityId[entityId] = player with { Party = membership.SubPartyIndex };
            changed = true;
        }

        if (_pcMetadataByEntityId.TryGetValue(entityId, out var metadata) &&
            TryCreateIdentityProfile(metadata.OriginServerId, metadata.Nickname, out var identityProfile))
        {
            changed |= UpsertProfileMembership(identityProfile, membership);
        }

        if (changed)
            _revision++;
        return changed;
    }

    public bool UpsertPlayerGroupProfile(int originServerId, string nickname, PlayerGroupMembership membership)
    {
        if (originServerId <= 0 || string.IsNullOrWhiteSpace(nickname) || !membership.IsKnown)
            return false;

        var key = new PlayerIdentityProfileKey(originServerId, nickname);
        var changed = false;
        changed |= UpsertProfileMembership(key, membership);
        var effectiveMembership = _profileMembershipByKey[key];

        List<int>? matchingEntityIds = null;
        foreach (var (entityId, metadata) in _pcMetadataByEntityId)
        {
            if (metadata.OriginServerId == originServerId && string.Equals(metadata.Nickname, nickname, StringComparison.Ordinal))
            {
                matchingEntityIds ??= [];
                matchingEntityIds.Add(entityId);
            }
        }

        if (matchingEntityIds is not null)
        {
            for (var i = 0; i < matchingEntityIds.Count; i++)
                changed |= UpsertPlayerGroupMembershipCore(matchingEntityIds[i], effectiveMembership);
        }

        if (changed)
            _revision++;
        return changed;
    }

    // One who left your party or force, entity 0 for one the capture didn't know on this map: still a member here, but their
    // server and name go from the memory carried to later maps, every server's (until build 168 a spawn's was misread at times:
    // for 5 of 103 players, 6-29 Nov 2026), and whoever goes by that name here is marked too, so a later identity packet of
    // theirs here writes it back no more. The name as their spawn gave it, else this entity's. One of that name on another
    // server who's still a member is tied again at their next spawn (GroupLeaves, by character id) or status row.
    public void MarkPlayerGroupLeft(int entityId, string nickname)
    {
        // Never you: before your own-character packet, your party's rows can take you for one of them (GroupLeaves).
        if (entityId > 0 && entityId == _localPlayerEntityId)
            return;

        if (entityId > 0)
        {
            if (_leftGroupEntityIds.Add(entityId))
                _groupRevision++;
            if (string.IsNullOrWhiteSpace(nickname) && _pcMetadataByEntityId.TryGetValue(entityId, out var metadata))
                nickname = metadata.Nickname;
        }

        if (string.IsNullOrWhiteSpace(nickname))
            return;

        foreach (var (id, metadata) in _pcMetadataByEntityId)
        {
            if (id != _localPlayerEntityId && metadata.Nickname == nickname && _leftGroupEntityIds.Add(id))
                _groupRevision++;
        }

        foreach (var key in _profileMembershipByKey.Keys)
        {
            if (key.Nickname == nickname)
                _profileMembershipByKey.Remove(key);
        }
    }

    public bool UpsertNpcCode(int instanceId, int npcCode)
    {
        if (instanceId <= 0 || npcCode <= 0)
            return false;

        ref var current = ref CollectionsMarshal.GetValueRefOrAddDefault(_npcCodesByInstanceId, instanceId, out var exists);
        if (exists && current == npcCode)
            return false;

        current = npcCode;
        _revision++;
        return true;
    }

    public bool UpsertMapCode(uint mapInstanceId, uint mapCode)
    {
        if (mapInstanceId == 0 || mapCode == 0)
            return false;

        ref var current = ref CollectionsMarshal.GetValueRefOrAddDefault(_mapCodesByInstanceId, mapInstanceId, out var exists);
        if (exists && current == mapCode)
            return false;

        current = mapCode;
        _revision++;
        return true;
    }

    public bool TryGetPcMetadata(int entityId, out PcMetadata metadata) =>
        _pcMetadataByEntityId.TryGetValue(entityId, out metadata);

    public bool TryGetNpcCode(int instanceId, out int npcCode) =>
        _npcCodesByInstanceId.TryGetValue(instanceId, out npcCode);

    public bool TryGetMapCode(uint mapInstanceId, out uint mapCode) =>
        _mapCodesByInstanceId.TryGetValue(mapInstanceId, out mapCode);

    // A hit between two players the game data calls damage, by the players themselves (not their summons), either way.
    public void ObserveFight(int playerEntityId, int otherPlayerEntityId)
    {
        AddFight(playerEntityId, otherPlayerEntityId);
        AddFight(otherPlayerEntityId, playerEntityId);
    }

    private void AddFight(int playerEntityId, int otherPlayerEntityId)
    {
        ref var fought = ref CollectionsMarshal.GetValueRefOrAddDefault(_fights, playerEntityId, out _);
        (fought ??= []).Add(otherPlayerEntityId);
    }

    // A player, not you and not of your party or force, who fought you or one of them on this map (ObserveFight): the other
    // side whatever their faction (in battlefields the other side carries yours). Party and force as the registry has them
    // when asked: one who joins counts from then on, one who left still counts on the map they left (the registry never
    // drops a member there).
    public bool IsHostile(int playerEntityId)
    {
        if (playerEntityId == _localPlayerEntityId || !_pcMetadataByEntityId.TryGetValue(playerEntityId, out var player) || player.HasGroupRelation ||
            !_fights.TryGetValue(playerEntityId, out var fought))
            return false;

        foreach (var other in fought)
        {
            if (other == _localPlayerEntityId || _pcMetadataByEntityId.TryGetValue(other, out var metadata) && metadata.HasGroupRelation)
                return true;
        }

        return false;
    }

    // Your side in a PvP area (the spawns' side byte, PcMetadata.Side), 0 while unknown and elsewhere. From the first of: a
    // party or force member's side; the side most players of your server are on (your 0x3336's server, also remembered from
    // an earlier session; a spawn's server is its identity block's, which goes with the side), at least two agreeing, as
    // the server-only identity scan misread 4 ids elsewhere; the other side from one who fought you or your group
    // (IsHostile). So learned (e106), 0 of 4,673 time-ordered spawns in 5 PvP-area recordings went to the wrong side: the
    // 74 players who fought the user were all of the other side, the 20 group members all of the user's, and a player of
    // the user's server spawned 0.0-0.4 s after each of the 10 map arrivals.
    // ponytail: a pass over the map's players per read; cache it by Revision (and the fights) if a zerg ever shows it.
    public int LocalPlayerSide()
    {
        var server = _localPlayerIdentity?.OriginServerId ?? 0;
        Span<int> votes = stackalloc int[3];
        foreach (var (entityId, player) in _pcMetadataByEntityId)
        {
            if (player.Side is not (1 or 2) || entityId == _localPlayerEntityId)
                continue;

            if (player.HasGroupRelation)
                return player.Side;
            if (server > 0 && player.OriginServerId == server)
                votes[player.Side]++;
        }

        if (votes[1] != votes[2] && Math.Max(votes[1], votes[2]) >= 2)
            return votes[1] > votes[2] ? 1 : 2;

        foreach (var (entityId, player) in _pcMetadataByEntityId)
        {
            if (player.Side is 1 or 2 && IsHostile(entityId))
                return 3 - player.Side;
        }

        return 0;
    }

    internal RuntimeMetadataContinuity CreateContinuity()
    {
        PcMetadata? localPlayer = null;
        if (_localPlayerEntityId > 0 &&
            _pcMetadataByEntityId.TryGetValue(_localPlayerEntityId, out var currentLocalPlayer) &&
            currentLocalPlayer.IsLocalPlayer)
        {
            localPlayer = currentLocalPlayer;
        }
        else
        {
            foreach (var metadata in _pcMetadataByEntityId.Values)
            {
                if (metadata.IsLocalPlayer)
                {
                    localPlayer = metadata;
                    break;
                }
            }
        }

        // The next map's id gets the name, server and faction, which that map's 0x3336 sends again; not the class, which it
        // never sends, nor the legion, which it sends only when there is one (a packet without one keeps the old): after a
        // character switch the id is another character's.
        if (localPlayer is { } player && _nextLocalPlayerEntityId > 0)
            localPlayer = player with { EntityId = _nextLocalPlayerEntityId, CharacterClass = null, LegionName = string.Empty };

        var groupProfiles = new PlayerGroupProfileEntry[_profileMembershipByKey.Count];
        var index = 0;
        foreach (var (identity, membership) in _profileMembershipByKey)
            groupProfiles[index++] = new PlayerGroupProfileEntry(identity, membership);

        return new RuntimeMetadataContinuity(localPlayer, _localPlayerIdentity, groupProfiles, localPlayer is not null && _nextLocalPlayerEntityId > 0);
    }

    public void Clear()
    {
        if (_pcMetadataByEntityId.Count == 0 &&
            _partyMembershipByEntityId.Count == 0 &&
            _forceMembershipByEntityId.Count == 0 &&
            _profileMembershipByKey.Count == 0 &&
            _leftGroupEntityIds.Count == 0 &&
            _npcCodesByInstanceId.Count == 0 &&
            _mapCodesByInstanceId.Count == 0 &&
            _fights.Count == 0 &&
            _localPlayerIdentity is null)
            return;

        _pcMetadataByEntityId.Clear();
        _partyMembershipByEntityId.Clear();
        _forceMembershipByEntityId.Clear();
        _profileMembershipByKey.Clear();
        _leftGroupEntityIds.Clear();
        _npcCodesByInstanceId.Clear();
        _mapCodesByInstanceId.Clear();
        _fights.Clear();
        Volatile.Write(ref _pcEntityIds, []);
        _localPlayerEntityId = 0;
        _nextLocalPlayerEntityId = 0;
        _idClaimedPlayerEntityId = 0;
        _ownPacketPlayerEntityId = 0;
        _localPlayerIdentity = null;
        SidesSeen = false;
        _revision++;
        _groupRevision++;
    }

    // The player's own character as the app remembers it (server and name): until the game's own-character packet (0x3336,
    // sent only at login and on a map change), or a packet naming the id that a claim by id alone (0x4a36, 0x0138) points at,
    // says otherwise, a player turning up under this server and name is the player; the game names everyone in sight every
    // few seconds, the player too. Without it an overlay started in the middle of a session didn't know the player: the
    // group frame stayed empty and the meter had no "you".
    public bool RememberLocalPlayerIdentity(int originServerId, string nickname)
    {
        if (_localPlayerIdentity is not null || !TryCreateIdentityProfile(originServerId, nickname, out var identity))
            return false;

        _localPlayerIdentity = identity;
        var seen = 0;
        foreach (var (entityId, metadata) in _pcMetadataByEntityId)
        {
            if (metadata.OriginServerId == originServerId && metadata.Nickname == nickname)
            {
                seen = entityId;
                break;
            }
        }

        return seen > 0 && UpsertPcMetadata(seen, nickname, originServerId: originServerId);
    }

    private bool SetLocalPlayerIdentity(in PlayerIdentityProfileKey identity)
    {
        if (_localPlayerIdentity is { } currentIdentity && currentIdentity == identity)
            return false;

        var hadPreviousIdentity = _localPlayerIdentity is not null;
        _localPlayerIdentity = identity;
        if (hadPreviousIdentity)
            _profileMembershipByKey.Clear();

        return true;
    }

    private bool UpsertProfileMembership(
        in PlayerIdentityProfileKey identity,
        in PlayerGroupMembership membership)
    {
        ref var current = ref CollectionsMarshal.GetValueRefOrAddDefault(
            _profileMembershipByKey,
            identity,
            out var exists);
        var effectiveMembership = exists
            ? ResolveProfileMembership(current, membership)
            : membership;
        if (exists && current.Equals(effectiveMembership))
            return false;

        current = effectiveMembership;
        return true;
    }

    private bool PersistEntityGroupProfile(int entityId, in PlayerIdentityProfileKey identity)
    {
        if (_partyMembershipByEntityId.TryGetValue(entityId, out var partyMembership))
            return UpsertProfileMembership(identity, partyMembership);

        return _forceMembershipByEntityId.TryGetValue(entityId, out var forceMembership) &&
               UpsertProfileMembership(identity, forceMembership);
    }

    private static bool TryCreateIdentityProfile(
        int? originServerId,
        string nickname,
        out PlayerIdentityProfileKey identity)
    {
        if (originServerId is > 0 && !string.IsNullOrWhiteSpace(nickname))
        {
            identity = new PlayerIdentityProfileKey(originServerId.Value, nickname);
            return true;
        }

        identity = default;
        return false;
    }

    private bool UpsertPlayerGroupMembershipCore(int entityId, in PlayerGroupMembership membership)
    {
        if (entityId <= 0 || !membership.IsKnown)
            return false;

        // A group packet naming them a member (a row, a profile, status, a tie): back in your group (MarkPlayerGroupLeft).
        if (_leftGroupEntityIds.Remove(entityId))
            _groupRevision++;
        var changed = membership.Kind switch
        {
            PlayerGroupKind.Party => UpsertMembership(_partyMembershipByEntityId, entityId, membership),
            PlayerGroupKind.Force => UpsertMembership(_forceMembershipByEntityId, entityId, membership),
            _ => false
        };

        changed |= ApplyCurrentGroupRelation(entityId);
        return changed;
    }

    private static bool UpsertMembership(Dictionary<int, PlayerGroupMembership> memberships, int entityId, in PlayerGroupMembership membership)
    {
        ref var current = ref CollectionsMarshal.GetValueRefOrAddDefault(memberships, entityId, out var exists);
        if (exists && current.Equals(membership))
            return false;

        current = membership;
        return true;
    }

    private static PlayerGroupMembership ResolveProfileMembership(in PlayerGroupMembership current, in PlayerGroupMembership incoming)
    {
        // Party profiles carry narrower membership than force roster profiles for the same player identity.
        if (current.Kind == PlayerGroupKind.Party && incoming.Kind == PlayerGroupKind.Force)
            return current;

        return incoming;
    }

    private bool ApplyProfileGroupMembership(int entityId, in PlayerIdentityProfileKey identity)
    {
        return _profileMembershipByKey.TryGetValue(identity, out var membership) &&
               UpsertPlayerGroupMembershipCore(entityId, membership);
    }

    private bool ApplyCurrentGroupRelation(int entityId)
    {
        if (entityId == _localPlayerEntityId)
            return SetGroupRelation(entityId, PlayerGroupRelation.Unknown);

        if (_partyMembershipByEntityId.ContainsKey(entityId))
            return SetGroupRelation(entityId, PlayerGroupRelation.PartyMember);

        // Any force row makes ForceMember, a party row PartyMember first (b123: party rows named every member of your party
        // and no one else in 13 force scenes). Since build 124 no force row carries a group (GroupId 0: the party id's high
        // half the game sent was one value for every party and force) and numbers live apart (PcMetadata.Party), so your own
        // force row decides no one else's relation.
        return _forceMembershipByEntityId.ContainsKey(entityId) && SetGroupRelation(entityId, PlayerGroupRelation.ForceMember);
    }

    private bool RecalculateGroupRelations()
    {
        var changed = false;
        foreach (var entityId in _partyMembershipByEntityId.Keys)
            changed |= ApplyCurrentGroupRelation(entityId);

        foreach (var entityId in _forceMembershipByEntityId.Keys)
            changed |= ApplyCurrentGroupRelation(entityId);

        return changed;
    }

    private bool SetGroupRelation(int entityId, PlayerGroupRelation relation)
    {
        if (entityId <= 0)
            return false;

        ref var metadata = ref CollectionsMarshal.GetValueRefOrAddDefault(_pcMetadataByEntityId, entityId, out var exists);
        var next = exists
            ? metadata with { GroupRelation = relation }
            : new PcMetadata(entityId, string.Empty, GroupRelation: relation);
        if (exists && metadata.Equals(next))
            return false;

        if (metadata.GroupRelation != relation)
            _groupRevision++;
        metadata = next;
        if (!exists)
            Volatile.Write(ref _pcEntityIds, [.. _pcEntityIds, entityId]);
        return true;
    }
}

public readonly struct SceneIdentityScope
{
    private static readonly PcMetadataEntry[] EmptyPcMetadata = [];
    private static readonly NpcCodeEntry[] EmptyNpcCodes = [];
    private static readonly MapCodeEntry[] EmptyMapCodes = [];

    private readonly PcMetadataEntry[]? _pcMetadata;
    private readonly NpcCodeEntry[]? _npcCodes;
    private readonly MapCodeEntry[]? _mapCodes;

    internal SceneIdentityScope(PcMetadataEntry[] pcMetadata, NpcCodeEntry[] npcCodes, MapCodeEntry[] mapCodes)
    {
        _pcMetadata = pcMetadata.Length == 0 ? EmptyPcMetadata : pcMetadata;
        _npcCodes = npcCodes.Length == 0 ? EmptyNpcCodes : npcCodes;
        _mapCodes = mapCodes.Length == 0 ? EmptyMapCodes : mapCodes;
    }

    public static SceneIdentityScope Empty => default;
    public bool IsEmpty => PcMetadataSpan.Length == 0 && NpcCodeSpan.Length == 0 && MapCodeSpan.Length == 0;
    public ReadOnlySpan<PcMetadataEntry> PcMetadataSpan => _pcMetadata ?? EmptyPcMetadata;
    public ReadOnlySpan<NpcCodeEntry> NpcCodeSpan => _npcCodes ?? EmptyNpcCodes;
    public ReadOnlySpan<MapCodeEntry> MapCodeSpan => _mapCodes ?? EmptyMapCodes;
    public ReadOnlySpan<PcMetadataEntry> PcMetadataAsSpan() => PcMetadataSpan;
    public ReadOnlySpan<NpcCodeEntry> NpcCodesAsSpan() => NpcCodeSpan;
    public ReadOnlySpan<MapCodeEntry> MapCodesAsSpan() => MapCodeSpan;

    public bool TryGetPcMetadata(int entityId, out PcMetadata metadata)
    {
        var span = PcMetadataSpan;
        var low = 0;
        var high = span.Length - 1;
        while (low <= high)
        {
            var mid = (int)(((uint)low + (uint)high) >> 1);
            var current = span[mid].EntityId;
            if (current == entityId)
            {
                metadata = span[mid].Metadata;
                return true;
            }

            if (current < entityId)
                low = mid + 1;
            else
                high = mid - 1;
        }

        metadata = default;
        return false;
    }

    public bool TryGetNpcCode(int instanceId, out int npcCode)
    {
        var span = NpcCodeSpan;
        var low = 0;
        var high = span.Length - 1;
        while (low <= high)
        {
            var mid = (int)(((uint)low + (uint)high) >> 1);
            var current = span[mid].InstanceId;
            if (current == instanceId)
            {
                npcCode = span[mid].NpcCode;
                return true;
            }

            if (current < instanceId)
                low = mid + 1;
            else
                high = mid - 1;
        }

        npcCode = 0;
        return false;
    }

    public bool TryGetMapCode(uint mapInstanceId, out uint mapCode)
    {
        var span = MapCodeSpan;
        var low = 0;
        var high = span.Length - 1;
        while (low <= high)
        {
            var mid = (int)(((uint)low + (uint)high) >> 1);
            var current = span[mid].InstanceId;
            if (current == mapInstanceId)
            {
                mapCode = span[mid].MapCode;
                return true;
            }

            if (current < mapInstanceId)
                low = mid + 1;
            else
                high = mid - 1;
        }

        mapCode = 0;
        return false;
    }
}

public sealed class SceneIdentityScopeBuilder
{
    private readonly Dictionary<int, PcMetadata> _pcMetadata = [];
    private readonly Dictionary<int, int> _npcCodes = [];
    private readonly Dictionary<uint, uint> _mapCodes = [];

    public void Reset(int entityCapacity = 0)
    {
        _pcMetadata.Clear();
        _npcCodes.Clear();
        _mapCodes.Clear();
        if (entityCapacity > 0)
        {
            _pcMetadata.EnsureCapacity(entityCapacity);
            _npcCodes.EnsureCapacity(entityCapacity);
        }
    }

    public void AddPcMetadata(PcMetadata metadata)
    {
        if (metadata.EntityId <= 0 || !metadata.HasNickname && metadata.CharacterClass is null && !metadata.IsLocalPlayer && metadata.OriginServerId is null && !metadata.HasLegionName && !metadata.HasGroupRelation)
            return;

        _pcMetadata[metadata.EntityId] = metadata;
    }

    public void AddNpcCode(int instanceId, int npcCode)
    {
        if (instanceId <= 0 || npcCode <= 0)
            return;

        _npcCodes[instanceId] = npcCode;
    }

    public void AddMapCode(uint mapInstanceId, uint mapCode)
    {
        if (mapInstanceId == 0 || mapCode == 0)
            return;

        _mapCodes[mapInstanceId] = mapCode;
    }

    public SceneIdentityScope ToScope()
    {
        var pcs = _pcMetadata.Count == 0 ? [] : new PcMetadataEntry[_pcMetadata.Count];
        var index = 0;
        foreach (var (entityId, metadata) in _pcMetadata)
            pcs[index++] = new PcMetadataEntry(entityId, metadata);
        Array.Sort(pcs, static (left, right) => left.EntityId.CompareTo(right.EntityId));

        var npcs = _npcCodes.Count == 0 ? [] : new NpcCodeEntry[_npcCodes.Count];
        index = 0;
        foreach (var (instanceId, npcCode) in _npcCodes)
            npcs[index++] = new NpcCodeEntry(instanceId, npcCode);
        Array.Sort(npcs, static (left, right) => left.InstanceId.CompareTo(right.InstanceId));

        var maps = _mapCodes.Count == 0 ? [] : new MapCodeEntry[_mapCodes.Count];
        index = 0;
        foreach (var (instanceId, mapCode) in _mapCodes)
            maps[index++] = new MapCodeEntry(instanceId, mapCode);
        Array.Sort(maps, static (left, right) => left.InstanceId.CompareTo(right.InstanceId));

        return new SceneIdentityScope(pcs, npcs, maps);
    }
}

public readonly struct SceneIdentityResolver(SceneIdentityScope scope, RuntimeMetadataRegistry? registry)
{
    public bool TryGetPcMetadata(int entityId, out PcMetadata metadata)
    {
        if (scope.TryGetPcMetadata(entityId, out metadata))
            return true;

        return registry is not null && registry.TryGetPcMetadata(entityId, out metadata);
    }

    public bool TryGetNpcCode(int instanceId, out int npcCode)
    {
        if (scope.TryGetNpcCode(instanceId, out npcCode))
            return true;

        return registry is not null && registry.TryGetNpcCode(instanceId, out npcCode);
    }

    public bool TryGetMapCode(uint mapInstanceId, out uint mapCode)
    {
        if (scope.TryGetMapCode(mapInstanceId, out mapCode))
            return true;

        return registry is not null && registry.TryGetMapCode(mapInstanceId, out mapCode);
    }

}
