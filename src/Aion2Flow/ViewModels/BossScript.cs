using Cloris.Aion2Flow.Services;

namespace Cloris.Aion2Flow.ViewModels;

// One boss's fight for the frame "Next mechanic": the mechanics he opened so far, and what comes next. What he casts right
// now is certain, as the server tells each cast when it begins; what follows isn't told, it's read off the remembered
// fights (BossMechanics): most bosses go by a script. Wherever the fight's last mechanic stands in his, the one that came
// next gets a vote: six times as many for each further mechanic before it that's the same too (up to four in all), more the
// nearer the boss's HP was, a tenth in a fight of another version of him (normal, hard). As time goes by the places drop
// out whose next cast should have begun by now. Only the mechanics the player ticked count, however few: where none comes
// within a minute, nothing is told (build 156). Plain swings that follow each other closely are one in the fights; the player
// who ticked them is told each one that's cast, but no next one while more of the same may follow.
// Tried on 380 recorded fights with the ticks as at first, each told from the others only (28 Dec 2026): it told something
// in 94 % of the seconds, right in 70 % of those, and in 36 % as good as certain, right in 93 %; at Ludra on hard right in
// 80 % and 95 %. Where it was right, 9 in 10 of its times were within 0.4 s. With one to five ticked per boss it was as good
// as certain in 6 to 17 %, right in 92 to 96 %.
internal sealed class BossScript(BossMechanics mechanics, int boss)
{
    // Casts of the same mechanic, or of two of one name by two casters, this close belong together.
    private const long SameWithinMilliseconds = 2_500;
    // How long a cast may be overdue before its place in the remembered fights is given up.
    private const long OverdueMilliseconds = 1_000;
    // What comes later than this from now isn't told.
    private const long AheadMilliseconds = 60_000;
    // Votes for the same mechanic agree on its time within this.
    private const long AgreeMilliseconds = 2_000;
    // The votes' weights: what a further mechanic in common multiplies them by, up to how many count, the HP (in %) at which
    // a place counts half, and what another version of the boss counts.
    private const int CommonRun = 4;
    private const double PerCommon = 6, HpWidth = 4, OtherVersion = 0.1;
    // From this share of the votes on, for the mechanic and its time, the next one is as good as certain. Two votes more
    // count against it: one as heavy as a place with nothing else in common, so a few weak ones never make it certain, and
    // one this heavy to the heaviest, so a single place never does.
    private const double SureShare = 0.8, Doubt = 0.3;

    public enum Certainty { Running, Sure, Maybe }

    // At: when it lands, ms.
    public readonly record struct Coming(int Key, long At, Certainty Certainty);

    // Next: what lands first of what runs and what comes. Then: what lands after it; or, while Next is only likely, Or: what
    // it may be instead. Last: the one that landed last.
    public readonly record struct Rows(Coming? Next, Coming? Then, int? Or, Coming? Last);

    private sealed class Opened(int key, int caster, long at, double hpPercent, bool wentOff)
    {
        public int Key => key;
        public int Caster => caster;
        public double HpPercent => hpPercent;
        // When it goes off or went off, and its last cast's.
        public long At = at, LastAt = at;
        public bool WentOff = wentOff;
        // It ended before it landed.
        public bool Over;
    }

    // One place's vote: its weight, how long after it the next cast went off and which, and the two shown ones after it (key
    // 0: none until the end of its fight, and how long after it that was).
    private readonly record struct Vote(double Weight, long NextAfter, int NextKey, (int Key, long After) Shown, (int Key, long After) Then);

    private readonly List<Opened> _opened = [];
    // The plain ones (BossMechanics.IsPlain) cast by cast, for the rows: what's being cast, and the last that went off of each.
    private readonly List<(int Key, int Caster, long At, bool WentOff)> _plain = [];
    private readonly List<Vote> _votes = [];
    // What was shown when they were counted (BossMechanics.Version).
    private int _countedAt;

    public int Boss => boss;

    // When the last cast that opened a mechanic went off or will.
    public long LastAt => _opened.Count > 0 ? _opened.Max(static opened => opened.LastAt) : 0;

    // His HP (in %) at his last mechanic.
    public double HpPercent => _opened.Count > 0 ? _opened[^1].HpPercent : 100;

    // A cast of his or of a helper's (caster) that goes off at `at`: now, or later while it's being cast.
    public void Cast(int skill, int caster, long at, double hpPercent, bool wentOff)
    {
        var (key, opens) = (mechanics.KeyOf(skill), mechanics.OpenedBy(skill) is not null);
        if (opens && mechanics.IsPlain(key))
        {
            _plain.RemoveAll(cast => cast.Key == key && (cast.WentOff ? wentOff : cast.Caster == caster));
            _plain.Add((key, caster, at, wentOff));
        }

        if (opens && _opened.FindLast(opened => !opened.Over && Math.Abs(at - opened.LastAt) <= SameWithinMilliseconds
            && (opened.Key == key || opened.Caster != caster && mechanics.AreAlike(opened.Key, key))) is { } same)
        {
            if (wentOff && !same.WentOff)
                (same.At, same.WentOff) = (at, true);
            same.LastAt = Math.Max(same.LastAt, at);
            return;
        }

        if (mechanics.Ends(skill) && _opened.FindLast(opened => !opened.Over && opened.At + mechanics.LandsAfter(opened.Key) > at
            && mechanics.AreAlike(opened.Key, key)) is { } running)
            running.Over = true;
        if (!opens)
            return;

        var index = _opened.Count;
        while (index > 0 && _opened[index - 1].At > at)
            index--;
        _opened.Insert(index, new Opened(key, caster, at, hpPercent, wentOff));
        CountVotes();
    }

    // His cast was broken off.
    public void Stop(int skill)
    {
        if (mechanics.OpenedBy(skill) is not { } key)
            return;

        _plain.RemoveAll(cast => cast.Key == key && !cast.WentOff);
        if (_opened.FindLastIndex(opened => opened.Key == key && !opened.WentOff) is >= 0 and var index)
        {
            _opened.RemoveAt(index);
            CountVotes();
        }
    }

    // A helper is gone, and with him what he hadn't finished: Ludra's still begins a wave as he goes.
    public void Gone(int caster)
    {
        _plain.RemoveAll(cast => cast.Caster == caster && !cast.WentOff);
        if (_opened.RemoveAll(opened => opened.Caster == caster && !opened.WentOff) > 0)
            CountVotes();
    }

    // The fight so far, to tell the next by.
    public BossMechanics.Step[] Steps => [.. _opened.Where(static opened => opened.WentOff).Select(static opened => new BossMechanics.Step(opened.Key, opened.At, opened.HpPercent))];

    // forecast: what comes next too, by the remembered fights; else only what the server told (build 155).
    public Rows Read(long now, bool forecast = true)
    {
        if (_countedAt != mechanics.Version)
            CountVotes();
        var coming = new List<Coming>();
        Coming? last = null;
        foreach (var opened in _opened)
        {
            if (!opened.Over && !mechanics.IsPlain(opened.Key))
                Add(opened.Key, opened.At);
        }

        foreach (var cast in _plain)
            Add(cast.Key, cast.At);

        int? or = null;
        if (forecast && Next(now) is var (next, other, after))
        {
            coming.Add(next with { At = Math.Max(next.At, now) });
            if (next.Certainty == Certainty.Maybe && other is not null)
                or = other;
            else if (after is { } then)
                coming.Add(then with { At = Math.Max(then.At, now) });
        }

        coming.Sort(static (a, b) => (a.At, a.Key).CompareTo((b.At, b.Key)));
        return new Rows(coming.Count > 0 ? coming[0] : null, coming.Count > 1 ? coming[1] : null, coming.Count == 1 ? or : null, last);

        void Add(int key, long at)
        {
            if (!mechanics.IsShown(key))
                return;

            var it = new Coming(key, at + mechanics.LandsAfter(key), Certainty.Running);
            if (it.At > now)
                coming.Add(it);
            else if (last is not { } before || (it.At, it.Key).CompareTo((before.At, before.Key)) >= 0)
                last = it;
        }
    }

    private void CountVotes()
    {
        _votes.Clear();
        _countedAt = mechanics.Version;
        if (_opened.Count == 0)
            return;

        var now = _opened[^1];
        foreach (var (fight, index) in mechanics.Places(now.Key))
        {
            if (!mechanics.TellsOf(fight.Boss, boss))
                continue;

            var steps = fight.Steps;
            var common = 1;
            while (common < CommonRun && common < _opened.Count && common <= index && steps[index - common].Key == _opened[^(common + 1)].Key)
                common++;
            var apart = (steps[index].HpPercent - now.HpPercent) / HpWidth;
            var next = NextShown(index);
            _votes.Add(new Vote(Math.Pow(PerCommon, common) / (1 + apart * apart) * (fight.Boss == boss ? 1 : OtherVersion), After(index + 1), steps[index + 1].Key,
                Shown(next), Shown(next < 0 ? next : NextShown(next))));

            int NextShown(int step) => Array.FindIndex(steps, step + 1, later => mechanics.IsShown(later.Key));

            (int, long) Shown(int step) => step < 0 ? (0, After(steps.Length - 1)) : (steps[step].Key, After(step));

            long After(int step) => steps[step].At - steps[index].At;
        }
    }

    // What the votes say comes next: the mechanic (when it lands), what else it may be, and the one after.
    private (Coming Next, int? Other, Coming? Then)? Next(long now)
    {
        if (_opened.Count == 0)
            return null;

        var last = _opened[^1].At;
        var latest = now - last + AheadMilliseconds;
        var votes = _votes.FindAll(vote => vote.NextAfter - mechanics.CastTime(vote.NextKey) >= now - last - OverdueMilliseconds);
        if (Winner(votes.ConvertAll(static vote => (vote.Weight, vote.Shown)), latest) is not var (key, after, share, other)
            || mechanics.IsPlain(key) && _opened.Exists(opened => opened.Key == key && now - opened.LastAt <= SameWithinMilliseconds))
            return null;

        var then = Winner(votes.FindAll(vote => vote.Shown.Key == key).ConvertAll(static vote => (vote.Weight, vote.Then)), latest);
        return (Landing(key, after, share), other, then is { } second ? Landing(second.Key, second.After, Math.Min(share, second.Share)) : null);

        Coming Landing(int mechanic, long goesOffAfter, double certain) =>
            new(mechanic, last + goesOffAfter + mechanics.LandsAfter(mechanic), certain >= SureShare ? Certainty.Sure : Certainty.Maybe);
    }

    // The mechanic most votes say comes by then (latest, ms after the last one), the middle of its times (each as heavy as its
    // vote), the share of the votes that agree on it and its time, and the second. Null: none comes by then, or most say so.
    private static (int Key, long After, double Share, int? Other)? Winner(List<(double Weight, (int Key, long After) Mechanic)> votes, long latest)
    {
        var near = votes.FindAll(vote => vote.Mechanic.Key != 0 && vote.Mechanic.After <= latest);
        var none = votes.Where(vote => vote.Mechanic.After > latest).Sum(static vote => vote.Weight);
        var sums = new Dictionary<int, double>();
        foreach (var (weight, mechanic) in near)
            sums[mechanic.Key] = sums.GetValueOrDefault(mechanic.Key) + weight;
        var order = sums.OrderByDescending(static sum => sum.Value).ThenBy(static sum => sum.Key).ToArray();
        if (order.Length == 0 || none > order[0].Value)
            return null;

        var (key, most) = order[0];
        var its = near.FindAll(vote => vote.Mechanic.Key == key);
        var (after, sofar) = (0L, 0d);
        foreach (var (weight, mechanic) in its.OrderBy(static vote => vote.Mechanic.After).ThenBy(static vote => vote.Weight))
        {
            after = mechanic.After;
            if ((sofar += weight) >= most / 2)
                break;
        }

        var agree = its.Where(vote => Math.Abs(vote.Mechanic.After - after) <= AgreeMilliseconds).Sum(static vote => vote.Weight);
        return (key, after, agree / (sums.Values.Sum() + none + PerCommon + Doubt * near.Max(static vote => vote.Weight)), order.Length > 1 ? order[1].Key : null);
    }
}
