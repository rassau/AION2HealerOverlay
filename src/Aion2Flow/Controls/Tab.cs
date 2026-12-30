using Avalonia.Controls.Primitives;

namespace Cloris.Aion2Flow.Controls;

// One of a row of tabs, one of which is always chosen: a click on that one leaves it so. A view model can't put it right
// afterwards, as a binding doesn't pass on a value that's still the same.
public sealed class Tab : ToggleButton
{
    protected override Type StyleKeyOverride => typeof(ToggleButton);

    protected override void Toggle()
    {
        if (IsChecked != true)
            base.Toggle();
    }
}
