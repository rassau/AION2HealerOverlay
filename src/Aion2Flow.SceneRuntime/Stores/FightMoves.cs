using System.Numerics;
using Cloris.Aion2Flow.SceneRuntime.Combat;
using Cloris.Aion2Flow.SceneRuntime.Journal;
using Cloris.Aion2Flow.SceneRuntime.Observation;
using Cloris.Aion2Flow.SceneRuntime.Playback;

namespace Cloris.Aion2Flow.SceneRuntime.Stores;

// What the MVP frame (the user's wish, 7 Dec 2026) reads of a boss fight besides its snapshot, live or from the history: each
// player's perfect dodges (PerfectDodge: each dodge once, however many hits it caught; evades don't count since 11 Dec 2026),
// how far they moved and whether they were dead at any moment of it. The distance goes by the group positions the journal
// keeps (yours, your party's and your force's, at most one a second each): a renewal's (0x2B38: where they stood up to
// seconds before) is left out, a position counts only once it is 3 m from the last one counted (the kinds of positions agree
// to a metre or three), a step faster than 40 m/s is a teleport and counts nothing, and an HP of 0 ends the walk until the
// first position alive again.
// ponytail: one pass over the scene's journal per fight end (as RememberSeenLevels); start at the fight's first ordinal if that lags.
// ponytail: straight lines between positions about 1 s apart; curves read short.
public static class FightMoves
{
    public const double NoiseMeters = 3;
    public const double TeleportMetersPerSecond = 40;
    public const ushort RenewalOpcode = 0x2B38;
    // Entries come a little out of time order at most: the read stops this far past the fight's end.
    private const long PastEndMilliseconds = 10_000;

    // PerfectDodges: the dodges that caught at least one attack on them. Meters: null without a position of theirs in the
    // fight. Died: dead at any moment of it, also from its start.
    public readonly record struct Moves(int PerfectDodges, double? Meters, bool Died);

    // The players' moves in [from, to] (scene ms).
    public static Dictionary<int, Moves> Read(SceneJournalSegment journal, EventSegment<CombatMechanicEventRecord> mechanics, long from, long to,
        IReadOnlyCollection<int> players, CancellationToken token)
    {
        var walks = new Dictionary<int, Walk>();
        foreach (var player in players)
            walks.TryAdd(player, new Walk());
        var cursor = journal.CreateCursor();
        var done = false;
        while (!done && cursor.NextObservationOrdinal < journal.CurrentEndObservationOrdinalExclusive)
        {
            var read = journal.ReadEntries(cursor, ScenePlaybackTimeline.DefaultReadBatchSize, entries =>
            {
                token.ThrowIfCancellationRequested();
                for (var i = 0; i < entries.Count; i++)
                {
                    var entry = entries[i];
                    var at = ScenePlaybackTimeline.ResolveOffsetMilliseconds(entry);
                    if (at - PastEndMilliseconds > to)
                    {
                        done = true;
                        return;
                    }

                    if (at > to)
                        continue;

                    // Party and force status still showing the HP from before is passed over, as for the meter's deaths.
                    if (entry.Domain == ObservedEventDomain.EntityVital && walks.TryGetValue(entry.EntityVital.EntityId, out var walk) &&
                        GroupFrameTracker.CountsHp(entry.Opcode, at, ref walk.DirectAt))
                        walk.Vital(inFight: at >= from, dead: entry.EntityVital.CurrentHp <= 0);
                    else if (at >= from && entry.Domain == ObservedEventDomain.State && entry.State.StateCode == StateCodes.Position && entry.Opcode != RenewalOpcode &&
                             walks.TryGetValue(entry.State.EntityId, out walk))
                    {
                        var position = StateCodes.UnpackPosition(entry.State.Value0, entry.State.Value1);
                        walk.Moved(at, new Vector2(position.X, position.Y) / 100);
                    }
                }
            });
            if (read.Count == 0)
                break;

            cursor = read.Cursor;
        }

        // Each perfect dodge on a player once, however many of its records (the hits it caught) are in the fight.
        var dodges = new Dictionary<int, int>();
        var seen = new HashSet<(int Target, int Marker)>();
        foreach (ref readonly var mechanic in mechanics)
        {
            if (mechanic.ObservedAtMilliseconds >= from && mechanic.ObservedAtMilliseconds <= to && PerfectDodge.Is(mechanic.Observation) &&
                walks.ContainsKey(mechanic.TargetId) && PerfectDodge.IsNew(seen, mechanic.TargetId, mechanic.Observation.Marker))
                dodges[mechanic.TargetId] = dodges.GetValueOrDefault(mechanic.TargetId) + 1;
        }

        var moves = new Dictionary<int, Moves>();
        foreach (var (player, walk) in walks)
            moves[player] = new Moves(dodges.GetValueOrDefault(player), walk.Seen ? walk.Meters : null, walk.Died || walk.DeadAtStart);
        return moves;
    }

    // One player's way through the fight (positions in m on the map's plane).
    private sealed class Walk
    {
        private Vector2? _anchor;
        private (long At, Vector2 Position)? _previous;
        private bool _dead;
        // Their last direct HP update (GroupFrameTracker.CountsHp).
        public long? DirectAt;

        public double Meters { get; private set; }
        public bool Seen { get; private set; }
        public bool Died { get; private set; }
        // Dead as the fight started: their last HP before it was 0.
        public bool DeadAtStart { get; private set; }

        public void Vital(bool inFight, bool dead)
        {
            _dead = dead;
            if (!inFight)
                DeadAtStart = dead;
            if (!dead)
                return;

            Died |= inFight;
            (_anchor, _previous) = (null, null);
        }

        public void Moved(long at, Vector2 position)
        {
            Seen = true;
            if (_dead)
                return;

            var previous = _previous;
            _previous = (at, position);
            if (previous is { } last && Vector2.Distance(last.Position, position) > TeleportMetersPerSecond * (at - last.At) / 1000d)
            {
                _anchor = position;
                return;
            }

            if (_anchor is not { } anchor)
            {
                _anchor = position;
                return;
            }

            var step = Vector2.Distance(anchor, position);
            if (step < NoiseMeters)
                return;

            Meters += step;
            _anchor = position;
        }
    }
}
