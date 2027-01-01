using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Cloris.Aion2Flow.Presentation;
using Cloris.Aion2Flow.ViewModels;

namespace Cloris.Aion2Flow.Views;

// How a SkillTip shows on hover, like the Buffs tab's: the name, what the skill does, the caster's specializations, what
// the rotation explorer expects of it with its warnings (orange, the plane's "!") and problems (red, a broken rule), and
// the note on the levels the numbers are for (faded). Registered for the whole app (see App.Initialize), so any
// ToolTip.Tip bound to a SkillTip shows this way. It takes SkillTips only: a typed FuncDataTemplate<SkillTip> also takes
// null, and as the app's template it then filled empty content areas while the main window opened, with nothing to show
// (a crash).
internal static class SkillTipTemplate
{
    private static readonly IBrush Warning = new ImmutableSolidColorBrush(Color.Parse("#F0A86E")), Problem = new ImmutableSolidColorBrush(Color.Parse("#F07C82"));

    public static FuncDataTemplate Create() => new(static data => data is SkillTip, static (data, _) => Build((SkillTip)data!));

    private static StackPanel Build(SkillTip tip)
    {
        var panel = new StackPanel { MaxWidth = 380, Spacing = 4 };
        AppFont.SetFits(panel, 0);
        panel.Children.Add(new TextBlock { Text = tip.Name, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap });
        foreach (var (text, opacity, brush) in new (string?, double, IBrush?)[]
            { (tip.Effect, 1, null), (tip.Specializations, 1, null), (tip.Expected, 1, null), (tip.Warnings, 1, Warning), (tip.Problems, 1, Problem), (tip.EffectNote, 0.65, null) })
        {
            if (string.IsNullOrEmpty(text))
                continue;

            var line = new TextBlock { Text = text, Opacity = opacity, TextWrapping = TextWrapping.Wrap };
            if (brush is not null)
                line.Foreground = brush;
            panel.Children.Add(line);
        }

        return panel;
    }
}
