namespace Cloris.Aion2Flow.Services.Rotation;

// Where the plane's buff and debuff marks go: each window the root's tree opens, its start and its end on each path, in the
// single pass the path damage uses (RotationSimulator.Walk from a fresh start in world 0, with its skips, cooldowns, draws
// and back loops); the target's Stagger aside. A start stands right behind the node whose cast opens the window, on the
// edge to the path's next node (after a leaf: on none), one per window key and node, from its first cast that opens it; an
// Add node is its own start. An end stands on the edge from the last node visited before it to the path's next node (an
// end from a duration comes before anything at its millisecond), one per window key, source and edge, from its first turn
// there; a window a later open of its key renews, a Remove node closes or that is on until removed has none, and one still
// on after the path's last node stands right after it (after its start, where the leaf's cast opened it). A mark on a part
// that several paths share is one mark. Its plane time is its edge parent's (the layout's T) plus how long after that
// node's visit it comes in the pass (the layout keeps it from passing the edge's child); inside a back loop's stretch that
// is where it falls in the first turn, as the plane draws a stretch once, and one that comes after a looped node's last
// turn, on the way to its child, counts back from that child's time by its delay, as the child stands after the turns.
// ponytail: a walk per leaf and a scan from each window's start to its end, on the UI thread; fine for the trees a plane
// holds, a binary search over the visits if back loops of thousands of windows ever make it slow.
public static class RotationMarks
{
    // tree: the root's tree as the engine takes it (its first parentless node is the root; any other parentless node and
    // its branch is a fragment: no marks). placed: the layout's nodes (RotationLayout.Place at any scale, its T doesn't
    // depend on it); an edge it doesn't place (a folded branch's) gets no mark. In plane time order, a tie buffs before
    // debuffs, then by key, a start before an end, then in walk order (the layout keeps that order on an edge).
    public static List<AuraMark> Of(RotationNodeSpec[] tree, PlayerStats stats, TargetModel target, IReadOnlyDictionary<int, PlacedNode> placed)
    {
        if (Array.Find(tree, static node => node.ParentId is null) is not { } root)
            return [];

        var simulator = new RotationSimulator(stats, target);
        var kit = new ClericKit(stats, target);
        var children = tree.ToLookup(static node => node.ParentId);
        List<AuraMark> marks = [];
        HashSet<(string Key, int Source, int? Child)> started = [];
        HashSet<(string Key, int Source, int Parent, int? Child)> ended = [];
        var paths = new Stack<RotationNodeSpec[]>();
        paths.Push([root]);
        while (paths.TryPop(out var path))
        {
            var kids = children[path[^1].Id].ToList();
            if (kids.Count == 0)
                Mark(path);
            foreach (var kid in kids)
                paths.Push([.. path, kid]);
        }

        return [.. marks.OrderBy(static mark => mark.T).ThenBy(static mark => mark.Side).ThenBy(static mark => mark.Key, StringComparer.Ordinal)
            .ThenBy(static mark => !mark.Start)];

        // One leaf's path: its walk's windows, each by the visit that opened it (its StartSeq).
        void Mark(RotationNodeSpec[] path)
        {
            var walked = simulator.Walk(path, double.PositiveInfinity, 0, null, trail: true);
            var trail = walked.Trail!;
            // Which visit of its node each visit is: 2 and more inside a back loop.
            var turns = new int[trail.Count];
            var visits = new int[path.Length];
            for (var k = 0; k < trail.Count; k++)
                turns[k] = ++visits[trail[k].Step];

            foreach (var (key, windows) in walked.Auras.Windows)
            {
                if (key == RotationSimulator.StaggerKey)
                    continue;

                for (var j = 0; j < windows.Count; j++)
                {
                    var window = windows[j];
                    var (step, at) = trail[window.StartSeq];
                    var source = path[step];
                    var own = source.Kind == RotationNodeKind.Skill;
                    var skill = own ? source.SkillId / 10_000 * 10_000
                        : source.Buff?.Key is { } buff && RotationData.Buffs.TryGetValue(buff, out var given) ? given.Giver : 0;
                    if (own && started.Add((key, source.Id, Next(path, step))) && At(path, step, window.StartMs - at) is { } from)
                    {
                        var length = kit.Cast(source.SkillId).Opens.FirstOrDefault(open => open.Key == key)?.DurationMs ?? window.EndMs - window.StartMs;
                        var renews = j > 0 && windows[j - 1].EndMs == window.StartMs && windows[j - 1].EndSeq == window.StartSeq;
                        marks.Add(new AuraMark(true, window.Side, key, skill, source.Id, source.Id, Next(path, step), from, window.StartMs, length, at,
                            turns[window.StartSeq], renews, null));
                    }

                    // An end of its own: not renewed or closed (that open's or Remove's sequence ended it), not on until
                    // removed, and on at all.
                    if (window.EndSeq != int.MinValue || double.IsPositiveInfinity(window.EndMs) || window.EndMs <= window.StartMs)
                        continue;

                    var last = window.StartSeq;
                    while (last + 1 < trail.Count && trail[last + 1].At < window.EndMs)
                        last++;
                    var (on, visitAt) = trail[last];
                    if (last < trail.Count - 1)
                    {
                        // Leaving along the edge (the next visit is its child's): after a looped node's last turn, it counts
                        // from the child back.
                        var leaving = trail[last + 1].Step == on + 1;
                        if (At(path, on, window.EndMs - visitAt, leaving) is { } to && ended.Add((key, source.Id, path[on].Id, Next(path, on))))
                        {
                            marks.Add(new AuraMark(false, window.Side, key, skill, source.Id, path[on].Id, Next(path, on), to, window.EndMs,
                                window.EndMs - window.StartMs, at, turns[leaving ? last + 1 : last], false, null));
                        }
                    }
                    else if (!walked.Flags.HasFlag(RotationFlags.LoopsCut) && placed.TryGetValue(path[^1].Id, out var leaf))
                    {
                        // Still on after the path's last node (a pass cut before it has none): right after it, once per
                        // key, as only a key's last window can be; where the leaf's cast opened it, at that start's time,
                        // so the start stands before it.
                        marks.Add(new AuraMark(false, window.Side, key, skill, source.Id, path[^1].Id, null, leaf.T + (step == path.Length - 1 ? window.StartMs - at : 0),
                            window.EndMs, window.EndMs - window.StartMs, at, 1, false, window.EndMs - visitAt));
                    }
                }
            }
        }

        // A mark's plane time offset ms after a visit of the path's step, on the edge from that step to the next: the step's
        // layout time and the offset, or leaving along the edge, the next step's back by its delay (after a looped step's
        // turns); none on an edge the layout doesn't place.
        double? At(RotationNodeSpec[] path, int step, double offset, bool leaving = false) =>
            !placed.TryGetValue(path[step].Id, out var parent) ? null
            : step + 1 == path.Length ? parent.T + offset
            : !placed.TryGetValue(path[step + 1].Id, out var child) ? null
            : (leaving ? child.T - path[step + 1].DelayMs : parent.T) + offset;
    }

    // The node after a step of the path (null after its last).
    private static int? Next(RotationNodeSpec[] path, int step) => step + 1 < path.Length ? path[step + 1].Id : null;
}

// A buff or debuff mark of the plane (RotationMarks): where a window starts (Start) or ends, on the edge from ParentId to
// ChildId (null: after the leaf ParentId); on you (Owner: a buff) or the target (a debuff); its window key ("CoT",
// "buff:Fury"); the skill whose icon and name it shows (the opening cast's, an Add node's giver's; 0 where the game data
// has none); SourceId, the node whose cast or Add opened it, and SourceMs, that visit's time in the pass. T: its plane time
// (ms after the root: its edge parent's layout T and how long after that node's visit it comes, or on the way from a
// looped node's last turn to its child, the child's T back by its delay; still on after the leaf: the leaf's, or where the
// leaf's cast opened its window, that start's; the layout keeps it from passing the edge's child). PassMs: when it starts
// or ends in the pass. DurationMs: how long the window is on from its start (+∞ until removed). Turn: which visit of its
// edge parent it comes after, or on the way to the child, which visit of the child it comes before (2 and more: inside a
// back loop). Renews: a start whose window renews one of its key that was still on. LeftMs: still on after the path's
// last node, how long after that node's last visit it ends (null otherwise).
public sealed record AuraMark(bool Start, AuraSide Side, string Key, int SkillId, int SourceId, int ParentId, int? ChildId, double T,
    double PassMs, double DurationMs, double SourceMs, int Turn, bool Renews, double? LeftMs);
