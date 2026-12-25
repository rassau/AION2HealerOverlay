using Cloris.Aion2Flow.Resources.Catalog;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.ViewModels;

namespace Cloris.Aion2Flow.Tests.Services;

public sealed class SkillEffectsTests
{
    // Every class skill of the nine classes, found by any of its ids and by the one the game data counts it under, which its
    // rows go by; numbers that change with the level read "level 1–max", and at every level each has its number.
    [Fact]
    public void Every_Skill_Has_Its_Text_With_Level_Ranges()
    {
        Assert.Equal(315, SkillEffects.Count);
        var light = SkillEffects.Get(17410031)!;
        Assert.Equal(25, light.MaxLevel);
        Assert.StartsWith("Increases PvE Damage Boost and PvE Damage Tolerance by 5.5–17.5% and PvP Damage Boost and PvP Damage Tolerance by 2.75–8.75%", light.Text);
        Assert.Contains("deals 499–6,163 (+294.8% Attack) Earth damage", SkillEffects.Get(17350000)!.Text);
        Assert.Contains("by 15.4–31% of Attack", SkillEffects.Get(17740000)!.Text);
        Assert.StartsWith("Deals 53–1,048 (+45.6% Attack) damage", SkillEffects.Get(19010350)!.Text);
        Assert.Contains("by 5.4–21%", SkillEffects.Get(18780001)!.Text);
        Assert.Null(SkillEffects.Get(2212001));
        Assert.Null(SkillEffects.Get(0));
        for (var id = 11_000_000; id < 20_000_000; id += 10_000)
        {
            if (SkillEffects.Get(id) is not { } effect)
                continue;
            Assert.DoesNotContain('{', effect.Text + string.Concat(Enumerable.Range(1, effect.MaxLevel).Select(effect.At)));
            Assert.DoesNotContain(",–", effect.Text);   // "by 20,–800": the sentence's comma taken for the number's
            Assert.Same(effect, SkillEffects.Get(ResourceCatalog.LoadShared().ResolveBaseSkillId(id)));
        }
    }

    // At one skill level (the caster's, from their digital twin) the numbers of that level; none past the known levels or
    // for a skill whose numbers don't change.
    [Fact]
    public void Numbers_At_One_Skill_Level()
    {
        var light = SkillEffects.Get(17410031)!;
        Assert.StartsWith("Increases PvE Damage Boost and PvE Damage Tolerance by 15.5% and PvP Damage Boost and PvP Damage Tolerance by 7.75%", light.At(21));
        Assert.StartsWith("Increases PvE Damage Boost and PvE Damage Tolerance by 5.5% and", light.At(1));
        Assert.Null(light.At(0));
        Assert.Null(light.At(26));
        Assert.Contains("Restores 1,051-1,156 HP", SkillEffects.Get(17100000)!.At(21));
        Assert.Null(SkillEffects.Get(17390000)!.At(5));
    }

    // A stigma's number covers the ones below it; an active skill's are the picked ones.
    [Fact]
    public void Specialization_Effects_Follow_The_Picks()
    {
        Assert.Equal([1, 2, 3], SkillSpecializations.EffectsOf(17410000, [3]).Select(static e => e.Number));
        Assert.Equal([3, 4], SkillSpecializations.EffectsOf(17070000, [3, 4]).Select(static e => e.Number));
        Assert.Equal("+10% Max HP", SkillSpecializations.EffectsOf(17410000, [3]).Last().Effect);
        Assert.Empty(SkillSpecializations.EffectsOf(11780000, [1]));
    }

    // Season 2's Tempest's Call, under Sprint Mantra's ids; its healing penalty went with the update of 23 Dec.
    [Fact]
    public void Tempests_Call_Has_Its_Own_Text()
    {
        var call = SkillEffects.Get(18160040)!;
        Assert.Equal(25, call.MaxLevel);
        Assert.Equal("Increases the caster's Attack by 10% for 10–22.5s.", call.Text);
        Assert.Equal("Increases the caster's Attack by 10% for 20s.", call.At(20));
        Assert.Equal(["+100 Accuracy", "+10% Perfect Chance", "+10% Weapon Damage Boost", "+10% additional Attack"], SkillSpecializations.EffectsOf(18160000, [4]).Select(static e => e.Effect));
    }

    // What the update of 23 Dec changed after the numbers were read (for the patch of 16 Dec): a last line, at a level and as
    // ranges alike, or in the text itself where the official notes give the number. Texts read for a later patch have it in
    // their numbers: then the line goes, and this test takes the new ones.
    [Fact]
    public void A_Later_Update_Stands_Below_The_Numbers()
    {
        const string Update = "\n\nUpdate of 23 Dec: +50% PvE damage, not yet in the numbers above.";
        var aura = SkillEffects.Get(17440000)!;
        Assert.Contains("Deals 1,068 (+97% Attack) Earth damage", aura.At(10));
        Assert.EndsWith(Update, aura.At(10));
        Assert.EndsWith(Update, aura.Text);
        Assert.Contains("Increases damage by 120% while Martial Spirit is active.", SkillEffects.Get(19200000)!.Text);
    }

    // Hovering a buff in the group frame: the text, which levels its numbers span, and the caster's specializations
    // where the id names them; a boss's debuff only has its name.
    [Fact]
    public void Group_Frame_Tooltip_Says_What_The_Aura_Does()
    {
        using var localization = new LocalizationService(new LanguageService());

        var (effect, note, specializations) = GroupFrameViewModel.DescribeAura(17410030, localization);
        Assert.StartsWith("Increases PvE Damage Boost", effect);
        Assert.Contains("25", note);
        Assert.Equal(3, specializations!.Split(Environment.NewLine).Length);
        Assert.Contains("+10% Max HP", specializations);

        Assert.Equal(2, GroupFrameViewModel.DescribeAura(17070340, localization).Specializations!.Split(Environment.NewLine).Length);
        // A part of the buff with a single digit before the last doesn't tell the picks for sure.
        Assert.Null(GroupFrameViewModel.DescribeAura(17410031, localization).Specializations);
        Assert.NotNull(GroupFrameViewModel.DescribeAura(17410031, localization).Effect);
        Assert.Equal((null, null, null), GroupFrameViewModel.DescribeAura(2212001, localization));

        // With the caster's level from their digital twin: the numbers at that level, and whose level it is; a level
        // past the known ones keeps the ranges.
        var (atLevel, levelNote, _) = GroupFrameViewModel.DescribeAura(17410030, localization, 21, "Healy");
        Assert.Contains("by 15.5% and", atLevel);
        Assert.Contains("21", levelNote);
        Assert.Contains("Healy", levelNote);
        Assert.Contains("by 5.5–17.5%", GroupFrameViewModel.DescribeAura(17410030, localization, 30, "Healy").Effect);

        // An effect named apart from its skill (Earth's Blessing, from the stigma Earth Punishment): whose effect it is and
        // the caster's specializations naming it (the stigma's 3: specializations 1 to 3 unlocked, as the game shows),
        // not the skill's damage.
        var (blessing, blessingNote, blessingSpecializations) = GroupFrameViewModel.DescribeAura(17400037, localization, auraName: "Earth's Blessing", skillName: "Earth Punishment");
        Assert.Contains("Earth Punishment", blessing);
        Assert.DoesNotContain("damage", blessing);
        Assert.Null(blessingNote);
        Assert.Equal(2, blessingSpecializations!.Split(Environment.NewLine).Length);
        Assert.Contains("+10% Double Chance to caster", blessingSpecializations);
        Assert.Contains("+10% Attack and Defense to caster", blessingSpecializations);
    }
}
