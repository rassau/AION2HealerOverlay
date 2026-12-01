using Cloris.Aion2Flow.Capture.Streams;

namespace Cloris.Aion2Flow.Services.Rotation;

// The player's numbers. Defaults are the example Cleric: the 14 Nov dummy fit with the 19 Nov factors (model.md 1.13),
// carried by any Cleric until their own baseline exists (phase 2). Only M × Attack is pinned by hits at fixed gear, so M is
// not shown; Attack carries the note (model.md 2.1). Never edited in place, as the worker reads it on its own thread: a
// change is a copy with new dictionaries (Example is a new one each time).
public sealed record PlayerStats
{
    public string Source { get; init; } = "example";                 // "example", or the baseline's date (phase 2)
    public double Attack { get; init; } = 3_099.0962;
    public double AttackPerPoint { get; init; } = 27.559;
    public double Multiplier { get; init; } = 1.16216867;
    public double DamageBoost { get; init; } = 0.10;                 // the sheet's Damage Boost + PvE Damage Boost (editable)
    public double FittedDamageBoost { get; init; } = 0.10;           // what it was when M was fitted (fixed)
    public double BuffPointWeight { get; init; } = 1;                // own buffs' and debuffs' bracket points against the sheet's
    public double CritMultiplier { get; init; } = 1.68;              // K at the measured Earth's Grace
    public double CritConstant { get; init; } = 36.8 / 1.68;         // added before the Critical's K: 36.8 at the example's 1.68
    public double StrikeCritOffset { get; init; } = 0.30;            // a summon's strike crits at K less this (the example's 1.38)
    public double PerfectRho { get; init; } = 1.0215896;
    public double PerfectC0 { get; init; } = 237.11444;
    public double MultiHitExtra { get; init; } = 0.07429074;
    public double DotFactor { get; init; } = 1;
    public double CooldownFactor { get; init; } = 0.9447;            // measured repeats ÷ tooltip (0.885 from one 20 Nov gap)
    public double TheostoneDamage { get; init; } = 661.47;
    public double TheostoneRate { get; init; } = 4 / 151d;           // per pressed hit; 0 = none [R]
    // The kit's factors by hit name ("er", "elg", "elg-poa", "noble-aura", "divine-aura", "shards" for Power Shards); 1 when
    // missing.
    public Dictionary<string, double> Factors { get; init; } = [];
    public Dictionary<int, double> OfferChances { get; init; } = []; // a chain skill's measured chance (Discharge 0.57, with ER spec 2)
    public Dictionary<int, int> Levels { get; init; } = [];          // as the palette has them
    public Dictionary<int, int> MeasuredLevels { get; init; } = [];  // when the numbers above were measured (passives count the difference)
    public Dictionary<int, int[]> Picks { get; init; } = [];         // an active skill's picked specializations (yours, else the example's)

    public static PlayerStats Example => new()
    {
        OfferChances = { [17030000] = 0.57 },
        // ER 15, JT 15, DM 14, CoT 16, Condemnation 17, EP 20, ELG 19, Divine Aura 15, Noble Aura 10, Bolt 12,
        // Scattershot 15, PoA 20, LoP 15, Earth's Grace 16 (model.md 1.5.1); Levels = the same until the palette sets them.
        MeasuredLevels =
        {
            [17010000] = 15, [17040000] = 15, [17080000] = 14, [17070000] = 16, [17350000] = 17, [17400000] = 20, [17730000] = 19,
            [17150000] = 15, [17440000] = 10, [17060000] = 12, [17370000] = 15, [17430000] = 20, [17410000] = 15, [17780000] = 16,
        },
        // ER {2,4}, JT {1,2}, DM {2,4}, CoT {2,4}, Condemnation {4,5}, Bolt {3,4}, Divine Aura {3,4}, Scattershot {3,5} (model.md 1.5.3)
        Picks =
        {
            [17010000] = [2, 4], [17040000] = [1, 2], [17080000] = [2, 4], [17070000] = [2, 4], [17350000] = [4, 5], [17060000] = [3, 4],
            [17150000] = [3, 4], [17370000] = [3, 5],
        },
    };

    // The player's numbers from the game's own stat table of a map arrival (OwnStats: every source added in, own buffs not
    // yet), with the constants of the 30 Nov 2026 fit on the training dummy (research/rotation/dmg30): its 377 hits come
    // back within the game's own ±1.4 % roll (rms 0.8 % against the roll's 0.82 %). The kit's buffs and debuffs come on
    // top as before (they were the table's changes, point for point). Power Shards aren't in the table: shards says
    // whether they're used. The dummy is hit from the front, as on 30 Nov: Front Attack (id587) counts with the Attack,
    // and every hit but the ticks and the Theostone takes the front's id589 (1.46 %).
    // ponytail: from behind is Back Attack (id98) and no id589 [A: the research can't tell that split apart for sure];
    // a target that's hit from behind or both ways takes a direction setting then.
    public static PlayerStats FromTable(IReadOnlyDictionary<int, int> table, bool shards = true)
    {
        double Of(int id) => table.GetValueOrDefault(id);
        double Fraction(int id) => Of(id) / 10_000;

        // The damage's flat Attack: Weapon Damage Boost on the gear's Attack and the weapon's mean damage, PvE Attack and
        // Front Attack too (the stats tab has none of them: 3,011 against its 2,690 on 30 Nov, each times the Attack
        // increase).
        var flat = Of(StatIds.NonGearAttack) + (1 + Fraction(StatIds.WeaponDamageBoost))
            * (Of(StatIds.GearAttack) + (Of(StatIds.WeaponMaxDamage) + Of(StatIds.WeaponMinDamage)) / 2)
            + Of(StatIds.PvEAttack) + Of(StatIds.FrontAttack);
        var sheet = Fraction(StatIds.DamageBoost) + Fraction(StatIds.PvEDamageBoost);
        var front = 1 + Fraction(StatIds.FrontDamageBoost);
        return new PlayerStats
        {
            Source = "table",
            Attack = flat * (1 + Fraction(StatIds.AttackIncrease)),
            AttackPerPoint = flat / 100,
            Multiplier = TableFit.M * front * (1 + sheet),
            DamageBoost = sheet,
            FittedDamageBoost = sheet,
            BuffPointWeight = TableFit.BuffPointWeight,
            CritMultiplier = 1.5 + Fraction(StatIds.CriticalDamageBoost),
            CritConstant = TableFit.CritConstant * front * (1 + sheet),
            StrikeCritOffset = TableFit.StrikeCritOffset,
            PerfectRho = TableFit.PerfectRho,
            PerfectC0 = TableFit.PerfectC0 * flat,
            MultiHitExtra = TableFit.MultiHitExtra,
            DotFactor = 1 / front,
            CooldownFactor = 1 + (Of(StatIds.IllusionCooldown) - Of(StatIds.CooldownReduction)) / 10_000,
            TheostoneDamage = TableFit.Theostone * (1 + sheet),
            TheostoneRate = TableFit.TheostoneRate,
            Factors =
            {
                ["shards"] = shards ? TableFit.Shards : 1, ["er"] = TableFit.EarthsRetribution, ["elg"] = TableFit.Grace,
                ["elg-poa"] = TableFit.GraceUnderPrayer / 1.5, ["noble-aura"] = TableFit.NobleAura, ["divine-aura"] = TableFit.DivineAura,
            },
            OfferChances = { [17030000] = 0.57 },
        };
    }

    public int Level(int skillId) => Levels.GetValueOrDefault(skillId, MeasuredLevels.GetValueOrDefault(skillId, 1));

    // How many specializations an active skill's level allows: one from level 8, two from 12, three from 20.
    public static int Slots(int level) => level >= 20 ? 3 : level >= 12 ? 2 : level >= 8 ? 1 : 0;

    // The picks that count at a level, ascending (the engine's and the palette's rule): the picked ones whose own unlock
    // level (8, 8, 8, 12, 16) the level reaches, the lowest first, as many as Slots allows. The others stay picked but
    // don't count.
    public static int[] CountedPicks(int skillId, int level, IEnumerable<int> picks)
    {
        var specs = SkillSpecializations.Get(skillId)?.Specializations ?? [];
        return [.. picks.Where(spec => spec >= 1 && spec <= specs.Length && level >= specs[spec - 1].SkillLevel).Distinct().Order().Take(Slots(level))];
    }

    // The skill's picks that count at its palette level.
    public int[] CountedPicks(int skillId) => CountedPicks(skillId, Level(skillId), Picks.GetValueOrDefault(skillId, []));

    // An active skill's specialization counts when it is among the picks that count at its level.
    public bool Has(int skillId, int spec) => Array.IndexOf(CountedPicks(skillId), spec) >= 0;

    // A stigma's tier: how many of its unlock levels (5, 10, 15, 20) the level reaches, every lower tier on too; the fifth's
    // level isn't known, so it never switches on.
    public int Tier(int stigmaId)
    {
        var level = Level(stigmaId);
        return SkillSpecializations.Get(stigmaId)?.Specializations.TakeWhile(spec => level >= spec.SkillLevel).Count() ?? 0;
    }
}

// A target's numbers: share and cut (the dummy 1 and 0), its tick factor, its flag rates per rate group (the kit names
// the groups; a missing group uses "own"), its stagger. Measured under one PlayerStats: kept with it (phase 3). Never
// edited in place either (Dummy is a new one each time).
public sealed record TargetModel
{
    public string Key { get; init; } = "dummy";
    public double Share { get; init; } = 1;
    public double Cut { get; init; }
    public double TickFactor { get; init; } = 1;                     // ticks and summon strikes (bosses 0.973 [F, P])
    public Dictionary<string, FlagRates> Rates { get; init; } = [];
    public bool TakesStagger { get; init; }                          // false: never staggers (the dummy): no mark
    public int? StaggerCap { get; init; }                            // null while TakesStagger: unknown (StaggerNotModelled)
    public double StaggerMs { get; init; } = 4_800;
    public bool IncapacitatedImmunity { get; init; } = true;         // a target trait (the dummy has it [F]; bosses [A])
    public bool IsPlayer { get; init; }

    public FlagRates RatesOf(string group) => Rates.GetValueOrDefault(group) ?? Rates["own"];

    // The training dummy (model.md 1.6, 1.8): every group as your own hits, Divine Aura's strikes crit 46 %.
    public static TargetModel Dummy => new()
    {
        Rates = { ["own"] = FlagRates.Dummy, ["divine-aura"] = FlagRates.Dummy with { Crit = 0.46 } },
    };

    // The dummy for stats from the table, hit from the front as they are (PlayerStats.FromTable): Smite at its Double
    // Chance (+10 points under Earth's Blessing) and Perfect at its Perfect Chance, as hit on 14-30 Nov 2026; Critical as
    // measured from the front, Divine Aura's strikes too, multi-hit as measured (the table has nothing they follow).
    public static TargetModel DummyFor(IReadOnlyDictionary<int, int> table)
    {
        var (smite, perfect) = (table.GetValueOrDefault(StatIds.DoubleChance) / 10_000.0, table.GetValueOrDefault(StatIds.PerfectChance) / 10_000.0);
        var dummy = Dummy;
        return dummy with
        {
            Rates = dummy.Rates.ToDictionary(static pair => pair.Key,
                pair => pair.Value with { Crit = TableFit.FrontCrit, Smite = smite, SmiteBoosted = null, Perfect = perfect }),
        };
    }
}

// One group's rates outside staggers. SmiteBoosted: under the player's own Double Chance buff (the Cleric's Earth's
// Blessing), as measured; null: Smite + 0.10 [A, fits].
public sealed record FlagRates(double Crit, double Smite, double Perfect, double MultiHit, double[] MultiHitCounts,
    double? SmiteBoosted = null, double CritStaggered = 1)
{
    // Crit 0.50 (dummies 48-61 %), Smite 0.091 / 0.242 under EB, Perfect 0.110, multi-hit 0.28 [A], counts (model.md 1.6)
    public static FlagRates Dummy { get; } = new(0.50, 0.091, 0.110, 0.28, [0.386, 0.261, 0.152, 0.201], 0.242);
}

// The 30 Nov 2026 fit's constants in the table's units (research/rotation/dmg30/table_params.json, final2.py: 377 hits,
// χ²/dof 0.96): Attack = the flat Attack × (1 + Attack increase), bracket = 1 + Damage Boost + PvE Damage Boost +
// BuffPointWeight × own points, a Critical K × (hit + CritConstant × bracket). The family factors: Earth's Retribution
// 0.993 (14, 19 and 30 Nov alike), Empyrean Lord's Grace 0.990 (× 1.510 under Prayer), Noble Aura 1.002, Divine Aura's
// strikes 1.003; Power Shards 1.052 on the pressed skills' main hit. The Theostone strikes on 65 of 1,648 pressed hits (14
// and 30 Nov); from the front 93 of 227 own hits crit (from behind 50 % on 14 Nov: its Back Crit id100 is 143, the
// front's id591 10).
internal static class TableFit
{
    public const double M = 0.923693, BuffPointWeight = 1.07253, CritConstant = 18.582, StrikeCritOffset = 0.29265,
        PerfectRho = 1.00606, PerfectC0 = 0.10507, MultiHitExtra = 0.078393, Theostone = 555.47, TheostoneRate = 65 / 1_648d,
        Shards = 1.05159, EarthsRetribution = 0.993139, Grace = 0.990139, GraceUnderPrayer = 1.51035, NobleAura = 1.00241,
        DivineAura = 1.00348, FrontCrit = 0.41;
}

public enum HitForm { Direct, Flat, Strike, Tick }

// One hit as the kit resolved it at its state: f + p × Attack (a tick: one tick's share), its whole-hit factor G and
// session factor K, a fixed number of extra hits (-1: from the rates), its rate group, a forced Critical, its Critical
// multiplier (0: the player's) and whether that adds the constant, the share of the boss's cut it takes, its offset after
// the cast. A value type: with the HitState it keys the cache of expected values.
public readonly record struct HitPart(HitForm Form, double Flat, double Pct, double G = 1, double K = 1, int Extras = -1,
    string Group = "own", bool ForcedCrit = false, double Crit = 0, bool CritConstant = true, double CutShare = 1, double OffsetMs = 0);

// What a hit sees: generic sums over the open windows (own and others').
public readonly record struct HitState(double AttackPoints, double Bracket, double CritDamage, double SmitePoints,
    bool SmiteBoosted, double PerfectPoints, double CutFactor, bool Staggered)
{
    // No window open (a default HitState would have a cut factor of 0).
    public static HitState None { get; } = new(0, 0, 0, 0, false, 0, 1, false);
}

public static class DamageModel
{
    public const double RollSd = 0.0082;     // ±1.4 % uniform on a rolled hit; Perfect and Flat hits don't roll

    // A hit's chance to crit at its state: forced, staggered, or its group's rate (within 0-1, whatever an edit says). It
    // also draws Condemnation's reset.
    public static double CritChance(in HitPart hit, in HitState s, TargetModel t) =>
        hit.ForcedCrit ? 1 : Math.Clamp(s.Staggered ? t.RatesOf(hit.Group).CritStaggered : t.RatesOf(hit.Group).Crit, 0, 1);

    // One hit's luck-free value and its variance (flags and roll): the research's frozen per-hit formula summed over
    // Critical × Smite × Perfect × 0-4 extra hits with the target's rates for the hit's group, flags independent [A]
    // (model.md 1.4, 1.9, 1.11). No Cleric name in here: the kit resolved G, K, the forced Critical and the group.
    public static (double Mean, double Variance) Expected(in HitPart hit, in HitState s, PlayerStats p, TargetModel t)
    {
        var attack = p.Attack + p.AttackPerPoint * s.AttackPoints;
        var bracket = (1 + p.DamageBoost + p.BuffPointWeight * s.Bracket) / (1 + p.FittedDamageBoost);
        if (hit.Form == HitForm.Tick)          // the cast's state, no flags, no roll, the share only
            return (p.DotFactor * p.Multiplier * bracket * (hit.Flat + hit.Pct * attack) * t.Share * t.TickFactor, 0);

        var rates = t.RatesOf(hit.Group);
        var crit = CritChance(hit, s, t);
        // Chances stay within 0-1: an edit, or a rate of 1 with a buff's points, can say more.
        var smite = Math.Clamp((s.SmiteBoosted ? rates.SmiteBoosted ?? rates.Smite + 0.10 : rates.Smite) + s.SmitePoints, 0, 1);
        var perfect = Math.Clamp(rates.Perfect + s.PerfectPoints, 0, 1);
        var multiHit = Math.Clamp(rates.MultiHit, 0, 1);
        var k = hit.Form == HitForm.Strike ? hit.Crit : (hit.Crit > 0 ? hit.Crit : p.CritMultiplier) + s.CritDamage;
        Span<double> extras = stackalloc double[5];
        if (hit.Extras >= 0)
            extras[hit.Extras] = 1;
        else if (hit.Form == HitForm.Flat)
            extras[0] = 1;
        else
        {
            extras[0] = 1 - multiHit;
            for (var i = 0; i < 4; i++)
                extras[i + 1] = multiHit * rates.MultiHitCounts[i];
        }

        double mean = 0, square = 0;
        for (var flags = 0; flags < 8; flags++)
        {
            bool critical = (flags & 1) != 0, smites = (flags & 2) != 0, perfectHit = (flags & 4) != 0;
            var weight = (critical ? crit : 1 - crit) * (smites ? smite : 1 - smite) * (perfectHit ? perfect : 1 - perfect);
            if (weight <= 0)
                continue;

            var a = perfectHit ? p.PerfectRho * attack + p.PerfectC0 : attack;   // Perfect: no roll, its own Attack line
            for (var n = 0; n < 5; n++)
            {
                if (extras[n] <= 0)
                    continue;

                double value;
                if (hit.Form == HitForm.Strike)    // a summon's strike: the share only, no cut; its own crit factor, no constant
                {
                    value = p.Multiplier * bracket * (hit.Flat + hit.Pct * a + n * p.MultiHitExtra * hit.Pct * a) *
                        (critical ? k : 1) * (smites ? 2 : 1) * t.Share * t.TickFactor;
                }
                else
                {
                    // Extra hits carry the Attack part only and aren't cut; the Critical takes its constant in before its
                    // K (30 Nov 2026: the constant grows with K); Smite (× 2) comes last; the cut comes off before the
                    // Critical and grows with the bracket, the Critical, Smite and the cut factor.
                    var plain = hit.Form == HitForm.Flat
                        ? hit.Flat * bracket
                        : (hit.K * p.Multiplier * hit.G * (hit.Flat + hit.Pct * a) + n * p.MultiHitExtra * p.Multiplier * hit.G * hit.Pct * a) * bracket;
                    var kc = critical ? k : 1;
                    var u = critical ? kc * (plain + (hit.CritConstant ? p.CritConstant * bracket : 0)) : plain;
                    value = t.Share * (smites ? 2 : 1) * (u - t.Cut * hit.CutShare * kc * s.CutFactor * bracket);
                }

                var roll = perfectHit || hit.Form == HitForm.Flat ? 0 : RollSd * value;
                mean += weight * extras[n] * value;
                square += weight * extras[n] * (value * value + roll * roll);
            }
        }

        return (mean, Math.Max(0, square - mean * mean));
    }
}

// One row of the stats panel (D9): a number of the player's or the target's, whether the user may change it, whether it
// reads as a percentage, how to read it and how an edit lands in the two records.
public sealed record StatField(string Key, bool OfTarget, bool Editable, bool Percent, Func<PlayerStats, TargetModel, double> Get,
    Func<PlayerStats, TargetModel, double, (PlayerStats Stats, TargetModel Target)>? With);

public static class RotationStats
{
    // The left panel's rows in order (3.3). Hidden: M, d, ρ, c0, ce, C, the k factors and the Theostone's damage.
    public static IReadOnlyList<StatField> Fields { get; } =
    [
        Player("attack", false, static p => p.Attack, static (p, v) => p with { Attack = v }),
        Player("damageBoost", true, static p => p.DamageBoost, static (p, v) => p with { DamageBoost = v }),
        Player("critDamage", true, static p => p.CritMultiplier, static (p, v) => p with { CritMultiplier = v }),
        // Only with stats from the table (the example's numbers have them in): their boost of the pressed skills' hits.
        Player("powerShards", true, static p => p.Factors.GetValueOrDefault("shards", 1) - 1,
            static (p, v) => p with { Factors = new(p.Factors) { ["shards"] = 1 + v } }),
        Player("cooldowns", true, static p => p.CooldownFactor, static (p, v) => p with { CooldownFactor = v }),
        // Discharge's offer after Thunder and Lightning, as measured with Earth's Retribution's specialization 2.
        Player("dischargeOffer", true, static p => p.OfferChances.GetValueOrDefault(17030000, PlayerStats.Example.OfferChances[17030000]),
            static (p, v) => p with { OfferChances = new(p.OfferChances) { [17030000] = v } }),
        Player("theostone", true, static p => p.TheostoneRate, static (p, v) => p with { TheostoneRate = v }),
        Player("perfect", true, static p => p.Attack > 0 ? (p.PerfectRho * p.Attack + p.PerfectC0) / p.Attack - 1 : 0, null),
        Player("extraHit", true, static p => p.MultiHitExtra, null),
        Target("critRate", static t => t.RatesOf("own").Crit, static (t, v) => WithRates(t, "own", r => r with { Crit = v })),
        Target("smiteRate", static t => t.RatesOf("own").Smite, static (t, v) => WithRates(t, null, r => r with { Smite = v })),
        Target("smiteBoosted", static t => t.RatesOf("own").SmiteBoosted ?? t.RatesOf("own").Smite + 0.10,
            static (t, v) => WithRates(t, null, r => r with { SmiteBoosted = v })),
        Target("perfectRate", static t => t.RatesOf("own").Perfect, static (t, v) => WithRates(t, null, r => r with { Perfect = v })),
        Target("multiHitRate", static t => t.RatesOf("own").MultiHit, static (t, v) => WithRates(t, null, r => r with { MultiHit = v })),
        // Condemnation's own group (D4): an edit creates it.
        Target("condemnationCrit", static t => t.RatesOf("condemnation").Crit,
            static (t, v) => WithRates(t, "condemnation", r => r with { Crit = v })),
        // Share and cut: the panel writes both from the target (4.4); phase 3 on bosses.
        new("defense", true, false, false, static (_, t) => t.Cut, null),
    ];

    // An edit that isn't a finite number changes nothing: the engine can't use it.
    private static StatField Player(string key, bool percent, Func<PlayerStats, double> get, Func<PlayerStats, double, PlayerStats>? with) =>
        new(key, false, with is not null, percent, (p, _) => get(p), with is null ? null : (p, t, v) => (double.IsFinite(v) ? with(p, v) : p, t));

    private static StatField Target(string key, Func<TargetModel, double> get, Func<TargetModel, double, TargetModel> with) =>
        new(key, true, true, true, (_, t) => get(t), (p, t, v) => (p, double.IsFinite(v) ? with(t, v) : t));

    // One group's rates (made from your own where the target has none), or with group null every group's: the groups differ
    // only in their Critical rate (D4), so the edits' order never matters.
    private static TargetModel WithRates(TargetModel t, string? group, Func<FlagRates, FlagRates> change) => t with
    {
        Rates = group is null ? t.Rates.ToDictionary(pair => pair.Key, pair => change(pair.Value)) : new(t.Rates) { [group] = change(t.RatesOf(group)) },
    };
}
