using System.Runtime.InteropServices;
using Cloris.Aion2Flow.SceneRuntime.Journal;
using Cloris.Aion2Flow.SceneRuntime.Observation;
using Cloris.Aion2Flow.SceneRuntime.Playback;

namespace Cloris.Aion2Flow.SceneRuntime.Stores;

// How long a player was dead in a stretch of a scene (the details' "Time alive", the user's wish, 7 Dec 2026), from the
// journal like BuffUptime's deaths, live and from the history alike: from an HP update of 0 to their next one above 0,
// alive before their first. Party and force status HP within GroupFrameTracker.StatusHpHoldMilliseconds of a direct update
// is passed over, as the group frame does (GroupFrameTracker.CountsHp): it can still show the HP from before, which would
// read as a revive. One player's for the details (Read), everyone's for the meter's Time alive column (ReadAll), by the same
// pass.
public static class TimeAlive
{
    // Entries come a little out of time order at most: a read up to a time stops this far past it.
    private const long PastEndMilliseconds = 10_000;

    // The dead time inside [from, to] (scene ms); null when no HP update of theirs came by `to`.
    public static long? DeadMilliseconds(SceneJournalSegment segment, int entityId, long from, long to, CancellationToken token = default) =>
        Read(segment, entityId, null, to, token).DeadMilliseconds(from, to);

    // One character's dead time over all their ids (SameCharacterIds counts them as one): each id's up to the next one's
    // first HP update, as one who died on an id and came back on the next isn't dead meanwhile; null when none of them had
    // an HP update by `to`.
    // ponytail: a next id without an HP update cuts nothing (a death on the one before runs on to `to`); cut at its first
    // doing (SameCharacterIds.MembersOf) if that shows, for players outside your group.
    public static long? DeadMilliseconds(IEnumerable<DeadStretches> ids, long from, long to)
    {
        var known = ids.Where(static id => id.FirstAt is not null).OrderBy(static id => id.FirstAt).ToArray();
        long? dead = null;
        for (var i = 0; i < known.Length; i++)
        {
            var until = i + 1 < known.Length ? Math.Min(to, known[i + 1].FirstAt!.Value) : to;
            if (known[i].DeadMilliseconds(from, until) is { } more)
                dead = (dead ?? 0) + more;
        }

        return dead;
    }

    // The player's dead stretches in the segment, up to a little past `until` (scene ms; long.MaxValue: all of it). A live
    // scene's journal only grows: given an earlier read of the same segment and player (any other is left aside), the read
    // goes on from where that one stopped instead of from the scene's start (a pass over a long scene's 3.3 M entries took
    // 0.1 s, 7 Dec 2026).
    public static DeadStretches Read(SceneJournalSegment segment, int entityId, DeadStretches? resume = null, long until = long.MaxValue,
        CancellationToken token = default)
    {
        var earlier = resume is not null && resume.EntityId == entityId
            ? new AllDeadStretches(resume.Journal, resume.SegmentStart, resume.NextObservationOrdinal, new Dictionary<int, DeadStretches> { [entityId] = resume })
            : null;
        var all = Pass(segment, entityId, earlier, until, token);
        return all.Entities.TryGetValue(entityId, out var player)
            ? player with { NextObservationOrdinal = all.NextObservationOrdinal }
            : new DeadStretches(all.Journal, all.SegmentStart, entityId, all.NextObservationOrdinal, null, null, []);
    }

    // Everyone's dead stretches in one pass (the meter's Time alive column, the user's wish, 8 Dec 2026), each as a read of
    // them alone gives them; given an earlier read of the same segment, the read goes on from where that one stopped (the
    // 3.3 M entries' scene: 0.13 s from its start, 1 ms gone on over its last 20,000, 8,918 entities, 8 Dec 2026).
    public static AllDeadStretches ReadAll(SceneJournalSegment segment, AllDeadStretches? resume = null, long until = long.MaxValue,
        CancellationToken token = default) =>
        Pass(segment, 0, resume, until, token);

    // The one pass of both: from where `resume` stopped (else the segment's start), each HP update of `only`'s (0: everyone's)
    // goes to their stretches.
    private static AllDeadStretches Pass(SceneJournalSegment segment, int only, AllDeadStretches? resume, long until, CancellationToken token)
    {
        if (resume is null || resume.Journal != segment.Journal || resume.SegmentStart != segment.StartObservationOrdinal ||
            resume.NextObservationOrdinal > segment.CurrentEndObservationOrdinalExclusive)
            resume = null;
        var lives = new Dictionary<int, (long? FirstAt, long? DirectAt, List<(long From, long? To)> Stretches)>();
        var done = false;
        var cursor = resume is null ? segment.CreateCursor() : new JournalCursor(resume.NextObservationOrdinal);
        while (!done && cursor.NextObservationOrdinal < segment.CurrentEndObservationOrdinalExclusive)
        {
            var read = segment.ReadEntries(cursor, ScenePlaybackTimeline.DefaultReadBatchSize, entries =>
            {
                for (var i = 0; i < entries.Count; i++)
                {
                    token.ThrowIfCancellationRequested();
                    var entry = entries[i];
                    var at = ScenePlaybackTimeline.ResolveOffsetMilliseconds(entry);
                    if (at - PastEndMilliseconds > until)
                    {
                        done = true;
                        return;
                    }

                    if (entry.Domain != ObservedEventDomain.EntityVital || only != 0 && entry.EntityVital.EntityId != only)
                        continue;

                    var entityId = entry.EntityVital.EntityId;
                    ref var life = ref CollectionsMarshal.GetValueRefOrAddDefault(lives, entityId, out var seen);
                    if (!seen)
                    {
                        if (resume is not null && resume.Entities.TryGetValue(entityId, out var earlier))
                            life = (earlier.FirstAt, earlier.DirectAt, new List<(long From, long? To)>(earlier.Stretches));
                        else
                            life.Stretches = [];
                    }

                    if (!GroupFrameTracker.CountsHp(entry.Opcode, at, ref life.DirectAt))
                        continue;

                    life.FirstAt ??= at;
                    var stretches = life.Stretches;
                    var dead = stretches.Count > 0 && stretches[^1].To is null;
                    if (entry.EntityVital.CurrentHp <= 0 && !dead)
                        stretches.Add((at, null));
                    else if (entry.EntityVital.CurrentHp > 0 && dead)
                        stretches[^1] = (stretches[^1].From, at);
                }
            });
            if (read.Count == 0)
                break;

            cursor = read.Cursor;
        }

        // A read that stopped early can't be gone on from: it left the rest of its last batch.
        var next = done ? long.MaxValue : cursor.NextObservationOrdinal;
        var entities = resume is null ? new Dictionary<int, DeadStretches>(lives.Count) : new Dictionary<int, DeadStretches>(resume.Entities);
        foreach (var (id, life) in lives)
            entities[id] = new DeadStretches(segment.Journal, segment.StartObservationOrdinal, id, next, life.FirstAt, life.DirectAt, life.Stretches);
        return new AllDeadStretches(segment.Journal, segment.StartObservationOrdinal, next, entities);
    }
}

// A player's dead stretches as read so far (scene ms; To null: still dead), where the read stopped, and their first HP
// update counted.
public sealed record DeadStretches(ObservedEventJournal? Journal, long SegmentStart, int EntityId, long NextObservationOrdinal, long? FirstAt,
    long? DirectAt, IReadOnlyList<(long From, long? To)> Stretches)
{
    // The dead time inside [from, to]; updates after `to` don't count, so a stretch still open there (a wipe) ends at it.
    // Null when no HP update of theirs came by `to`.
    public long? DeadMilliseconds(long from, long to)
    {
        if (FirstAt is not { } first || first > to)
            return null;

        long dead = 0;
        foreach (var (start, end) in Stretches)
            dead += Math.Max(0, Math.Min(end ?? to, to) - Math.Max(start, from));
        return dead;
    }
}

// Everyone's dead stretches as read so far (TimeAlive.ReadAll) and where the read stopped: each entity with an HP update
// counted, as a read of them alone has them (its own stopping point aside, that of the read that last changed it).
public sealed record AllDeadStretches(ObservedEventJournal? Journal, long SegmentStart, long NextObservationOrdinal, IReadOnlyDictionary<int, DeadStretches> Entities)
{
    // As DeadStretches.DeadMilliseconds; null for one with no HP update.
    public long? DeadMilliseconds(int entityId, long from, long to) =>
        Entities.TryGetValue(entityId, out var entity) ? entity.DeadMilliseconds(from, to) : null;
}
