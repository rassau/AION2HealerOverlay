using System.Text;
using System.Text.Json;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.Services.Rotation;

namespace Cloris.Aion2Flow.Tests.Services;

public sealed class RotationTreeTests
{
    private const int EarthsRetribution = 17010000, ThunderAndLightning = 17020000, Discharge = 17030000, JudgmentThunder = 17040000,
        DivineAura = 17150000, Condemnation = 17350000, EarthPunishment = 17400000, Fury = 12780000, UndefeatedMantra = 18190000;
    private const double Scale = 0.2;                                  // 200 px/s, the plane's first scale

    // One parent per node: nothing goes under itself or into its own branch. A node that gains a parent keeps its delay; a
    // skill's 0 (new from the palette, free, or a former root) becomes the default after the nearest skill above (Earth's
    // Retribution to Thunder and Lightning: the pair's measured 402 ms); a mark takes no time. The root is the first node on
    // the plane and stays the top of its tree: moved under a fragment, that fragment's top is the root.
    [Fact]
    public void Edits_Keep_A_Strict_Tree()
    {
        var tree = new RotationTree();
        var root = tree.Add(Skill(EarthsRetribution));
        var a = tree.Add(Skill(ThunderAndLightning, root.Id));
        var b = tree.Add(Skill(Discharge, a.Id));
        Assert.Equal(root.Id, tree.RootId);
        Assert.Equal((402, RotationData.DefaultDelay(ThunderAndLightning, Discharge).Ms), (a.DelayMs, b.DelayMs));
        Assert.False(tree.CanReparent(a.Id, a.Id));
        Assert.False(tree.CanReparent(a.Id, b.Id));
        Assert.False(tree.Reparent(root.Id, b.Id));
        Assert.Equal([root.Id, a.Id, b.Id], tree.Path(b.Id).Select(node => node.Id));

        var mark = tree.Add(new RotationNode { Kind = RotationNodeKind.Add, SkillId = Fury, BuffKey = "Fury", ParentId = b.Id, DelayMs = 300 });
        var after = tree.Add(Skill(EarthPunishment, mark.Id));
        Assert.Equal((0, RotationData.DefaultDelay(Discharge, EarthPunishment).Ms), (mark.DelayMs, after.DelayMs));

        var free = tree.Add(Skill(JudgmentThunder, x: 400, y: 900));
        Assert.Equal((root.Id, 0), (tree.RootId!.Value, free.DelayMs));
        Assert.True(tree.Reparent(free.Id, root.Id));
        Assert.Equal(RotationData.DefaultDelay(EarthsRetribution, JudgmentThunder).Ms, free.DelayMs);
        b.DelayMs = 777;
        Assert.True(tree.Reparent(b.Id, root.Id));
        Assert.Equal(((int?)root.Id, 777), (b.ParentId, b.DelayMs));

        // Detached, a node is a fragment where it was dropped; the root under a fragment's node makes that fragment the
        // root's tree; "Make it the root" turns it back, and on a node inside a tree it means that tree.
        tree.Detach(a.Id, 50, 60);
        Assert.Equal(((int?)null, 50d, 60d, (int?)root.Id), (a.ParentId, a.X, a.Y, tree.RootId));
        Assert.True(tree.Reparent(root.Id, a.Id));
        Assert.Equal(a.Id, tree.RootId);
        Assert.Equal(RotationData.DefaultDelay(ThunderAndLightning, EarthsRetribution).Ms, root.DelayMs);
        tree.Detach(root.Id, 0, 0);
        Assert.Equal(a.Id, tree.RootId);
        tree.MakeRoot(root.Id);
        Assert.Equal(root.Id, tree.RootId);
        tree.MakeRoot(after.Id);
        Assert.Equal(root.Id, tree.RootId);
    }

    // Deleting the root: its first child becomes the root and the others fragments, each where it stood, so nothing on the
    // plane moves; a fragment's top hands its children on the same way. With the root's tree gone the lowest-id parentless
    // node is the root, and on an empty plane none.
    [Fact]
    public void Deleting_The_Root_Makes_Its_First_Child_The_Root_And_The_Others_Fragments()
    {
        var tree = new RotationTree();
        var root = tree.Add(Skill(EarthsRetribution, x: 100, y: 300));
        var a = tree.Add(Skill(ThunderAndLightning, root.Id));
        var discharge = tree.Add(Skill(Discharge, a.Id));
        var b = tree.Add(Skill(EarthPunishment, root.Id, 900));
        tree.Add(Skill(EarthsRetribution, b.Id, 600));
        tree.Add(Skill(JudgmentThunder, b.Id, 1_200));
        var c = tree.Add(Skill(JudgmentThunder, root.Id, 1_500));
        var fragment = tree.Add(Skill(EarthsRetribution, x: 100, y: 1_200));
        var d = tree.Add(Skill(ThunderAndLightning, fragment.Id));
        var e = tree.Add(Skill(JudgmentThunder, fragment.Id, 700));
        var before = RotationLayout.Place(tree.Nodes, Scale).Nodes;

        tree.Delete(root.Id, Scale);
        Assert.Equal(a.Id, tree.RootId);
        Assert.All(new[] { a, b, c }, node => Assert.Null(node.ParentId));
        AssertStill(tree, before);

        tree.Delete(fragment.Id, Scale);
        Assert.Equal(a.Id, tree.RootId);
        Assert.All(new[] { d, e }, node => Assert.Null(node.ParentId));
        AssertStill(tree, before);

        tree.DeleteBranch(a.Id);
        Assert.Equal(b.Id, tree.RootId);
        Assert.Null(tree.Find(discharge.Id));
        tree.MakeRoot(c.Id);
        tree.Delete(c.Id, Scale);
        Assert.Equal(b.Id, tree.RootId);
        while (tree.RootId is { } id)
            tree.DeleteBranch(id);
        Assert.Empty(tree.Nodes);
    }

    // A deleted root's children stay where the plane drew them, its grown root and the buff and debuff marks on its link
    // pushing them further right than its times alone would.
    [Fact]
    public void Deleting_The_Root_Keeps_Its_Children_Where_Its_Marks_Pushed_Them()
    {
        var tree = new RotationTree();
        var root = tree.Add(Skill(EarthPunishment, x: 100, y: 300));
        var child = tree.Add(Skill(EarthsRetribution, root.Id, 900));
        Dictionary<int, NodeSize> sizes = new() { [root.Id] = new(52, 44) };
        EdgeMark[] marks = [new(-1, root.Id, child.Id, 0, 24), new(-2, root.Id, child.Id, 50, 24)];
        var drawn = RotationLayout.Place(tree.Nodes, 0.05, sizes, marks).Nodes[child.Id];
        Assert.NotEqual(RotationLayout.Place(tree.Nodes, 0.05).Nodes[child.Id].X, drawn.X);

        tree.Delete(root.Id, 0.05, sizes, marks);
        Assert.Equal((drawn.X, drawn.Y), (child.X, child.Y));
    }

    // Deleting a node with a parent hands its children to that parent, each with its own delay; the root stays. Shift+Delete
    // takes the node with its branch.
    [Fact]
    public void Delete_Hands_The_Children_To_The_Parent_With_Their_Delays()
    {
        var tree = new RotationTree();
        var root = tree.Add(Skill(EarthsRetribution));
        var a = tree.Add(Skill(ThunderAndLightning, root.Id));
        var b = tree.Add(Skill(Discharge, a.Id, 540));
        var mark = tree.Add(new RotationNode { Kind = RotationNodeKind.Add, SkillId = Fury, BuffKey = "Fury", ParentId = a.Id });
        var c = tree.Add(Skill(JudgmentThunder, a.Id, 700));
        var below = tree.Add(Skill(EarthsRetribution, c.Id, 600));

        tree.Delete(a.Id, Scale);
        Assert.Equal(root.Id, tree.RootId);
        Assert.Null(tree.Find(a.Id));
        (int, int)[] handed = [(b.Id, 540), (mark.Id, 0), (c.Id, 700)];
        Assert.Equal(handed, tree.Nodes.Where(node => node.ParentId == root.Id).Select(node => (node.Id, node.DelayMs)));
        Assert.Equal([root.Id, c.Id, below.Id], tree.Path(below.Id).Select(node => node.Id));

        tree.DeleteBranch(c.Id);
        Assert.Equal([root.Id, b.Id, mark.Id], tree.Nodes.Select(node => node.Id));
    }

    // A back loop goes to the node itself or one of its ancestors: a move that takes its target off the node's path drops
    // it, and so does deleting its target; one whose target stays above the node stays as it was.
    [Fact]
    public void A_Back_Loop_Goes_When_Its_Target_Leaves_Its_Path()
    {
        var tree = new RotationTree();
        var root = tree.Add(Skill(EarthsRetribution));
        var a = tree.Add(Skill(ThunderAndLightning, root.Id));
        var b = tree.Add(Skill(Discharge, a.Id));
        var c = tree.Add(Skill(JudgmentThunder, b.Id));
        (b.LoopToId, b.LoopCount, c.LoopToId, c.LoopCount, c.LoopDelayMs) = (a.Id, 2, root.Id, 3, 300);

        Assert.True(tree.Reparent(b.Id, root.Id));
        Assert.Equal(((int?)null, 0, (int?)root.Id, 3, (int?)300), (b.LoopToId, b.LoopCount, c.LoopToId, c.LoopCount, c.LoopDelayMs));

        var d = tree.Add(Skill(EarthPunishment, c.Id));
        (c.LoopToId, d.LoopToId, d.LoopCount) = (b.Id, root.Id, 1);
        tree.Delete(b.Id, Scale);
        Assert.Equal(((int?)null, (int?)root.Id), (c.LoopToId, d.LoopToId));
    }

    // A collapsed node hides its branch on the plane and counts it for its "+N" badge, and a selection inside the branch
    // shows on the topmost folded node; expanded, the branch is back.
    [Fact]
    public void Collapse_Hides_The_Branch_And_Counts_It()
    {
        var tree = new RotationTree();
        var root = tree.Add(Skill(EarthsRetribution));
        var a = tree.Add(Skill(ThunderAndLightning, root.Id));
        var b = tree.Add(Skill(Discharge, a.Id));
        var c = tree.Add(Skill(EarthsRetribution, b.Id, 600));
        var d = tree.Add(Skill(JudgmentThunder, a.Id, 700));
        var e = tree.Add(Skill(EarthPunishment, root.Id, 900));

        a.Collapsed = true;
        Assert.Equal(3, tree.Branch(a.Id).Count - 1);
        Assert.Equal([root.Id, a.Id, e.Id], RotationLayout.Place(tree.Nodes, Scale).Nodes.Keys.Order());
        Assert.Equal([a.Id, a.Id, a.Id, a.Id, root.Id, e.Id], new[] { a, b, c, d, root, e }.Select(node => tree.Shown(node.Id)));
        b.Collapsed = true;
        Assert.Equal(a.Id, tree.Shown(c.Id));

        a.Collapsed = false;
        Assert.Equal([root.Id, a.Id, b.Id, d.Id, e.Id], RotationLayout.Place(tree.Nodes, Scale).Nodes.Keys.Order());
        Assert.Equal((b.Id, d.Id), (tree.Shown(c.Id), tree.Shown(d.Id)));
    }

    // A saved file reads back as it was, a number the explorer can't use too. The session's first save keeps the file it
    // found (the last session's) as .bak, later saves leave that alone. A file that can't be read goes to .unreadable (a
    // later one beside it), the load starts empty, and the next save doesn't touch it.
    [Fact]
    public void The_File_Survives_A_Round_Trip_And_An_Unreadable_One_Is_Kept_Aside()
    {
        var folder = TempFolder();
        var path = Path.Combine(folder, "rotation-explorer", "explorer.json");
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            const string lastSession = """{"Version":1,"LoopMinutes":5,"Characters":[]}""";
            File.WriteAllText(path, lastSession);

            var file = Sample();
            Assert.True(RotationExplorerFile.Save(path, file));
            Assert.Equal(Json(file), Json(RotationExplorerFile.Load(path)));
            file.LoopMinutes = 10;
            file.Characters[0].Edits["attack"] = double.NaN;
            Assert.True(RotationExplorerFile.Save(path, file));
            Assert.Equal(Json(file), Json(RotationExplorerFile.Load(path)));
            Assert.Equal(lastSession, File.ReadAllText(path + ".bak"));
            Assert.False(File.Exists(path + ".tmp"));

            const string broken = """{"Version":1,"Characters":[""";
            File.WriteAllText(path, broken);
            var empty = RotationExplorerFile.Load(path);
            Assert.Equal(2, empty.LoopMinutes);
            Assert.Empty(empty.Characters);
            Assert.False(File.Exists(path));
            Assert.True(RotationExplorerFile.Save(path, empty));
            Assert.Equal(broken, File.ReadAllText(path + ".unreadable"));
            Assert.Equal(lastSession, File.ReadAllText(path + ".bak"));

            const string later = """{"Version":1,"Characters":[{""";
            File.WriteAllText(path, later);
            Assert.Empty(RotationExplorerFile.Load(path).Characters);
            Assert.Equal(broken, File.ReadAllText(path + ".unreadable"));
            Assert.Equal(later, File.ReadAllText(Assert.Single(Directory.GetFiles(Path.GetDirectoryName(path)!, "explorer.json.unreadable-*"))));
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    // A file another program holds while it loads is left alone: the load starts empty, no save writes over it, and once a
    // load reads it the saves go on.
    [Fact]
    public void A_File_Another_Program_Holds_Is_Never_Written_Over()
    {
        var folder = TempFolder();
        var path = Path.Combine(folder, "explorer.json");
        try
        {
            Directory.CreateDirectory(folder);
            const string kept = """{"Version":1,"LoopMinutes":5,"Characters":[]}""";
            File.WriteAllText(path, kept);
            using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
                Assert.Empty(RotationExplorerFile.Load(path).Characters);
            Assert.False(RotationExplorerFile.Save(path, new RotationExplorerFile()));
            Assert.Equal(kept, File.ReadAllText(path));
            Assert.False(File.Exists(path + ".unreadable"));

            Assert.Equal(5, RotationExplorerFile.Load(path).LoopMinutes);
            Assert.True(RotationExplorerFile.Save(path, new RotationExplorerFile()));
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    // The checked-in version 1 sample keeps reading, every field of it: a renamed property would load as empty without
    // any error.
    [Fact]
    public void A_Version_1_File_Still_Reads()
    {
        var folder = TempFolder();
        var path = Path.Combine(folder, "explorer.json");
        try
        {
            Directory.CreateDirectory(folder);
            File.Copy(Path.Combine(AppContext.BaseDirectory, "Fixtures", "rotation-explorer-v1.json"), path);
            var file = RotationExplorerFile.Load(path);
            Assert.True(File.Exists(path));
            Assert.Equal((1, 5, 2), (file.Version, file.LoopMinutes, file.Characters.Count));

            var first = file.Characters[0];
            Assert.Equal((2001, "abcd", (CharacterClass?)CharacterClass.Cleric, "dummy"), (first.ServerId, first.Character, first.Class, first.Target));
            Assert.Equal(((int?)1, 9), (first.Tree.RootId, first.Tree.NextId));
            (int, RotationNodeKind, int, string?, int?, int, int?, int?, bool, bool, double, double)[] nodes =
            [
                (1, RotationNodeKind.Skill, EarthsRetribution, null, null, 0, 820, null, false, false, 120, 300),
                (2, RotationNodeKind.Add, Fury, "Fury", 1, 0, null, 20_000, false, false, 0, 0),
                (3, RotationNodeKind.Skill, ThunderAndLightning, null, 2, 402, null, null, false, false, 0, 0),
                (4, RotationNodeKind.Skill, Discharge, null, 3, 540, 900, null, false, false, 0, 0),
                (5, RotationNodeKind.Remove, 0, "Fury", 4, 0, null, null, false, false, 0, 0),
                (6, RotationNodeKind.Skill, EarthPunishment, null, 1, 900, null, null, false, true, 0, 0),
                (7, RotationNodeKind.Skill, EarthsRetribution, null, 6, 600, null, null, false, false, 0, 0),
                (8, RotationNodeKind.Add, UndefeatedMantra, "UndefeatedMantra", null, 0, null, null, true, false, 400.5, 700),
            ];
            Assert.Equal(nodes, first.Tree.Nodes.Select(node => (node.Id, node.Kind, node.SkillId, node.BuffKey, node.ParentId, node.DelayMs,
                node.CloseDelayMs, node.DurationMs, node.UntilRemoved, node.Collapsed, node.X, node.Y)));
            Assert.Equal(new Dictionary<int, int> { [EarthsRetribution] = 16, [UndefeatedMantra] = 20 }, first.Levels);
            Assert.Equal(new Dictionary<string, double> { ["attack"] = 3_150, ["critDamage"] = 1.62 }, first.Edits);
            Assert.Equal("dummy", Assert.Single(first.TargetEdits).Key);
            Assert.Equal(new Dictionary<string, double> { ["critRate"] = 0.45 }, first.TargetEdits["dummy"]);

            var second = file.Characters[1];
            Assert.Equal((2002, "efgh", "npc:1000001"), (second.ServerId, second.Character, second.Target));
            Assert.Null(second.Class);
            Assert.Null(second.Tree.RootId);
            Assert.Empty(second.Tree.Nodes);
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    // A damaged tree is made whole on loading: a parent that isn't there is cut, a cycle once (where the walk up from a node
    // first meets a node twice, so the nodes below it stay put), an id met twice gets a new one past every id, and a root
    // that isn't there becomes the lowest-id parentless node; a negative delay is 0. A loop length the explorer doesn't
    // offer is 2 minutes.
    [Fact]
    public void Loading_Repairs_A_Damaged_Tree()
    {
        // 2's parent 1 isn't there; 4 → 6 → 5 → 4 is a cycle with 7 below 5; 3 is there twice; the root 99 isn't there.
        const string damaged = """
            {"LoopMinutes":0,"Characters":[{"ServerId":2001,"Character":"abcd","Tree":{"RootId":99,"NextId":2,"Nodes":[
              {"Id":2,"Kind":"Skill","SkillId":17010000,"ParentId":1},
              {"Id":3,"Kind":"Skill","SkillId":17020000,"ParentId":2,"DelayMs":-402,"CloseDelayMs":-900},
              {"Id":4,"Kind":"Skill","SkillId":17010000,"ParentId":6,"DelayMs":900},
              {"Id":5,"Kind":"Skill","SkillId":17020000,"ParentId":4,"DelayMs":402},
              {"Id":6,"Kind":"Skill","SkillId":17030000,"ParentId":5,"DelayMs":540},
              {"Id":7,"Kind":"Skill","SkillId":17040000,"ParentId":5,"DelayMs":700},
              {"Id":3,"Kind":"Skill","SkillId":17400000,"ParentId":2,"DelayMs":900}]}}]}
            """;
        var folder = TempFolder();
        var path = Path.Combine(folder, "explorer.json");
        try
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(path, damaged);
            var file = RotationExplorerFile.Load(path);
            var tree = Assert.Single(file.Characters).Tree;
            Assert.True(File.Exists(path));
            (int, int?)[] parents = [(2, null), (3, 2), (4, null), (5, 4), (6, 5), (7, 5), (8, 2)];
            Assert.Equal(parents, tree.Nodes.Select(node => (node.Id, node.ParentId)));
            Assert.Equal(((int?)2, 9, 2), (tree.RootId, tree.NextId, file.LoopMinutes));
            Assert.Equal((0, (int?)0), (tree.Nodes[1].DelayMs, tree.Nodes[1].CloseDelayMs));
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    // A loaded back loop is made whole: one to a sibling, to a node that isn't there or on a mark is dropped, and so is a
    // count without a target; a count is kept within 1-99 and a delay within 0-60,000 ms.
    [Fact]
    public void Loading_Repairs_Back_Loops()
    {
        const string damaged = """
            {"Characters":[{"ServerId":2001,"Character":"abcd","Tree":{"RootId":1,"NextId":8,"Nodes":[
              {"Id":1,"Kind":"Skill","SkillId":17010000},
              {"Id":2,"Kind":"Skill","SkillId":17020000,"ParentId":1,"DelayMs":402,"LoopToId":3,"LoopCount":1},
              {"Id":3,"Kind":"Skill","SkillId":17400000,"ParentId":1,"DelayMs":900,"LoopToId":1,"LoopCount":0,"LoopDelayMs":-5},
              {"Id":4,"Kind":"Skill","SkillId":17010000,"ParentId":3,"DelayMs":600,"LoopToId":4,"LoopCount":500,"LoopDelayMs":70000},
              {"Id":5,"Kind":"Skill","SkillId":17010000,"ParentId":4,"DelayMs":600,"LoopToId":99,"LoopCount":2},
              {"Id":6,"Kind":"Add","SkillId":12780000,"BuffKey":"Fury","ParentId":4,"LoopToId":1,"LoopCount":2},
              {"Id":7,"Kind":"Skill","SkillId":17010000,"ParentId":5,"DelayMs":600,"LoopCount":3,"LoopDelayMs":800}]}}]}
            """;
        var folder = TempFolder();
        var path = Path.Combine(folder, "explorer.json");
        try
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(path, damaged);
            var tree = Assert.Single(RotationExplorerFile.Load(path).Characters).Tree;
            (int, int?, int, int?)[] loops = [(1, null, 0, null), (2, null, 0, null), (3, 1, 1, 0), (4, 4, 99, 60_000), (5, null, 0, null), (6, null, 0, null), (7, null, 0, null)];
            Assert.Equal(loops, tree.Nodes.Select(node => (node.Id, node.LoopToId, node.LoopCount, node.LoopDelayMs)));
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    // Loaded picks keep an active skill's numbers 1-5, each once and ascending, and none picked stays none; a chain skill's,
    // a stigma's, a code that isn't a base id, an unknown skill's and a missing list go.
    [Fact]
    public void Loading_Repairs_The_Picks()
    {
        const string damaged = """
            {"Characters":[{"ServerId":2001,"Character":"abcd","Picks":{"17010000":[4,2,2,9,0],"17150000":[],"17020000":[1],"17400000":[2],
              "17010240":[1],"99990000":[1],"17060000":null}}]}
            """;
        var folder = TempFolder();
        var path = Path.Combine(folder, "explorer.json");
        try
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(path, damaged);
            var picks = Assert.Single(RotationExplorerFile.Load(path).Characters).Picks;
            Assert.Equal([(EarthsRetribution, "2,4"), (DivineAura, "")], picks.Select(static pair => (pair.Key, string.Join(",", pair.Value))));
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    // The loop lengths the drop-down offers (1, 2, 3, 4, 5 and 10 minutes) read back as saved; any other is 2 minutes.
    [Theory]
    [InlineData(3, 3)]
    [InlineData(4, 4)]
    [InlineData(7, 2)]
    public void Only_The_Offered_Loop_Lengths_Read_Back(int saved, int read)
    {
        var folder = TempFolder();
        var path = Path.Combine(folder, "explorer.json");
        try
        {
            Assert.True(RotationExplorerFile.Save(path, new RotationExplorerFile { LoopMinutes = saved }));
            Assert.Equal(read, RotationExplorerFile.Load(path).LoopMinutes);
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    // An export is indented JSON with camelCase names in the format's order and reads back as written: the tree with its
    // buff, its back loop and its fragment, the levels (givers' too), the picks (none for Condemnation) and the stats.
    [Fact]
    public void An_Export_Reads_Back_As_Written()
    {
        var rotation = new RotationExport
        {
            Format = RotationExport.Name,
            Version = 1,
            Class = CharacterClass.Cleric,
            LoopMinutes = 3,
            Tree = Sample().Characters[0].Tree,
            Levels = { [EarthsRetribution] = 16, [DivineAura] = 15, [Fury] = 15, [UndefeatedMantra] = 20 },
            Picks = { [EarthsRetribution] = [2, 4], [DivineAura] = [3], [Condemnation] = [] },
            Stats = new RotationExportStats { Player = { ["attack"] = 3_150.25, ["critDamage"] = 1.62 }, TargetStats = { ["critRate"] = 0.45 } },
        };

        using var stream = new MemoryStream();
        RotationExport.Write(stream, rotation);
        var text = Encoding.UTF8.GetString(stream.ToArray());
        Assert.StartsWith("""
            {
              "format": "aion2heal-rotation",
              "version": 1,
              "class": "Cleric",
              "loopMinutes": 3,
              "target": "dummy",
              "tree": {
                "rootId": 1,
            """.ReplaceLineEndings("\n"), text.ReplaceLineEndings("\n"), StringComparison.Ordinal);
        Assert.Contains("\"loopToId\": 1", text, StringComparison.Ordinal);
        Assert.Contains("\"attack\": 3150.25", text, StringComparison.Ordinal);
        Assert.Contains("\"targetStats\": {", text, StringComparison.Ordinal);

        stream.Position = 0;
        var read = Assert.IsType<RotationExport>(RotationExport.Read(stream));
        using var again = new MemoryStream();
        RotationExport.Write(again, read);
        Assert.Equal(text, Encoding.UTF8.GetString(again.ToArray()));
    }

    // Only this format's version 1 with a class comes in, every skill its class's (a level's may be a giver's, as Fury is
    // the Templar's): another format or version, no class, a skill unknown or another class's, a buff unknown, an id no plane
    // reaches, broken JSON or a null where none may be are refused. An empty Templar rotation reads (the window says it's
    // another class's).
    [Theory]
    [InlineData("""{"format":"aion2heal-rotation","version":1,"class":"Cleric","tree":{"nodes":[{"id":1,"kind":"Skill","skillId":17010000}]},"levels":{"17010000":15,"12780000":20},"picks":{"17010000":[2,4]}}""", true)]
    [InlineData("""{"format":"aion2heal-rotation","version":1,"class":"Templar"}""", true)]
    [InlineData("""{"format":"aion2heal-history","version":1,"class":"Cleric"}""", false)]
    [InlineData("""{"version":1,"class":"Cleric"}""", false)]
    [InlineData("""{"format":"aion2heal-rotation","version":2,"class":"Cleric"}""", false)]
    [InlineData("""{"format":"aion2heal-rotation","version":1}""", false)]
    [InlineData("""{"format":"aion2heal-rotation","version":1,"class":"Cleric","tree":{"nodes":[{"id":1,"kind":"Skill","skillId":99990000}]}}""", false)]
    [InlineData("""{"format":"aion2heal-rotation","version":1,"class":"Cleric","tree":{"nodes":[{"id":1,"kind":"Skill","skillId":12780000}]}}""", false)]
    [InlineData("""{"format":"aion2heal-rotation","version":1,"class":"Templar","tree":{"nodes":[{"id":1,"kind":"Skill","skillId":17010000}]}}""", false)]
    [InlineData("""{"format":"aion2heal-rotation","version":1,"class":"Cleric","tree":{"nodes":[{"id":1,"kind":"Add","buffKey":"NoSuchBuff"}]}}""", false)]
    [InlineData("""{"format":"aion2heal-rotation","version":1,"class":"Cleric","tree":{"nodes":[{"id":999999,"kind":"Skill","skillId":17010000}]}}""", true)]
    [InlineData("""{"format":"aion2heal-rotation","version":1,"class":"Cleric","tree":{"nodes":[{"id":1000000,"kind":"Skill","skillId":17010000}]}}""", false)]
    [InlineData("""{"format":"aion2heal-rotation","version":1,"class":"Cleric","levels":{"99990000":15}}""", false)]
    [InlineData("""{"format":"aion2heal-rotation","version":1,"class":"Cleric","picks":{"99990000":[1]}}""", false)]
    [InlineData("""{"format":"aion2heal-rotation","version":1,"class":"Cleric","tree":null}""", false)]
    [InlineData("""{"format":"aion2heal-rotation","version":1,"class":"Cleric","tree":{"nodes":[""", false)]
    public void Only_A_Rotation_The_Explorer_Can_Read_Comes_In(string json, bool read)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
        Assert.Equal(read, RotationExport.Read(stream) is not null);
    }

    // An import is made whole as explorer.json is: an id met twice gets a new one, a negative delay is 0, a place that isn't
    // a number is 0, a back loop to a sibling goes and a count is kept within 1-99, the picks keep an active skill's numbers
    // 1-5 once and ascending, and a loop length the explorer doesn't offer is 2 minutes. The file's next id isn't taken (the
    // next node's id would overflow): the one after the highest id is.
    [Fact]
    public void An_Import_Is_Made_Whole_As_Explorer_Json_Is()
    {
        const string damaged = """
            {"format":"aion2heal-rotation","version":1,"class":"Cleric","loopMinutes":7,"tree":{"rootId":1,"nextId":2147483647,"nodes":[
              {"id":1,"kind":"Skill","skillId":17010000,"x":"NaN","y":"-Infinity"},
              {"id":2,"kind":"Skill","skillId":17020000,"parentId":1,"delayMs":402,"loopToId":3,"loopCount":2},
              {"id":3,"kind":"Skill","skillId":17400000,"parentId":1,"delayMs":-900,"loopToId":3,"loopCount":500},
              {"id":3,"kind":"Skill","skillId":17040000,"parentId":1,"delayMs":900}]},
             "picks":{"17010000":[4,2,2,9],"17020000":[1]}}
            """;
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(damaged));
        var rotation = Assert.IsType<RotationExport>(RotationExport.Read(stream));

        (int, int?, int, int)[] nodes = [(1, null, 0, 0), (2, null, 0, 402), (3, 3, 99, 0), (4, null, 0, 900)];
        Assert.Equal(nodes, rotation.Tree.Nodes.Select(static node => (node.Id, node.LoopToId, node.LoopCount, node.DelayMs)));
        Assert.Equal((5, 0d, 0d), (rotation.Tree.NextId, rotation.Tree.Nodes[0].X, rotation.Tree.Nodes[0].Y));
        Assert.Equal(2, rotation.LoopMinutes);
        Assert.Equal([(EarthsRetribution, "2,4")], rotation.Picks.Select(static pair => (pair.Key, string.Join(",", pair.Value))));
    }

    // A plane of up to 500 nodes comes in, one more doesn't: the explorer would stall on a hand-made chain of thousands.
    [Theory]
    [InlineData(500, true)]
    [InlineData(501, false)]
    public void A_Rotation_Past_What_A_Plane_Holds_Is_Refused(int count, bool read)
    {
        var tree = new RotationTree();
        int? parent = null;
        for (var i = 0; i < count; i++)
            parent = tree.Add(Skill(EarthsRetribution, parent, 600)).Id;
        using var stream = new MemoryStream();
        RotationExport.Write(stream, new RotationExport { Format = RotationExport.Name, Version = 1, Class = CharacterClass.Cleric, Tree = tree });
        stream.Position = 0;
        Assert.Equal(read, RotationExport.Read(stream) is not null);
    }

    // Every node stands where it stood: rows exactly, x to the float rounding of a time counted from another top.
    private static void AssertStill(RotationTree tree, Dictionary<int, PlacedNode> before)
    {
        var now = RotationLayout.Place(tree.Nodes, Scale).Nodes;
        Assert.All(tree.Nodes, node =>
        {
            Assert.Equal(before[node.Id].X, now[node.Id].X, 1e-9);
            Assert.Equal(before[node.Id].Y, now[node.Id].Y);
        });
    }

    // A character with every field set: a tree with a buff, a back loop, a remove node, a folded branch and a fragment, and
    // picks (none picked for Condemnation).
    private static RotationExplorerFile Sample()
    {
        var tree = new RotationTree();
        var root = tree.Add(Skill(EarthsRetribution, x: 120, y: 300));
        root.CloseDelayMs = 820;
        var buff = tree.Add(new RotationNode { Kind = RotationNodeKind.Add, SkillId = Fury, BuffKey = "Fury", ParentId = root.Id, DurationMs = 20_000 });
        var cast = tree.Add(Skill(ThunderAndLightning, buff.Id));
        (cast.LoopToId, cast.LoopCount, cast.LoopDelayMs) = (root.Id, 2, 700);
        tree.Add(new RotationNode { Kind = RotationNodeKind.Remove, BuffKey = "Fury", ParentId = cast.Id });
        tree.Add(Skill(EarthPunishment, root.Id, 900)).Collapsed = true;
        tree.Add(new RotationNode { Kind = RotationNodeKind.Add, SkillId = UndefeatedMantra, BuffKey = "UndefeatedMantra", UntilRemoved = true, X = 400.5, Y = 700 });
        return new RotationExplorerFile
        {
            LoopMinutes = 5,
            Characters =
            [
                new()
                {
                    ServerId = 2001,
                    Character = "abcd",
                    Class = CharacterClass.Cleric,
                    Tree = tree,
                    Levels = { [EarthsRetribution] = 16, [UndefeatedMantra] = 20 },
                    Picks = { [DivineAura] = [3], [Condemnation] = [] },
                    Edits = { ["attack"] = 3_150, ["critDamage"] = 1.62 },
                    TargetEdits = { ["dummy"] = new() { ["critRate"] = 0.45 } },
                    ReadStats = new() { At = new DateTimeOffset(2026, 11, 30, 21, 14, 3, TimeSpan.FromHours(1)), Table = { [19] = 382, [317] = 1_787 } },
                    SavedStats = new() { At = new DateTimeOffset(2026, 11, 29, 20, 0, 0, TimeSpan.Zero), Table = { [19] = 382, [317] = 1_609 }, Levels = { [EarthsRetribution] = 15 } },
                },
            ],
        };
    }

    private static RotationNode Skill(int skillId, int? parentId = null, int delayMs = 0, double x = 0, double y = 0) =>
        new() { Kind = RotationNodeKind.Skill, SkillId = skillId, ParentId = parentId, DelayMs = delayMs, X = x, Y = y };

    private static string Json(RotationExplorerFile file) => JsonSerializer.Serialize(file, RotationExplorerJsonContext.Default.RotationExplorerFile);

    private static string TempFolder() => Path.Combine(Path.GetTempPath(), $"aion2heal-rotation-{Guid.NewGuid():N}");
}
