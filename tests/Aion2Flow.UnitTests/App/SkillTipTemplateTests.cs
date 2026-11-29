using Avalonia.Controls;
using Avalonia.Media;
using Cloris.Aion2Flow.ViewModels;
using Cloris.Aion2Flow.Views;

namespace Cloris.Aion2Flow.Tests.App;

[Collection(AvaloniaTestCollection.Name)]
public sealed class SkillTipTemplateTests
{
    // The template is the app's for every SkillTip, so it must take nothing else: an empty content area looking for a
    // template (the main window has some while it opens) must not get it.
    [Fact]
    public void The_Tip_Template_Takes_Skill_Tips_Only()
    {
        AvaloniaTestHost.Run(() =>
        {
            var template = SkillTipTemplate.Create();
            Assert.False(template.Match(null));
            Assert.False(template.Match("Light of Regeneration"));

            var tip = new SkillTip("Light of Regeneration", "Restores HP every 2s.", "Numbers for skill level 17.", null);
            Assert.True(template.Match(tip));
            var panel = Assert.IsType<StackPanel>(template.Build(tip));
            Assert.Equal(["Light of Regeneration", "Restores HP every 2s.", "Numbers for skill level 17."], panel.Children.OfType<TextBlock>().Select(static text => text.Text));
        });
    }

    // The rotation explorer's expected damage shows after the specializations and before the faded note on the levels.
    [Fact]
    public void The_Expected_Damage_Shows_Between_The_Specializations_And_The_Note()
    {
        AvaloniaTestHost.Run(() =>
        {
            var tip = new SkillTip("Chain of Torment", "Deals damage over time.", "Numbers for skill level 16.", "Specialization 2: lasts 3s longer.",
                Expected: "Against Training dummy, no buffs: 9,610 a cast");
            var panel = Assert.IsType<StackPanel>(SkillTipTemplate.Create().Build(tip));
            var texts = panel.Children.OfType<TextBlock>().ToArray();
            Assert.Equal(["Chain of Torment", "Deals damage over time.", "Specialization 2: lasts 3s longer.", "Against Training dummy, no buffs: 9,610 a cast",
                "Numbers for skill level 16."], texts.Select(static text => text.Text));
            Assert.Equal([1d, 1d, 1d, 1d, 0.65], texts.Select(static text => text.Opacity));
        });
    }

    // After what's expected, what may make a number off in orange, then what doesn't happen or breaks a rule in red, both
    // before the faded note.
    [Fact]
    public void Warnings_Show_Orange_And_Problems_Red_After_The_Expected_Damage()
    {
        AvaloniaTestHost.Run(() =>
        {
            var tip = new SkillTip("Condemnation", null, "Numbers for skill level 16.", null, Expected: "Cast at 4.4 s after the root",
                Warnings: "Combat Speed +20 %: not modelled yet, counted as no change", Problems: "Left out here: Condemnation needs Chain of Torment on the target; no damage, no time");
            var texts = Assert.IsType<StackPanel>(SkillTipTemplate.Create().Build(tip)).Children.OfType<TextBlock>().ToArray();
            Assert.Equal(["Condemnation", tip.Expected, tip.Warnings, tip.Problems, tip.EffectNote], texts.Select(static text => text.Text));
            Assert.Equal([Color.Parse("#F0A86E"), Color.Parse("#F07C82")], texts[2..4].Select(static text => Assert.IsAssignableFrom<ISolidColorBrush>(text.Foreground).Color));
            Assert.Equal(0.65, texts[^1].Opacity);
        });
    }
}
