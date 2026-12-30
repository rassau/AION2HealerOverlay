using System.Runtime.InteropServices;
using Cloris.Aion2Flow.SceneRuntime.Combat;
using Cloris.Aion2Flow.SceneRuntime.Journal;
using Cloris.Aion2Flow.SceneRuntime.Observation;
using Cloris.Aion2Flow.SceneRuntime.Playback;
using Cloris.Aion2Flow.SceneRuntime.Projection;

namespace Cloris.Aion2Flow.SceneRuntime.Stores;

// Who took how much from which attack in a boss pull, and which attack killed whom (the boss review, the user's wish,
// 29 Dec 2026). The damage is the meter's Taken column split by attacker and skill, the deaths those of its Deaths column;
// what killed is worked out from the blows before, as the game's kill messages name no killer since Season 2.
internal static class BossReview
{
    // The "skill" of a death no hit was seen before.
    public const int NoHitSeen = -1;

    // How long before a death its blow can lie: HP and hits come in the same message for 95 % of 985 deaths (29 Dec 2026).
    private const long BlowMilliseconds = 1_000;
    // Blows this close to the last one landed with it (one batch, in any order): the hardest of them killed.
    private const long TogetherMilliseconds = 100;
    // A wipe's last deaths come up to 12.5 s after its last action (burning ground); the meter counts them until the boss is
    // sent anew.
    private const long LateMilliseconds = 30_000;
    // How long after its end one the meter has no row for still dies in a pull, and anyone in one without a counted death:
    // one saved before build 119, or by "Boss battles only" as the boss died.
    private const long AfterWipeMilliseconds = 5_000;
    private const long AfterKillMilliseconds = 1_000;

    // eventsOf: the players' metric events in a stretch of the entry, their other ids' too, as the details have them. deaths:
    // the entry's, in order.
    public static Dictionary<AttackKey, AttackSum> Of(SceneBossFight fight, IReadOnlyCollection<int> players, Func<long, long, FightEvents> eventsOf,
        IEnumerable<PlayerDeath> deaths, IReadOnlyDictionary<int, int> samePlayers)
    {
        var (from, to, rows) = (fight.Snapshot.EncounterStartTime, fight.Snapshot.EncounterEndTime, fight.Snapshot.Combatants);
        // As many as the meter counted, so one who falls on the way back to the boss isn't his.
        var counted = players.Any(player => rows.TryGetValue(player, out var row) && row.Deaths > 0);
        var soon = to + (fight.Outcome == BossFightOutcome.Killed ? AfterKillMilliseconds : AfterWipeMilliseconds);
        var until = counted ? to + LateMilliseconds : soon;
        var died = deaths.Where(death => death.At >= from && death.At <= until).ToLookup(death => RowOf(death.EntityId));
        var events = eventsOf(from, until);
        var sums = new Dictionary<AttackKey, AttackSum>();
        foreach (var player in players)
        {
            var blows = events.Of(player).Where(e => e.TargetId == player && e.Metric == CombatMetricKind.Damage && e.Amount > 0).ToList();
            foreach (var blow in blows.Where(blow => blow.ObservedAtMilliseconds <= to))
                Add(new AttackKey(player, blow.SourceId, SkillOf(blow)), new AttackSum(blow.Amount, 1, blow.Amount, 0));
            var fell = died[RowOf(player)];
            foreach (var death in counted && rows.TryGetValue(player, out var row) ? fell.Take(row.Deaths) : fell.TakeWhile(death => death.At <= soon))
                Add(KillerOf(player, death, blows), new AttackSum(0, 0, 0, 1));
        }

        return sums;

        int RowOf(int id) => samePlayers.TryGetValue(id, out var row) ? row : id;

        void Add(AttackKey attack, AttackSum more) => CollectionsMarshal.GetValueRefOrAddDefault(sums, attack, out _) += more;
    }

    // The last blow before they were down, the hardest of those that landed with it; else the hit without damage that came
    // last (some mechanics kill outright, telling no damage); else no hit was seen: they fell, gave up, or died out of sight,
    // told by the group list alone.
    private static AttackKey KillerOf(int player, PlayerDeath death, List<CombatMetricDetailEvent> blows)
    {
        var near = blows.Where(blow => death.At - blow.ObservedAtMilliseconds is <= BlowMilliseconds and >= -TogetherMilliseconds).ToList();
        if (near.Count > 0)
        {
            var last = near.Max(static blow => blow.ObservedAtMilliseconds);
            var killer = near.Where(blow => last - blow.ObservedAtMilliseconds <= TogetherMilliseconds).MaxBy(static blow => blow.Amount);
            return new AttackKey(player, killer.SourceId, SkillOf(killer));
        }

        return death.Skill != 0 && death.At - death.HitAt <= BlowMilliseconds ? new AttackKey(player, death.SourceId, death.Skill) : new AttackKey(player, 0, NoHitSeen);
    }

    // A tick names only its effect: the skill's number with two more digits.
    private static int SkillOf(in CombatMetricDetailEvent blow) =>
        blow.SkillCode > 0 ? blow.SkillCode : (int)(blow.EventKey.BodyResourceEffectRef.RawId / 100);
}

// An enemy's skill on a player (skill 0: the game told no number).
internal readonly record struct AttackKey(int PlayerId, int SourceId, int Skill);

internal readonly record struct AttackSum(long Damage, int Hits, long Hardest, int Deaths)
{
    public static AttackSum operator +(AttackSum a, AttackSum b) => new(a.Damage + b.Damage, a.Hits + b.Hits, Math.Max(a.Hardest, b.Hardest), a.Deaths + b.Deaths);
}

// A player's part in a pull, for their DPS, DPS alive and time alive as the meter has them (build 158): their damage to the
// boss, the pull's time and how long they were dead in it (ms; null: no HP of theirs came). Of several pulls, those they were
// in; one without HP of theirs then counts as alive.
internal readonly record struct PullSum(long Damage, long Time, long? Dead)
{
    public double PerSecond => Time > 0 ? Damage * 1000d / Time : 0;

    // The time alive (ms), and the damage per second of it; NaN ("–") if it isn't known, or there was none.
    public double Alive => Dead is { } dead && Time > 0 ? Time - Math.Clamp(dead, 0, Time) : double.NaN;

    public double PerSecondAlive => Alive > 0 ? Damage * 1000 / Alive : double.NaN;

    public static PullSum operator +(PullSum a, PullSum b) => new(a.Damage + b.Damage, a.Time + b.Time, a.Dead is { } dead ? dead + (b.Dead ?? 0) : b.Dead);
}

// A death (scene ms) with the last hit without damage before it (skill 0: none yet).
internal readonly record struct PlayerDeath(int EntityId, long At, int SourceId, int Skill, long HitAt);

// Everyone's deaths in a scene's journal, as DomainEventApplier.Died tells them, and how long they were dead, as TimeAlive
// does, read on from where the last read stopped (as TimeAlive's: a live scene's only grows).
internal sealed class DeathReader
{
    private struct Life
    {
        public bool? Alive;
        public long? FirstAt;
        public long? DirectAt;
        public List<(long From, long? To)>? Dead;
        public (long At, int SourceId, int Skill) Hit;
    }

    private readonly Dictionary<int, Life> _lives = [];
    private readonly List<PlayerDeath> _deaths = [];
    private ObservedEventJournal? _journal;
    private long _start;
    private long _next;

    public IReadOnlyList<PlayerDeath> Read(SceneJournalSegment segment)
    {
        if (_journal != segment.Journal || _start != segment.StartObservationOrdinal || _next > segment.CurrentEndObservationOrdinalExclusive)
        {
            (_journal, _start, _next) = (segment.Journal, segment.StartObservationOrdinal, segment.StartObservationOrdinal);
            _lives.Clear();
            _deaths.Clear();
        }

        while (_next < segment.CurrentEndObservationOrdinalExclusive)
        {
            var read = segment.ReadEntries(new JournalCursor(_next), ScenePlaybackTimeline.DefaultReadBatchSize, entries =>
            {
                for (var i = 0; i < entries.Count; i++)
                {
                    var entry = entries[i];
                    // An enemy's hit without damage (a player's skills have 8 digits, a potion 7, but that's their own), not one
                    // evaded (type 1: CompactAvoidanceCanonicalizer).
                    if (entry.Domain == ObservedEventDomain.Combat && entry.Opcode == 0x0438 && entry.SourceEntityId != entry.TargetEntityId &&
                        entry.Combat is { Damage: 0, SkillCode: > 0 and < 10_000_000 } and not { HitCount: 0, Type: 1 })
                    {
                        CollectionsMarshal.GetValueRefOrAddDefault(_lives, entry.TargetEntityId, out _).Hit =
                            (ScenePlaybackTimeline.ResolveOffsetMilliseconds(entry), entry.SourceEntityId, entry.Combat.SkillCode);
                    }
                    else if (entry.Domain == ObservedEventDomain.EntityVital)
                    {
                        var (id, at) = (entry.EntityVital.EntityId, ScenePlaybackTimeline.ResolveOffsetMilliseconds(entry));
                        ref var life = ref CollectionsMarshal.GetValueRefOrAddDefault(_lives, id, out _);
                        if (!GroupFrameTracker.CountsHp(entry.Opcode, at, ref life.DirectAt))
                            continue;

                        life.FirstAt ??= at;
                        var alive = entry.EntityVital.CurrentHp > 0;
                        if (life.Alive == true && !alive)
                            _deaths.Add(new PlayerDeath(id, at, life.Hit.SourceId, life.Hit.Skill, life.Hit.At));
                        if (!alive && life.Alive != false)
                            (life.Dead ??= []).Add((at, null));
                        else if (alive && life.Alive == false)
                            life.Dead![^1] = (life.Dead[^1].From, at);
                        life.Alive = alive;
                    }
                }
            });
            if (read.Count == 0)
                break;

            _next = read.Cursor.NextObservationOrdinal;
        }

        return _deaths;
    }

    // How long a character was dead in a stretch of what was read, over all their ids; null without HP of theirs by its end.
    public long? DeadMilliseconds(IEnumerable<int> ids, long from, long to) => TimeAlive.DeadMilliseconds(ids.Select(id =>
    {
        var life = _lives.GetValueOrDefault(id);
        return new DeadStretches(null, 0, id, 0, life.FirstAt, null, life.Dead ?? []);
    }), from, to);
}
