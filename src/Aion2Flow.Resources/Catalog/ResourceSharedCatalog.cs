namespace Cloris.Aion2Flow.Resources.Catalog;

public sealed class ResourceSharedCatalog(
    SkillDefinitionCatalog skillDefinitions,
    IReadOnlyDictionary<int, SkillBaseProjection> skillBaseProjections,
    IReadOnlyDictionary<uint, int> effectSkillIds,
    SkillSemanticRuntimeIndex skillSemanticRuntimeIndex,
    IReadOnlyDictionary<int, NpcDefinition> npcDefinitions)
{
    public SkillDefinitionCatalog SkillDefinitions { get; } = skillDefinitions;
    public IReadOnlyDictionary<int, SkillBaseProjection> SkillBaseProjections { get; } = skillBaseProjections;
    public IReadOnlyDictionary<uint, int> EffectSkillIds { get; } = effectSkillIds;
    public SkillSemanticRuntimeIndex SkillSemanticRuntimeIndex { get; } = skillSemanticRuntimeIndex;
    public IReadOnlyDictionary<int, NpcDefinition> NpcDefinitions { get; } = npcDefinitions;

    // The skill a code's row, name and picture are of: the data's base skill; for a variant of a class skill the data
    // doesn't know yet (the game's updates add some) its family's skill, the code with its last four digits at 0, as for
    // 98 % of the variants it does know; else the code itself, also in the xx00 families (basic attacks, dodge and the
    // like), which are no one skill's.
    public int ResolveBaseSkillId(int skillCode)
    {
        if (skillCode <= 0)
            return 0;

        if (SkillBaseProjections.TryGetValue(skillCode, out var projection) && projection.BaseSkillId > 0)
            return projection.BaseSkillId;

        var family = skillCode / 10_000 * 10_000;
        return skillCode is >= 11_000_000 and < 20_000_000 && family % 1_000_000 != 0 &&
               !SkillDefinitions.Contains(skillCode) && SkillDefinitions.Contains(family) && ReadsAsVariant(skillCode)
            ? ResolveBaseSkillId(family)
            : skillCode;
    }

    // Auras also carry effects of the monsters' skills, whose numbers read like class skills' codes: 19804103 is effect 3 of
    // their 1980410, no Lightweight. A real code's last four digits are the specializations picked (up to three of 1 to 5,
    // smallest first) or a part's number (up to 10), then one more digit. An effect's seldom look so, and then the data
    // mostly knows its skill: 18030131, effect 1 of 1803013, no Bolt Crush (but effects hardly ever end in 0).
    private bool ReadsAsVariant(int skillCode)
    {
        var picks = skillCode % 10_000 / 10;
        var (first, second, third) = (picks / 100, picks / 10 % 10, picks % 10);
        return (picks <= 10 || first < second && second < third && third <= 5) &&
               (skillCode % 10 == 0 || !SkillDefinitions.Contains(skillCode / 10));
    }
}
