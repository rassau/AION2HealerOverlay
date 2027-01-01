using System.Runtime.InteropServices;
using Cloris.Aion2Flow.SceneRuntime.Identity;

namespace Cloris.Aion2Flow.SceneRuntime.Stores;

// Whose missing HP counts, and when (UHS, and the damage taken the recovery time goes by): the user's wish, 9 Dec 2026, as
// both tell how well the group's cleric heals, and a player on another map or out of the group is none of their business.
// Yours throughout, and your party's and your force's members' (every party of a force, each in its own rows: the user's
// wish of 10 Dec 2026 for UHS per party, build 124, as 1.0.122 counted them; 1.0.123 took only your own party of it; the
// healer values add up only you and your party, MainViewModel.InHealerGroup) while they're members (the registry's
// relation, PartyMember or ForceMember), haven't left (its left mark, GroupLeaves) and are on your map, in your copy of it
// (their heartbeats' place, StateCodes.MemberPlace, against yours, OwnPlace).
// Anyone else's never: in PvP areas the game sends everyone's max HP (0x008D stat 7; 907 players outside the group in
// one Abyss recording), NPCs have theirs. One per map, beside the scene's registry, fed where
// the journal is applied (DomainEventApplier) and read under the scene's lock; the UI gets only Counted's copies. The state
// and the places outlive a meter reset or a boss pull; the dated flips (UhsCount) go by the scene's time and start over
// with it (Rebase).
// ponytail: decided by the journal's entries alone, so a replay decides alike: until the scene's map is known (an overlay
// started mid-map) no one is away, a member the capture can't tie (their spawn came before the overlay) gets no place
// until their next spawn, a logout writes nothing (their beats just stop: they keep their last missing HP until seen again
// or gone from the group), and a channel switch without a 0x3336 goes unseen (in-sight members are never away by copy;
// the capture logs a warning). If one of these shows: the scene's map from in-sight members' places, a place entry for a
// member whose beats stopped, a 0x3336-less copy change read from in-sight members.
public sealed class GroupPresence(RuntimeMetadataRegistry players, SceneBoundaryStore boundary)
{
    private readonly Dictionary<int, Member> _members = [];
    private readonly HashSet<int> _group = [];
    // Every id the registry had as you on this map, not only its current one (Sync), with the name it had while it was
    // (empty while unnamed): a group list row (0x0092) naming your character on the next map's id 0.4-2.6 s before the map
    // change made that id you, and your real one lost all its UHS and counted damage taken in the map's history entry (two
    // battlefield recordings, 915,905 and 396,021 HP·s); a re-log on the same map did so until the new id did something
    // (SameCharacterIds merges only ids with doings). Not by time, so kept over Rebase. One a packet names as another player
    // than it was while yours goes at the next Sync (NamedOther; the rename's identity entry syncs right after), back once
    // it's the registry's id for you again: the map before's id, carried over (CreateContinuity), can be someone else's here.
    // ponytail: gone for the whole map, not from the rename on, which is right for an id that was never yours here; an id
    // of yours the game gave someone else within one map would lose your part too (not seen: all 5 moves of your id inside
    // a scene in 69 recordings were that group row); keep the time it went then. By the name it had, not by who you are
    // now: a switch to another character on one map keeps the earlier character's id as you to the map's end, its last
    // missing HP running on after the logout as a logged-out member's does.
    private readonly Dictionary<int, string> _yourIds = [];
    private readonly List<int> _notYours = [];
    private (uint Map, uint Instance)? _own;
    private long _groupRevision = -1;
    private IReadOnlyDictionary<int, UhsCount>? _counted;
    private (long, long, long) _countedVersion;

    // Goes up with every flip, every new start (Rebase) and every id that joins or leaves yours (Sync).
    public long Revision { get; private set; }

    // After an identity, membership or leave entry (DomainEventApplier): whoever the registry made a member or none, marked
    // as left or back since, by any row (also one naming no entity: a profile, a leave by name), counts or stops from this
    // entry on. A join, a profile carried from the map before and applied at a spawn, a status row's first membership: all
    // from then on. The registry's id for you joins yours (_yourIds): it moves only at an identity entry, which syncs right
    // after, or before the map's first one (carried over, remembered), each move goes up GroupRevision, and a replay of the
    // journal moves it alike.
    internal void Sync(long at)
    {
        // Before GroupRevision is checked, as a rename moves it only for an id with group rows (the registry's
        // UpsertPcMetadata): the ids of yours named as another player since go. Not the registry's id for you, whose name
        // is taken anew: one claimed by id alone is named later, and a name-only packet for the player known by id alone
        // replaces the guess but keeps them you.
        var you = players.LocalPlayerEntityId;
        if (_yourIds.ContainsKey(you))
            _yourIds[you] = NameOf(you);
        foreach (var (id, name) in _yourIds)
        {
            if (id != you && NamedOther(id, name))
                _notYours.Add(id);
        }

        if (_notYours.Count > 0)
        {
            foreach (var id in _notYours)
                _yourIds.Remove(id);
            _notYours.Clear();
            Revision++;
        }

        if (players.GroupRevision == _groupRevision)
            return;

        _groupRevision = players.GroupRevision;
        if (you > 0 && _yourIds.TryAdd(you, NameOf(you)))
            Revision++;
        _group.Clear();
        players.CopyGroupMembers(_group);
        foreach (var id in _group)
            _ = MemberOf(id);
        foreach (var (id, member) in _members)
        {
            var inGroup = _group.Contains(id);
            if (!inGroup && !member.InGroup)
                continue;

            (member.InGroup, member.Left) = (inGroup, players.IsLeftGroup(id));
            Flip(member, at);
        }
    }

    // A member's place as their heartbeats changed it (StateCodes.MemberPlace); map 0: between maps, or gone (their
    // character's tie moved to another entity).
    internal void Place(int entityId, uint map, uint instance, bool inSight, long at)
    {
        if (entityId <= 0)
            return;

        var member = MemberOf(entityId);
        member.Place = (map, instance, inSight);
        member.Away = IsAway(member.Place.Value);
        Flip(member, at);
    }

    // Placed by their heartbeats on your map, in your copy of it or in your sight (not Away): the group frame keeps such a
    // member however long the game sends no HP of theirs (b126). No one while the scene's map isn't known, nor one never
    // placed or placed gone (map 0).
    internal bool IsPlacedHere(int entityId) =>
        boundary.CurrentMapId != 0 && _members.TryGetValue(entityId, out var member) && member.Place is not null && !member.Away;

    // Your place (StateCodes.OwnPlace; a dungeon reset gives a new copy inside one scene): everyone placed is judged anew, as
    // a member's beats are journaled only when theirs changes, and one from the new copy can come before yours (seen once:
    // 0.1 s before, then 115 s of unchanged beats).
    internal void PlaceYou(uint map, uint instance, long at)
    {
        _own = (map, instance);
        Rejudge(at);
    }

    // The scene's map became known or changed (DomainEventApplier.ApplyScene), or your place did.
    internal void Rejudge(long at)
    {
        foreach (var member in _members.Values)
        {
            if (member.Place is { } place)
            {
                member.Away = IsAway(place);
                Flip(member, at);
            }
        }
    }

    // A new time base (SceneReadModelOwner.ResetCombat: a boss pull with Boss battles only, the meter's reset, an archive,
    // another scene kind): the scene's times start at 0 again, so whoever counts now counts from the start, and the flips of
    // the old base go (a leave 300 s into one pull would read as one 300 s into the next).
    internal void Rebase()
    {
        foreach (var member in _members.Values)
            (member.AtStart, member.Toggles) = (member.Counts, []);
        Revision++;
    }

    // Whether and when an id's missing HP and the damage it takes count: you throughout (every id you had on this map, any
    // the meter counts in your row: SameCharacterIds, after a re-log), a member as their flips have it, anyone else never.
    internal UhsCount UhsCountOf(int entityId, SameCharacterIds? sameCharacters) =>
        IsYou(entityId, sameCharacters) ? UhsCount.Always : _members.TryGetValue(entityId, out var member) ? member.Count : UhsCount.Never;

    // Every id that counts at some time, and when: yours and the members'. Made under the scene's lock for the frames, the
    // fight graphs' journal reads and history entries, never changed after; made anew only when any of it can have changed.
    internal IReadOnlyDictionary<int, UhsCount> Counted(SameCharacterIds? sameCharacters)
    {
        sameCharacters?.Refresh();
        var version = VersionWith(sameCharacters);
        if (_counted is not null && version == _countedVersion)
            return _counted;

        var counted = new Dictionary<int, UhsCount>();
        foreach (var (id, member) in _members)
        {
            if (member.AtStart || member.Toggles.Length > 0)
                counted[id] = member.Count;
        }

        foreach (var id in _yourIds.Keys)
            counted[id] = UhsCount.Always;
        if (players.LocalPlayerEntityId is > 0 and var you)
        {
            counted[you] = UhsCount.Always;
            foreach (var (id, _) in sameCharacters?.MembersOf(sameCharacters.RowOf(you)) ?? [])
                counted[id] = UhsCount.Always;
        }

        (_counted, _countedVersion) = (counted, version);
        return counted;
    }

    // What decides who counts when (the snapshots' cache, the boss fights' rebuilds, Counted): the flips, who the registry
    // has as you and your group, which ids are one character's.
    internal (long Presence, long Group, long SameCharacters) VersionWith(SameCharacterIds? sameCharacters) =>
        (Revision, players.GroupRevision, sameCharacters?.Version ?? 0);

    private bool IsYou(int entityId, SameCharacterIds? sameCharacters)
    {
        var you = players.LocalPlayerEntityId;
        return entityId > 0 && (_yourIds.ContainsKey(entityId) ||
                                you > 0 && (entityId == you || sameCharacters is not null && sameCharacters.RowOf(entityId) == sameCharacters.RowOf(you)));
    }

    // Named as a player other than the one the id was while yours (nameWhileYours; unnamed then: than you are now, if
    // known); unnamed: not. By name alone, as the registry's group rows: until build 168 a spawn could give another server than
    // the rows.
    private bool NamedOther(int entityId, string nameWhileYours) =>
        players.TryGetPcMetadata(entityId, out var metadata) && metadata.HasNickname &&
        (nameWhileYours.Length > 0 ? metadata.Nickname != nameWhileYours : players.LocalPlayerIdentity is { } you && metadata.Nickname != you.Nickname);

    private string NameOf(int entityId) =>
        players.TryGetPcMetadata(entityId, out var metadata) && metadata.HasNickname ? metadata.Nickname : string.Empty;

    // On another map (0: between maps, or gone), or in another copy of yours while out of your sight: in sight they're in
    // yours, and a mismatch means your own copy is out of date. No one while the scene's map isn't known, so no one is left
    // away for a beat from before it: its coming decides (Rejudge).
    private bool IsAway((uint Map, uint Instance, bool InSight) place)
    {
        var map = boundary.CurrentMapId;
        return map != 0 && (place.Map != map || _own is { } own && own.Map == map && !place.InSight && place.Instance != own.Instance);
    }

    // Toggles follow Counts, dated at the entry's time. Entries can come a little out of order (connections merged, times
    // held at 0 after a reset): a flip is never dated before the last one, and one at its moment undoes it.
    private void Flip(Member member, long at)
    {
        if (member.Counts == (member.AtStart ^ (member.Toggles.Length % 2 == 1)))
            return;

        member.Toggles = member.Toggles.Length > 0 && at <= member.Toggles[^1] ? member.Toggles[..^1] : [.. member.Toggles, at];
        Revision++;
    }

    private Member MemberOf(int entityId)
    {
        ref var member = ref CollectionsMarshal.GetValueRefOrAddDefault(_members, entityId, out _);
        return member ??= new Member();
    }

    // An entity that was ever a member or placed. Toggles is replaced, never changed: a UhsCount handed out holds it.
    private sealed class Member
    {
        public bool InGroup;
        public bool Left;
        public bool Away;
        public (uint Map, uint Instance, bool InSight)? Place;
        public bool AtStart;
        public long[] Toggles = [];

        public bool Counts => InGroup && !Left && !Away;
        public UhsCount Count => new(AtStart, Toggles);
    }
}

// Whether one id's missing HP counts (GroupPresence) over a scene's time (ms from its start, as the journal, EntityVitalStore
// and the fight graphs have it): AtStart at the start, flipped at each of Toggles (sorted) from that moment on. Never
// changed after it's made; equal by content.
public readonly record struct UhsCount(bool AtStart, long[] Toggles)
{
    public static UhsCount Always { get; } = new(true, []);
    public static UhsCount Never { get; } = new(false, []);

    public bool Counts(long at) => AtStart ^ (FlipsUntil(at) % 2 == 1);

    // The parts of [start, end) where it counts, in order.
    public IEnumerable<(long From, long To)> Stretches(long start, long end)
    {
        if (end <= start)
            yield break;

        var toggles = Toggles ?? [];
        var i = FlipsUntil(start);
        var (counts, from) = (AtStart ^ (i % 2 == 1), start);
        for (; i < toggles.Length && toggles[i] < end; i++)
        {
            if (counts)
                yield return (from, toggles[i]);
            (counts, from) = (!counts, toggles[i]);
        }

        if (counts)
            yield return (from, end);
    }

    public bool Equals(UhsCount other) => AtStart == other.AtStart && (Toggles ?? []).AsSpan().SequenceEqual(other.Toggles ?? []);

    public override int GetHashCode() => HashCode.Combine(AtStart, (Toggles ?? []).Length);

    // How many flips at or before a moment.
    private int FlipsUntil(long at)
    {
        var toggles = Toggles ?? [];
        var (low, high) = (0, toggles.Length);
        while (low < high)
        {
            var middle = (low + high) >>> 1;
            if (toggles[middle] <= at)
                low = middle + 1;
            else
                high = middle;
        }

        return low;
    }
}
