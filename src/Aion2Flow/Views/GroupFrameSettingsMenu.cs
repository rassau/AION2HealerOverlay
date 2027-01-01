using Avalonia.Controls;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.ViewModels;

namespace Cloris.Aion2Flow.Views;

// The group frame's settings by section: its tab in the settings window has them all, the Audio tab the alert, the Visuals
// tab its size and opacities.
[Flags]
internal enum GroupFrameRows
{
    Enable = 1,
    // Shields, deaths, the class icons, the names' servers, the direction arrows, the arrow's and the distance's sides and the distance marks.
    Display = 2,
    // Buffs and debuffs: where they go and which show.
    Auras = 4,
    // The boss alert: on or off, the sound, how loud, the quiet time, and a try.
    Alert = 8,
    // The frame's size and its other parts' opacities.
    Visuals = 16,
    Clickable = 32,
    // The loot bag: whether it warns, and the share of a boss the loot needs (also in the General tab).
    Loot = 64,
    // The buffs' and debuffs' opacity: last of Auras, or with Visuals' opacities when Auras isn't there.
    AuraOpacity = 128,
    // Whether the frame learns which debuffs a heal can take off, in the General tab (the user's wish); also part of Auras.
    LearnDebuffs = 256,
}

// The group frame's settings rows of the chosen sections, filled into a menu of the settings window.
internal sealed class GroupFrameSettingsMenu : SettingsRows
{
    public GroupFrameSettingsMenu(SettingsFlyoutViewModel vm, ItemCollection items, GroupFrameRows rows) : base(vm, items)
    {
        if (rows.HasFlag(GroupFrameRows.Enable))
            OnOff("Settings_SkillMonitor_Enable", () => vm.GroupFrameEnabled, on => vm.GroupFrameEnabled = on);

        if (rows.HasFlag(GroupFrameRows.Display))
        {
            Toggle("Settings_GroupFrame_ShieldBar", () => vm.GroupFrameShieldOnRight = !vm.GroupFrameShieldOnRight,
                () => SideText(vm.GroupFrameShieldOnRight ? GroupFrameSide.Right : GroupFrameSide.Left), static () => false);
            OnOff("Settings_GroupFrame_ShieldAnimation", () => vm.GroupFrameShieldAnimation, on => vm.GroupFrameShieldAnimation = on);
            ShowHide("Settings_GroupFrame_Deaths", () => vm.GroupFrameShowDeaths, on => vm.GroupFrameShowDeaths = on);
            ShowHide("Settings_GroupFrame_ClassIcons", () => vm.GroupFrameShowClassIcons, on => vm.GroupFrameShowClassIcons = on);
            ServerNames(SettingsFlyoutViewModel.GroupFrameKey);
            // Every frame's arrows and distances (also in the General tab), above where this frame's go.
            DirectionArrows();
            SideToggle("Settings_GroupFrame_ArrowSide", () => vm.GroupFrameArrowSide, side => vm.GroupFrameArrowSide = side);
            SideToggle("Settings_GroupFrame_DistanceSide", () => vm.GroupFrameDistanceSide, side => vm.GroupFrameDistanceSide = side);
            Meters("Settings_GroupFrame_DistanceGreen", meters => vm.GroupFrameGreenMeters = meters, () => vm.GroupFrameGreenMeters);
            Meters("Settings_GroupFrame_DistanceOrange", meters => vm.GroupFrameOrangeMeters = meters, () => vm.GroupFrameOrangeMeters);
            Meters("Settings_GroupFrame_DistanceRange", meters => vm.GroupFrameRangeMeters = meters, () => vm.GroupFrameRangeMeters);
        }

        // Buffs and debuffs together: where they go, which show, and how see-through they are.
        if (rows.HasFlag(GroupFrameRows.Auras))
        {
            SideToggle("Settings_GroupFrame_AuraSide", () => vm.GroupFrameAuraSide, side => vm.GroupFrameAuraSide = side);
            ShowHide("Settings_GroupFrame_MyBuffs", () => vm.GroupFrameShowMyBuffs, on => vm.GroupFrameShowMyBuffs = on);
            ShowHide("Settings_GroupFrame_OtherBuffs", () => vm.GroupFrameShowOtherBuffs, on => vm.GroupFrameShowOtherBuffs = on);
            ShowHide("Settings_GroupFrame_PermanentBuffs", () => vm.GroupFrameShowPermanentBuffs, on => vm.GroupFrameShowPermanentBuffs = on);
            ShowHide("Settings_GroupFrame_ItemBuffs", () => vm.GroupFrameShowItemBuffs, on => vm.GroupFrameShowItemBuffs = on);
            ShowHide("Settings_GroupFrame_Debuffs", () => vm.GroupFrameShowDebuffs, on => vm.GroupFrameShowDebuffs = on);
            LearnDebuffs();
            if (rows.HasFlag(GroupFrameRows.AuraOpacity))
                Slider("Settings_GroupFrame_AuraOpacity", () => vm.GroupFrameAuraOpacityPercent, percent => vm.GroupFrameAuraOpacityPercent = percent);
        }

        if (rows.HasFlag(GroupFrameRows.LearnDebuffs))
            LearnDebuffs();

        // The boss alert: on or off, which sound (the chime, the user's own, a new one from a file), how loud, and a try.
        if (rows.HasFlag(GroupFrameRows.Alert))
        {
            OnOff("Settings_GroupFrame_AlertEnabled", () => vm.GroupFrameAlertEnabled, on => vm.GroupFrameAlertEnabled = on);
            SoundList("Settings_GroupFrame_AlertSound", () => vm.GroupFrameAlertSound, sound => vm.GroupFrameAlertSound = sound, vm.PlayAlertSound);
            Slider("Settings_GroupFrame_AlertVolume", () => vm.GroupFrameAlertVolumePercent, percent => vm.GroupFrameAlertVolumePercent = percent, min: 0, max: 200);
            Slider("Settings_GroupFrame_AlertQuiet", () => vm.GroupFrameAlertQuietSeconds, seconds => vm.GroupFrameAlertQuietSeconds = seconds, min: 0, max: 10, step: 1, unit: " s");
            Toggle("Settings_GroupFrame_AlertPlay", vm.PlayAlertSound, static () => string.Empty, static () => false);
        }

        // The loot bag: on or off, and the share of a boss its loot needs, in 0.5 % steps.
        if (rows.HasFlag(GroupFrameRows.Loot))
        {
            OnOff("Settings_BossParticipation_Warn", () => vm.BossParticipationWarning, on => vm.BossParticipationWarning = on);
            Slider("Settings_BossParticipation_Needed", () => (int)Math.Round(vm.BossParticipationPercent * 2), halves => vm.BossParticipationPercent = halves / 2d,
                min: 1, max: 20, step: 1, text: static halves => (halves / 2d).ToString("0.0", System.Globalization.CultureInfo.CurrentCulture) + " %");
        }

        if (rows.HasFlag(GroupFrameRows.Visuals))
        {
            Slider("Settings_Visuals_Scale", () => vm.GroupFrameScalePercent, percent => vm.GroupFrameScalePercent = percent, min: 50, max: 200);
            // Each part's opacity; one hover text for the four, as their labels name the part.
            const string partTip = "Settings_Visuals_PartOpacityTip";
            Slider("Settings_Visuals_HpOpacity", () => vm.GroupFrameHpOpacityPercent, percent => vm.GroupFrameHpOpacityPercent = percent, tip: partTip);
            if (rows.HasFlag(GroupFrameRows.AuraOpacity) && !rows.HasFlag(GroupFrameRows.Auras))
                Slider("Settings_Visuals_AuraOpacity", () => vm.GroupFrameAuraOpacityPercent, percent => vm.GroupFrameAuraOpacityPercent = percent, tip: partTip);
            Slider("Settings_Visuals_ArrowOpacity", () => vm.GroupFrameArrowOpacityPercent, percent => vm.GroupFrameArrowOpacityPercent = percent, tip: partTip);
            Slider("Settings_Visuals_DistanceOpacity", () => vm.GroupFrameDistanceOpacityPercent, percent => vm.GroupFrameDistanceOpacityPercent = percent, tip: partTip);
        }

        if (rows.HasFlag(GroupFrameRows.Clickable))
            Clickable(SettingsFlyoutViewModel.GroupFrameKey);
        Refresh();

        void LearnDebuffs() => OnOff("Settings_GroupFrame_LearnDebuffs", () => vm.GroupFrameLearnDebuffs, on => vm.GroupFrameLearnDebuffs = on);
    }

    // A distance mark: its value in the row, the choices in a submenu of its own.
    private void Meters(string labelKey, Action<int> select, Func<int> get)
    {
        var item = Row();
        Tip(item, labelKey + "Tip");
        SettingsFlyoutView.RebuildTaggedMenuItems(item, Vm.GroupFrameDistanceOptions, SettingsFlyoutViewModel.FormatMeters, static meters => meters, static _ => false, (sender, _) =>
        {
            if (sender is MenuItem { Tag: int meters })
                select(meters);
        });
        Add(item, () =>
        {
            var meters = get();
            SettingsFlyoutView.SetRowHeader(item, Vm.Localization[labelKey], SettingsFlyoutViewModel.FormatMeters(meters));
            SettingsFlyoutView.RefreshTaggedMenuCheckmarks<int>(item, value => value == meters);
        });
    }
}
