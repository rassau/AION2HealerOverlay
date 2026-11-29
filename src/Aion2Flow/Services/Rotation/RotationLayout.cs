namespace Cloris.Aion2Flow.Services.Rotation;

// Where each node of the plane goes, in world px (ux.md 1.1-1.3). x is time at scale px per ms after the tree's
// parentless node (a node's first cast with the delays as set: a node's children come after its back loop's turns),
// pushed right only where a node would touch the thing before it on its edge (its parent, or a buff or debuff mark); one
// row per leaf in pre-order, a parent's row midway between its first and last child's, and the tree moved so that its
// parentless node stands where its X, Y say. Rows are Row apart, more around a row with a grown node and under a row whose
// back loops need more than one lane; that comes from the tree, the sizes and the times, never from the scale, so zooming
// never moves a node up or down. Siblings keep creation order (their ids); a collapsed node is a leaf and hides its branch.
// A link bends in the free space after its parent, never past the first thing on any of its edges, then runs straight along
// the child's row, so it crosses no node and no mark.
// ponytail: laid out in full on every change, O(n) per tree, a walk of its path (4,096 casts at most) and a scan of its
// target's branch per back loop, and every pair of loops under one row for the lanes; fine for the few hundred nodes and the
// few loops a plane has.
public static class RotationLayout
{
    // Row: a node's 74 px slot, then 22 px where a back loop runs 14 px under the views with its 12 px label (RotationPlane),
    // 2 px clear of the next row's edge labels. Lane: each further lane of back loops under a row runs this much deeper.
    public const double SkillWidth = 40, MarkWidth = 24, BoxHeight = 74, Gap = 16, Row = 96, MaxBend = 120, Lane = 14;
    // A skill node's icon side at its usual size, and an Add or Remove node's or a mark's.
    public const double SkillSide = 32, MarkSide = 20;

    // sizes: the nodes RotationPlane grew to fit their numbers (every other node has its kind's size). marks: the buff
    // and debuff marks to put on edges (their ids none of a node's); a mark on a hidden edge isn't placed.
    public static RotationPlacement Place(IReadOnlyList<RotationNode> nodes, double scale, IReadOnlyDictionary<int, NodeSize>? sizes = null,
        IReadOnlyList<EdgeMark>? marks = null)
    {
        var children = nodes.Where(static node => node.ParentId is not null).OrderBy(static node => node.Id).ToLookup(static node => node.ParentId);
        Dictionary<int, RotationNode> byId = new(nodes.Count);
        foreach (var node in nodes)
            byId.TryAdd(node.Id, node);
        var onEdge = (marks ?? []).OrderBy(static mark => mark.T).ToLookup(static mark => (mark.ParentId, mark.ChildId));
        Dictionary<int, PlacedNode> placed = new(nodes.Count);
        Dictionary<int, PlacedLoop> loops = [];
        foreach (var root in nodes.Where(static node => node.ParentId is null))
        {
            // Time and x, parents before children, in pre-order: each edge's marks before its child, a leaf's after it.
            // Reach: where the first thing on a node's edges begins, which its links' bends stay before.
            List<(int Id, List<RotationNode> Kids)> order = [];
            List<(int Id, int On)> marked = [];
            Dictionary<int, double> reach = [];
            var stack = new Stack<RotationNode>();
            stack.Push(root);
            placed[root.Id] = Sized(root, root.X, 0, sizes);
            while (stack.TryPop(out var node))
            {
                List<RotationNode> kids = node.Collapsed ? [] : [.. children[node.Id]];
                order.Add((node.Id, kids));
                var end = placed[node.Id].T + LoopTime(node, byId);
                if (kids.Count == 0)
                    After(node.Id, null, double.PositiveInfinity);
                for (var i = kids.Count - 1; i >= 0; i--)
                {
                    var t = end + kids[i].DelayMs;
                    var before = After(node.Id, kids[i].Id, t);
                    var kid = Sized(kids[i], 0, t, sizes);
                    placed[kids[i].Id] = kid = kid with { X = Math.Max(before.X + (before.Width + kid.Width) / 2 + Gap, root.X + t * scale) };
                    Reach(node.Id, kid);
                    stack.Push(kids[i]);
                }
            }

            // Row coordinates: a leaf's row, a parent's midway between its first and last child's; and per row half the
            // growth of its tallest node (a node between two rows has room around it).
            Dictionary<int, double> rows = [];
            var leaves = 0;
            foreach (var (id, kids) in order)
            {
                if (kids.Count == 0)
                    rows[id] = leaves++;
            }

            for (var i = order.Count - 1; i >= 0; i--)
            {
                var (id, kids) = order[i];
                if (kids.Count > 0)
                    rows[id] = (rows[kids[0].Id] + rows[kids[^1].Id]) / 2;
            }

            var grown = new double[leaves];
            foreach (var (id, _) in order)
            {
                if (rows[id] == Math.Floor(rows[id]))
                    grown[(int)rows[id]] = Math.Max(grown[(int)rows[id]], placed[id].Grow / 2);
            }

            // Each back loop runs under the lowest row reached by its stretch (its target down to its node) and by the rest of
            // its target's branch up to its node's time, so under a branch that hangs off the stretch into its run too (by
            // time, so zoom moves nothing up or down). Under one row two loops that overlap or touch take lanes of their own,
            // the shorter stretch the shallower; loops apart share one.
            List<Looped> looped = [];
            foreach (var (id, _) in order)
            {
                if (byId[id].LoopToId is not { } to || !rows.ContainsKey(to))
                    continue;

                HashSet<int> stretch = [id];
                for (var up = byId[id]; up.Id != to && up.ParentId is { } parentId && byId.TryGetValue(parentId, out var above); up = above)
                    stretch.Add(parentId);
                if (!stretch.Contains(to))
                    continue;

                var reached = order.Where(step => placed[step.Id].T <= placed[id].T && Under(step.Id, to)).Max(step => rows[step.Id]);
                looped.Add(new Looped(id, to, stretch, (int)Math.Ceiling(reached), placed[to].T, placed[id].T));
            }

            var lanes = new int[leaves];
            Dictionary<int, int> lane = [];
            foreach (var loop in looped.OrderBy(static loop => loop.Stretch.Count).ThenBy(static loop => loop.Until - loop.From).ThenBy(static loop => loop.Id))
            {
                var taken = looped.Where(other => lane.ContainsKey(other.Id) && other.Gap == loop.Gap && Clash(loop, other, byId)).Select(other => lane[other.Id]).ToHashSet();
                var free = 0;
                while (taken.Contains(free))
                    free++;
                lane[loop.Id] = free;
                lanes[loop.Gap] = Math.Max(lanes[loop.Gap], free + 1);
            }

            // The rows' lines: Row apart, with half the growth of the tallest node on either row, and a lane's worth under a
            // row for each lane past its first. Each node on its row coordinate's line (between two rows that part of the way
            // from the upper line to the lower, so a parent with a whole row stands on it where the rows around it differ),
            // the bends, the marks on their rows.
            var line = new double[leaves];
            for (var r = 1; r < leaves; r++)
                line[r] = line[r - 1] + Row + grown[r - 1] + grown[r] + Lane * Math.Max(0, lanes[r - 1] - 1);
            foreach (var (id, _) in order)
            {
                var (upper, lower) = ((int)Math.Floor(rows[id]), (int)Math.Ceiling(rows[id]));
                placed[id] = placed[id] with { Y = line[upper] + (rows[id] - upper) * (line[lower] - line[upper]) };
                if (reach.TryGetValue(id, out var first))
                    placed[id] = placed[id] with { Bend = Math.Min(MaxBend, first - (placed[id].X + placed[id].Width / 2)) };
            }

            foreach (var (id, on) in marked)
                placed[id] = placed[id] with { Y = placed[on].Y };

            // How far under each row's line its lowest view reaches: its nodes' and those between it and the row above.
            var lowest = new double[leaves];
            foreach (var (id, _) in order)
            {
                var r = (int)Math.Ceiling(rows[id]);
                lowest[r] = Math.Max(lowest[r], placed[id].Bottom - line[r]);
            }

            // Then the tree onto its parentless node's y; each loop's run Lane px under its row's lowest view, a lane's worth
            // deeper per lane.
            var dy = root.Y - placed[root.Id].Y;
            foreach (var id in order.Select(static step => step.Id).Concat(marked.Select(static mark => mark.Id)))
                placed[id] = placed[id] with { Y = placed[id].Y + dy };
            foreach (var loop in looped)
                loops[loop.Id] = new PlacedLoop(loop.To, lane[loop.Id], line[loop.Gap] + dy + lowest[loop.Gap] + Lane * (lane[loop.Id] + 1), 0);

            // The marks of an edge (a leaf's: child null) in time order after its parent, each at its time (never past the
            // child's) or pushed right to touch the thing before it; the last thing placed (the parent without marks).
            PlacedNode After(int parentId, int? childId, double childT)
            {
                var before = placed[parentId];
                foreach (var mark in onEdge[(parentId, childId)])
                {
                    var t = Math.Min(mark.T, childT);
                    var at = placed[mark.Id] = new PlacedNode(Math.Max(before.X + (before.Width + mark.Width) / 2 + Gap, root.X + t * scale), 0, t, mark.Width, 0, MarkSide,
                        MarkSide);
                    marked.Add((mark.Id, childId ?? parentId));
                    Reach(parentId, at);
                    before = at;
                }

                return before;
            }

            void Reach(int id, PlacedNode thing) => reach[id] = Math.Min(reach.GetValueOrDefault(id, double.PositiveInfinity), thing.X - thing.Width / 2);

            // The node, or a node below it.
            bool Under(int id, int top)
            {
                for (int? up = id; up is { } at; up = byId[at].ParentId)
                {
                    if (at == top)
                        return true;
                }

                return false;
            }
        }

        // Loops into one target: each one after the shallowest comes up further left.
        foreach (var target in loops.GroupBy(static pair => pair.Value.To).ToList())
        {
            var rank = 0;
            foreach (var (id, loop) in target.OrderBy(static pair => pair.Value.Depth).ThenBy(static pair => pair.Key))
                loops[id] = loop with { Rank = rank++ };
        }

        return new RotationPlacement(placed, loops);
    }

    // A node at x and time t, as RotationPlane grew it or at its kind's size, with its kind's usual icon side (Grow's base).
    private static PlacedNode Sized(RotationNode node, double x, double t, IReadOnlyDictionary<int, NodeSize>? sizes)
    {
        var (width, side) = node.Kind == RotationNodeKind.Skill ? (SkillWidth, SkillSide) : (MarkWidth, MarkSide);
        return sizes is not null && sizes.TryGetValue(node.Id, out var size) ? new(x, 0, t, size.Width, 0, size.Side, side) : new(x, 0, t, width, 0, side, side);
    }

    // Two loops under one row overlap or touch unless one comes after the other on a path with a node between them (its top
    // below the other's node, past that node's child): loops on two branches can lie over each other at any zoom, as
    // pushes move one branch further right than the other, and so can those that share a node or touch.
    private static bool Clash(Looped a, Looped b, Dictionary<int, RotationNode> byId) => !After(a, b, byId) && !After(b, a, byId);

    // later's top hangs below earlier's node with a node between them.
    private static bool After(Looped earlier, Looped later, Dictionary<int, RotationNode> byId)
    {
        for (var up = byId[later.To].ParentId is { } parent ? byId[parent].ParentId : null; up is { } id; up = byId[id].ParentId)
        {
            if (id == earlier.Id)
                return true;
        }

        return false;
    }

    // How long a node's own back loop goes on after its first cast, with the delays as set: its path from its tree's top
    // walked with the back loops on it (BackLoop.Expand), from the node's first cast to the end; 0 without a loop.
    private static double LoopTime(RotationNode node, Dictionary<int, RotationNode> byId)
    {
        if (node.LoopToId is null)
            return 0;

        List<RotationNode> path = [node];
        while (path[0].ParentId is { } parentId && byId.TryGetValue(parentId, out var parent))
            path.Insert(0, parent);
        RotationNodeSpec[] specs = [.. path.Select(step => new RotationNodeSpec(step.Id, step.ParentId, step.Kind, step.SkillId, step.DelayMs, 0, null,
            step.LoopToId is { } to && byId.TryGetValue(to, out var target) ? new BackLoop(to, step.LoopCount, step.LoopDelay(target)) : null))];
        var steps = BackLoop.Expand(specs).Steps;
        var first = steps.FindIndex(step => step.Step == specs.Length - 1);
        return first < 0 ? 0 : steps.Skip(first + 1).Sum(static step => step.DelayMs);
    }

    // A back loop of a node (Id) to To with the nodes from To down to it, the leaf row it runs under, and its time span.
    private sealed record Looped(int Id, int To, HashSet<int> Stretch, int Gap, double From, double Until);
}

// What RotationLayout.Place lays out: every shown node and mark (by its id) and every shown back loop (by its node's id).
public sealed record RotationPlacement(Dictionary<int, PlacedNode> Nodes, Dictionary<int, PlacedLoop> Loops);

// A node or mark on the plane in world px: its centre, its time after its tree's parentless node (ms; its first cast), its
// width, how far the S-bends of the links out of it reach (0 with nothing after it shown): a link runs from the node's right
// edge (X + Width / 2, Y) as a cubic through (+Bend / 2, Y) and (+Bend / 2, the child's Y) to (+Bend, the child's Y), then
// straight through the edge's marks to the child's left edge; its icon's side, and its kind's usual one, which Grow counts
// from (a skill node's 32 px, an Add or Remove node's or a mark's 20). A grown node's view is Grow taller around its
// icon's centre: its slot (its view and the band of its edge label above it) reaches from Top to Bottom. A mark stands on
// its edge's row: RotationPlane centres it on that link's height (Top and Bottom are a node's).
public readonly record struct PlacedNode(double X, double Y, double T, double Width, double Bend, double Side, double UsualSide)
{
    public double Grow => Math.Max(0, Side - UsualSide);

    public double Top => Y - RotationLayout.BoxHeight / 2 - Grow / 2;

    public double Bottom => Y + RotationLayout.BoxHeight / 2 + Grow / 2;
}

// A node RotationPlane grew to fit its numbers: its box's width and its icon's side.
public readonly record struct NodeSize(double Width, double Side);

// A buff or debuff mark for an edge: its id (none of a node's: negative), the edge it sits on (ChildId null: after the leaf
// ParentId), its time after the tree's parentless node (ms; past the child's it stands at the child's) and its width.
public readonly record struct EdgeMark(int Id, int ParentId, int? ChildId, double T, double Width);

// A back loop on the plane: its target, its lane under the lowest row it reaches (its stretch's and its target's branch's up
// to its node's time; 0 the shallowest), the world y its run takes there, and how many loops into the same target run
// shallower (each one more comes up further left).
public readonly record struct PlacedLoop(int To, int Lane, double Depth, int Rank);
