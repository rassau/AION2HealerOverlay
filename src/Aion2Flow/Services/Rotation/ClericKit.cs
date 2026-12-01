using Cloris.Aion2Flow.SceneRuntime.Model;

namespace Cloris.Aion2Flow.Services.Rotation;

// What an aura does while it's on: generic sums (CutFactor multiplies), a tier the opening kit reads back, a stacking
// group (only the highest rank counts) and what switches it off.
public sealed record AuraEffect
{
    public double AttackPoints { get; init; }
    public double Bracket { get; init; }
    public double CritDamage { get; init; }
    public double SmitePoints { get; init; }
    public bool SmiteBoosted { get; init; }
    public double PerfectPoints { get; init; }
    public double CutFactor { get; init; } = 1;
    public double CooldownCut { get; init; }
    public bool Staggered { get; init; }
    public string? NotModelled { get; init; }        // "Combat Speed +20 %": flags the nodes that see it
    public int Tier { get; init; }                   // PoA's and Noble Aura's stigma tier, for the kit's own rules
    public string? Group { get; init; }
    public double Rank { get; init; }
    public string[] SuppressedBy { get; init; } = [];
}

public sealed record AuraSpec(string Key, AuraSide Side, double DelayMs, double DurationMs, AuraEffect Effect);

public sealed record DotSpec(double FlatPerTick, double PctPerTick, int Ticks);

public sealed record SummonSpec(int Strikes, double FirstMs, double StepMs, HitPart Strike);

public readonly record struct CooldownShift(int? SkillId, double Ms);          // null: every skill with a cooldown

// A proc on pressed hits: at most once per CooldownMs, PerHit of its value each time (Theostone: its rate, no cooldown),
// landing LagMs later, only while NeedsAura is open.
public sealed record ProcSpec(string Key, double CooldownMs, double LagMs, double PerHit, string? NeedsAura, HitPart Hit);

public sealed record CastSpec
{
    public int SkillId { get; init; }
    public HitPart[] Hits { get; init; } = [];
    public DotSpec? Dot { get; init; }
    public SummonSpec? Summon { get; init; }
    public double CooldownMs { get; init; }
    public bool ResetsOnCritical { get; init; }
    public AuraSpec[] Opens { get; init; } = [];
    public RotationChain? Chain { get; init; }
    public double OfferChance { get; init; } = 1;      // as a chain child: its chance after its parent
    public double StaggerPoints { get; init; }
    public bool Pressed { get; init; }                 // its direct hits set off the procs
    public bool Woven { get; init; }                   // cast between without clearing chain offers (JT, DP, PoA, Divine Aura)
    public string? SkipWhileOn { get; init; }          // not cast while this window is open (LoP's toggle, Noble Aura's summon)
    public double RepeatWarnMs { get; init; }          // sooner than this after its last cast: a warning (JT 1,395 [R])
    public CooldownShift[] Shifts { get; init; } = [];
    public bool Untested { get; init; }
    public string? NotModelled { get; init; }
    public int[] NotModelledPicks { get; init; } = [];   // picks that count but the kit can't price: counted as not picked
}

// The Cleric's mechanics (model.md 1.5-1.10, 3.3) at the levels and picks of one PlayerStats, against one target (Noble
// Aura's strikes grow on a target with Incapacitated Immunity). Not thread-safe: one per simulator. ponytail: no
// IClassKit while the Cleric is the only class; the second class extracts it from Cast, ChildrenOf, Procs and Resolve.
public sealed class ClericKit(PlayerStats stats, TargetModel target)
{
    private const int EarthsRetribution = 17010000, ThunderAndLightning = 17020000, Discharge = 17030000, JudgmentThunder = 17040000,
        DivinePunishment = 17050000, Bolt = 17060000, ChainOfTorment = 17070000, DebilitatingMark = 17080000, HealingLight = 17100000,
        RadiantRecovery = 17120000, DivineAura = 17150000, Root = 17190000, PowerBurst = 17280000, VoiceOfDoom = 17300000,
        Condemnation = 17350000, Scattershot = 17370000, EarthPunishment = 17400000, LightOfProtection = 17410000,
        PrayerOfAmplification = 17430000, NobleAura = 17440000, AssaultMark = 17700000, EmpyreanLordsGrace = 17730000, EarthsGrace = 17780000;
    // The hits Resolve tells apart by their rate group (a group the target doesn't have rates as your own hits).
    private const string CondemnationGroup = "condemnation", GraceGroup = "elg", NobleAuraGroup = "noble-aura";
    private const string DotIntervalNote = "DoT interval −50 %";
    // The active skills' specializations that would change a number on one target but that the kit doesn't price: counted
    // as not picked, and their casts mark the nodes "?" (Build). It prices ER 2 and 4, JT 2, DM 2, CoT 2 and 4, Condemnation
    // 4 and 5, Bolt 4 and 5 (its 3, skill speed, is in the measured delays), Divine Aura 3, 4 and 5 and Scattershot 5; the
    // others change nothing it prices: MP (not modelled at all), healing, movement, crowd control, more targets.
    private static readonly Dictionary<int, int[]> NotModelledSpecs = new()
    {
        [EarthsRetribution] = [3, 5],        // +50 % multi-hit; ignores Block and Evasion
        [JudgmentThunder] = [5],             // Divine Punishment once more
        [Bolt] = [2],                        // +300 Skill Accuracy
        [ChainOfTorment] = [5],              // ignores Block and Evasion, DoT interval −50 %
        [DebilitatingMark] = [5],            // the same
        [HealingLight] = [1, 5],             // +2 uses in a row; −2 s cooldown
        [RadiantRecovery] = [2, 3],          // +1 use in a row; −3 s cooldown
        [Condemnation] = [2],                // up to +12 % on fewer targets
        [Scattershot] = [4],                 // multi-hit on every hit
    };

    private readonly PlayerStats _stats = stats;       // one field, not the captured parameter (CS9124 under TreatWarningsAsErrors)
    private readonly TargetModel _target = target;
    private readonly Dictionary<int, CastSpec> _casts = [];
    private readonly Dictionary<int, IReadOnlyList<CastSpec>> _children = [];
    // Earth's Grace at the palette level; the measured Critical multiplier holds it at its measured level.
    private readonly double _earthsGrace = EarthsGraceAt(stats.Level(EarthsGrace));
    private readonly double _crit = stats.CritMultiplier + EarthsGraceAt(stats.Level(EarthsGrace))
        - EarthsGraceAt(stats.MeasuredLevels.GetValueOrDefault(EarthsGrace, stats.Level(EarthsGrace)));
    private IReadOnlyList<ProcSpec>? _procs;

    // What one cast does at its level and picks; an unknown or passive skill deals nothing and keeps its tooltip cooldown.
    // Any code of a skill is the skill (as RotationData.Skill finds it), so every key the simulator keeps is its base id.
    public CastSpec Cast(int skillId)
    {
        skillId = skillId / 10_000 * 10_000;
        if (!_casts.TryGetValue(skillId, out var cast))
            _casts[skillId] = cast = Build(skillId);
        return cast;
    }

    // The chain skills a cast offers (Thunder and Lightning after Earth's Retribution, Discharge after it, Divine
    // Punishment after Judgment Thunder), their chances resolved.
    public IReadOnlyList<CastSpec> ChildrenOf(int skillId)
    {
        if (!_children.TryGetValue(skillId, out var children))
            _children[skillId] = children = [.. RotationData.Skills.Where(skill => skill.Value.Chain?.After == skillId).Select(skill => Cast(skill.Key))];
        return children;
    }

    // Empyrean Lord's Grace, Noble Aura's strikes and the Theostone (model.md 1.8), valued on pressed hits.
    public IReadOnlyList<ProcSpec> Procs => _procs ??= BuildProcs();

    // A hit at its moment, the only place Cleric state touches a hit: Condemnation crits on your Earth Punishment (tier
    // 1), Empyrean Lord's Grace is × 1.5 under Prayer of Amplification's tier 2, Noble Aura's strike grows on your
    // Debilitating Mark (tier 2) and on a target with Incapacitated Immunity (tier 3); every direct hit's Critical takes
    // Earth's Grace at the palette level and its × 1.5 under Prayer of Amplification's tier 3 (model.md 1.4-1.10).
    public HitPart Resolve(in HitPart part, double t, int seq, AuraTimeline auras)
    {
        var hit = part;
        switch (hit.Group)
        {
            case CondemnationGroup when auras.On("EPd", t, seq) is { Tier: >= 1 }:
                hit = hit with { ForcedCrit = true };
                break;
            case GraceGroup when auras.On("PoA", t, seq) is { Tier: >= 2 }:
                hit = hit with { G = hit.G * 1.5 * _stats.Factors.GetValueOrDefault("elg-poa", 1) };
                break;
            case NobleAuraGroup:                             // the tier of the summon that struck, even if it left before the strike lands
                var tier = _stats.Tier(NobleAura);
                hit = hit with { G = 1 + (tier >= 2 && auras.On("DM", t, seq) is not null ? 0.2 : 0) + (tier >= 3 && _target.IncapacitatedImmunity ? 0.3 : 0) };
                break;
        }

        // A summon's strike keeps its own Critical multiplier and takes Prayer's part as summoned (the simulator resolves it
        // once, at the summon).
        var prayer = auras.On("PoA", t, seq) is { Tier: >= 3 } ? 0.5 * _earthsGrace : 0;
        return hit.Form switch
        {
            HitForm.Direct or HitForm.Flat => hit with { Crit = _crit + prayer },
            HitForm.Strike => hit with { Crit = hit.Crit + prayer },
            _ => hit,
        };
    }

    private CastSpec Build(int id)
    {
        var skill = RotationData.Skill(id);
        if (skill is null)
            return new CastSpec { SkillId = id };

        var level = _stats.Level(skill.Fit?.Parent ?? id);       // a chain skill reads its parent's level
        var cast = new CastSpec
        {
            SkillId = id,
            CooldownMs = skill.Has("cooldownS") ? N("cooldownS") * 1_000 * _stats.CooldownFactor : 0,
            StaggerPoints = skill.Has("stagger") ? N("stagger") : 0,
            Chain = skill.Chain,
            OfferChance = skill.Chain?.After is null ? 1 : OfferChance(id, skill.Chain),
        };
        if (skill.Class != CharacterClass.Cleric || skill.Kind == RotationSkillKind.Passive)
            return cast;

        var tier = _stats.Tier(id);
        var baseTicks = skill.Has("dotForS") ? (int)Math.Round(N("dotForS") / N("dotEveryS")) : 0;
        switch (id)
        {
            case EarthsRetribution:                              // its factor on the whole hit (0.993 on 14, 19 and 30 Nov)
                cast = cast with { Hits = [Direct(_stats.Factors.GetValueOrDefault("er", 1))] };
                break;
            case ThunderAndLightning:
                cast = cast with { Hits = [Direct()] };
                break;
            case Discharge:                                      // Earth's Retribution's spec 4: 7 s off Bolt's cooldown
                cast = cast with { Hits = [Direct()], Shifts = _stats.Has(EarthsRetribution, 4) ? [new CooldownShift(Bolt, -7_000)] : [] };
                break;
            case JudgmentThunder:
                cast = cast with { Hits = [Direct(Has(2) ? 1.12 : 1)], Woven = true, RepeatWarnMs = 1_395 };
                break;
            case DivinePunishment:                               // any spec factor folded into the fit; 2 stagger points measured
                cast = cast with { Hits = [Direct()], Woven = true, StaggerPoints = 2 };
                break;
            case DebilitatingMark:
                cast = cast with
                {
                    Hits = [Direct()],
                    Dot = DotOf(baseTicks),
                    Opens = [new("DM", AuraSide.Target, 0, baseTicks * 1_000, new AuraEffect { CutFactor = Has(2) ? 0.78 : 1, Group = "DM", Rank = 2 })],
                };
                break;
            case ChainOfTorment:                                 // spec 2: +3 s; spec 4: Damage Tolerance -10 % more
            {
                var ticks = baseTicks + (Has(2) ? 3 : 0);
                cast = cast with
                {
                    Hits = [Direct()],
                    Dot = DotOf(ticks),
                    Opens = [new("CoT", AuraSide.Target, 0, ticks * 1_000,
                        new AuraEffect { Bracket = N("toleranceDownPct") / 100 + (Has(4) ? 0.10 : 0), Group = "CoT", Rank = 2 })],
                };
                break;
            }
            case Condemnation:                                   // spec 4: a Critical resets it; spec 5: always 4 extra hits
                cast = cast with { Hits = [Direct() with { Extras = Has(5) ? 4 : -1, Group = CondemnationGroup }], ResetsOnCritical = Has(4) };
                break;
            case EarthPunishment:
            {
                // The target's "EPd" for the DoT's length (Condemnation's Critical from tier 1); your Earth's Blessing 50 ms
                // later: Double Chance from tier 2, +10 Attack points from tier 3, both 10 s longer at tier 4.
                var dot = DotOf(baseTicks + (tier >= 4 ? 10 : 0));
                cast = cast with
                {
                    Hits = [Direct()],
                    Dot = dot,
                    Opens =
                    [
                        new("EPd", AuraSide.Target, 0, dot.Ticks * 1_000, new AuraEffect { Tier = tier }),
                        new("EB", AuraSide.Owner, 50, tier >= 4 ? 20_000 : 10_000,
                            new AuraEffect { AttackPoints = tier >= 3 ? 10 : 0, SmiteBoosted = tier >= 2, Group = "EB", Rank = 2 }),
                    ],
                };
                break;
            }
            case Bolt:                                           // the MAX charge; spec 4 × 1.2 on one target, spec 5 a Critical
                cast = cast with { Hits = [Direct(Has(4) ? 1.2 : 1) with { ForcedCrit = Has(5) }] };
                break;
            case DivineAura:
            {
                // A summon striking a fifth of the tooltip at +60 ms, then every 610 ms with spec 3 (13 strikes with specs
                // 3 and 4, 8 with 3 alone, measured), 915 ms without [A]; spec 4 +3 s, spec 5 10 s off the cooldown [T]. Its
                // Critical is the player's less StrikeCritOffset, no constant (the example's 1.38; 30 Nov 2026 K - 0.29).
                var step = Has(3) ? 610 : 915;
                var share = _stats.Factors.GetValueOrDefault("divine-aura", 1);
                var strike = new HitPart(HitForm.Strike, N("flat") / 5 * share, N("pct") / 5 * share, Group: "divine-aura",
                    Crit: _crit - _stats.StrikeCritOffset, CritConstant: false);
                cast = cast with
                {
                    Summon = new SummonSpec((int)Math.Round((N("forS") + (Has(4) ? 3 : 0)) * 1_000 / step), 60, step, strike),
                    CooldownMs = Has(5) ? (N("cooldownS") - 10) * 1_000 * _stats.CooldownFactor : cast.CooldownMs,
                    Woven = true,
                };
                break;
            }
            case Scattershot:
            {
                // Only on a staggered target: 4 Criticals, each the refit on its 20 hits of 20 Nov (the L15 tooltip ÷ 4 ×
                // 1.1271, a full cut [R]) plus a quarter of the tooltip's change since L15; spec 5 takes 1 s per hit off
                // every cooldown [T, unverified].
                var refit = skill.At("flat", 15);
                var hit = new HitPart(HitForm.Direct, 1.1271 * refit / 4 + (N("flat") - refit) / 4, 1.1271 * N("pct") / 4, ForcedCrit: true);
                cast = cast with
                {
                    Hits = [hit, hit with { OffsetMs = 100 }, hit with { OffsetMs = 250 }, hit with { OffsetMs = 350 }],
                    // ponytail: the four hits' 4 s come off at the cast, not hit by hit (350 ms apart at most).
                    Shifts = Has(5) ? [new CooldownShift(null, -4 * 1_000)] : [],
                };
                break;
            }
            case PrayerOfAmplification:                          // tier 1 +20 % PvE Damage Boost, tier 4 +15 Attack points
                cast = cast with
                {
                    Opens = [new("PoA", AuraSide.Owner, 0, N("forS") * 1_000,
                        new AuraEffect { AttackPoints = N("attackPct") + (tier >= 4 ? 15 : 0), Bracket = tier >= 1 ? 0.20 : 0, Tier = tier })],
                    Woven = true,
                };
                break;
            case LightOfProtection:                              // a toggle: on until removed; tier 4 +10 % Perfect chance
                cast = cast with
                {
                    Opens = [new("LoP", AuraSide.Owner, 0, double.PositiveInfinity,
                        new AuraEffect { Bracket = N("pveBoostPct") / 100, PerfectPoints = tier >= 4 ? 0.10 : 0, Group = "PveAura", Rank = level })],
                    SkipWhileOn = "LoP",
                };
                break;
            case NobleAura:                                      // its strikes are a proc while it's out
                cast = cast with { Opens = [new("NA", AuraSide.Owner, 0, N("forS") * 1_000, new AuraEffect { Tier = tier })], SkipWhileOn = "NA" };
                break;
            // Never measured [T]: Voice of Doom's DoT a twentieth per tick [A], Power Burst's Critical from tier 2, Assault
            // Mark's +20 % Attack for 5 s from tier 1, Root.
            case VoiceOfDoom:
                cast = cast with { Hits = [Direct()], Dot = DotOf(baseTicks), Untested = true, NotModelled = tier >= 4 ? DotIntervalNote : null };
                break;
            case PowerBurst:
                cast = cast with { Hits = [Direct() with { ForcedCrit = tier >= 2 }], Untested = true };
                break;
            case AssaultMark:
                cast = cast with
                {
                    Hits = [Direct()],
                    Opens = tier >= 1 ? [new("AssaultMark", AuraSide.Owner, 0, 5_000, new AuraEffect { AttackPoints = 20 })] : [],
                    Untested = true,
                };
                break;
            case Root:
                cast = cast with { Hits = [Direct()], Untested = true };
                break;
        }

        // Heals and the rest: their delay, no damage.
        return cast with { Pressed = cast.Hits.Length > 0, NotModelledPicks = [.. _stats.CountedPicks(id).Intersect(NotModelledSpecs.GetValueOrDefault(id, []))] };

        double N(string key) => skill.At(key, level);
        bool Has(int spec) => _stats.Has(id, spec);
        // A pressed skill's hit: Power Shards ("shards") take their part of its main hit, not of its extra hits (30 Nov 2026).
        HitPart Direct(double g = 1) => new(HitForm.Direct, N("flat"), N("pct"), g, K: _stats.Factors.GetValueOrDefault("shards", 1));
        DotSpec DotOf(int ticks) => new(N("dotFlat") / baseTicks, N("dotPct") / baseTicks, ticks);    // a tick: total ÷ base ticks
    }

    // A chain child's chance after its parent: a measured one or the asset's. Discharge's measured 57 % has Earth's
    // Retribution's specialization 2 (+20 %) in it, so without it the kit takes 0.20 off [A].
    private double OfferChance(int id, RotationChain chain)
    {
        if (id != Discharge)
            return _stats.OfferChances.GetValueOrDefault(id, chain.Chance);

        var spec2 = _stats.Has(EarthsRetribution, 2) ? 0.20 : 0;
        return Math.Clamp(_stats.OfferChances.TryGetValue(id, out var measured) ? measured - 0.20 + spec2 : chain.Chance + spec2, 0, 1);
    }

    private IReadOnlyList<ProcSpec> BuildProcs()
    {
        var grace = RotationData.Skill(EmpyreanLordsGrace)!;
        var aura = RotationData.Skill(NobleAura)!;
        int graceLevel = _stats.Level(EmpyreanLordsGrace), auraLevel = _stats.Level(NobleAura);
        List<ProcSpec> procs =
        [
            // Empyrean Lord's Grace: the first pressed hit 1 s after its last, landing 100 ms later [F, H]; its factor on the
            // whole hit, extra hits too.
            new("elg", 1_000, 100, 1, null, new HitPart(HitForm.Direct, grace.At("flat", graceLevel), grace.At("pct", graceLevel),
                G: _stats.Factors.GetValueOrDefault("elg", 1), Group: GraceGroup)),
            // Noble Aura's strike while it's out: 1.95 s apart (950 ms at tier 4: the tooltip's -1 s [A]), 250 ms later, no
            // extra hits [F, H].
            new("noble-aura", _stats.Tier(NobleAura) >= 4 ? 950 : 1_950, 250, 1, "NA", new HitPart(HitForm.Direct, aura.At("flat", auraLevel),
                aura.At("pct", auraLevel), K: _stats.Factors.GetValueOrDefault("noble-aura", 1), Extras: 0, Group: NobleAuraGroup)),
        ];
        // The Theostone: its rate of every pressed hit, at the hit, a flat value with a full cut [F]; the rate [R].
        if (_stats.TheostoneRate > 0)
            procs.Add(new("theostone", 0, 0, _stats.TheostoneRate, null, new HitPart(HitForm.Flat, _stats.TheostoneDamage, 0, Group: "theostone")));
        return procs;
    }

    private static double EarthsGraceAt(int level) => RotationData.Skill(EarthsGrace)!.At("critDamagePct", level) / 100;
}
