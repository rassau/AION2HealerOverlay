namespace Cloris.Aion2Flow.Services.Rotation;

// One node's numbers: its path root..node looped for the loop length and walked once, each in seeded worlds that draw
// Discharge's offers and Condemnation's resets while every hit keeps its expected value. Walk (pass 1) decides what is
// cast when; Value (pass 2) prices every event. Not thread-safe: one simulator per thread.
public sealed class RotationSimulator(PlayerStats stats, TargetModel target)
{
    // The reference's tolerances (engine_worlds.py): a ready time or an offer's window within 1e-9 ms counts as reached, a
    // proc's gap within 1e-6 ms.
    private const double Eps = 1e-9, ProcEps = 1e-6;
    // A chain child cast this long after its parent, or after more than one woven cast, is unusual (model.md 3.3).
    private const double UsualChainMs = 1_600;
    internal const string StaggerKey = "Stagger";
    private static readonly AuraEffect Staggered = new() { Staggered = true };

    private readonly PlayerStats _stats = stats;
    private readonly TargetModel _target = target;
    private readonly ClericKit _kit = new(stats, target);
    // Expected values per hit and state: a run sees a few hundred distinct pairs.
    private readonly Dictionary<(HitPart, HitState), (double Mean, double Variance)> _values = [];

    // A node's numbers: path[^1] is the node, its ClosingDelayMs the way back to the root; every pass walks the path with its
    // back loops, the node's own included (BackLoop.Expand). seen gathers what each Remove node on the path finds open, in
    // every run and world. worlds: a fixed number; 0: worlds are added until the loop's DPS is known to 0.2 % (8 to 128),
    // and one is enough when no draw decided anything. cancel is checked in every pass and every cast, so even a world of
    // millions of casts stops.
    // ponytail: no cap on the casts of a world: a loop of 1-ms passes, or cooldowns cut to almost nothing, takes seconds
    // and gigabytes until a newer submission stops it; cap the passes if that ever bites.
    public PathResult Run(RotationNodeSpec[] path, double loopMinutes, Dictionary<int, HashSet<string>>? seen = null,
        int worlds = 0, CancellationToken cancel = default)
    {
        var horizon = loopMinutes * 60_000;
        var last = path.Length - 1;
        List<double> damage = [];
        List<CastValue> own = [];
        double variance = 0, pathDamage = 0, landed = 0, nodeAt = 0, passes = 0;
        var visits = new int[path.Length];
        var casts = new int[path.Length];
        var reasons = new int[path.Length, Walked.SkipReasons];
        var luck = new bool[path.Length];
        var flags = _target.IsPlayer ? RotationFlags.Untested : RotationFlags.None;
        var warnings = NodeWarnings.None;
        do
        {
            var world = damage.Count;
            var loop = Walk(path, horizon, world, seen, cancel: cancel);
            var looped = Value(loop, horizon, horizon, cancel);
            var once = Walk(path, double.PositiveInfinity, world, seen, cancel: cancel);
            // The node's first cast in the single pass (its back loop casts it again), else its first visit: its time and
            // what had landed by then.
            var first = once.Casts.FindIndex(cast => cast.Step == last);
            var at = first >= 0 ? once.Casts[first].At : once.FirstAt[last];
            var walked = Value(once, double.PositiveInfinity, at + Eps, cancel);
            damage.Add(looped.Damage);
            variance += looped.Variance;
            pathDamage += walked.Damage;
            landed += walked.Landed;
            nodeAt += at;
            passes += loop.Passes;
            if (first >= 0)
                own.Add(walked.Casts[first].Value(1));
            for (var i = 0; i < path.Length; i++)
            {
                visits[i] += loop.Visits[i];
                casts[i] += loop.Done[i];
                luck[i] |= loop.Luck[i] || once.Luck[i];
                for (var r = 0; r < Walked.SkipReasons; r++)
                    reasons[i, r] += loop.Reasons[i, r];
            }

            flags |= loop.Flags | once.Flags;
            warnings |= loop.Warnings[last] | once.Warnings[last];
        }
        while (worlds > 0 ? damage.Count < worlds : Array.IndexOf(luck, true) >= 0 && !Settled(damage));

        var n = damage.Count;
        var mean = damage.Average();
        var between = damage.Sum(d => (d - mean) * (d - mean)) / n;
        var steps = new StepResult[path.Length];
        for (var i = 0; i < steps.Length; i++)
        {
            SkipReason? reason = null;
            for (var r = 0; r < Walked.SkipReasons; r++)
            {
                if (reasons[i, r] > (reason is { } most ? reasons[i, (int)most] : 0))
                    reason = (SkipReason)r;
            }

            steps[i] = new StepResult((double)visits[i] / n, (double)casts[i] / n, luck[i], reason);
        }

        if (casts[last] == 0)
            flags |= RotationFlags.NeverCast;
        var cast = own.Count == 0
            ? new CastValue(0, 0, 0, 0, 0, 0, 0, 0, 0)
            : new CastValue(own.Average(c => c.Mean), Math.Sqrt(own.Average(c => c.Sd * c.Sd)), own.Average(c => c.Direct), own[^1].Ticks,
                own.Average(c => c.Tick), own[^1].Strikes, own.Average(c => c.Strike), own.Average(c => c.Procs), (double)own.Count / n);
        return new PathResult(mean / (horizon / 1_000), mean > 0 ? Math.Sqrt(variance / n + between) / mean : 0, n, pathDamage / n,
            landed / n, nodeAt / n, cast, steps, flags, warnings, passes / n);
    }

    // One cast from a fresh state at the palette levels, its procs included, chains and conditions ignored (the palette's
    // hover).
    public CastValue ExpectedCast(int skillId)
    {
        var walked = Walk([new RotationNodeSpec(0, null, RotationNodeKind.Skill, skillId, 0, 0, null)], double.PositiveInfinity, 0, null,
            conditions: false);
        return Value(walked, double.PositiveInfinity, double.PositiveInfinity).Casts[0].Value(1);
    }

    // One run of a path in one world: the loop (horizonMs = T) or the single pass (horizonMs = ∞), each pass the path with
    // its back loops (BackLoop.Expand; one cut there is flagged). Every cast is whole; the draws decide offers and resets
    // (engine_worlds.walk). Without conditions every skill node is cast. trail: every visit kept (Walked.Trail).
    internal Walked Walk(RotationNodeSpec[] path, double horizonMs, int world, Dictionary<int, HashSet<string>>? seen, bool conditions = true,
        bool trail = false, CancellationToken cancel = default)
    {
        var once = double.IsPositiveInfinity(horizonMs);
        var closingMs = path[^1].ClosingDelayMs;
        var (steps, cut) = BackLoop.Expand(path);
        var w = new Walked(path.Length, world) { Flags = cut ? RotationFlags.LoopsCut : RotationFlags.None, Trail = trail ? [] : null };
        double clock = 0;
        for (var pass = 0; once ? pass == 0 : clock < horizonMs; pass++)
        {
            cancel.ThrowIfCancellationRequested();
            w.Passes++;
            double start = clock, spent = 1;                 // 1 while the last skill node was cast: its delays are spent
            var endless = false;
            foreach (var (i, delay) in steps)
            {
                var node = path[i];
                clock += spent * delay;
                if (clock >= horizonMs)
                    return w;

                var seq = w.Visit(i, clock);
                if (node.Kind != RotationNodeKind.Skill)
                {
                    Buff(node, i, clock, seq, w, seen);      // no time; spent unchanged
                    continue;
                }

                var spec = _kit.Cast(node.SkillId);
                if (conditions && Blocked(spec, i, clock, seq, w) is { } reason)
                {
                    w.Reasons[i, (int)reason]++;
                    spent = 0;
                    continue;
                }

                Apply(spec, i, pass, clock, seq, w);
                endless |= w.ReadyAt(spec.SkillId) <= clock; // ready again at once: no cooldown, or a reset
                spent = 1;
            }

            clock += spent * closingMs;
            if (once || clock - start >= 1)
                continue;

            if (endless)                                     // the guard: a pass of no length that would repeat forever
            {
                w.Flags |= RotationFlags.LoopTakesNoTime;
                break;
            }

            if (NextReady(w, clock) is not { } next)         // else on to the first cooldown that ends
            {
                w.Flags |= w.Casts.Count == 0 ? RotationFlags.NeverCast : RotationFlags.Stalls;
                break;
            }

            clock = next;
        }

        return w;
    }

    // Every event of one world's run, booked to the cast that made it: direct hits at their own (time, sequence) state; DoT
    // ticks at the cast's state without the windows it opened (D3), a later cast of the skill dropping the ticks after it;
    // summon strikes with the owner's windows of the summoning and the target's live; then the kit's procs on the pressed
    // hits in (time, sequence) order. Counts the events before horizonMs; landed: those at or before landedBy.
    internal (double Damage, double Variance, double Landed, Booked[] Casts) Value(Walked w, double horizonMs, double landedBy,
        CancellationToken cancel = default)
    {
        var books = new Booked[w.Casts.Count];
        double damage = 0, variance = 0, landed = 0;
        List<(double At, int Seq, int Cast)> pressed = [];
        foreach (var cast in w.Casts)
        {
            cancel.ThrowIfCancellationRequested();
            var spec = _kit.Cast(cast.SkillId);
            ref var book = ref books[cast.Index];
            foreach (var part in spec.Hits)
            {
                var at = cast.At + part.OffsetMs;
                var seq = part.OffsetMs == 0 ? cast.Seq : int.MaxValue;
                // The cast's own hit lands before the windows it opens, but still in a window its recast replaces: Chain
                // of Torment's direct hit takes no bracket from the CoT it lays (30 Nov 2026, all its hits).
                var seen = part.OffsetMs == 0 ? cast.Seq - 1 : int.MaxValue;
                var hit = Of(_kit.Resolve(part, at, seen, w.Auras), w.Auras.StateAt(at, seen));
                if (Add(at, hit, ref book))
                    book.Direct += hit.Mean;
                if (spec.Pressed)
                    pressed.Add((at, seq, cast.Index));
            }

            if (spec.Dot is { } dot)
            {
                var replaced = double.PositiveInfinity;          // the skill's next cast drops the ticks after it
                for (var c = cast.Index + 1; c < w.Casts.Count; c++)
                {
                    if (w.Casts[c].SkillId == cast.SkillId)
                    {
                        replaced = w.Casts[c].At;
                        break;
                    }
                }

                var tick = Of(new HitPart(HitForm.Tick, dot.FlatPerTick, dot.PctPerTick), w.Auras.StateAt(cast.At, cast.Seq, excludeOpenedBy: cast.Index));
                book.Tick = tick.Mean;
                for (var k = 0; k < dot.Ticks; k++)
                {
                    var at = cast.At + 1_050 + 1_000 * k;
                    if (at > replaced)
                        break;
                    if (Add(at, tick, ref book))
                        book.Ticks++;
                }
            }

            if (spec.Summon is { } summon)
            {
                var struck = _kit.Resolve(summon.Strike, cast.At, cast.Seq, w.Auras);     // its Critical as summoned
                for (var k = 0; k < summon.Strikes; k++)
                {
                    var at = cast.At + summon.FirstMs + summon.StepMs * k;
                    var strike = Of(struck, w.Auras.StateAt(at, int.MaxValue, (cast.At, cast.Seq)));
                    if (Add(at, strike, ref book))
                    {
                        book.Strikes++;
                        book.Strike += strike.Mean;
                    }
                }
            }
        }

        pressed.Sort();
        var procs = _kit.Procs;
        Span<double> lastProc = stackalloc double[procs.Count];
        lastProc.Fill(double.NegativeInfinity);
        foreach (var (at, seq, cast) in pressed)
        {
            for (var p = 0; p < procs.Count; p++)
            {
                var proc = procs[p];
                if (at - lastProc[p] < proc.CooldownMs - ProcEps || proc.NeedsAura is { } aura && w.Auras.On(aura, at, seq) is null)
                    continue;

                lastProc[p] = at;
                var landsAt = at + proc.LagMs;
                var (mean, spread) = Of(_kit.Resolve(proc.Hit, landsAt, int.MaxValue, w.Auras), w.Auras.StateAt(landsAt, int.MaxValue));
                if (Add(landsAt, (proc.PerHit * mean, proc.PerHit * spread), ref books[cast]))
                    books[cast].Procs += proc.PerHit * mean;
            }
        }

        return (damage, variance, landed, books);

        bool Add(double at, (double Mean, double Variance) value, ref Booked book)
        {
            if (at >= horizonMs)
                return false;

            damage += value.Mean;
            variance += value.Variance;
            book.Variance += value.Variance;
            if (at <= landedBy)
                landed += value.Mean;
            return true;
        }
    }

    // Why a skill node can't be cast at (t, seq), in this order (null: it can be); a step whose fate hangs on a draw gets
    // its luck mark.
    private SkipReason? Blocked(CastSpec spec, int i, double t, int seq, Walked w)
    {
        if (w.Drawn.Contains(spec.SkillId))
            w.Luck[i] = true;                                // its ready time hangs on the last reset's draw
        if (spec.SkipWhileOn is { } on && w.Auras.On(on, t, seq) is not null)
            return SkipReason.AlreadyOn;
        if (w.ReadyAt(spec.SkillId) > t + Eps)
            return SkipReason.Cooldown;
        if (spec.Chain is not { } chain)
            return null;

        if (chain.After is not null)
        {
            if (spec.OfferChance is > 0 and < 1)
                w.Luck[i] = true;
            if (!w.Offers.TryGetValue(spec.SkillId, out var offer))
                return SkipReason.NotAfterParent;
            if (!offer.Offered)
                return SkipReason.NotOffered;
            if (t < offer.FromMs - Eps || t > offer.ToMs + Eps)
                return SkipReason.OutsideWindow;
        }

        // Condemnation: while Chain of Torment is on, or up to its grace after it ended [R].
        if (chain.NeedsTargetAura is { } aura && w.Auras.On(aura, t, seq) is null && !(w.Auras.EndOf(aura, t, seq) is { } end && t <= end + chain.GraceMs))
            return SkipReason.NeedsTargetAura;
        if (chain.NeedsStagger && w.Auras.On(StaggerKey, t, seq) is null)
            return SkipReason.NeedsStagger;
        return null;
    }

    // A cast at (t, seq): its cooldown (kept by a drawn reset), its windows, the cooldown shifts, its chain children's
    // offers (drawn), its stagger points, the warnings and marks.
    private void Apply(CastSpec spec, int i, int pass, double t, int seq, Walked w)
    {
        var id = spec.SkillId;
        var index = w.Casts.Count;
        w.Casts.Add(new CastAt(index, i, id, t, seq, pass));
        w.Done[i]++;
        var ordinal = w.Ordinals[id] = w.Ordinals.GetValueOrDefault(id) + 1;
        if (w.LastAt.TryGetValue(id, out var lastAt) && t - lastAt < spec.RepeatWarnMs)
            w.Warnings[i] |= NodeWarnings.FasterThanMeasured;  // Judgment Thunder sooner than ever measured (D6)
        w.LastAt[id] = t;

        if (spec.CooldownMs > 0)
        {
            var ready = t + spec.CooldownMs * (1 - w.Auras.CooldownCutAt(t, seq));
            if (spec.ResetsOnCritical)
            {
                // Its own Critical resets it: the chance that prices its damage (D4), drawn per world.
                var chance = DamageModel.CritChance(_kit.Resolve(spec.Hits[0], t, seq, w.Auras), w.Auras.StateAt(t, seq), _target);
                if (chance is > 0 and < 1)
                    w.Drawn.Add(id);
                else
                    w.Drawn.Remove(id);
                if (chance >= 1 || Draws.Uniform(w.World, Draws.Reset, id, ordinal) < chance)
                    ready = t;
            }

            w.Ready[id] = ready;
        }

        foreach (var aura in spec.Opens)
            w.Auras.Open(aura.Key, aura.Side, t + aura.DelayMs, seq, t + aura.DelayMs + aura.DurationMs, aura.Effect, index);
        foreach (var shift in spec.Shifts)
        {
            foreach (var skill in w.Ready.Keys.ToArray())
            {
                if (shift.SkillId is { } only ? skill == only : _kit.Cast(skill).CooldownMs > 0)
                    w.Ready[skill] += shift.Ms;
            }
        }

        // The cast takes its own offer; a cast that isn't woven clears the others unless they are kept; then its children's.
        foreach (var (child, offer) in w.Offers)
        {
            if (child == id)
            {
                if (t - offer.ParentAt > UsualChainMs || offer.Woven > 1)
                    w.Warnings[i] |= NodeWarnings.ChainUnusual;
                w.Offers.Remove(child);
            }
            else if (spec.Woven)
                offer.Woven++;
            else if (_kit.Cast(child).Chain?.KeptByCasts != true)
                w.Offers.Remove(child);
        }

        foreach (var child in _kit.ChildrenOf(id))
        {
            var chance = child.OfferChance;
            w.Offers[child.SkillId] = new Offer(chance >= 1 || Draws.Uniform(w.World, Draws.Offer, child.SkillId, ordinal) < chance,
                t + child.Chain!.FromMs, t + child.Chain.ToMs, t);
        }

        if (_target.TakesStagger && spec.StaggerPoints > 0)
        {
            if (_target.StaggerCap is not { } cap)
                w.Flags |= RotationFlags.StaggerNotModelled;
            else if (w.Auras.On(StaggerKey, t, seq) is null && (w.Gauge += spec.StaggerPoints) >= cap - Eps)
            {
                w.Auras.Open(StaggerKey, AuraSide.Target, t + 1, seq, t + 1 + _target.StaggerMs, Staggered, index);
                w.Gauge = 0;
            }
        }

        if (spec.Untested)
            w.Flags |= RotationFlags.Untested;
        if (spec.NotModelled is not null || spec.NotModelledPicks.Length > 0)
            w.Flags |= RotationFlags.NotModelled;
    }

    // An Add or Remove node at (t, seq), taking no time. A Remove first notes the add-node keys open there, then ends its
    // own key; an Add waits for its giver's cooldown, which an apply that isn't received starts too (D7).
    private void Buff(RotationNodeSpec node, int i, double t, int seq, Walked w, Dictionary<int, HashSet<string>>? seen)
    {
        if (node.Kind == RotationNodeKind.Remove)
        {
            if (seen is not null)
            {
                if (!seen.TryGetValue(node.Id, out var open))
                    seen[node.Id] = open = [];
                open.UnionWith(w.Auras.OpenKeys(t, seq).Where(key => key.StartsWith("buff:", StringComparison.Ordinal)
                    || key.StartsWith("debuff:", StringComparison.Ordinal)));
            }

            if (node.Buff is { Key: not null } removed)
                w.Auras.Close(removed.AuraKey, t, seq);
            w.Done[i]++;
            return;
        }

        if (node.Buff is not { } step)
            return;

        var key = step.AuraKey;
        if (w.GiverReady.GetValueOrDefault(key, double.NegativeInfinity) > t + Eps)
        {
            w.Reasons[i, (int)SkipReason.GiverCooldown]++;
            return;
        }

        if (step.CooldownMs > 0)
            w.GiverReady[key] = t + step.CooldownMs;
        if (step.NotReceivedWhile.Any(on => w.Auras.On(on, t, seq) is not null))
        {
            w.Reasons[i, (int)SkipReason.NotReceived]++;
            return;
        }

        w.Auras.Open(key, step.Side, t, seq, t + step.DurationMs, step.Effect);
        w.Done[i]++;
        if (step.Effect.NotModelled is not null && (_target.Cut > 0 || !IsDefense(step.Key)))
            w.Flags |= RotationFlags.NotModelled;
    }

    private (double Mean, double Variance) Of(in HitPart hit, in HitState state)
    {
        if (!_values.TryGetValue((hit, state), out var value))
            _values[(hit, state)] = value = DamageModel.Expected(hit, state, _stats, _target);
        return value;
    }

    // The earliest ready time of a skill or a giver after t.
    private static double? NextReady(Walked w, double t)
    {
        double? next = null;
        foreach (var ready in w.Ready.Values.Concat(w.GiverReady.Values))
        {
            if (ready > t + Eps && (next is null || ready < next))
                next = ready;
        }

        return next;
    }

    // Defense debuffs change nothing (D5): marked only against a target that has a cut.
    private static bool IsDefense(string? key) =>
        key is not null && RotationData.Buffs.TryGetValue(key, out var buff) && buff.Effects.Any(effect => effect.Stat == RotationStat.Defense);

    // Enough worlds: at least 8, then until the loop damage's standard error is 0.2 % of its mean, at most 128.
    private static bool Settled(List<double> damage)
    {
        var n = damage.Count;
        if (n < 8)
            return false;

        var mean = damage.Average();
        var se = Math.Sqrt(damage.Sum(d => (d - mean) * (d - mean)) / (n - 1) / n);
        return mean <= 0 || se / mean <= 0.002 || n >= 128;
    }
}

// Counter-based draws: the same (world, what, skill, ordinal) is the same number on every path, so siblings share luck.
// SplitMix64's finaliser exactly as engine_worlds.py computes it, so the goldens match the prototype's bit for bit.
internal static class Draws
{
    public const int Offer = 1, Reset = 2;

    public static double Uniform(int world, int what, int skillId, int ordinal)
    {
        var h = Mix(Mix(Mix((ulong)world) ^ (ulong)what) ^ ((uint)skillId | ((ulong)(uint)ordinal << 32)));
        return (h >> 11) * (1.0 / (1UL << 53));
    }

    private static ulong Mix(ulong z)
    {
        unchecked
        {
            z += 0x9E3779B97F4A7C15;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EB;
            return z ^ (z >> 31);
        }
    }
}

// One run of a path in one world (pass 1): its casts in walk order and its windows for pass 2; per step the visits, the
// casts, why it was left out, whether a draw decided it and its warnings; and what the walk keeps meanwhile.
internal sealed class Walked(int steps, int world)
{
    public const int SkipReasons = (int)SkipReason.NotReceived + 1;
    private int _seq;

    public int World { get; } = world;
    public List<CastAt> Casts { get; } = [];
    public AuraTimeline Auras { get; } = new();
    public double[] FirstAt { get; } = new double[steps];           // each step's time at its first visit
    public int[] Visits { get; } = new int[steps];                  // every visit, a back loop's turns too
    public int[] Done { get; } = new int[steps];                     // cast, applied, or (a Remove) looked
    public int[,] Reasons { get; } = new int[steps, SkipReasons];
    public bool[] Luck { get; } = new bool[steps];
    public NodeWarnings[] Warnings { get; } = new NodeWarnings[steps];
    public RotationFlags Flags { get; set; }
    public int Passes { get; set; }                                 // the passes begun
    public Dictionary<int, double> Ready { get; } = [];             // a skill's ready time (missing: ready)
    public Dictionary<string, double> GiverReady { get; } = [];     // an Add node's giver, by the aura's key
    public Dictionary<int, Offer> Offers { get; } = [];             // a chain child's offer from its parent's last cast
    public Dictionary<int, int> Ordinals { get; } = [];             // casts per skill so far: the draws' ordinals
    public Dictionary<int, double> LastAt { get; } = [];            // a skill's last cast (Judgment Thunder's repeat)
    public HashSet<int> Drawn { get; } = [];                        // skills whose last reset was drawn
    public double Gauge { get; set; }                               // stagger points so far
    // Every visit's step and time in walk order, its index its sequence number, where the walk was asked for it (the
    // plane's buff and debuff marks, RotationMarks): a window's StartSeq names the visit that opened it.
    public List<(int Step, double At)>? Trail { get; init; }

    // The walk sequence number of a visit; a step keeps the time of its first.
    public int Visit(int step, double t)
    {
        if (Visits[step]++ == 0)
            FirstAt[step] = t;
        Trail?.Add((step, t));
        return _seq++;
    }

    public double ReadyAt(int skillId) => Ready.GetValueOrDefault(skillId, double.NegativeInfinity);
}

// One cast of a run: its index, its step on the path, the skill, its time and walk sequence, the pass it came in.
internal readonly record struct CastAt(int Index, int Step, int SkillId, double At, int Seq, int Pass);

// A chain child's offer from its parent's latest cast: whether the draw offered it, its window, the parent's time and the
// woven casts since.
internal sealed class Offer(bool offered, double fromMs, double toMs, double parentAt)
{
    public bool Offered { get; } = offered;
    public double FromMs { get; } = fromMs;
    public double ToMs { get; } = toMs;
    public double ParentAt { get; } = parentAt;
    public int Woven { get; set; }
}

// What pass 2 booked to one cast (Strike: the strikes' sum).
internal struct Booked
{
    public double Direct, Tick, Strike, Procs, Variance;
    public int Ticks, Strikes;

    public readonly CastValue Value(double share) => new(Direct + Ticks * Tick + Strike + Procs, Math.Sqrt(Variance), Direct, Ticks, Tick,
        Strikes, Strikes > 0 ? Strike / Strikes : 0, Procs, share);
}

// The windows of one run: per key, half-open windows in start order, each from (time, walk sequence) until (time,
// sequence), with the index of the cast that opened it (-1: a buff node). A recast or re-add ends the open one where the
// new one starts; an end that comes from a duration ends before anything at its millisecond.
public sealed class AuraTimeline
{
    private readonly Dictionary<string, List<AuraWindow>> _windows = [];
    private readonly List<AuraWindow> _counted = [];                // StateAt's scratch list

    public void Open(string key, AuraSide side, double startMs, int seq, double endMs, AuraEffect effect, int openedBy = -1)
    {
        if (!_windows.TryGetValue(key, out var windows))
            _windows[key] = windows = [];
        if (windows.Count > 0 && Before(startMs, seq, windows[^1].EndMs, windows[^1].EndSeq))
            windows[^1] = windows[^1] with { EndMs = startMs, EndSeq = seq };
        windows.Add(new AuraWindow(side, startMs, seq, endMs, int.MinValue, effect, openedBy));
    }

    // A Remove node at (t, seq): the key's last window, if open there, ends there.
    public void Close(string key, double t, int seq)
    {
        if (_windows.TryGetValue(key, out var windows) && windows.Count > 0 && IsOpen(windows[^1], t, seq))
            windows[^1] = windows[^1] with { EndMs = t, EndSeq = seq };
    }

    // The effect of the key's window open at (t, seq), if one is.
    public AuraEffect? On(string key, double t, int seq) => _windows.TryGetValue(key, out var windows) ? OpenAt(windows, t, seq)?.Effect : null;

    // When the key's latest window that started by (t, seq) ends or ended.
    public double? EndOf(string key, double t, int seq) => _windows.TryGetValue(key, out var windows) ? Latest(windows, t, seq)?.EndMs : null;

    public IEnumerable<string> OpenKeys(double t, int seq) => _windows.Where(pair => OpenAt(pair.Value, t, seq) is not null).Select(pair => pair.Key);

    // Every key's windows in start order (the plane's buff and debuff marks).
    public IEnumerable<(string Key, IReadOnlyList<AuraWindow> Windows)> Windows =>
        _windows.Select(static pair => (pair.Key, (IReadOnlyList<AuraWindow>)pair.Value));

    // What a hit at (t, seq) sees: the counted windows' effects summed (CutFactor multiplies, flags or).
    public HitState StateAt(double t, int seq, (double T, int Seq)? ownerAt = null, int excludeOpenedBy = -1)
    {
        double attack = 0, bracket = 0, critDamage = 0, smite = 0, perfect = 0, cut = 1;
        bool boosted = false, staggered = false;
        foreach (var window in Counted(t, seq, ownerAt, excludeOpenedBy))
        {
            var effect = window.Effect;
            attack += effect.AttackPoints;
            bracket += effect.Bracket;
            critDamage += effect.CritDamage;
            smite += effect.SmitePoints;
            perfect += effect.PerfectPoints;
            cut *= effect.CutFactor;
            boosted |= effect.SmiteBoosted;
            staggered |= effect.Staggered;
        }

        return new HitState(attack, bracket, critDamage, smite, boosted, perfect, cut, staggered);
    }

    // The share of a cooldown that starts at (t, seq) the counted windows take off.
    public double CooldownCutAt(double t, int seq) => Counted(t, seq, null, -1).Sum(window => window.Effect.CooldownCut);

    // The windows that count at (t, seq): open (the owner's side at ownerAt, for a summon), not opened by the excluded cast
    // (a DoT's snapshot), not switched off by a window open at (t, seq) whose key or group their SuppressedBy names, and of
    // each group only the highest rank (the first of a tie).
    private List<AuraWindow> Counted(double t, int seq, (double T, int Seq)? ownerAt, int excludeOpenedBy)
    {
        _counted.Clear();
        foreach (var windows in _windows.Values)
        {
            var (at, atSeq) = ownerAt is { } owner && windows[0].Side == AuraSide.Owner ? owner : (t, seq);
            if (OpenAt(windows, at, atSeq) is { } window && (excludeOpenedBy < 0 || window.OpenedBy != excludeOpenedBy)
                && !Suppressed(window.Effect, t, seq))
                _counted.Add(window);
        }

        for (var i = _counted.Count - 1; i >= 0; i--)
        {
            var effect = _counted[i].Effect;
            for (var j = 0; effect.Group is not null && j < _counted.Count; j++)
            {
                var other = _counted[j].Effect;
                if (j != i && other.Group == effect.Group && (other.Rank > effect.Rank || other.Rank == effect.Rank && j < i))
                {
                    _counted.RemoveAt(i);
                    break;
                }
            }
        }

        return _counted;
    }

    // Earth's Promise while any Chain of Torment is on: a window open at (t, seq) whose key or group the effect names.
    private bool Suppressed(AuraEffect effect, double t, int seq)
    {
        foreach (var by in effect.SuppressedBy)
        {
            foreach (var (key, windows) in _windows)
            {
                if (OpenAt(windows, t, seq) is { } open && (key == by || open.Effect.Group == by))
                    return true;
            }
        }

        return false;
    }

    private static AuraWindow? OpenAt(List<AuraWindow> windows, double t, int seq) =>
        Latest(windows, t, seq) is { } window && Before(t, seq, window.EndMs, window.EndSeq) ? window : null;

    private static bool IsOpen(in AuraWindow window, double t, int seq) =>
        !Before(t, seq, window.StartMs, window.StartSeq) && Before(t, seq, window.EndMs, window.EndSeq);

    // The window that started last by (t, seq), if any: a binary search over the starts.
    private static AuraWindow? Latest(List<AuraWindow> windows, double t, int seq)
    {
        int low = 0, high = windows.Count;
        while (low < high)
        {
            var mid = (low + high) / 2;
            if (Before(t, seq, windows[mid].StartMs, windows[mid].StartSeq))
                high = mid;
            else
                low = mid + 1;
        }

        return low > 0 ? windows[low - 1] : null;
    }

    private static bool Before(double t, int seq, double otherT, int otherSeq) => t < otherT || t == otherT && seq < otherSeq;
}

public readonly record struct AuraWindow(AuraSide Side, double StartMs, int StartSeq, double EndMs, int EndSeq, AuraEffect Effect, int OpenedBy);

// One cast's value: its direct hits, its ticks, its summon strikes, the procs its hits set off; Sd from the flags and the
// roll. CastShare: in how many worlds' single pass it was cast (the rest skipped it).
public sealed record CastValue(double Mean, double Sd, double Direct, int Ticks, double Tick, int Strikes, double Strike,
    double Procs, double CastShare);

// One step of a node's path in its loop: how often it came up and was cast per run (every visit, a back loop's turns too;
// means over the worlds), whether a draw decided it, and the most frequent reason it was left out.
public sealed record StepResult(double Visits, double Cast, bool Luck, SkipReason? Reason);

// NodeAtMs and Cast: the node's first cast in the single pass. Passes: the loop's passes per run (a back loop to the root
// visits it more than once a pass).
public sealed record PathResult(double LoopDps, double LoopBand, int Worlds, double PathDamage, double LandedByNode,
    double NodeAtMs, CastValue Cast, StepResult[] Steps, RotationFlags Flags, NodeWarnings Warnings, double Passes);

[Flags]
public enum RotationFlags
{
    None = 0,
    NeverCast = 1,          // the node itself was never cast in its loop
    LoopTakesNoTime = 2,    // a skill ready again at once, cast in a pass of no length (it would repeat forever)
    Stalls = 4,             // nothing left to come off cooldown before T
    StaggerNotModelled = 8, // stagger points against a target whose gauge isn't known
    NotModelled = 16,       // something on the path the model can't price (Combat Speed, a Defense debuff on a cut, a pick the kit doesn't model)
    Untested = 32,          // a skill or target never measured (those stigmas, a player)
    LoopsCut = 64,          // back loops made a pass of more than BackLoop.MaxCasts casts: the rest of it was cut
}

[Flags]
public enum NodeWarnings { None = 0, FasterThanMeasured = 1, ChainUnusual = 2 }

public enum SkipReason { Cooldown, NotOffered, NotAfterParent, OutsideWindow, NeedsTargetAura, NeedsStagger, AlreadyOn, GiverCooldown, NotReceived }
