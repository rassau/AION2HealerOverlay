using Cloris.Aion2Flow.Services.Rotation;

namespace Cloris.Aion2Flow.Tests.Services;

public sealed class RotationDamageTests
{
    private const int EarthsRetribution = 17010000, ThunderAndLightning = 17020000, Discharge = 17030000, JudgmentThunder = 17040000,
        DivinePunishment = 17050000, Bolt = 17060000, ChainOfTorment = 17070000, DebilitatingMark = 17080000, DivineAura = 17150000,
        Condemnation = 17350000, Scattershot = 17370000, EarthPunishment = 17400000, LightOfProtection = 17410000,
        PrayerOfAmplification = 17430000, NobleAura = 17440000, EmpyreanLordsGrace = 17730000, EarthsGrace = 17780000;

    private static readonly FlagRates NoLuck = new(0, 0, 0, 0, [1, 0, 0, 0], 0);
    // The training dummy with every rate 0, so the numbers are exact; Furious Feruk with the frozen share and cut.
    private static readonly TargetModel Plain = new() { Rates = { ["own"] = NoLuck } };
    private static readonly TargetModel Feruk = Plain with { Key = "feruk", Share = 1.007, Cut = 336, TickFactor = 0.973 };

    // The asset has every tooltip number the research used (the generator's self-check), finds a skill by any of its codes
    // (and so does the kit), and has the measured pairs; a field it leaves out keeps its default.
    [Fact]
    public void The_Asset_Has_The_Numbers_The_Research_Used()
    {
        static double At(int skillId, string key, int level) => RotationData.Skill(skillId)!.At(key, level);

        Assert.Same(RotationData.Skill(ChainOfTorment), RotationData.Skill(17070240));
        var kit = new ClericKit(PlayerStats.Example, Plain);
        Assert.Same(kit.Cast(ChainOfTorment), kit.Cast(17070240));
        Assert.Equal((478d, 0.483), (At(EarthsRetribution, "flat", 15), At(EarthsRetribution, "pct", 15)));
        Assert.Equal((1_044d, 1.086), (At(JudgmentThunder, "flat", 15), At(JudgmentThunder, "pct", 15)));
        Assert.Equal((1_019d, 1_277d, 1.419), (At(DebilitatingMark, "flat", 14), At(DebilitatingMark, "dotFlat", 14), At(DebilitatingMark, "dotPct", 14)));
        Assert.False(RotationData.Skill(DebilitatingMark)!.Has("pveBoostPct"));
        Assert.Equal((1_589d, 1_986d, 10d), (At(ChainOfTorment, "flat", 16), At(ChainOfTorment, "dotFlat", 16), At(ChainOfTorment, "dotForS", 16)));
        Assert.Equal((2_293d, 1.921, 3d), (At(Condemnation, "flat", 17), At(Condemnation, "pct", 17), At(Condemnation, "cooldownS", 17)));
        Assert.Equal((3_328d, 3_328d, 20d), (At(EarthPunishment, "flat", 20), At(EarthPunishment, "dotFlat", 20), At(EarthPunishment, "stagger", 20)));
        Assert.Equal((10_289d, 9.828, 35d), (At(Bolt, "flat", 12), At(Bolt, "pct", 12), At(Bolt, "stagger", 12)));
        Assert.Equal((4_280d, 4.311, 5d), (At(DivineAura, "flat", 15), At(DivineAura, "pct", 15), At(DivineAura, "forS", 15)));
        Assert.Equal((968d, 0.88, 300d), (At(NobleAura, "flat", 10), At(NobleAura, "pct", 10), At(NobleAura, "forS", 10)));
        Assert.Equal((534d, 0.42), (At(EmpyreanLordsGrace, "flat", 19), At(EmpyreanLordsGrace, "pct", 19)));
        Assert.Equal((1_183d, 1_305d, 1.13), (At(Scattershot, "flat", 15), At(Scattershot, "flat", 17), At(Scattershot, "pct", 17)));
        Assert.Equal((20d, 10d, 20d), (At(PrayerOfAmplification, "attackPct", 1), At(PrayerOfAmplification, "forS", 1), At(PrayerOfAmplification, "forS", 20)));
        Assert.Equal(17.5, At(LightOfProtection, "pveBoostPct", 15));
        Assert.Equal(18, At(EarthsGrace, "critDamagePct", 16));
        Assert.Equal((541.8, 2_005.2), (At(ThunderAndLightning, "flat", 15), At(Discharge, "flat", 15)));      // the 30 Nov fit
        Assert.All(new[] { 17090000, 17100000, 17120000 }, heal => Assert.False(RotationData.Skill(heal)!.Has("flat")));

        // Others' buffs and debuffs at a level: Fury L20 15 %, Earth's Promise L20 13 % (not with a CoT), Defense Break L20
        // 50 % and Blade Toss 30 %, which change nothing.
        Assert.Equal(0.15, RotationBuffs.Resolve("Fury", 20).Bracket, 1e-12);
        Assert.Equal(0.13, RotationBuffs.Resolve("EarthsPromise", 20).Bracket, 1e-12);
        Assert.Equal("CoT", Assert.Single(RotationBuffs.Resolve("EarthsPromise", 20).SuppressedBy));
        Assert.Equal("Defense −50 %", RotationBuffs.Resolve("DefenseBreak", 20).NotModelled);
        Assert.Equal("Defense −30 %", RotationBuffs.Resolve("BladeToss", 20).NotModelled);
        Assert.Equal(0, RotationBuffs.Resolve("BladeToss", 20).Bracket);

        Assert.Equal((402, (int?)41), RotationData.DefaultDelay(EarthsRetribution, ThunderAndLightning));
        Assert.Equal((600 + 1_400, (int?)null), RotationData.DefaultDelay(ThunderAndLightning, Bolt));          // Bolt's charge
        Assert.Equal((900, (int?)null), RotationData.DefaultDelay(17160000, EarthsRetribution));                // no gap measured
        Assert.Equal(new RotationChain { NeedsTargetAura = "CoT", GraceMs = 300 }, RotationData.Skill(Condemnation)!.Chain);
    }

    // One hit on the training dummy: model.md 1.13's vectors from the frozen fit, the example's stats (the chain skills: the
    // rows of the 30 Nov table fit, research/rotation/dmg30).
    [Fact]
    public void One_Hit_On_The_Dummy_Matches_The_Frozen_Fit()
    {
        var kit = new ClericKit(PlayerStats.Example, Plain);
        var er = kit.Cast(EarthsRetribution).Hits[0];
        Assert.Equal(2_295.1, Mean(er, Plain), 0.1);
        Assert.Equal(2_465.8, Mean(er, Plain with { Rates = new() { ["own"] = NoLuck with { Perfect = 1 } } }), 0.1);
        Assert.Equal(2_449.8, Mean(er, Plain, state: HitState.None with { AttackPoints = 10 }), 0.1);
        Assert.Equal(3_892.6, Mean(er, Critical(Plain)), 0.1);
        // The chain skills with the rows of the 30 Nov table fit (the 14 Nov rows gave 2,439.6, 9,611.0 and 6,075.1).
        Assert.Equal(2_432.2, Mean(kit.Cast(ThunderAndLightning).Hits[0], Plain), 0.1);
        Assert.Equal(9_585.2, Mean(kit.Cast(Discharge).Hits[0], Plain), 0.1);
        Assert.Equal(6_110.6, Mean(kit.Cast(DivinePunishment).Hits[0], Plain), 0.1);
        Assert.Equal(11_639.7, Mean(kit.Cast(Condemnation).Hits[0], Plain), 0.1);

        // Empyrean Lord's Grace with the 14 Nov session factor 0.945, and at L19 with 1.
        var fourteenth = PlayerStats.Example with { Factors = new() { ["elg"] = 0.945 } };
        Assert.Equal(2_016.0, Mean(new ClericKit(fourteenth, Plain).Procs[0].Hit, Plain, fourteenth), 0.1);
        Assert.Equal(2_133.3, Mean(kit.Procs[0].Hit, Plain), 0.1);

        // Earth Punishment's tick (a tenth of the tooltip's total) with the factor 1 and 0.9513.
        var dot = kit.Cast(EarthPunishment).Dot!;
        var tick = new HitPart(HitForm.Tick, dot.FlatPerTick, dot.PctPerTick);
        Assert.Equal(1_182.7, Mean(tick, Plain), 0.1);
        Assert.Equal(1_125.1, Mean(tick, Plain, PlayerStats.Example with { DotFactor = 0.9513 }), 0.1);

        // Divine Aura L15: one strike and its 13.
        var summon = kit.Cast(DivineAura).Summon!;
        Assert.Equal(13, summon.Strikes);
        Assert.Equal(4_100.2, Mean(summon.Strike, Plain), 0.1);
        Assert.Equal(53_302, summon.Strikes * Mean(summon.Strike, Plain), 0);
    }

    // On Furious Feruk (share 1.007, cut 336, ticks × 0.973) the cut comes off before the Critical, and your Debilitating
    // Mark makes it 0.78 of itself; Earth Punishment's direct hit and its 20 ticks as model.md 1.13 has them.
    [Fact]
    public void Feruk_Takes_The_Frozen_Share_And_Cut()
    {
        var kit = new ClericKit(PlayerStats.Example, Feruk);
        var er = kit.Cast(EarthsRetribution).Hits[0];
        var mark = kit.Cast(DebilitatingMark).Opens.Single().Effect;
        Assert.Equal(1_972.8, Mean(er, Feruk), 0.1);
        Assert.Equal(3_351.4, Mean(er, Critical(Feruk)), 0.1);
        Assert.Equal(3_476.5, Mean(er, Critical(Feruk), state: HitState.None with { CutFactor = mark.CutFactor }), 0.1);

        var ep = kit.Cast(EarthPunishment);
        Assert.Equal(11_572, Mean(ep.Hits[0], Feruk), 0);
        Assert.Equal(23_177, ep.Dot!.Ticks * Mean(new HitPart(HitForm.Tick, ep.Dot.FlatPerTick, ep.Dot.PctPerTick), Feruk), 0);
    }

    // The expected hit sums the 40 flag combinations: ER on Feruk with the 12-14 Nov boss rates; rates of 0 give the plain
    // hit (its variance only the roll's), a crit rate of 1 the Critical, and a forced Critical crits at a rate of 0. A rate
    // past 1 or below 0 counts as 1 or 0.
    [Fact]
    public void The_Expected_Hit_Sums_The_Flag_Combinations()
    {
        var er = new ClericKit(PlayerStats.Example, Plain).Cast(EarthsRetribution).Hits[0];
        var bossRates = new FlagRates(0.213, 0.058, 0.097, 0.277, [0.399, 0.227, 0.144, 0.230], 0.161);
        Assert.Equal(2_515.3, Mean(er, Feruk with { Rates = new() { ["own"] = bossRates } }), 0.1);

        var (plain, variance) = DamageModel.Expected(er, HitState.None, PlayerStats.Example, Plain);
        Assert.Equal(2_295.1, plain, 0.1);
        Assert.Equal(Math.Pow(DamageModel.RollSd * plain, 2), variance, 1e-6);
        Assert.Equal(3_892.6, Mean(er, Critical(Plain)), 0.1);
        Assert.Equal(1, DamageModel.CritChance(er with { ForcedCrit = true }, HitState.None, Plain));
        Assert.Equal(Mean(er, Critical(Plain)), Mean(er with { ForcedCrit = true }, Plain), 1e-9);

        var whole = NoLuck with { Crit = 1, MultiHit = 1 };
        Assert.Equal(Mean(er, Plain with { Rates = new() { ["own"] = whole } }),
            Mean(er, Plain with { Rates = new() { ["own"] = whole with { Crit = 1.5, Perfect = -0.5, MultiHit = 1.5 } } }), 1e-9);
    }

    // A stigma's level switches its tiers: Earth Punishment's 20 ticks and 20 s of Earth's Blessing from L20; under Prayer
    // of Amplification K 1.77 (Earth's Grace × 1.5) from L15 and Empyrean Lord's Grace × 1.5 from L10; Earth's Grace at
    // L20 moves K to 1.70.
    [Fact]
    public void A_Stigma_Level_Switches_Its_Tiers()
    {
        var ep19 = new ClericKit(ExampleAt(EarthPunishment, 19), Plain).Cast(EarthPunishment);
        var ep20 = new ClericKit(ExampleAt(EarthPunishment, 20), Plain).Cast(EarthPunishment);
        Assert.Equal((10, 10_000d), (ep19.Dot!.Ticks, ep19.Opens.Single(aura => aura.Key == "EB").DurationMs));
        Assert.Equal((20, 20_000d), (ep20.Dot!.Ticks, ep20.Opens.Single(aura => aura.Key == "EB").DurationMs));

        Assert.Equal(1.68, UnderPrayer(14, kit => kit.Cast(EarthsRetribution).Hits[0]).Crit, 3);
        Assert.Equal(1.77, UnderPrayer(15, kit => kit.Cast(EarthsRetribution).Hits[0]).Crit, 3);
        Assert.Equal(1, UnderPrayer(9, kit => kit.Procs[0].Hit).G);
        Assert.Equal(1.5, UnderPrayer(10, kit => kit.Procs[0].Hit).G);

        var grace = new ClericKit(ExampleAt(EarthsGrace, 20), Plain);
        Assert.Equal(1.70, grace.Resolve(grace.Cast(EarthsRetribution).Hits[0], 1_000, 1, new AuraTimeline()).Crit, 3);
    }

    // The sheet's Damage Boost (the stats row) moves only the bracket's numerator, as M holds the fitted 1.10: ER at 0.12 is
    // 2,295.1 × 1.12 ÷ 1.10; a buff's points keep their size. An edit that isn't a finite number changes nothing.
    [Fact]
    public void Damage_Boost_Moves_Only_The_Numerator()
    {
        var er = new ClericKit(PlayerStats.Example, Plain).Cast(EarthsRetribution).Hits[0];
        var row = RotationStats.Fields.Single(field => field.Key == "damageBoost");
        Assert.Equal(0.10, row.With!(PlayerStats.Example, Plain, double.PositiveInfinity).Stats.DamageBoost);
        var boosted = row.With!(PlayerStats.Example, Plain, 0.12).Stats;
        var buff = HitState.None with { Bracket = 0.15 };
        Assert.Equal((0.12, 0.10), (boosted.DamageBoost, boosted.FittedDamageBoost));
        Assert.Equal(2_336.8, Mean(er, Plain, boosted), 0.1);
        Assert.Equal(2_295.1 * 0.15 / 1.10, Mean(er, Plain, state: buff) - Mean(er, Plain), 0.1);
        Assert.Equal(Mean(er, Plain, state: buff) - Mean(er, Plain), Mean(er, Plain, boosted, buff) - Mean(er, Plain, boosted), 1e-9);
    }

    // Scattershot's level counts from the refit's: at L15 each of its 4 Criticals is 1.1271 × the L15 tooltip ÷ 4; at L17
    // only the tooltip's change since is added, a quarter per hit.
    [Fact]
    public void Scattershot_Counts_Its_Level_From_The_Measured_One()
    {
        var at15 = new ClericKit(PlayerStats.Example, Plain).Cast(Scattershot).Hits;
        var at17 = new ClericKit(ExampleAt(Scattershot, 17), Plain).Cast(Scattershot).Hits;
        Assert.Equal([0d, 100, 250, 350], at15.Select(hit => hit.OffsetMs));
        Assert.All(at15, hit => Assert.True(hit.ForcedCrit));
        Assert.Equal(1.1271 * 1_183 / 4, at15[0].Flat, 1e-9);
        Assert.Equal(1.1271 * 1.13 / 4, at15[0].Pct, 1e-9);
        Assert.Equal(1.1271 * 1_183 / 4 + (1_305 - 1_183) / 4d, at17[0].Flat, 1e-9);
        Assert.Equal(at15[0].Pct, at17[0].Pct);
    }

    // Condemnation has its own crit group (D4): with your own hits at 0.5 and its 0.069, its damage and its reset chance
    // both use 0.069; on your Earth Punishment both are 1. The other rates are the target's, every group's: the same edits
    // in either order give the same groups.
    [Fact]
    public void Condemnation_Has_Its_Own_Crit_Group()
    {
        var target = Plain with { Rates = new() { ["own"] = NoLuck with { Crit = 0.5 }, ["condemnation"] = NoLuck with { Crit = 0.069 } } };
        var kit = new ClericKit(PlayerStats.Example, target);
        var hit = kit.Resolve(kit.Cast(Condemnation).Hits[0], 1_000, 1, new AuraTimeline());
        Assert.Equal(0.069, DamageModel.CritChance(hit, HitState.None, target));
        Assert.Equal(0.931 * Mean(hit, Plain) + 0.069 * Mean(hit, Critical(Plain)), Mean(hit, target), 1e-6);

        var auras = new AuraTimeline();
        var punishment = kit.Cast(EarthPunishment).Opens.Single(aura => aura.Key == "EPd");
        auras.Open(punishment.Key, punishment.Side, 0, 0, punishment.DurationMs, punishment.Effect, 0);
        var onPunishment = kit.Resolve(kit.Cast(Condemnation).Hits[0], 1_000, 1, auras);
        Assert.Equal(1, DamageModel.CritChance(onPunishment, HitState.None, target));
        Assert.Equal(Mean(hit, Critical(Plain)), Mean(onPunishment, target), 1e-6);

        static TargetModel Edited(params (string Key, double Value)[] edits) => edits.Aggregate(TargetModel.Dummy,
            (t, edit) => RotationStats.Fields.Single(field => field.Key == edit.Key).With!(PlayerStats.Example, t, edit.Value).Target);
        var first = Edited(("condemnationCrit", 0.1), ("smiteRate", 0.3), ("multiHitRate", 0.5));
        var last = Edited(("smiteRate", 0.3), ("multiHitRate", 0.5), ("condemnationCrit", 0.1));
        Assert.All(new[] { "own", "condemnation", "divine-aura" }, group => Assert.Equal(first.RatesOf(group), last.RatesOf(group)));
        Assert.Equal((0.1, 0.3, 0.5), (last.RatesOf("condemnation").Crit, last.RatesOf("condemnation").Smite, last.RatesOf("condemnation").MultiHit));
    }

    // The level sets which picks count (4.5): each from its own unlock level (Earth's Retribution's 8, 8, 8, 12, 16), the
    // lowest first, one from level 8, two from 12, three from 20; the others stay picked but don't count.
    [Fact]
    public void Only_The_Picks_The_Level_Allows_Count()
    {
        int[] levels = [7, 8, 11, 12, 15, 16, 19, 20, 25];
        int[][] Counted(params int[] picks) => [.. levels.Select(level => PlayerStats.CountedPicks(EarthsRetribution, level, picks))];

        Assert.Equal([0, 1, 1, 2, 2, 2, 2, 3, 3], levels.Select(PlayerStats.Slots));
        Assert.Equal([[], [1], [1], [1, 2], [1, 2], [1, 2], [1, 2], [1, 2, 3], [1, 2, 3]], Counted(5, 3, 2, 1, 4));
        Assert.Equal([[], [3], [3], [3, 4], [3, 4], [3, 4], [3, 4], [3, 4, 5], [3, 4, 5]], Counted(5, 4, 3));
        Assert.Equal([[], [], [], [4], [4], [4, 5], [4, 5], [4, 5], [4, 5]], Counted(4, 5));
        var at11 = PlayerStats.Example with { Levels = new() { [EarthsRetribution] = 11 } };
        Assert.Equal((true, false), (at11.Has(EarthsRetribution, 2), at11.Has(EarthsRetribution, 4)));
    }

    // A pick the kit prices changes the cast: Divine Aura's 3 (a strike every 610 ms, not 915) and 4 (+3 s) make its 13
    // strikes, 3 alone 8, 4 alone 9; its 5 (−10 s cooldown) counts only from level 16 in a free slot. Condemnation's 5 (4
    // extra hits) waits behind its 2 and 4 until level 20 brings a third slot; its 2 (+12 % on fewer targets) and Debilitating
    // Mark's 5 (DoT interval −50 %) aren't priced: counted as not picked, and named. The example's picks are all priced.
    [Fact]
    public void A_Pick_Changes_The_Cast_Unless_The_Kit_Cannot_Price_It()
    {
        static CastSpec Cast(int skillId, int level, params int[] picks) =>
            new ClericKit(PlayerStats.Example with { Levels = new() { [skillId] = level }, Picks = new() { [skillId] = picks } }, Plain).Cast(skillId);

        Assert.Equal([13, 8, 9, 5], new[] { Cast(DivineAura, 15, 3, 4), Cast(DivineAura, 15, 3), Cast(DivineAura, 15, 4), Cast(DivineAura, 15) }
            .Select(cast => cast.Summon!.Strikes));
        var tenSeconds = 10_000 * PlayerStats.Example.CooldownFactor;
        Assert.Equal(Cast(DivineAura, 15, 3).CooldownMs, Cast(DivineAura, 15, 3, 5).CooldownMs);
        Assert.Equal(tenSeconds, Cast(DivineAura, 16, 3).CooldownMs - Cast(DivineAura, 16, 3, 5).CooldownMs, 1e-9);
        Assert.Equal(Cast(DivineAura, 16, 3, 4).CooldownMs, Cast(DivineAura, 16, 3, 4, 5).CooldownMs);
        Assert.Equal(tenSeconds, Cast(DivineAura, 20, 3, 4).CooldownMs - Cast(DivineAura, 20, 3, 4, 5).CooldownMs, 1e-9);

        Assert.Equal((4, true), (Cast(Condemnation, 17, 4, 5).Hits[0].Extras, Cast(Condemnation, 17, 4, 5).ResetsOnCritical));
        var crowded = Cast(Condemnation, 17, 2, 4, 5);
        Assert.Equal((-1, true, 1d), (crowded.Hits[0].Extras, crowded.ResetsOnCritical, crowded.Hits[0].G));
        Assert.Equal([2], crowded.NotModelledPicks);
        Assert.Equal(4, Cast(Condemnation, 20, 2, 4, 5).Hits[0].Extras);
        Assert.Equal(Cast(DebilitatingMark, 16, 2).Dot, Cast(DebilitatingMark, 16, 2, 5).Dot);
        Assert.Equal(((string?)null, 5), (Cast(DebilitatingMark, 16, 2, 5).NotModelled, Assert.Single(Cast(DebilitatingMark, 16, 2, 5).NotModelledPicks)));

        var example = new ClericKit(PlayerStats.Example, Plain);
        Assert.All(RotationData.Skills.Keys, id => Assert.Empty(example.Cast(id).NotModelledPicks));
    }

    private static double Mean(HitPart hit, TargetModel target, PlayerStats? stats = null, HitState? state = null) =>
        DamageModel.Expected(hit, state ?? HitState.None, stats ?? PlayerStats.Example, target).Mean;

    private static TargetModel Critical(TargetModel target) => target with { Rates = new() { ["own"] = NoLuck with { Crit = 1 } } };

    private static PlayerStats ExampleAt(int skillId, int level) => PlayerStats.Example with { Levels = new() { [skillId] = level } };

    // A hit resolved 1 s into a Prayer of Amplification cast at 0 at the level given.
    private static HitPart UnderPrayer(int level, Func<ClericKit, HitPart> hit)
    {
        var kit = new ClericKit(ExampleAt(PrayerOfAmplification, level), Plain);
        var prayer = kit.Cast(PrayerOfAmplification).Opens.Single();
        var auras = new AuraTimeline();
        auras.Open(prayer.Key, prayer.Side, prayer.DelayMs, 0, prayer.DelayMs + prayer.DurationMs, prayer.Effect, 0);
        return kit.Resolve(hit(kit), 1_000, 1, auras);
    }
}
