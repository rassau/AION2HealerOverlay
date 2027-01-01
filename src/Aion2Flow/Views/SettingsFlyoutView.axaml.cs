using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Cloris.Aion2Flow.Capture.Diagnostics;
using Cloris.Aion2Flow.Presentation;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Hotkeys;
using Cloris.Aion2Flow.Services.Logging;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.ViewModels;
using CommunityToolkit.Mvvm.DependencyInjection;

namespace Cloris.Aion2Flow.Views;

public partial class SettingsFlyoutView : UserControl
{
    private MenuItem? _topmostMenuItem;
    private MenuItem? _visibleRowsMenuItem;
    private MenuItem? _combatantStatisticsScopeMenuItem;
    private MenuItem? _combatantSortMetricMenuItem;
    private MenuItem? _mainMetricVisibilityMenuItem;
    private MenuItem? _showDamagePerSecondColumnMenuItem;
    private MenuItem? _showDamageColumnMenuItem;
    private MenuItem? _showHealingPerSecondColumnMenuItem;
    private MenuItem? _showHealingColumnMenuItem;
    private MenuItem? _includeOverhealingMenuItem;
    private MenuItem? _showDamageTakenColumnMenuItem;
    private MenuItem? _showUnhealedHealthColumnMenuItem;
    private MenuItem? _showRecoveryTimeColumnMenuItem;
    private MenuItem? _showAggroColumnMenuItem;
    private MenuItem? _showStaggerColumnMenuItem;
    private MenuItem? _showKillsColumnMenuItem;
    private MenuItem? _showLastHitsColumnMenuItem;
    private MenuItem? _showCreditedColumnMenuItem;
    private MenuItem? _showDeathsColumnMenuItem;
    private MenuItem? _showTimeAliveColumnMenuItem;
    private MenuItem? _showDamagePerSecondAliveColumnMenuItem;
    private MenuItem? _showCombatPowerColumnMenuItem;
    private MenuItem? _showGearScoreColumnMenuItem;
    private MenuItem? _showBossShareColumnMenuItem;
    private MenuItem? _bossTimeLimitMenuItem;
    private MenuItem? _showTotalDamagePerSecondMenuItem;
    private MenuItem? _showColumnHeadersMenuItem;
    // The rows built in code, in the menus named in the XAML (see BuildSections).
    private readonly List<SettingsRows> _sections = [];
    private MenuItem? _encounterTimeDisplayFormatMenuItem;
    private MenuItem? _sceneKindMenuItem;
    private MenuItem? _compactMainMetricsMenuItem;
    private MenuItem? _focusStatusBarMenuItem;
    private MenuItem? _updateAutomaticallyMenuItem;
    private MenuItem? _playerNameSettingsMenuItem;
    private MenuItem? _showPlayerNamesMenuItem;
    private MenuItem? _playerSelfMarkerMenuItem;
    private MenuItem? _showPlayerShortServerNameMenuItem;
    private MenuItem? _showPlayerLegionNameMenuItem;
    private MenuItem? _tintPlayerNamesByFactionMenuItem;
    private MenuItem? _languageMenuItem;
    private SettingsFlyoutViewModel? _viewModel;
    private Services.LocalizationService? _localization;
    private SkillMonitorSettingsViewModel? _skillMonitorSettingsViewModel;
    private BossAttacksViewModel? _bossAttacksViewModel;
    // When a scene's Overwrite or Delete last asked (see ClickCounts), and the time of the click that last took a font.
    private long _sceneAskedAt;
    private ulong _fontTakenAt;

    public SettingsFlyoutView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        // Before the box itself takes the arrows.
        FontSearchBox.AddHandler(KeyDownEvent, FontSearchKeyDown, RoutingStrategies.Tunnel);
    }

    private SettingsFlyoutViewModel? ViewModel => DataContext as SettingsFlyoutViewModel;

    // The clock a scene's question is timed by (a test sets its own).
    internal TimeProvider Clock { get; set; } = TimeProvider.System;

    // A tab's button, in either column (the tour rings it): each button's Tag is its tab.
    internal ToggleButton? TabButton(SettingsTab tab) =>
        SettingsTabsPanel.Children.Concat(FrameTabsPanel.Children).OfType<ToggleButton>().FirstOrDefault(button => Equals(button.Tag, tab));

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        ShowSkillMonitorSettings();
        ShowBossAttacks();
        ShowWorldBosses();
    }

    // The skill monitor's lists go with the window (their view model follows the game data and the settings).
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        SkillMonitorSettingsHost.Content = null;
        _skillMonitorSettingsViewModel?.Dispose();
        _skillMonitorSettingsViewModel = null;
        BossAttacksHost.Content = null;
        _bossAttacksViewModel?.Dispose();
        _bossAttacksViewModel = null;
        WorldBossesHost.Content = null;
    }

    // The skill monitor's buff and cooldown lists, made the first time its tab shows with the feature enabled.
    private void ShowSkillMonitorSettings()
    {
        if (ViewModel is not { Tab: SettingsTab.SkillMonitor, SkillMonitorFeatureEnabled: true } || _skillMonitorSettingsViewModel is not null)
            return;

        _skillMonitorSettingsViewModel = new SkillMonitorSettingsViewModel(
            Ioc.Default.GetRequiredService<GameResourceService>(),
            Ioc.Default.GetRequiredService<SettingsService>(),
            Ioc.Default.GetRequiredService<Services.LocalizationService>(),
            Ioc.Default.GetRequiredService<DigitalTwinService>());
        // As wide as the page, which scrolls, so the lists take the height they need.
        SkillMonitorSettingsHost.Content = new SkillMonitorSettingsView { DataContext = _skillMonitorSettingsViewModel, Width = double.NaN, Height = double.NaN };
    }

    // The bosses' attacks, made the first time the tab of the frame "Next mechanic" shows with the feature enabled.
    private void ShowBossAttacks()
    {
        if (ViewModel is not { Tab: SettingsTab.NextMechanic, NextMechanicFeatureEnabled: true } || _bossAttacksViewModel is not null)
            return;

        _bossAttacksViewModel = new BossAttacksViewModel(Ioc.Default.GetRequiredService<BossMechanics>(), Ioc.Default.GetRequiredService<GameResourceService>(),
            Ioc.Default.GetRequiredService<Services.LocalizationService>());
        BossAttacksHost.Content = new BossAttacksView { DataContext = _bossAttacksViewModel };
    }

    // The world bosses, made the first time their frame's tab shows with the feature enabled.
    private void ShowWorldBosses()
    {
        if (ViewModel is { Tab: SettingsTab.WorldBosses, WorldBossesFeatureEnabled: true } && WorldBossesHost.Content is null)
            WorldBossesHost.Content = new WorldBossListView { DataContext = Ioc.Default.GetRequiredService<WorldBossesViewModel>() };
    }

    // The fonts the search finds, listed below it: the one in use picked out while nothing's typed, otherwise the first, for Enter to take.
    private void ShowFonts()
    {
        if (ViewModel is not { } vm)
            return;

        var fonts = SettingsFlyoutViewModel.FindFonts(vm.Fonts, FontSearchBox.Text);
        FontList.ItemsSource = fonts;
        FontList.SelectedItem = string.IsNullOrWhiteSpace(FontSearchBox.Text) ? vm.SelectedFont : fonts.FirstOrDefault();
        NoFontText.IsVisible = fonts.Length == 0;
        FontPopup.IsOpen = true;
        // By itself the list stays where it was scrolled to, and moves on by the rows in sight each time it opens.
        FontList.ScrollIntoView(FontList.SelectedIndex);
    }

    private void FontSearchTapped(object? sender, TappedEventArgs e)
    {
        if (!FontPopup.IsOpen)
            ShowFonts();
    }

    // Not for the box emptied as the list closes. TextChanged comes only later: Enter right behind a letter would take what the text before it had found.
    private void FontSearchTextChanging(object? sender, TextChangingEventArgs e)
    {
        if (FontPopup.IsOpen || !string.IsNullOrEmpty(FontSearchBox.Text))
            ShowFonts();
    }

    private void FontsClosed(object? sender, EventArgs e) => FontSearchBox.Text = null;

    private void FontSearchKeyDown(object? sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Down when !FontPopup.IsOpen:
                ShowFonts();
                break;
            case Key.Down or Key.Up when FontPopup.IsOpen:
                FontList.SelectedIndex = Math.Clamp(FontList.SelectedIndex + (e.Key == Key.Down ? 1 : -1), 0, Math.Max(FontList.ItemCount - 1, 0));
                break;
            case Key.Enter when FontPopup.IsOpen:
                PickFont(FontList.SelectedItem);
                break;
            case Key.Escape when FontPopup.IsOpen:
                FontPopup.IsOpen = false;
                break;
            case Key.Tab:
                // On to the next setting, without the list.
                FontPopup.IsOpen = false;
                return;
            default:
                return;
        }

        e.Handled = true;
    }

    // While the list is open the wheel doesn't scroll the page behind, or the box goes away from its list.
    private void FontWheel(object? sender, PointerWheelEventArgs e) => e.Handled = FontPopup.IsOpen;

    // A font's row, not the scroll bar. The list moves with the font, so a double-click's second click is on another row: that one leaves the font. By the
    // clicks' own times, as it can take a moment until all windows have the font.
    private void FontTapped(object? sender, TappedEventArgs e)
    {
        if ((e.Source as Visual)?.FindAncestorOfType<ListBoxItem>(includeSelf: true)?.Content is not { } font)
            return;

        if (e.Timestamp - _fontTakenAt < DoubleClickTime.TotalMilliseconds)
        {
            FontList.SelectedItem = ViewModel?.SelectedFont;
            return;
        }

        _fontTakenAt = e.Timestamp;
        PickFont(font);
    }

    // The list stays open to try more than one, as the lists of sounds do.
    private void PickFont(object? font)
    {
        if (font is not string name || ViewModel is not { } vm)
            return;

        vm.SelectedFont = name;
        // The columns beside the box and the title line above it get wider or higher with some fonts, and a Popup follows its box only within the box's own
        // panel. A rectangle set anew, here the same one, places it again, once the window has its new layout.
        Dispatcher.UIThread.Post(() =>
        {
            FontPopup.PlacementRect = new Rect(FontSearchBox.Bounds.Size);
            FontPopup.PlacementRect = null;
        }, DispatcherPriority.Background);
    }

    // The rows built in code, by tab and section; built anew with the language. Every menu filled here is emptied first, or a
    // language change adds its rows a second time (the Visuals tab's recap and history rows did until build 133).
    private void BuildSections()
    {
        Menu[] menus =
        [
            ClickableMenu, FontSizeMenu, VisualsMeterMenu, VisualsGroupFrameMenu, VisualsSkillMonitorMenu, VisualsFightGraphsMenu, VisualsTwinLibraryMenu, AudioMenu,
            MeterShownMenu, MeterGrowthMenu, MeterSortMenu, MeterFooterMenu, MeterOverviewMenu, MeterSoloMenu, MeterPaceLineMenu, MeterDeathsMenu, MeterBossSumMenu, MeterPartyMenu, MeterClickableMenu, MeterPingMenu, MeterFrameRateMenu, MeterFooterGraphsMenu, MeterOdyleMenu, VisualsFooterGraphsMenu, MeterVisualsMenu, GroupFrameEnableMenu, GroupFrameMenu, GroupFrameAuraMenu, GroupFrameAlertMenu, GroupFrameVisualsMenu, SkillMonitorEnableMenu, SkillMonitorMenu,
            SkillMonitorVisualsMenu, FightGraphsEnableMenu, FightGraphsMenu, FightGraphsVisualsMenu, TwinLookupMenu, TwinLibraryMenu, TwinLibraryVisualsMenu, DebuggingMenu,
            VisualsHiddenCubesMenu, AudioHiddenCubesMenu, HiddenCubesEnableMenu, HiddenCubesMenu, HiddenCubesVisualsMenu, GeneralPositionMenu, TrainingDummyMenu,
            VisualsPetFarmingMenu, AudioPetFarmingMenu, PetFarmingEnableMenu, PetFarmingMenu, PetFarmingVisualsMenu, VisualsMapMenu, MapEnableMenu, MapMenu, MapVisualsMenu,
            VisualsPvpRecapMenu, PvpRecapEnableMenu, PvpRecapMenu, PvpRecapVisualsMenu, GroupFrameLootMenu, GeneralLootMenu, GeneralDebuffsMenu, VisualsRotationExplorerMenu, RotationExplorerMenu, RotationExplorerVisualsMenu,
            VisualsPlayerListMenu, AudioPlayerListMenu, PlayerListEnableMenu, PlayerListMenu, PlayerListVisualsMenu, VisualsMvpMenu, MvpEnableMenu, MvpMenu, MvpVisualsMenu,
            VisualsLudraTrialMenu, LudraTrialEnableMenu, LudraTrialVisualsMenu, VisualsNextMechanicMenu, NextMechanicEnableMenu, NextMechanicMenu, NextMechanicVisualsMenu,
            VisualsWorldBossesMenu, AudioWorldBossesMenu, WorldBossesEnableMenu, WorldBossesMenu, WorldBossesVisualsMenu,
            VisualsBattleRoyaleMenu, BattleRoyaleEnableMenu, BattleRoyaleMenu, VisualsLeaderBoardMenu, LeaderBoardEnableMenu, LeaderBoardMenu,
            VisualsPlayerRecapMenu, VisualsPlayerHistoryMenu, PlayerHistoryMenu, PlayerRecapEnableMenu, PlayerRecapMenu, FeatureMenu,
        ];
        foreach (var menu in menus)
            menu.Items.Clear();
        _sections.Clear();
        if (ViewModel is not { } vm)
            return;

        SettingsRows Rows(Menu menu)
        {
            var rows = new SettingsRows(vm, menu.Items);
            _sections.Add(rows);
            return rows;
        }

        // The meter goes by the main UI scale, which the settings window follows too, so it's set once the slider is let go.
        void MeterVisuals(Menu menu)
        {
            var rows = Rows(menu);
            rows.Slider("Settings_UiScale", () => vm.UiScalePercent, vm.SetUiScalePercent, min: 50, max: 200, step: 1, live: false);
            rows.Slider("Settings_OverlayOpacity", () => vm.OverlayOpacityPercent, percent => vm.OverlayOpacityPercent = percent, min: 20);
            rows.Slider("Settings_DetailOpacity", () => vm.DetailOpacityPercent, percent => vm.DetailOpacityPercent = percent, min: 20);
            // The bars' colours: by class (at first) or each player their own.
            rows.Toggle("Settings_BarColors", () => vm.BarColorsByClass = !vm.BarColorsByClass,
                () => vm.Localization[vm.BarColorsByClass ? "Settings_BarColors_Class" : "Settings_BarColors_Player"], static () => false);
        }

        // The ping and FPS graphs' own size and opacity (in the DPS meter's tab and the Visuals tab).
        void FooterGraphsVisuals(Menu menu)
        {
            var rows = Rows(menu);
            rows.Slider("Settings_Visuals_Scale", () => vm.FooterGraphsScalePercent, percent => vm.FooterGraphsScalePercent = percent, min: 50, max: 200,
                tip: "Settings_FooterGraphs_ScaleTip");
            rows.Slider("Settings_OverlayOpacity", () => vm.FooterGraphsOpacityPercent, percent => vm.FooterGraphsOpacityPercent = percent, min: 20,
                tip: "Settings_FooterGraphs_OpacityTip");
        }

        void SkillMonitorVisuals(Menu menu) => Rows(menu).Visuals(() => vm.SkillMonitorScalePercent, percent => vm.SkillMonitorScalePercent = percent,
            () => vm.SkillMonitorOpacityPercent, percent => vm.SkillMonitorOpacityPercent = percent);

        void TwinLibraryVisuals(Menu menu) => Rows(menu).Visuals(() => vm.TwinLibraryScalePercent, percent => vm.TwinLibraryScalePercent = percent,
            () => vm.TwinLibraryOpacityPercent, percent => vm.TwinLibraryOpacityPercent = percent);

        // The Hidden Cubes' frame: its sounds, a new cube's and a new large one's, each on or off, which, how loud and a try
        // (also in the Audio tab), and its size and opacity (also in the Visuals tab).
        void HiddenCubesSound(Menu menu)
        {
            var rows = Rows(menu);
            rows.OnOff("Settings_HiddenCubes_Sound", () => vm.HiddenCubesSound, on => vm.HiddenCubesSound = on);
            rows.SoundList("Settings_HiddenCubes_SoundName", () => vm.HiddenCubesSoundName, sound => vm.HiddenCubesSoundName = sound, vm.PlayHiddenCubesSound);
            rows.Slider("Settings_HiddenCubes_Volume", () => vm.HiddenCubesVolumePercent, percent => vm.HiddenCubesVolumePercent = percent, min: 0, max: 200);
            rows.Toggle("Settings_HiddenCubes_Play", vm.PlayHiddenCubesSound, static () => string.Empty, static () => false);
            rows.OnOff("Settings_HiddenCubes_LargeSound", () => vm.HiddenCubesLargeSound, on => vm.HiddenCubesLargeSound = on);
            rows.SoundList("Settings_HiddenCubes_LargeSoundName", () => vm.HiddenCubesLargeSoundName, sound => vm.HiddenCubesLargeSoundName = sound,
                vm.PlayHiddenCubesLargeSound);
            rows.Slider("Settings_HiddenCubes_LargeVolume", () => vm.HiddenCubesLargeVolumePercent, percent => vm.HiddenCubesLargeVolumePercent = percent, min: 0,
                max: 200);
            rows.Toggle("Settings_HiddenCubes_LargePlay", vm.PlayHiddenCubesLargeSound, static () => string.Empty, static () => false);
        }

        void HiddenCubesVisuals(Menu menu) => Rows(menu).Visuals(() => vm.HiddenCubesScalePercent, percent => vm.HiddenCubesScalePercent = percent,
            () => vm.HiddenCubesOpacityPercent, percent => vm.HiddenCubesOpacityPercent = percent);

        // The pet farming frame: its sound, how loud and a try (also in the Audio tab), and its size and opacity (also in
        // the Visuals tab). The labels are the boss alert's, the hover texts its own.
        void PetFarmingSound(SettingsRows rows)
        {
            rows.OnOff("Settings_PetFarming_SoundEnabled", () => vm.PetFarmingSoundEnabled, on => vm.PetFarmingSoundEnabled = on);
            rows.SoundList("Settings_GroupFrame_AlertSound", () => vm.PetFarmingSound, sound => vm.PetFarmingSound = sound, vm.PlayPetFarmingSound,
                tip: "Settings_PetFarming_SoundTip");
            rows.Slider("Settings_GroupFrame_AlertVolume", () => vm.PetFarmingVolumePercent, percent => vm.PetFarmingVolumePercent = percent, min: 0, max: 200,
                tip: "Settings_PetFarming_VolumeTip");
            rows.Toggle("Settings_GroupFrame_AlertPlay", vm.PlayPetFarmingSound, static () => string.Empty, static () => false, tip: "Settings_PetFarming_PlayTip");
        }

        void PetFarmingVisuals(Menu menu) => Rows(menu).Visuals(() => vm.PetFarmingScalePercent, percent => vm.PetFarmingScalePercent = percent,
            () => vm.PetFarmingOpacityPercent, percent => vm.PetFarmingOpacityPercent = percent);

        // The map frame's opacity (also in the Visuals tab), the label and hover text the frames' Opacity has. No Scale: it
        // would scale the map's metres with the frame and undo its calibration.
        void MapVisuals(Menu menu) => Rows(menu).Slider("Settings_OverlayOpacity", () => vm.MapOpacityPercent, percent => vm.MapOpacityPercent = percent, min: 20,
            tip: "Settings_FrameOpacityTip");

        void PvpRecapVisuals(Menu menu) => Rows(menu).Visuals(() => vm.PvpRecapScalePercent, percent => vm.PvpRecapScalePercent = percent,
            () => vm.PvpRecapOpacityPercent, percent => vm.PvpRecapOpacityPercent = percent);

        // The PvP death recap's damage counted, the choices in a submenu of their own (as the training dummy's pulls); Players
        // in sight counts by it too, so its tab has the row again, at hand with the recap off.
        void DamageCounted(SettingsRows rows)
        {
            var counted = SettingsRows.Row();
            rows.Tip(counted, "Settings_PvpRecap_WindowTip");
            RebuildTaggedMenuItems(counted, SettingsFlyoutViewModel.PvpRecapWindowOptions, vm.FormatPvpRecapWindow, static seconds => seconds, static _ => false, (sender, _) =>
            {
                if (sender is MenuItem { Tag: int seconds })
                    vm.PvpRecapWindowSeconds = seconds;
            });
            rows.Add(counted, () =>
            {
                SetRowHeader(counted, vm.Localization["Settings_PvpRecap_Window"], vm.FormatPvpRecapWindow(vm.PvpRecapWindowSeconds));
                RefreshTaggedMenuCheckmarks<int>(counted, seconds => seconds == vm.PvpRecapWindowSeconds);
            });
        }

        void PlayerListVisuals(Menu menu) => Rows(menu).Visuals(() => vm.PlayerListScalePercent, percent => vm.PlayerListScalePercent = percent,
            () => vm.PlayerListOpacityPercent, percent => vm.PlayerListOpacityPercent = percent);

        void MvpVisuals(Menu menu) => Rows(menu).Visuals(() => vm.MvpScalePercent, percent => vm.MvpScalePercent = percent,
            () => vm.MvpOpacityPercent, percent => vm.MvpOpacityPercent = percent);

        // The frame for Ludra's Trial: the size of its floor in px (the user's wish, 28 Dec 2026), which its corner grip sets
        // too, and its opacity; it never takes clicks without focus, so it has no rows for that.
        void LudraTrialVisuals(Menu menu)
        {
            var rows = Rows(menu);
            rows.Slider("Settings_LudraTrial_Size", () => vm.LudraTrialSize, size => vm.LudraTrialSize = size, min: 100, max: 1000, step: 10, unit: " px");
            rows.Slider("Settings_OverlayOpacity", () => vm.LudraTrialOpacityPercent, percent => vm.LudraTrialOpacityPercent = percent, min: 20, tip: "Settings_FrameOpacityTip");
        }

        // The frame "Next mechanic", which never takes clicks without focus either.
        void NextMechanicVisuals(Menu menu) => Rows(menu).Visuals(() => vm.NextMechanicScalePercent, percent => vm.NextMechanicScalePercent = percent,
            () => vm.NextMechanicOpacityPercent, percent => vm.NextMechanicOpacityPercent = percent);

        // The frame "World bosses": its notices' sound, how loud and a try (also in the Audio tab), labelled as the pet farming
        // frame's, and the same of its second reminder; its size and opacity, and its map. It never takes clicks without focus either.
        void WorldBossesSound(SettingsRows rows)
        {
            rows.OnOff("Settings_WorldBosses_SoundEnabled", () => vm.WorldBossesSoundEnabled, on => vm.WorldBossesSoundEnabled = on);
            rows.SoundList("Settings_GroupFrame_AlertSound", () => vm.WorldBossesSound, sound => vm.WorldBossesSound = sound, vm.PlayWorldBossesSound,
                tip: "Settings_WorldBosses_SoundTip");
            rows.Slider("Settings_GroupFrame_AlertVolume", () => vm.WorldBossesVolumePercent, percent => vm.WorldBossesVolumePercent = percent, min: 0, max: 200,
                tip: "Settings_WorldBosses_VolumeTip");
            rows.Toggle("Settings_GroupFrame_AlertPlay", vm.PlayWorldBossesSound, static () => string.Empty, static () => false, tip: "Settings_WorldBosses_PlayTip");
            rows.OnOff("Settings_WorldBosses_Second", () => vm.WorldBossesSecondEnabled, on => vm.WorldBossesSecondEnabled = on);
            rows.Slider("Settings_WorldBosses_SecondMinutes", () => vm.WorldBossesSecondMinutes, minutes => vm.WorldBossesSecondMinutes = minutes, min: 1, max: 60, step: 1, text: Minutes);
            rows.SoundList("Settings_WorldBosses_SecondSound", () => vm.WorldBossesSecondSound, sound => vm.WorldBossesSecondSound = sound, vm.PlayWorldBossesSecondSound);
            rows.Slider("Settings_WorldBosses_SecondVolume", () => vm.WorldBossesSecondVolumePercent, percent => vm.WorldBossesSecondVolumePercent = percent, min: 0, max: 200);
            rows.Toggle("Settings_WorldBosses_SecondPlay", vm.PlayWorldBossesSecondSound, static () => string.Empty, static () => false);
        }

        void WorldBossesVisuals(Menu menu)
        {
            var rows = Rows(menu);
            rows.Visuals(() => vm.WorldBossesScalePercent, percent => vm.WorldBossesScalePercent = percent,
                () => vm.WorldBossesOpacityPercent, percent => vm.WorldBossesOpacityPercent = percent);
            rows.Toggle("Settings_WorldBosses_Map", () => vm.WorldBossesMap = SettingsRows.NextAuto(vm.WorldBossesMap), () => vm.Localization[vm.WorldBossesMap switch
            {
                AggroColumnMode.Auto => "Settings_WorldBosses_MapAuto",
                AggroColumnMode.Show => "WorldBosses_Always",
                _ => "Settings_SkillMonitor_Off",
            }], () => vm.WorldBossesMap != AggroColumnMode.Hide);
            rows.Slider("Settings_WorldBosses_MapSize", () => vm.WorldBossesMapSize, size => vm.WorldBossesMapSize = size, min: 200, max: 800, step: 10, unit: " px");
        }

        // The frames "Battle royale" and "Leader board", which never take clicks without focus either.
        void BattleRoyaleVisuals(Menu menu) => Rows(menu).Visuals(() => vm.BattleRoyaleScalePercent, percent => vm.BattleRoyaleScalePercent = percent,
            () => vm.BattleRoyaleOpacityPercent, percent => vm.BattleRoyaleOpacityPercent = percent);

        void LeaderBoardVisuals(Menu menu) => Rows(menu).Visuals(() => vm.LeaderBoardScalePercent, percent => vm.LeaderBoardScalePercent = percent,
            () => vm.LeaderBoardOpacityPercent, percent => vm.LeaderBoardOpacityPercent = percent);

        // The player history's and the player recap's size and opacity (the user's wish, 16 Dec 2026), each followed by where
        // it takes clicks, as in the Visuals tab.
        void PlayerHistoryVisuals(Menu menu)
        {
            var rows = Rows(menu);
            rows.Visuals(() => vm.PlayerHistoryScalePercent, percent => vm.PlayerHistoryScalePercent = percent,
                () => vm.PlayerHistoryOpacityPercent, percent => vm.PlayerHistoryOpacityPercent = percent);
            rows.Clickable(SettingsFlyoutViewModel.PlayerHistoryKey);
        }

        void PlayerRecapVisuals(Menu menu)
        {
            var rows = Rows(menu);
            rows.Visuals(() => vm.PlayerRecapScalePercent, percent => vm.PlayerRecapScalePercent = percent,
                () => vm.PlayerRecapOpacityPercent, percent => vm.PlayerRecapOpacityPercent = percent);
            rows.Clickable(SettingsFlyoutViewModel.PlayerRecapKey);
        }

        // Players in sight's sounds (also in the Audio tab): the high-rank alert on or off, from which rank (the choices in a
        // submenu, as Damage counted's), which sound, how loud and a try; then the stealth note's alike.
        void PlayerListSounds(SettingsRows rows)
        {
            rows.OnOff("Settings_PlayerList_Alert", () => vm.PlayerListAlert, on => vm.PlayerListAlert = on);
            var from = SettingsRows.Row();
            rows.Tip(from, "Settings_PlayerList_AlertRankTip");
            RebuildTaggedMenuItems(from, SettingsFlyoutViewModel.PlayerListAlertRankOptions, vm.FormatPlayerListAlertRank, static rank => rank, static _ => false, (sender, _) =>
            {
                if (sender is MenuItem { Tag: int rank })
                    vm.PlayerListAlertRank = rank;
            });
            rows.Add(from, () =>
            {
                SetRowHeader(from, vm.Localization["Settings_PlayerList_AlertRank"], vm.FormatPlayerListAlertRank(vm.PlayerListAlertRank));
                RefreshTaggedMenuCheckmarks<int>(from, rank => rank == vm.PlayerListAlertRank);
            });
            rows.SoundList("Settings_PlayerList_AlertSound", () => vm.PlayerListAlertSoundName, sound => vm.PlayerListAlertSoundName = sound, vm.PlayPlayerListAlertSound);
            rows.Slider("Settings_PlayerList_AlertVolume", () => vm.PlayerListAlertVolumePercent, percent => vm.PlayerListAlertVolumePercent = percent, min: 0, max: 200);
            rows.Toggle("Settings_PlayerList_AlertPlay", vm.PlayPlayerListAlertSound, static () => string.Empty, static () => false);
            rows.OnOff("Settings_PlayerList_StealthNote", () => vm.PlayerListStealthNote, on => vm.PlayerListStealthNote = on);
            rows.SoundList("Settings_PlayerList_StealthSound", () => vm.PlayerListStealthSoundName, sound => vm.PlayerListStealthSoundName = sound, vm.PlayPlayerListStealthSound);
            rows.Slider("Settings_PlayerList_StealthVolume", () => vm.PlayerListStealthVolumePercent, percent => vm.PlayerListStealthVolumePercent = percent, min: 0,
                max: 200);
            rows.Toggle("Settings_PlayerList_StealthPlay", vm.PlayPlayerListStealthSound, static () => string.Empty, static () => false);
        }

        void RotationExplorerVisuals(Menu menu) => Rows(menu).Visuals(() => vm.RotationExplorerScalePercent, percent => vm.RotationExplorerScalePercent = percent,
            () => vm.RotationExplorerOpacityPercent, percent => vm.RotationExplorerOpacityPercent = percent);

        // Use momentum, then Smooth position updates, which needs it (faded while it's off: the user's wish, 4 Dec 2026), for
        // every frame that shows where you are; then Smooth player movement for the other players, never faded (their wish of
        // the same day); the map's tab has them too (one setting each).
        void Movement(SettingsRows rows)
        {
            rows.OnOff("Settings_UseMomentum", () => vm.UseMomentum, on => vm.UseMomentum = on);
            rows.OnOff("Settings_SmoothPositionUpdates", () => vm.SmoothPositionUpdates, on => vm.SmoothPositionUpdates = on, enabled: () => vm.UseMomentum);
            rows.OnOff("Settings_SmoothPlayerMovement", () => vm.SmoothPlayerMovement, on => vm.SmoothPlayerMovement = on);
        }

        // Direction arrows and distances first (also in the group frame's tab), then those.
        var position = Rows(GeneralPositionMenu);
        position.DirectionArrows();
        Movement(position);

        // Training dummy pulls: how long one runs (a fixed length makes them comparable, and only full ones are bests),
        // the choices in a submenu of their own; and the pause that ends one.
        var dummies = Rows(TrainingDummyMenu);
        var pull = SettingsRows.Row();
        dummies.Tip(pull, "Settings_DummyPullTip");
        RebuildTaggedMenuItems(pull, SettingsFlyoutViewModel.DummyPullOptions, vm.FormatDummyPull, static seconds => seconds, static _ => false, (sender, _) =>
        {
            if (sender is MenuItem { Tag: int seconds })
                vm.DummyPullSeconds = seconds;
        });
        dummies.Add(pull, () =>
        {
            SetRowHeader(pull, vm.Localization["Settings_DummyPull"], vm.FormatDummyPull(vm.DummyPullSeconds));
            RefreshTaggedMenuCheckmarks<int>(pull, seconds => seconds == vm.DummyPullSeconds);
        });
        dummies.Slider("Settings_DummyCutoff", () => vm.DummyCutoffSeconds, seconds => vm.DummyCutoffSeconds = seconds, min: 2, max: 30, step: 1, unit: " s", live: false);

        Rows(ClickableMenu).Clickable(SettingsFlyoutViewModel.ClickableFrames);

        // The Visuals tab: each frame's size and opacity, and under them (but for Ludra's Trial and Next mechanic) whether it
        // takes clicks without focus and whether its title line always does.
        // The settings window follows it too, so it's set once the slider is let go.
        Rows(FontSizeMenu).Slider("Settings_FontSize", () => vm.FontSizePercent, percent => vm.FontSizePercent = percent, min: 50, step: 1, live: false);
        MeterVisuals(VisualsMeterMenu);
        Rows(VisualsMeterMenu).Clickable(SettingsFlyoutViewModel.MeterKey);
        FooterGraphsVisuals(VisualsFooterGraphsMenu);
        _sections.Add(new GroupFrameSettingsMenu(vm, VisualsGroupFrameMenu.Items, GroupFrameRows.Visuals | GroupFrameRows.AuraOpacity | GroupFrameRows.Clickable));
        SkillMonitorVisuals(VisualsSkillMonitorMenu);
        Rows(VisualsSkillMonitorMenu).Clickable(SettingsFlyoutViewModel.SkillMonitorKey);
        _sections.Add(new FightGraphsSettingsMenu(vm, VisualsFightGraphsMenu.Items, FightGraphsRows.Visuals | FightGraphsRows.Clickable));
        TwinLibraryVisuals(VisualsTwinLibraryMenu);
        Rows(VisualsTwinLibraryMenu).Clickable(SettingsFlyoutViewModel.TwinLibraryKey);
        HiddenCubesVisuals(VisualsHiddenCubesMenu);
        Rows(VisualsHiddenCubesMenu).Clickable(SettingsFlyoutViewModel.HiddenCubesKey);
        PetFarmingVisuals(VisualsPetFarmingMenu);
        Rows(VisualsPetFarmingMenu).Clickable(SettingsFlyoutViewModel.PetFarmingKey);
        MapVisuals(VisualsMapMenu);
        Rows(VisualsMapMenu).Clickable(SettingsFlyoutViewModel.MapKey);
        PvpRecapVisuals(VisualsPvpRecapMenu);
        Rows(VisualsPvpRecapMenu).Clickable(SettingsFlyoutViewModel.PvpRecapKey);
        PlayerListVisuals(VisualsPlayerListMenu);
        Rows(VisualsPlayerListMenu).Clickable(SettingsFlyoutViewModel.PlayerListKey);
        MvpVisuals(VisualsMvpMenu);
        Rows(VisualsMvpMenu).Clickable(SettingsFlyoutViewModel.MvpKey);
        LudraTrialVisuals(VisualsLudraTrialMenu);
        NextMechanicVisuals(VisualsNextMechanicMenu);
        WorldBossesVisuals(VisualsWorldBossesMenu);
        BattleRoyaleVisuals(VisualsBattleRoyaleMenu);
        LeaderBoardVisuals(VisualsLeaderBoardMenu);
        PlayerRecapVisuals(VisualsPlayerRecapMenu);
        PlayerHistoryVisuals(VisualsPlayerHistoryMenu);
        RotationExplorerVisuals(VisualsRotationExplorerMenu);
        Rows(VisualsRotationExplorerMenu).Clickable(SettingsFlyoutViewModel.RotationExplorerKey);
        HiddenCubesSound(AudioHiddenCubesMenu);
        PetFarmingSound(Rows(AudioPetFarmingMenu));
        PlayerListSounds(Rows(AudioPlayerListMenu));
        WorldBossesSound(Rows(AudioWorldBossesMenu));

        _sections.Add(new GroupFrameSettingsMenu(vm, AudioMenu.Items, GroupFrameRows.Alert));

        // The meter shown or hidden (a scene does it too); reached through any frame's gear while it's hidden.
        Rows(MeterShownMenu).OnOff("Settings_MeterShown", () => vm.MeterShown, on => vm.MeterShown = on);
        // Which way the meter grows: downward (at first) or upward from its bottom right corner, its grip then top left.
        Rows(MeterGrowthMenu).Toggle("Settings_MeterGrowth", () => vm.MeterGrowsUp = !vm.MeterGrowsUp,
            () => vm.Localization[vm.MeterGrowsUp ? "Settings_MeterGrowth_Up" : "Settings_MeterGrowth_Down"], static () => false);
        // The meter's order: the highest first or the lowest (a click on the sorted column's head turns it round too).
        Rows(MeterSortMenu).Toggle("Settings_CombatantSortOrder", () => vm.CombatantSortAscending = !vm.CombatantSortAscending,
            () => vm.CombatantSortOrderDisplay, static () => false);
        // Right below Meter records, your own values in the bottom bar, picked one by one by the meter's headings (the user's
        // wish, 21 Dec 2026; SettingsFlyoutViewModel.FooterColumnsShown), Taken*, UHS* and Rec.* (you and your party's,
        // FooterPartyColumnsShown) each right after its own with the bar's hover text; the submenu stays open, its row says
        // how many show.
        var footer = Rows(MeterFooterMenu);
        var footerColumns = SettingsRows.Row();
        footer.Tip(footerColumns, "Settings_FooterColumnsTip");
        var footerRows = new SettingsRows(vm, footerColumns.Items);
        string[] headings =
        [
            "ColumnHeader_Dps", "ColumnHeader_Damage", "ColumnHeader_Hps", "ColumnHeader_Healing", "ColumnHeader_DamageTaken", "ColumnHeader_UnhealedHealth",
            "ColumnHeader_RecoveryTime", "ColumnHeader_Aggro", "ColumnHeader_Stagger", "ColumnHeader_Kills", "ColumnHeader_LastHits", "ColumnHeader_Credited",
            "ColumnHeader_Deaths", "ColumnHeader_TimeAlive", "ColumnHeader_DpsAlive", "ColumnHeader_CombatPower", "ColumnHeader_GearScore", "ColumnHeader_BossShare",
        ];
        foreach (var (column, heading) in Enum.GetValues<CombatantSortMetric>().Zip(headings))
        {
            footerRows.ShowHide(heading, () => Array.IndexOf(vm.FooterColumnsShown, column) >= 0, _ => vm.ToggleFooterColumn(column));
            if (column switch
                {
                    CombatantSortMetric.DamageTaken => "Footer_DamageTaken",
                    CombatantSortMetric.UnhealedHealth => "Footer_UnhealedHealth",
                    CombatantSortMetric.RecoveryTime => "Footer_RecoveryTime",
                    _ => null,
                } is { } starred)
                footerRows.ShowHide(starred, () => Array.IndexOf(vm.FooterPartyColumnsShown, column) >= 0, _ => vm.ToggleFooterColumn(column, party: true));
        }
        footer.Add(footerColumns, () =>
        {
            SetRowHeader(footerColumns, vm.Localization["Settings_FooterColumns"], vm.FooterColumnsDisplay);
            footerRows.Refresh();
        });
        // Below them the dungeon overview (the table) and the list of boss fights under it, each shown at first and hidden on
        // its own; both hidden, the meter shows only its boss fight (the user's wish, 17 Dec 2026).
        var overview = Rows(MeterOverviewMenu);
        overview.ShowHide("Settings_MeterOverview", () => vm.MeterShowsDungeonOverview, on => vm.MeterShowsDungeonOverview = on);
        overview.ShowHide("Settings_MeterBossFightList", () => vm.MeterShowsBossFightList, on => vm.MeterShowsBossFightList = on);
        // Right below them the solo meter (the user's wish, 21 Dec 2026): its columns picked one by one by the details' names
        // (SettingsFlyoutViewModel.SoloColumnsShown), the submenu staying open, its row saying how many show; then Always.
        var solo = Rows(MeterSoloMenu);
        var soloColumns = SettingsRows.Row();
        solo.Tip(soloColumns, "Settings_SoloMeterColumnsTip");
        var soloRows = new SettingsRows(vm, soloColumns.Items);
        (string Heading, string Tip)[] skillHeadings =
        [
            ("ColumnHeader_Dps", "ColumnHeader_DpsTip"), ("ColumnHeader_Damage", "ColumnHeader_DamageTip"), ("ColumnHeader_Hps", "ColumnHeader_HpsTip"),
            ("ColumnHeader_Healing", "ColumnHeader_HealingTip"), ("Column_Direct", "SkillColumn_DirectTip"), ("MetricShort_PeriodicDamage", "SkillColumn_PeriodicDamageTip"),
            ("Column_Max", "SkillColumn_MaxTip"), ("Column_Min", "SkillColumn_MinTip"), ("Column_Average", "SkillColumn_AverageTip"), ("Metric_HitCount", "SkillColumn_HitsTip"),
            ("MetricShort_PeriodicHits", "SkillColumn_PeriodicHitsTip"), ("Column_Share", "SkillColumn_ShareTip"), ("Column_Stagger", "Column_StaggerTip"),
            ("Stat_Critical", "SkillColumn_CriticalTip"), ("Stat_Perfect", "SkillColumn_PerfectTip"), ("Stat_Smite", "SkillColumn_SmiteTip"),
            ("Stat_MultiHit", "SkillColumn_MultiHitTip"), ("Stat_Front", "SkillColumn_FrontTip"), ("Stat_Back", "SkillColumn_BackTip"), ("Stat_Parry", "SkillColumn_ParryTip"),
            ("Stat_PerfectParry", "SkillColumn_PerfectParryTip"), ("Stat_Block", "SkillColumn_BlockTip"), ("Stat_PerfectBlock", "SkillColumn_PerfectBlockTip"),
            ("Stat_Endurance", "SkillColumn_EnduranceTip"), ("Stat_Regeneration", "SkillColumn_RegenerationTip"), ("Stat_Evade", "SkillColumn_EvadeTip"),
            ("Stat_Invincible", "Stat_InvincibleTip"), ("Metric_DirectHealing", "SkillColumn_DirectHealingTip"), ("MetricShort_Hot", "SkillColumn_PeriodicHealingTip"),
            ("MetricShort_DrainHeal", "SkillColumn_DrainHealingTip"),
        ];
        foreach (var (column, (heading, tip)) in Enum.GetValues<SkillColumn>().Zip(skillHeadings))
            soloRows.ShowHide(heading, () => Array.IndexOf(vm.SoloColumnsShown, column) >= 0, _ => vm.ToggleSoloColumn(column), tip);
        solo.Add(soloColumns, () =>
        {
            SetRowHeader(soloColumns, vm.Localization["Settings_SoloMeterColumns"], vm.SoloColumnsDisplay);
            soloRows.Refresh();
        });
        solo.OnOff("Settings_SoloMeterAlways", () => vm.AlwaysShowSoloMeter, on => vm.AlwaysShowSoloMeter = on);
        // On the target status bar, right below its switch, shown at first (the user's wish, 25 Dec 2026).
        Rows(MeterPaceLineMenu).ShowHide("Settings_PaceLine", () => vm.ShowPaceLine, on => vm.ShowPaceLine = on);
        // Each player's deaths beside their name, as the group frame has them, shown at first (the user's wish, 7 Dec 2026);
        // then the Sum row of the whole table under it, whatever the party rows below (the user's wish, 19 Dec 2026), and the
        // one under each boss fight's players, both off at first.
        Rows(MeterDeathsMenu).ShowHide("Settings_MeterDeaths", () => vm.MeterShowDeaths, on => vm.MeterShowDeaths = on);
        var sums = Rows(MeterBossSumMenu);
        sums.OnOff("Settings_OverviewSumRow", () => vm.ShowOverviewSumRow, on => vm.ShowOverviewSumRow = on);
        sums.OnOff("Settings_BossSumRow", () => vm.ShowBossSumRow, on => vm.ShowBossSumRow = on);
        // In a force each player's party number (a box before the class icon), the rows grouped by party, a Sum row under each
        // party: each needs the one before (faded while it's off), all off at first (b124).
        var party = Rows(MeterPartyMenu);
        party.ShowHide("Settings_MeterPartyNumbers", () => vm.MeterShowPartyNumbers, on => vm.MeterShowPartyNumbers = on);
        party.OnOff("Settings_MeterGroupByParty", () => vm.MeterGroupByParty, on => vm.MeterGroupByParty = on, enabled: () => vm.MeterShowPartyNumbers);
        party.OnOff("Settings_PartySumRows", () => vm.ShowPartySumRows, on => vm.ShowPartySumRows = on,
            enabled: () => vm.MeterShowPartyNumbers && vm.MeterGroupByParty);
        Rows(MeterClickableMenu).Clickable(SettingsFlyoutViewModel.MeterKey);
        // The ping graph and the FPS graph under the footer: their lines smooth or not, and how often the FPS is measured.
        Rows(MeterPingMenu).OnOff("Settings_SmoothCurve", () => vm.PingGraphSmooth, on => vm.PingGraphSmooth = on);
        var frameRate = Rows(MeterFrameRateMenu);
        frameRate.Slider("Settings_FrameRatePoll", () => vm.FrameRatePollMilliseconds, milliseconds => vm.FrameRatePollMilliseconds = milliseconds,
            min: 100, max: 2_000, step: 50, unit: " ms", live: false);
        frameRate.OnOff("Settings_SmoothCurve", () => vm.FrameRateGraphSmooth, on => vm.FrameRateGraphSmooth = on);
        FooterGraphsVisuals(MeterFooterGraphsMenu);
        // The odyle energy in the bottom bar: shown as in the game, as rewards or as runs with premium (the choices in a
        // submenu), and what one reward costs.
        var odyle = Rows(MeterOdyleMenu);
        var odyleShown = SettingsRows.Row();
        odyle.Tip(odyleShown, "Settings_OdyleDisplayTip");
        RebuildTaggedMenuItems(odyleShown, SettingsFlyoutViewModel.OdyleDisplayOptions, display => vm.Localization[$"Settings_OdyleDisplay_{display}"],
            static display => display, static _ => false, (sender, _) =>
            {
                if (sender is MenuItem { Tag: OdyleDisplay display })
                    vm.OdyleDisplay = display;
            });
        odyle.Add(odyleShown, () =>
        {
            SetRowHeader(odyleShown, vm.Localization["Settings_OdyleDisplay"], vm.Localization[$"Settings_OdyleDisplay_{vm.OdyleDisplay}"]);
            RefreshTaggedMenuCheckmarks<OdyleDisplay>(odyleShown, display => display == vm.OdyleDisplay);
        });
        odyle.Slider("Settings_OdylePerReward", () => vm.OdylePerReward, cost => vm.OdylePerReward = cost, min: 5, max: 200, step: 5, unit: "", live: false);
        MeterVisuals(MeterVisualsMenu);

        _sections.Add(new GroupFrameSettingsMenu(vm, GroupFrameEnableMenu.Items, GroupFrameRows.Enable));
        _sections.Add(new GroupFrameSettingsMenu(vm, GroupFrameMenu.Items, GroupFrameRows.Display | GroupFrameRows.Clickable));
        _sections.Add(new GroupFrameSettingsMenu(vm, GroupFrameAuraMenu.Items, GroupFrameRows.Auras | GroupFrameRows.AuraOpacity));
        _sections.Add(new GroupFrameSettingsMenu(vm, GroupFrameAlertMenu.Items, GroupFrameRows.Alert));
        _sections.Add(new GroupFrameSettingsMenu(vm, GroupFrameLootMenu.Items, GroupFrameRows.Loot));
        _sections.Add(new GroupFrameSettingsMenu(vm, GeneralLootMenu.Items, GroupFrameRows.Loot));
        _sections.Add(new GroupFrameSettingsMenu(vm, GeneralDebuffsMenu.Items, GroupFrameRows.LearnDebuffs));
        _sections.Add(new GroupFrameSettingsMenu(vm, GroupFrameVisualsMenu.Items, GroupFrameRows.Visuals));

        Rows(SkillMonitorEnableMenu).OnOff("Settings_SkillMonitor_Enable", () => vm.SkillMonitorEnabled, on => vm.SkillMonitorEnabled = on);
        // Whose buffs and debuffs it shows (cooldowns are always yours), above where it takes clicks.
        var monitor = Rows(SkillMonitorMenu);
        monitor.OnOff("Settings_SkillMonitor_BuffsFromAnyone", () => vm.SkillMonitorBuffsFromAnyone, on => vm.SkillMonitorBuffsFromAnyone = on);
        monitor.OnOff("Settings_SkillMonitor_DebuffsFromAnyone", () => vm.SkillMonitorDebuffsFromAnyone, on => vm.SkillMonitorDebuffsFromAnyone = on);
        monitor.Clickable(SettingsFlyoutViewModel.SkillMonitorKey);
        SkillMonitorVisuals(SkillMonitorVisualsMenu);

        _sections.Add(new FightGraphsSettingsMenu(vm, FightGraphsEnableMenu.Items, FightGraphsRows.Enable));
        _sections.Add(new FightGraphsSettingsMenu(vm, FightGraphsMenu.Items, FightGraphsRows.Display | FightGraphsRows.Clickable));
        _sections.Add(new FightGraphsSettingsMenu(vm, FightGraphsVisualsMenu.Items, FightGraphsRows.Visuals | FightGraphsRows.Growth));

        Rows(HiddenCubesEnableMenu).OnOff("Settings_SkillMonitor_Enable", () => vm.HiddenCubesEnabled, on => vm.HiddenCubesEnabled = on);
        HiddenCubesSound(HiddenCubesMenu);
        Rows(HiddenCubesMenu).Clickable(SettingsFlyoutViewModel.HiddenCubesKey);
        HiddenCubesVisuals(HiddenCubesVisualsMenu);

        // The pet farming frame's tab: on or off; how many pets it lists at most and for how long (beside the on/off, so they
        // can be set with the frame off: the map rings only those pets' creatures, and only on this tab since build 111);
        // where each line's arrow and distance go (the group frame's labels, its own hover texts), its sound, where it takes
        // clicks; then its Visuals.
        var petsOn = Rows(PetFarmingEnableMenu);
        petsOn.OnOff("Settings_SkillMonitor_Enable", () => vm.PetFarmingEnabled, on => vm.PetFarmingEnabled = on);
        petsOn.Slider("Settings_PetFarming_TrackedPets", () => vm.PetFarmingTrackedPets, count => vm.PetFarmingTrackedPets = count, min: 1, max: 16, step: 1, unit: "");
        // How long, in the language's own unit ("5분" in Korean).
        string Minutes(int minutes) => string.Format(System.Globalization.CultureInfo.CurrentCulture, vm.Localization["Settings_Minutes"], minutes);
        petsOn.Slider("Settings_PetFarming_ListedMinutes", () => vm.PetFarmingListedMinutes, minutes => vm.PetFarmingListedMinutes = minutes, min: 1, max: 60, step: 1,
            text: Minutes);
        var pets = Rows(PetFarmingMenu);
        pets.SideToggle("Settings_GroupFrame_ArrowSide", () => vm.PetFarmingArrowSide, side => vm.PetFarmingArrowSide = side, tip: "Settings_PetFarming_ArrowSideTip");
        pets.SideToggle("Settings_GroupFrame_DistanceSide", () => vm.PetFarmingDistanceSide, side => vm.PetFarmingDistanceSide = side,
            tip: "Settings_PetFarming_DistanceSideTip");
        PetFarmingSound(pets);
        pets.Clickable(SettingsFlyoutViewModel.PetFarmingKey);
        PetFarmingVisuals(PetFarmingVisualsMenu);

        // The map frame's tab: on or off, what it shows, where it takes clicks; then its opacity. The pets' creatures and how
        // wide their rings' gold line is (which pets, and for how long, the pet farming tab sets: the user's wish, 3 Dec 2026;
        // the width rather than the size across: their wish of 4 Dec 2026).
        Rows(MapEnableMenu).OnOff("Settings_SkillMonitor_Enable", () => vm.MapEnabled, on => vm.MapEnabled = on);
        var map = Rows(MapMenu);
        map.ShowHide("Settings_Map_ShowPets", () => vm.MapShowPets, on => vm.MapShowPets = on);
        map.Slider("Settings_Map_PetRingWidth", () => vm.MapPetRingWidth, width => vm.MapPetRingWidth = width, min: 1, max: 10, step: 1, unit: " px");
        map.ShowHide("Settings_Map_ShowCubes", () => vm.MapShowCubes, on => vm.MapShowCubes = on);
        map.ShowHide("Settings_Map_ShowSafeSquare", () => vm.MapShowSafeSquare, on => vm.MapShowSafeSquare = on);
        // The players Players in sight lists (never one in stealth) as their class icons, enemy and allied ones and your
        // party and force each shown or not, your legion's green rings shown or not and how wide those and the blue ones are
        // (one slider for both: the user's wish, 3 Dec 2026), how many players at most (Players shown, the user's wish of the
        // same day), and how large the icons are; how large the cubes' diamonds are and the arrows (cubes' and players'
        // alike); each player's rank on their icon or not, and where (the choices in a submenu, as the odyle's).
        map.ShowHide("Settings_Map_ShowEnemies", () => vm.MapShowEnemies, on => vm.MapShowEnemies = on);
        map.ShowHide("Settings_Map_ShowAllies", () => vm.MapShowAllies, on => vm.MapShowAllies = on);
        map.ShowHide("Settings_Map_ShowGroup", () => vm.MapShowGroup, on => vm.MapShowGroup = on);
        // Then your party by HP, the lowest on top: a click goes through Auto (while your character is a Cleric), On and Off
        // as the recovery time column's, ticked as it applies now; and the Low HP ring's share, Off at 0 (the user's wishes,
        // 16 Dec 2026).
        map.Toggle("Settings_Map_PartyByHp", () => vm.MapPartyByHp = vm.MapPartyByHp switch
            {
                AggroColumnMode.Auto => AggroColumnMode.Show,
                AggroColumnMode.Show => AggroColumnMode.Hide,
                _ => AggroColumnMode.Auto,
            },
            () => vm.Localization[vm.MapPartyByHp == AggroColumnMode.Auto ? "Settings_MainMetricVisibility_Auto"
                : vm.MapOrdersPartyByHp ? "Settings_SkillMonitor_On" : "Settings_SkillMonitor_Off"],
            () => vm.MapOrdersPartyByHp);
        map.Slider("Settings_Map_LowHp", () => vm.MapLowHpPercent, percent => vm.MapLowHpPercent = percent, min: 0, max: 95, step: 5,
            text: percent => percent == 0 ? vm.Localization["Settings_SkillMonitor_Off"] : $"{percent}%");
        map.ShowHide("Settings_Map_ShowLegion", () => vm.MapShowLegion, on => vm.MapShowLegion = on);
        map.Slider("Settings_Map_RingWidth", () => vm.MapRingWidth, width => vm.MapRingWidth = width, min: 1, max: 8, step: 1, unit: " px");
        map.Slider("Settings_Map_MaxPlayers", () => vm.MapMaxPlayers, count => vm.MapMaxPlayers = count, min: 5, max: 300, step: 5, unit: "");
        map.Slider("Settings_Map_PlayerIconSize", () => vm.MapPlayerIconSize, size => vm.MapPlayerIconSize = size, min: 12, max: 40, step: 2, unit: " px");
        map.Slider("Settings_Map_CubeIconSize", () => vm.MapCubeIconSize, size => vm.MapCubeIconSize = size, min: 8, max: 40, step: 2, unit: " px");
        map.Slider("Settings_Map_ArrowSize", () => vm.MapArrowSize, size => vm.MapArrowSize = size, min: 8, max: 32, step: 2, unit: " px");
        map.ShowHide("Settings_Map_ShowRanks", () => vm.MapShowRanks, on => vm.MapShowRanks = on);
        var placement = SettingsRows.Row();
        map.Tip(placement, "Settings_Map_RankPlacementTip");
        RebuildTaggedMenuItems(placement, Enum.GetValues<MapRankPlacement>(), where => vm.Localization[$"Settings_Map_RankPlacement_{where}"], static where => where,
            static _ => false, (sender, _) =>
            {
                if (sender is MenuItem { Tag: MapRankPlacement where })
                    vm.MapRankPlacement = where;
            });
        map.Add(placement, () =>
        {
            SetRowHeader(placement, vm.Localization["Settings_Map_RankPlacement"], vm.Localization[$"Settings_Map_RankPlacement_{vm.MapRankPlacement}"]);
            RefreshTaggedMenuCheckmarks<MapRankPlacement>(placement, where => where == vm.MapRankPlacement);
        });
        // After the players' rows, how often the map is drawn anew (10-60 a second: the user's wish, 4 Dec 2026), then Use
        // momentum, Smooth position updates and Smooth player movement (General's rows too).
        map.Slider("Settings_Map_FrameRate", () => vm.MapFramesPerSecond, fps => vm.MapFramesPerSecond = fps, min: 10, max: 60, step: 5, unit: " fps");
        Movement(map);
        map.Clickable(SettingsFlyoutViewModel.MapKey);
        MapVisuals(MapVisualsMenu);

        // The PvP death recap's tab: on or off; which damage it counts, how many players it lists, how many skills each, how
        // long it stays after you respawn; where it takes clicks; then its Visuals.
        Rows(PvpRecapEnableMenu).OnOff("Settings_SkillMonitor_Enable", () => vm.PvpRecapEnabled, on => vm.PvpRecapEnabled = on);
        var recap = Rows(PvpRecapMenu);
        DamageCounted(recap);
        recap.Slider("Settings_PvpRecap_Players", () => vm.PvpRecapPlayers, count => vm.PvpRecapPlayers = count, min: 1, max: 5, step: 1, unit: "");
        recap.Slider("Settings_PvpRecap_Skills", () => vm.PvpRecapSkills, count => vm.PvpRecapSkills = count, min: 1, max: 10, step: 1, unit: "");
        recap.Slider("Settings_PvpRecap_AfterRespawn", () => vm.PvpRecapAfterRespawnSeconds, seconds => vm.PvpRecapAfterRespawnSeconds = seconds,
            min: 10, max: 60, step: 5, unit: " s");
        recap.Clickable(SettingsFlyoutViewModel.PvpRecapKey);
        PvpRecapVisuals(PvpRecapVisualsMenu);

        // Players in sight's tab: on or off; how many enemies and allies it lists, whether it leaves out your party and force,
        // its direction arrows, the damage it counts (the recap's), its sounds; where it takes clicks (last: the clickable rows
        // end every frame's tab); then its Visuals.
        Rows(PlayerListEnableMenu).OnOff("Settings_SkillMonitor_Enable", () => vm.PlayerListEnabled, on => vm.PlayerListEnabled = on);
        var players = Rows(PlayerListMenu);
        players.Slider("Settings_PlayerList_MaxEnemies", () => vm.PlayerListMaxEnemies, count => vm.PlayerListMaxEnemies = count, min: 1, max: 30, step: 1, unit: "");
        players.Slider("Settings_PlayerList_MaxAllies", () => vm.PlayerListMaxAllies, count => vm.PlayerListMaxAllies = count, min: 0, max: 30, step: 1, unit: "");
        players.OnOff("Settings_PlayerList_HideGroup", () => vm.PlayerListHideGroup, on => vm.PlayerListHideGroup = on);
        players.OnOff("Settings_PlayerList_Arrows", () => vm.PlayerListShowArrows, on => vm.PlayerListShowArrows = on);
        DamageCounted(players);
        PlayerListSounds(players);
        players.Clickable(SettingsFlyoutViewModel.PlayerListKey);
        PlayerListVisuals(PlayerListVisualsMenu);

        // The MVP frame's tab: on or off and the pictures from the official website (beside the on/off, so they can be switched
        // off with the frame off: a scene that shows it asks for them too); where it takes clicks; then its Visuals.
        var mvpOn = Rows(MvpEnableMenu);
        mvpOn.OnOff("Settings_SkillMonitor_Enable", () => vm.MvpEnabled, on => vm.MvpEnabled = on);
        mvpOn.OnOff("Settings_Mvp_Pictures", () => vm.MvpPictures, on => vm.MvpPictures = on);
        Rows(MvpMenu).Clickable(SettingsFlyoutViewModel.MvpKey);
        MvpVisuals(MvpVisualsMenu);

        // The tab of the frame for Ludra's Trial: on or off (its button in the meter's title line too), then its Visuals.
        Rows(LudraTrialEnableMenu).OnOff("Settings_SkillMonitor_Enable", () => vm.LudraTrialEnabled, on => vm.LudraTrialEnabled = on);
        LudraTrialVisuals(LudraTrialVisualsMenu);

        // The tab of the frame "Next mechanic": on or off (its button in the meter's title line too), whether it tells what
        // comes next or only what the server does, whether it shows only what to do, then its Visuals.
        Rows(NextMechanicEnableMenu).OnOff("Settings_SkillMonitor_Enable", () => vm.NextMechanicEnabled, on => vm.NextMechanicEnabled = on);
        var nextMechanic = Rows(NextMechanicMenu);
        nextMechanic.OnOff("Settings_NextMechanic_Forecast", () => vm.NextMechanicForecast, on => vm.NextMechanicForecast = on);
        nextMechanic.OnOff("Settings_NextMechanic_ToDoOnly", () => vm.NextMechanicToDoOnly, on => vm.NextMechanicToDoOnly = on);
        NextMechanicVisuals(NextMechanicVisualsMenu);

        // The tab of the frame "World bosses": on or off (its button in the meter's title line too), whether it shows the next
        // three, how many minutes before a boss comes its notice begins, the notices' sound, the second reminder, then its Visuals.
        // The bosses are WorldBossListView's.
        Rows(WorldBossesEnableMenu).OnOff("Settings_SkillMonitor_Enable", () => vm.WorldBossesEnabled, on => vm.WorldBossesEnabled = on);
        var worldBosses = Rows(WorldBossesMenu);
        worldBosses.OnOff("Settings_WorldBosses_NextThree", () => vm.WorldBossesNextThree, on => vm.WorldBossesNextThree = on);
        worldBosses.Slider("Settings_WorldBosses_Minutes", () => vm.WorldBossesMinutes, minutes => vm.WorldBossesMinutes = minutes, min: 1, max: 60, step: 1, text: Minutes);
        WorldBossesSound(worldBosses);
        WorldBossesVisuals(WorldBossesVisualsMenu);

        // The tab of the frames "Battle royale" and "Leader board" (both gears open it): each on or off (its button in the meter's
        // title line too), then its rows, the leader board's with how many players it lists.
        Rows(BattleRoyaleEnableMenu).OnOff("Settings_SkillMonitor_Enable", () => vm.BattleRoyaleEnabled, on => vm.BattleRoyaleEnabled = on);
        BattleRoyaleVisuals(BattleRoyaleMenu);
        Rows(LeaderBoardEnableMenu).OnOff("Settings_SkillMonitor_Enable", () => vm.LeaderBoardEnabled, on => vm.LeaderBoardEnabled = on);
        Rows(LeaderBoardMenu).Slider("Settings_LeaderBoard_Rows", () => vm.LeaderBoardRows, count => vm.LeaderBoardRows = count, min: 1, max: 30, step: 1, unit: "");
        LeaderBoardVisuals(LeaderBoardMenu);

        // The lookups, and the pause before each call to the website: 0.5–10 s in 0.1 s steps (its warning is in the XAML).
        var twins = Rows(TwinLookupMenu);
        twins.OnOff("Settings_DigitalTwins", () => vm.LookUpDigitalTwins, on => vm.LookUpDigitalTwins = on);
        // The library's check box beside "Update myself", by its label.
        twins.OnOff("TwinLibrary_UpdateMyselfOnStart", () => vm.UpdateMyselfOnStart, on => vm.UpdateMyselfOnStart = on);
        // As the check box at the top of the library's twin and comparison tabs and of the details' Digital twin tab.
        twins.OnOff("TwinLibrary_UseSeenLevels", () => vm.UseSeenSkillLevels, on => vm.UseSeenSkillLevels = on);
        twins.Slider("Settings_TwinLookupPause", () => (int)Math.Round(vm.TwinLookupPauseSeconds * 10), tenths => vm.TwinLookupPauseSeconds = tenths / 10d,
            min: 5, max: 100, step: 1, text: static tenths => (tenths / 10d).ToString("0.0", System.Globalization.CultureInfo.CurrentCulture) + " s");
        Rows(TwinLibraryMenu).Clickable(SettingsFlyoutViewModel.TwinLibraryKey);
        TwinLibraryVisuals(TwinLibraryVisualsMenu);

        // The tab of the player history and the player recap frame (both gears open it): the history's rows; then the recap
        // on or off, whether it lists your force's players and the join requests (the user's wish, 17 Dec 2026; right below
        // it, faded with the frame's other rows while it's off), and its rows as in the Visuals tab.
        PlayerHistoryVisuals(PlayerHistoryMenu);
        Rows(PlayerRecapEnableMenu).OnOff("Settings_SkillMonitor_Enable", () => vm.PlayerRecapEnabled, on => vm.PlayerRecapEnabled = on);
        var playerRecap = Rows(PlayerRecapMenu);
        playerRecap.ShowHide("Settings_PlayerRecapForce", () => vm.PlayerRecapShowsForceMembers, on => vm.PlayerRecapShowsForceMembers = on);
        playerRecap.ShowHide("Settings_PlayerRecapJoinRequests", () => vm.PlayerRecapShowsJoinRequests, on => vm.PlayerRecapShowsJoinRequests = on);
        PlayerRecapVisuals(PlayerRecapMenu);

        // The explorer's tab: what its plane shows (the skip badges' form, the buff and debuff marks), where it takes clicks,
        // then its Visuals (its target and loop length are in its window).
        var explorer = Rows(RotationExplorerMenu);
        explorer.OnOff("Settings_RotationExplorer_LeftOutPercent", () => vm.RotationExplorerLeftOutAsPercent, on => vm.RotationExplorerLeftOutAsPercent = on);
        explorer.OnOff("Settings_RotationExplorer_BuffStarts", () => vm.RotationExplorerBuffStarts, on => vm.RotationExplorerBuffStarts = on);
        explorer.OnOff("Settings_RotationExplorer_BuffEnds", () => vm.RotationExplorerBuffEnds, on => vm.RotationExplorerBuffEnds = on);
        explorer.OnOff("Settings_RotationExplorer_DebuffStarts", () => vm.RotationExplorerDebuffStarts, on => vm.RotationExplorerDebuffStarts = on);
        explorer.OnOff("Settings_RotationExplorer_DebuffEnds", () => vm.RotationExplorerDebuffEnds, on => vm.RotationExplorerDebuffEnds = on);
        explorer.Clickable(SettingsFlyoutViewModel.RotationExplorerKey);
        RotationExplorerVisuals(RotationExplorerVisualsMenu);

        // Recording all packets, and saving them where the user picks.
        var debugging = Rows(DebuggingMenu);
        var record = SettingsRows.Toggle(ToggleRecording);
        debugging.Tip(record, "Settings_Debug_StartRecordingTip");
        debugging.Add(record, () =>
        {
            var recording = PacketRecording.IsRecording;
            RefreshToggleMenuItem(record, vm.Localization[recording ? "Settings_Debug_StopRecording" : "Settings_Debug_StartRecording"],
                recording ? vm.Localization["Settings_Debug_Recording"] : string.Empty, recording);
        });
        var save = SettingsRows.Row();
        debugging.Tip(save, "Settings_Debug_SavePacketsTip");
        // Off until a recording exists: its hover text shows anyway.
        ToolTip.SetShowOnDisabled(save, true);
        save.Click += SavePacketsClicked;
        debugging.Add(save, () =>
        {
            save.Header = vm.Localization["Settings_Debug_SavePackets"];
            save.IsEnabled = PacketRecording.HasRecording;
        });

        // A feature's switch, above its tab's page (the user's wish, 18 Dec 2026): while it's disabled only the switch shows
        // of the tab, and the feature's name greys in the Frames column. The map's goes through Auto, Enabled and Disabled.
        // Not while the tour runs, as Overwrite and the like: its end puts the frames back by the features of its start.
        var feature = SettingsRows.Toggle(() =>
        {
            if (vm.TutorialRunning || FeatureOf(vm.Tab) is not { } key)
                return;
            if (key == SettingsFlyoutViewModel.MapKey)
                vm.MapFeature = SettingsRows.NextAuto(vm.MapFeature);
            else
                vm.SetFeatureEnabled(key, !vm.IsFeatureEnabled(key));
        });
        Rows(FeatureMenu).Add(feature, () =>
        {
            foreach (var button in FrameTabsPanel.Children.OfType<ToggleButton>())
                button.Classes.Set("off", !vm.IsFeatureEnabled(button.Tag!.ToString()!));
            var key = FeatureOf(vm.Tab);
            var (on, map) = (key is null || vm.IsFeatureEnabled(key), key == SettingsFlyoutViewModel.MapKey);
            (FeatureMenu.IsVisible, Pages.IsVisible) = (key is not null, on);
            ToolTip.SetTip(feature, vm.Localization[map ? "Settings_Feature_MapTip" : "Settings_FeatureTip"]);
            if (key is not null)
                RefreshToggleMenuItem(feature, vm.Localization[SettingsFlyoutViewModel.FrameLabelKey(key)], vm.Localization[map && vm.MapFeature == AggroColumnMode.Auto
                    ? "Settings_MainMetricVisibility_Auto" : on ? "Settings_Feature_Enabled" : "Settings_Feature_Disabled"], on);
        });

        RefreshSections();
    }

    // The feature a tab is the settings of, by its frame's key (the tabs are named as the frames); none for the meter's and
    // the app's tabs.
    private static string? FeatureOf(SettingsTab tab) =>
        SettingsFlyoutViewModel.Features.Contains(tab.ToString()) ? tab.ToString() : null;

    private void RefreshSections()
    {
        foreach (var section in _sections)
            section.Refresh();
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        _viewModel?.PropertyChanged -= OnViewModelPropertyChanged;
        _localization?.LanguageChanged -= OnLocalizationLanguageChanged;

        _viewModel = ViewModel;
        _localization = _viewModel?.Localization;

        _viewModel?.PropertyChanged += OnViewModelPropertyChanged;
        _localization?.LanguageChanged += OnLocalizationLanguageChanged;

        RebuildTopmostMenuItems();
        RebuildVisibleRowsMenuItems();
        RebuildCombatantStatisticsScopeMenuItems();
        RebuildCombatantSortMetricMenuItems();
        RebuildMainMetricVisibilityMenuItems();
        RebuildEncounterTimeDisplayFormatMenuItems();
        RebuildSceneKindMenuItems();
        RefreshColumnHeadersMenuItem();
        RefreshOverhealingMenuItem();
        RefreshCompactMainMetricsMenuItem();
        RefreshFocusStatusBarMenuItem();
        RebuildBossTimeLimitMenuItems();
        RefreshUpdateAutomaticallyMenuItem();
        RebuildPlayerNameSettingsMenuItems();
        BuildSections();
        RebuildLanguageMenuItems();
        ShowSkillMonitorSettings();
        ShowBossAttacks();
        ShowWorldBosses();
        ShowPatchNotes();
    }

    // The patch notes of the version picked in the System tab, a line each: headings, group lines and bullets (a dot beside
    // a bullet's lines), bold and italic where the notes mark them. Selectable, to copy a line.
    private void ShowPatchNotes()
    {
        PatchNotesPanel.Children.Clear();
        foreach (var block in ViewModel?.SelectedPatchNotes?.Section.Blocks ?? [])
        {
            var text = new SelectableTextBlock { Classes = { "PatchNote", block.Kind.ToString() } };
            foreach (var run in block.Runs)
            {
                var inline = new Avalonia.Controls.Documents.Run(run.Text);
                if (run.Bold)
                    inline.FontWeight = Avalonia.Media.FontWeight.Bold;
                if (run.Italic)
                    inline.FontStyle = Avalonia.Media.FontStyle.Italic;
                text.Inlines!.Add(inline);
            }

            PatchNotesPanel.Children.Add(block.Kind == PatchNotes.Kind.Bullet
                ? new DockPanel { Children = { new TextBlock { Classes = { "PatchNoteDot" }, Text = "•" }, text } }
                : text);
        }
    }

    private void OnLocalizationLanguageChanged(object? sender, EventArgs e)
    {
        RebuildTopmostMenuItems();
        RebuildVisibleRowsMenuItems();
        RebuildCombatantStatisticsScopeMenuItems();
        RebuildCombatantSortMetricMenuItems();
        RebuildMainMetricVisibilityMenuItems();
        RebuildEncounterTimeDisplayFormatMenuItems();
        RebuildSceneKindMenuItems();
        RefreshColumnHeadersMenuItem();
        RefreshOverhealingMenuItem();
        RefreshCompactMainMetricsMenuItem();
        RefreshFocusStatusBarMenuItem();
        RebuildBossTimeLimitMenuItems();
        RefreshUpdateAutomaticallyMenuItem();
        RebuildPlayerNameSettingsMenuItems();
        BuildSections();
        RebuildLanguageMenuItems();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        // Cheap: a row whose texts and tick haven't changed stays as it is.
        RefreshSections();
        switch (e.PropertyName)
        {
            case nameof(SettingsFlyoutViewModel.Tab):
                ShowSkillMonitorSettings();
                ShowBossAttacks();
                ShowWorldBosses();
                // Each tab opens at its top: the tabs share the page's scroll (System's patch notes run several pages).
                PageScroll.Offset = default;
                break;
            case nameof(SettingsFlyoutViewModel.SkillMonitorFeatureEnabled):
                ShowSkillMonitorSettings();
                break;
            case nameof(SettingsFlyoutViewModel.NextMechanicFeatureEnabled):
                ShowBossAttacks();
                break;
            case nameof(SettingsFlyoutViewModel.WorldBossesFeatureEnabled):
                ShowWorldBosses();
                break;
            case nameof(SettingsFlyoutViewModel.SelectedPatchNotes):
                ShowPatchNotes();
                break;
            case nameof(SettingsFlyoutViewModel.TopmostMode):
            case nameof(SettingsFlyoutViewModel.TopmostModeDisplay):
                RefreshTopmostHeader();
                RefreshTopmostCheckmarks();
                break;
            case nameof(SettingsFlyoutViewModel.MaxVisibleCombatantRows):
            case nameof(SettingsFlyoutViewModel.MaxVisibleCombatantRowsDisplay):
                RefreshVisibleRowsHeader();
                RefreshVisibleRowsCheckmarks();
                break;
            case nameof(SettingsFlyoutViewModel.CombatantStatisticsScope):
            case nameof(SettingsFlyoutViewModel.CombatantStatisticsScopeDisplay):
                RefreshCombatantStatisticsScopeHeader();
                RefreshCombatantStatisticsScopeCheckmarks();
                break;
            case nameof(SettingsFlyoutViewModel.CombatantSortMetric):
            case nameof(SettingsFlyoutViewModel.CombatantSortMetricDisplay):
                RefreshCombatantSortMetricHeader();
                RefreshCombatantSortMetricCheckmarks();
                break;
            case nameof(SettingsFlyoutViewModel.ShowDamagePerSecondColumn):
            case nameof(SettingsFlyoutViewModel.ShowDamagePerSecondColumnDisplay):
            case nameof(SettingsFlyoutViewModel.ShowDamageColumn):
            case nameof(SettingsFlyoutViewModel.ShowDamageColumnDisplay):
            case nameof(SettingsFlyoutViewModel.ShowHealingPerSecondColumn):
            case nameof(SettingsFlyoutViewModel.ShowHealingPerSecondColumnDisplay):
            case nameof(SettingsFlyoutViewModel.ShowHealingColumn):
            case nameof(SettingsFlyoutViewModel.ShowHealingColumnDisplay):
            case nameof(SettingsFlyoutViewModel.ShowDamageTakenColumn):
            case nameof(SettingsFlyoutViewModel.ShowDamageTakenColumnDisplay):
            case nameof(SettingsFlyoutViewModel.ShowUnhealedHealthColumn):
            case nameof(SettingsFlyoutViewModel.ShowUnhealedHealthColumnDisplay):
            case nameof(SettingsFlyoutViewModel.ShowRecoveryTimeColumn):
            case nameof(SettingsFlyoutViewModel.ShowRecoveryTimeColumnDisplay):
            case nameof(SettingsFlyoutViewModel.ShowAggroColumn):
            case nameof(SettingsFlyoutViewModel.ShowAggroColumnDisplay):
            case nameof(SettingsFlyoutViewModel.ShowStaggerColumn):
            case nameof(SettingsFlyoutViewModel.ShowStaggerColumnDisplay):
            case nameof(SettingsFlyoutViewModel.ShowKillsColumn):
            case nameof(SettingsFlyoutViewModel.ShowKillsColumnDisplay):
            case nameof(SettingsFlyoutViewModel.ShowLastHitsColumn):
            case nameof(SettingsFlyoutViewModel.ShowLastHitsColumnDisplay):
            case nameof(SettingsFlyoutViewModel.ShowCreditedColumn):
            case nameof(SettingsFlyoutViewModel.ShowCreditedColumnDisplay):
            case nameof(SettingsFlyoutViewModel.ShowDeathsColumn):
            case nameof(SettingsFlyoutViewModel.ShowDeathsColumnDisplay):
            case nameof(SettingsFlyoutViewModel.ShowTimeAliveColumn):
            case nameof(SettingsFlyoutViewModel.ShowTimeAliveColumnDisplay):
            case nameof(SettingsFlyoutViewModel.ShowDamagePerSecondAliveColumn):
            case nameof(SettingsFlyoutViewModel.ShowDamagePerSecondAliveColumnDisplay):
            case nameof(SettingsFlyoutViewModel.ShowCombatPowerColumn):
            case nameof(SettingsFlyoutViewModel.ShowCombatPowerColumnDisplay):
            case nameof(SettingsFlyoutViewModel.ShowGearScoreColumn):
            case nameof(SettingsFlyoutViewModel.ShowGearScoreColumnDisplay):
            case nameof(SettingsFlyoutViewModel.ShowBossShareColumn):
            case nameof(SettingsFlyoutViewModel.ShowBossShareColumnDisplay):
            case nameof(SettingsFlyoutViewModel.ShowTotalDamagePerSecond):
            case nameof(SettingsFlyoutViewModel.ShowTotalDamagePerSecondDisplay):
            case nameof(SettingsFlyoutViewModel.MainMetricVisibilityDisplay):
                RefreshMainMetricVisibilityMenuItems();
                break;
            case nameof(SettingsFlyoutViewModel.ShowColumnHeaders):
            case nameof(SettingsFlyoutViewModel.ShowColumnHeadersDisplay):
                RefreshColumnHeadersMenuItem();
                break;
            case nameof(SettingsFlyoutViewModel.IncludeOverhealing):
            case nameof(SettingsFlyoutViewModel.IncludeOverhealingDisplay):
                RefreshOverhealingMenuItem();
                break;
            case nameof(SettingsFlyoutViewModel.EncounterTimeDisplayFormat):
            case nameof(SettingsFlyoutViewModel.EncounterTimeDisplayFormatDisplay):
                RefreshEncounterTimeDisplayFormatHeader();
                RefreshEncounterTimeDisplayFormatCheckmarks();
                break;
            case nameof(SettingsFlyoutViewModel.SceneKind):
            case nameof(SettingsFlyoutViewModel.SceneKindDisplay):
                RefreshSceneKindHeader();
                RefreshSceneKindCheckmarks();
                break;
            case nameof(SettingsFlyoutViewModel.UseCompactMainMetrics):
            case nameof(SettingsFlyoutViewModel.UseCompactMainMetricsDisplay):
                RefreshCompactMainMetricsMenuItem();
                break;
            case nameof(SettingsFlyoutViewModel.ShowFocusStatusBar):
            case nameof(SettingsFlyoutViewModel.ShowFocusStatusBarDisplay):
                RefreshFocusStatusBarMenuItem();
                break;
            case nameof(SettingsFlyoutViewModel.BossTimeLimitMinutes):
            case nameof(SettingsFlyoutViewModel.BossTimeLimitDisplay):
                RefreshBossTimeLimitHeader();
                RefreshTaggedMenuCheckmarks<int>(_bossTimeLimitMenuItem, minutes => minutes == ViewModel?.BossTimeLimitMinutes);
                break;
            case nameof(SettingsFlyoutViewModel.UpdateAutomatically):
            case nameof(SettingsFlyoutViewModel.UpdateAutomaticallyDisplay):
                RefreshUpdateAutomaticallyMenuItem();
                break;
            case nameof(SettingsFlyoutViewModel.ShowPlayerNames):
            case nameof(SettingsFlyoutViewModel.ShowPlayerNamesDisplay):
            case nameof(SettingsFlyoutViewModel.PlayerSelfMarkerDisplayMode):
            case nameof(SettingsFlyoutViewModel.PlayerSelfMarkerDisplayModeDisplay):
            case nameof(SettingsFlyoutViewModel.ShowPlayerShortServerName):
            case nameof(SettingsFlyoutViewModel.ShowPlayerShortServerNameDisplay):
            case nameof(SettingsFlyoutViewModel.ShowPlayerLegionName):
            case nameof(SettingsFlyoutViewModel.ShowPlayerLegionNameDisplay):
            case nameof(SettingsFlyoutViewModel.TintPlayerNamesByFaction):
            case nameof(SettingsFlyoutViewModel.TintPlayerNamesByFactionDisplay):
            case nameof(SettingsFlyoutViewModel.PlayerNameSettingsDisplay):
                RefreshPlayerNameSettingsMenuItems();
                break;
            case nameof(SettingsFlyoutViewModel.SelectedLanguage):
            case nameof(SettingsFlyoutViewModel.LanguageDisplay):
                RefreshLanguageHeader();
                RefreshLanguageCheckmarks();
                break;
        }
    }

    private void TopmostMenuItemLoaded(object? sender, RoutedEventArgs e)
    {
        if (sender is MenuItem mi && _topmostMenuItem != mi)
        {
            _topmostMenuItem = mi;
            RebuildTopmostMenuItems();
        }
    }

    private void VisibleRowsMenuItemLoaded(object? sender, RoutedEventArgs e)
    {
        if (sender is MenuItem mi && _visibleRowsMenuItem != mi)
        {
            _visibleRowsMenuItem = mi;
            RebuildVisibleRowsMenuItems();
        }
    }

    private void LanguageMenuItemLoaded(object? sender, RoutedEventArgs e)
    {
        if (sender is MenuItem mi && _languageMenuItem != mi)
        {
            _languageMenuItem = mi;
            RebuildLanguageMenuItems();
        }
    }

    private void CombatantStatisticsScopeMenuItemLoaded(object? sender, RoutedEventArgs e)
    {
        if (sender is MenuItem mi && _combatantStatisticsScopeMenuItem != mi)
        {
            _combatantStatisticsScopeMenuItem = mi;
            RebuildCombatantStatisticsScopeMenuItems();
        }
    }

    private void CombatantSortMetricMenuItemLoaded(object? sender, RoutedEventArgs e)
    {
        if (sender is MenuItem mi && _combatantSortMetricMenuItem != mi)
        {
            _combatantSortMetricMenuItem = mi;
            RebuildCombatantSortMetricMenuItems();
        }
    }

    private void SceneKindMenuItemLoaded(object? sender, RoutedEventArgs e)
    {
        if (sender is MenuItem mi && _sceneKindMenuItem != mi)
        {
            _sceneKindMenuItem = mi;
            RebuildSceneKindMenuItems();
        }
    }

    private void MainMetricVisibilityMenuItemLoaded(object? sender, RoutedEventArgs e)
    {
        if (sender is MenuItem mi && _mainMetricVisibilityMenuItem != mi)
        {
            _mainMetricVisibilityMenuItem = mi;
            RebuildMainMetricVisibilityMenuItems();
        }
    }

    private void EncounterTimeDisplayFormatMenuItemLoaded(object? sender, RoutedEventArgs e)
    {
        if (sender is MenuItem mi && _encounterTimeDisplayFormatMenuItem != mi)
        {
            _encounterTimeDisplayFormatMenuItem = mi;
            RebuildEncounterTimeDisplayFormatMenuItems();
        }
    }

    private void PlayerNameSettingsMenuItemLoaded(object? sender, RoutedEventArgs e)
    {
        if (sender is MenuItem mi && _playerNameSettingsMenuItem != mi)
        {
            _playerNameSettingsMenuItem = mi;
            RebuildPlayerNameSettingsMenuItems();
        }
    }

    private void ColumnHeadersMenuItemLoaded(object? sender, RoutedEventArgs e)
    {
        if (sender is MenuItem mi && _showColumnHeadersMenuItem != mi)
        {
            _showColumnHeadersMenuItem = mi;
            RefreshColumnHeadersMenuItem();
        }
    }

    private void OverhealingMenuItemLoaded(object? sender, RoutedEventArgs e)
    {
        if (sender is MenuItem mi && _includeOverhealingMenuItem != mi)
        {
            _includeOverhealingMenuItem = mi;
            RefreshOverhealingMenuItem();
        }
    }

    private void CompactMainMetricsMenuItemLoaded(object? sender, RoutedEventArgs e)
    {
        if (sender is MenuItem mi && _compactMainMetricsMenuItem != mi)
        {
            _compactMainMetricsMenuItem = mi;
            RefreshCompactMainMetricsMenuItem();
        }
    }

    private void FocusStatusBarMenuItemLoaded(object? sender, RoutedEventArgs e)
    {
        if (sender is MenuItem mi && _focusStatusBarMenuItem != mi)
        {
            _focusStatusBarMenuItem = mi;
            RefreshFocusStatusBarMenuItem();
        }
    }

    private void BossTimeLimitMenuItemLoaded(object? sender, RoutedEventArgs e)
    {
        if (sender is MenuItem mi && _bossTimeLimitMenuItem != mi)
        {
            _bossTimeLimitMenuItem = mi;
            RebuildBossTimeLimitMenuItems();
        }
    }

    private void RebuildBossTimeLimitMenuItems()
    {
        RefreshBossTimeLimitHeader();
        if (ViewModel is not { } vm)
            return;

        RebuildTaggedMenuItems(
            _bossTimeLimitMenuItem,
            vm.BossTimeLimitOptions,
            vm.FormatBossTimeLimit,
            static minutes => minutes,
            minutes => minutes == vm.BossTimeLimitMinutes,
            BossTimeLimitItemClicked);
    }

    private void RefreshBossTimeLimitHeader()
    {
        if (_bossTimeLimitMenuItem is null || ViewModel is not { } vm) return;
        _bossTimeLimitMenuItem.Header = CreateRowHeader(vm.Localization["Settings_BossTimeLimit"], vm.BossTimeLimitDisplay);
    }

    private void BossTimeLimitItemClicked(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is { } vm && sender is MenuItem { Tag: int minutes })
            vm.BossTimeLimitMinutes = minutes;
    }

    private void UpdateAutomaticallyMenuItemLoaded(object? sender, RoutedEventArgs e)
    {
        if (sender is MenuItem mi && _updateAutomaticallyMenuItem != mi)
        {
            _updateAutomaticallyMenuItem = mi;
            RefreshUpdateAutomaticallyMenuItem();
        }
    }

    private void UpdateAutomaticallyMenuItemClicked(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is { } vm)
            vm.UpdateAutomatically = !vm.UpdateAutomatically;
    }

    private void RefreshUpdateAutomaticallyMenuItem()
    {
        if (ViewModel is { } vm)
            RefreshToggleMenuItem(_updateAutomaticallyMenuItem, vm.Localization["Settings_Update_Automatically"], vm.UpdateAutomaticallyDisplay, vm.UpdateAutomatically);
    }

    private void RebuildTopmostMenuItems()
    {
        RefreshTopmostHeader();
        var vm = ViewModel;
        if (vm is null)
        {
            return;
        }

        RebuildTaggedMenuItems(_topmostMenuItem, vm.TopmostModeOptions, mode => vm.Localization[$"Settings_Topmost_{mode}"], mode => mode, mode => mode == vm.TopmostMode, TopmostModeItemClicked);
    }

    private void RefreshTopmostCheckmarks()
    {
        var vm = ViewModel;
        if (vm is null)
        {
            return;
        }

        RefreshTaggedMenuCheckmarks<TopmostMode>(_topmostMenuItem, mode => mode == vm.TopmostMode);
    }

    private void RebuildVisibleRowsMenuItems()
    {
        RefreshVisibleRowsHeader();
        var vm = ViewModel;
        if (vm is null)
        {
            return;
        }

        RebuildTaggedMenuItems(_visibleRowsMenuItem, vm.RowCountOptions, static count => count.ToString(), static count => count, count => count == vm.MaxVisibleCombatantRows, VisibleRowsItemClicked);
    }

    private void RefreshVisibleRowsCheckmarks()
    {
        var vm = ViewModel;
        if (vm is null)
        {
            return;
        }

        RefreshTaggedMenuCheckmarks<int>(_visibleRowsMenuItem, count => count == vm.MaxVisibleCombatantRows);
    }

    private void RebuildCombatantStatisticsScopeMenuItems()
    {
        RefreshCombatantStatisticsScopeHeader();
        var vm = ViewModel;
        if (vm is null)
        {
            return;
        }

        RebuildTaggedMenuItems(_combatantStatisticsScopeMenuItem, vm.CombatantStatisticsScopeOptions, scope => vm.Localization[$"Settings_CombatantStatisticsScope_{scope}"], scope => scope, scope => scope == vm.CombatantStatisticsScope, CombatantStatisticsScopeItemClicked);
    }

    private void RefreshCombatantStatisticsScopeCheckmarks()
    {
        var vm = ViewModel;
        if (vm is null)
        {
            return;
        }

        RefreshTaggedMenuCheckmarks<CombatantStatisticsScope>(_combatantStatisticsScopeMenuItem, scope => scope == vm.CombatantStatisticsScope);
    }

    private void RebuildCombatantSortMetricMenuItems()
    {
        RefreshCombatantSortMetricHeader();
        var vm = ViewModel;
        if (vm is null)
        {
            return;
        }

        RebuildTaggedMenuItems(_combatantSortMetricMenuItem, vm.CombatantSortMetricOptions, metric => vm.Localization[$"Settings_CombatantSortMetric_{metric}"], metric => metric, metric => metric == vm.CombatantSortMetric, CombatantSortMetricItemClicked);
    }

    private void RefreshCombatantSortMetricCheckmarks()
    {
        var vm = ViewModel;
        if (vm is null)
        {
            return;
        }

        RefreshTaggedMenuCheckmarks<CombatantSortMetric>(_combatantSortMetricMenuItem, metric => metric == vm.CombatantSortMetric);
    }

    private void RebuildMainMetricVisibilityMenuItems()
    {
        var vm = ViewModel;
        RefreshMainMetricVisibilityHeader();
        if (_mainMetricVisibilityMenuItem is null || vm is null)
        {
            return;
        }

        _mainMetricVisibilityMenuItem.Items.Clear();
        _showDamagePerSecondColumnMenuItem = CreateToggleMenuItem(vm.Localization["Settings_MainMetricVisibility_DamagePerSecond"], vm.ShowDamagePerSecondColumnDisplay, vm.ShowDamagePerSecondColumn, ShowDamagePerSecondColumnMenuItemClicked);
        ToolTip.SetTip(_showDamagePerSecondColumnMenuItem, vm.Localization["Settings_MainMetricVisibility_DamagePerSecondTip"]);
        _showDamageColumnMenuItem = CreateToggleMenuItem(vm.Localization["Settings_MainMetricVisibility_Damage"], vm.ShowDamageColumnDisplay, vm.ShowDamageColumn, ShowDamageColumnMenuItemClicked);
        ToolTip.SetTip(_showDamageColumnMenuItem, vm.Localization["Settings_MainMetricVisibility_DamageTip"]);
        _showHealingPerSecondColumnMenuItem = CreateToggleMenuItem(vm.Localization["Settings_MainMetricVisibility_HealingPerSecond"], vm.ShowHealingPerSecondColumnDisplay, vm.ShowHealingPerSecondColumn, ShowHealingPerSecondColumnMenuItemClicked);
        ToolTip.SetTip(_showHealingPerSecondColumnMenuItem, vm.Localization["Settings_MainMetricVisibility_HealingPerSecondTip"]);
        _showHealingColumnMenuItem = CreateToggleMenuItem(vm.Localization["Settings_MainMetricVisibility_Healing"], vm.ShowHealingColumnDisplay, vm.ShowHealingColumn, ShowHealingColumnMenuItemClicked);
        ToolTip.SetTip(_showHealingColumnMenuItem, vm.Localization["Settings_MainMetricVisibility_HealingTip"]);
        _showDamageTakenColumnMenuItem = CreateToggleMenuItem(vm.Localization["Settings_MainMetricVisibility_DamageTaken"], vm.ShowDamageTakenColumnDisplay, vm.ShowDamageTakenColumn, ShowDamageTakenColumnMenuItemClicked);
        ToolTip.SetTip(_showDamageTakenColumnMenuItem, vm.Localization["Settings_MainMetricVisibility_DamageTakenTip"]);
        _showUnhealedHealthColumnMenuItem = CreateToggleMenuItem(vm.Localization["Settings_MainMetricVisibility_UnhealedHealth"], vm.ShowUnhealedHealthColumnDisplay, vm.ShowUnhealedHealthColumn, ShowUnhealedHealthColumnMenuItemClicked);
        ToolTip.SetTip(_showUnhealedHealthColumnMenuItem, vm.Localization["Settings_MainMetricVisibility_UnhealedHealthTip"]);
        _showRecoveryTimeColumnMenuItem = CreateToggleMenuItem(vm.Localization["Settings_MainMetricVisibility_RecoveryTime"], vm.ShowRecoveryTimeColumnDisplay, vm.ShowRecoveryTimeColumn, ShowRecoveryTimeColumnMenuItemClicked);
        ToolTip.SetTip(_showRecoveryTimeColumnMenuItem, vm.Localization["Settings_MainMetricVisibility_RecoveryTimeTip"]);
        _showAggroColumnMenuItem = CreateToggleMenuItem(vm.Localization["Settings_MainMetricVisibility_Aggro"], vm.ShowAggroColumnDisplay, vm.ShowAggroColumn, ShowAggroColumnMenuItemClicked);
        ToolTip.SetTip(_showAggroColumnMenuItem, vm.Localization["Settings_MainMetricVisibility_AggroTip"]);
        _showStaggerColumnMenuItem = CreateToggleMenuItem(vm.Localization["Settings_MainMetricVisibility_Stagger"], vm.ShowStaggerColumnDisplay, vm.ShowStaggerColumn, ShowStaggerColumnMenuItemClicked);
        ToolTip.SetTip(_showStaggerColumnMenuItem, vm.Localization["Settings_MainMetricVisibility_StaggerTip"]);
        _showKillsColumnMenuItem = CreateToggleMenuItem(vm.Localization["Settings_MainMetricVisibility_Kills"], vm.ShowKillsColumnDisplay, vm.ShowKillsColumn, ShowKillsColumnMenuItemClicked);
        ToolTip.SetTip(_showKillsColumnMenuItem, vm.Localization["Settings_MainMetricVisibility_KillsTip"]);
        _showLastHitsColumnMenuItem = CreateToggleMenuItem(vm.Localization["Settings_MainMetricVisibility_LastHits"], vm.ShowLastHitsColumnDisplay, vm.ShowLastHitsColumn, ShowLastHitsColumnMenuItemClicked);
        ToolTip.SetTip(_showLastHitsColumnMenuItem, vm.Localization["Settings_MainMetricVisibility_LastHitsTip"]);
        _showCreditedColumnMenuItem = CreateToggleMenuItem(vm.Localization["Settings_MainMetricVisibility_Credited"], vm.ShowCreditedColumnDisplay, vm.ShowCreditedColumn, ShowCreditedColumnMenuItemClicked);
        ToolTip.SetTip(_showCreditedColumnMenuItem, vm.Localization["Settings_MainMetricVisibility_CreditedTip"]);
        _showDeathsColumnMenuItem = CreateToggleMenuItem(vm.Localization["Settings_MainMetricVisibility_Deaths"], vm.ShowDeathsColumnDisplay, vm.ShowDeathsColumn, ShowDeathsColumnMenuItemClicked);
        ToolTip.SetTip(_showDeathsColumnMenuItem, vm.Localization["Settings_MainMetricVisibility_DeathsTip"]);
        _showTimeAliveColumnMenuItem = CreateToggleMenuItem(vm.Localization["Settings_MainMetricVisibility_TimeAlive"], vm.ShowTimeAliveColumnDisplay, vm.ShowTimeAliveColumn, ShowTimeAliveColumnMenuItemClicked);
        ToolTip.SetTip(_showTimeAliveColumnMenuItem, vm.Localization["Settings_MainMetricVisibility_TimeAliveTip"]);
        _showDamagePerSecondAliveColumnMenuItem = CreateToggleMenuItem(vm.Localization["Settings_MainMetricVisibility_DamagePerSecondAlive"], vm.ShowDamagePerSecondAliveColumnDisplay, vm.ShowDamagePerSecondAliveColumn, ShowDamagePerSecondAliveColumnMenuItemClicked);
        ToolTip.SetTip(_showDamagePerSecondAliveColumnMenuItem, vm.Localization["Settings_MainMetricVisibility_DamagePerSecondAliveTip"]);
        _showCombatPowerColumnMenuItem = CreateToggleMenuItem(vm.Localization["Settings_MainMetricVisibility_CombatPower"], vm.ShowCombatPowerColumnDisplay, vm.ShowCombatPowerColumn, ShowCombatPowerColumnMenuItemClicked);
        ToolTip.SetTip(_showCombatPowerColumnMenuItem, vm.Localization["Settings_MainMetricVisibility_CombatPowerTip"]);
        _showGearScoreColumnMenuItem = CreateToggleMenuItem(vm.Localization["Settings_MainMetricVisibility_GearScore"], vm.ShowGearScoreColumnDisplay, vm.ShowGearScoreColumn, ShowGearScoreColumnMenuItemClicked);
        ToolTip.SetTip(_showGearScoreColumnMenuItem, vm.Localization["Settings_MainMetricVisibility_GearScoreTip"]);
        _showBossShareColumnMenuItem = CreateToggleMenuItem(vm.Localization["Settings_MainMetricVisibility_BossShare"], vm.ShowBossShareColumnDisplay, vm.ShowBossShareColumn, ShowBossShareColumnMenuItemClicked);
        ToolTip.SetTip(_showBossShareColumnMenuItem, vm.Localization["Settings_MainMetricVisibility_BossShareTip"]);
        _showTotalDamagePerSecondMenuItem = CreateToggleMenuItem(vm.Localization["Settings_MainMetricVisibility_TotalDamagePerSecond"], vm.ShowTotalDamagePerSecondDisplay, vm.ShowTotalDamagePerSecond, ShowTotalDamagePerSecondMenuItemClicked);
        ToolTip.SetTip(_showTotalDamagePerSecondMenuItem, vm.Localization["Settings_MainMetricVisibility_TotalDamagePerSecondTip"]);
        _mainMetricVisibilityMenuItem.Items.Add(_showDamagePerSecondColumnMenuItem);
        _mainMetricVisibilityMenuItem.Items.Add(_showDamageColumnMenuItem);
        _mainMetricVisibilityMenuItem.Items.Add(_showHealingPerSecondColumnMenuItem);
        _mainMetricVisibilityMenuItem.Items.Add(_showHealingColumnMenuItem);
        _mainMetricVisibilityMenuItem.Items.Add(_showDamageTakenColumnMenuItem);
        _mainMetricVisibilityMenuItem.Items.Add(_showUnhealedHealthColumnMenuItem);
        _mainMetricVisibilityMenuItem.Items.Add(_showRecoveryTimeColumnMenuItem);
        _mainMetricVisibilityMenuItem.Items.Add(_showAggroColumnMenuItem);
        _mainMetricVisibilityMenuItem.Items.Add(_showStaggerColumnMenuItem);
        _mainMetricVisibilityMenuItem.Items.Add(_showKillsColumnMenuItem);
        _mainMetricVisibilityMenuItem.Items.Add(_showLastHitsColumnMenuItem);
        _mainMetricVisibilityMenuItem.Items.Add(_showCreditedColumnMenuItem);
        _mainMetricVisibilityMenuItem.Items.Add(_showDeathsColumnMenuItem);
        _mainMetricVisibilityMenuItem.Items.Add(_showTimeAliveColumnMenuItem);
        _mainMetricVisibilityMenuItem.Items.Add(_showDamagePerSecondAliveColumnMenuItem);
        _mainMetricVisibilityMenuItem.Items.Add(_showCombatPowerColumnMenuItem);
        _mainMetricVisibilityMenuItem.Items.Add(_showGearScoreColumnMenuItem);
        _mainMetricVisibilityMenuItem.Items.Add(_showBossShareColumnMenuItem);
        _mainMetricVisibilityMenuItem.Items.Add(_showTotalDamagePerSecondMenuItem);
    }

    private void RefreshMainMetricVisibilityMenuItems()
    {
        var vm = ViewModel;
        RefreshMainMetricVisibilityHeader();
        if (vm is null)
        {
            return;
        }

        RefreshToggleMenuItem(_showDamagePerSecondColumnMenuItem, vm.Localization["Settings_MainMetricVisibility_DamagePerSecond"], vm.ShowDamagePerSecondColumnDisplay, vm.ShowDamagePerSecondColumn);
        RefreshToggleMenuItem(_showDamageColumnMenuItem, vm.Localization["Settings_MainMetricVisibility_Damage"], vm.ShowDamageColumnDisplay, vm.ShowDamageColumn);
        RefreshToggleMenuItem(_showHealingPerSecondColumnMenuItem, vm.Localization["Settings_MainMetricVisibility_HealingPerSecond"], vm.ShowHealingPerSecondColumnDisplay, vm.ShowHealingPerSecondColumn);
        RefreshToggleMenuItem(_showHealingColumnMenuItem, vm.Localization["Settings_MainMetricVisibility_Healing"], vm.ShowHealingColumnDisplay, vm.ShowHealingColumn);
        RefreshToggleMenuItem(_showDamageTakenColumnMenuItem, vm.Localization["Settings_MainMetricVisibility_DamageTaken"], vm.ShowDamageTakenColumnDisplay, vm.ShowDamageTakenColumn);
        RefreshToggleMenuItem(_showUnhealedHealthColumnMenuItem, vm.Localization["Settings_MainMetricVisibility_UnhealedHealth"], vm.ShowUnhealedHealthColumnDisplay, vm.ShowUnhealedHealthColumn);
        RefreshToggleMenuItem(_showRecoveryTimeColumnMenuItem, vm.Localization["Settings_MainMetricVisibility_RecoveryTime"], vm.ShowRecoveryTimeColumnDisplay, vm.ShowRecoveryTimeColumn);
        RefreshToggleMenuItem(_showAggroColumnMenuItem, vm.Localization["Settings_MainMetricVisibility_Aggro"], vm.ShowAggroColumnDisplay, vm.ShowAggroColumn);
        RefreshToggleMenuItem(_showStaggerColumnMenuItem, vm.Localization["Settings_MainMetricVisibility_Stagger"], vm.ShowStaggerColumnDisplay, vm.ShowStaggerColumn);
        RefreshToggleMenuItem(_showKillsColumnMenuItem, vm.Localization["Settings_MainMetricVisibility_Kills"], vm.ShowKillsColumnDisplay, vm.ShowKillsColumn);
        RefreshToggleMenuItem(_showLastHitsColumnMenuItem, vm.Localization["Settings_MainMetricVisibility_LastHits"], vm.ShowLastHitsColumnDisplay, vm.ShowLastHitsColumn);
        RefreshToggleMenuItem(_showCreditedColumnMenuItem, vm.Localization["Settings_MainMetricVisibility_Credited"], vm.ShowCreditedColumnDisplay, vm.ShowCreditedColumn);
        RefreshToggleMenuItem(_showDeathsColumnMenuItem, vm.Localization["Settings_MainMetricVisibility_Deaths"], vm.ShowDeathsColumnDisplay, vm.ShowDeathsColumn);
        RefreshToggleMenuItem(_showTimeAliveColumnMenuItem, vm.Localization["Settings_MainMetricVisibility_TimeAlive"], vm.ShowTimeAliveColumnDisplay, vm.ShowTimeAliveColumn);
        RefreshToggleMenuItem(_showDamagePerSecondAliveColumnMenuItem, vm.Localization["Settings_MainMetricVisibility_DamagePerSecondAlive"], vm.ShowDamagePerSecondAliveColumnDisplay, vm.ShowDamagePerSecondAliveColumn);
        RefreshToggleMenuItem(_showCombatPowerColumnMenuItem, vm.Localization["Settings_MainMetricVisibility_CombatPower"], vm.ShowCombatPowerColumnDisplay, vm.ShowCombatPowerColumn);
        RefreshToggleMenuItem(_showGearScoreColumnMenuItem, vm.Localization["Settings_MainMetricVisibility_GearScore"], vm.ShowGearScoreColumnDisplay, vm.ShowGearScoreColumn);
        RefreshToggleMenuItem(_showBossShareColumnMenuItem, vm.Localization["Settings_MainMetricVisibility_BossShare"], vm.ShowBossShareColumnDisplay, vm.ShowBossShareColumn);
        RefreshToggleMenuItem(_showTotalDamagePerSecondMenuItem, vm.Localization["Settings_MainMetricVisibility_TotalDamagePerSecond"], vm.ShowTotalDamagePerSecondDisplay, vm.ShowTotalDamagePerSecond);
    }

    private void RebuildEncounterTimeDisplayFormatMenuItems()
    {
        RefreshEncounterTimeDisplayFormatHeader();
        var vm = ViewModel;
        if (vm is null)
        {
            return;
        }

        RebuildTaggedMenuItems(
            _encounterTimeDisplayFormatMenuItem,
            vm.EncounterTimeDisplayFormatOptions,
            format => vm.Localization[$"Settings_TimeDisplayFormat_{format}"],
            static format => format,
            format => format == vm.EncounterTimeDisplayFormat,
            EncounterTimeDisplayFormatItemClicked);
    }

    private void RefreshEncounterTimeDisplayFormatCheckmarks()
    {
        var vm = ViewModel;
        if (vm is null)
        {
            return;
        }

        RefreshTaggedMenuCheckmarks<EncounterTimeDisplayFormat>(
            _encounterTimeDisplayFormatMenuItem,
            format => format == vm.EncounterTimeDisplayFormat);
    }

    private void RebuildSceneKindMenuItems()
    {
        RefreshSceneKindHeader();
        var vm = ViewModel;
        if (vm is null)
        {
            return;
        }

        RebuildTaggedMenuItems(_sceneKindMenuItem, vm.SceneKindOptions, kind => vm.Localization[$"Settings_SceneKind_{kind}"], kind => kind, kind => kind == vm.SceneKind, SceneKindItemClicked);
    }

    private void RefreshSceneKindCheckmarks()
    {
        var vm = ViewModel;
        if (vm is null)
        {
            return;
        }

        RefreshTaggedMenuCheckmarks<SceneKind>(_sceneKindMenuItem, kind => kind == vm.SceneKind);
    }

    private void RebuildPlayerNameSettingsMenuItems()
    {
        var vm = ViewModel;
        RefreshPlayerNameSettingsHeader();
        if (_playerNameSettingsMenuItem is null || vm is null)
        {
            return;
        }

        _playerNameSettingsMenuItem.Items.Clear();
        _showPlayerNamesMenuItem = CreateToggleMenuItem(vm.Localization["Settings_ShowPlayerNames"], vm.ShowPlayerNamesDisplay, vm.ShowPlayerNames, ShowPlayerNamesMenuItemClicked);
        ToolTip.SetTip(_showPlayerNamesMenuItem, vm.Localization["Settings_ShowPlayerNamesTip"]);
        _playerSelfMarkerMenuItem = new MenuItem();
        _playerSelfMarkerMenuItem.Classes.Add("FlyoutMenuItem");
        _playerSelfMarkerMenuItem.Classes.Add("FlyoutPanelRow");
        _playerSelfMarkerMenuItem.Classes.Add("SettingsRowItem");
        ToolTip.SetTip(_playerSelfMarkerMenuItem, vm.Localization["Settings_PlayerSelfMarkerTip"]);
        RebuildTaggedMenuItems(_playerSelfMarkerMenuItem, vm.PlayerSelfMarkerDisplayModeOptions, mode => vm.Localization[$"Settings_PlayerSelfMarker_{mode}"], mode => mode, mode => mode == vm.PlayerSelfMarkerDisplayMode, PlayerSelfMarkerDisplayModeItemClicked, staysOpenOnClick: true);

        _showPlayerShortServerNameMenuItem = CreateToggleMenuItem(vm.Localization["Settings_PlayerShortServerName"], vm.ShowPlayerShortServerNameDisplay, vm.ShowPlayerShortServerName, ShowPlayerShortServerNameMenuItemClicked);
        ToolTip.SetTip(_showPlayerShortServerNameMenuItem, vm.Localization["Settings_PlayerShortServerNameTip"]);
        _showPlayerLegionNameMenuItem = CreateToggleMenuItem(vm.Localization["Settings_PlayerLegionName"], vm.ShowPlayerLegionNameDisplay, vm.ShowPlayerLegionName, ShowPlayerLegionNameMenuItemClicked);
        ToolTip.SetTip(_showPlayerLegionNameMenuItem, vm.Localization["Settings_PlayerLegionNameTip"]);
        _tintPlayerNamesByFactionMenuItem = CreateToggleMenuItem(vm.Localization["Settings_PlayerFactionTint"], vm.TintPlayerNamesByFactionDisplay, vm.TintPlayerNamesByFaction, TintPlayerNamesByFactionMenuItemClicked);
        ToolTip.SetTip(_tintPlayerNamesByFactionMenuItem, vm.Localization["Settings_PlayerFactionTintTip"]);

        _playerNameSettingsMenuItem.Items.Add(_showPlayerNamesMenuItem);
        _playerNameSettingsMenuItem.Items.Add(_playerSelfMarkerMenuItem);
        _playerNameSettingsMenuItem.Items.Add(_showPlayerShortServerNameMenuItem);
        _playerNameSettingsMenuItem.Items.Add(_showPlayerLegionNameMenuItem);
        _playerNameSettingsMenuItem.Items.Add(_tintPlayerNamesByFactionMenuItem);
        RefreshPlayerNameSettingsMenuItems();
    }

    private void RefreshPlayerNameSettingsMenuItems()
    {
        RefreshPlayerNameSettingsHeader();
        var vm = ViewModel;
        if (vm is null)
        {
            return;
        }

        if (_showPlayerNamesMenuItem is not null)
        {
            RefreshToggleMenuItem(_showPlayerNamesMenuItem, vm.Localization["Settings_ShowPlayerNames"], vm.ShowPlayerNamesDisplay, vm.ShowPlayerNames);
        }

        if (_playerSelfMarkerMenuItem is not null)
        {
            _playerSelfMarkerMenuItem.Header = CreateRowHeader(vm.Localization["Settings_PlayerSelfMarker"], vm.PlayerSelfMarkerDisplayModeDisplay);
            RefreshTaggedMenuCheckmarks<PlayerSelfMarkerDisplayMode>(_playerSelfMarkerMenuItem, mode => mode == vm.PlayerSelfMarkerDisplayMode);
        }

        if (_showPlayerShortServerNameMenuItem is not null)
        {
            RefreshToggleMenuItem(_showPlayerShortServerNameMenuItem, vm.Localization["Settings_PlayerShortServerName"], vm.ShowPlayerShortServerNameDisplay, vm.ShowPlayerShortServerName);
        }

        if (_showPlayerLegionNameMenuItem is not null)
        {
            RefreshToggleMenuItem(_showPlayerLegionNameMenuItem, vm.Localization["Settings_PlayerLegionName"], vm.ShowPlayerLegionNameDisplay, vm.ShowPlayerLegionName);
        }

        if (_tintPlayerNamesByFactionMenuItem is not null)
        {
            RefreshToggleMenuItem(_tintPlayerNamesByFactionMenuItem, vm.Localization["Settings_PlayerFactionTint"], vm.TintPlayerNamesByFactionDisplay, vm.TintPlayerNamesByFaction);
        }
    }

    private void ToggleRecording()
    {
        try
        {
            if (PacketRecording.IsRecording)
                PacketRecording.Stop();
            else
                PacketRecording.Start(LogDirectoryResolver.GetDefaultLogDirectory());
        }
        catch (Exception ex)
        {
            AppLog.Write(AppLogLevel.Warning, $"Packet recording could not start: {ex}");
        }

        RefreshSections();
    }

    // Stops the recording and saves it where the user picks; cancelling the dialog leaves it running.
    private async void SavePacketsClicked(object? sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage || ViewModel is not { } vm)
            return;

        try
        {
            using var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = vm.Localization["Settings_Debug_SavePackets"],
                SuggestedFileName = $"Aion2Heal packets {DateTime.Now:yyyy-MM-dd HH-mm}{PacketRecording.Extension}",
                DefaultExtension = PacketRecording.Extension.TrimStart('.'),
                FileTypeChoices = [new FilePickerFileType(vm.Localization["Settings_Debug_FileType"]) { Patterns = ["*" + PacketRecording.Extension] }],
                ShowOverwritePrompt = true
            });
            if (file is null)
                return;

            await using var stream = await file.OpenWriteAsync();
            if (stream.CanSeek)
                stream.SetLength(0);
            await PacketRecording.SaveToAsync(stream);
        }
        catch (Exception ex)
        {
            AppLog.Write(AppLogLevel.Warning, $"Saving the packet recording failed: {ex}");
        }
        finally
        {
            RefreshSections();
        }
    }

    private void RefreshColumnHeadersMenuItem()
    {
        var vm = ViewModel;
        if (_showColumnHeadersMenuItem is null || vm is null)
        {
            return;
        }

        RefreshToggleMenuItem(_showColumnHeadersMenuItem, vm.Localization["Settings_MainMetricVisibility_ColumnHeaders"], vm.ShowColumnHeadersDisplay, vm.ShowColumnHeaders);
    }

    private void RefreshOverhealingMenuItem()
    {
        var vm = ViewModel;
        if (_includeOverhealingMenuItem is null || vm is null)
        {
            return;
        }

        RefreshToggleMenuItem(_includeOverhealingMenuItem, vm.Localization["Settings_MainMetricVisibility_Overhealing"], vm.IncludeOverhealingDisplay, vm.IncludeOverhealing);
    }

    private void RefreshCompactMainMetricsMenuItem()
    {
        var vm = ViewModel;
        if (_compactMainMetricsMenuItem is null || vm is null)
        {
            return;
        }

        RefreshToggleMenuItem(_compactMainMetricsMenuItem, vm.Localization["Settings_MainMetricsCompact"], vm.UseCompactMainMetricsDisplay, vm.UseCompactMainMetrics);
    }

    private void RefreshFocusStatusBarMenuItem()
    {
        var vm = ViewModel;
        if (_focusStatusBarMenuItem is null || vm is null)
        {
            return;
        }

        RefreshToggleMenuItem(_focusStatusBarMenuItem, vm.Localization["Settings_FocusStatusBar"], vm.ShowFocusStatusBarDisplay, vm.ShowFocusStatusBar);
    }

    private void RebuildLanguageMenuItems()
    {
        RefreshLanguageHeader();
        var vm = ViewModel;
        if (vm is null)
        {
            return;
        }

        RebuildTaggedMenuItems(_languageMenuItem, vm.Languages, static option => option.DisplayName, static option => option.Code, option => string.Equals(option.Code, vm.SelectedLanguage?.Code, StringComparison.Ordinal), LanguageItemClicked);
    }

    private void RefreshLanguageCheckmarks()
    {
        var vm = ViewModel;
        if (vm is null)
        {
            return;
        }

        RefreshTaggedMenuCheckmarks<string>(_languageMenuItem, code => string.Equals(code, vm.SelectedLanguage?.Code, StringComparison.Ordinal));
    }

    private void TopmostModeItemClicked(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is { } vm && sender is MenuItem { Tag: TopmostMode mode })
        {
            vm.TopmostMode = mode;
        }
    }

    private void VisibleRowsItemClicked(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is { } vm && sender is MenuItem { Tag: int count })
        {
            vm.MaxVisibleCombatantRows = count;
        }
    }

    private void CombatantSortMetricItemClicked(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is { } vm && sender is MenuItem { Tag: CombatantSortMetric metric })
        {
            vm.CombatantSortMetric = metric;
        }
    }

    private void CombatantStatisticsScopeItemClicked(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is { } vm && sender is MenuItem { Tag: CombatantStatisticsScope scope })
        {
            vm.CombatantStatisticsScope = scope;
        }
    }

    private void SceneKindItemClicked(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is { } vm && sender is MenuItem { Tag: SceneKind kind })
            vm.SceneKind = kind;
    }

    private void EncounterTimeDisplayFormatItemClicked(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is { } vm &&
            sender is MenuItem { Tag: EncounterTimeDisplayFormat displayFormat })
        {
            vm.EncounterTimeDisplayFormat = displayFormat;
        }
    }

    private void ShowPlayerNamesMenuItemClicked(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is { } vm)
        {
            vm.ShowPlayerNames = !vm.ShowPlayerNames;
        }

        e.Handled = true;
    }

    private void PlayerSelfMarkerDisplayModeItemClicked(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is { } vm && sender is MenuItem { Tag: PlayerSelfMarkerDisplayMode mode })
        {
            vm.PlayerSelfMarkerDisplayMode = mode;
        }

        e.Handled = true;
    }

    private void ShowPlayerShortServerNameMenuItemClicked(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is { } vm)
        {
            vm.ShowPlayerShortServerName = !vm.ShowPlayerShortServerName;
        }

        e.Handled = true;
    }

    private void ShowPlayerLegionNameMenuItemClicked(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is { } vm)
        {
            vm.ShowPlayerLegionName = !vm.ShowPlayerLegionName;
        }

        e.Handled = true;
    }

    private void TintPlayerNamesByFactionMenuItemClicked(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is { } vm)
        {
            vm.TintPlayerNamesByFaction = !vm.TintPlayerNamesByFaction;
        }

        e.Handled = true;
    }

    private void CompactMainMetricsMenuItemClicked(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is { } vm)
        {
            vm.UseCompactMainMetrics = !vm.UseCompactMainMetrics;
        }
    }

    private void FocusStatusBarMenuItemClicked(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is { } vm)
        {
            vm.ShowFocusStatusBar = !vm.ShowFocusStatusBar;
        }
    }

    private void ShowDamagePerSecondColumnMenuItemClicked(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is { } vm)
        {
            vm.ShowDamagePerSecondColumn = !vm.ShowDamagePerSecondColumn;
        }

        e.Handled = true;
    }

    private void ShowDamageColumnMenuItemClicked(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is { } vm)
        {
            vm.ShowDamageColumn = !vm.ShowDamageColumn;
        }

        e.Handled = true;
    }

    private void ShowHealingPerSecondColumnMenuItemClicked(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is { } vm)
        {
            vm.ShowHealingPerSecondColumn = !vm.ShowHealingPerSecondColumn;
        }

        e.Handled = true;
    }

    private void ShowHealingColumnMenuItemClicked(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is { } vm)
        {
            vm.ShowHealingColumn = !vm.ShowHealingColumn;
        }

        e.Handled = true;
    }

    private void IncludeOverhealingMenuItemClicked(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is { } vm)
        {
            vm.IncludeOverhealing = !vm.IncludeOverhealing;
        }

        e.Handled = true;
    }

    private void ShowDamageTakenColumnMenuItemClicked(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is { } vm)
        {
            vm.ShowDamageTakenColumn = !vm.ShowDamageTakenColumn;
        }

        e.Handled = true;
    }

    private void ShowAggroColumnMenuItemClicked(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is { } vm)
        {
            vm.AggroColumn = vm.AggroColumn switch
            {
                AggroColumnMode.Auto => AggroColumnMode.Show,
                AggroColumnMode.Show => AggroColumnMode.Hide,
                _ => AggroColumnMode.Auto,
            };
        }

        e.Handled = true;
    }

    private void ShowRecoveryTimeColumnMenuItemClicked(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is { } vm)
        {
            vm.RecoveryTimeColumn = vm.RecoveryTimeColumn switch
            {
                AggroColumnMode.Auto => AggroColumnMode.Show,
                AggroColumnMode.Show => AggroColumnMode.Hide,
                _ => AggroColumnMode.Auto,
            };
        }

        e.Handled = true;
    }

    private void ShowStaggerColumnMenuItemClicked(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is { } vm)
        {
            vm.ShowStaggerColumn = !vm.ShowStaggerColumn;
        }

        e.Handled = true;
    }

    private void ShowKillsColumnMenuItemClicked(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is { } vm)
        {
            vm.ShowKillsColumn = !vm.ShowKillsColumn;
        }

        e.Handled = true;
    }

    private void ShowLastHitsColumnMenuItemClicked(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is { } vm)
        {
            vm.ShowLastHitsColumn = !vm.ShowLastHitsColumn;
        }

        e.Handled = true;
    }

    private void ShowCreditedColumnMenuItemClicked(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is { } vm)
        {
            vm.ShowCreditedColumn = !vm.ShowCreditedColumn;
        }

        e.Handled = true;
    }

    private void ShowDeathsColumnMenuItemClicked(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is { } vm)
        {
            vm.ShowDeathsColumn = !vm.ShowDeathsColumn;
        }

        e.Handled = true;
    }

    private void ShowTimeAliveColumnMenuItemClicked(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is { } vm)
        {
            vm.ShowTimeAliveColumn = !vm.ShowTimeAliveColumn;
        }

        e.Handled = true;
    }

    private void ShowDamagePerSecondAliveColumnMenuItemClicked(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is { } vm)
        {
            vm.ShowDamagePerSecondAliveColumn = !vm.ShowDamagePerSecondAliveColumn;
        }

        e.Handled = true;
    }

    private void ShowCombatPowerColumnMenuItemClicked(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is { } vm)
        {
            vm.ShowCombatPowerColumn = !vm.ShowCombatPowerColumn;
        }

        e.Handled = true;
    }

    private void ShowGearScoreColumnMenuItemClicked(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is { } vm)
        {
            vm.ShowGearScoreColumn = !vm.ShowGearScoreColumn;
        }

        e.Handled = true;
    }

    private void ShowBossShareColumnMenuItemClicked(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is { } vm)
        {
            vm.ShowBossShareColumn = !vm.ShowBossShareColumn;
        }

        e.Handled = true;
    }

    private void ShowUnhealedHealthColumnMenuItemClicked(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is { } vm)
        {
            vm.ShowUnhealedHealthColumn = !vm.ShowUnhealedHealthColumn;
        }

        e.Handled = true;
    }

    private void ShowTotalDamagePerSecondMenuItemClicked(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is { } vm)
        {
            vm.ShowTotalDamagePerSecond = !vm.ShowTotalDamagePerSecond;
        }

        e.Handled = true;
    }

    private void ShowColumnHeadersMenuItemClicked(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is { } vm)
        {
            vm.ShowColumnHeaders = !vm.ShowColumnHeaders;
        }

        e.Handled = true;
    }

    private void LanguageItemClicked(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is { } vm && sender is MenuItem { Tag: string code })
        {
            var option = vm.Languages.FirstOrDefault(x => string.Equals(x.Code, code, StringComparison.Ordinal));
            if (option is not null)
            {
                vm.SelectedLanguage = option;
            }
        }
    }

    private void RefreshTopmostHeader()
    {
        var vm = ViewModel;
        if (_topmostMenuItem is null || vm is null) return;
        _topmostMenuItem.Header = CreateRowHeader(vm.Localization["Settings_Topmost"], vm.TopmostModeDisplay);
    }

    private void RefreshVisibleRowsHeader()
    {
        var vm = ViewModel;
        if (_visibleRowsMenuItem is null || vm is null) return;
        _visibleRowsMenuItem.Header = CreateRowHeader(vm.Localization["Settings_VisibleRows"], vm.MaxVisibleCombatantRowsDisplay);
    }

    private void RefreshCombatantStatisticsScopeHeader()
    {
        var vm = ViewModel;
        if (_combatantStatisticsScopeMenuItem is null || vm is null) return;
        _combatantStatisticsScopeMenuItem.Header = CreateRowHeader(vm.Localization["Settings_CombatantStatisticsScope"], vm.CombatantStatisticsScopeDisplay);
    }

    private void RefreshCombatantSortMetricHeader()
    {
        var vm = ViewModel;
        if (_combatantSortMetricMenuItem is null || vm is null) return;
        _combatantSortMetricMenuItem.Header = CreateRowHeader(vm.Localization["Settings_CombatantSortMetric"], vm.CombatantSortMetricDisplay);
    }

    private void RefreshSceneKindHeader()
    {
        var vm = ViewModel;
        if (_sceneKindMenuItem is null || vm is null) return;
        _sceneKindMenuItem.Header = CreateRowHeader(vm.Localization["Settings_SceneKind"], vm.SceneKindDisplay);
    }

    private void RefreshMainMetricVisibilityHeader()
    {
        var vm = ViewModel;
        if (_mainMetricVisibilityMenuItem is null || vm is null) return;
        _mainMetricVisibilityMenuItem.Header = CreateRowHeader(vm.Localization["Settings_MainMetricVisibility"], vm.MainMetricVisibilityDisplay);
    }

    private void RefreshEncounterTimeDisplayFormatHeader()
    {
        var vm = ViewModel;
        if (_encounterTimeDisplayFormatMenuItem is null || vm is null) return;
        _encounterTimeDisplayFormatMenuItem.Header = CreateRowHeader(
            vm.Localization["Settings_TimeDisplayFormat"],
            vm.EncounterTimeDisplayFormatDisplay);
    }

    private void RefreshLanguageHeader()
    {
        var vm = ViewModel;
        if (_languageMenuItem is null || vm is null) return;
        _languageMenuItem.Header = CreateRowHeader(vm.Localization["Settings_Language"], vm.LanguageDisplay);
    }

    private void RefreshPlayerNameSettingsHeader()
    {
        var vm = ViewModel;
        if (_playerNameSettingsMenuItem is null || vm is null) return;
        _playerNameSettingsMenuItem.Header = CreateRowHeader(vm.Localization["Settings_PlayerNameSettings"], vm.PlayerNameSettingsDisplay);
    }

    internal static void RebuildTaggedMenuItems<TOption, TTag>(
        MenuItem? menuItem,
        IEnumerable<TOption> options,
        Func<TOption, string> resolveHeader,
        Func<TOption, TTag> resolveTag,
        Func<TOption, bool> isSelected,
        EventHandler<RoutedEventArgs> click,
        bool staysOpenOnClick = false)
    {
        if (menuItem is null)
            return;

        menuItem.Items.Clear();
        foreach (var option in options)
        {
            var item = new MenuItem
            {
                Header = resolveHeader(option),
                Tag = resolveTag(option),
                StaysOpenOnClick = staysOpenOnClick
            };
            item.Classes.Add("FlyoutMenuItem");
            item.Classes.Add("SettingsOptionItem");
            item.Icon = CreateCheckmark(isSelected(option));
            item.Click += click;
            menuItem.Items.Add(item);
        }
    }

    internal static void RefreshTaggedMenuCheckmarks<TTag>(MenuItem? menuItem, Func<TTag, bool> isSelected)
    {
        if (menuItem is null)
            return;

        // Only where the tick comes or goes, like RefreshToggleMenuItem: every refresh of the rows comes here, and a new
        // tick each time is a new Path to style.
        foreach (var child in menuItem.Items)
        {
            if (child is not MenuItem { Tag: TTag value } mi)
                continue;

            var selected = isSelected(value);
            if ((mi.Icon is not null) != selected)
                mi.Icon = CreateCheckmark(selected);
        }
    }

    internal static void RefreshToggleMenuItem(MenuItem? menuItem, string label, string value, bool isChecked)
    {
        if (menuItem is null)
            return;

        SetRowHeader(menuItem, label, value);
        if ((menuItem.Icon is not null) != isChecked)
            menuItem.Icon = CreateCheckmark(isChecked);
    }

    // A row's label and value: its header stays when it has one (the same text again changes nothing), so a refresh of
    // every row costs little.
    internal static void SetRowHeader(MenuItem menuItem, string label, string value)
    {
        if (menuItem.Header is Grid { Children: [TextBlock labelText, TextBlock valueText] })
            (labelText.Text, valueText.Text) = (label, value);
        else
            menuItem.Header = CreateRowHeader(label, value);
    }

    internal static MenuItem CreateToggleMenuItem(string label, string value, bool isChecked, EventHandler<RoutedEventArgs> click)
    {
        var item = new MenuItem
        {
            Header = CreateRowHeader(label, value),
            Icon = CreateCheckmark(isChecked),
            StaysOpenOnClick = true
        };
        item.Classes.Add("FlyoutMenuItem");
        item.Classes.Add("FlyoutPanelRow");
        item.Classes.Add("SettingsRowItem");
        item.Click += click;
        return item;
    }

    internal static Grid CreateRowHeader(string label, string value)
    {
        var grid = new Grid
        {
            ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto)],
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        var labelText = new TextBlock { Text = label };
        labelText.Classes.Add("SettingsRowLabel");
        Grid.SetColumn(labelText, 0);
        grid.Children.Add(labelText);

        var valueText = new TextBlock { Text = value };
        valueText.Classes.Add("SettingsRowValue");
        Grid.SetColumn(valueText, 1);
        grid.Children.Add(valueText);

        return grid;
    }

    internal static Avalonia.Controls.Shapes.Path? CreateCheckmark(bool visible)
    {
        if (!visible)
        {
            return null;
        }

        var resources = Avalonia.Application.Current?.Resources;
        if (resources is null || !resources.TryGetResource("check", null, out var resource) || resource is not Avalonia.Media.Geometry geometry)
        {
            return null;
        }

        var path = new Avalonia.Controls.Shapes.Path { Data = geometry };
        path.Classes.Add("Glyph");
        path.Classes.Add("GlyphLg");
        return path;
    }

    // Scenes: the frames as they are now, kept under the name typed (Enter or clicking elsewhere keeps it, Escape drops it).
    // During the tour no name is asked for: no scene is added then.
    private void AddSceneClicked(object? sender, RoutedEventArgs e)
    {
        if (sender is Control anchor && ViewModel is { TutorialRunning: false } vm)
        {
            var captured = vm.CaptureFrames();
            CardFlyout.EditText(anchor, null, 40, name => vm.AddScene(name, captured));
        }
    }

    private void ApplySceneClicked(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: SceneViewModel scene } && ViewModel is { } vm)
            vm.ApplyScene(scene);
    }

    private void OverwriteSceneClicked(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: SceneViewModel scene } && ViewModel is { } vm && ClickCounts(scene.IsOverwriteArmed))
            vm.OverwriteSceneOrAsk(scene);
    }

    private void OverwriteScenePositionsClicked(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: SceneViewModel scene } && ViewModel is { } vm && ClickCounts(scene.IsPositionsArmed))
            vm.OverwriteScenePositionsOrAsk(scene);
    }

    private void RenameSceneClicked(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: SceneViewModel scene } anchor && ViewModel is { } vm)
            CardFlyout.EditText(anchor, scene.Name, 40, name => vm.RenameScene(scene, name));
    }

    private void DeleteSceneClicked(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: SceneViewModel scene } && ViewModel is { } vm && ClickCounts(scene.IsDeleteArmed))
            vm.DeleteSceneOrAsk(scene);
    }

    // A click on a scene's Overwrite, positions or Delete counts, except an answer within Windows' double-click time of the
    // click that asked: that's the double-click's second click, so a double-click only asks.
    private bool ClickCounts(bool asked)
    {
        if (!asked)
        {
            _sceneAskedAt = Clock.GetTimestamp();
            return true;
        }

        return Clock.GetElapsedTime(_sceneAskedAt) >= DoubleClickTime;
    }

    private TimeSpan DoubleClickTime => this.GetPlatformSettings()?.GetDoubleTapTime(PointerType.Mouse) ?? TimeSpan.FromMilliseconds(500);

    private void SceneHotkeyClearClicked(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: SceneViewModel scene } && ViewModel is { } vm)
            vm.ClearHotkey(scene.HotkeyAction);
    }

    // The tutorial again (the meter runs it).
    private void StartTutorialClicked(object? sender, RoutedEventArgs e) => ViewModel?.StartTutorial();

    // A credit's GitHub page in the browser, through Explorer: the overlay runs as administrator, and a browser it started
    // itself would run as administrator too.
    // ponytail: relies on Explorer handing the page to the desktop's own unelevated Explorer, as it does by default; where it
    // doesn't, the browser opens as administrator after all, and the shell's IShellDispatch2.ShellExecute is the sure way.
    private void CreditLinkClicked(object? sender, RoutedEventArgs e)
    {
        try
        {
            if (sender is HyperlinkButton { Content: string url })
                System.Diagnostics.Process.Start("explorer.exe", url)?.Dispose();
        }
        catch (Exception ex)
        {
            AppLog.Write(AppLogLevel.Warning, $"Opening a credit's page failed: {ex}");
        }
    }

    // Workflows: a new one (when a boss fight starts, the first scene), or one deleted (asks once).
    private void AddWorkflowClicked(object? sender, RoutedEventArgs e) => ViewModel?.AddWorkflow();

    private void DeleteWorkflowClicked(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: WorkflowViewModel workflow } && ViewModel is { } vm)
            vm.DeleteWorkflowOrAsk(workflow);
    }

    private void HotkeyRowPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is not Border border || ViewModel is not { } vm || !TryGetHotkeyAction(border, out var action))
        {
            return;
        }

        border.Focus();
        vm.BeginCaptureHotkey(action);
        e.Handled = true;
    }

    private void HotkeyRowKeyDown(object? sender, KeyEventArgs e)
    {
        if (sender is not Border border
            || ViewModel is not { } vm
            || !TryGetHotkeyAction(border, out var action))
        {
            return;
        }

        if (vm.CapturingHotkeyAction != action)
        {
            if ((e.Key is Key.Enter or Key.Space) && e.KeyModifiers == KeyModifiers.None)
            {
                vm.BeginCaptureHotkey(action);
                e.Handled = true;
            }
            return;
        }

        if (e.Key is Key.Escape)
        {
            vm.CancelCaptureHotkey(action);
            e.Handled = true;
            return;
        }

        if (e.Key is Key.LeftCtrl or Key.RightCtrl
            or Key.LeftAlt or Key.RightAlt
            or Key.LeftShift or Key.RightShift
            or Key.LWin or Key.RWin)
        {
            return;
        }

        var definition = HotkeyDefinition.FromKeyEvent(e.KeyModifiers, e.Key);
        if (definition is null)
        {
            return;
        }

        vm.ApplyCapturedHotkey(action, definition);
        e.Handled = true;
    }

    private void HotkeyRowLostFocus(object? sender, FocusChangedEventArgs e)
    {
        if (sender is Border border
            && ViewModel is { } vm
            && TryGetHotkeyAction(border, out var action))
        {
            vm.CancelCaptureHotkey(action);
        }
    }

    private static bool TryGetHotkeyAction(Border border, out GlobalHotkeyAction action)
    {
        if (border.Tag is GlobalHotkeyAction value)
        {
            action = value;
            return true;
        }

        action = default;
        return false;
    }
}
