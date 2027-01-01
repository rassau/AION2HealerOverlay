using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Cloris.Aion2Flow.Presentation;

namespace Cloris.Aion2Flow.Views;

// A flyout on an overlay card: a message (the history's), a box to type a short text in (a history entry's name, a
// twin snapshot's note), or a question with its answers (the rotation explorer's export and import).
internal static class CardFlyout
{
    // The question with a button per answer, the first focused (Enter takes it): the answer's index, or -1 when Esc or a
    // click elsewhere shuts the card.
    public static Task<int> Ask(Control anchor, string question, params string[] answers)
    {
        var chosen = -1;
        var asked = new TaskCompletionSource<int>();
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        // As wide as its buttons need: three German ones are wider than the text may be.
        var card = new StackPanel { Spacing = 8, Children = { new TextBlock { Text = question, TextWrapping = TextWrapping.Wrap, MaxWidth = AppFont.Fitted(320), HorizontalAlignment = HorizontalAlignment.Left }, buttons } };
        var flyout = Create(card);
        for (var i = 0; i < answers.Length; i++)
        {
            var answer = i;
            var button = new Button { Classes = { "SettingsUpdateButton" }, Content = answers[i] };
            button.Click += (_, _) =>
            {
                chosen = answer;
                flyout.Hide();
            };
            buttons.Children.Add(button);
        }

        card.AddHandler(InputElement.KeyDownEvent, (_, args) =>
        {
            if (args.Key != Key.Escape)
                return;

            args.Handled = true;
            flyout.Hide();
        }, RoutingStrategies.Tunnel);
        flyout.Opened += (_, _) => buttons.Children[0].Focus();
        flyout.Closed += (_, _) => asked.TrySetResult(chosen);
        flyout.ShowAt(anchor);
        return asked.Task;
    }

    public static Flyout Create(Control content, PlacementMode placement = PlacementMode.BottomEdgeAlignedLeft)
    {
        var card = new Border
        {
            Child = content,
            Padding = new Thickness(8)
        };
        card.Classes.Add("SettingsCard");
        AppFont.SetFits(card, 16);
        AppFont.SetFits(content, 0);
        return new Flyout
        {
            Content = card,
            Placement = placement
        };
    }

    // Enter, or clicking elsewhere, keeps the text (keep gets it when it changed); only Escape drops it.
    public static Flyout EditText(Control anchor, string? text, int maxLength, Action<string?> keep, double minWidth = 228,
        PlacementMode placement = PlacementMode.BottomEdgeAlignedLeft)
    {
        var textBox = new TextBox
        {
            Text = text,
            MinWidth = minWidth,
            MaxLength = maxLength
        };
        var flyout = Create(textBox, placement);
        var cancelled = false;
        textBox.AddHandler(InputElement.KeyDownEvent, (_, args) =>
        {
            if (args.Key is not (Key.Enter or Key.Escape))
                return;

            cancelled = args.Key == Key.Escape;
            args.Handled = true;
            flyout.Hide();
        }, RoutingStrategies.Tunnel);
        flyout.Opened += (_, _) =>
        {
            textBox.Focus();
            textBox.SelectAll();
        };
        flyout.Closed += (_, _) =>
        {
            if (!cancelled && textBox.Text != text)
                keep(textBox.Text);
        };
        flyout.ShowAt(anchor);
        return flyout;
    }
}
