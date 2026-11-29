using Cloris.Aion2Flow.Services.Rotation;

namespace Cloris.Aion2Flow.Tests.Services;

public sealed class RotationLayoutTests
{
    private const double Scale = 0.2;                                  // 200 px/s, the plane's first scale

    // tree_layout.py's demo() at the plane's sizes, 200 px/s: on 400 random rotation trees no two nodes overlap, none is
    // left of its time, a child keeps the minimum step from its parent and sits exactly on its time where the slack allows,
    // no link crosses a node, and the rows are the same at 50, 200 and 600 px/s. chain_vector.py's chain is pushed right by
    // two 0 ms marks and back on time after 2 s. A collapsed node is a leaf: its branch is not placed and takes no row.
    [Fact]
    public void Layout_Keeps_Nodes_On_Their_Time_Without_Overlaps()
    {
        var random = new Random(7);
        for (var tree = 0; tree < 400; tree++)
        {
            var nodes = RandomRotation(random);
            var placed = RotationLayout.Place(nodes, Scale).Nodes;
            Assert.Equal((100d, 300d), (placed[1].X, placed[1].Y));
            var boxes = nodes.Select(node => Box(placed[node.Id], 0)).ToArray();
            for (var i = 0; i < boxes.Length; i++)
            {
                for (var j = i + 1; j < boxes.Length; j++)
                    Assert.False(Overlap(boxes[i], boxes[j]), $"Tree {tree}: nodes {nodes[i].Id} and {nodes[j].Id} overlap.");
            }

            foreach (var node in nodes)
            {
                var at = placed[node.Id];
                Assert.True(at.X >= 100 + at.T * Scale - 1e-9, $"Tree {tree}: node {node.Id} is left of its time.");
                if (node.ParentId is not { } parentId)
                    continue;

                var parent = placed[parentId];
                var step = (at.Width + parent.Width) / 2 + RotationLayout.Gap;
                Assert.True(at.X - parent.X >= step - 1e-9, $"Tree {tree}: node {node.Id} is too close to its parent.");
                // Where the delay alone keeps it clear and the parent isn't pushed, x is exactly the time.
                if (parent.X == 100 + parent.T * Scale && node.DelayMs * Scale >= step)
                    Assert.Equal(100 + at.T * Scale, at.X, 1e-9);
            }

            Assert.Equal(0, Crossings(nodes, placed));
            foreach (var scale in new[] { 0.05, 0.6 })
            {
                var zoomed = RotationLayout.Place(nodes, scale).Nodes;
                Assert.Equal(nodes.Select(node => placed[node.Id].Y), nodes.Select(node => zoomed[node.Id].Y));
            }
        }

        // Root → mark 0 ms → mark 0 ms → skill 300 ms → skill 2,000 ms → skill 2,000 ms.
        List<RotationNode> chain = [new() { Id = 1, Kind = RotationNodeKind.Skill }];
        foreach (var (kind, delay) in new[] { (RotationNodeKind.Add, 0), (RotationNodeKind.Remove, 0), (RotationNodeKind.Skill, 300), (RotationNodeKind.Skill, 2_000), (RotationNodeKind.Skill, 2_000) })
            chain.Add(new() { Id = chain.Count + 1, Kind = kind, ParentId = chain.Count, DelayMs = delay });
        var xs = RotationLayout.Place(chain, Scale).Nodes;
        Assert.Equal([0d, 48, 88, 136, 460, 860], chain.Select(node => xs[node.Id].X));

        // The first mark folded, with a second child of the root: the two one row apart, the root midway.
        chain[1].Collapsed = true;
        chain.Add(new() { Id = 7, Kind = RotationNodeKind.Skill, ParentId = 1, DelayMs = 500 });
        var folded = RotationLayout.Place(chain, Scale).Nodes;
        Assert.Equal([1, 2, 7], folded.Keys.Order());
        Assert.Equal((-RotationLayout.Row / 2, 0d, RotationLayout.Row / 2), (folded[2].Y, folded[1].Y, folded[7].Y));
    }

    // A node's children come after its back loop's turns, at the delays as set: B goes back to A twice, 500 ms back and A to
    // B's 1,000 each time, so C, 1,000 ms after B, stands 3 s later than it would without the loop; A inside the loop, and
    // D after it, at their first casts.
    [Fact]
    public void A_Node_After_A_Back_Loop_Stands_Later_By_The_Loop()
    {
        List<RotationNode> nodes =
        [
            new() { Id = 1, Kind = RotationNodeKind.Skill, X = 100, Y = 300 },
            new() { Id = 2, Kind = RotationNodeKind.Skill, ParentId = 1, DelayMs = 1_000 },
            new() { Id = 3, Kind = RotationNodeKind.Skill, ParentId = 2, DelayMs = 1_000, LoopToId = 2, LoopCount = 2, LoopDelayMs = 500 },
            new() { Id = 4, Kind = RotationNodeKind.Skill, ParentId = 3, DelayMs = 1_000 },
            new() { Id = 5, Kind = RotationNodeKind.Skill, ParentId = 2, DelayMs = 700 },
        ];
        var placed = RotationLayout.Place(nodes, Scale).Nodes;
        Assert.Equal([0d, 1_000, 2_000, 6_000, 1_700], nodes.Select(node => placed[node.Id].T));
        Assert.Equal(100 + 6_000 * Scale, placed[4].X);
    }

    // A loop inside another runs above it (L1-L3): on the root's upper branch R, A, B, C, D, C back to B 14 px under the
    // row's views, D back to A a lane deeper. The gap under that row grows by the second lane, so the lower branch moves
    // 14 px further away; the root, midway, keeps its place.
    [Fact]
    public void A_Loop_Inside_Another_Runs_Above_It()
    {
        List<RotationNode> nodes = [Skill(1), Skill(2, 1), Skill(3, 2), Skill(4, 3), Skill(5, 4), Skill(6, 1)];
        var plain = RotationLayout.Place(nodes, Scale).Nodes;
        Loop(nodes[3], 3);
        Loop(nodes[4], 2);
        var placement = RotationLayout.Place(nodes, Scale);
        var placed = placement.Nodes;

        var under = placed[2].Bottom + RotationLayout.Lane;
        Assert.Equal(new PlacedLoop(3, 0, under, 0), placement.Loops[4]);
        Assert.Equal(new PlacedLoop(2, 1, under + RotationLayout.Lane, 0), placement.Loops[5]);
        Assert.Equal(RotationLayout.Row + RotationLayout.Lane, placed[6].Y - placed[2].Y);
        Assert.Equal(RotationLayout.Lane, placed[6].Y - placed[2].Y - (plain[6].Y - plain[2].Y));
        Assert.Equal(300, placed[1].Y);
    }

    // Crossing loops the same way (L2): C back to A and D back to B share B and C; C to A is the shorter (D comes after C's
    // turns), so it runs above.
    [Fact]
    public void Crossing_Loops_Take_Two_Lanes_The_Shorter_Above()
    {
        List<RotationNode> nodes = [Skill(1), Skill(2, 1), Skill(3, 2), Skill(4, 3), Skill(5, 4)];
        Loop(nodes[3], 2);
        Loop(nodes[4], 3);
        var loops = RotationLayout.Place(nodes, Scale).Loops;

        Assert.Equal((0, 1), (loops[4].Lane, loops[5].Lane));
        Assert.Equal(loops[4].Depth + RotationLayout.Lane, loops[5].Depth);
    }

    // Self loops on neighbours touch, so the second runs a lane deeper (L2); one further on is apart and shares the first
    // lane. Loops that never stack keep the rows Row apart (L3).
    [Fact]
    public void Self_Loops_On_Neighbours_Take_Two_Lanes()
    {
        List<RotationNode> nodes = [Skill(1), Skill(2, 1), Skill(3, 2), Skill(4, 3), Skill(5, 4), Skill(6, 1)];
        Loop(nodes[1], 2);
        Loop(nodes[2], 3);
        Loop(nodes[4], 5);
        var placement = RotationLayout.Place(nodes, Scale);
        Assert.Equal([0, 1, 0], new[] { 2, 3, 5 }.Select(id => placement.Loops[id].Lane));
        Assert.Equal(RotationLayout.Row + RotationLayout.Lane, placement.Nodes[6].Y - placement.Nodes[2].Y);

        nodes[2].LoopToId = null;
        placement = RotationLayout.Place(nodes, Scale);
        Assert.Equal([0, 0], new[] { 2, 5 }.Select(id => placement.Loops[id].Lane));
        Assert.Equal(RotationLayout.Row, placement.Nodes[6].Y - placement.Nodes[2].Y);
    }

    // Two loops into one target share it: two lanes, and the deeper one comes up further left (L5: its rank).
    [Fact]
    public void Two_Loops_Into_One_Target_Come_Up_Apart()
    {
        List<RotationNode> nodes = [Skill(1), Skill(2, 1), Skill(3, 2), Skill(4, 3)];
        Loop(nodes[2], 2);
        Loop(nodes[3], 2);
        var loops = RotationLayout.Place(nodes, Scale).Loops;

        Assert.Equal((2, 0, 0), (loops[3].To, loops[3].Lane, loops[3].Rank));
        Assert.Equal((2, 1, 1), (loops[4].To, loops[4].Lane, loops[4].Rank));
    }

    // A loop runs under the lowest row its stretch reaches (L1): from the branch's lower row back to the branch's parent
    // (midway between the rows) under the lower row; from the upper row back to it under the lower row too, as the parent's
    // view reaches below the upper row's loops. The two share the parent, so the longer runs a lane deeper.
    [Fact]
    public void A_Loop_Back_To_A_Branch_Runs_Under_Its_Lowest_Row()
    {
        List<RotationNode> nodes = [Skill(1), Skill(2, 1), Skill(3, 1), Skill(4, 3)];
        Loop(nodes[3], 1);
        var placement = RotationLayout.Place(nodes, Scale);
        Assert.Equal(placement.Nodes[4].Bottom + RotationLayout.Lane, placement.Loops[4].Depth);

        Loop(nodes[1], 1);
        placement = RotationLayout.Place(nodes, Scale);
        Assert.Equal(placement.Nodes[4].Bottom + RotationLayout.Lane, placement.Loops[2].Depth);
        Assert.Equal((0, 1), (placement.Loops[2].Lane, placement.Loops[4].Lane));
    }

    // Loops on two branches under one row never share a lane (L2): pushes move one branch further right than the other, so
    // their times don't tell whether they lie over each other. D1 back to the fork P and D2 back to itself, 100 ms after D1's
    // time; and on the fork's two branches n2 back to P and m2 back to m1, 400 ms apart. The shorter stretch runs above.
    [Fact]
    public void Loops_On_Two_Branches_Take_Lanes_Of_Their_Own()
    {
        List<RotationNode> siblings = [Skill(1), Skill(2, 1), Skill(3, 2, 600), Skill(4, 3, 600), Skill(5, 2, 600), Skill(6, 5, 700)];
        Loop(siblings[3], 2);
        Loop(siblings[5], 6);
        var loops = RotationLayout.Place(siblings, Scale).Loops;
        Assert.Equal((1, 0), (loops[4].Lane, loops[6].Lane));

        List<RotationNode> branches = [Skill(1), Skill(2, 1), Skill(3, 2, 300), Skill(4, 3, 300), Skill(5, 4, 300), Skill(6, 2), Skill(7, 6, 300), Skill(8, 7, 300)];
        Loop(branches[4], 2);
        Loop(branches[7], 7);
        loops = RotationLayout.Place(branches, Scale).Loops;
        Assert.Equal((1, 0), (loops[5].Lane, loops[8].Lane));
        Assert.Equal(loops[8].Depth + RotationLayout.Lane, loops[5].Depth);
    }

    // A loop back over a branch that hangs off its stretch runs under that branch (L1, L6): S back to the root reaches P by
    // its time, P standing between the next two rows, so it runs under P's lower child, not through P.
    [Fact]
    public void A_Loop_Over_A_Branch_Between_Two_Rows_Runs_Under_It()
    {
        List<RotationNode> nodes = [Skill(1), Skill(2, 1), Skill(3, 1, 800), Skill(4, 3, 600), Skill(5, 3, 600)];
        Loop(nodes[1], 1);
        var placement = RotationLayout.Place(nodes, Scale);

        Assert.Equal(placement.Nodes[5].Bottom + RotationLayout.Lane, placement.Loops[2].Depth);
        Assert.True(placement.Loops[2].Depth - RotationLayout.Lane / 2 > placement.Nodes[3].Bottom, $"{placement.Loops[2]} through {placement.Nodes[3]}");
    }

    // A parent with a whole row stands on its line where the rows around it differ (L3): the root's middle child's chain has
    // three loops into one node, three lanes under its row, and the root stands on that row, not midway between its first
    // and last child's, so the deepest lane's 12 px label keeps 2 px clear of the next row's edge labels.
    [Fact]
    public void A_Parent_With_A_Whole_Row_Stands_On_Its_Line()
    {
        List<RotationNode> nodes = [Skill(1), Skill(2, 1, 700), Skill(3, 1, 700), Skill(4, 3, 700), Skill(5, 4, 700), Skill(6, 5, 700), Skill(7, 6, 700),
            Skill(8, 1, 700), Skill(9, 8, 700)];
        Loop(nodes[4], 4);
        Loop(nodes[5], 4);
        Loop(nodes[6], 4);
        var placement = RotationLayout.Place(nodes, Scale);

        Assert.Equal([0, 1, 2], new[] { 5, 6, 7 }.Select(id => placement.Loops[id].Lane));
        Assert.Equal(placement.Nodes[3].Y, placement.Nodes[1].Y);
        Assert.Equal(2, placement.Nodes[8].Top - (placement.Loops[7].Depth + 6));
    }

    // Zoom never moves a node, a mark or a loop up or down (L4): lanes, rows and sizes come from the tree and the times.
    [Fact]
    public void Zoom_Moves_Nothing_Up_Or_Down()
    {
        List<RotationNode> nodes = [Skill(1), Skill(2, 1), Skill(3, 2, 100), Skill(4, 3, 100), Skill(5, 4, 100), Skill(6, 1), Skill(7, 6, 300), Skill(8, 1)];
        Loop(nodes[3], 3);
        Loop(nodes[4], 2);
        Loop(nodes[6], 1);
        Dictionary<int, NodeSize> sizes = new() { [6] = new(50, 42) };
        EdgeMark[] marks = [new(-1, 2, 3, 1_050, 24), new(-2, 7, null, 2_000, 24)];
        var (slow, fast) = (RotationLayout.Place(nodes, 0.05, sizes, marks), RotationLayout.Place(nodes, 0.6, sizes, marks));

        Assert.Equal(slow.Nodes.Keys.Order(), fast.Nodes.Keys.Order());
        Assert.All(slow.Nodes, pair => Assert.Equal(pair.Value.Y, fast.Nodes[pair.Key].Y));
        Assert.Equal(slow.Loops.OrderBy(static pair => pair.Key), fast.Loops.OrderBy(static pair => pair.Key));
    }

    // A grown node grows around its icon's centre (G2): its slot half its growth higher and lower, the rows next to it half
    // its growth further away, its loop under its grown view; rows without one keep Row.
    [Fact]
    public void A_Grown_Node_Moves_The_Rows_Next_To_It_By_Half_Its_Growth()
    {
        List<RotationNode> nodes = [Skill(1), Skill(2, 1), Skill(3, 1), Skill(4, 3), Skill(5, 1), Skill(6, 1)];
        Loop(nodes[3], 4);
        var placement = RotationLayout.Place(nodes, Scale, new Dictionary<int, NodeSize> { [4] = new(52, 44) });
        var (placed, grown) = (placement.Nodes, placement.Nodes[4]);

        Assert.Equal([RotationLayout.Row + 6, RotationLayout.Row + 6, RotationLayout.Row], new[] { (2, 3), (3, 5), (5, 6) }.Select(pair => placed[pair.Item2].Y - placed[pair.Item1].Y));
        Assert.Equal((52d, 44d, 12d), (grown.Width, grown.Side, grown.Grow));
        Assert.Equal((grown.Y - RotationLayout.BoxHeight / 2 - 6, grown.Y + RotationLayout.BoxHeight / 2 + 6), (grown.Top, grown.Bottom));
        Assert.Equal(grown.Bottom + RotationLayout.Lane, placement.Loops[4].Depth);
        Assert.Equal((RotationLayout.SkillWidth, RotationLayout.SkillSide, 0d), (placed[3].Width, placed[3].Side, placed[3].Grow));
    }

    // An Add or Remove node grows from its own 20 px icon (G): grown to a 30 px icon it is 10 px taller around its icon's
    // centre, and the row under it half that further away.
    [Fact]
    public void An_Add_Node_Grows_From_Its_Own_Icon()
    {
        List<RotationNode> nodes = [Skill(1), new() { Id = 2, Kind = RotationNodeKind.Add, ParentId = 1 }, Skill(3, 1)];
        var placed = RotationLayout.Place(nodes, Scale, new Dictionary<int, NodeSize> { [2] = new(34, 30) }).Nodes;

        Assert.Equal((34d, 30d, 10d), (placed[2].Width, placed[2].Side, placed[2].Grow));
        Assert.Equal(RotationLayout.Row + 5, placed[3].Y - placed[2].Y);
    }

    // Marks on an edge stand at their times, pushed right only where they would touch the thing before them, and the edge's
    // child after the last one, at its own time where it has room; a leaf's marks right after it. A link bends before the
    // first thing on its edges. Marks stand on their child's row and move no node up or down; a hidden edge's aren't placed.
    [Fact]
    public void Marks_Stand_On_Their_Edges_At_Their_Times()
    {
        List<RotationNode> nodes = [Skill(1), Skill(2, 1, 2_000), Skill(3, 2), Skill(4, 1, 500)];
        EdgeMark[] marks = [new(-1, 1, 2, 500, 24), new(-2, 1, 2, 510, 24), new(-3, 2, 3, 2_400, 24), new(-4, 3, null, 3_000, 24), new(-5, 1, 4, 100, 30)];
        var plain = RotationLayout.Place(nodes, Scale).Nodes;
        var placed = RotationLayout.Place(nodes, Scale, marks: marks).Nodes;

        Assert.Equal([100d, 200, 240, 500, 580, 700, 748], new[] { 1, -1, -2, 2, -3, 3, -4 }.Select(id => placed[id].X));
        Assert.Equal([151d, 202], new[] { -5, 4 }.Select(id => placed[id].X));
        Assert.Equal([16d, 48, 16], new[] { 1, 2, 3 }.Select(id => placed[id].Bend));
        Assert.Equal((510d, 24d, RotationLayout.MarkSide), (placed[-2].T, placed[-2].Width, placed[-2].Side));
        Assert.All(nodes, node => Assert.Equal(plain[node.Id].Y, placed[node.Id].Y));
        Assert.All(new[] { (-1, 2), (-2, 2), (-3, 3), (-4, 3), (-5, 4) }, mark => Assert.Equal(placed[mark.Item2].Y, placed[mark.Item1].Y));
        Assert.NotEqual(placed[2].Y, placed[4].Y);

        nodes[1].Collapsed = true;
        Assert.Equal([-5, -2, -1, 1, 2, 4], RotationLayout.Place(nodes, Scale, marks: marks).Nodes.Keys.Order());
    }

    private static RotationNode Skill(int id, int? parentId = null, int delayMs = 1_000) => parentId is null
        ? new() { Id = id, Kind = RotationNodeKind.Skill, X = 100, Y = 300 }
        : new() { Id = id, Kind = RotationNodeKind.Skill, ParentId = parentId, DelayMs = delayMs };

    // A back loop of node to the node to, twice, 500 ms back each time.
    private static void Loop(RotationNode node, int to) => (node.LoopToId, node.LoopCount, node.LoopDelayMs) = (to, 2, 500);

    // tree_layout.py's random_rotation: an opener of 2-7 steps, then from its tip 2-4 variants of 2-10 steps, some of them
    // branching again, two levels deep, until 120 nodes; a step is a buff or debuff mark at 0 ms (15 %) or a skill 400-1,800
    // ms after its parent (a tenth of them 0-200 ms). The root stands at (100, 300).
    private static List<RotationNode> RandomRotation(Random random)
    {
        List<RotationNode> nodes = [new() { Id = 1, Kind = RotationNodeKind.Skill, X = 100, Y = 300 }];
        RotationNode Step(RotationNode parent)
        {
            var mark = random.NextDouble() < 0.15;
            nodes.Add(new()
            {
                Id = nodes.Count + 1,
                Kind = mark ? RotationNodeKind.Add : RotationNodeKind.Skill,
                ParentId = parent.Id,
                DelayMs = mark ? 0 : random.NextDouble() < 0.1 ? random.Next(0, 201) : random.Next(400, 1_801),
            });
            return nodes[^1];
        }

        var tip = nodes[0];
        for (var i = random.Next(2, 8); i > 0; i--)
            tip = Step(tip);
        var frontier = new Queue<(RotationNode Node, int Depth)>();
        frontier.Enqueue((tip, 0));
        while (frontier.Count > 0 && nodes.Count < 120)
        {
            var (node, depth) = frontier.Dequeue();
            for (var variant = depth < 2 ? random.Next(2, 5) : 1; variant > 0; variant--)
            {
                var end = node;
                for (var i = random.Next(2, 11); i > 0; i--)
                    end = Step(end);
                if (depth < 2 && random.NextDouble() < 0.4)
                    frontier.Enqueue((end, depth + 1));
            }
        }

        return nodes;
    }

    // tree_layout.py's crossings: the links with a point inside another node's box inset by 2 px, each sampled along its
    // S-bend (48 steps) and its run along the child's row (24). Only boxes in the link's bounds can hold such a point.
    private static int Crossings(List<RotationNode> nodes, Dictionary<int, PlacedNode> placed)
    {
        var boxes = nodes.Select(node => (node.Id, Box: Box(placed[node.Id], 2))).ToArray();
        var crossings = 0;
        foreach (var node in nodes)
        {
            if (node.ParentId is not { } parentId)
                continue;

            var (parent, child) = (placed[parentId], placed[node.Id]);
            var (x, y, bend, end) = (parent.X + parent.Width / 2, parent.Y, parent.Bend, child.X - child.Width / 2);
            var bounds = (Left: x, Top: Math.Min(y, child.Y), Right: end, Bottom: Math.Max(y, child.Y));
            var near = boxes.Where(other => other.Id != parentId && other.Id != node.Id && Overlap(other.Box, bounds)).Select(other => other.Box).ToArray();
            List<(double X, double Y)> points = [];
            for (var i = 0; i <= 48; i++)
            {
                double s = i / 48.0, u = 1 - s;
                points.Add((u * u * u * x + 3 * u * u * s * (x + bend / 2) + 3 * u * s * s * (x + bend / 2) + s * s * s * (x + bend),
                    u * u * u * y + 3 * u * u * s * y + 3 * u * s * s * child.Y + s * s * s * child.Y));
            }

            for (var i = 0; i <= 24; i++)
                points.Add((x + bend + (end - x - bend) * i / 24, child.Y));
            if (points.Exists(point => Array.Exists(near, box => box.Left < point.X && point.X < box.Right && box.Top < point.Y && point.Y < box.Bottom)))
                crossings++;
        }

        return crossings;
    }

    // A node's box, inset by some px.
    private static (double Left, double Top, double Right, double Bottom) Box(PlacedNode node, double inset) =>
        (node.X - node.Width / 2 + inset, node.Y - RotationLayout.BoxHeight / 2 + inset, node.X + node.Width / 2 - inset, node.Y + RotationLayout.BoxHeight / 2 - inset);

    // Two boxes share some area (touching edges don't count).
    private static bool Overlap((double Left, double Top, double Right, double Bottom) a, (double Left, double Top, double Right, double Bottom) b) =>
        a.Left < b.Right && b.Left < a.Right && a.Top < b.Bottom && b.Top < a.Bottom;
}
