using Cloris.Aion2Flow.Services.Rotation;

using static Cloris.Aion2Flow.Tests.Capture.OwnStatsTests;

namespace Cloris.Aion2Flow.Tests.Services;

// The damage model from the game's own stat table: the arrival table of histories/Login_and_dummy_fight (30 Nov 2026, all
// gear on) as PlayerStats, the kit at that day's levels and picks, and hits of that fight as the game dealt them. Numbers
// only.
public sealed class RotationTableTests
{
    private const int EarthsRetribution = 17010000, ThunderAndLightning = 17020000, Discharge = 17030000, JudgmentThunder = 17040000,
        DivinePunishment = 17050000, Bolt = 17060000, ChainOfTorment = 17070000, DebilitatingMark = 17080000, DivineAura = 17150000,
        Condemnation = 17350000, Scattershot = 17370000, EarthPunishment = 17400000, LightOfProtection = 17410000,
        PrayerOfAmplification = 17430000, NobleAura = 17440000, EmpyreanLordsGrace = 17730000, EarthsGrace = 17780000;

    private static readonly Dictionary<int, int> Thirtieth = Values(WithGear);

    // What the table gives: the damage's Attack (3,000.1 + Front Attack 11) × 1.1194 (the stats tab's 3,010 has neither
    // Weapon Damage Boost on the gear's Attack, PvE Attack nor Front Attack), the sheet's Damage Boost + PvE Damage Boost
    // 29.76 %, Critical 150 % + 30.15 %, cooldowns × 0.888, the front's 1.46 % on hits but not on ticks; the dummy hit from
    // the front: Smite at Double Chance 10.37 %, Perfect at Perfect Chance 10.1 %, Critical 41 %; Power Shards when used.
    [Fact]
    public void The_Table_Gives_The_Stats()
    {
        var stats = PlayerStats.FromTable(Thirtieth);
        Assert.Equal(3_370.6, stats.Attack, 1);
        Assert.Equal(30.111, stats.AttackPerPoint, 3);
        Assert.Equal((0.2976, 0.2976), (Math.Round(stats.DamageBoost, 6), Math.Round(stats.FittedDamageBoost, 6)));
        Assert.Equal(1.8015, stats.CritMultiplier, 6);
        Assert.Equal(0.888, stats.CooldownFactor, 6);
        Assert.Equal(1 / 1.0146, stats.DotFactor, 9);
        Assert.Equal(1.05159, stats.Factors["shards"]);
        Assert.Equal(1, PlayerStats.FromTable(Thirtieth, shards: false).Factors["shards"]);

        var dummy = TargetModel.DummyFor(Thirtieth);
        Assert.All(new[] { "own", "divine-aura" }, group =>
        {
            Assert.Equal((0.41, 0.1037, 0.101), (dummy.RatesOf(group).Crit, dummy.RatesOf(group).Smite, dummy.RatesOf(group).Perfect));
            Assert.Null(dummy.RatesOf(group).SmiteBoosted);
            Assert.Equal(TargetModel.Dummy.RatesOf(group).MultiHit, dummy.RatesOf(group).MultiHit);
        });
    }

    // Hits of the 30 Nov fight from the table: the engine gives what the research's fit gives (research/rotation/dmg30:
    // final2.py through its port of this engine, to 0.2; the Theostone's Critical is 0.05 % over final2's own, as its
    // constant carries the front), and that is the game's hit within its own ±1.4 % roll. Each with its flags
    // (Critical, Smite, Perfect, extra hits), Power Shards (from 108 s), and the own windows open then: PoA (Prayer of
    // Amplification), EB (Earth's Blessing), LoP (Light of Protection), CoT (Chain of Torment), DM (Debilitating Mark),
    // EPd (Earth Punishment on the dummy). A cast's own hit doesn't see what it lays (CoT's direct hit without its CoT), a
    // tick keeps its cast's state, a Divine Aura strike its summon's.
    [Theory]
    [InlineData("ER", 0, "", 2_543.5, 2_570)]
    [InlineData("T&L", 0, "", 2_710.2, 2_674)]
    [InlineData("Discharge P4", 0, "", 14_367.6, 14_370)]
    [InlineData("JT CS", 0, "PoA EB", 37_190.2, 36_754)]
    [InlineData("DP P2", 0, "PoA EB", 12_524.3, 12_516)]
    [InlineData("DM", 0, "PoA EB CoT", 9_992.3, 9_936)]
    [InlineData("CoT", 0, "PoA EB", 12_417.4, 12_400)]
    [InlineData("Condemnation CS4", 1, "PoA EB LoP CoT EPd", 97_791.7, 98_360)]
    [InlineData("EP C", 0, "PoA", 35_184.6, 35_346)]
    [InlineData("Bolt", 0, "", 64_131.0, 64_920)]
    [InlineData("ELG C4", 0, "", 5_270.8, 5_284)]
    [InlineData("ELG CP", 0, "PoA EB", 10_795.4, 10_790)]
    [InlineData("Noble Aura P", 0, "PoA EB CoT DM", 13_643.2, 13_634)]
    [InlineData("Divine Aura C", 0, "PoA", 10_619.7, 10_562)]
    [InlineData("Theostone C", 0, "", 1_342.6, 1_342)]
    [InlineData("Theostone P", 0, "PoA EB CoT", 929.3, 930)]
    [InlineData("EP tick", 0, "PoA", 1_830.6, 1_844)]
    [InlineData("DM tick", 0, "PoA EB CoT", 1_233.6, 1_250)]
    public void A_Hit_Of_The_Thirtieth_Comes_From_The_Table(string hit, int shards, string open, double fit, double game)
    {
        var stats = PlayerStats.FromTable(Thirtieth, shards: shards == 1) with
        {
            // ER 15, JT 15, Bolt 13, CoT 16, DM 14, Divine Aura 15, Condemnation 17, Scattershot 16, EP 20, LoP 15, PoA 20,
            // Noble Aura 20, ELG 20, Earth's Grace 16 (0x0051 of that day); the picks its hit codes name.
            Levels = Levels,
            MeasuredLevels = Levels,
            Picks = new()
            {
                [EarthsRetribution] = [2, 4], [JudgmentThunder] = [1, 2], [ChainOfTorment] = [2, 4], [DebilitatingMark] = [2, 4],
                [Condemnation] = [4, 5], [Bolt] = [3, 4], [DivineAura] = [3],
            },
        };
        var kit = new ClericKit(stats, TargetModel.Dummy);
        var auras = new AuraTimeline();
        foreach (var key in open.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var aura = key switch
            {
                "PoA" => kit.Cast(PrayerOfAmplification).Opens.Single(),
                "EB" or "EPd" => kit.Cast(EarthPunishment).Opens.Single(aura => aura.Key == key),
                "LoP" => kit.Cast(LightOfProtection).Opens.Single(),
                "CoT" => kit.Cast(ChainOfTorment).Opens.Single(),
                _ => kit.Cast(DebilitatingMark).Opens.Single(),
            };
            auras.Open(aura.Key, aura.Side, 0, 0, aura.DurationMs, aura.Effect);
        }

        var (name, flags) = hit.LastIndexOf(' ') is var space and > 0 && !hit.EndsWith("tick", StringComparison.Ordinal) ? (hit[..space], hit[(space + 1)..]) : (hit, "");
        var part = name switch
        {
            "ER" => kit.Cast(EarthsRetribution).Hits[0],
            "T&L" => kit.Cast(ThunderAndLightning).Hits[0],
            "Discharge" => kit.Cast(Discharge).Hits[0],
            "JT" => kit.Cast(JudgmentThunder).Hits[0],
            "DP" => kit.Cast(DivinePunishment).Hits[0],
            "DM" => kit.Cast(DebilitatingMark).Hits[0],
            "CoT" => kit.Cast(ChainOfTorment).Hits[0],
            "Condemnation" => kit.Cast(Condemnation).Hits[0],
            "EP" => kit.Cast(EarthPunishment).Hits[0],
            "Bolt" => kit.Cast(Bolt).Hits[0],
            "ELG" => kit.Procs[0].Hit,
            "Noble Aura" => kit.Procs[1].Hit,
            "Theostone" => kit.Procs[2].Hit,
            "Divine Aura" => kit.Cast(DivineAura).Summon!.Strike,
            "EP tick" => Tick(kit.Cast(EarthPunishment).Dot!),
            _ => Tick(kit.Cast(DebilitatingMark).Dot!),
        };
        var extras = flags.FirstOrDefault(char.IsDigit) is var n and not '\0' ? n - '0' : part.Extras >= 0 ? part.Extras : 0;
        var resolved = kit.Resolve(part, 1_000, 1, auras) with { Extras = extras };
        var smite = flags.Contains('S') ? 1 : 0;
        var target = TargetModel.Dummy with
        {
            Rates = new() { ["own"] = new FlagRates(flags.Contains('C') ? 1 : 0, smite, flags.Contains('P') ? 1 : 0, 0, [1, 0, 0, 0], smite) },
        };
        var value = DamageModel.Expected(resolved, auras.StateAt(1_000, 1), stats, target).Mean;

        Assert.Equal(fit, value, 0.2);
        Assert.InRange(value / game - 1, -0.015, 0.015);
    }

    private static Dictionary<int, int> Levels => new()
    {
        [EarthsRetribution] = 15, [JudgmentThunder] = 15, [Bolt] = 13, [ChainOfTorment] = 16, [DebilitatingMark] = 14, [DivineAura] = 15,
        [Condemnation] = 17, [Scattershot] = 16, [EarthPunishment] = 20, [LightOfProtection] = 15, [PrayerOfAmplification] = 20,
        [NobleAura] = 20, [EmpyreanLordsGrace] = 20, [EarthsGrace] = 16,
    };

    private static HitPart Tick(DotSpec dot) => new(HitForm.Tick, dot.FlatPerTick, dot.PctPerTick);
}
