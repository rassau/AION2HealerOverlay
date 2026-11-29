using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Cloris.Aion2Flow.SceneRuntime.Model;

namespace Cloris.Aion2Flow.Services.Rotation;

// The rotation explorer's skill numbers: Assets/rotation-skills.json, written by tools/make-rotation-skills.py (outside the
// repository, like update-skill-specializations.py) from skill-levels.json, the damage research of 14-20 Nov 2026 and the
// hand table of other classes' buffs and debuffs. Keyed by base skill id; any id of a skill finds it.
public static class RotationData
{
    private static readonly Lazy<RotationDataFile> s_file = new(Load);

    public static IReadOnlyDictionary<int, RotationSkill> Skills => s_file.Value.Skills;

    public static IReadOnlyDictionary<string, RotationBuff> Buffs => s_file.Value.Buffs;

    public static RotationSkill? Skill(int skillCode) => s_file.Value.Skills.GetValueOrDefault(skillCode / 10_000 * 10_000);

    // A new link's delay: the pair's measured median where it was seen 3 times or more (and how often), else the gap
    // measured after the parent plus the child's lead-in (Bolt's charge).
    public static (int Ms, int? MeasuredTimes) DefaultDelay(int parentSkillId, int childSkillId)
    {
        int parent = parentSkillId / 10_000 * 10_000, child = childSkillId / 10_000 * 10_000;
        foreach (var pair in s_file.Value.Pairs)
        {
            if (pair.From == parent && pair.To == child)
                return (pair.Ms, pair.N);
        }

        return ((Skill(parent)?.GapMs ?? RotationSkill.DefaultGapMs) + (Skill(child)?.LeadInMs ?? 0), null);
    }

    // A number per level: one value for every level, or one per level from 1 (a level past them takes the nearest).
    internal static double At(double[] values, int level) => values is [var only] ? only : values[Math.Clamp(level, 1, values.Length) - 1];

    private static RotationDataFile Load()
    {
        using var stream = typeof(RotationData).Assembly.GetManifestResourceStream("rotation-skills.json")
            ?? throw new InvalidOperationException("rotation-skills.json is missing from the program.");
        return JsonSerializer.Deserialize(stream, RotationJsonContext.Default.RotationDataFile)
            ?? throw new InvalidOperationException("rotation-skills.json is empty.");
    }
}

// The file's records have setters, not init: the source-generated reader sets init properties through a constructor, so a
// field the file leaves out would lose its default.
public sealed record RotationDataFile
{
    public Dictionary<int, RotationSkill> Skills { get; set; } = [];
    public RotationPair[] Pairs { get; set; } = [];
    public Dictionary<string, RotationBuff> Buffs { get; set; } = [];
}

// One skill's numbers per level (one value for all levels, or one per level): "flat" and "pct" (a direct hit), "dotFlat"
// and "dotPct" (the DoT's total over "dotForS", a tick every "dotEveryS"), "forS", "cooldownS", "mp" (unused), "stagger",
// and the buff numbers the kit reads ("attackPct", "pveBoostPct", "critDamagePct", "toleranceDownPct").
public sealed record RotationSkill
{
    // The gap after a skill nobody measured [A].
    public const int DefaultGapMs = 900;

    public string Name { get; set; } = "";
    public CharacterClass Class { get; set; }
    public RotationSkillKind Kind { get; set; }
    public int Max { get; set; }
    public Dictionary<string, double[]> N { get; set; } = [];
    public RotationChain? Chain { get; set; }
    public RotationFit? Fit { get; set; }
    // The research's measured fluent gap after this skill, hit to hit (model.md 3.2), and the time before its own hit.
    public int GapMs { get; set; } = DefaultGapMs;
    public int LeadInMs { get; set; }

    public bool Has(string key) => N.ContainsKey(key);

    public double At(string key, int level) => RotationData.At(N[key], level);
}

public enum RotationSkillKind { Active, Stigma, Passive, Chain }

// When a skill can be cast besides its cooldown: offered by another skill's cast (with a chance, within a window after
// it, cleared by casts in between unless kept), while a window of the user's is on the target (with a grace after it
// ends), or on a staggered target.
public sealed record RotationChain
{
    public int? After { get; set; }
    public double Chance { get; set; } = 1;
    public double FromMs { get; set; }
    public double ToMs { get; set; } = double.PositiveInfinity;
    public bool KeptByCasts { get; set; }
    public string? NeedsTargetAura { get; set; }
    public double GraceMs { get; set; }
    public bool NeedsStagger { get; set; }
}

// A chain skill without a tooltip, fitted on the 14 Nov dummy hits at its parent's level: it takes its parent's level (its
// numbers per level are in n, the flat following the parent's [A]). The file's other fit numbers are the generator's.
public sealed record RotationFit
{
    public int Parent { get; set; }
}

// Two skills' measured gap, hit to hit, and how often it was seen.
public sealed record RotationPair
{
    public int From { get; set; }
    public int To { get; set; }
    public int Ms { get; set; }
    public int N { get; set; }
}

// Another player's buff on the user (Owner) or debuff on the target, as the palette's second and third tabs offer it.
public sealed record RotationBuff
{
    public int Giver { get; set; }                      // its skill: name, icon and hover text come from there
    public CharacterClass Class { get; set; }
    public AuraSide Side { get; set; }
    public RotationEffect[] Effects { get; set; } = [];
    public double[]? ForS { get; set; }                 // null: until a Remove node (auras like Light of Protection)
    public double[] CooldownS { get; set; } = [0];
    public string? Group { get; set; }                  // of a group only the highest rank counts
    public double[] Rank { get; set; } = [0];
    public string[] SuppressedBy { get; set; } = [];    // window keys or groups that switch it off while they're on
    public string[] NotReceivedWhile { get; set; } = [];
    public string? Condition { get; set; }              // "on the Templar's Block": shown, not simulated
}

// One effect of another player's buff in % as the tooltip writes it, from a level on (a stigma tier's).
public sealed record RotationEffect
{
    public RotationStat Stat { get; set; }
    public double[] Value { get; set; } = [0];
    public int FromLevel { get; set; }
    public string? Note { get; set; }                   // NotModelled: what it is ("Combat Speed +20 %")
}

public enum RotationStat { Attack, Bracket, CutFactor, Defense, CritDamage, Double, Perfect, Cooldown, NotModelled }

public enum AuraSide { Owner, Target }

public static class RotationBuffs
{
    // Another player's buff or debuff at its giver's level as one window's effect. A Defense cut changes nothing (D5):
    // it only carries its note, which the simulation flags against a target with a cut.
    public static AuraEffect Resolve(string key, int level)
    {
        var buff = RotationData.Buffs[key];
        var effect = new AuraEffect { Group = buff.Group, Rank = RotationData.At(buff.Rank, level), SuppressedBy = buff.SuppressedBy };
        foreach (var part in buff.Effects)
        {
            if (level < part.FromLevel)
                continue;

            var value = RotationData.At(part.Value, level);
            effect = part.Stat switch
            {
                RotationStat.Attack => effect with { AttackPoints = effect.AttackPoints + value },
                RotationStat.Bracket => effect with { Bracket = effect.Bracket + value / 100 },
                RotationStat.CutFactor => effect with { CutFactor = effect.CutFactor * value },
                RotationStat.Defense => effect with { NotModelled = string.Create(CultureInfo.InvariantCulture, $"Defense −{value} %") },
                RotationStat.CritDamage => effect with { CritDamage = effect.CritDamage + value / 100 },
                RotationStat.Double => effect with { SmitePoints = effect.SmitePoints + value / 100 },
                RotationStat.Perfect => effect with { PerfectPoints = effect.PerfectPoints + value / 100 },
                RotationStat.Cooldown => effect with { CooldownCut = effect.CooldownCut + value / 100 },
                RotationStat.NotModelled => effect with { NotModelled = part.Note },
                _ => effect,
            };
        }

        return effect;
    }
}

// The saved trees never go into this context (they keep their own file's names).
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true)]
[JsonSerializable(typeof(RotationDataFile))]
internal sealed partial class RotationJsonContext : JsonSerializerContext;
