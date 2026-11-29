using System.Collections.Concurrent;
using Cloris.Aion2Flow.Services.Rotation;

namespace Cloris.Aion2Flow.Tests.Services;

public sealed class RotationWorkerTests
{
    private const int EarthsRetribution = 17010000, ThunderAndLightning = 17020000, Discharge = 17030000, EarthPunishment = 17400000;

    // The training dummy with every rate 0; Discharge offered at its measured 57 %.
    private static readonly TargetModel Plain = new() { Rates = { ["own"] = new FlagRates(0, 0, 0, 0, [1, 0, 0, 0], 0) } };
    private static readonly PlayerStats NoTheostone = PlayerStats.Example with { TheostoneRate = 0 };

    // The newest submission wins: a tree submitted while an older one is being worked out stops that one between worlds,
    // and only the newer one comes complete.
    [Fact]
    public void The_Newest_Submission_Wins()
    {
        var published = new BlockingCollection<RotationResults>();
        var filler = Enumerable.Repeat(new[] { EarthsRetribution, ThunderAndLightning, Discharge }, 20).SelectMany(skills => skills).ToArray();
        RotationWorker? worker = null;
        using (worker = new RotationWorker(results =>
        {
            published.Add(results);
            if (results.Tree.Serial == 1 && !results.Complete)
                worker!.Submit(Snapshot(2, 1, Chain(EarthsRetribution, ThunderAndLightning)));     // seconds of work still to go
        }))
        {
            worker.Submit(Snapshot(1, 1, Chain(filler), minutes: 10));
            var taken = TakeUntilComplete(published, 2);
            Assert.Contains(taken, results => results.Tree.Serial == 1);
            Assert.DoesNotContain(taken, results => results.Tree.Serial == 1 && results.Complete);
            Assert.Equal([0, 1], taken[^1].Nodes.Select(node => node.NodeId));
        }
    }

    // An edit recomputes only the edited node and the nodes below it, the others keep their very numbers; a closing delay
    // only its own node; new inputs every node, to the same numbers.
    [Fact]
    public void An_Edit_Recomputes_Only_The_Edited_Branch()
    {
        RotationNodeSpec[] tree =
        [
            new(0, null, RotationNodeKind.Skill, EarthsRetribution, 0, 820, null),
            new(1, 0, RotationNodeKind.Skill, ThunderAndLightning, 400, 820, null),
            new(2, 1, RotationNodeKind.Skill, Discharge, 540, 820, null),
            new(3, 0, RotationNodeKind.Skill, EarthPunishment, 900, 820, null),
        ];
        var published = new BlockingCollection<RotationResults>();
        using var worker = new RotationWorker(published.Add);
        var first = Complete(worker, published, Snapshot(1, 1, tree));

        tree[1] = tree[1] with { DelayMs = 450 };
        var delay = Complete(worker, published, Snapshot(2, 1, tree));
        Assert.Equal([1, 2], Recomputed(first, delay));

        tree[3] = tree[3] with { ClosingDelayMs = 900 };
        var closing = Complete(worker, published, Snapshot(3, 1, tree));
        Assert.Equal([3], Recomputed(delay, closing));

        var inputs = Complete(worker, published, Snapshot(4, 2, tree));
        Assert.Equal([0, 1, 2, 3], Recomputed(closing, inputs));
        Assert.Equal(closing.Nodes.Select(node => node.Result.LoopDps), inputs.Nodes.Select(node => node.Result.LoopDps));
    }

    // A tree that can't be worked out (a target without rates) says Failed, and the worker goes on with the next one.
    [Fact]
    public void A_Failed_Compute_Says_So_And_The_Worker_Goes_On()
    {
        var published = new BlockingCollection<RotationResults>();
        using var worker = new RotationWorker(published.Add);
        var failed = Complete(worker, published, Snapshot(1, 1, Chain(EarthsRetribution)) with { Target = new TargetModel() });
        Assert.Equal((true, 0), (failed.Failed, failed.Nodes.Count));

        var next = Complete(worker, published, Snapshot(2, 2, Chain(EarthsRetribution)));
        Assert.False(next.Failed);
        var direct = new RotationSimulator(NoTheostone, Plain).Run(Chain(EarthsRetribution), 0.5, cancel: TestContext.Current.CancellationToken);
        Assert.Equal(direct.LoopDps, Assert.Single(next.Nodes).Result.LoopDps);
    }

    // A Remove node offers what any run through it or below it has open there: X, added below it, comes round in the next
    // pass. Without that branch the same cached runs offer nothing.
    [Fact]
    public void A_Remove_Node_Offers_What_The_Runs_Below_It_Have_Open()
    {
        var x = new BuffStep("X", AuraSide.Owner, 5_000, 0, new AuraEffect { Bracket = 0.10 }, []);
        RotationNodeSpec[] tree =
        [
            new(0, null, RotationNodeKind.Skill, EarthsRetribution, 0, 500, null),
            new(1, 0, RotationNodeKind.Remove, 0, 0, 500, x),
            new(2, 1, RotationNodeKind.Add, 0, 0, 500, x),
            new(3, 2, RotationNodeKind.Skill, EarthsRetribution, 1_000, 500, null),
            new(4, 1, RotationNodeKind.Skill, EarthsRetribution, 1_000, 500, null),
        ];
        var published = new BlockingCollection<RotationResults>();
        using var worker = new RotationWorker(published.Add);
        var results = Complete(worker, published, Snapshot(1, 1, tree, minutes: 2));
        Assert.Equal([1], results.PossiblyOpen.Keys);
        Assert.Equal(["buff:X"], results.PossiblyOpen[1]);

        Assert.Empty(Complete(worker, published, Snapshot(2, 1, [tree[0], tree[1], tree[4]], minutes: 2)).PossiblyOpen[1]);
    }

    // Only the root's tree gets numbers, the selected node's path first: a second parentless node with its branch, and a
    // node whose parent isn't there, are fragments.
    [Fact]
    public void Fragments_Get_No_Numbers()
    {
        RotationNodeSpec[] tree =
        [
            new(0, null, RotationNodeKind.Skill, EarthsRetribution, 0, 820, null),
            new(1, 0, RotationNodeKind.Skill, ThunderAndLightning, 400, 820, null),
            new(2, 0, RotationNodeKind.Skill, EarthPunishment, 900, 820, null),
            new(3, 1, RotationNodeKind.Skill, Discharge, 540, 820, null),
            new(5, null, RotationNodeKind.Skill, EarthsRetribution, 0, 820, null),
            new(6, 5, RotationNodeKind.Skill, ThunderAndLightning, 400, 820, null),
            new(7, 9, RotationNodeKind.Skill, EarthsRetribution, 900, 820, null),
        ];
        var published = new BlockingCollection<RotationResults>();
        using var worker = new RotationWorker(published.Add);
        var results = Complete(worker, published, Snapshot(1, 1, tree) with { SelectedNodeId = 3 });
        Assert.Equal([0, 1, 3, 2], results.Nodes.Select(node => node.NodeId));
    }

    private static RotationTreeSnapshot Snapshot(int serial, int inputs, RotationNodeSpec[] nodes, double minutes = 0.5) =>
        new(serial, inputs, nodes, null, NoTheostone, Plain, minutes);

    // A path of skills, each the child of the one before at the pair's measured delay, every node looping back after 820 ms.
    private static RotationNodeSpec[] Chain(params int[] skills) =>
        [.. skills.Select((skill, i) => new RotationNodeSpec(i, i > 0 ? i - 1 : null, RotationNodeKind.Skill, skill,
            i > 0 ? RotationData.DefaultDelay(skills[i - 1], skill).Ms : 0, 820, null))];

    private static RotationResults Complete(RotationWorker worker, BlockingCollection<RotationResults> published, RotationTreeSnapshot tree)
    {
        worker.Submit(tree);
        return TakeUntilComplete(published, tree.Serial)[^1];
    }

    // What the worker publishes, taken until the tree with this serial comes complete (a minute at most), that one last.
    private static List<RotationResults> TakeUntilComplete(BlockingCollection<RotationResults> published, int serial)
    {
        List<RotationResults> taken = [];
        do
        {
            Assert.True(published.TryTake(out var results, 60_000, TestContext.Current.CancellationToken), $"Tree {serial} didn't come complete.");
            taken.Add(results);
        }
        while (taken[^1] is not { Complete: true } last || last.Tree.Serial != serial);
        return taken;
    }

    // The nodes worked out again: their numbers are new objects, not the cached ones.
    private static int[] Recomputed(RotationResults before, RotationResults after) =>
        [.. after.Nodes.Where(node => !ReferenceEquals(node.Result, before.Nodes.Single(old => old.NodeId == node.NodeId).Result))
            .Select(node => node.NodeId).Order()];
}
