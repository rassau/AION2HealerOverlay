using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Cloris.Aion2Flow.Assets.Icons;
using Cloris.Aion2Flow.Services.Audio;
using Cloris.Aion2Flow.Services.Logging;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.ViewModels;

namespace Cloris.Aion2Flow.Views;

// Rows of the settings window filled into a menu, each with what brings it up to date (Refresh): toggles, submenus and
// sliders.
internal class SettingsRows(SettingsFlyoutViewModel vm, ItemCollection items)
{
    private readonly List<Action> _refreshes = [];

    protected SettingsFlyoutViewModel Vm { get; } = vm;

    protected ItemCollection Items { get; } = items;

    public void Refresh()
    {
        foreach (var refresh in _refreshes)
            refresh();
    }

    // A row and what keeps it up to date.
    public void Add(MenuItem item, Action refresh)
    {
        Items.Add(item);
        _refreshes.Add(refresh);
    }

    // A row's hover text: by default its label key + "Tip", none where the resources have no such text. The rows are built
    // anew with the language, so it follows.
    public void Tip(Control row, string key)
    {
        if (Vm.Localization[key] is { Length: > 0 } text)
            ToolTip.SetTip(row, text);
    }

    // tip: the hover text's key, when not the label key + "Tip".
    public MenuItem Toggle(string labelKey, Action toggle, Func<string> value, Func<bool> isChecked, string? tip = null)
    {
        var item = Toggle(toggle);
        Tip(item, tip ?? labelKey + "Tip");
        Add(item, () => SettingsFlyoutView.RefreshToggleMenuItem(item, Vm.Localization[labelKey], value(), isChecked()));
        return item;
    }

    // enabled: whether it takes clicks, where another setting decides; faded otherwise, as a frame's settings while the
    // frame is off, its hover text still showing.
    public MenuItem OnOff(string labelKey, Func<bool> get, Action<bool> set, Func<bool>? enabled = null)
    {
        var item = Toggle(labelKey, () => set(!get()), () => OnOffText(get()), get);
        if (enabled is not null)
        {
            ToolTip.SetShowOnDisabled(item, true);
            _refreshes.Add(() => (item.IsEnabled, item.Opacity) = enabled() ? (true, 1d) : (false, 0.4));
        }

        return item;
    }

    // tip: the hover text's key, when not the label key + "Tip".
    public MenuItem ShowHide(string labelKey, Func<bool> get, Action<bool> set, string? tip = null) => Toggle(labelKey, () => set(!get()), () => ShowHideText(get()), get, tip);

    // live: the setting follows the slider while it moves (saved once it's let go); otherwise it's set once let go. text: how
    // the value reads, when not as itself with the unit. tip: the hover text's key, when not the label key + "Tip".
    public void Slider(string labelKey, Func<int> get, Action<int> set, int min = 10, int max = 100, int step = 5, string unit = "%", bool live = true,
        Func<int, string>? text = null, string? tip = null)
    {
        var (row, label, slider) = SliderRow(Vm, Items, set, min, max, step, unit, live, text);
        Tip(row, tip ?? labelKey + "Tip");
        _refreshes.Add(() =>
        {
            label.Text = Vm.Localization[labelKey];
            slider.Value = get();
        });
    }

    // A frame's size and opacity (the Visuals). The opacity shares the meter's label, but fades the whole frame.
    public void Visuals(Func<int> scale, Action<int> setScale, Func<int> opacity, Action<int> setOpacity)
    {
        Slider("Settings_Visuals_Scale", scale, setScale, min: 50, max: 200);
        Slider("Settings_OverlayOpacity", opacity, setOpacity, min: 20, tip: "Settings_FrameOpacityTip");
    }

    // "Clickable without focus": every frame's by name (the General tab), or a frame's alone with its "Title line always
    // clickable" below.
    public void Clickable(params string[] frames)
    {
        _refreshes.Add(new ClickableFramesMenu(Vm, Items, frames, named: frames.Length > 1).Refresh);
        if (frames is [var frame])
            OnOff("Settings_TitleClickable", () => Vm.IsTitleClickable(frame), _ => Vm.ToggleTitleClickable(frame));
    }

    // Where a part of a frame's rows goes (the group frame's and the pet farming frame's arrow and distance): a click goes
    // left, right, off, and round again.
    public MenuItem SideToggle(string labelKey, Func<GroupFrameSide> get, Action<GroupFrameSide> set, string? tip = null) =>
        Toggle(labelKey, () => set(get() switch
        {
            GroupFrameSide.Left => GroupFrameSide.Right,
            GroupFrameSide.Right => GroupFrameSide.Off,
            _ => GroupFrameSide.Left,
        }), () => SideText(get()), static () => false, tip);

    // The direction arrows and distances of every frame (the General tab and the group frame's): a click goes through Auto
    // (shown for Clerics and Chanters), On and Off, ticked as it applies now.
    public MenuItem DirectionArrows() => Toggle("Settings_DirectionArrows", () => Vm.DirectionArrows = NextAuto(Vm.DirectionArrows),
        () => Vm.DirectionArrows == AggroColumnMode.Auto ? Vm.Localization["Settings_MainMetricVisibility_Auto"] : OnOffText(Vm.ShowDirectionArrows),
        () => Vm.ShowDirectionArrows);

    // Whether a frame has the server behind its players' names: a click goes through As in General (at first), On and Off, ticked as it
    // applies now.
    public MenuItem ServerNames(string frame)
    {
        AggroColumnMode Own() => Vm.ServerNamesByFrame.GetValueOrDefault(frame);
        return Toggle("Settings_PlayerShortServerName", () => Vm.ServerNamesByFrame = new Dictionary<string, AggroColumnMode>(Vm.ServerNamesByFrame) { [frame] = NextAuto(Own()) },
            () => Own() == AggroColumnMode.Auto ? Vm.Localization["Settings_PlayerShortServerName_General"] : OnOffText(Own() == AggroColumnMode.Show),
            () => Vm.PlayerNames.ShowsServerNames(frame), tip: "Settings_PlayerShortServerName_FrameTip");
    }

    // Auto, Show, Hide and round again (the direction arrows', the map's switch, the World bosses frame's map, the frames' servers).
    internal static AggroColumnMode NextAuto(AggroColumnMode mode) => mode switch
    {
        AggroColumnMode.Auto => AggroColumnMode.Show,
        AggroColumnMode.Show => AggroColumnMode.Hide,
        _ => AggroColumnMode.Auto,
    };

    // An alert's sound (the boss alert's, the pet farming frame's, the Hidden Cubes'): the built-in chime, knock, blip, triple
    // blip, pling and two sonars, the user's own sounds, each with a button to export it, and a row to add one from a file,
    // which then becomes this alert's. A click picks a sound and plays it. The list is built anew only when the user's sounds
    // change, as picking one leaves it open. tip: the hover text's key, when not the label key + "Tip".
    public MenuItem SoundList(string labelKey, Func<string?> get, Action<string?> set, Action play, string? tip = null)
    {
        var list = Row();
        Tip(list, tip ?? labelKey + "Tip");
        string[]? shown = null;
        Add(list, () =>
        {
            SettingsFlyoutView.SetRowHeader(list, Vm.Localization[labelKey], SoundName(get()));
            if (shown is null || !shown.SequenceEqual(Vm.GroupFrameAlertSounds))
            {
                shown = [.. Vm.GroupFrameAlertSounds];
                list.Items.Clear();
                foreach (var name in (string[])[string.Empty, AlertSounds.KnockName, AlertSounds.BlipName, AlertSounds.BlipTripleName, AlertSounds.PlingName,
                             AlertSounds.SonarName, AlertSounds.SonarDirtyName, .. shown])
                    list.Items.Add(Sound(name));
                var add = new MenuItem { Header = Vm.Localization["Settings_GroupFrame_AlertAdd"] };
                add.Classes.AddRange(["FlyoutMenuItem", "SettingsOptionItem"]);
                Tip(add, "Settings_GroupFrame_AlertAddTip");
                // The editor, over the settings window; what it saves becomes this alert's sound.
                add.Click += (sender, e) =>
                {
                    e.Handled = true;
                    AlertSoundEditorWindow.Open(Vm, (sender as Control)?.FindLogicalAncestorOfType<Window>(), added => set(added));
                };
                list.Items.Add(add);
            }

            SettingsFlyoutView.RefreshTaggedMenuCheckmarks<string>(list, name => name == (get() ?? string.Empty));
        });
        return list;

        // A sound to pick, the chime by the empty name. The built-in ones ship with the overlay, so only the user's own have
        // an export button.
        MenuItem Sound(string name)
        {
            var text = new TextBlock { Text = SoundName(name), TextTrimming = TextTrimming.CharacterEllipsis };
            text.Classes.Add("SettingsRowLabel");
            var header = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { text } };
            if (!AlertSounds.IsBuiltIn(name))
            {
                var glyph = new Avalonia.Controls.Shapes.Path { Data = IconGeometries.Download };
                glyph.Classes.AddRange(["Glyph", "GlyphSm"]);
                var export = new Button { Content = glyph, Tag = name };
                export.Classes.Add("FlyoutInlineButton");
                ToolTip.SetTip(export, Vm.Localization["Settings_GroupFrame_AlertExport"]);
                export.Click += ExportClicked;
                Grid.SetColumn(export, 1);
                header.Children.Add(export);
            }

            var item = new MenuItem { Header = header, Tag = name, StaysOpenOnClick = true };
            item.Classes.AddRange(["FlyoutMenuItem", "SettingsOptionItem"]);
            item.Click += (_, e) =>
            {
                set(name.Length > 0 ? name : null);
                play();
                e.Handled = true;
            };
            return item;
        }
    }

    protected string SideText(GroupFrameSide side) => Vm.Localization[side switch
    {
        GroupFrameSide.Left => "Settings_GroupFrame_ShieldBar_Left",
        GroupFrameSide.Off => "Settings_SkillMonitor_Off",
        _ => "Settings_GroupFrame_ShieldBar_Right",
    }];

    // A sound by its name: the built-in ones (the chime null or empty) by their texts, the user's own as they're called.
    private string SoundName(string? name) => name switch
    {
        null or "" => Vm.Localization["Settings_GroupFrame_AlertChime"],
        AlertSounds.KnockName => Vm.Localization["Settings_GroupFrame_AlertKnock"],
        AlertSounds.BlipName => Vm.Localization["Settings_GroupFrame_AlertBlip"],
        AlertSounds.BlipTripleName => Vm.Localization["Settings_GroupFrame_AlertBlipTriple"],
        AlertSounds.PlingName => Vm.Localization["Settings_GroupFrame_AlertPling"],
        AlertSounds.SonarName => Vm.Localization["Settings_GroupFrame_AlertSonar"],
        AlertSounds.SonarDirtyName => Vm.Localization["Settings_GroupFrame_AlertSonarDirty"],
        _ => name,
    };

    // A copy of a sound of the user's where they pick, to pass on: whoever gets it adds it with "Add from file…".
    private async void ExportClicked(object? sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (sender is not Button { Tag: string name } button || button.FindLogicalAncestorOfType<Window>() is not { } owner)
            return;

        try
        {
            using var file = await owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = Vm.Localization["Settings_GroupFrame_AlertExport"],
                SuggestedFileName = name + ".wav",
                DefaultExtension = "wav",
                FileTypeChoices = [new FilePickerFileType(Vm.Localization["Settings_GroupFrame_AlertFileType"]) { Patterns = ["*.wav"] }],
                ShowOverwritePrompt = true
            });
            if (file is null)
                return;

            await using var target = await file.OpenWriteAsync();
            if (target.CanSeek)
                target.SetLength(0);
            await using var source = File.OpenRead(Vm.AlertSounds.PathOf(name));
            await source.CopyToAsync(target);
        }
        catch (Exception ex)
        {
            AppLog.Write(AppLogLevel.Warning, $"Exporting the alert sound '{name}' failed: {ex}");
        }
    }

    protected string OnOffText(bool on) => Vm.Localization[on ? "Settings_SkillMonitor_On" : "Settings_SkillMonitor_Off"];

    protected string ShowHideText(bool shown) => Vm.Localization[shown ? "Settings_MainMetricVisibility_Show" : "Settings_MainMetricVisibility_Hide"];

    // Labels and ticks come from Refresh.
    internal static MenuItem Toggle(Action toggle) =>
        SettingsFlyoutView.CreateToggleMenuItem(string.Empty, string.Empty, false, (_, e) =>
        {
            toggle();
            e.Handled = true;
        });

    // A row to click, or with a submenu of its own; its header comes from Refresh.
    internal static MenuItem Row()
    {
        var item = new MenuItem();
        item.Classes.AddRange(["FlyoutMenuItem", "FlyoutPanelRow", "SettingsRowItem"]);
        return item;
    }

    // A slider row: the label, the slider and its value; the label and the slider's place are left to the caller's
    // Refresh (which changes only those, so a drag goes on undisturbed). The settings are saved once it's let go, like
    // the other sliders.
    internal static (MenuItem Row, TextBlock Label, Slider Slider) SliderRow(SettingsFlyoutViewModel vm, ItemCollection items, Action<int> set, int min, int max, int step, string unit = "%", bool live = true,
        Func<int, string>? text = null)
    {
        var label = new TextBlock();
        label.Classes.Add("SettingsRowLabel");
        var slider = new Slider { Minimum = min, Maximum = max, TickFrequency = step, IsSnapToTickEnabled = true };
        slider.Classes.Add("SettingsScaleSlider");
        Grid.SetColumn(slider, 1);
        var value = new TextBlock();
        value.Classes.Add("SettingsScaleValue");
        Grid.SetColumn(value, 2);
        int Value() => (int)Math.Round(slider.Value);
        void LetGo()
        {
            if (!live)
                set(Value());
            vm.SaveOverlayOpacity();
        }

        string Text() => text?.Invoke(Value()) ?? $"{Value()}{unit}";
        value.Text = Text();
        slider.ValueChanged += (_, _) =>
        {
            value.Text = Text();
            if (live)
                set(Value());
        };
        OnLetGo(slider, LetGo);
        var row = new MenuItem
        {
            Header = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"), ColumnSpacing = 10, Children = { label, slider, value } },
            StaysOpenOnClick = true,
        };
        row.Classes.AddRange(["FlyoutMenuItem", "FlyoutPanelRow", "SettingsRowItem"]);
        items.Add(row);
        return (row, label, slider);
    }

    // A slider let go: the mouse released (the thumb handles that itself) or a key that moved it (the map frame's zoom and
    // stretch too).
    internal static void OnLetGo(Slider slider, Action letGo)
    {
        slider.AddHandler(InputElement.PointerReleasedEvent, (_, _) => letGo(), RoutingStrategies.Bubble, handledEventsToo: true);
        slider.KeyUp += (_, _) => letGo();
    }
}
