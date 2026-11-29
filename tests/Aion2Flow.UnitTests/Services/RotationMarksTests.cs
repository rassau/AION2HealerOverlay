using System.Globalization;
using Cloris.Aion2Flow.Services.Rotation;
using Cloris.Aion2Flow.ViewModels;

namespace Cloris.Aion2Flow.Tests.Services;

// Where the plane's buff and debuff marks go (RotationMarks), on the training dummy with every rate 0: each tree laid out
// as the plane does and walked as the engine takes it.
public sealed class RotationMarksTests
{
    private const int EarthsRetribution = 17010000, ChainOfTorment = 17070000, DebilitatingMark = 17080000, EarthPunishment = 17400000,
        LightOfProtection = 17410000, NobleAura = 17440000, Fury = 12780000;

    private static readonly TargetModel Plain = new() { Rates = { ["own"] = new FlagRates(0, 0, 0, 0, [1, 0, 0, 0], 0) } };
    private static readonly PlayerStats NoTheostone = PlayerStats.Example with { TheostoneRate = 0 };

    // Chain of Torment's 13 s on the target: its start right behind it, its end on the edge into the node at 13 s exactly
    // (an end from a duration comes before anything at its millisecond), at its time.
    [Fact]
    public void A_Debuff_Ends_On_The_Edge_Where_It_Runs_Out()
    {
        var marks = Marks([Skill(1, ChainOfTorment), Skill(2, EarthsRetribution, 1, 6_500), Skill(3, EarthsRetribution, 2, 6_500), Skill(4, EarthsRetribution, 3, 2_000)]);

        Assert.Equal(
        [
            new AuraMark(true, AuraSide.Target, "CoT", ChainOfTorment, 1, 1, 2, 0, 0, 13_000, 0, 1, false, null),
            new AuraMark(false, AuraSide.Target, "CoT", ChainOfTorment, 1, 2, 3, 13_000, 13_000, 13_000, 0, 1, false, null),
        ], marks);
    }

    // Earth Punishment opens its debuff at its cast and Earth's Blessing on you 50 ms later, each for 20 s (its tier 4): both
    // start behind it and end between the nodes at 10.9 and 20.9 s. A target that staggers adds no mark for its Stagger.
    [Fact]
    public void Earth_Punishment_Starts_And_Ends_Its_Debuff_And_Earths_Blessing()
    {
        List<RotationNode> nodes = [Skill(1, EarthPunishment), Skill(2, EarthsRetribution, 1, 900), Skill(3, EarthsRetribution, 2, 10_000), Skill(4, EarthsRetribution, 3, 10_000)];
        var marks = Marks(nodes);

        Assert.Equal(
        [
            new AuraMark(true, AuraSide.Target, "EPd", EarthPunishment, 1, 1, 2, 0, 0, 20_000, 0, 1, false, null),
            new AuraMark(true, AuraSide.Owner, "EB", EarthPunishment, 1, 1, 2, 50, 50, 20_000, 0, 1, false, null),
            new AuraMark(false, AuraSide.Target, "EPd", EarthPunishment, 1, 3, 4, 20_000, 20_000, 20_000, 0, 1, false, null),
            new AuraMark(false, AuraSide.Owner, "EB", EarthPunishment, 1, 3, 4, 20_050, 20_050, 20_000, 0, 1, false, null),
        ], marks);
        Assert.Equal(marks, Marks(nodes, target: Plain with { TakesStagger = true, StaggerCap = 20 }));
    }

    // Light of Protection is on until removed: a start, no end. Noble Aura's 300 s outlast the path: its end stands right
    // after the last node with the time left after it.
    [Fact]
    public void An_Aura_Has_No_End_And_One_Still_On_Ends_After_The_Last_Node()
    {
        var marks = Marks([Skill(1, LightOfProtection), Skill(2, NobleAura, 1, 1_450), Skill(3, EarthsRetribution, 2, 700)]);

        Assert.Equal(
        [
            new AuraMark(true, AuraSide.Owner, "LoP", LightOfProtection, 1, 1, 2, 0, 0, double.PositiveInfinity, 0, 1, false, null),
            new AuraMark(true, AuraSide.Owner, "NA", NobleAura, 2, 2, 3, 1_450, 1_450, 300_000, 1_450, 1, false, null),
            new AuraMark(false, AuraSide.Owner, "NA", NobleAura, 2, 3, null, 2_150, 301_450, 300_000, 1_450, 1, false, 299_300),
        ], marks);
    }

    // A leaf that opens a window: its start after the leaf stands before that window's end still on after it. Earth
    // Punishment as the leaf: its debuff's start and end at its time, Earth's Blessing's 50 ms later, each start first.
    [Fact]
    public void A_Leafs_Start_Stands_Before_Its_Own_Still_On_End()
    {
        var marks = Marks([Skill(1, EarthsRetribution), Skill(2, EarthPunishment, 1, 1_000)]);

        Assert.Equal(
        [
            new AuraMark(true, AuraSide.Target, "EPd", EarthPunishment, 2, 2, null, 1_000, 1_000, 20_000, 1_000, 1, false, null),
            new AuraMark(false, AuraSide.Target, "EPd", EarthPunishment, 2, 2, null, 1_000, 21_000, 20_000, 1_000, 1, false, 20_000),
            new AuraMark(true, AuraSide.Owner, "EB", EarthPunishment, 2, 2, null, 1_050, 1_050, 20_000, 1_000, 1, false, null),
            new AuraMark(false, AuraSide.Owner, "EB", EarthPunishment, 2, 2, null, 1_050, 21_050, 20_000, 1_000, 1, false, 20_050),
        ], marks);
    }

    // Debilitating Mark again after 9.5 s (its cooldown is 9,447 ms) renews the first one's 10 s: the second start says so,
    // the first has no end, the second ends 9 s after the last node.
    [Fact]
    public void A_Recast_Renews_Its_Window()
    {
        var marks = Marks([Skill(1, DebilitatingMark), Skill(2, DebilitatingMark, 1, 9_500), Skill(3, EarthsRetribution, 2, 1_000)]);

        Assert.Equal(
        [
            new AuraMark(true, AuraSide.Target, "DM", DebilitatingMark, 1, 1, 2, 0, 0, 10_000, 0, 1, false, null),
            new AuraMark(true, AuraSide.Target, "DM", DebilitatingMark, 2, 2, 3, 9_500, 9_500, 10_000, 9_500, 1, true, null),
            new AuraMark(false, AuraSide.Target, "DM", DebilitatingMark, 2, 3, null, 10_500, 19_500, 10_000, 9_500, 1, false, 9_000),
        ], marks);
    }

    // Another player's buff from an Add node (its own start: no start mark) ends after its 2 s with its giver's icon; added
    // again while on, only the second ends (2 s after it); closed by a Remove node, none (the Remove node is its end).
    [Fact]
    public void An_Added_Buff_Ends_Once_And_Not_Where_A_Remove_Closes_It()
    {
        var fury = new BuffStep("Fury", AuraSide.Owner, 2_000, 0, new AuraEffect(), []);
        Assert.Equal([new AuraMark(false, AuraSide.Owner, "buff:Fury", Fury, 2, 3, 4, 2_000, 2_000, 2_000, 0, 1, false, null)],
            Marks([Skill(1, EarthsRetribution), Buff(2, RotationNodeKind.Add, 1), Skill(3, EarthsRetribution, 2, 1_000), Skill(4, EarthsRetribution, 3, 1_000),
                Skill(5, EarthsRetribution, 4, 1_000)], new() { [2] = fury }));

        Assert.Equal([new AuraMark(false, AuraSide.Owner, "buff:Fury", Fury, 4, 5, 6, 3_000, 3_000, 2_000, 1_000, 1, false, null)],
            Marks([Skill(1, EarthsRetribution), Buff(2, RotationNodeKind.Add, 1), Skill(3, EarthsRetribution, 2, 1_000), Buff(4, RotationNodeKind.Add, 3),
                Skill(5, EarthsRetribution, 4, 1_000), Skill(6, EarthsRetribution, 5, 1_000), Skill(7, EarthsRetribution, 6, 1_000)], new() { [2] = fury, [4] = fury }));

        Assert.Empty(Marks([Skill(1, EarthsRetribution), Buff(2, RotationNodeKind.Add, 1), Skill(3, EarthsRetribution, 2, 1_000), Buff(4, RotationNodeKind.Remove, 3),
            Skill(5, EarthsRetribution, 4, 1_000)], new() { [2] = fury with { DurationMs = 5_000 }, [4] = new BuffStep("Fury", AuraSide.Owner, 0, 0, new AuraEffect(), []) }));
    }

    // A mark before a branch is one mark; Chain of Torment's end, after it, stands on each branch where it runs out there.
    [Fact]
    public void A_Mark_Before_A_Branch_Is_One_And_After_It_One_Per_Branch()
    {
        var marks = Marks([Skill(1, ChainOfTorment), Skill(2, EarthsRetribution, 1, 5_000), Skill(3, EarthsRetribution, 2, 10_000), Skill(4, EarthsRetribution, 2, 5_000),
            Skill(5, EarthsRetribution, 4, 5_000)]);

        Assert.Equal(
        [
            new AuraMark(true, AuraSide.Target, "CoT", ChainOfTorment, 1, 1, 2, 0, 0, 13_000, 0, 1, false, null),
            new AuraMark(false, AuraSide.Target, "CoT", ChainOfTorment, 1, 2, 3, 13_000, 13_000, 13_000, 0, 1, false, null),
            new AuraMark(false, AuraSide.Target, "CoT", ChainOfTorment, 1, 4, 5, 13_000, 13_000, 13_000, 0, 1, false, null),
        ], marks.OrderBy(static mark => mark.T).ThenBy(static mark => mark.ParentId));
    }

    // Inside a back loop's stretch a mark stands where it falls in the first turn: the Add's 3 s run out 500 ms after the
    // stretch's first node comes round again (2.5 s in the pass), so on its edge 500 ms after that node, with its time in the
    // pass and the turn.
    [Fact]
    public void A_Mark_Inside_A_Back_Loop_Stands_In_The_First_Turn()
    {
        List<RotationNode> nodes = [Skill(1, EarthsRetribution), Buff(2, RotationNodeKind.Add, 1), Skill(3, EarthsRetribution, 2, 1_000), Skill(4, EarthsRetribution, 3, 1_000)];
        (nodes[3].LoopToId, nodes[3].LoopCount, nodes[3].LoopDelayMs) = (3, 1, 500);

        Assert.Equal([new AuraMark(false, AuraSide.Owner, "buff:Fury", Fury, 2, 3, 4, 1_500, 3_000, 3_000, 0, 2, false, null)],
            Marks(nodes, new() { [2] = new BuffStep("Fury", AuraSide.Owner, 3_000, 0, new AuraEffect(), []) }));
    }

    // A window that runs out in every turn of a back loop on one edge has one mark there, its first turn's (the plane draws
    // the stretch once): the Add's 1.5 s, given again each of three turns back, end 500 ms after its next node every time.
    [Fact]
    public void A_Window_That_Ends_In_Every_Turn_Has_One_Mark_On_Its_Edge()
    {
        List<RotationNode> nodes = [Skill(1, EarthsRetribution), Buff(2, RotationNodeKind.Add, 1), Skill(3, EarthsRetribution, 2, 1_000), Skill(4, EarthsRetribution, 3, 1_000)];
        (nodes[3].LoopToId, nodes[3].LoopCount, nodes[3].LoopDelayMs) = (2, 3, 500);

        Assert.Equal([new AuraMark(false, AuraSide.Owner, "buff:Fury", Fury, 2, 3, 4, 1_500, 1_500, 1_500, 0, 1, false, null)],
            Marks(nodes, new() { [2] = new BuffStep("Fury", AuraSide.Owner, 1_500, 0, new AuraEffect(), []) }));
    }

    // An end after a looped node's last turn, on the way to the next node, stands before that node, which comes after the
    // turns: the Add's 10 s run out 500 ms after the loop's node's sixth visit and 500 ms before the next node, so at 10 s,
    // in no turn of the loop.
    [Fact]
    public void An_End_After_A_Back_Loop_Stands_Before_The_Next_Node()
    {
        List<RotationNode> nodes = [Skill(1, EarthsRetribution), Buff(2, RotationNodeKind.Add, 1), Skill(3, EarthsRetribution, 2, 1_000), Skill(4, EarthsRetribution, 3, 1_000),
            Skill(5, EarthsRetribution, 4, 1_000)];
        (nodes[3].LoopToId, nodes[3].LoopCount, nodes[3].LoopDelayMs) = (3, 5, 500);

        Assert.Equal([new AuraMark(false, AuraSide.Owner, "buff:Fury", Fury, 2, 4, 5, 10_000, 10_000, 10_000, 0, 1, false, null)],
            Marks(nodes, new() { [2] = new BuffStep("Fury", AuraSide.Owner, 10_000, 0, new AuraEffect(), []) }));
    }

    // Only the root's tree has marks: a fragment's Chain of Torment has none.
    [Fact]
    public void Fragments_Have_No_Marks()
    {
        Assert.Empty(Marks([Skill(1, EarthsRetribution), Skill(2, EarthsRetribution, 1, 1_000), Skill(3, ChainOfTorment), Skill(4, EarthsRetribution, 3, 1_000)]));
    }

    // "Left-out casts as a percentage": 1899 of 2200 visits left out read 86.3% (86,3% in German) instead of 1899/2200;
    // 2199 of them 99.9%, as one was cast, and one of them 0.1%, never 100.0% or 0.0%; all of them 100.0%. Less than half
    // a visit left out shows no badge.
    [Fact]
    public void Left_Out_Casts_Read_As_A_Share_Of_The_Visits()
    {
        var culture = CultureInfo.CurrentCulture;
        try
        {
            var step = new StepResult(2_200, 301, false, null);
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
            Assert.Equal(("1899/2200", "86.3%"), (RotationExplorerViewModel.SkipBadge(step, false), RotationExplorerViewModel.SkipBadge(step, true)));
            Assert.Equal(["99.9%", "0.1%", "100.0%"], new[] { 1, 2_199, 0 }.Select(cast => RotationExplorerViewModel.SkipBadge(new StepResult(2_200, cast, false, null), true)));
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            Assert.Equal(("1899/2200", "86,3%"), (RotationExplorerViewModel.SkipBadge(step, false), RotationExplorerViewModel.SkipBadge(step, true)));
            Assert.Null(RotationExplorerViewModel.SkipBadge(new StepResult(9, 8.6, false, null), true));
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    // A tree's marks as the plane lays it out (200 px/s) and the engine takes it (the view model's Specs, each Add and Remove
    // node's buff given here), on the dummy.
    private static List<AuraMark> Marks(List<RotationNode> nodes, Dictionary<int, BuffStep>? buffs = null, TargetModel? target = null) =>
        RotationMarks.Of([.. nodes.Select(node => new RotationNodeSpec(node.Id, node.ParentId, node.Kind, node.SkillId, node.DelayMs, 0, buffs?.GetValueOrDefault(node.Id),
                node.LoopToId is { } to ? new BackLoop(to, node.LoopCount, node.LoopDelayMs ?? 0) : null))],
            NoTheostone, target ?? Plain, RotationLayout.Place(nodes, 0.2).Nodes);

    private static RotationNode Skill(int id, int skillId, int? parentId = null, int delayMs = 0) =>
        new() { Id = id, Kind = RotationNodeKind.Skill, SkillId = skillId, ParentId = parentId, DelayMs = delayMs, X = 100 * id, Y = 300 };

    private static RotationNode Buff(int id, RotationNodeKind kind, int parentId) =>
        new() { Id = id, Kind = kind, SkillId = Fury, BuffKey = "Fury", ParentId = parentId };
}
