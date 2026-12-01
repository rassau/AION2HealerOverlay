using Cloris.Aion2Flow.Services.Rotation;

namespace Cloris.Aion2Flow.Tests.Services;

public sealed class RotationSimulatorTests
{
    private const int EarthsRetribution = 17010000, ThunderAndLightning = 17020000, Discharge = 17030000, JudgmentThunder = 17040000,
        DivinePunishment = 17050000, Bolt = 17060000, ChainOfTorment = 17070000, DebilitatingMark = 17080000, DivineAura = 17150000,
        Condemnation = 17350000, Scattershot = 17370000, EarthPunishment = 17400000, LightOfProtection = 17410000,
        PrayerOfAmplification = 17430000, NobleAura = 17440000;

    private static readonly FlagRates NoLuck = new(0, 0, 0, 0, [1, 0, 0, 0], 0);
    // The training dummy with every rate 0, so the numbers are exact; Furious Feruk with the frozen share and cut.
    private static readonly TargetModel Plain = new() { Rates = { ["own"] = NoLuck } };
    private static readonly TargetModel Feruk = Plain with { Key = "feruk", Share = 1.007, Cut = 336, TickFactor = 0.973 };
    private static readonly PlayerStats NoTheostone = PlayerStats.Example with { TheostoneRate = 0 };

    // A cast counts in full on its path (Earth Punishment's 20 ticks and its Empyrean Lord's Grace under Earth's Blessing),
    // what landed by the node is its direct hit, and the node's cast and the palette's expected cast split it alike; on
    // Feruk the frozen vectors, and Divine Aura's 13 strikes.
    [Fact]
    public void A_Cast_Counts_In_Full_And_As_Landed_By_Its_Node()
    {
        var simulator = new RotationSimulator(NoTheostone, Plain);
        var result = Run(simulator, Chain(0, Skill(EarthPunishment)), 2);
        Assert.Equal(37_750.0, result.PathDamage, 0.1);
        Assert.Equal(11_827.4, result.LandedByNode, 0.1);
        Assert.Equal(0, result.NodeAtMs);
        Assert.Equal((11_827.4, 20, 1_182.7, 2_267.8, 37_750.0, 1d), Rounded(result.Cast));
        Assert.Equal(Rounded(result.Cast), Rounded(simulator.ExpectedCast(EarthPunishment)));

        var feruk = Run(new RotationSimulator(NoTheostone, Feruk), Chain(0, Skill(EarthPunishment)), 2).Cast;
        Assert.Equal(11_572, feruk.Direct, 0);
        Assert.Equal(23_177, feruk.Ticks * feruk.Tick, 0);
        Assert.Equal(1_945, feruk.Procs, 0);
        Assert.Equal(52_226, Run(new RotationSimulator(NoTheostone, Feruk), Chain(0, Skill(DivineAura)), 2).PathDamage, 0);
    }

    // A skill on cooldown is left out and takes no time, its outgoing delay isn't spent: Earth Punishment alone comes back
    // every 28,341 ms; between Earth's Retribution and Thunder and Lightning it costs nothing while it waits.
    [Fact]
    public void A_Node_On_Cooldown_Takes_No_Time()
    {
        var simulator = new RotationSimulator(NoTheostone, Plain);
        Assert.Equal([0d, 28_341, 56_682], CastTimes(simulator, Chain(1_000, Skill(EarthPunishment)), 1));

        var path = Chain(900, Skill(EarthsRetribution), Skill(ThunderAndLightning, 400), Skill(EarthPunishment, 600));
        Assert.Equal([1_000d, 29_900, 58_800], CastTimes(simulator, path, 1, EarthPunishment));
        Assert.Equal([0d, 1_900, 2_900, 3_900, 4_900], CastTimes(simulator, path, 1, EarthsRetribution).Take(5));
        Assert.Equal(1, Run(simulator, path, 1).Worlds);
    }

    // A pass of no length jumps to the first cooldown that ends; only a skill that is ready again at once ends the loop.
    // Chain of Torment and four Condemnations without Earth Punishment run to the end of the 2 minutes.
    [Fact]
    public void A_Pass_Of_No_Length_Jumps_Unless_It_Would_Never_End()
    {
        var simulator = new RotationSimulator(NoTheostone, Plain);
        Assert.Equal([0d, 28_341, 56_682], CastTimes(simulator, Chain(0, Skill(EarthPunishment)), 1));
        Assert.Equal(RotationFlags.None, Run(simulator, Chain(0, Skill(EarthPunishment)), 1).Flags);

        var aura = Chain(0, Skill(PrayerOfAmplification), Skill(DivineAura, 0));
        Assert.Equal([0d, 28_341, 56_682, 85_023, 113_364], CastTimes(simulator, aura, 2, DivineAura));
        Assert.Equal(RotationFlags.None, Run(simulator, aura, 2).Flags);

        Assert.Equal(RotationFlags.LoopTakesNoTime, Run(simulator, Chain(0, Skill(EarthsRetribution)), 0.5).Flags);

        var crits = new RotationSimulator(NoTheostone, WithCrit(0.213));
        var condemnations = Chain(640, Skill(ChainOfTorment), Skill(Condemnation, 550), Skill(Condemnation, 447), Skill(Condemnation, 447),
            Skill(Condemnation, 447));
        Assert.True(CastTimes(crits, condemnations, 2).Last() > 119_000);
        var result = Run(crits, condemnations, 2);
        Assert.Equal(RotationFlags.None, result.Flags);
        Assert.Equal((128, 7_034.3), (result.Worlds, Math.Round(result.LoopDps, 1)));       // CoT's own hit without its CoT
    }

    // The closing delay sets the loop: Earth's Retribution every 500 ms for 10 s is 20 casts, every second one with its
    // Empyrean Lord's Grace.
    [Fact]
    public void The_Closing_Delay_Sets_The_Loop()
    {
        var simulator = new RotationSimulator(NoTheostone, Plain);
        var path = Chain(500, Skill(EarthsRetribution));
        var casts = Values(simulator, Walk(simulator, path, 1 / 6d * 60_000), 1 / 6d * 60_000);
        Assert.Equal(20, casts.Length);
        Assert.Equal(10, casts.Count(cast => cast.Procs > 0));
        Assert.Equal(6_723.5, Run(simulator, path, 1 / 6d).LoopDps, 0.1);
    }

    // A buff ends after its duration: +15 % for 2 s covers the hits at 0 and 1 s, not the one at 2 s.
    [Fact]
    public void A_Buff_Ends_After_Its_Duration()
    {
        var simulator = new RotationSimulator(NoTheostone, Plain);
        var buff = new BuffStep("X", AuraSide.Owner, 2_000, 0, new AuraEffect { Bracket = 0.15 }, []);
        var path = Chain(0, Add(buff), Skill(EarthsRetribution), Skill(EarthsRetribution, 1_000), Skill(EarthsRetribution, 1_000),
            Skill(EarthsRetribution, 1_000));
        Assert.Equal([2_608.1, 2_608.1, 2_295.1], Once(simulator, path).Take(3).Select(cast => Math.Round(cast.Direct, 1)));
    }

    // Ties at one millisecond follow the tree's order (D3): Fury added after Earth Punishment changes neither its hit nor its
    // ticks; added before, both.
    [Fact]
    public void Equal_Times_Follow_The_Tree_Order()
    {
        var simulator = new RotationSimulator(NoTheostone, Plain);
        var fury = Add(new BuffStep("Fury", AuraSide.Owner, 20_000, 1_000, RotationBuffs.Resolve("Fury", 20), []));
        var after = Once(simulator, Chain(0, Skill(EarthPunishment), fury))[0];
        Assert.Equal((11_827.4, 1_182.7), (Math.Round(after.Direct, 1), Math.Round(after.Tick, 1)));
        var before = Once(simulator, Chain(0, fury, Skill(EarthPunishment)))[0];
        Assert.Equal((13_440.2, 1_344.0), (Math.Round(before.Direct, 1), Math.Round(before.Tick, 1)));
    }

    // Earth Punishment's ticks are fixed at its cast without the Earth's Blessing it opens; the next hit has its +10 points.
    [Fact]
    public void Earths_Blessing_Is_Not_In_Its_Own_Ticks()
    {
        var casts = Once(new RotationSimulator(NoTheostone, Plain), Chain(0, Skill(EarthPunishment), Skill(EarthsRetribution, 900)));
        Assert.Equal(2_449.8, casts[1].Direct, 0.1);
        Assert.Equal(1_182.7, casts[0].Tick, 0.1);
    }

    // A Remove node offers what any run through it has open there: the buff added below it comes round in the next pass.
    [Fact]
    public void A_Remove_Node_Offers_What_Any_Loop_Below_It_Has_Open()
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
        var simulator = new RotationSimulator(NoTheostone, Plain);
        Dictionary<int, HashSet<string>> seen = [];
        foreach (var node in tree)
            Run(simulator, PathTo(tree, node.Id), 2, seen);
        Assert.Equal(["buff:X"], seen[1]);
    }

    // A recast replaces the running DoT: Debilitating Mark every 9.5 s for 30 s keeps 9 + 9 + 9 + 1 ticks.
    [Fact]
    public void A_Recast_DoT_Replaces_The_Running_One()
    {
        var simulator = new RotationSimulator(NoTheostone, Plain);
        var walked = Walk(simulator, Chain(9_500, Skill(DebilitatingMark)), 30_000);
        Assert.Equal(28, Values(simulator, walked, 30_000).Sum(cast => cast.Ticks));
    }

    // Chain skills need their parent: the filler with Discharge always, never and as measured (57 %, 64 worlds, and the
    // 110 worlds it takes to know its DPS to 0.2 %); a cast that isn't woven clears the offer; Judgment Thunder is woven;
    // Divine Punishment keeps its offer through casts but only in its window.
    [Fact]
    public void Chain_Skills_Need_Their_Parent()
    {
        var filler = Chain(820, Skill(EarthsRetribution), Skill(ThunderAndLightning, 400), Skill(Discharge, 540));
        var always = new RotationSimulator(WithDischarge(1), Plain);
        var casts = Walk(always, filler, 60_000).Casts;
        Assert.Equal((103, 1_760d), (casts.Count, casts[3].At - casts[0].At));
        var result = Run(always, filler, 1);
        Assert.Equal((1, 9_393.1), (result.Worlds, Math.Round(result.LoopDps, 1)));
        var never = new RotationSimulator(WithDischarge(0), Plain);
        casts = Walk(never, filler, 60_000).Casts;
        Assert.Equal((128, 940d), (casts.Count, casts[2].At - casts[0].At));
        result = Run(never, filler, 1);
        Assert.Equal((1, 6_571.3), (result.Worlds, Math.Round(result.LoopDps, 1)));
        var measured = Run(new RotationSimulator(NoTheostone, Plain), filler, 1, worlds: 64);
        Assert.Equal(8_729.2, measured.LoopDps, 0.1);
        Assert.Equal(17.78, measured.Steps[2].Visits - measured.Steps[2].Cast, 0.01);
        Assert.True(measured.Steps[2].Luck);
        Assert.Equal(SkipReason.NotOffered, measured.Steps[2].Reason);
        var adaptive = Run(new RotationSimulator(NoTheostone, Plain), filler, 1);
        Assert.Equal((110, 8_699.2), (adaptive.Worlds, Math.Round(adaptive.LoopDps, 1)));

        var simulator = new RotationSimulator(NoTheostone, Plain);
        var cleared = Walk(simulator, Chain(500, Skill(EarthsRetribution), Skill(EarthPunishment, 400), Skill(ThunderAndLightning, 900)), 30_000);
        Assert.DoesNotContain(cleared.Casts, cast => cast.SkillId == ThunderAndLightning && cast.Pass == 0);
        Assert.Contains(cleared.Casts, cast => cast.SkillId == ThunderAndLightning && cast.Pass == 1);
        var woven = Walk(simulator, Chain(500, Skill(EarthsRetribution), Skill(JudgmentThunder, 170), Skill(ThunderAndLightning, 400)), 30_000);
        Assert.True(woven.Casts.Count(cast => cast.SkillId == ThunderAndLightning) >= 10);
        Assert.True(Run(simulator, Chain(800, Skill(JudgmentThunder), Skill(EarthsRetribution, 170), Skill(DivinePunishment, 600)), 0.5).Steps[2].Cast > 0);
        var early = Run(simulator, Chain(1_200, Skill(JudgmentThunder), Skill(DivinePunishment, 300)), 0.5);
        Assert.Equal((0d, (SkipReason?)SkipReason.OutsideWindow), (early.Steps[1].Cast, early.Steps[1].Reason));
    }

    // Condemnation's Critical resets it: at crit 0.5 a second cast in 198 of 400 worlds' single passes, a third in 99; on
    // your Earth Punishment all three every time; without Chain of Torment never.
    [Fact]
    public void Condemnation_Resets_On_A_Critical()
    {
        var chain = Chain(20_000, Skill(ChainOfTorment), Skill(Condemnation, 550), Skill(Condemnation, 447), Skill(Condemnation, 447));
        var counts = CondemnationsPerWorld(new RotationSimulator(NoTheostone, WithCrit(0.5)), chain);
        Assert.Equal((198, 99), (counts.Count(n => n >= 2), counts.Count(n => n >= 3)));

        var punished = Chain(20_000, Skill(EarthPunishment), Skill(ChainOfTorment, 900), Skill(Condemnation, 550), Skill(Condemnation, 447),
            Skill(Condemnation, 447));
        Assert.All(CondemnationsPerWorld(new RotationSimulator(NoTheostone, WithCrit(0.5)), punished), n => Assert.Equal(3, n));

        var alone = Run(new RotationSimulator(NoTheostone, WithCrit(0.5)), Chain(500, Skill(Condemnation)), 0.5);
        Assert.True(alone.Flags.HasFlag(RotationFlags.NeverCast));
        Assert.Equal(SkipReason.NeedsTargetAura, alone.Steps[0].Reason);
    }

    // The worlds are unbiased: the single pass's mean Condemnations over 400 worlds lie within 2.5 standard errors of
    // 1 + p + p², with p the crit chance that also prices them (Condemnation's own 0.069 beside your 0.5).
    [Fact]
    public void The_Worlds_Are_Unbiased()
    {
        var chain = Chain(20_000, Skill(ChainOfTorment), Skill(Condemnation, 550), Skill(Condemnation, 447), Skill(Condemnation, 447));
        foreach (var (target, p, mean) in new[]
        {
            (WithCrit(0.5), 0.5, 1.7425),
            (WithCrit(0.213), 0.213, 1.2450),
            (WithCrit(0.5) with { Rates = new() { ["own"] = NoLuck with { Crit = 0.5 }, ["condemnation"] = NoLuck with { Crit = 0.069 } } }, 0.069, 1.0650),
        })
        {
            var counts = CondemnationsPerWorld(new RotationSimulator(NoTheostone, target), chain);
            var average = counts.Average();
            var se = Math.Sqrt(counts.Sum(n => (n - average) * (n - average)) / (counts.Length - 1) / counts.Length);
            Assert.Equal(mean, average, 4);
            Assert.True(Math.Abs(average - (1 + p + p * p)) <= 2.5 * se);
        }
    }

    // Each Discharge takes 7 s off Bolt's cooldown (Earth's Retribution's specialization 4): with every Discharge offered
    // Bolt comes every 9,800 ms.
    [Fact]
    public void Discharge_Shortens_Bolts_Cooldown()
    {
        var path = Chain(820, Skill(Bolt), Skill(EarthsRetribution, 1_000), Skill(ThunderAndLightning, 400), Skill(Discharge, 540));
        Assert.Equal(Enumerable.Range(0, 13).Select(i => i * 9_800d), CastTimes(new RotationSimulator(WithDischarge(1), Plain), path, 2, Bolt));
    }

    // Lightning Strike Scattershot needs a stagger: Earth Punishment fills a 20-point gauge; the dummy never staggers and
    // gets no mark; a boss whose gauge isn't known never staggers and is marked.
    [Fact]
    public void Scattershot_Needs_A_Stagger()
    {
        var path = Chain(1_000, Skill(EarthPunishment), Skill(Scattershot, 900));
        var gauge = Run(new RotationSimulator(NoTheostone, Plain with { TakesStagger = true, StaggerCap = 20 }), path, 1 / 6d);
        Assert.True(gauge.Steps[1].Cast > 0);

        var dummy = Run(new RotationSimulator(NoTheostone, Plain), path, 1 / 6d);
        Assert.Equal((0d, RotationFlags.NeverCast, (SkipReason?)SkipReason.NeedsStagger), (dummy.Steps[1].Cast, dummy.Flags, dummy.Steps[1].Reason));

        var unknown = Run(new RotationSimulator(NoTheostone, Feruk with { TakesStagger = true }), path, 1 / 6d);
        Assert.Equal(0, unknown.Steps[1].Cast);
        Assert.True(unknown.Flags.HasFlag(RotationFlags.StaggerNotModelled));
    }

    // Of a stacking group only the highest rank counts (an Undefeated Mantra of rank 20.5 over Light of Protection L15), and
    // Earth's Promise is off while Chain of Torment is on.
    [Fact]
    public void Stacking_Rules()
    {
        var simulator = new RotationSimulator(NoTheostone, Plain);
        var mantra = new BuffStep("UndefeatedMantra", AuraSide.Owner, double.PositiveInfinity, 0,
            new AuraEffect { Bracket = 0.20, Group = "PveAura", Rank = 20.5 }, []);
        var mantraHit = Once(simulator, Chain(1_000, Skill(LightOfProtection), Add(mantra), Skill(EarthsRetribution, 1_450)))[1].Direct;
        Assert.Equal(2_712.4, mantraHit, 0.1);

        var promise = new BuffStep("EarthsPromise", AuraSide.Target, 5_000, 10_000, RotationBuffs.Resolve("EarthsPromise", 20), []);
        var promiseHit = Once(simulator, Chain(1_000, Skill(ChainOfTorment), Add(promise), Skill(EarthsRetribution, 550)))[1].Direct;
        Assert.Equal(2_608.1, promiseHit, 0.1);
    }

    // An aura that outlasts its cooldown isn't cast again while it's on: Noble Aura's 300-s summon is still out when its
    // 56.7-s cooldown ends, and Light of Protection stays on.
    [Fact]
    public void Auras_That_Outlast_Their_Cooldown_Are_Not_Cast_Again()
    {
        var simulator = new RotationSimulator(NoTheostone, Plain);
        var noble = Run(simulator, Chain(640, Skill(NobleAura), Skill(EarthsRetribution, 700)), 2).Steps[0];
        Assert.Equal((1d, (SkipReason?)SkipReason.AlreadyOn), (noble.Cast, noble.Reason));
        var light = Run(simulator, Chain(640, Skill(LightOfProtection), Skill(EarthsRetribution, 1_450)), 2).Steps[0];
        Assert.Equal((1d, (SkipReason?)SkipReason.AlreadyOn), (light.Cast, light.Reason));
    }

    // Others' buffs wait for their giver's cooldown (Q3's default): Executing Blade (45 s) in a 12-s loop comes in the passes
    // at 0, 48 and 96 s; Power of the Storm under your Earth's Blessing isn't received but its 120-s cooldown starts.
    [Fact]
    public void Others_Buffs_Wait_For_Their_Givers_Cooldown()
    {
        var simulator = new RotationSimulator(NoTheostone, Plain);
        var blade = new BuffStep("ExecutingBlade", AuraSide.Target, 5_000, 45_000, RotationBuffs.Resolve("ExecutingBlade", 20), []);
        var path = Chain(12_000, Skill(EarthsRetribution), Add(blade));
        var walked = Walk(simulator, path, 120_000);
        Assert.Equal(3, walked.Done[1]);
        Assert.Equal([true, false, false, false, true, false, false, false, true, false],
            Enumerable.Range(0, 10).Select(pass => walked.Auras.On("debuff:ExecutingBlade", pass * 12_000 + 1_000, int.MaxValue) is not null));
        Assert.Equal(SkipReason.GiverCooldown, Run(simulator, path, 2).Steps[1].Reason);

        var storm = new BuffStep("PowerOfTheStorm", AuraSide.Owner, 10_000, RotationData.Buffs["PowerOfTheStorm"].CooldownS[0] * 1_000,
            RotationBuffs.Resolve("PowerOfTheStorm", 1), RotationData.Buffs["PowerOfTheStorm"].NotReceivedWhile);
        var blessed = Chain(640, Skill(EarthPunishment), Skill(EarthsRetribution, 900), Add(storm));
        var once = Walk(simulator, blessed, double.PositiveInfinity);
        Assert.Equal((0, 1, 120_900d), (once.Done[2], once.Reasons[2, (int)SkipReason.NotReceived], once.GiverReady["buff:PowerOfTheStorm"]));
        var looped = Run(simulator, blessed, 2).Steps[2];
        Assert.Equal((0d, (SkipReason?)SkipReason.GiverCooldown), (looped.Cast, looped.Reason));
    }

    // Judgment Thunder sooner than its measured 1,395-ms repeat is cast and warned about, not left out (D6).
    [Fact]
    public void Judgment_Thunder_Faster_Than_Measured_Warns()
    {
        var simulator = new RotationSimulator(NoTheostone, Plain);
        var result = Run(simulator, Chain(1_500, Skill(JudgmentThunder), Skill(JudgmentThunder, 1_000)), 0.5);
        Assert.Equal((true, true), (result.Steps[0].Cast > 0, result.Steps[1].Cast > 0));
        Assert.Equal(NodeWarnings.FasterThanMeasured, result.Warnings);
        Assert.Equal(NodeWarnings.None, Run(simulator, Chain(1_500, Skill(JudgmentThunder)), 0.5).Warnings);
    }

    // A chain child cast more than 1,600 ms after its parent, or after more than one woven cast, is priced as offered and
    // warned about.
    [Fact]
    public void A_Chain_Child_Long_After_Its_Parent_Warns()
    {
        var result = Run(new RotationSimulator(NoTheostone, Plain),
            Chain(650, Skill(EarthsRetribution), Skill(JudgmentThunder, 170), Skill(DivinePunishment, 600), Skill(ThunderAndLightning, 900)), 0.5);
        Assert.True(result.Steps[3].Cast > 0);
        Assert.Equal(NodeWarnings.ChainUnusual, result.Warnings);
    }

    // The opener on Feruk (frozen share and cut, the 12-14 Nov rates, Condemnation's own 6/87, the Theostone on) and on the
    // dummy over 16 worlds, as engine_worlds.py computed it with the same SplitMix64 draws, then moved by the 30 Nov table
    // fit (each step checked against its port, research/rotation/dmg30): CoT's and DM's own hits without the windows they
    // lay, the Critical's constant times K, Divine Aura's Critical under Prayer, the chain skills' rows.
    [Fact]
    public void The_Opener_On_Feruk_Matches_The_Reference()
    {
        var rates = new FlagRates(0.213, 0.058, 0.097, 0.277, [0.399, 0.227, 0.144, 0.230], 0.161);
        var feruk = Feruk with { Rates = new() { ["own"] = rates, ["condemnation"] = rates with { Crit = 6 / 87d } } };
        var opener = Chain(640, Skill(LightOfProtection), Skill(NobleAura, 1_450), Skill(DivineAura, 700), Skill(PrayerOfAmplification, 150),
            Skill(EarthPunishment, 150), Skill(DebilitatingMark, 900), Skill(ChainOfTorment, 500), Skill(Condemnation, 550),
            Skill(Condemnation, 447), Skill(Condemnation, 447), Skill(Condemnation, 447), Skill(Condemnation, 447), Skill(Condemnation, 447),
            Skill(Condemnation, 447), Skill(Condemnation, 447), Skill(Condemnation, 447), Skill(Condemnation, 447), Skill(JudgmentThunder, 447),
            Skill(EarthsRetribution, 170), Skill(DivinePunishment, 600), Skill(ThunderAndLightning, 400), Skill(Discharge, 540),
            Skill(EarthsRetribution, 820), Skill(ThunderAndLightning, 400));
        var simulator = new RotationSimulator(PlayerStats.Example, feruk);
        var two = Run(simulator, opener, 2, worlds: 16);
        Assert.Equal((850_920.8, 809_611.6, 11_338.8), (Math.Round(two.PathDamage, 1), Math.Round(two.LandedByNode, 1), Math.Round(two.NodeAtMs, 1)));
        Assert.Equal((50_274.6, 2.18), (Math.Round(two.LoopDps, 1), Math.Round(100 * two.LoopBand, 2)));
        Assert.Equal(RotationFlags.None, two.Flags);
        var ten = Run(simulator, opener, 10, worlds: 16);
        Assert.Equal((49_185.3, 1.09), (Math.Round(ten.LoopDps, 1), Math.Round(100 * ten.LoopBand, 2)));

        var dummy = Run(new RotationSimulator(PlayerStats.Example, TargetModel.Dummy), opener, 2, worlds: 16);
        Assert.Equal((59_556.6, 979_928.7), (Math.Round(dummy.LoopDps, 1), Math.Round(dummy.PathDamage, 1)));
    }

    // A back loop goes back before the node goes on, and the node's numbers count every turn: Earth's Retribution (no
    // cooldown) with a self loop of 2, 1,000 ms back, casts three times a pass, each with its Empyrean Lord's Grace: three
    // casts' damage on its path, its first cast's time, value and what had landed by it as its own. With 1,000 ms back to the
    // root it casts every second as without the loop: the same loop DPS, each cast a visit, in a third of the passes.
    [Fact]
    public void A_Self_Loop_Casts_The_Node_Again_Before_It_Goes_On()
    {
        var simulator = new RotationSimulator(NoTheostone, Plain);
        var single = Run(simulator, Chain(1_000, Skill(EarthsRetribution)), 1);
        var path = Chain(1_000, Skill(EarthsRetribution) with { Loop = new BackLoop(0, 2, 1_000) });
        Assert.Equal([0d, 1_000, 2_000], Walk(simulator, path, double.PositiveInfinity).Casts.Select(cast => cast.At));
        var looped = Run(simulator, path, 1);
        Assert.Equal(3 * single.PathDamage, looped.PathDamage, 1e-6);
        Assert.Equal((0d, single.LandedByNode, single.Cast), (looped.NodeAtMs, looped.LandedByNode, looped.Cast));
        Assert.Equal(single.LoopDps, looped.LoopDps, 1e-9);
        Assert.Equal((60d, 60d, 60d, 20d), (single.Passes, looped.Steps[0].Visits, looped.Steps[0].Cast, looped.Passes));
    }

    // A loop from Discharge back to Earth's Retribution of 1 casts the three twice a pass: with every Discharge offered and
    // 820 ms back (the filler's closing delay), at the filler's very times, so its loop DPS is the filler's and each step
    // comes up as often, in half the passes.
    [Fact]
    public void A_Back_Loop_Walks_Its_Stretch_Again()
    {
        var always = new RotationSimulator(WithDischarge(1), Plain);
        var filler = Run(always, Chain(820, Skill(EarthsRetribution), Skill(ThunderAndLightning, 400), Skill(Discharge, 540)), 1);
        var path = Chain(820, Skill(EarthsRetribution), Skill(ThunderAndLightning, 400), Skill(Discharge, 540) with { Loop = new BackLoop(0, 1, 820) });
        var once = Walk(always, path, double.PositiveInfinity).Casts;
        Assert.Equal([EarthsRetribution, ThunderAndLightning, Discharge, EarthsRetribution, ThunderAndLightning, Discharge], once.Select(cast => cast.SkillId));
        Assert.Equal([0d, 400, 940, 1_760, 2_160, 2_700], once.Select(cast => cast.At));
        var looped = Run(always, path, 1);
        Assert.Equal(filler.LoopDps, looped.LoopDps, 1e-9);
        Assert.Equal([35d, 34, 34], looped.Steps.Select(step => step.Visits));
        Assert.Equal((35d, 18d), (filler.Passes, looped.Passes));
    }

    // Loops inside loops: each loop counts its turns from 0 and starts again at 0 once done. A B C D, D back to A once and
    // C back to B once inside it, every way back 500 ms: A B C B C D, then all of it again. C back to A and D back to B, which
    // cross: A B C A B C D, then B C, where C's loop runs again, and D.
    [Fact]
    public void Loops_Inside_Loops_Run_In_Full_Each_Time()
    {
        var simulator = new RotationSimulator(NoTheostone, Plain);
        var nested = Walk(simulator, Chain(1_000, Skill(EarthsRetribution), Skill(EarthsRetribution, 1_000),
            Skill(EarthsRetribution, 1_000) with { Loop = new BackLoop(1, 1, 500) }, Skill(EarthsRetribution, 1_000) with { Loop = new BackLoop(0, 1, 500) }),
            double.PositiveInfinity).Casts;
        Assert.Equal([0, 1, 2, 1, 2, 3, 0, 1, 2, 1, 2, 3], nested.Select(cast => cast.Step));
        Assert.Equal([0d, 1_000, 2_000, 2_500, 3_500, 4_500, 5_000, 6_000, 7_000, 7_500, 8_500, 9_500], nested.Select(cast => cast.At));

        var crossing = Walk(simulator, Chain(1_000, Skill(EarthsRetribution), Skill(EarthsRetribution, 1_000),
            Skill(EarthsRetribution, 1_000) with { Loop = new BackLoop(0, 1, 500) }, Skill(EarthsRetribution, 1_000) with { Loop = new BackLoop(1, 1, 500) }),
            double.PositiveInfinity).Casts;
        Assert.Equal([0, 1, 2, 0, 1, 2, 3, 1, 2, 0, 1, 2, 3], crossing.Select(cast => cast.Step));
    }

    // Three loops of 99 inside each other would be about a million casts a pass: the walk stops after 4,096 casts and says
    // so. An Add on the way isn't a cast: the pass has more steps than that.
    [Fact]
    public void Back_Loops_Are_Cut_After_4096_Casts()
    {
        var path = Chain(1_000, Skill(EarthsRetribution) with { Loop = new BackLoop(0, 99, 100) }, Add(new BuffStep("Fury", AuraSide.Owner, 20_000, 0, new AuraEffect(), [])),
            Skill(EarthsRetribution, 100) with { Loop = new BackLoop(0, 99, 100) }, Skill(EarthsRetribution, 100) with { Loop = new BackLoop(0, 99, 100) });
        var (steps, cut) = BackLoop.Expand(path);
        Assert.Equal((4_096, true), (steps.Count(step => path[step.Step].Kind == RotationNodeKind.Skill), cut));
        Assert.True(steps.Count > 4_096, $"{steps.Count} steps");
        var simulator = new RotationSimulator(NoTheostone, Plain);
        Assert.Equal(4_096, Walk(simulator, path, double.PositiveInfinity).Casts.Count);
        Assert.True(Run(simulator, path, 1).Flags.HasFlag(RotationFlags.LoopsCut));
        Assert.Equal(RotationFlags.None, Run(simulator, path[..1], 1).Flags);
    }

    // A pick the kit can't price marks every node whose path casts it: Earth's Retribution's 3 (+50 % multi-hit) beside its
    // 2 marks it and Thunder and Lightning after it; the example's picks mark nothing.
    [Fact]
    public void A_Pick_The_Kit_Cannot_Price_Marks_The_Path()
    {
        var path = Chain(650, Skill(EarthsRetribution), Skill(ThunderAndLightning, 402));
        var picked = new RotationSimulator(NoTheostone with { Picks = new() { [EarthsRetribution] = [2, 3] } }, Plain);
        Assert.Equal((true, true), (Run(picked, path[..1], 0.5).Flags.HasFlag(RotationFlags.NotModelled), Run(picked, path, 0.5).Flags.HasFlag(RotationFlags.NotModelled)));
        Assert.Equal(RotationFlags.None, Run(new RotationSimulator(NoTheostone, Plain), path, 0.5).Flags);
    }

    private static PathResult Run(RotationSimulator simulator, RotationNodeSpec[] path, double minutes, Dictionary<int, HashSet<string>>? seen = null,
        int worlds = 0) => simulator.Run(path, minutes, seen, worlds, TestContext.Current.CancellationToken);

    private static RotationNodeSpec Skill(int skillId, double delayMs = 0) => new(0, null, RotationNodeKind.Skill, skillId, delayMs, 0, null);

    private static RotationNodeSpec Add(BuffStep buff) => new(0, null, RotationNodeKind.Add, 0, 0, 0, buff);

    // A path of nodes, each the child of the one before, the last looping back to the first after closingMs.
    private static RotationNodeSpec[] Chain(double closingMs, params RotationNodeSpec[] nodes) =>
        [.. nodes.Select((node, i) => node with { Id = i, ParentId = i > 0 ? i - 1 : null, ClosingDelayMs = closingMs })];

    private static RotationNodeSpec[] PathTo(RotationNodeSpec[] tree, int id)
    {
        List<RotationNodeSpec> path = [];
        for (int? at = id; at is { } current; at = tree[current].ParentId)
            path.Insert(0, tree[current]);
        return [.. path];
    }

    // World 0's run of a path, and the values of a run's casts (none counted as landed).
    private static Walked Walk(RotationSimulator simulator, RotationNodeSpec[] path, double horizonMs) =>
        simulator.Walk(path, horizonMs, 0, null, cancel: TestContext.Current.CancellationToken);

    private static Booked[] Values(RotationSimulator simulator, Walked walked, double horizonMs) =>
        simulator.Value(walked, horizonMs, 0, TestContext.Current.CancellationToken).Casts;

    // World 0's loop: when the skill (any when 0) was cast.
    private static double[] CastTimes(RotationSimulator simulator, RotationNodeSpec[] path, double minutes, int skillId = 0) =>
        [.. Walk(simulator, path, minutes * 60_000).Casts.Where(cast => skillId == 0 || cast.SkillId == skillId).Select(cast => Math.Round(cast.At))];

    // World 0's single pass, each cast's value.
    private static CastValue[] Once(RotationSimulator simulator, RotationNodeSpec[] path) =>
        [.. Values(simulator, Walk(simulator, path, double.PositiveInfinity), double.PositiveInfinity).Select(cast => cast.Value(1))];

    private static int[] CondemnationsPerWorld(RotationSimulator simulator, RotationNodeSpec[] path) =>
        [.. Enumerable.Range(0, 400).Select(world => simulator.Walk(path, double.PositiveInfinity, world, null, cancel: TestContext.Current.CancellationToken).Casts.Count(cast => cast.SkillId == Condemnation))];

    private static (double Direct, int Ticks, double Tick, double Procs, double Mean, double Share) Rounded(CastValue cast) =>
        (Math.Round(cast.Direct, 1), cast.Ticks, Math.Round(cast.Tick, 1), Math.Round(cast.Procs, 1), Math.Round(cast.Mean, 1), cast.CastShare);

    private static TargetModel WithCrit(double crit) => Plain with { Rates = new() { ["own"] = NoLuck with { Crit = crit } } };

    private static PlayerStats WithDischarge(double chance) => NoTheostone with { OfferChances = new() { [Discharge] = chance } };
}
