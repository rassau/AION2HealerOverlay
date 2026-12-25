using System.Runtime.InteropServices;
using Cloris.Aion2Flow.SceneRuntime.Combat;
using Cloris.Aion2Flow.SceneRuntime.Identity;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.SceneRuntime.Observation;
using Cloris.Aion2Flow.SceneRuntime.Projection;

namespace Cloris.Aion2Flow.SceneRuntime.Stores;

// How a training dummy pull runs: until the user pauses for the cut-off, or at most for a fixed length (0: none).
public readonly record struct TrainingDummyRules(long LengthMilliseconds, long CutoffMilliseconds)
{
    public static TrainingDummyRules Default { get; } = new(0, 5_000);
}

// Splits the scene into boss fights, one per pull: from the first hit on a boss or the boss's first aimed cast until the
// boss dies or heals back to full (a wipe or leash), the game sends it anew (a wipe), or it is left alone for five minutes
// (sooner once it left battle). A pull is listed from the first hit on its boss: aimed casts alone are no fight
// (ObserveBattleEnd). A fight keeps its own CombatStore, fed the scene's events while it runs, so its snapshot has every
// column of the scene's, counted over the fight. Its damage is what hit its boss.
// A training dummy can't die (it stops at 1 HP and is full again a moment later), so its pulls go by the user's own hits
// (their summons' too): from the first until they pause for the cut-off, or until the pull's length is up. Other players'
// hits neither start nor extend one.
internal sealed class BossFightTracker(EntityStore entities, EntityVitalStore entityVitals, SceneBoundaryStore boundary, RuntimeMetadataRegistry metadataRegistry,
    SameCharacterIds? sameCharacters = null, GroupPresence? presence = null)
{
    // The killing blow can reach the journal after the boss's 0 HP update (~170 ms seen), what the boss still did just after a
    // reset. Neither starts a fight of its own.
    private const long LateHitMilliseconds = 1_000;
    // Hits land for a while after a wipe: a ground effect ticked on for 3 s, a summon's blow came 3.2 s after it. Each was a try
    // of its own, and the wait until the group's next one went into it. So this soon after a reset a hit is no new pull unless
    // the boss is in battle again (ObserveBattleStart); its own aimed cast is.
    private const long StrayHitMilliseconds = 5_000;
    // A pull starts the death count over unless another fight saw action this recently: a boss-kind add pulled mid-fight
    // keeps it, and those adds, some of which never end, stop counting once they've been quiet this long. A pull is over
    // after this long when its boss left battle, or when nobody has hit the boss yet.
    private const long QuietMilliseconds = 60_000;
    // A boss without a hit or an aimed cast this long was left (the group walked on, out of sight in the open world): it
    // never dies or heals back to full where the overlay sees it. Its pull ends as a wipe at its last action.
    // ponytail: fixed 5 min, far above the longest quiet seen in a pull that went on (25 s, in 109 fights of 79 recordings);
    // a boss quiet longer within one fight would split it into a failed attempt and the next. End on the boss leaving sight
    // instead (0x4736, not journaled) if that ever shows.
    private const long AbandonedMilliseconds = 300_000;

    private readonly List<Fight> _fights = [];
    // The pulls somebody hit the boss in, by that first hit: what the meter lists. It only grows at its end, as the app goes
    // by the places in it.
    private readonly List<Fight> _listed = [];
    private int _bosses;
    // The time limit of each boss in battle that has one (0x218d), and when it runs out.
    private readonly Dictionary<int, (long Milliseconds, long EndsAt)> _limits = [];
    private readonly MechanicStore _noMechanics = new();
    // Who died how often (DomainEventApplier.Died) while a fight was on, since the pull that started the current run of
    // fights.
    private readonly Dictionary<int, int> _deaths = [];
    private readonly ResourceStore _noResources = new();
    // Whom the boss frame (0x2092) names, since when (credited up to there); ByCast: filled in from aimed casts.
    private int _bossTarget;
    private long _bossTargetSince;
    private bool _bossTargetByCast;

    public TrainingDummyRules DummyRules { get; set; } = TrainingDummyRules.Default;

    public void ObserveCombat(int sourceId, int targetId, in CombatWireObservation observation, in CombatContribution contribution, long observedAtMilliseconds, long sourceObservationOrdinal, RawPacketReference raw, int eventIndex)
    {
        var isDamage = contribution.Metric == CombatMetricKind.Damage;
        // Dummy pulls that are over by now end before this event, so it can't count in them (others' hits, the user's heals);
        // so do pulls of bosses left by now, and a hit on such a boss pulls it anew.
        EndDummyPulls(observedAtMilliseconds);
        EndAbandonedPulls(observedAtMilliseconds);
        // A boss beating on another boss-sized NPC isn't the group pulling it (seen: a boss hitting a 28 M HP NPC of its
        // own fight, which then stood in the history as a failed attempt).
        // ponytail: only a boss's hits are left out; should mobs beating on a boss-sized NPC ever show up as fights, ask
        // for a player (or a player's summon) as the attacker.
        if (isDamage && !IsBoss(sourceId))
        {
            if (!IsDummy(targetId))
                Engage(targetId, observedAtMilliseconds, StrayHitMilliseconds);
            else if (IsMine(sourceId))
                HitDummy(targetId, observedAtMilliseconds);
        }

        CreditBossTarget(observedAtMilliseconds);

        // By time, not arrival: some values are applied after later packets (flushed sidecars), and the killing blow can
        // trail the 0 HP update. Hits on adds go in too; the snapshot narrows damage to the boss, once it is certain who
        // is a player (names can arrive after the pull).
        foreach (var fight in _fights)
        {
            var hitsBoss = isDamage && targetId == fight.BossId;
            if (observedAtMilliseconds < fight.StartedAt ||
                fight.Outcome != BossFightOutcome.Ongoing &&
                observedAtMilliseconds - fight.EndedAt > (hitsBoss && fight.Outcome == BossFightOutcome.Killed ? LateHitMilliseconds : 0))
            {
                continue;
            }

            // A dummy pull's activity is the user's hits alone (HitDummy).
            if (fight.Outcome == BossFightOutcome.Ongoing && !fight.IsDummy && (sourceId == fight.BossId || targetId == fight.BossId))
                fight.LastActiveAt = Math.Max(fight.LastActiveAt, observedAtMilliseconds);
            if (hitsBoss && fight.BossNumber == 0 && !IsBoss(sourceId))
                ListPull(fight);
            var fightEventIndex = fight.Combat.ApplyCombat(sourceId, targetId, in observation, in contribution, observedAtMilliseconds, sourceObservationOrdinal, raw);
            if (contribution.Metric == CombatMetricKind.Healing)
                fight.HealingEvents[eventIndex] = fightEventIndex;
            fight.Version++;
        }
    }

    public void ObserveBossTarget(int targetId, long observedAtMilliseconds) => SetBossTarget(targetId, observedAtMilliseconds, byCast: false);

    // Some bosses the game sends anew after a wipe instead of healing them: Eternal Ludra in the version of his raid that came
    // with the 18 Nov 2026 update comes back as a new entity with his code 2.2-3.2 s after the pull's last action (8 wipes in
    // a recording of 24 Nov 2026). So another entity taking the code of a boss whose pull is on ends that pull as a wipe at
    // its last action, and the newcomer's pulls go on with that boss's number as its next attempts (ListPull; once the game sent
    // him twice, the first never pulled). Not while the boss was fought in the last 1.5 s: its code also comes with a twin
    // seen again (every spawn packet is a code state), a boss scene's seed of a twin at its first hit, or a copy it summons.
    // ponytail: a same-code NPC showing up after the boss was quiet 1.5 s (a phase) still ends its pull, as does the group
    // turning to its idle twin in a boss scene (the seed is a code state); none in 117 recordings and histories (no
    // same-code twins were ever pulled). Only bosses whose code is journaled: a 0x4136 code the game data lacks isn't
    // (requireCatalogEntry), so such a boss sent anew is a new boss with attempt 1 again, as Eternal Ludra was with the 12 Nov
    // data. If one ever is, see TODO.md point 9 (his removal, 0x4236, came ~0.1 s after the last death).
    private const long SentAnewQuietMilliseconds = 1_500;

    public void ObserveNpcCode(int entityId, int npcCode, long observedAtMilliseconds)
    {
        var ended = false;
        foreach (var fight in _fights)
        {
            if (fight.Outcome != BossFightOutcome.Ongoing || fight.IsDummy || fight.BossId == entityId ||
                observedAtMilliseconds - fight.LastActiveAt < SentAnewQuietMilliseconds ||
                !entities.TryGet(fight.BossId, out var boss) || boss.NpcCode != npcCode)
            {
                continue;
            }

            fight.SentAnewAt = observedAtMilliseconds;
            EndAtLastAction(fight);
            ended = true;
        }

        if (ended)
            CreditBossTargetAtFightEnd(observedAtMilliseconds);
    }

    // The boss went into battle (0x218d), with its time limit if it has one: mostly just after the pull's first hit, up to 3.6 s
    // before it in 22 of 52 pulls. Once the last pull was over for a moment that's the next one, and hits count at once: after a
    // wipe the game sent it 1.04 s to 4.7 s after the boss was back at full HP; a ground effect still ticking (Devouring
    // Klawfly) brought one 0.05 s after it.
    public void ObserveBattleStart(int bossId, long limitMilliseconds, long limitStartedAt, long observedAtMilliseconds)
    {
        var limit = limitMilliseconds > 0 ? (limitMilliseconds, limitStartedAt + limitMilliseconds) : default;
        _limits[bossId] = limit;
        if (FindLatest(bossId) is not { IsDummy: false } fight)
            return;

        if (fight.Outcome == BossFightOutcome.Ongoing)
        {
            fight.Limit = limit;
            fight.Version++;
        }
        else if (observedAtMilliseconds - Math.Max(fight.EndedAt, fight.SentAnewAt) > LateHitMilliseconds)
        {
            fight.PulledAgain = true;
        }
    }

    // The boss left battle (0x218d). If nobody hit it, that was no pull: somebody ran past the boss while the others fought
    // another; it followed them some 20 m, cast at them and walked back (seen twice, in battle for 10 and 11 s; the group's
    // pull came over three minutes later and was timed from those casts). A pull somebody hit it in may go on, so that one
    // ends only once the boss was quiet for a minute (EndAbandonedPulls), should an effect tick on after a wipe for longer
    // than StrayHitMilliseconds. None of the 107 fights went on after it.
    public void ObserveBattleEnd(int bossId, long observedAtMilliseconds)
    {
        _limits.Remove(bossId);
        if (FindLatest(bossId) is not { Outcome: BossFightOutcome.Ongoing } fight)
            return;

        fight.LeftBattle = true;
        if (fight.BossNumber > 0)
            return;

        CreditBossTargetAtFightEnd(observedAtMilliseconds);
        EndAtLastAction(fight);
    }

    private void SetBossTarget(int targetId, long observedAtMilliseconds, bool byCast)
    {
        CreditBossTarget(observedAtMilliseconds);
        _bossTarget = targetId;
        _bossTargetSince = observedAtMilliseconds;
        _bossTargetByCast = byCast;
    }

    // The time on the boss frame's target counts as their aggro in every pull going on: the frame doesn't say which
    // boss it means, and the one being fought must get it (boss-kind adds that never end are pulls too).
    // ponytail: a second boss pulled alongside shows the first one's targets; tell them apart by which battle-on the
    // frame followed if that ever matters.
    private void CreditBossTarget(long untilMilliseconds)
    {
        if (_bossTarget <= 0 || untilMilliseconds <= _bossTargetSince)
            return;

        foreach (var fight in _fights)
        {
            var from = Math.Max(_bossTargetSince, fight.StartedAt);
            if (fight.Outcome == BossFightOutcome.Ongoing && !fight.IsDummy && untilMilliseconds > from)
            {
                fight.Combat.AddAggroTime(_bossTarget, untilMilliseconds - from);
                fight.Version++;
            }
        }

        _bossTargetSince = untilMilliseconds;
    }

    // The time up to the end counts. A target filled in from casts ends with the fight; the frame clears its own.
    private void CreditBossTargetAtFightEnd(long endedAtMilliseconds)
    {
        CreditBossTarget(endedAtMilliseconds);
        if (_bossTargetByCast)
            _bossTarget = 0;
    }

    // Aimed casts of the boss itself: its aggro, as the scene counts it for every enemy.
    public void ObserveAggroCast(int sourceId, int targetId, long observedAtMilliseconds)
    {
        EndAbandonedPulls(observedAtMilliseconds);
        Engage(sourceId, observedAtMilliseconds, LateHitMilliseconds);
        if (FindLatest(sourceId) is { Outcome: BossFightOutcome.Ongoing } fight)
        {
            fight.LastActiveAt = Math.Max(fight.LastActiveAt, observedAtMilliseconds);
            fight.Combat.CountAggroCast(sourceId, targetId);
            // The frame went blank while this boss still fights (another boss leaving the fight blanks it): its aimed
            // casts stand in until the frame names someone again. Open world bosses never fill the frame: casts there.
            if ((_bossTarget == 0 || _bossTargetByCast) && fight.Combat.AggroMilliseconds.Count > 0)
                SetBossTarget(targetId, observedAtMilliseconds, byCast: true);
            fight.Version++;
        }
    }

    public void ObserveStagger(int bossId, int sourceId, double points, long observedAtMilliseconds)
    {
        if (FindLatest(bossId) is { Outcome: BossFightOutcome.Ongoing } fight && observedAtMilliseconds >= fight.StartedAt)
        {
            fight.Combat.AddStagger(sourceId, points);
            fight.Version++;
        }
    }

    // Kills, last hits, credits and deaths count in each pull on at that moment, in one whose boss just died up to a second
    // after its kill (the kill message and the credit come ~50 ms after the 0 HP update; a player's 0 HP can trail the blow
    // that killed them and the boss alike). Not in dummy pulls.
    public void ObserveKillCounts(int combatantId, KillCounts counts, long observedAtMilliseconds)
    {
        foreach (var fight in _fights)
        {
            if (fight.IsDummy || observedAtMilliseconds < fight.StartedAt ||
                fight.Outcome != BossFightOutcome.Ongoing &&
                observedAtMilliseconds - fight.EndedAt > (fight.Outcome == BossFightOutcome.Killed ? LateHitMilliseconds : 0))
            {
                continue;
            }

            fight.Combat.AddKillCounts(combatantId, counts);
            fight.Kills.Add((observedAtMilliseconds, combatantId, counts));
            fight.Version++;
        }
    }

    public void ObserveStaggerBreak(int bossId)
    {
        if (FindLatest(bossId) is { Outcome: BossFightOutcome.Ongoing } fight)
        {
            fight.StaggerCount++;
            fight.Version++;
        }
    }

    // hpBefore: long.MaxValue while the entity's HP wasn't known. died: a player's death by the meter's rule
    // (DomainEventApplier.Died), counted here while any fight is on (until build 119 party and force status still showing
    // the HP from before made deaths of its own here: 3 in 69 recordings).
    public void ObserveVital(in EntityVitalState vital, long hpBefore, bool died)
    {
        // HP comes in while nobody fights too (a party's ~500 ms beat), so it ends the pulls of bosses left by now; a left
        // boss seen again (back at full HP) then finds its pull over at its last action, not ended at this late update.
        EndAbandonedPulls(vital.ObservedAtMilliseconds);
        if (died && !IsBoss(vital.EntityId) && AnyFightActive(vital.ObservedAtMilliseconds))
            CollectionsMarshal.GetValueRefOrAddDefault(_deaths, vital.EntityId, out _)++;

        // A dummy's HP means nothing: it drops to 1 and is full again a moment later.
        if (!IsBoss(vital.EntityId) || IsDummy(vital.EntityId) || FindLatest(vital.EntityId) is not { Outcome: BossFightOutcome.Ongoing } fight)
            return;

        fight.Version++;
        fight.BossMaxHp = Math.Max(fight.BossMaxHp, vital.MaxHp ?? 0);
        if (vital.CurrentHp > hpBefore && vital.CurrentHp >= vital.MaxHp)
        {
            // BossHp keeps the HP the group left it at.
            CreditBossTargetAtFightEnd(vital.ObservedAtMilliseconds);
            fight.Outcome = BossFightOutcome.Reset;
            fight.EndedAt = vital.ObservedAtMilliseconds;
            return;
        }

        fight.BossHp = vital.CurrentHp;
        // From its first hit on: a new scene is told the boss's last known HP, however old, just before the first blow, and his
        // aimed cast can have begun the pull by then.
        if (fight.BossNumber > 0)
            fight.BossTopHp = Math.Max(fight.BossTopHp, vital.CurrentHp);
        if (vital.CurrentHp == 0)
        {
            CreditBossTargetAtFightEnd(vital.ObservedAtMilliseconds);
            fight.Outcome = BossFightOutcome.Killed;
            fight.EndedAt = vital.ObservedAtMilliseconds;
        }
    }

    // How often they died in the current boss fight: shown from its pull until the next pull starts the count over.
    public int DeathsOf(int entityId) => _deaths.GetValueOrDefault(entityId);

    private bool AnyFightActive(long atMilliseconds)
    {
        foreach (var fight in _fights)
        {
            if (fight.Outcome == BossFightOutcome.Ongoing && atMilliseconds - fight.LastActiveAt <= QuietMilliseconds)
                return true;
        }

        return false;
    }

    public void CreditEffectiveHealing(int eventIndex, long amount)
    {
        foreach (var fight in _fights)
        {
            if (fight.HealingEvents.TryGetValue(eventIndex, out var fightEventIndex))
            {
                fight.Combat.CreditEffectiveHealing(fightEventIndex, amount);
                fight.Version++;
            }
        }
    }

    // ponytail: a fight is rebuilt only when its own events change, which ids are one character's (SameCharacterIds) or who
    // counts when (GroupPresence), so another name or class learned after its last event doesn't reach it; rebuild on entity
    // identity changes too if that ever shows.
    // now: the scene's clock (live, the capture clock the events go by), which ends the dummy pulls that are over by then.
    // ponytail: left bosses' pulls end by the events alone (EndAbandonedPulls), so one stays on while nothing comes in; calling
    // EndAbandonedPulls(nowMilliseconds) here would end them without a later event, safe now that now is the capture clock.
    public SceneBossFight[] CreateSnapshots(long nowMilliseconds)
    {
        EndDummyPulls(nowMilliseconds);
        // A fight counts one character's ids under the row the scene does (SameCharacterIds), and their missing HP and damage
        // taken while the scene says they count (GroupPresence): each is made again when either changes, which a comeback,
        // a name coming late or a leave, a join or a member's place known late does, a finished fight too.
        sameCharacters?.Refresh();
        var counting = presence?.VersionWith(sameCharacters) ?? (0, 0, sameCharacters?.Version ?? 0);
        var result = new SceneBossFight[_listed.Count];
        for (var i = 0; i < result.Length; i++)
        {
            var fight = _listed[i];
            if (fight.Snapshot is null || fight.SnapshotVersion != fight.Version || fight.CountingVersion != counting)
            {
                fight.Adapter ??= new SceneCombatSnapshotAdapter(entities, entityVitals, fight.Combat, _noMechanics, _noResources, boundary, sameCharacters: sameCharacters, presence: presence);
                fight.Snapshot = new SceneBossFight(fight.BossId, fight.BossNumber, fight.Attempt, fight.Outcome, fight.BossHp, fight.BossMaxHp, CountBossDamageOnly(fight, fight.Adapter), fight.StaggerCount,
                    fight.IsDummy, fight.IsDummy ? fight.LengthMilliseconds : fight.Limit.Milliseconds, fight.Limit.EndsAt, Math.Max(fight.BossTopHp, fight.BossHp));
                fight.SnapshotVersion = fight.Version;
                fight.CountingVersion = counting;
            }

            result[i] = fight.Snapshot;
        }

        return result;
    }

    // Hits on adds count toward the fight's time, not its damage. A dummy pull runs from the user's first hit to their
    // last (or to its length): the pause before it was seen to be over isn't part of it.
    private static SceneCombatSnapshot CountBossDamageOnly(Fight fight, SceneCombatSnapshotAdapter adapter)
    {
        var snapshot = adapter.CreateSnapshot();
        var (start, end, time) = (snapshot.EncounterStartTime, snapshot.EncounterEndTime, snapshot.EncounterTime);
        if (fight.IsDummy)
        {
            (start, end) = (fight.StartedAt, fight.Outcome == BossFightOutcome.Ongoing ? Math.Min(fight.LastActiveAt, fight.LengthEnd) : fight.EndedAt);
            time = Math.Max(0, end - start);
        }

        var bossDamage = new Dictionary<int, long>();
        foreach (var pair in fight.Combat.Pairs.Values)
        {
            if (pair.TargetId == fight.BossId && pair.TotalDamage > 0)
                CollectionsMarshal.GetValueRefOrAddDefault(bossDamage, adapter.ResolveDetailCombatantId(pair.SourceId), out _) += pair.TotalDamage;
        }

        var combatants = snapshot.Combatants.AsSpan().ToArray();
        for (var i = 0; i < combatants.Length; i++)
        {
            var damage = bossDamage.GetValueOrDefault(combatants[i].Id);
            var metrics = combatants[i].Metrics with
            {
                DamageAmount = damage,
                DamagePerSecond = PerSecond(damage, time),
                HealingPerSecond = fight.IsDummy ? PerSecond(combatants[i].Metrics.HealingAmount, time) : combatants[i].Metrics.HealingPerSecond,
                EffectiveHealingPerSecond = fight.IsDummy ? PerSecond(combatants[i].Metrics.EffectiveHealingAmount, time) : combatants[i].Metrics.EffectiveHealingPerSecond,
            };
            combatants[i] = combatants[i] with { Metrics = metrics };
        }

        return new SceneCombatSnapshot(snapshot.EncounterId, snapshot.Kind, snapshot.ReadModelRevision, snapshot.SceneTransitionRevision, snapshot.MapId, snapshot.MapInstanceId, start, end, time, combatants, snapshot.TargetObservation, snapshot.Encounter, [], []);
    }

    private static double PerSecond(long amount, long milliseconds) => milliseconds > 0 ? (double)amount / milliseconds * 1000 : 0;

    // A pull starts with the first hit or aimed cast after the last pull ended, one within lateMilliseconds after a reset
    // aside. A killed boss stays dead: hits that land after its 0 HP go to the fight that killed it.
    private void Engage(int bossId, long observedAtMilliseconds, long lateMilliseconds)
    {
        if (!IsBoss(bossId) || IsDummy(bossId))
            return;

        // A boss sent anew is gone: what reaches the journal late about it, from before then, pulls it no more.
        var latest = FindLatest(bossId);
        if (latest is { Outcome: BossFightOutcome.Ongoing or BossFightOutcome.Killed } ||
            latest is { Outcome: BossFightOutcome.Reset } &&
            observedAtMilliseconds - Math.Max(latest.EndedAt, latest.SentAnewAt) <= (latest.PulledAgain ? LateHitMilliseconds : lateMilliseconds))
        {
            return;
        }

        entityVitals.TryGet(bossId, out var vital);
        Start(bossId, observedAtMilliseconds, vital.CurrentHp, vital.MaxHp ?? 0);
    }

    // The user's hit on a training dummy: it goes on their pull of it, or starts one. Hits after a pull's length was up
    // start no new one until they paused for the cut-off.
    private void HitDummy(int dummyId, long observedAtMilliseconds)
    {
        var latest = FindLatest(dummyId);
        var cutoff = DummyRules.CutoffMilliseconds;
        if (latest is { Outcome: BossFightOutcome.Ongoing } && !EndDummyPull(latest, observedAtMilliseconds) ||
            latest is { Outcome: BossFightOutcome.TimeUp } && observedAtMilliseconds - latest.LastActiveAt <= cutoff)
        {
            latest.LastActiveAt = Math.Max(latest.LastActiveAt, observedAtMilliseconds);
            return;
        }

        // A hit that reached the journal late (a flushed sidecar, seen 20 s late in a replay: a summon's hits): one from
        // inside a pull that ended belongs to it (the events loop adds it), one from within the cut-off after its end takes
        // it up again.
        if (latest is { Outcome: BossFightOutcome.Stopped } && observedAtMilliseconds - latest.LastActiveAt <= cutoff)
        {
            if (observedAtMilliseconds > latest.EndedAt)
                (latest.Outcome, latest.LastActiveAt) = (BossFightOutcome.Ongoing, observedAtMilliseconds);
            return;
        }

        Start(dummyId, observedAtMilliseconds, 0, 0, isDummy: true);
    }

    // The scene's clock (or an event's time) says the dummy pulls whose cut-off or length has passed are over; it waits a
    // moment longer, as hits can reach the journal late.
    private void EndDummyPulls(long nowMilliseconds)
    {
        foreach (var fight in _fights)
        {
            if (fight.IsDummy && fight.Outcome == BossFightOutcome.Ongoing)
                EndDummyPull(fight, nowMilliseconds - LateHitMilliseconds);
        }
    }

    // A dummy pull is over at `at` when its length is up while the user was still at it (no pause of the cut-off before),
    // or when they paused for the cut-off: it ends with their last hit then.
    private bool EndDummyPull(Fight fight, long at)
    {
        var cutoff = DummyRules.CutoffMilliseconds;
        if (at >= fight.LengthEnd && fight.LastActiveAt >= fight.LengthEnd - cutoff)
            (fight.Outcome, fight.EndedAt) = (BossFightOutcome.TimeUp, fight.LengthEnd);
        else if (at - fight.LastActiveAt > cutoff)
            (fight.Outcome, fight.EndedAt) = (BossFightOutcome.Stopped, fight.LastActiveAt);
        else
            return false;

        TrimAfterEnd(fight);
        fight.Version++;
        return true;
    }

    // The boss of a pull still going was left: the pull ends with its last action (see AbandonedMilliseconds).
    private void EndAbandonedPulls(long nowMilliseconds)
    {
        foreach (var fight in _fights)
        {
            if (fight.Outcome == BossFightOutcome.Ongoing && !fight.IsDummy &&
                nowMilliseconds - fight.LastActiveAt > (fight.LeftBattle || fight.BossNumber == 0 ? QuietMilliseconds : AbandonedMilliseconds))
                EndAtLastAction(fight);
        }
    }

    private static void EndAtLastAction(Fight fight)
    {
        (fight.Outcome, fight.EndedAt) = (BossFightOutcome.Reset, fight.LastActiveAt);
        TrimAfterEnd(fight);
        fight.Version++;
    }

    // What reached a pull after its end (a dummy's while it waited for the cut-off: others' hits on the dummy, the user's
    // heals; a left boss's while it waited to be seen as left: its hits, the kills) leaves it again: its store is made anew
    // from the events and kills up to its end. A pull whose boss the game sent anew keeps the deaths up to his return: a
    // wipe's last ones can come after his last action (a helper's mechanic, a 0 HP trailing the blow), nothing else happens
    // in between, and the group frame counted them. The boss's aimed casts all come before; the boss frame's time can't be
    // told apart by when, so it stays.
    private static void TrimAfterEnd(Fight fight)
    {
        var events = fight.Combat.Events;
        var kept = new int[events.Count];
        var trimmed = new CombatStore(trackChanges: false);
        for (var i = 0; i < events.Count; i++)
        {
            var e = events[i];
            kept[i] = -1;
            if (e.ObservedAtMilliseconds > fight.EndedAt)
                continue;

            kept[i] = trimmed.ApplyCombat(e.SourceId, e.TargetId, e.Observation, e.Contribution, e.ObservedAtMilliseconds, e.SourceObservationOrdinal, e.Raw);
            if (e.EffectiveHealing > 0)
                trimmed.CreditEffectiveHealing(kept[i], e.EffectiveHealing);
        }

        var deathsUntil = fight.SentAnewAt > 0 ? fight.SentAnewAt : fight.EndedAt;
        bool Late((long At, int CombatantId, KillCounts Counts) kill) => kill.At > (kill.Counts.Deaths > 0 ? deathsUntil : fight.EndedAt);
        if (Array.IndexOf(kept, -1) < 0 && !fight.Kills.Exists(Late))
            return;

        fight.Kills.RemoveAll(Late);
        foreach (var (_, combatantId, counts) in fight.Kills)
            trimmed.AddKillCounts(combatantId, counts);
        foreach (var (sourceId, points) in fight.Combat.StaggerPoints)
            trimmed.AddStagger(sourceId, points);
        foreach (var ((sourceId, targetId), casts) in fight.Combat.AggroCasts)
        {
            for (var i = 0; i < casts; i++)
                trimmed.CountAggroCast(sourceId, targetId);
        }

        foreach (var (targetId, milliseconds) in fight.Combat.AggroMilliseconds)
            trimmed.AddAggroTime(targetId, milliseconds);
        foreach (var (eventIndex, fightEventIndex) in fight.HealingEvents.ToArray())
        {
            if (kept[fightEventIndex] < 0)
                fight.HealingEvents.Remove(eventIndex);
            else
                fight.HealingEvents[eventIndex] = kept[fightEventIndex];
        }

        fight.Combat = trimmed;
        fight.Adapter = null;
    }

    private void Start(int bossId, long observedAtMilliseconds, long bossHp, long bossMaxHp, bool isDummy = false)
    {
        if (!AnyFightActive(observedAtMilliseconds))
            _deaths.Clear();
        _fights.Add(new Fight(bossId, observedAtMilliseconds)
        {
            BossHp = bossHp,
            BossMaxHp = bossMaxHp,
            IsDummy = isDummy,
            LengthMilliseconds = isDummy ? DummyRules.LengthMilliseconds : 0,
            Limit = isDummy ? default : _limits.GetValueOrDefault(bossId),
        });
    }

    // A pull's first hit on its boss: it's a fight now, with the boss's number and its next attempt. A boss sent anew goes on
    // with its last copy's; attempts count on from that number's latest, also when a copy comes on an id an earlier copy had.
    private void ListPull(Fight fight)
    {
        var earlier = _listed.FindLast(other => other.BossId == fight.BossId) ?? FindSentAnewCopy(fight.BossId);
        fight.BossNumber = earlier?.BossNumber ?? ++_bosses;
        fight.Attempt = 1 + _listed.Count(other => other.BossNumber == fight.BossNumber);
        _listed.Add(fight);
    }

    // The latest listed pull of another entity with the boss's code, if it ended with the game sending the boss anew
    // (ObserveNpcCode): the boss as it was before. Another of its code after a wipe that healed it, or left alone, is a boss
    // of its own.
    private Fight? FindSentAnewCopy(int bossId)
    {
        if (!entities.TryGet(bossId, out var boss) || boss.NpcCode is not int code)
            return null;

        for (var i = _listed.Count - 1; i >= 0; i--)
        {
            var fight = _listed[i];
            if (fight.BossId != bossId && !fight.IsDummy && entities.TryGet(fight.BossId, out var other) && other.NpcCode == code)
                return fight.Outcome == BossFightOutcome.Reset && fight.SentAnewAt > 0 ? fight : null;
        }

        return null;
    }

    private Fight? FindLatest(int bossId)
    {
        for (var i = _fights.Count - 1; i >= 0; i--)
        {
            if (_fights[i].BossId == bossId)
                return _fights[i];
        }

        return null;
    }

    // A boss or a training dummy (see BossModeFocusTargets).
    private bool IsBoss(int entityId) =>
        entityId > 0 && entities.TryGet(entityId, out var entity) && BossModeFocusTargets.IsFocusTarget(entity.Kind);

    private bool IsDummy(int entityId) =>
        entityId > 0 && entities.TryGet(entityId, out var entity) && entity.Kind == NpcKind.TrainingDummy;

    // The user or their summon.
    private bool IsMine(int sourceId)
    {
        var me = metadataRegistry.LocalPlayerEntityId;
        return me > 0 && (sourceId == me || entities.TryGet(sourceId, out var source) && source.OwnerEntityId == me);
    }

    private sealed class Fight(int bossId, long startedAt)
    {
        public int BossId { get; } = bossId;
        // 0 until somebody hits the boss (ListPull).
        public int BossNumber { get; set; }
        public int Attempt { get; set; }
        public long StartedAt { get; } = startedAt;
        // The last hit on the boss, by it, or its aimed cast; on a dummy the user's last hit (also after its length).
        public long LastActiveAt { get; set; } = startedAt;
        public bool IsDummy { get; init; }
        // A dummy pull's length (0: until the user stops), and when it's up.
        public long LengthMilliseconds { get; init; }
        public long LengthEnd => LengthMilliseconds > 0 ? StartedAt + LengthMilliseconds : long.MaxValue;
        // Its boss's time limit and when that runs out (0: none).
        public (long Milliseconds, long EndsAt) Limit { get; set; }
        public BossFightOutcome Outcome { get; set; }
        public long EndedAt { get; set; }
        // Its boss left battle at some time in it (ObserveBattleEnd).
        public bool LeftBattle { get; set; }
        // When the game sent its boss anew (ObserveNpcCode), 0 if it didn't.
        public long SentAnewAt { get; set; }
        // Its boss went into battle again after it ended (ObserveBattleStart).
        public bool PulledAgain { get; set; }
        public long BossHp { get; set; }
        // The most HP its boss had by the messages since the pull's first hit. The HP known before can be old (in a recording
        // others took 11 % off the boss in 22 s without a message), so it only stands in until the first of them.
        public long BossTopHp { get; set; }
        public long BossMaxHp { get; set; }
        public int StaggerCount { get; set; }
        public CombatStore Combat { get; set; } = new(trackChanges: false);
        // Scene event index -> this fight's, for heals whose real amount is credited after the HP update.
        public Dictionary<int, int> HealingEvents { get; } = [];
        // The kill counts in Combat, by when they came (TrimAfterEnd).
        public List<(long At, int CombatantId, KillCounts Counts)> Kills { get; } = [];
        public long Version { get; set; }
        public long SnapshotVersion { get; set; } = -1;
        // Which ids were one character's and who counted when, as the snapshot was made (GroupPresence.VersionWith).
        public (long, long, long) CountingVersion { get; set; }
        public SceneCombatSnapshotAdapter? Adapter { get; set; }
        public SceneBossFight? Snapshot { get; set; }
    }
}
