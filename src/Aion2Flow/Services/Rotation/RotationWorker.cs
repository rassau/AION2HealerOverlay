using System.Diagnostics;
using System.Globalization;
using Cloris.Aion2Flow.Services.Logging;

namespace Cloris.Aion2Flow.Services.Rotation;

// What the window hands the engine: the root's tree as immutable specs. A skill node casts SkillId; an Add node gives
// another player's buff or debuff (Buff, at its giver's level); a Remove node ends Buff's key (none: it only looks).
public enum RotationNodeKind { Skill, Add, Remove }

// DurationMs: +∞ until a Remove node (the node's UntilRemoved, or a giver whose ForS is null); 0 is a buff of no length.
public sealed record BuffStep(string? Key, AuraSide Side, double DurationMs, double CooldownMs, AuraEffect Effect, string[] NotReceivedWhile)
{
    public string AuraKey => (Side == AuraSide.Owner ? "buff:" : "debuff:") + Key;
}

// DelayMs: from the parent's cast to this node's (a buff node's is 0); ClosingDelayMs: from this node back to the root
// when its path is looped; Loop: a skill node's back loop, if it has one.
public sealed record RotationNodeSpec(int Id, int? ParentId, RotationNodeKind Kind, int SkillId, double DelayMs, double ClosingDelayMs, BuffStep? Buff,
    BackLoop? Loop = null);

// A skill node's back loop: when the walk comes to the node, it goes back to the node ToId (the node itself or one of its
// ancestors) Count times before it goes on, waiting DelayMs each time back.
public sealed record BackLoop(int ToId, int Count, double DelayMs)
{
    // A pass with more casts than this is cut (Expand).
    public const int MaxCasts = 4_096;

    // A path, root first, as the walk takes it: each step's index and the delay before it (the root's 0). Each time a back
    // loop goes back, the walk waits its delay, then takes the steps from its target to its node again, each with its own
    // delay. Each loop counts its turns from 0 and starts again at 0 once it has gone back Count times, so a loop inside
    // another runs in full each time the walk comes to it from before, and crossing loops end too. The engine's walk and the
    // layout both take a path this way; past MaxCasts skill steps (Add and Remove steps don't count, and every turn of a loop
    // casts at least its own node) the rest is cut (Cut).
    public static (List<(int Step, double DelayMs)> Steps, bool Cut) Expand(RotationNodeSpec[] path)
    {
        // Each loop's target as a step of the path: the node itself or one above it, else none (-1).
        var to = new int[path.Length];
        for (var i = 0; i < path.Length; i++)
            to[i] = path[i].Loop is { Count: > 0 } loop ? Array.FindLastIndex(path, i, i + 1, node => node.Id == loop.ToId) : -1;

        List<(int Step, double DelayMs)> steps = [];
        var turns = new int[path.Length];
        double delay = 0;
        for (int i = 0, casts = 0; i < path.Length;)
        {
            if (path[i].Kind == RotationNodeKind.Skill && casts++ == MaxCasts)
                return (steps, true);

            steps.Add((i, delay));
            if (to[i] >= 0 && turns[i] < path[i].Loop!.Count)
            {
                turns[i]++;
                delay = path[i].Loop!.DelayMs;
                i = to[i];
            }
            else
            {
                turns[i] = 0;
                delay = ++i < path.Length ? path[i].DelayMs : 0;
            }
        }

        return (steps, false);
    }
}

// One submission: the tree (its first parentless node is the root), the selected node and the inputs. Serial: one per
// submission (the view model drops results of older ones). InputsVersion: bumped on any change of the stats, levels,
// picks, target or loop length (every cached number is dropped then).
public sealed record RotationTreeSnapshot(int Serial, int InputsVersion, RotationNodeSpec[] Nodes, int? SelectedNodeId,
    PlayerStats Stats, TargetModel Target, double LoopMinutes);

// What comes back, per node of the root's tree (all of them once Complete), and per Remove node the aura keys possibly
// open there ("buff:Fury"; the view model maps a key to its giver skill through RotationData.Buffs).
public sealed record NodeResult(int NodeId, PathResult Result);

public sealed record RotationResults(RotationTreeSnapshot Tree, IReadOnlyList<NodeResult> Nodes,
    IReadOnlyDictionary<int, IReadOnlySet<string>> PossiblyOpen, bool Complete, bool Failed);

// The root tree's numbers off the UI thread. The newest submission wins: an older one is dropped between worlds. A node
// whose path (ids and specs root..node) and closing delay didn't change keeps its numbers until the inputs change.
// publish runs on the worker's thread; the view model posts it to the UI thread.
// ponytail: worlds run one after another. 3.7's gate, measured in Release on the opener with 26 branches (50 nodes) on the
// training dummy: a full recompute takes 0.55 s at 2 minutes (1.4 s the first time) and 1.45 s at 10. A deep chain costs
// more, as every node walks its whole path: the opener repeated into a 200-node chain takes 2.5 s at 2 minutes and 7.4 s at
// 10 (the selected path first, partial results every 100 ms). Parallel.For over worlds, one simulator per thread and
// summed in world order, once the trees people build take over 2 s at 2 minutes.
public sealed class RotationWorker : IDisposable
{
    private static readonly TimeSpan PublishEvery = TimeSpan.FromMilliseconds(100);

    private readonly Action<RotationResults> _publish;
    private readonly SemaphoreSlim _wake = new(0);
    private readonly CancellationTokenSource _stop = new();
    // ponytail: a bound, not an LRU: past 4 × nodes + 1,000 entries it starts again.
    private readonly Dictionary<(string Path, double Closing), (PathResult Result, Dictionary<int, HashSet<string>> Seen)> _cache = [];
    private Job? _latest;                   // the newest submission (the next Submit cancels it)
    private Job? _taken;                    // the worker's own: the submission it took last
    private RotationSimulator? _simulator;
    private int _inputs;

    public RotationWorker(Action<RotationResults> publish)
    {
        _publish = publish;
        _ = Task.Run(RunAsync);
    }

    public void Submit(RotationTreeSnapshot tree)
    {
        Interlocked.Exchange(ref _latest, new Job(tree, new CancellationTokenSource()))?.Newer.Cancel();
        _wake.Release();
    }

    public void Dispose()
    {
        _stop.Cancel();
        Volatile.Read(ref _latest)?.Newer.Cancel();
    }

    private async Task RunAsync()
    {
        while (!_stop.IsCancellationRequested)
        {
            try
            {
                await _wake.WaitAsync(_stop.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            if (Volatile.Read(ref _latest) is not { } job || ReferenceEquals(job, _taken))
                continue;

            _taken = job;
            try
            {
                Compute(job.Tree, job.Newer.Token);
            }
            catch (OperationCanceledException)
            {
                // A newer submission or Dispose: this one is dropped.
            }
            catch (Exception ex)
            {
                // One bad tree must not end the worker: say so and wait for the next edit.
                AppLog.Write(AppLogLevel.Warning, $"Working out the rotation explorer's numbers failed: {ex}");
                _publish(new RotationResults(job.Tree, [], new Dictionary<int, IReadOnlySet<string>>(), Complete: true, Failed: true));
            }
        }
    }

    // A new simulator and an empty cache when the inputs changed; the selected node's path first (root to it, the top bar
    // shows it), then the rest parents before children; per node the cached numbers or a run, cancel checked between
    // worlds; published every 100 ms and once complete.
    private void Compute(RotationTreeSnapshot tree, CancellationToken cancel)
    {
        if (_simulator is null || tree.InputsVersion != _inputs || _cache.Count > 4 * tree.Nodes.Length + 1_000)
        {
            _simulator = new RotationSimulator(tree.Stats, tree.Target);
            _cache.Clear();
            _inputs = tree.InputsVersion;
        }

        // The root's tree breadth first, each node with its path from the root and that path's key. Other parentless
        // nodes and their branches are fragments: no numbers.
        var children = tree.Nodes.ToLookup(node => node.ParentId);
        Dictionary<int, (RotationNodeSpec[] Path, string Key)> paths = [];
        List<RotationNodeSpec> order = [];
        if (Array.Find(tree.Nodes, node => node.ParentId is null) is { } root)
        {
            paths[root.Id] = ([root], Segment(root));
            order.Add(root);
        }

        for (var i = 0; i < order.Count; i++)
        {
            var (path, key) = paths[order[i].Id];
            foreach (var child in children[order[i].Id])
            {
                if (paths.TryAdd(child.Id, ([.. path, child], key + Segment(child))))    // an id twice (a damaged tree): once
                    order.Add(child);
            }
        }

        var selected = tree.SelectedNodeId is { } id && paths.TryGetValue(id, out var chosen) ? chosen.Path : [];
        List<(NodeResult Node, Dictionary<int, HashSet<string>> Seen)> done = [];
        var published = Stopwatch.GetTimestamp();
        foreach (var node in selected.Concat(order.Except(selected)))
        {
            var (path, key) = paths[node.Id];
            if (!_cache.TryGetValue((key, node.ClosingDelayMs), out var known))
            {
                Dictionary<int, HashSet<string>> seen = [];
                _cache[(key, node.ClosingDelayMs)] = known = (_simulator.Run(path, tree.LoopMinutes, seen, cancel: cancel), seen);
            }

            done.Add((new NodeResult(node.Id, known.Result), known.Seen));
            if (done.Count < order.Count && Stopwatch.GetElapsedTime(published) >= PublishEvery)
            {
                _publish(ResultsOf(tree, done, complete: false));
                published = Stopwatch.GetTimestamp();
            }
        }

        _publish(ResultsOf(tree, done, complete: true));
    }

    // The nodes done so far, and per Remove node what any run through it or a node below it found open there, in any
    // world (D8).
    private static RotationResults ResultsOf(RotationTreeSnapshot tree, List<(NodeResult Node, Dictionary<int, HashSet<string>> Seen)> done,
        bool complete)
    {
        Dictionary<int, HashSet<string>> open = [];
        foreach (var (_, seen) in done)
        {
            foreach (var (removeId, keys) in seen)
            {
                if (!open.TryGetValue(removeId, out var union))
                    open[removeId] = union = [];
                union.UnionWith(keys);
            }
        }

        return new RotationResults(tree, [.. done.Select(result => result.Node)],
            open.ToDictionary(pair => pair.Key, pair => (IReadOnlySet<string>)pair.Value), complete, Failed: false);
    }

    // A node's share of a path key: all of it a run reads but its closing delay, which counts only for its own run (the
    // cache key's other half). A buff step and a back loop print as their records; the asset's arrays in a buff step come
    // with its key.
    private static string Segment(RotationNodeSpec node) =>
        string.Create(CultureInfo.InvariantCulture, $"{node.Id}:{node.Kind}:{node.SkillId}:{node.DelayMs}:{node.Buff}:{node.Loop}/");

    // A submission and what tells its compute to stop between worlds: the next Submit or Dispose cancels it.
    private sealed record Job(RotationTreeSnapshot Tree, CancellationTokenSource Newer);
}
