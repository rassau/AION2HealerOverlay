using System.Runtime.InteropServices;
using Cloris.Aion2Flow.Protocol.Combat;
using Cloris.Aion2Flow.Resources.Catalog;
using Cloris.Aion2Flow.SceneRuntime.Combat;
using Cloris.Aion2Flow.SceneRuntime.Identity;
using Cloris.Aion2Flow.SceneRuntime.Journal;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.SceneRuntime.Observation;

namespace Cloris.Aion2Flow.SceneRuntime.Stores;

public enum GroupFrameAuraKind : byte
{
    Mine,
    Debuff,
    // Put there by another player or their summon.
    Other
}

// IsBossTarget: the boss is after them (see CopyBossTargetsTo). Deaths: in the current boss fight. ServerId: their home
// server (0 when not known). Class: from their spawn or their skills (yours from your skills only), null until known.
public readonly record struct GroupFrameMember(int EntityId, string Nickname, bool IsLocalPlayer, long? CurrentHp, long? MaxHp, long Shield = 0, bool IsBossTarget = false, int Deaths = 0, int ServerId = 0,
    CharacterClass? Class = null);

// SkillId is the effect's raw id when the game data doesn't know it. CasterEntityId: the player who put it on (for a
// summon's, its owner), 0 for an NPC's or one the overlay doesn't know as a player. FromItem: a scroll's, food's, potion's or
// other used-up item's (the game data's Item category, scrolls 221xxxx and food 270xxxx among them), not a Theostone's
// (300xxxx, Item too, but a weapon proc; an enemy's Theostone debuff on a member, such as Khrudgelmir's Silence, is a debuff
// by its label). Removable: a debuff a heal can take off, or one nobody has seen a heal try yet (DebuffRemoval).
public readonly record struct GroupFrameAura(int TargetEntityId, int SkillId, GroupFrameAuraKind Kind, long? ExpiresAtMilliseconds, int CasterEntityId = 0, bool FromItem = false,
    bool Removable = false);

// One shield on a member with what's left of it; it ends with its aura (ExpiresAt null: not known yet, or no end).
public readonly record struct GroupFrameShield(int TargetEntityId, long Remaining, long? ExpiresAtMilliseconds);

// The local player's party with HP and the auras on them, for the group frame. The scene stores start over on every
// meter reset; this keeps going. Fed with every journal entry, at its capture time (Unix ms).
public sealed class GroupFrameTracker(DebuffRemoval removal)
{
    // Party status (0x1B92; force status 0x2B96) re-sends HP about once a second and often still shows it from before
    // a heal, while 0x008D comes on every change as long as the member is in sight. So status HP waits this long.
    internal const long StatusHpHoldMilliseconds = 2_000;
    // The party list (0x0092) comes only when the party changes (42 lists in 22 recordings, 6-29 Nov 2026, none on a timer
    // or at a plain map entry). A member counts while in the newest list, or given party status or tied here (GroupLeaves:
    // their spawn, a heartbeat's claim, the rows sent before this map's teleport) since; status up to this long before it
    // keeps them for this long after it. An older list doesn't count: a list can name everyone under the next map's ids
    // 3-5 s before that map's arrival (5 lists in 4 recordings), and entering a dungeon everyone once showed twice. One who
    // left goes at once (StateCodes.PlayerGroupLeft); one whose leave named no entity of this map (an overlay started
    // mid-run) goes this long after the list without them.
    internal const long RosterGraceMilliseconds = 5_000;
    // Party status comes only when HP or MP change (565 of 693 silences over 10 s began at full HP and MP; median 17.8 s,
    // p90 82 s): one their heartbeats place on your map stays (CopyMemberIdsTo's placedHere, b126); anyone else goes after
    // this long without, as does a leave the game doesn't announce (never recorded) unless the newest list goes first.
    internal const long MemberTimeoutMilliseconds = 120_000;
    private const long AuraPruneMilliseconds = 30_000;
    // Shields come as pools (0x0438 periodic mode 9 grant, 11 what's left, 10 close). The pool's chain id is the instance
    // sequence of the shield's own aura on the target, which ends the moment the shield breaks (2C38 result 7) or runs
    // out. Until that aura shows up, a shield counts for this long after the grant, or while an aura of its skill is on.
    internal const long ShieldAuraGraceMilliseconds = 2_000;
    // A boss aims (0x0238 flag 2) every 3-5 s, but goes up to ~30 s without in some phases; its last target holds this
    // long, or until the boss is down.
    internal const long BossAimHoldMilliseconds = 20_000;

    private readonly Dictionary<int, Vital> _vitals = [];
    private readonly Dictionary<int, PartySighting> _party = [];
    private readonly AuraStore _auras = new();
    // Who put each aura on, with which skill, and its effect: a refresh (0x2B38) overwrites the first two in the store, the
    // origin with an id that is no entity.
    private readonly Dictionary<AuraInstanceKey, AuraOpener> _openers = [];
    // The heals that landed on a player with debuffs on, by the player, until it's clear what they took off (DebuffRemoval).
    private readonly Dictionary<int, WatchedHeal> _heals = [];
    // The entry since which this has seen every effect: with Boss battles only the scene leaves them out while no pull records, a frame
    // opened again passes over what came long before, and the capture can lose some of the game's messages. And the entry with which
    // each player last came into sight: out of it the game doesn't tell what ends on them. A debuff from before either may be gone, so
    // a heal decides nothing about it.
    private long _unbrokenFrom;
    private long _nextOrdinal;
    private readonly Dictionary<int, long> _inSightFrom = [];
    private readonly HashSet<int> _members = [];
    private readonly List<AuraInstanceState> _activeAuras = [];
    // The game data's buff or debuff per effect (LabelOf), looked up once each, as the skill monitor's: it never changes after
    // the first load.
    private readonly Dictionary<uint, AuraDisposition> _dispositions = [];
    private readonly Dictionary<PeriodicPoolKey, ShieldPool> _shieldPools = [];
    // When the latest aura of each skill on a member ends (long.MaxValue: no end).
    private readonly Dictionary<(int TargetEntityId, int SkillId), long> _activeAuraSkills = [];
    private readonly Dictionary<int, long> _shields = [];
    private readonly List<(long GrantedAt, GroupFrameShield Shield)> _shieldList = [];
    // Whom each caster's last aimed cast went at; which casters are bosses is checked when read.
    private readonly Dictionary<int, (int TargetEntityId, long At)> _aims = [];
    // Whom the boss is after per the game's boss frame (0x2092), 0 for no one or not sent.
    private int _bossTarget;
    private long? _rosterAt;
    private long _rosterSequence = -1;
    private long _nextPruneAt;

    // missedBefore: the entry before which the scene last left an effect out, 0 if it never did. playerOf and isHostile: see CopyAurasTo.
    public void Apply(ObservedEventEntry entry, long atMilliseconds, long missedBefore, Func<int, int> playerOf, Func<int, bool> isHostile)
    {
        var ordinal = entry.Stamp.ObservationOrdinal;
        // The first entry after messages the capture lost, or of another connection.
        var broken = ordinal != _nextOrdinal || entry.Domain == ObservedEventDomain.Scene && entry.Scene.Kind == SceneObservationKind.TransportStreamActivated;
        _unbrokenFrom = Math.Max(broken ? ordinal : _unbrokenFrom, missedBefore);
        _nextOrdinal = ordinal + 1;
        if (_heals.Count > 0)
            JudgeHeals(atMilliseconds);

        switch (entry.Domain)
        {
            case ObservedEventDomain.EntityVital:
                ApplyVital(in entry.EntityVital, entry.Opcode, atMilliseconds);
                break;
            case ObservedEventDomain.State when entry.State.StateCode == StateCodes.PlayerGroupMembership:
                ApplyPartyList(in entry.State, entry.Raw, atMilliseconds);
                break;
            case ObservedEventDomain.State when entry.State.StateCode == StateCodes.PlayerGroupLeft:
                // One who left goes at once (GroupLeaves), not at the next list or the timeout.
                _party.Remove(entry.State.EntityId);
                break;
            case ObservedEventDomain.State when entry.State.StateCode == StateCodes.BossTarget:
                _bossTarget = entry.State.EntityId;
                // No one: a boss left the fight (down, reset); its older aims are over too. Another boss still at it
                // aims again within seconds.
                if (_bossTarget == 0)
                    _aims.Clear();
                break;
            case ObservedEventDomain.State when entry.State.StateCode == StateCodes.PlayerIdentity && entry.Opcode == 0x4536:
                _inSightFrom[entry.State.EntityId] = ordinal;
                break;
            case ObservedEventDomain.Aura:
                var transition = _auras.Apply(in entry.Aura, atMilliseconds, entry.Stamp.ObservationOrdinal);
                // Any end, also of an effect this never saw put on: it was there before they came into sight, or before the pull.
                if (removal.Learns && entry.Aura.Kind == AuraObservationKind.Result)
                    LearnFromEnd(in entry.Aura, playerOf, isHostile);
                RememberOpener(in transition, entry.Aura.HeadCode);
                FollowShieldAura(in transition);
                break;
            case ObservedEventDomain.Action:
                _auras.Apply(in entry.Action, atMilliseconds, entry.Stamp.ObservationOrdinal);
                break;
            case ObservedEventDomain.Combat:
                // A 0x0238 cast names its target in ChainId; flag 2 marks the aimed ones (attacks, targeted spells).
                if (entry.Opcode == 0x0238 && entry.Combat.Flag == 2 && entry.Combat.ChainId > 0)
                    _aims[entry.SourceEntityId] = (entry.Combat.ChainId, atMilliseconds);
                if (removal.Learns && entry.Opcode == 0x0438 && DebuffRemoval.TakesOff(entry.Combat.SkillCode))
                    WatchHeal(entry.TargetEntityId, entry.Combat.SkillCode, atMilliseconds, playerOf, isHostile);
                ApplyShieldPool(entry.SourceEntityId, entry.TargetEntityId, in entry.Combat, atMilliseconds, playerOf);
                break;
            case ObservedEventDomain.Scene when entry.Scene.Kind == SceneObservationKind.MapContextStarted:
                // Everyone gets a new entity id on the new map.
                _vitals.Clear();
                _party.Clear();
                _auras.Clear();
                _openers.Clear();
                _heals.Clear();
                _inSightFrom.Clear();
                _shieldPools.Clear();
                _aims.Clear();
                _bossTarget = 0;
                _rosterAt = null;
                break;
        }

        if (atMilliseconds >= _nextPruneAt)
        {
            _auras.RemoveExpired(atMilliseconds - AuraPruneMilliseconds);
            foreach (var key in _openers.Keys)
            {
                if (!_auras.TryGet(key, out _))
                    _openers.Remove(key);
            }

            _nextPruneAt = atMilliseconds + AuraPruneMilliseconds;
        }
    }

    // You first, then the party in its list order; members only seen in party status come after, as they showed up.
    // placedHere: whether a member's heartbeats place them on your map, in your copy of it (GroupPresence.IsPlacedHere): one
    // stays without party status (b126; the timeout dropped members for 3.9 % of their time on your map).
    // ponytail: one who left without any of GroupLeaves' four signals or logged out (never recorded), last placed on your
    // map, stays until the map ends (before: 2 minutes after their last status); journal a place when their beats stop if
    // that shows.
    public void CopyMemberIdsTo(int localPlayerEntityId, long nowMilliseconds, List<int> destination, Func<int, bool>? placedHere = null)
    {
        destination.Clear();
        foreach (var (entityId, sighting) in _party)
        {
            if (entityId != localPlayerEntityId &&
                (_rosterAt is not long rosterAt || sighting.ListSequence == _rosterSequence || sighting.StatusAt > rosterAt ||
                 sighting.StatusAt >= rosterAt - RosterGraceMilliseconds && nowMilliseconds - rosterAt <= RosterGraceMilliseconds) &&
                (nowMilliseconds - sighting.LastSeenAt <= MemberTimeoutMilliseconds || placedHere?.Invoke(entityId) == true))
            {
                destination.Add(entityId);
            }
        }

        destination.Sort(_partyOrder ??= ComparePartyOrder);
        if (localPlayerEntityId > 0)
            destination.Insert(0, localPlayerEntityId);
    }

    // Made once: the group frame sorts on every display frame.
    private Comparison<int>? _partyOrder;

    private int ComparePartyOrder(int left, int right)
    {
        var a = _party[left];
        var b = _party[right];
        var comparison = (a.Slot ?? int.MaxValue).CompareTo(b.Slot ?? int.MaxValue);
        return comparison != 0 ? comparison : a.FirstSeenAt.CompareTo(b.FirstSeenAt);
    }

    // Max HP is only sent at zone-in and when buffs change it; until then the highest HP seen stands in.
    public void GetHp(int entityId, out long? currentHp, out long? maxHp)
    {
        if (_vitals.TryGetValue(entityId, out var vital))
        {
            currentHp = vital.Hp;
            maxHp = vital.MaxHp ?? vital.PeakHp;
        }
        else
        {
            currentHp = null;
            maxHp = null;
        }
    }

    // Debuffs: NPC or "abnormal" skills (an NPC's debuff names the target itself as its origin, so these come first), an
    // effect the game data doesn't know that anything but a player or a player's summon put there, or one it labels a
    // debuff, whoever put it there (in PvP an enemy's Chain of Torment or Fire Mark), or both or neither from a player who
    // fought you or your group on this map (IsDebuff); your own auras on the members (your summons' too); and what other
    // players put there. playerOf gives the player behind an entity (itself, or a summon's owner), 0 for anything else;
    // isHostile whether a player fought you or your group (RuntimeMetadataRegistry.IsHostile). Also works out the shields
    // (GetShield).
    public void CopyAurasTo(int localPlayerEntityId, IReadOnlyList<int> memberIds, long nowMilliseconds, Func<int, int> playerOf, Func<int, bool> isHostile,
        List<GroupFrameAura> destination)
    {
        destination.Clear();
        _members.Clear();
        foreach (var memberId in memberIds)
            _members.Add(memberId);

        _auras.CopyActiveAurasTo(_members, nowMilliseconds, _activeAuras);
        _activeAuraSkills.Clear();
        foreach (var aura in _activeAuras)
        {
            var opener = _openers.TryGetValue(aura.Key, out var known) ? known : new AuraOpener(aura.OriginEntityId, aura.ResourceEffectRef, 0);
            var skillId = ResolveSkillId(opener.EffectRef, out var category);
            var endsAt = aura.ExpiresAtMilliseconds ?? long.MaxValue;
            if (!_activeAuraSkills.TryGetValue((aura.TargetEntityId, skillId), out var latestEndsAt) || latestEndsAt < endsAt)
                _activeAuraSkills[(aura.TargetEntityId, skillId)] = endsAt;
            var origin = opener.OriginEntityId;
            var player = origin > 0 ? playerOf(origin) : 0;
            GroupFrameAuraKind kind;
            if (IsDebuff(in opener, category, player, isHostile))
                kind = GroupFrameAuraKind.Debuff;
            else if (localPlayerEntityId > 0 && (origin == localPlayerEntityId || player == localPlayerEntityId))
                kind = GroupFrameAuraKind.Mine;
            // ponytail: an enemy's aura labelled both or neither (Poach, Divine Punishment) lands here until their first hit
            // on you or your group (or yours on them), and always from an enemy taken for a member's summon. The faction
            // can't tell: in 68 recordings and 45 histories every enemy who hit your group read as your side. Take the sides
            // from the game should a packet ever name them.
            else if (player > 0)
                kind = GroupFrameAuraKind.Other;
            else
                continue;

            // One nobody has seen a heal try yet counts too, whatever its kind, until a heal decides it (the user's rule, 31 Dec 2026).
            var removable = kind == GroupFrameAuraKind.Debuff && removal.IsRemovable(opener.EffectId) != false;
            if (skillId > 0)
                destination.Add(new GroupFrameAura(aura.TargetEntityId, skillId, kind, aura.ExpiresAtMilliseconds, player, category is SkillCategory.Item or SkillCategory.Food && skillId / 10_000 != 300, removable));
        }

        _shields.Clear();
        _shieldList.Clear();
        foreach (var (key, pool) in _shieldPools)
        {
            bool counts;
            long? expiresAt = null;
            if (pool.HasOwnAura)
            {
                counts = _auras.TryGet(new AuraInstanceKey(pool.TargetEntityId, pool.ChainId), out var own) && own.IsActiveAt(nowMilliseconds);
                expiresAt = own.ExpiresAtMilliseconds;
            }
            else if (_activeAuraSkills.TryGetValue((pool.TargetEntityId, pool.SkillId), out var skillEndsAt))
            {
                counts = true;
                expiresAt = skillEndsAt == long.MaxValue ? null : skillEndsAt;
            }
            else
            {
                counts = nowMilliseconds - pool.GrantedAt <= ShieldAuraGraceMilliseconds;
            }

            if (!counts)
            {
                _shieldPools.Remove(key);
                continue;
            }

            _shields[pool.TargetEntityId] = _shields.GetValueOrDefault(pool.TargetEntityId) + pool.Remaining;
            if (pool.Remaining > 0)
                _shieldList.Add((pool.GrantedAt, new GroupFrameShield(pool.TargetEntityId, pool.Remaining, expiresAt)));
        }

        _shieldList.Sort(static (left, right) => left.GrantedAt.CompareTo(right.GrantedAt));
    }

    // Whom the bosses are after: the boss frame's target (0x2092) as soon as the boss turns to someone, seconds before
    // it attacks them. The game sends that only for dungeon bosses, and one at a time (a second boss leaving the fight
    // clears it), so otherwise the target of each boss's last aimed cast. Only bosses, so no player in PvP.
    public void CopyBossTargetsTo(long nowMilliseconds, Func<int, bool> isBoss, HashSet<int> destination)
    {
        destination.Clear();
        if (_bossTarget > 0)
        {
            destination.Add(_bossTarget);
            return;
        }

        foreach (var (casterId, aim) in _aims)
        {
            if (nowMilliseconds - aim.At > BossAimHoldMilliseconds)
                _aims.Remove(casterId);
            else if (isBoss(casterId))
                destination.Add(aim.TargetEntityId);
        }
    }

    // The shields with something left, as of the last CopyAurasTo, the oldest (the first to take a hit) first.
    public void CopyShieldsTo(List<GroupFrameShield> destination)
    {
        destination.Clear();
        foreach (var (_, shield) in _shieldList)
            destination.Add(shield);
    }

    private void FollowShieldAura(in AuraLifecycleTransition transition)
    {
        if (transition.Kind is not (AuraLifecycleEventKind.Open or AuraLifecycleEventKind.Result) || _shieldPools.Count == 0)
            return;

        foreach (var (key, pool) in _shieldPools)
        {
            if (pool.TargetEntityId != transition.State.TargetEntityId || pool.ChainId != transition.State.InstanceSequenceId)
                continue;
            if (transition.Kind == AuraLifecycleEventKind.Result)
                _shieldPools.Remove(key);
            else
                pool.HasOwnAura = true;
        }
    }

    // The game hardly ever says what's left of a shield, but the hits carry the full damage before it: direct hits wear
    // the shields down, the oldest first. Damage over time goes straight to HP.
    private void AbsorbDirectHit(int sourceId, int targetId, in CombatWireObservation observation, Func<int, int> playerOf)
    {
        if (observation.Damage <= 0 || sourceId == targetId || observation.ResourceKind != CombatResourceKind.Unknown ||
            (observation.Modifiers & (DamageModifiers.Evade | DamageModifiers.Invincible)) != 0 || !HasShieldLeft(targetId))
        {
            return;
        }

        // Heals and shields are direct values too, and so is what a player's skill does that the game data doesn't call
        // damage (Benevolence sends 20,000 that is no hit).
        var evidence = CombatSemanticEvidenceResolver.Evaluate(in observation);
        if (evidence.Candidate is { } candidate ? candidate.Metric != CombatMetricKind.Damage : playerOf(sourceId) > 0)
            return;

        var damage = observation.Damage;
        while (damage > 0)
        {
            ShieldPool? oldest = null;
            foreach (var pool in _shieldPools.Values)
            {
                if (pool.TargetEntityId == targetId && pool.Remaining > 0 && (oldest is null || pool.GrantedAt < oldest.GrantedAt))
                    oldest = pool;
            }

            if (oldest is null)
                return;

            var absorbed = Math.Min(damage, oldest.Remaining);
            oldest.Remaining -= absorbed;
            damage -= absorbed;
        }
    }

    private bool HasShieldLeft(int targetId)
    {
        foreach (var pool in _shieldPools.Values)
        {
            if (pool.TargetEntityId == targetId && pool.Remaining > 0)
                return true;
        }

        return false;
    }

    // What's left of the shields on a member, as of the last CopyAurasTo.
    public long GetShield(int entityId) => _shields.GetValueOrDefault(entityId);

    private void ApplyShieldPool(int sourceId, int targetId, in CombatWireObservation observation, long atMilliseconds, Func<int, int> playerOf)
    {
        if (targetId <= 0)
            return;

        if (observation.PeriodicRelation == PeriodicEffectRelation.None)
        {
            AbsorbDirectHit(sourceId, targetId, in observation, playerOf);
            return;
        }

        if (observation.ChainId == 0)
            return;

        var key = PeriodicPoolKey.Create(targetId, in observation);
        switch (observation.PeriodicMode)
        {
            case 9 when observation.Damage > 0 && sourceId > 0:
                var evidence = CombatSemanticEvidenceResolver.Evaluate(in observation);
                if (CombatSemanticEvidenceResolver.IsAuthoritativePeriodicShield(in evidence))
                {
                    _shieldPools[key] = new ShieldPool(targetId, sourceId, evidence.Resource.Slot?.SkillId ?? observation.SkillCode, observation.ChainId, observation.Damage, atMilliseconds)
                    {
                        HasOwnAura = _auras.TryGet(new AuraInstanceKey(targetId, observation.ChainId), out _)
                    };
                }
                else
                {
                    _shieldPools.Remove(key);
                }

                break;
            case 11 when _shieldPools.TryGetValue(key, out var pool):
                // Its caster ticking it means a pool of healing, not a shield.
                if (sourceId == pool.CasterEntityId)
                    _shieldPools.Remove(key);
                else
                    pool.Remaining = Math.Max(0, observation.Damage);
                break;
            case 10:
                _shieldPools.Remove(key);
                break;
        }
    }

    private void RememberOpener(in AuraLifecycleTransition transition, uint effectId)
    {
        if (transition.HasPreviousState)
            _openers.Remove(transition.PreviousState.Key);
        if (transition.Kind == AuraLifecycleEventKind.Open)
            _openers[transition.State.Key] = new AuraOpener(transition.State.OriginEntityId, transition.State.ResourceEffectRef, effectId);
    }

    // A heal that takes debuffs off has landed: the debuffs it found on the player, unless another one is still being watched there (one
    // cast's records come in two steps).
    private void WatchHeal(int targetId, int skillCode, long atMilliseconds, Func<int, int> playerOf, Func<int, bool> isHostile)
    {
        if (_heals.ContainsKey(targetId) || playerOf(targetId) != targetId)
            return;

        _auras.CopyActiveAurasTo(targetId, atMilliseconds, _activeAuras);
        List<(AuraInstanceKey Key, uint EffectId)> debuffs = [];
        foreach (var aura in _activeAuras)
        {
            if (_openers.TryGetValue(aura.Key, out var opener) && IsDebuffOn(targetId, in opener, playerOf, isHostile))
                debuffs.Add((aura.Key, opener.EffectId));
        }

        if (debuffs.Count > 0)
            _heals.Add(targetId, new WatchedHeal(atMilliseconds, DebuffRemoval.TakesAll(skillCode), debuffs));
    }

    // An effect on a player has ended: a healer's skill took it off, or they died with it (nothing to learn from what's left then).
    private void LearnFromEnd(in AuraObservation end, Func<int, int> playerOf, Func<int, bool> isHostile)
    {
        if (end.ResultCode == 19)
        {
            _heals.Remove(end.EntityId);
        }
        else if (end is { ResultCode: 11, StateCode: 7 } && DebuffRemoval.IsHealers(end.ResultDetailValue0))
        {
            if (_heals.TryGetValue(end.EntityId, out var heal))
                heal.TookOff = true;
            if (_openers.TryGetValue(new AuraInstanceKey(end.EntityId, end.InstanceSequenceId), out var opener) && IsDebuffOn(end.EntityId, in opener, playerOf, isHostile))
                removal.Learn(opener.EffectId, removable: true);
        }
    }

    // What the heals left on the players, once all they do has come.
    // ponytail: one that lands on a player who has just left sight decides too, though what it took off isn't told then: 10 of 45,764 in
    // 91 recordings, none on anyone with a debuff. Journal the leave (0x4736) if that ever teaches something wrong.
    private void JudgeHeals(long atMilliseconds)
    {
        foreach (var (playerId, heal) in _heals)
        {
            if (atMilliseconds - heal.At <= DebuffRemoval.JudgeAfterMilliseconds)
                continue;

            _heals.Remove(playerId);
            if (!removal.Learns || heal.TookOff && !heal.TakesAll)
                continue;

            var seenFrom = Math.Max(_unbrokenFrom, _inSightFrom.GetValueOrDefault(playerId));
            foreach (var (key, effectId) in heal.Debuffs)
            {
                if (_auras.TryGet(key, out var aura) && aura.OpenObservationOrdinal >= seenFrom && aura.IsActiveAt(atMilliseconds))
                    removal.Learn(effectId, removable: false);
            }
        }
    }

    private void ApplyVital(in EntityVitalObservation observation, ushort opcode, long atMilliseconds)
    {
        if (observation.EntityId <= 0)
            return;

        // A boss that's down is after no one.
        if (observation.CurrentHp <= 0)
            _aims.Remove(observation.EntityId);

        if (opcode == 0x1B92)
            SightPartyMember(observation.EntityId, atMilliseconds, slot: null, listSequence: null);

        ref var vital = ref CollectionsMarshal.GetValueRefOrAddDefault(_vitals, observation.EntityId, out _);
        if (observation.MaxHp is > 0)
            vital.MaxHp = observation.MaxHp;
        if (!CountsHp(opcode, atMilliseconds, ref vital.DirectAt))
            return;

        vital.Hp = Math.Max(0, observation.CurrentHp);
        vital.PeakHp = Math.Max(vital.PeakHp ?? 0, vital.Hp);
    }

    // Whether an HP update counts: party and force status within StatusHpHoldMilliseconds of a direct update is passed over,
    // as it can still show the HP from before. directAt: the entity's last direct update, which a direct one moves up. The
    // one rule for the group frame, Time alive, the meter's deaths and a boss pull's seed (RuntimeNpcState.CountedHp).
    internal static bool CountsHp(ushort opcode, long atMilliseconds, ref long? directAt)
    {
        if (opcode is not (0x1B92 or 0x2B96))
            directAt = atMilliseconds;
        else if (directAt is long direct && atMilliseconds - direct < StatusHpHoldMilliseconds)
            return false;

        return true;
    }

    private void ApplyPartyList(in StateObservation state, in RawPacketReference raw, long atMilliseconds)
    {
        if (state.GroupMembership.Kind != PlayerGroupKind.Party || state.EntityId <= 0)
            return;

        // A member tied here (GroupLeaves, b126): their spawn (they came into sight), a heartbeat's claim of it, or the rows the
        // game sent before this map's teleport (journaled at its arrival, under 0x2336): a member from now, as party status makes
        // one, without waiting for their HP to change. Not the scene's own row readers' (0x0D92, 0x2292, force rows): rows name
        // the next map's ids 3-5 s before its arrival (the newest list below).
        // ponytail: a tie counts as status does, so three never-recorded cases would show a member twice: a row naming a wrong
        // next-map id (0 of 45), beside their real one until 2 minutes after it, or while their heartbeats place them on your
        // map until their spawn ties the real one; a tie on the old map after a list naming the next map's ids (0 group spawns
        // in the 7 recorded windows), until the arrival (at most 4.8 s); and at the first map change after a start, whose map
        // begins at the announcement, a member's old-map spawn or party status row before the arrival, until 2 minutes after
        // it, or to the map's end if their heartbeat already placed that old id on the new map (0 in 44 such changes, b126).
        // Should one show, Arrived journals as gone each tie it wipes that was made since a map start at the announcement (a
        // flag MapChanged sets while s_announcedAt is set; not every wiped tie: a first arrival keeping the map would stop
        // those members' UHS until tied again).
        if (raw.Opcode is 0x4536 or 0x1C92 or 0x2336)
        {
            SightPartyMember(state.EntityId, atMilliseconds, state.GroupMembership.MemberSlotIndex > 0 ? state.GroupMembership.MemberSlotIndex : null, listSequence: null);
            return;
        }

        if (raw.Opcode != 0x0092)
            return;

        if (raw.CaptureSequence != _rosterSequence)
        {
            _rosterSequence = raw.CaptureSequence;
            _rosterAt = atMilliseconds;
        }

        SightPartyMember(state.EntityId, atMilliseconds, state.GroupMembership.MemberSlotIndex, raw.CaptureSequence);
    }

    // From a party list (its capture sequence) or from party status (no sequence).
    private void SightPartyMember(int entityId, long atMilliseconds, int? slot, long? listSequence)
    {
        ref var sighting = ref CollectionsMarshal.GetValueRefOrAddDefault(_party, entityId, out var exists);
        if (!exists)
            sighting.FirstSeenAt = atMilliseconds;
        sighting.LastSeenAt = atMilliseconds;
        if (slot is not null)
            sighting.Slot = slot;
        if (listSequence is not null)
            sighting.ListSequence = listSequence;
        else
            sighting.StatusAt = atMilliseconds;
    }

    private static int ResolveSkillId(ResourceEffectRef effectRef, out SkillCategory category)
    {
        var skillId = CombatResourceRegistry.TryResolveSkillIdByEffectRef(effectRef, out var ownerSkillId)
            ? ownerSkillId
            : effectRef.RawId <= int.MaxValue ? (int)effectRef.RawId : 0;
        category = CombatResourceRegistry.SkillDisplayMap.TryGetValue(skillId, out var skill) ? skill.Category : SkillCategory.Unknown;
        return skillId;
    }

    // For what a heal does to anyone, enemies too: there an enemy's effect that's labelled both or neither isn't a debuff.
    private bool IsDebuffOn(int targetId, in AuraOpener opener, Func<int, int> playerOf, Func<int, bool> isHostile)
    {
        ResolveSkillId(opener.EffectRef, out var category);
        return IsDebuff(in opener, category, opener.OriginEntityId > 0 ? playerOf(opener.OriginEntityId) : 0, isHostile(targetId) ? static _ => false : isHostile);
    }

    // As CopyAurasTo says. A debuff by the game data's label of the opener's effect, whoever opened it; where it labels both or
    // neither, one from a player (or a player's summon) who fought you or your group on this map. No faction, and no exception for
    // a player's own: of 211,796 auras players had from themselves or their summons in 68 recordings and 45 histories, the 5
    // labelled a debuff were enemies' taken for a member's summons.
    private bool IsDebuff(in AuraOpener opener, SkillCategory category, int player, Func<int, bool> isHostile)
    {
        if (category is SkillCategory.Npc or SkillCategory.Abnormal || category == SkillCategory.Unknown && opener.OriginEntityId > 0 && player == 0)
            return true;

        var label = LabelOf(opener.EffectRef);
        return label == AuraDisposition.Debuff || label == AuraDisposition.Unknown && player > 0 && isHostile(player);
    }

    private AuraDisposition LabelOf(ResourceEffectRef effect)
    {
        if (!_dispositions.TryGetValue(effect.RawId, out var disposition))
            _dispositions.Add(effect.RawId, disposition = AuraSemanticEvidenceResolver.ResolveDisposition(effect));

        return disposition;
    }

    private readonly record struct AuraOpener(int OriginEntityId, ResourceEffectRef EffectRef, uint EffectId);

    private sealed class WatchedHeal(long at, bool takesAll, List<(AuraInstanceKey Key, uint EffectId)> debuffs)
    {
        public long At { get; } = at;
        public bool TakesAll { get; } = takesAll;
        public List<(AuraInstanceKey Key, uint EffectId)> Debuffs { get; } = debuffs;
        public bool TookOff { get; set; }
    }

    private sealed class ShieldPool(int targetEntityId, int casterEntityId, int skillId, int chainId, long remaining, long grantedAt)
    {
        public int TargetEntityId { get; } = targetEntityId;
        public int CasterEntityId { get; } = casterEntityId;
        public int SkillId { get; } = skillId;
        public int ChainId { get; } = chainId;
        public long GrantedAt { get; } = grantedAt;
        public long Remaining { get; set; } = remaining;
        public bool HasOwnAura { get; set; }
    }

    private struct Vital
    {
        public long Hp;
        public long? MaxHp;
        public long? PeakHp;
        public long? DirectAt;
    }

    private struct PartySighting
    {
        public long FirstSeenAt;
        public long LastSeenAt;
        public int? Slot;
        // The party list they were last in, and when party status last came for them.
        public long? ListSequence;
        public long? StatusAt;
    }
}
