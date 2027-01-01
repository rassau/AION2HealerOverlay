using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Reflection;
using Avalonia.Threading;
using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.Presentation;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Audio;
using Cloris.Aion2Flow.Services.Hotkeys;
using Cloris.Aion2Flow.Services.Settings;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Cloris.Aion2Flow.ViewModels;

// The settings window's tabs. Their buttons: the app's down the left, System last; the frames' and windows' (Meter to
// RotationExplorer) in a column of their own, in this order (build 134); the tour finds one by its Tag, the tab.
// PlayerHistory: the player history's and the player recap's (the user's wish, 16 Dec 2026); BattleRoyale: the leader board's too.
public enum SettingsTab
{
    General,
    Shortcuts,
    Scenes,
    Workflows,
    Visuals,
    Audio,
    Meter,
    GroupFrame,
    SkillMonitor,
    FightGraphs,
    HiddenCubes,
    PetFarming,
    Map,
    PvpRecap,
    PlayerList,
    Mvp,
    LudraTrial,
    NextMechanic,
    WorldBosses,
    BattleRoyale,
    TwinLibrary,
    PlayerHistory,
    RotationExplorer,
    System,
}

// A meter column that shows by itself for some classes: aggro (Auto: tanks), recovery time (Auto: Clerics); or always
// Show or Hide. The map's Lowest HP on top goes the same way (Auto: Clerics; Show on, Hide off), and the World bosses frame's map
// (Auto: with the game's own).
public enum AggroColumnMode
{
    Auto,
    Show,
    Hide,
}

// What the bottom bar shows of the odyle energy: as the game does, the rewards it pays for, or the runs with premium.
public enum OdyleDisplay
{
    Energy,
    Rewards,
    Runs,
}

// A version in the patch notes' drop-down (System tab), marked while it's the one installed.
public sealed record PatchNotesOption(PatchNotes.Section Section, bool IsInstalled)
{
    public string Label => Section.Label;

    // installed: the running version, "1.0.75" (a prerelease's "-beta" or a commit's "+…" after it).
    public static PatchNotesOption[] For(IEnumerable<PatchNotes.Section> sections, string? installed)
    {
        var build = installed?.Split('-', '+')[0].Split('.') is ["1", "0", var patch] && int.TryParse(patch, System.Globalization.CultureInfo.InvariantCulture, out var number) ? number : -1;
        return [.. sections.Select(section => new PatchNotesOption(section, section.Covers(build)))];
    }
}

public sealed partial class SettingsFlyoutViewModel : ObservableObject
{
    private readonly LanguageService _languageService;
    private readonly SettingsService _settingsService;
    private readonly PlayerNameDisplayService _playerNameDisplay;
    private readonly UiScaleService _uiScale;
    private readonly AppUpdateService _updateService;
    private readonly ProcessForegroundWatcher _processForegroundWatcher;
    private readonly GlobalHotkeyService _globalHotkeyService;
    private readonly bool _isApplyingPersistedSettings;
    private bool _hasObservedHotkeyRegistrationState;
    private bool _isHotkeyRegistrationWindowAttached;

    public SettingsFlyoutViewModel(LocalizationService localization, LanguageService languageService, SettingsService settingsService, PlayerNameDisplayService playerNameDisplay, UiScaleService uiScale, AppUpdateService updateService, ProcessForegroundWatcher processForegroundWatcher, GlobalHotkeyService globalHotkeyService)
    {
        Localization = localization;
        _languageService = languageService;
        _settingsService = settingsService;
        _playerNameDisplay = playerNameDisplay;
        _uiScale = uiScale;
        _updateService = updateService;
        _processForegroundWatcher = processForegroundWatcher;
        _globalHotkeyService = globalHotkeyService;
        AlertSounds = new AlertSounds(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(settingsService.FilePath)) ?? ".", "alert-sounds"));

        BossParticipation = new BossParticipationViewModel(this);
        var persisted = _settingsService.Current;
        if (!string.IsNullOrWhiteSpace(persisted.Language))
        {
            _languageService.SetLanguage(persisted.Language);
        }

        _isApplyingPersistedSettings = true;
        try
        {
            TopmostMode = persisted.TopmostMode;
            MaxVisibleCombatantRows = persisted.MaxVisibleCombatantRows;
            MeterMaxHeight = persisted.MeterMaxHeight;
            MeterWidth = persisted.MeterWidth;
            MeterGrowsUp = persisted.MeterGrowsUp;
            CombatantSortMetric = persisted.CombatantSortMetric;
            CombatantSortAscending = persisted.CombatantSortAscending;
            CombatantStatisticsScope = persisted.CombatantStatisticsScope;
            SceneKind = persisted.SceneKind;
            UseCompactMainMetrics = persisted.UseCompactMainMetrics;
            ShowDamagePerSecondColumn = persisted.ShowDamagePerSecondColumn;
            ShowDamageColumn = persisted.ShowDamageColumn;
            ShowHealingPerSecondColumn = persisted.ShowHealingPerSecondColumn;
            ShowHealingColumn = persisted.ShowHealingColumn;
            IncludeOverhealing = persisted.IncludeOverhealing;
            BarColorsByClass = persisted.BarColorsByClass;
            ShowDamageTakenColumn = persisted.ShowDamageTakenColumn;
            ShowUnhealedHealthColumn = persisted.ShowUnhealedHealthColumn;
            AggroColumn = persisted.AggroColumn ?? (persisted.ShowAggroColumn ? AggroColumnMode.Show : AggroColumnMode.Auto);
            RecoveryTimeColumn = persisted.RecoveryTimeColumn;
            ShowStaggerColumn = persisted.ShowStaggerColumn;
            ShowKillsColumn = persisted.ShowKillsColumn;
            ShowLastHitsColumn = persisted.ShowLastHitsColumn;
            ShowCreditedColumn = persisted.ShowCreditedColumn;
            ShowDeathsColumn = persisted.ShowDeathsColumn;
            MeterShowDeaths = persisted.MeterShowDeaths;
            ShowTimeAliveColumn = persisted.ShowTimeAliveColumn;
            ShowDamagePerSecondAliveColumn = persisted.ShowDamagePerSecondAliveColumn;
            ShowCombatPowerColumn = persisted.ShowCombatPowerColumn;
            ShowGearScoreColumn = persisted.ShowGearScoreColumn;
            MeterColumnOrder = ColumnOrder(persisted.MeterColumnOrder);
            (MeterFooterColumns, MeterFooterPartyColumns) = FooterColumnsOf(persisted.MeterFooterColumns, persisted.MeterFooterPartyColumns);
            SoloMeterColumns = SoloColumnsOf(persisted.SoloMeterColumns);
            AlwaysShowSoloMeter = persisted.AlwaysShowSoloMeter;
            ShowBossShareColumn = persisted.ShowBossShareColumn;
            ShowTotalDamagePerSecond = persisted.ShowTotalDamagePerSecond;
            ShowColumnHeaders = persisted.ShowColumnHeaders;
            BossSectionExpanded = persisted.BossSectionExpanded;
            ShowOverviewSumRow = persisted.ShowOverviewSumRow;
            ShowBossSumRow = persisted.ShowBossSumRow;
            MeterShowsDungeonOverview = persisted.MeterShowsDungeonOverview;
            MeterShowsBossFightList = persisted.MeterShowsBossFightList;
            MeterShowPartyNumbers = persisted.MeterShowPartyNumbers;
            MeterGroupByParty = persisted.MeterGroupByParty;
            ShowPartySumRows = persisted.ShowPartySumRows;
            BossTimeLimitMinutes = persisted.BossTimeLimitMinutes;
            DummyPullSeconds = persisted.DummyPullSeconds;
            DummyCutoffSeconds = persisted.DummyCutoffSeconds;
            FrameRatePollMilliseconds = persisted.FrameRatePollMilliseconds;
            PingGraphSmooth = persisted.PingGraphSmooth;
            FrameRateGraphSmooth = persisted.FrameRateGraphSmooth;
            FooterGraphsScalePercent = persisted.FooterGraphsScalePercent;
            FooterGraphsOpacityPercent = persisted.FooterGraphsOpacityPercent;
            OdyleDisplay = persisted.OdyleDisplay;
            OdylePerReward = persisted.OdylePerReward;
            EncounterTimeDisplayFormat = persisted.EncounterTimeDisplayFormat;
            ShowFocusStatusBar = persisted.ShowFocusStatusBar;
            ShowPaceLine = persisted.ShowPaceLine;
            ShowPlayerNames = persisted.ShowPlayerNames;
            PlayerSelfMarkerDisplayMode = persisted.PlayerSelfMarkerDisplayMode;
            ShowPlayerShortServerName = persisted.ShowPlayerShortServerName;
            ServerNamesByFrame = persisted.ServerNamesByFrame;
            ShowPlayerLegionName = persisted.ShowPlayerLegionName;
            TintPlayerNamesByFaction = persisted.TintPlayerNamesByFaction;
            SkillMonitorEnabled = persisted.SkillMonitorEnabled;
            SkillMonitorBuffsFromAnyone = persisted.SkillMonitorBuffsFromAnyone;
            SkillMonitorDebuffsFromAnyone = persisted.SkillMonitorDebuffsFromAnyone;
            GroupFrameEnabled = persisted.GroupFrameEnabled;
            FightGraphsEnabled = persisted.FightGraphsEnabled;
            FightGraphsShowMembers = persisted.FightGraphsShowMembers;
            FightGraphsShowOtherDeaths = persisted.FightGraphsShowOtherDeaths;
            FightGraphsSmoothCurves = persisted.FightGraphsSmoothCurves;
            FightGraphsOverviewThousands = persisted.FightGraphsOverviewThousands;
            FightGraphsOverviewOtherDeaths = persisted.FightGraphsOverviewOtherDeaths;
            FightGraphsShowOverview = persisted.FightGraphsShowOverview;
            FightGraphsNewBestsInTitle = persisted.FightGraphsNewBestsInTitle;
            FightGraphsScalePercent = persisted.FightGraphsScalePercent;
            FightGraphsHeight = persisted.FightGraphsHeight;
            FightGraphsGrowsUp = persisted.FightGraphsGrowsUp;
            FightGraphsBestMetric = persisted.FightGraphsBestMetric;
            FightGraphsUhs = persisted.FightGraphsUhs;
            FightGraphsTaken = persisted.FightGraphsTaken;
            FightGraphsRec = persisted.FightGraphsRec;
            List<string> clickable = [.. persisted.ClickableWithoutFocus];
            // The meter clickable without focus, as in its old interactive mode, once for settings from before it had that.
            if (!persisted.MeterClickableAdded && !clickable.Contains(MeterKey))
                clickable.Add(MeterKey);
            // The rotation explorer came into it on (build 86), like the twin library: once for settings from before.
            if (!persisted.RotationExplorerClickableAdded && !clickable.Contains(RotationExplorerKey))
                clickable.Add(RotationExplorerKey);
            // And the player history (build 128).
            if (!persisted.PlayerHistoryClickableAdded && !clickable.Contains(PlayerHistoryKey))
                clickable.Add(PlayerHistoryKey);
            ClickableWithoutFocus = clickable;
            TitleClickable = [.. persisted.TitleClickable];
            FightGraphsOpacityPercent = persisted.FightGraphsOpacityPercent;
            SkillMonitorOpacityPercent = persisted.SkillMonitorOpacityPercent;
            TwinLibraryScalePercent = persisted.TwinLibraryScalePercent;
            TwinLibraryOpacityPercent = persisted.TwinLibraryOpacityPercent;
            RotationExplorerScalePercent = persisted.RotationExplorerScalePercent;
            RotationExplorerOpacityPercent = persisted.RotationExplorerOpacityPercent;
            RotationExplorerLeftOutAsPercent = persisted.RotationExplorerLeftOutAsPercent;
            RotationExplorerBuffStarts = persisted.RotationExplorerBuffStarts;
            RotationExplorerBuffEnds = persisted.RotationExplorerBuffEnds;
            RotationExplorerDebuffStarts = persisted.RotationExplorerDebuffStarts;
            RotationExplorerDebuffEnds = persisted.RotationExplorerDebuffEnds;
            SkillMonitorScalePercent = persisted.SkillMonitorScalePercent;
            UiScalePercent = persisted.UiScalePercent;
            Font = persisted.Font;
            FontSizePercent = persisted.FontSizePercent;
            OverlayOpacityPercent = persisted.OverlayOpacityPercent;
            DetailOpacityPercent = persisted.DetailOpacityPercent;
            GroupFrameScalePercent = persisted.GroupFrameScalePercent;
            GroupFrameShowMyBuffs = persisted.GroupFrameShowMyBuffs;
            GroupFrameShowDebuffs = persisted.GroupFrameShowDebuffs;
            GroupFrameLearnDebuffs = persisted.GroupFrameLearnDebuffs;
            GroupFrameShowOtherBuffs = persisted.GroupFrameShowOtherBuffs;
            GroupFrameShowPermanentBuffs = persisted.GroupFrameShowPermanentBuffs;
            GroupFrameShowItemBuffs = persisted.GroupFrameShowItemBuffs;
            GroupFrameShieldOnRight = persisted.GroupFrameShieldOnRight;
            GroupFrameShieldAnimation = persisted.GroupFrameShieldAnimation;
            GroupFrameGreenMeters = persisted.GroupFrameGreenMeters;
            GroupFrameOrangeMeters = persisted.GroupFrameOrangeMeters;
            GroupFrameRangeMeters = persisted.GroupFrameRangeMeters;
            GroupFrameShowDeaths = persisted.GroupFrameShowDeaths;
            GroupFrameShowClassIcons = persisted.GroupFrameShowClassIcons;
            // The cube finder was the group frame's until it got a frame of its own: shown there (with the group frame on)
            // is on here.
            HiddenCubesEnabled = persisted.HiddenCubesEnabled ?? (persisted.GroupFrameEnabled && persisted.GroupFrameCubeFinder != GroupFrameCubeFinder.Off);
            HiddenCubesSound = persisted.HiddenCubesSound ?? persisted.GroupFrameCubeFinder == GroupFrameCubeFinder.Sound;
            // Settings from before the cubes had sounds of their own play as before: the blip at the boss alert's volume; a
            // large cube's own sound is on or off with the cube's until switched itself (see HiddenCubesLargeSound), as loud.
            HiddenCubesSoundName = persisted.HiddenCubesSoundName;
            HiddenCubesVolumePercent = persisted.HiddenCubesVolumePercent ?? persisted.GroupFrameAlertVolumePercent;
            _hiddenCubesLargeSound = persisted.HiddenCubesLargeSound;
            HiddenCubesLargeSoundName = persisted.HiddenCubesLargeSoundName;
            HiddenCubesLargeVolumePercent = persisted.HiddenCubesLargeVolumePercent ?? HiddenCubesVolumePercent;
            HiddenCubesScalePercent = persisted.HiddenCubesScalePercent;
            HiddenCubesOpacityPercent = persisted.HiddenCubesOpacityPercent;
            PetFarmingEnabled = persisted.PetFarmingEnabled;
            PetFarmingScalePercent = persisted.PetFarmingScalePercent;
            PetFarmingOpacityPercent = persisted.PetFarmingOpacityPercent;
            PetFarmingArrowSide = persisted.PetFarmingArrowSide;
            PetFarmingDistanceSide = persisted.PetFarmingDistanceSide;
            PetFarmingSoundEnabled = persisted.PetFarmingSoundEnabled;
            PetFarmingSound = persisted.PetFarmingSound;
            PetFarmingVolumePercent = persisted.PetFarmingVolumePercent;
            PetFarmingTrackedPets = persisted.PetFarmingTrackedPets;
            PetFarmingListedMinutes = persisted.PetFarmingListedMinutes;
            MapEnabled = persisted.MapEnabled;
            MapShowPets = persisted.MapShowPets;
            MapPetRingWidth = persisted.MapPetRingWidth;
            MapShowCubes = persisted.MapShowCubes;
            MapShowSafeSquare = persisted.MapShowSafeSquare;
            MapShowEnemies = persisted.MapShowEnemies;
            MapShowAllies = persisted.MapShowAllies;
            MapShowGroup = persisted.MapShowGroup;
            MapPartyByHp = persisted.MapPartyByHp;
            MapLowHpPercent = persisted.MapLowHpPercent;
            MapShowLegion = persisted.MapShowLegion;
            MapRingWidth = persisted.MapRingWidth;
            MapMaxPlayers = persisted.MapMaxPlayers;
            MapPlayerIconSize = persisted.MapPlayerIconSize;
            MapCubeIconSize = persisted.MapCubeIconSize;
            MapArrowSize = persisted.MapArrowSize;
            MapShowRanks = persisted.MapShowRanks;
            MapRankPlacement = persisted.MapRankPlacement;
            MapOpacityPercent = persisted.MapOpacityPercent;
            MapFramesPerSecond = persisted.MapFramesPerSecond;
            UseMomentum = persisted.UseMomentum;
            SmoothPositionUpdates = persisted.SmoothPositionUpdates;
            SmoothPlayerMovement = persisted.SmoothPlayerMovement;
            PvpRecapEnabled = persisted.PvpRecapEnabled;
            PvpRecapScalePercent = persisted.PvpRecapScalePercent;
            PvpRecapOpacityPercent = persisted.PvpRecapOpacityPercent;
            PvpRecapWindowSeconds = persisted.PvpRecapWindowSeconds;
            PvpRecapPlayers = persisted.PvpRecapPlayers;
            PvpRecapSkills = persisted.PvpRecapSkills;
            PvpRecapAfterRespawnSeconds = persisted.PvpRecapAfterRespawnSeconds;
            PlayerListEnabled = persisted.PlayerListEnabled;
            PlayerListScalePercent = persisted.PlayerListScalePercent;
            PlayerListOpacityPercent = persisted.PlayerListOpacityPercent;
            PlayerListMaxEnemies = persisted.PlayerListMaxEnemies;
            PlayerListMaxAllies = persisted.PlayerListMaxAllies;
            PlayerListHideGroup = persisted.PlayerListHideGroup;
            PlayerListShowArrows = persisted.PlayerListShowArrows;
            PlayerListSort = persisted.PlayerListSort;
            PlayerListSortReversed = persisted.PlayerListSortReversed;
            PlayerListAlert = persisted.PlayerListAlert;
            PlayerListAlertRank = persisted.PlayerListAlertRank;
            PlayerListAlertSoundName = persisted.PlayerListAlertSoundName;
            PlayerListAlertVolumePercent = persisted.PlayerListAlertVolumePercent;
            PlayerListStealthNote = persisted.PlayerListStealthNote;
            PlayerListStealthSoundName = persisted.PlayerListStealthSoundName;
            PlayerListStealthVolumePercent = persisted.PlayerListStealthVolumePercent;
            MvpEnabled = persisted.MvpEnabled;
            MvpScalePercent = persisted.MvpScalePercent;
            MvpOpacityPercent = persisted.MvpOpacityPercent;
            MvpPictures = persisted.MvpPictures;
            PlayerRecapEnabled = persisted.PlayerRecapEnabled;
            PlayerRecapScalePercent = persisted.PlayerRecapScalePercent;
            PlayerRecapOpacityPercent = persisted.PlayerRecapOpacityPercent;
            PlayerRecapShowsForceMembers = persisted.PlayerRecapShowsForceMembers;
            PlayerRecapShowsJoinRequests = persisted.PlayerRecapShowsJoinRequests;
            CenterLineShown = persisted.CenterLineShown;
            LudraTrialEnabled = persisted.LudraTrialEnabled;
            LudraTrialSize = persisted.LudraTrialSize;
            LudraTrialOpacityPercent = persisted.LudraTrialOpacityPercent;
            NextMechanicEnabled = persisted.NextMechanicEnabled;
            NextMechanicForecast = persisted.NextMechanicForecast;
            NextMechanicToDoOnly = persisted.NextMechanicToDoOnly;
            NextMechanicScalePercent = persisted.NextMechanicScalePercent;
            NextMechanicOpacityPercent = persisted.NextMechanicOpacityPercent;
            WorldBossesEnabled = persisted.WorldBossesEnabled;
            WorldBossesScalePercent = persisted.WorldBossesScalePercent;
            WorldBossesOpacityPercent = persisted.WorldBossesOpacityPercent;
            WorldBossesMinutes = persisted.WorldBossesMinutes;
            WorldBossesSoundEnabled = persisted.WorldBossesSoundEnabled;
            WorldBossesSound = persisted.WorldBossesSound;
            WorldBossesVolumePercent = persisted.WorldBossesVolumePercent;
            WorldBossesSecondEnabled = persisted.WorldBossesSecondEnabled;
            WorldBossesSecondMinutes = persisted.WorldBossesSecondMinutes;
            WorldBossesSecondSound = persisted.WorldBossesSecondSound;
            WorldBossesSecondVolumePercent = persisted.WorldBossesSecondVolumePercent;
            WorldBossesNextThree = persisted.WorldBossesNextThree;
            WorldBossesMap = persisted.WorldBossesMap;
            WorldBossesMapSize = persisted.WorldBossesMapSize;
            BattleRoyaleEnabled = persisted.BattleRoyaleEnabled;
            BattleRoyaleScalePercent = persisted.BattleRoyaleScalePercent;
            BattleRoyaleOpacityPercent = persisted.BattleRoyaleOpacityPercent;
            LeaderBoardEnabled = persisted.LeaderBoardEnabled;
            LeaderBoardScalePercent = persisted.LeaderBoardScalePercent;
            LeaderBoardOpacityPercent = persisted.LeaderBoardOpacityPercent;
            LeaderBoardRows = persisted.LeaderBoardRows;
            PlayerHistoryScalePercent = persisted.PlayerHistoryScalePercent;
            PlayerHistoryOpacityPercent = persisted.PlayerHistoryOpacityPercent;
            DisabledFeatures = [.. persisted.DisabledFeatures];
            MapFeature = persisted.MapFeature;
            DirectionArrows = persisted.DirectionArrows;
            MinimizedFrames = persisted.MeterFolded && !persisted.MinimizedFrames.Contains(MeterKey) ? [.. persisted.MinimizedFrames, MeterKey] : [.. persisted.MinimizedFrames];
            GroupFrameAuraSide = persisted.GroupFrameAuraSide;
            GroupFrameArrowSide = persisted.GroupFrameArrowSide;
            GroupFrameDistanceSide = persisted.GroupFrameDistanceSide;
            GroupFrameHpOpacityPercent = persisted.GroupFrameHpOpacityPercent;
            GroupFrameAuraOpacityPercent = persisted.GroupFrameAuraOpacityPercent;
            GroupFrameArrowOpacityPercent = persisted.GroupFrameArrowOpacityPercent;
            GroupFrameDistanceOpacityPercent = persisted.GroupFrameDistanceOpacityPercent;
            GroupFrameAlertEnabled = persisted.GroupFrameAlertEnabled;
            GroupFrameAlertVolumePercent = persisted.GroupFrameAlertVolumePercent;
            GroupFrameAlertQuietSeconds = persisted.GroupFrameAlertQuietSeconds;
            GroupFrameAlertSound = persisted.GroupFrameAlertSound;
            GroupFrameAlertSounds = [.. persisted.GroupFrameAlertSounds];
            UpdateAutomatically = persisted.UpdateAutomatically;
            LookUpDigitalTwins = persisted.LookUpDigitalTwins;
            UpdateMyselfOnStart = persisted.UpdateMyselfOnStart;
            UseSeenSkillLevels = persisted.UseSeenSkillLevels;
            TwinLookupPauseSeconds = persisted.TwinLookupPauseSeconds;
            BattleResetHotkey =CreateHotkey(persisted.BattleResetHotkeyModifiers, persisted.BattleResetHotkeyVirtualKey);
            OverlayInteractionHotkey = CreateHotkey(persisted.OverlayInteractionHotkeyModifiers, persisted.OverlayInteractionHotkeyVirtualKey);
            if (BattleResetHotkey is not null && BattleResetHotkey == OverlayInteractionHotkey)
            {
                OverlayInteractionHotkey = null;
            }
            MinimizeAllHotkey = CreateHotkey(persisted.MinimizeAllHotkeyModifiers, persisted.MinimizeAllHotkeyVirtualKey);
            if (MinimizeAllHotkey is not null && (MinimizeAllHotkey == BattleResetHotkey || MinimizeAllHotkey == OverlayInteractionHotkey))
            {
                MinimizeAllHotkey = null;
            }
            LoadScenes(persisted);
            LoadWorkflows(persisted);
            TutorialDone = persisted.TutorialDone;
            BossParticipationWarning = persisted.BossParticipationWarning;
            BossParticipationPercent = persisted.BossParticipationPercent;
        }
        finally
        {
            _isApplyingPersistedSettings = false;
        }

        foreach (var action in AllHotkeyActions())
        {
            if (!_globalHotkeyService.TrySetHotkey(action, GetHotkey(action)))
                SetHotkeyValue(action, null);
        }

        RebuildLanguageOptions();
        RefreshWorkflowTriggerLabels();
        SelectedLanguage = Languages.FirstOrDefault(x => string.Equals(x.Code, _languageService.CurrentLanguage, StringComparison.Ordinal));

        _processForegroundWatcher.ForegroundChanged += OnForegroundChanged;
        _updateService.PropertyChanged += OnUpdatePropertyChanged;
        Localization.LanguageChanged += OnLocalizationLanguageChanged;
    }

    public LocalizationService Localization { get; }

    public ObservableCollection<LanguageOption> Languages { get; } = [];

    public IReadOnlyList<TopmostMode> TopmostModeOptions { get; } = [TopmostMode.GameForeground, TopmostMode.Always, TopmostMode.Never];

    public IReadOnlyList<int> RowCountOptions { get; } = [5, 6, 7, 8, 9, 10];

    public IReadOnlyList<CombatantSortMetric> CombatantSortMetricOptions { get; } = Enum.GetValues<CombatantSortMetric>();

    public IReadOnlyList<CombatantStatisticsScope> CombatantStatisticsScopeOptions { get; } = [CombatantStatisticsScope.Self, CombatantStatisticsScope.Party, CombatantStatisticsScope.Force, CombatantStatisticsScope.All];

    public IReadOnlyList<SceneKind> SceneKindOptions { get; } = [SceneKind.Standard, SceneKind.Boss];

    public IReadOnlyList<EncounterTimeDisplayFormat> EncounterTimeDisplayFormatOptions { get; } =
        [EncounterTimeDisplayFormat.DecimalSeconds, EncounterTimeDisplayFormat.MinutesSeconds];

    public IReadOnlyList<PlayerSelfMarkerDisplayMode> PlayerSelfMarkerDisplayModeOptions { get; } = [PlayerSelfMarkerDisplayMode.Always, PlayerSelfMarkerDisplayMode.WhenNamesHidden, PlayerSelfMarkerDisplayMode.Hidden];

    public IReadOnlyList<int> BossTimeLimitOptions { get; } = [0, 3, 4, 5, 6, 8, 10, 15];

    public IReadOnlyList<int> GroupFrameDistanceOptions { get; } = [5, 10, 15, 20, 25, 30, 35, 40, 45, 50, 55, 60];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAlwaysOnTop))]
    [NotifyPropertyChangedFor(nameof(TopmostModeDisplay))]
    public partial TopmostMode TopmostMode { get; set; } = TopmostMode.GameForeground;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAlwaysOnTop))]
    public partial bool IsTopMost { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MaxVisibleCombatantRowsDisplay))]
    public partial int MaxVisibleCombatantRows { get; set; } = 5;

    // How tall the meter may grow in its own units at 100 % font size, set with its grip (0: as tall as Visible rows make it).
    // Saved as it's set, apart from the rest (like a frame's place).
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsMeterHeightSet))]
    [NotifyPropertyChangedFor(nameof(MaxVisibleCombatantRowsDisplay))]
    public partial int MeterMaxHeight { get; set; }

    // The grip sets the meter's rows: Settings → DPS meter → Visible rows says so and takes no clicks meanwhile.
    public bool IsMeterHeightSet => MeterMaxHeight > 0;

    partial void OnMeterMaxHeightChanged(int value)
    {
        if (!_isApplyingPersistedSettings)
            _settingsService.Update(s => s.MeterMaxHeight = value);
    }

    // How wide the meter is in its own units at 100 % font size, set with its grip as well (0: as wide as its columns and its
    // title line make it). Saved as it's set, like the height.
    [ObservableProperty]
    public partial int MeterWidth { get; set; }

    partial void OnMeterWidthChanged(int value)
    {
        if (!_isApplyingPersistedSettings)
            _settingsService.Update(s => s.MeterWidth = value);
    }

    // The meter grows upward from its bottom right corner (its grip then top left in its title line), or downward (at first).
    [ObservableProperty]
    public partial bool MeterGrowsUp { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CombatantSortMetricDisplay))]
    public partial CombatantSortMetric CombatantSortMetric { get; set; } = CombatantSortMetric.DamagePerSecond;

    // The meter's rows the highest first, or (on) the lowest first.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CombatantSortOrderDisplay), nameof(SortArrow))]
    public partial bool CombatantSortAscending { get; set; }

    // Beside the sorted column's head, as in the fight graphs' runs tables.
    public string SortArrow => CombatantSortAscending ? " ▴" : " ▾";

    // A click on a column's head: the rows go by that column, the highest first; a click on the column they go by already
    // turns the order round.
    [RelayCommand]
    private void SortBy(CombatantSortMetric metric)
    {
        if (CombatantSortMetric == metric)
            CombatantSortAscending = !CombatantSortAscending;
        else
            (CombatantSortMetric, CombatantSortAscending) = (metric, false);
    }

    // The meter's metric columns left to right, each once (AppSettings.MeterColumnOrder): where its tables put each column's
    // cells and head (CombatantColumnLayoutViewModel.Order).
    [ObservableProperty]
    public partial CombatantSortMetric[] MeterColumnOrder { get; set; } = Enum.GetValues<CombatantSortMetric>();

    // A column's head dropped onto another's (MeterGeometry.AttachColumnDrag).
    public void MoveMeterColumn(CombatantSortMetric column, CombatantSortMetric onto) => MeterColumnOrder = MovedColumn(MeterColumnOrder, column, onto);

    // The column takes onto's place, the ones between move up one toward where it was: dragged to the right it ends up after
    // onto, to the left before it. Hidden columns move along with their neighbours.
    internal static CombatantSortMetric[] MovedColumn(CombatantSortMetric[] order, CombatantSortMetric column, CombatantSortMetric onto)
    {
        var moved = order.ToList();
        var at = moved.IndexOf(onto);
        moved.Remove(column);
        moved.Insert(at, column);
        return [.. moved];
    }

    // The saved names as columns: each known one once in its order, then the ones missing (a version before them saved it) as
    // they come.
    internal static CombatantSortMetric[] ColumnOrder(IEnumerable<string> saved) => [.. Known<CombatantSortMetric>(saved).Concat(Enum.GetValues<CombatantSortMetric>()).Distinct()];

    // A list of the bottom bar's picked columns (AppSettings.MeterFooterColumns, MeterFooterPartyColumns): each known name
    // once, the rest skipped; null stays null (never picked).
    internal static CombatantSortMetric[]? FooterColumnsOf(IEnumerable<string>? saved) => saved is null ? null : [.. Known<CombatantSortMetric>(saved).Distinct()];

    // Both of the bar's lists (AppSettings.MeterFooterColumns, MeterFooterPartyColumns), the starred one of PartyFooterColumns
    // only. Builds 142-144 (never released) saved one list, its UHS and Rec. the party's: without a starred list they move there.
    internal static (CombatantSortMetric[]? Own, CombatantSortMetric[]? Party) FooterColumnsOf(IEnumerable<string>? own, IEnumerable<string>? party)
    {
        var (mine, ours) = (FooterColumnsOf(own), FooterColumnsOf(party)?.Intersect(PartyFooterColumns).ToArray());
        if (mine is null || ours is not null)
            return (mine, ours);

        CombatantSortMetric[] moved = [CombatantSortMetric.UnhealedHealth, CombatantSortMetric.RecoveryTime];
        return ([.. mine.Except(moved)], [.. mine.Intersect(moved)]);
    }

    // The same for the solo meter's (AppSettings.SoloMeterColumns).
    internal static SkillColumn[]? SoloColumnsOf(IEnumerable<string>? saved) => saved is null ? null : [.. Known<SkillColumn>(saved).Distinct()];

    private static IEnumerable<T> Known<T>(IEnumerable<string> names) where T : struct, Enum =>
        names.Select(static name => Enum.TryParse<T>(name, out var column) && Enum.IsDefined(column) ? column : (T?)null).OfType<T>();

    // Your own values in the bottom bar (the user's wish, 21 Dec 2026), picked under Bottom bar; null until then.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FooterColumnsShown))]
    [NotifyPropertyChangedFor(nameof(FooterColumnsDisplay))]
    public partial CombatantSortMetric[]? MeterFooterColumns { get; set; }

    // Beside them Taken*, UHS* and Rec.* (PartyFooterColumns), you and your party's added up (the user's wish, 21 Dec 2026),
    // picked there too; null until then.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FooterPartyColumnsShown))]
    [NotifyPropertyChangedFor(nameof(FooterColumnsDisplay))]
    public partial CombatantSortMetric[]? MeterFooterPartyColumns { get; set; }

    internal static readonly CombatantSortMetric[] PartyFooterColumns = [CombatantSortMetric.DamageTaken, CombatantSortMetric.UnhealedHealth, CombatantSortMetric.RecoveryTime];

    // Your values in the bar as they apply now (the meter puts them in MeterColumnOrder): the ones picked, none until then.
    public CombatantSortMetric[] FooterColumnsShown => MeterFooterColumns ?? [];

    // The starred ones likewise; until picked, as in 1.0.138, UHS* while the UHS column shows and Rec.* while the Rec.
    // column shows (Auto included).
    public CombatantSortMetric[] FooterPartyColumnsShown => MeterFooterPartyColumns ?? (ShowUnhealedHealthColumn, ShowRecoveryTimeColumn) switch
    {
        (true, true) => [CombatantSortMetric.UnhealedHealth, CombatantSortMetric.RecoveryTime],
        (true, false) => [CombatantSortMetric.UnhealedHealth],
        (false, true) => [CombatantSortMetric.RecoveryTime],
        _ => [],
    };

    // A Show/Hide of the bar's (party: a starred one): from then on the bar keeps both lists as they show now, whatever the
    // table's columns do. The starred list first, so a save between the two never reads as one of builds 142-144.
    public void ToggleFooterColumn(CombatantSortMetric column, bool party = false)
    {
        var (own, starred) = (FooterColumnsShown, FooterPartyColumnsShown);
        var shown = party ? starred : own;
        shown = Array.IndexOf(shown, column) >= 0 ? [.. shown.Where(each => each != column)] : [.. shown, column];
        (MeterFooterPartyColumns, MeterFooterColumns) = party ? (shown, own) : (starred, shown);
    }

    public string FooterColumnsDisplay =>
        $"{FooterColumnsShown.Length + FooterPartyColumnsShown.Length}/{Enum.GetValues<CombatantSortMetric>().Length + PartyFooterColumns.Length}";

    // The solo meter's columns (the user's wish, 21 Dec 2026), picked under Solo content DPS meter; null until then: the
    // eight of the wish (DefaultSoloColumns). The tables show them in SkillColumn's order.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SoloColumnsShown))]
    [NotifyPropertyChangedFor(nameof(SoloColumnsDisplay))]
    public partial SkillColumn[]? SoloMeterColumns { get; set; }

    internal static readonly SkillColumn[] DefaultSoloColumns = [SkillColumn.DamagePerSecond, SkillColumn.TotalDamage, SkillColumn.TotalHealing, SkillColumn.Hits,
        SkillColumn.Critical, SkillColumn.Smite, SkillColumn.MultiHit, SkillColumn.Evade];

    public SkillColumn[] SoloColumnsShown => SoloMeterColumns ?? DefaultSoloColumns;

    public void ToggleSoloColumn(SkillColumn column)
    {
        var shown = SoloColumnsShown;
        SoloMeterColumns = Array.IndexOf(shown, column) >= 0 ? [.. shown.Where(each => each != column)] : [.. shown, column];
    }

    public string SoloColumnsDisplay => $"{SoloColumnsShown.Length}/{Enum.GetValues<SkillColumn>().Length}";

    // "Always show Solo content DPS meter": every table shows your skills, also in a group (MainViewModel.RefreshSkills).
    [ObservableProperty]
    public partial bool AlwaysShowSoloMeter { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CombatantStatisticsScopeDisplay))]
    public partial CombatantStatisticsScope CombatantStatisticsScope { get; set; } = CombatantStatisticsScope.All;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SceneKindDisplay))]
    public partial SceneKind SceneKind { get; set; } = SceneKind.Standard;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UseCompactMainMetricsDisplay))]
    public partial bool UseCompactMainMetrics { get; set; } = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowDamagePerSecondColumnDisplay))]
    [NotifyPropertyChangedFor(nameof(MainMetricVisibilityDisplay))]
    public partial bool ShowDamagePerSecondColumn { get; set; } = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowDamageColumnDisplay))]
    [NotifyPropertyChangedFor(nameof(MainMetricVisibilityDisplay))]
    public partial bool ShowDamageColumn { get; set; } = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowHealingPerSecondColumnDisplay))]
    [NotifyPropertyChangedFor(nameof(MainMetricVisibilityDisplay))]
    public partial bool ShowHealingPerSecondColumn { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowHealingColumnDisplay))]
    [NotifyPropertyChangedFor(nameof(MainMetricVisibilityDisplay))]
    public partial bool ShowHealingColumn { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IncludeOverhealingDisplay))]
    public partial bool IncludeOverhealing { get; set; }

    // The meter's bars by class (MainViewModel's class colours) or each player their own; by class at first.
    [ObservableProperty]
    public partial bool BarColorsByClass { get; set; } = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowDamageTakenColumnDisplay))]
    [NotifyPropertyChangedFor(nameof(MainMetricVisibilityDisplay))]
    public partial bool ShowDamageTakenColumn { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowUnhealedHealthColumnDisplay))]
    [NotifyPropertyChangedFor(nameof(MainMetricVisibilityDisplay))]
    [NotifyPropertyChangedFor(nameof(FooterPartyColumnsShown))]
    [NotifyPropertyChangedFor(nameof(FooterColumnsDisplay))]
    public partial bool ShowUnhealedHealthColumn { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowAggroColumn))]
    [NotifyPropertyChangedFor(nameof(ShowAggroColumnDisplay))]
    [NotifyPropertyChangedFor(nameof(MainMetricVisibilityDisplay))]
    public partial AggroColumnMode AggroColumn { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowRecoveryTimeColumn))]
    [NotifyPropertyChangedFor(nameof(ShowRecoveryTimeColumnDisplay))]
    [NotifyPropertyChangedFor(nameof(MainMetricVisibilityDisplay))]
    [NotifyPropertyChangedFor(nameof(FooterPartyColumnsShown))]
    [NotifyPropertyChangedFor(nameof(FooterColumnsDisplay))]
    public partial AggroColumnMode RecoveryTimeColumn { get; set; }

    // The player's character's class, from the live meter (not saved itself: the game says it again within seconds of a
    // fight; LastPlayerClass keeps the last one for the map's and the direction arrows' Auto).
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowAggroColumn))]
    [NotifyPropertyChangedFor(nameof(ShowAggroColumnDisplay))]
    [NotifyPropertyChangedFor(nameof(ShowRecoveryTimeColumn))]
    [NotifyPropertyChangedFor(nameof(ShowRecoveryTimeColumnDisplay))]
    [NotifyPropertyChangedFor(nameof(MainMetricVisibilityDisplay))]
    [NotifyPropertyChangedFor(nameof(FooterPartyColumnsShown))]
    [NotifyPropertyChangedFor(nameof(FooterColumnsDisplay))]
    public partial CharacterClass? LocalPlayerClass { get; set; }

    // Tanks want the boss's attention, like in the best runs' aggro (BestRunKeys.HigherIsBetter): Templars and Gladiators.
    public bool ShowAggroColumn => AggroColumn switch
    {
        AggroColumnMode.Show => true,
        AggroColumnMode.Hide => false,
        _ => LocalPlayerClass is CharacterClass.Templar or CharacterClass.Gladiator,
    };

    // A healer's figure, like UHS: Auto shows it for Clerics.
    public bool ShowRecoveryTimeColumn => RecoveryTimeColumn switch
    {
        AggroColumnMode.Show => true,
        AggroColumnMode.Hide => false,
        _ => LocalPlayerClass is CharacterClass.Cleric,
    };

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowStaggerColumnDisplay))]
    [NotifyPropertyChangedFor(nameof(MainMetricVisibilityDisplay))]
    public partial bool ShowStaggerColumn { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowKillsColumnDisplay))]
    [NotifyPropertyChangedFor(nameof(MainMetricVisibilityDisplay))]
    public partial bool ShowKillsColumn { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowLastHitsColumnDisplay))]
    [NotifyPropertyChangedFor(nameof(MainMetricVisibilityDisplay))]
    public partial bool ShowLastHitsColumn { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowCreditedColumnDisplay))]
    [NotifyPropertyChangedFor(nameof(MainMetricVisibilityDisplay))]
    public partial bool ShowCreditedColumn { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowDeathsColumnDisplay))]
    [NotifyPropertyChangedFor(nameof(MainMetricVisibilityDisplay))]
    public partial bool ShowDeathsColumn { get; set; }

    // "Deaths beside the name": each player's deaths beside their name in the meter's rows (CombatantColumnLayoutViewModel).
    [ObservableProperty]
    public partial bool MeterShowDeaths { get; set; } = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowTimeAliveColumnDisplay))]
    [NotifyPropertyChangedFor(nameof(MainMetricVisibilityDisplay))]
    public partial bool ShowTimeAliveColumn { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowDamagePerSecondAliveColumnDisplay))]
    [NotifyPropertyChangedFor(nameof(MainMetricVisibilityDisplay))]
    public partial bool ShowDamagePerSecondAliveColumn { get; set; }

    // The combat power and gear score columns (the user's wish, 16 Dec 2026).
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowCombatPowerColumnDisplay))]
    [NotifyPropertyChangedFor(nameof(MainMetricVisibilityDisplay))]
    public partial bool ShowCombatPowerColumn { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowGearScoreColumnDisplay))]
    [NotifyPropertyChangedFor(nameof(MainMetricVisibilityDisplay))]
    public partial bool ShowGearScoreColumn { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowBossShareColumnDisplay))]
    [NotifyPropertyChangedFor(nameof(MainMetricVisibilityDisplay))]
    public partial bool ShowBossShareColumn { get; set; } = true;

    [ObservableProperty]
    public partial bool BossSectionExpanded { get; set; } = true;

    // "Add overview sum row" (the user's wish, 19 Dec 2026): the Sum row of the whole table under it, whatever the party
    // settings (PartyRows.Show).
    [ObservableProperty]
    public partial bool ShowOverviewSumRow { get; set; }

    // "Add boss sum row": the Sum row under each boss fight's players (BossFightViewModel.ShowSum).
    [ObservableProperty]
    public partial bool ShowBossSumRow { get; set; }

    // "Dungeon overview": the meter's table; hidden, the meter of an All fights scene leaves it out and shows its boss fight
    // section (MainViewModel.HidesDungeonOverview). "Boss fight list": the folded list of boss fights under the table; hidden,
    // the meter leaves it out (MainViewModel.HidesBossFightList). Each on its own (b136), history entries too (b137).
    [ObservableProperty]
    public partial bool MeterShowsDungeonOverview { get; set; } = true;

    [ObservableProperty]
    public partial bool MeterShowsBossFightList { get; set; } = true;

    // "Party numbers", "Group rows by party" and "Add party sum rows" (PartyRows): each counts only while the ones before it
    // are on (MainViewModel.GroupsByParty, ShowsPartySums), and stays as set while they're off.
    [ObservableProperty]
    public partial bool MeterShowPartyNumbers { get; set; }

    [ObservableProperty]
    public partial bool MeterGroupByParty { get; set; }

    [ObservableProperty]
    public partial bool ShowPartySumRows { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BossTimeLimitDisplay))]
    public partial int BossTimeLimitMinutes { get; set; }

    // A training dummy pull's length (0: until you stop) and the pause that ends one (see TrainingDummyRules).
    [ObservableProperty]
    public partial int DummyPullSeconds { get; set; }

    [ObservableProperty]
    public partial int DummyCutoffSeconds { get; set; } = 5;

    [ObservableProperty]
    public partial int FrameRatePollMilliseconds { get; set; } = 250;

    [ObservableProperty]
    public partial bool PingGraphSmooth { get; set; } = true;

    [ObservableProperty]
    public partial bool FrameRateGraphSmooth { get; set; } = true;

    // The odyle energy in the bottom bar (its hover text shows everything), and the price of a reward.
    [ObservableProperty]
    public partial OdyleDisplay OdyleDisplay { get; set; }

    [ObservableProperty]
    public partial int OdylePerReward { get; set; } = 40;

    public static IReadOnlyList<OdyleDisplay> OdyleDisplayOptions { get; } = [OdyleDisplay.Energy, OdyleDisplay.Rewards, OdyleDisplay.Runs];

    // The ping and FPS graphs' own size and opacity, followed while their sliders move and saved once they're let go (as
    // the meter's): at 100 % both graphs side by side are as wide as the meter, and 60 % is the meter's own look.
    [ObservableProperty]
    public partial int FooterGraphsScalePercent { get; set; } = 100;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FooterGraphsContentOpacity))]
    [NotifyPropertyChangedFor(nameof(FooterGraphsBackdropFill))]
    public partial int FooterGraphsOpacityPercent { get; set; } = 60;

    public double FooterGraphsContentOpacity => ContentOpacity(FooterGraphsOpacityPercent);

    public double FooterGraphsBackdropFill => BackdropFill(FooterGraphsOpacityPercent);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowTotalDamagePerSecondDisplay))]
    [NotifyPropertyChangedFor(nameof(MainMetricVisibilityDisplay))]
    public partial bool ShowTotalDamagePerSecond { get; set; } = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowColumnHeadersDisplay))]
    public partial bool ShowColumnHeaders { get; set; } = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EncounterTimeDisplayFormatDisplay))]
    public partial EncounterTimeDisplayFormat EncounterTimeDisplayFormat { get; set; } = EncounterTimeDisplayFormat.DecimalSeconds;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowFocusStatusBarDisplay))]
    public partial bool ShowFocusStatusBar { get; set; } = true;

    [ObservableProperty]
    public partial bool ShowPaceLine { get; set; } = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowPlayerNamesDisplay))]
    [NotifyPropertyChangedFor(nameof(PlayerNameSettingsDisplay))]
    public partial bool ShowPlayerNames { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PlayerSelfMarkerDisplayModeDisplay))]
    public partial PlayerSelfMarkerDisplayMode PlayerSelfMarkerDisplayMode { get; set; } = PlayerSelfMarkerDisplayMode.WhenNamesHidden;

    // The server behind the names: in General, and the frames' own settings by their keys (see AppSettings.ShowPlayerShortServerName).
    [ObservableProperty]
    public partial bool ShowPlayerShortServerName { get; set; }

    [ObservableProperty]
    public partial IReadOnlyDictionary<string, AggroColumnMode> ServerNamesByFrame { get; set; } = new Dictionary<string, AggroColumnMode>();

    internal PlayerNameDisplayService PlayerNames => _playerNameDisplay;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowPlayerLegionNameDisplay))]
    public partial bool ShowPlayerLegionName { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TintPlayerNamesByFactionDisplay))]
    public partial bool TintPlayerNamesByFaction { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SkillMonitorEnabledDisplay))]
    public partial bool SkillMonitorEnabled { get; set; } = true;

    // The skill monitor's buffs and debuffs from anyone, not only you (see AppSettings.SkillMonitorBuffsFromAnyone).
    [ObservableProperty]
    public partial bool SkillMonitorBuffsFromAnyone { get; set; }

    [ObservableProperty]
    public partial bool SkillMonitorDebuffsFromAnyone { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(GroupFrameEnabledDisplay))]
    public partial bool GroupFrameEnabled { get; set; }

    // The fight graphs frame (see FightGraphsViewModel): shown while on; a curve per party member; the other members'
    // deaths marked too; the overview above the metric graphs.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FightGraphsEnabledDisplay))]
    public partial bool FightGraphsEnabled { get; set; }

    [ObservableProperty]
    public partial bool FightGraphsShowMembers { get; set; }

    [ObservableProperty]
    public partial bool FightGraphsShowOtherDeaths { get; set; }

    // The graphs' curves drawn smooth (an average of the seconds around each).
    [ObservableProperty]
    public partial bool FightGraphsSmoothCurves { get; set; }

    // The overview's amounts on one scale in thousands (K), the rest each to its own peak (100 %) on a right axis.
    [ObservableProperty]
    public partial bool FightGraphsOverviewThousands { get; set; }

    // The overview marks the other members' deaths too.
    [ObservableProperty]
    public partial bool FightGraphsOverviewOtherDeaths { get; set; }

    [ObservableProperty]
    public partial bool FightGraphsShowOverview { get; set; } = true;

    // The folded frame's title line names the metrics the shown pull set new personal bests in.
    [ObservableProperty]
    public partial bool FightGraphsNewBestsInTitle { get; set; } = true;

    // Saved once its slider is let go (SaveOverlayOpacity), like the other sliders.
    [ObservableProperty]
    public partial int FightGraphsScalePercent { get; set; } = 100;

    // How tall the fight graphs frame is in its own units, set with its grip (0: as tall as what it shows). Saved as it's
    // set, apart from the rest (like the meter's grip height).
    [ObservableProperty]
    public partial int FightGraphsHeight { get; set; }

    partial void OnFightGraphsHeightChanged(int value)
    {
        if (!_isApplyingPersistedSettings)
            _settingsService.Update(s => s.FightGraphsHeight = value);
    }

    // The frame grows upward from its bottom right corner (its grip then top left in its title line), or downward (at first).
    [ObservableProperty]
    public partial bool FightGraphsGrowsUp { get; set; }

    partial void OnFightGraphsGrowsUpChanged(bool value) => PersistSettings();

    // The metric that picks a boss's best pull (the graphs' dotted line).
    [ObservableProperty]
    public partial Cloris.Aion2Flow.SceneRuntime.Stores.FightMetric FightGraphsBestMetric { get; set; }

    // The overview's UHS, Taken and Rec.: the group's or the user's own (see BestRunKeys.UsesGroup); UHS and Rec. also
    // pick what the best runs are ranked by.
    [ObservableProperty]
    public partial GroupValueMode FightGraphsUhs { get; set; }

    [ObservableProperty]
    public partial GroupValueMode FightGraphsTaken { get; set; }

    [ObservableProperty]
    public partial GroupValueMode FightGraphsRec { get; set; }

    // The overlay's frames: those in ClickableWithoutFocus take clicks while the game has focus, the others let the mouse
    // through until the overlay has focus, except over the title line of those in TitleClickable (a click there gives the
    // overlay focus).
    public const string GroupFrameKey = "GroupFrame";
    public const string FightGraphsKey = "FightGraphs";
    public const string SkillMonitorKey = "SkillMonitor";
    public const string TwinLibraryKey = "TwinLibrary";
    public const string PlaybackKey = "Playback";
    public const string MeterKey = "Meter";
    public const string HiddenCubesKey = "HiddenCubes";
    public const string PetFarmingKey = "PetFarming";
    public const string MapKey = "Map";
    public const string PvpRecapKey = "PvpRecap";
    public const string PlayerListKey = "PlayerList";
    public const string MvpKey = "Mvp";
    public const string RotationExplorerKey = "RotationExplorer";
    public const string PlayerRecapKey = "PlayerRecap";
    public const string LudraTrialKey = "LudraTrial";
    public const string NextMechanicKey = "NextMechanic";
    public const string WorldBossesKey = "WorldBosses";
    public const string BattleRoyaleKey = "BattleRoyale";
    public const string LeaderBoardKey = "LeaderBoard";
    public const string PlayerHistoryKey = "PlayerHistory";
    public static readonly string[] ClickableFrames =
        [MeterKey, GroupFrameKey, FightGraphsKey, SkillMonitorKey, HiddenCubesKey, PetFarmingKey, MapKey, PvpRecapKey, PlayerListKey, MvpKey, PlayerRecapKey, TwinLibraryKey,
            PlayerHistoryKey, RotationExplorerKey, PlaybackKey];

    [ObservableProperty]
    public partial IReadOnlyList<string> ClickableWithoutFocus { get; set; } = [TwinLibraryKey, PlaybackKey, MeterKey, RotationExplorerKey, PlayerHistoryKey];

    public bool IsClickableWithoutFocus(string frame) => ClickableWithoutFocus.Contains(frame);

    public void ToggleClickableWithoutFocus(string frame) => ClickableWithoutFocus = WithFrame(ClickableWithoutFocus, frame, !IsClickableWithoutFocus(frame));

    partial void OnClickableWithoutFocusChanged(IReadOnlyList<string> value) => PersistSettings();

    // "Title line always clickable": the meter's at first.
    [ObservableProperty]
    public partial IReadOnlyList<string> TitleClickable { get; set; } = [MeterKey];

    public bool IsTitleClickable(string frame) => TitleClickable.Contains(frame);

    public void ToggleTitleClickable(string frame) => TitleClickable = WithFrame(TitleClickable, frame, !IsTitleClickable(frame));

    partial void OnTitleClickableChanged(IReadOnlyList<string> value) => PersistSettings();

    // The frames with that one in or out; the same list when it already is (no change to report then).
    private static IReadOnlyList<string> WithFrame(IReadOnlyList<string> frames, string frame, bool with) =>
        frames.Contains(frame) == with ? frames : with ? [.. frames, frame] : [.. frames.Where(other => other != frame)];

    // The tutorial ran to its end once: until then the meter shows its "?".
    [ObservableProperty]
    public partial bool TutorialDone { get; set; }

    partial void OnTutorialDoneChanged(bool value) => PersistSettings();

    // Settings → General's "Start the tutorial": the meter runs it.
    public event Action? TutorialWanted;

    public void StartTutorial() => TutorialWanted?.Invoke();

    // While the tour runs no workflow applies a scene, nor does a scene's shortcut; Minimize all frames does nothing.
    public bool TutorialRunning { get; set; }

    // The group frame's loot bag: the player's share of the boss fight (the meter updates it with every live frame).
    public BossParticipationViewModel BossParticipation { get; }

    // Whether the loot bag warns at all.
    [ObservableProperty]
    public partial bool BossParticipationWarning { get; set; } = true;

    partial void OnBossParticipationWarningChanged(bool value)
    {
        BossParticipation.Refresh();
        PersistSettings();
    }

    // The share of a boss its loot needs, in percent; saved once its slider is let go, like the other sliders.
    [ObservableProperty]
    public partial double BossParticipationPercent { get; set; } = 3.5;

    partial void OnBossParticipationPercentChanged(double value) => BossParticipation.Refresh();

    // The frames with an eye: each folds down to its name and the eye; the shortcut does all of them at once.
    public static readonly string[] Frames =
        [MeterKey, GroupFrameKey, SkillMonitorKey, FightGraphsKey, HiddenCubesKey, PetFarmingKey, MapKey, PvpRecapKey, PlayerListKey, MvpKey, PlayerRecapKey, LudraTrialKey, NextMechanicKey, WorldBossesKey,
            BattleRoyaleKey, LeaderBoardKey, TwinLibraryKey, PlayerHistoryKey, RotationExplorerKey];

    // Those a scene has: all but Ludra's Trial, Next mechanic, World bosses, Battle royale and Leader board, which come up by
    // themselves once turned on. A scene saved before a frame came has it closed (SceneViewModel), so a workflow would switch
    // them off as you enter the raid they're for, or leave the map whose bosses you wait for.
    public static readonly string[] SceneFrames =
        [.. Frames.Where(static frame => frame is not (LudraTrialKey or NextMechanicKey or WorldBossesKey or BattleRoyaleKey or LeaderBoardKey))];

    [ObservableProperty]
    public partial IReadOnlyList<string> MinimizedFrames { get; set; } = [];

    public bool IsMinimized(string frame) => MinimizedFrames.Contains(frame);

    public void ToggleMinimized(string frame) =>
        MinimizedFrames = IsMinimized(frame) ? [.. MinimizedFrames.Where(other => other != frame)] : [.. MinimizedFrames, frame];

    // With every frame minimized all come back and the meter shows again; otherwise all are minimized, the meter hidden rather
    // than folded (the user's wish, 7 Dec 2026). Its key stays in MinimizedFrames meanwhile, so a meter shown by something else
    // shows folded and the next press still finds all minimized. A frame that's off counts as minimized, so one new in this
    // version (not in older settings' list) or closed meanwhile doesn't make that press hide the meter instead. Not while the
    // tour runs: it shows the meter.
    public void ToggleMinimizeAll()
    {
        if (TutorialRunning)
            return;

        if (Frames.All(frame => IsMinimized(frame) || !IsFrameOn(frame)))
        {
            MinimizedFrames = [];
            MeterShown = true;
        }
        else
        {
            MeterShown = false;
            MinimizedFrames = [.. Frames];
        }
    }

    partial void OnMinimizedFramesChanged(IReadOnlyList<string> value) => PersistSettings();

    // The meter shown (Settings → DPS meter, a scene); off, it's hidden while the overlay runs on (MainWindow). Never saved:
    // the meter shows at every start, so no one is left without it.
    [ObservableProperty]
    public partial bool MeterShown { get; set; } = true;

    // The features switched on or off at the top of their settings tabs (build 138, the user's wish, 18 Dec 2026), by their
    // frames' keys; the player recap goes with the player history and the leader board with the battle royale, and the meter is
    // always on. One switched off shows
    // nowhere (not by its title-bar button, a scene, a workflow or the tour) and does no work in the background; its own on
    // and off (GroupFrameEnabled and the like), fold and place stay for when it's on again.
    public static readonly string[] Features =
        [GroupFrameKey, SkillMonitorKey, FightGraphsKey, HiddenCubesKey, PetFarmingKey, MapKey, PvpRecapKey, PlayerListKey, MvpKey, LudraTrialKey, NextMechanicKey, WorldBossesKey, BattleRoyaleKey, TwinLibraryKey,
            PlayerHistoryKey, RotationExplorerKey];

    // Those switched off; the map's switch is MapFeature instead: Auto (a new install's) is on while AutoClass is a Cleric or
    // a Chanter.
    [ObservableProperty]
    public partial IReadOnlyList<string> DisabledFeatures { get; set; } = [];

    [ObservableProperty]
    public partial AggroColumnMode MapFeature { get; set; } = AggroColumnMode.Show;

    // The direction arrows, with their distances, in the group frame, the pet farming, the Hidden Cubes and Players in sight:
    // Auto (a new install's) shows them while AutoClass is a Cleric or a Chanter. The map, the fading out of range and the
    // order by distance don't go by it.
    [ObservableProperty]
    public partial AggroColumnMode DirectionArrows { get; set; } = AggroColumnMode.Show;

    // The class the two Autos go by: your character's, else the last one the game named (saved as it does), so that they
    // hold from the start.
    public CharacterClass? LastPlayerClass => _settingsService.Current.LastPlayerClass;

    public CharacterClass? AutoClass => LocalPlayerClass ?? LastPlayerClass;

    private bool AutoShows => AutoClass is CharacterClass.Cleric or CharacterClass.Chanter;

    public bool IsFeatureEnabled(string frame) => frame switch
    {
        MeterKey => true,
        MapKey => MapFeature switch { AggroColumnMode.Show => true, AggroColumnMode.Hide => false, _ => AutoShows },
        PlayerRecapKey => IsFeatureEnabled(PlayerHistoryKey),
        LeaderBoardKey => IsFeatureEnabled(BattleRoyaleKey),
        _ => !DisabledFeatures.Contains(frame)
    };

    // A feature's switch: the map's sets MapFeature to Show or Hide, the player recap's is the player history's, the leader
    // board's the battle royale's.
    public void SetFeatureEnabled(string frame, bool enabled)
    {
        if (frame == MapKey)
            MapFeature = enabled ? AggroColumnMode.Show : AggroColumnMode.Hide;
        else if (frame != MeterKey)
            DisabledFeatures = WithFrame(DisabledFeatures, frame switch { PlayerRecapKey => PlayerHistoryKey, LeaderBoardKey => BattleRoyaleKey, _ => frame }, !enabled);
    }

    // Each feature's switch as it applies now, for the bindings (two-way: set, it's SetFeatureEnabled) and the frames'
    // controllers.
    public bool GroupFrameFeatureEnabled { get => IsFeatureEnabled(GroupFrameKey); set => SetFeatureEnabled(GroupFrameKey, value); }

    public bool SkillMonitorFeatureEnabled { get => IsFeatureEnabled(SkillMonitorKey); set => SetFeatureEnabled(SkillMonitorKey, value); }

    public bool FightGraphsFeatureEnabled { get => IsFeatureEnabled(FightGraphsKey); set => SetFeatureEnabled(FightGraphsKey, value); }

    public bool HiddenCubesFeatureEnabled { get => IsFeatureEnabled(HiddenCubesKey); set => SetFeatureEnabled(HiddenCubesKey, value); }

    public bool PetFarmingFeatureEnabled { get => IsFeatureEnabled(PetFarmingKey); set => SetFeatureEnabled(PetFarmingKey, value); }

    public bool MapFeatureEnabled { get => IsFeatureEnabled(MapKey); set => SetFeatureEnabled(MapKey, value); }

    public bool PvpRecapFeatureEnabled { get => IsFeatureEnabled(PvpRecapKey); set => SetFeatureEnabled(PvpRecapKey, value); }

    public bool PlayerListFeatureEnabled { get => IsFeatureEnabled(PlayerListKey); set => SetFeatureEnabled(PlayerListKey, value); }

    public bool MvpFeatureEnabled { get => IsFeatureEnabled(MvpKey); set => SetFeatureEnabled(MvpKey, value); }

    public bool LudraTrialFeatureEnabled { get => IsFeatureEnabled(LudraTrialKey); set => SetFeatureEnabled(LudraTrialKey, value); }

    public bool NextMechanicFeatureEnabled { get => IsFeatureEnabled(NextMechanicKey); set => SetFeatureEnabled(NextMechanicKey, value); }

    public bool WorldBossesFeatureEnabled { get => IsFeatureEnabled(WorldBossesKey); set => SetFeatureEnabled(WorldBossesKey, value); }

    public bool BattleRoyaleFeatureEnabled { get => IsFeatureEnabled(BattleRoyaleKey); set => SetFeatureEnabled(BattleRoyaleKey, value); }

    public bool TwinLibraryFeatureEnabled { get => IsFeatureEnabled(TwinLibraryKey); set => SetFeatureEnabled(TwinLibraryKey, value); }

    public bool PlayerHistoryFeatureEnabled { get => IsFeatureEnabled(PlayerHistoryKey); set => SetFeatureEnabled(PlayerHistoryKey, value); }

    public bool RotationExplorerFeatureEnabled { get => IsFeatureEnabled(RotationExplorerKey); set => SetFeatureEnabled(RotationExplorerKey, value); }

    public bool ShowDirectionArrows => DirectionArrows switch
    {
        AggroColumnMode.Show => true,
        AggroColumnMode.Hide => false,
        _ => AutoShows
    };

    partial void OnDisabledFeaturesChanged(IReadOnlyList<string> value) => FeaturesChanged();

    partial void OnMapFeatureChanged(AggroColumnMode value) => FeaturesChanged();

    partial void OnDirectionArrowsChanged(AggroColumnMode value) => FeaturesChanged();

    // A class the game names that isn't the last one is saved at once, like the character (RememberLocalPlayer).
    partial void OnLocalPlayerClassChanged(CharacterClass? value)
    {
        if (value is { } known && known != LastPlayerClass)
            _settingsService.Update(settings => settings.LastPlayerClass = known);
        RaiseFeatures();
    }

    private void FeaturesChanged()
    {
        RaiseFeatures();
        PersistSettings();
    }

    // The features last raised as switched off: none at first, as DisabledFeatures and MapFeature start out.
    private readonly HashSet<string> _featuresRaisedOff = [];

    // Each feature's switch that changed (its "<key>FeatureEnabled": only those, so that a frame closed by Alt+F4, its own
    // switch still on, doesn't come back at another feature's switch or a new class), the class and the arrows, and the
    // scenes' rows, greyed while theirs is off. The twin library, the player history and the rotation explorer close as
    // their feature is switched off (MainWindow) and stay closed when it's on again; the frames' controllers do the same
    // with theirs.
    private void RaiseFeatures()
    {
        foreach (var feature in Features)
        {
            if (IsFeatureEnabled(feature) ? _featuresRaisedOff.Remove(feature) : _featuresRaisedOff.Add(feature))
                OnPropertyChanged($"{feature}FeatureEnabled");
        }

        OnPropertyChanged(nameof(AutoClass));
        OnPropertyChanged(nameof(ShowDirectionArrows));
        foreach (var scene in Scenes)
            scene.Refresh();
        if (!TwinLibraryFeatureEnabled && _framePlacements.ContainsKey(TwinLibraryKey))
            TwinLibraryWanted?.Invoke(false);
        if (!PlayerHistoryFeatureEnabled && _framePlacements.ContainsKey(PlayerHistoryKey))
            PlayerHistoryWanted?.Invoke(false);
        if (!RotationExplorerFeatureEnabled && _framePlacements.ContainsKey(RotationExplorerKey))
            RotationExplorerWanted?.Invoke(false);
    }

    // Each frame's own opacity and size (Visuals), saved once their slider is let go (SaveOverlayOpacity).
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FightGraphsOpacity))]
    public partial int FightGraphsOpacityPercent { get; set; } = 100;

    public double FightGraphsOpacity => FightGraphsOpacityPercent / 100d;

    // The skill monitor goes by the saved scale (SkillMonitorWindow), so it follows once the slider is let go.
    [ObservableProperty]
    public partial int SkillMonitorScalePercent { get; set; } = 100;

    [ObservableProperty]
    public partial int SkillMonitorOpacityPercent { get; set; } = 100;

    [ObservableProperty]
    public partial int TwinLibraryScalePercent { get; set; } = 100;

    [ObservableProperty]
    public partial int TwinLibraryOpacityPercent { get; set; } = 100;

    [ObservableProperty]
    public partial int RotationExplorerScalePercent { get; set; } = 100;

    [ObservableProperty]
    public partial int RotationExplorerOpacityPercent { get; set; } = 100;

    // The rotation explorer's plane (its tab here): the skip badges as a share of the visits ("86.3%") instead of the
    // counts, and the marks where your buffs and the target's debuffs start and end on each path; all off at first.
    [ObservableProperty]
    public partial bool RotationExplorerLeftOutAsPercent { get; set; }

    [ObservableProperty]
    public partial bool RotationExplorerBuffStarts { get; set; }

    [ObservableProperty]
    public partial bool RotationExplorerBuffEnds { get; set; }

    [ObservableProperty]
    public partial bool RotationExplorerDebuffStarts { get; set; }

    [ObservableProperty]
    public partial bool RotationExplorerDebuffEnds { get; set; }

    partial void OnRotationExplorerLeftOutAsPercentChanged(bool value) => PersistSettings();

    partial void OnRotationExplorerBuffStartsChanged(bool value) => PersistSettings();

    partial void OnRotationExplorerBuffEndsChanged(bool value) => PersistSettings();

    partial void OnRotationExplorerDebuffStartsChanged(bool value) => PersistSettings();

    partial void OnRotationExplorerDebuffEndsChanged(bool value) => PersistSettings();

    // The settings window's tab; a frame's gear opens it at the frame's.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsGeneralTab), nameof(IsVisualsTab), nameof(IsAudioTab), nameof(IsMeterTab), nameof(IsGroupFrameTab),
        nameof(IsSkillMonitorTab), nameof(IsFightGraphsTab), nameof(IsTwinLibraryTab), nameof(IsSystemTab), nameof(IsShortcutsTab), nameof(IsHiddenCubesTab),
        nameof(IsPetFarmingTab), nameof(IsMapTab), nameof(IsPvpRecapTab), nameof(IsPlayerListTab), nameof(IsMvpTab), nameof(IsScenesTab), nameof(IsWorkflowsTab),
        nameof(IsRotationExplorerTab), nameof(IsPlayerHistoryTab), nameof(IsLudraTrialTab), nameof(IsNextMechanicTab),
        nameof(IsWorldBossesTab), nameof(IsBattleRoyaleTab))]
    public partial SettingsTab Tab { get; set; }

    public bool IsGeneralTab { get => Tab == SettingsTab.General; set => ShowTab(SettingsTab.General, value); }

    public bool IsVisualsTab { get => Tab == SettingsTab.Visuals; set => ShowTab(SettingsTab.Visuals, value); }

    public bool IsAudioTab { get => Tab == SettingsTab.Audio; set => ShowTab(SettingsTab.Audio, value); }

    public bool IsMeterTab { get => Tab == SettingsTab.Meter; set => ShowTab(SettingsTab.Meter, value); }

    public bool IsGroupFrameTab { get => Tab == SettingsTab.GroupFrame; set => ShowTab(SettingsTab.GroupFrame, value); }

    public bool IsSkillMonitorTab { get => Tab == SettingsTab.SkillMonitor; set => ShowTab(SettingsTab.SkillMonitor, value); }

    public bool IsFightGraphsTab { get => Tab == SettingsTab.FightGraphs; set => ShowTab(SettingsTab.FightGraphs, value); }

    public bool IsTwinLibraryTab { get => Tab == SettingsTab.TwinLibrary; set => ShowTab(SettingsTab.TwinLibrary, value); }

    public bool IsSystemTab { get => Tab == SettingsTab.System; set => ShowTab(SettingsTab.System, value); }

    public bool IsScenesTab { get => Tab == SettingsTab.Scenes; set => ShowTab(SettingsTab.Scenes, value); }

    public bool IsWorkflowsTab { get => Tab == SettingsTab.Workflows; set => ShowTab(SettingsTab.Workflows, value); }

    public bool IsShortcutsTab { get => Tab == SettingsTab.Shortcuts; set => ShowTab(SettingsTab.Shortcuts, value); }

    public bool IsHiddenCubesTab { get => Tab == SettingsTab.HiddenCubes; set => ShowTab(SettingsTab.HiddenCubes, value); }

    public bool IsPetFarmingTab { get => Tab == SettingsTab.PetFarming; set => ShowTab(SettingsTab.PetFarming, value); }

    public bool IsMapTab { get => Tab == SettingsTab.Map; set => ShowTab(SettingsTab.Map, value); }

    public bool IsPvpRecapTab { get => Tab == SettingsTab.PvpRecap; set => ShowTab(SettingsTab.PvpRecap, value); }

    public bool IsPlayerListTab { get => Tab == SettingsTab.PlayerList; set => ShowTab(SettingsTab.PlayerList, value); }

    public bool IsMvpTab { get => Tab == SettingsTab.Mvp; set => ShowTab(SettingsTab.Mvp, value); }

    public bool IsLudraTrialTab { get => Tab == SettingsTab.LudraTrial; set => ShowTab(SettingsTab.LudraTrial, value); }

    public bool IsNextMechanicTab { get => Tab == SettingsTab.NextMechanic; set => ShowTab(SettingsTab.NextMechanic, value); }

    public bool IsWorldBossesTab { get => Tab == SettingsTab.WorldBosses; set => ShowTab(SettingsTab.WorldBosses, value); }

    public bool IsBattleRoyaleTab { get => Tab == SettingsTab.BattleRoyale; set => ShowTab(SettingsTab.BattleRoyale, value); }

    public bool IsRotationExplorerTab { get => Tab == SettingsTab.RotationExplorer; set => ShowTab(SettingsTab.RotationExplorer, value); }

    public bool IsPlayerHistoryTab { get => Tab == SettingsTab.PlayerHistory; set => ShowTab(SettingsTab.PlayerHistory, value); }

    // The settings window's top left corner, saved apart from the rest.
    public System.Drawing.Point? SettingsWindowPosition
    {
        get => _settingsService.Current.SettingsWindowPosition;
        set => _settingsService.Update(s => s.SettingsWindowPosition = value);
    }

    private void ShowTab(SettingsTab tab, bool show)
    {
        if (show)
            Tab = tab;
    }

    partial void OnFightGraphsBestMetricChanged(Cloris.Aion2Flow.SceneRuntime.Stores.FightMetric value) => PersistSettings();

    partial void OnFightGraphsUhsChanged(GroupValueMode value) => PersistSettings();

    partial void OnFightGraphsTakenChanged(GroupValueMode value) => PersistSettings();

    partial void OnFightGraphsRecChanged(GroupValueMode value) => PersistSettings();

    [ObservableProperty]
    public partial int UiScalePercent { get; set; }

    // The font of all the overlay's texts (Visuals tab, build 166, the user's wish, 1 Jan 2027); null: its own, Segoe UI.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedFont))]
    public partial string? Font { get; set; }

    // The overlay's own font first, then the others installed in Windows by name; read as the settings first show them.
    public IReadOnlyList<string> Fonts => field ??= [AppFont.Standard, .. AppFont.Installed().Where(static name => name != AppFont.Standard)];

    // What the search for a font finds (build 167): the words typed are in the name one after the other, written with its spaces or without. Those whose name
    // starts with what's typed come first; all of them while nothing's typed.
    internal static string[] FindFonts(IEnumerable<string> fonts, string? typed)
    {
        typed = typed?.Trim() ?? string.Empty;
        var words = typed.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return [.. fonts.Where(name => Has(name) || Has(name.Replace(" ", string.Empty))).OrderByDescending(name => name.StartsWith(typed, StringComparison.OrdinalIgnoreCase))];

        bool Has(string name)
        {
            var at = 0;
            return words.All(word => (at = name.IndexOf(word, at, StringComparison.OrdinalIgnoreCase) + word.Length) >= word.Length);
        }
    }

    // A font no longer installed shows as the overlay's own, which the texts then have; its name stays in the settings.
    public string? SelectedFont
    {
        get => Font is { } font && Fonts.Contains(font) ? font : AppFont.Standard;
        set
        {
            if (value is not null)
                Font = value == AppFont.Standard ? null : value;
        }
    }

    // The size of all the overlay's texts beside the one they're made for, apart from the frames' scales (the user's wish, 1 Jan 2027).
    [ObservableProperty]
    public partial int FontSizePercent { get; set; }

    // The overlay follows the slider while it moves; SaveOverlayOpacity stores it once the slider is let go. 60% is the
    // original look (see-through panel, full-strength text): above it the panel fills in until it is solid at 100%,
    // below it the whole overlay fades, down to barely visible at 20%.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(OverlayContentOpacity))]
    [NotifyPropertyChangedFor(nameof(OverlayBackdropFill))]
    public partial int OverlayOpacityPercent { get; set; } = 60;

    public double OverlayContentOpacity => ContentOpacity(OverlayOpacityPercent);

    public double OverlayBackdropFill => BackdropFill(OverlayOpacityPercent);

    // The same for a player's details panel, applied each time it opens.
    [ObservableProperty]
    public partial int DetailOpacityPercent { get; set; } = 60;

    public double DetailContentOpacity => ContentOpacity(DetailOpacityPercent);

    public double DetailBackdropFill => BackdropFill(DetailOpacityPercent);

    // The group frame's own size, apart from the UI scale; the frame follows the slider while it moves.
    [ObservableProperty]
    public partial int GroupFrameScalePercent { get; set; } = 100;

    // Which auras the group frame shows next to each member.
    [ObservableProperty]
    public partial bool GroupFrameShowMyBuffs { get; set; } = true;

    [ObservableProperty]
    public partial bool GroupFrameShowDebuffs { get; set; } = true;

    // Whether the group frame goes on learning which debuffs a heal can take off; what it learned is kept here for it.
    [ObservableProperty]
    public partial bool GroupFrameLearnDebuffs { get; set; } = true;

    internal Dictionary<uint, bool> GroupFrameDebuffsLearned
    {
        get => _settingsService.Current.GroupFrameDebuffsLearned;
        set => _settingsService.Update(settings => settings.GroupFrameDebuffsLearned = value);
    }

    [ObservableProperty]
    public partial bool GroupFrameShowOtherBuffs { get; set; }

    // Buffs without a timer (no duration, or more than an hour); debuffs always show.
    [ObservableProperty]
    public partial bool GroupFrameShowPermanentBuffs { get; set; } = true;

    // Buffs from scrolls, food and other items; debuffs always show.
    [ObservableProperty]
    public partial bool GroupFrameShowItemBuffs { get; set; } = true;

    // The shield bar from the right instead of the left.
    [ObservableProperty]
    public partial bool GroupFrameShieldOnRight { get; set; }

    // Each shield on its own, blinking for its last 3 s.
    [ObservableProperty]
    public partial bool GroupFrameShieldAnimation { get; set; } = true;

    // The distance beside each member's arrow: green up to this, orange up to the next, red up to the range; past the
    // range the member is dimmed as out of range.
    [ObservableProperty]
    public partial int GroupFrameGreenMeters { get; set; } = 25;

    [ObservableProperty]
    public partial int GroupFrameOrangeMeters { get; set; } = 35;

    [ObservableProperty]
    public partial int GroupFrameRangeMeters { get; set; } = 40;

    // Each member's deaths in the current boss fight beside their name.
    [ObservableProperty]
    public partial bool GroupFrameShowDeaths { get; set; } = true;

    // Each member's class icon at the start of their HP bar.
    [ObservableProperty]
    public partial bool GroupFrameShowClassIcons { get; set; } = true;

    // The Hidden Cube finder (experimental), a frame of its own: a line per cube the server announced, with direction and
    // distance; with its sound on, a sound when a new one comes into range (the blip at first, null the chime), a large one's
    // its own (the triple blip at first). The volumes are saved once their sliders are let go, like the other sliders.
    [ObservableProperty]
    public partial bool HiddenCubesEnabled { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HiddenCubesLargeSound))]
    public partial bool HiddenCubesSound { get; set; }

    [ObservableProperty]
    public partial string? HiddenCubesSoundName { get; set; } = AlertSounds.BlipName;

    [ObservableProperty]
    public partial int HiddenCubesVolumePercent { get; set; } = 100;

    // Null until switched itself, and on or off with the cube's sound till then: with both off at first, turning only the
    // cube's sound on later sounds a large cube too.
    private bool? _hiddenCubesLargeSound;

    public bool HiddenCubesLargeSound
    {
        get => _hiddenCubesLargeSound ?? HiddenCubesSound;
        set
        {
            _hiddenCubesLargeSound = value;
            OnPropertyChanged();
            PersistSettings();
        }
    }

    [ObservableProperty]
    public partial string? HiddenCubesLargeSoundName { get; set; } = AlertSounds.BlipTripleName;

    [ObservableProperty]
    public partial int HiddenCubesLargeVolumePercent { get; set; } = 100;

    [ObservableProperty]
    public partial int HiddenCubesScalePercent { get; set; } = 100;

    [ObservableProperty]
    public partial int HiddenCubesOpacityPercent { get; set; } = 100;

    // The pet farming frame: a line per pet whose count rose in the set time (5 minutes at first), with the way to the
    // nearest creature that feeds it, the arrow and the distance on the sides chosen like the group frame's; and a sound (the
    // pling at first, null the chime) when one comes into sight while none was.
    [ObservableProperty]
    public partial bool PetFarmingEnabled { get; set; }

    [ObservableProperty]
    public partial int PetFarmingScalePercent { get; set; } = 100;

    [ObservableProperty]
    public partial int PetFarmingOpacityPercent { get; set; } = 100;

    [ObservableProperty]
    public partial GroupFrameSide PetFarmingArrowSide { get; set; }

    [ObservableProperty]
    public partial GroupFrameSide PetFarmingDistanceSide { get; set; }

    [ObservableProperty]
    public partial bool PetFarmingSoundEnabled { get; set; }

    [ObservableProperty]
    public partial string? PetFarmingSound { get; set; } = AlertSounds.PlingName;

    // Saved once its slider is let go, like the other sliders.
    [ObservableProperty]
    public partial int PetFarmingVolumePercent { get; set; } = 100;

    // How many pets the frame lists at most (1-16), those whose points came last; the map frame rings only theirs.
    [ObservableProperty]
    public partial int PetFarmingTrackedPets { get; set; } = 16;

    // How long a pet stays listed after its last point (1-60 minutes), the map frame's rings with it; the capture keeps it
    // (PetProgress, which starts at the same 5).
    [ObservableProperty]
    public partial int PetFarmingListedMinutes { get; set; } = 5;

    // The map frame over the game's minimap: the creatures of the pets the pet farming frame lists (their rings' width), the
    // Hidden Cubes and the squares of Ludra's Trial, each shown at first, the enemy players in sight and your party and force
    // (shown) and the allied ones (hidden) as their class icons, your legion's green rings (shown) and how wide those and the
    // blue ones are, how many players at most (50), those icons' size, the cubes' diamonds' and the arrows' (each size, the
    // rings' width and the players' number saved once its slider is let go), the players' ranks on their icons (hidden) and
    // where (below), and its opacity. Its window keeps its place, size and zoom itself (AppSettings).
    [ObservableProperty]
    public partial bool MapEnabled { get; set; }

    [ObservableProperty]
    public partial bool MapShowPets { get; set; } = true;

    [ObservableProperty]
    public partial int MapPetRingWidth { get; set; } = 2;

    [ObservableProperty]
    public partial bool MapShowCubes { get; set; } = true;

    [ObservableProperty]
    public partial bool MapShowSafeSquare { get; set; } = true;

    [ObservableProperty]
    public partial bool MapShowEnemies { get; set; } = true;

    [ObservableProperty]
    public partial bool MapShowAllies { get; set; }

    [ObservableProperty]
    public partial bool MapShowGroup { get; set; } = true;

    // Lowest HP on top, a row after Party and force (the user's wish, 16 Dec 2026): your party drawn over each other by
    // their HP on the map, the lowest on top (MapViewModel.Order); Auto (at first), On or Off, as the recovery time column.
    [ObservableProperty]
    public partial AggroColumnMode MapPartyByHp { get; set; }

    // Low HP ring, the row after it (the user's wish, 16 Dec 2026): a party member below this share of their HP has a red
    // ring on the map, 0-95 %, 50 at first, 0 none; saved once its slider is let go.
    [ObservableProperty]
    public partial int MapLowHpPercent { get; set; } = 50;

    // Lowest HP on top as it applies now: Auto while your character is a Cleric (LocalPlayerClass), a healer's view of the
    // party; the map reads it at each of its frames, the row's tick on any change (SettingsFlyoutView.RefreshSections).
    public bool MapOrdersPartyByHp => MapPartyByHp switch
    {
        AggroColumnMode.Show => true,
        AggroColumnMode.Hide => false,
        _ => LocalPlayerClass is CharacterClass.Cleric,
    };

    [ObservableProperty]
    public partial bool MapShowLegion { get; set; } = true;

    [ObservableProperty]
    public partial int MapRingWidth { get; set; } = 2;

    [ObservableProperty]
    public partial int MapMaxPlayers { get; set; } = 50;

    [ObservableProperty]
    public partial int MapPlayerIconSize { get; set; } = 22;

    [ObservableProperty]
    public partial int MapCubeIconSize { get; set; } = 12;

    [ObservableProperty]
    public partial int MapArrowSize { get; set; } = 12;

    [ObservableProperty]
    public partial bool MapShowRanks { get; set; }

    [ObservableProperty]
    public partial MapRankPlacement MapRankPlacement { get; set; }

    [ObservableProperty]
    public partial int MapOpacityPercent { get; set; } = 100;

    // Map frame rate: how often the map is drawn anew at most, 10-60 a second (MapViewModel); saved once its slider is let
    // go. 10 at first.
    [ObservableProperty]
    public partial int MapFramesPerSecond { get; set; } = 10;

    // Use momentum, a row in the map's tab and in General before Smooth position updates (which needs it): your own position
    // moves on between the game's updates (PlayerPositions.Momentum, which OwnHeading reads too). Off at first.
    [ObservableProperty]
    public partial bool UseMomentum { get; set; }

    // Smooth position updates, a row in the map's tab and in General: your position glides to each update instead of
    // jumping, in every frame that shows it (OwnHeading.Locate), with Use momentum on. On at first.
    [ObservableProperty]
    public partial bool SmoothPositionUpdates { get; set; } = true;

    // Smooth player movement, a row in the map's tab and in General after Smooth position updates, whatever Use momentum is:
    // the other players in sight move on by the speeds the game sends (PlayerPositions.SmoothPlayerMovement). On at first.
    [ObservableProperty]
    public partial bool SmoothPlayerMovement { get; set; } = true;

    // The PvP death recap: who took your HP before your last death, which damage it counts (since your HP was last full,
    // 0, or that of the last 10-60 s), how many players (1-5) and skills each (1-10) it lists, how long it stays after you
    // respawn (10-60 s), its size and opacity. Its window keeps its place itself.
    [ObservableProperty]
    public partial bool PvpRecapEnabled { get; set; }

    [ObservableProperty]
    public partial int PvpRecapScalePercent { get; set; } = 100;

    [ObservableProperty]
    public partial int PvpRecapOpacityPercent { get; set; } = 100;

    [ObservableProperty]
    public partial int PvpRecapWindowSeconds { get; set; }

    [ObservableProperty]
    public partial int PvpRecapPlayers { get; set; } = 3;

    [ObservableProperty]
    public partial int PvpRecapSkills { get; set; } = 5;

    [ObservableProperty]
    public partial int PvpRecapAfterRespawnSeconds { get; set; } = 30;

    // Players in sight: how many enemies (1-30) and allies (0-30) it lists, whether it leaves out your party and force (at
    // first), its direction arrows (off), the column it goes by (rank) and whether that's turned round, its size and
    // opacity. Its window keeps its place itself; its damage counted is the recap's (PvpRecapWindowSeconds).
    [ObservableProperty]
    public partial bool PlayerListEnabled { get; set; }

    [ObservableProperty]
    public partial int PlayerListScalePercent { get; set; } = 100;

    [ObservableProperty]
    public partial int PlayerListOpacityPercent { get; set; } = 100;

    [ObservableProperty]
    public partial int PlayerListMaxEnemies { get; set; } = 10;

    [ObservableProperty]
    public partial int PlayerListMaxAllies { get; set; } = 5;

    [ObservableProperty]
    public partial bool PlayerListHideGroup { get; set; } = true;

    [ObservableProperty]
    public partial bool PlayerListShowArrows { get; set; }

    [ObservableProperty]
    public partial PlayerListSort PlayerListSort { get; set; } = PlayerListSort.Rank;

    [ObservableProperty]
    public partial bool PlayerListSortReversed { get; set; }

    // Its high-rank alert (on, from 3★ Officer up: grade 7) and its stealth note (on), each with its sound (the sonar and the
    // knock at first, null the chime) and volume, saved once its slider is let go.
    [ObservableProperty]
    public partial bool PlayerListAlert { get; set; } = true;

    [ObservableProperty]
    public partial int PlayerListAlertRank { get; set; } = 7;

    [ObservableProperty]
    public partial string? PlayerListAlertSoundName { get; set; } = AlertSounds.SonarName;

    [ObservableProperty]
    public partial int PlayerListAlertVolumePercent { get; set; } = 100;

    [ObservableProperty]
    public partial bool PlayerListStealthNote { get; set; } = true;

    [ObservableProperty]
    public partial string? PlayerListStealthSoundName { get; set; } = AlertSounds.KnockName;

    [ObservableProperty]
    public partial int PlayerListStealthVolumePercent { get; set; } = 100;

    // The MVP frame: on or off, its size and opacity, and the players' pictures from the official website (on at first). Its
    // window keeps its place itself.
    [ObservableProperty]
    public partial bool MvpEnabled { get; set; }

    [ObservableProperty]
    public partial int MvpScalePercent { get; set; } = 100;

    [ObservableProperty]
    public partial int MvpOpacityPercent { get; set; } = 100;

    [ObservableProperty]
    public partial bool MvpPictures { get; set; } = true;

    // The player recap frame (build 128), on or off, its size and opacity, and the player history window's (the user's wish,
    // 16 Dec 2026), saved once their sliders are let go. Both windows keep their places themselves.
    [ObservableProperty]
    public partial bool PlayerRecapEnabled { get; set; }

    [ObservableProperty]
    public partial int PlayerRecapScalePercent { get; set; } = 100;

    [ObservableProperty]
    public partial int PlayerRecapOpacityPercent { get; set; } = 100;

    // Whom the recap lists besides your party (the user's wish, 17 Dec 2026): your force's other players and the join
    // requests, each shown at first; the frame follows at its next animation frame (PlayerRecapViewModel).
    [ObservableProperty]
    public partial bool PlayerRecapShowsForceMembers { get; set; } = true;

    [ObservableProperty]
    public partial bool PlayerRecapShowsJoinRequests { get; set; } = true;

    // The centre line (build 146, CenterLineWindow): shown or hidden by its button in the meter's title line, kept as left.
    [ObservableProperty]
    public partial bool CenterLineShown { get; set; }

    // The frame for Ludra's Trial (build 153, LudraTrialWindow): on or off, the size of its floor in px (its slider and the
    // frame's corner grip) and its opacity, both saved once let go. Its window keeps its place itself.
    [ObservableProperty]
    public partial bool LudraTrialEnabled { get; set; }

    [ObservableProperty]
    public partial int LudraTrialSize { get; set; } = 300;

    [ObservableProperty]
    public partial int LudraTrialOpacityPercent { get; set; } = 100;

    // The frame "Next mechanic" (build 154, NextMechanicWindow): on or off, whether it tells what comes next too or only what
    // the server tells (build 155), whether it shows of an attack only what to do about it (build 157; both count at its next
    // step), its size and its opacity. Its window keeps its place itself.
    [ObservableProperty]
    public partial bool NextMechanicEnabled { get; set; }

    [ObservableProperty]
    public partial bool NextMechanicForecast { get; set; } = true;

    [ObservableProperty]
    public partial bool NextMechanicToDoOnly { get; set; }

    [ObservableProperty]
    public partial int NextMechanicScalePercent { get; set; } = 100;

    [ObservableProperty]
    public partial int NextMechanicOpacityPercent { get; set; } = 100;

    // The frame "World bosses" (build 159, WorldBossesWindow): on or off, its size and opacity, how many minutes before a boss
    // comes its notice begins, and the notice's sound: on or off, which (null: the chime) and how loud; the same of its second
    // reminder; whether it shows the next three to come, ticked or not (build 162); and its map: with the game's own, always or
    // never, and how large in px (build 161). Its window keeps its place itself, WorldBossesViewModel the bosses' ticks.
    [ObservableProperty]
    public partial bool WorldBossesEnabled { get; set; }

    [ObservableProperty]
    public partial int WorldBossesScalePercent { get; set; } = 100;

    [ObservableProperty]
    public partial int WorldBossesOpacityPercent { get; set; } = 100;

    [ObservableProperty]
    public partial int WorldBossesMinutes { get; set; } = 5;

    [ObservableProperty]
    public partial bool WorldBossesSoundEnabled { get; set; } = true;

    [ObservableProperty]
    public partial string? WorldBossesSound { get; set; } = AlertSounds.SonarDirtyName;

    [ObservableProperty]
    public partial int WorldBossesVolumePercent { get; set; } = 100;

    [ObservableProperty]
    public partial bool WorldBossesSecondEnabled { get; set; } = true;

    [ObservableProperty]
    public partial int WorldBossesSecondMinutes { get; set; } = 1;

    [ObservableProperty]
    public partial string? WorldBossesSecondSound { get; set; } = AlertSounds.SonarName;

    [ObservableProperty]
    public partial int WorldBossesSecondVolumePercent { get; set; } = 100;

    [ObservableProperty]
    public partial bool WorldBossesNextThree { get; set; } = true;

    [ObservableProperty]
    public partial AggroColumnMode WorldBossesMap { get; set; }

    [ObservableProperty]
    public partial int WorldBossesMapSize { get; set; } = 320;

    // The frames "Battle royale" and "Leader board" (build 160, BattleRoyaleWindow): each on or off, its size and opacity, and how
    // many players the leader board lists. Their windows keep their places themselves.
    [ObservableProperty]
    public partial bool BattleRoyaleEnabled { get; set; }

    [ObservableProperty]
    public partial int BattleRoyaleScalePercent { get; set; } = 100;

    [ObservableProperty]
    public partial int BattleRoyaleOpacityPercent { get; set; } = 100;

    [ObservableProperty]
    public partial bool LeaderBoardEnabled { get; set; }

    [ObservableProperty]
    public partial int LeaderBoardScalePercent { get; set; } = 100;

    [ObservableProperty]
    public partial int LeaderBoardOpacityPercent { get; set; } = 100;

    [ObservableProperty]
    public partial int LeaderBoardRows { get; set; } = 10;

    [ObservableProperty]
    public partial int PlayerHistoryScalePercent { get; set; } = 100;

    [ObservableProperty]
    public partial int PlayerHistoryOpacityPercent { get; set; } = 100;

    // Where each member's auras, arrow and distance go: right of the HP bar, mirrored to its left, or off.
    [ObservableProperty]
    public partial GroupFrameSide GroupFrameAuraSide { get; set; }

    [ObservableProperty]
    public partial GroupFrameSide GroupFrameArrowSide { get; set; }

    [ObservableProperty]
    public partial GroupFrameSide GroupFrameDistanceSide { get; set; }

    // How see-through the group frame's HP bars, auras, arrows and distances are: 100% is their own look. The frame
    // follows a slider while it moves; SaveOverlayOpacity stores it once the slider is let go.
    [ObservableProperty]
    public partial int GroupFrameHpOpacityPercent { get; set; } = 100;

    [ObservableProperty]
    public partial int GroupFrameAuraOpacityPercent { get; set; } = 100;

    [ObservableProperty]
    public partial int GroupFrameArrowOpacityPercent { get; set; } = 100;

    [ObservableProperty]
    public partial int GroupFrameDistanceOpacityPercent { get; set; } = 100;

    // The boss alert: a sound when the boss turns to you (the group frame's red banner), the chime (null) or one of the
    // user's own sounds, newest first. The volume is saved once its slider is let go.
    [ObservableProperty]
    public partial bool GroupFrameAlertEnabled { get; set; }

    [ObservableProperty]
    public partial int GroupFrameAlertVolumePercent { get; set; } = 100;

    // No new alert this many seconds after the last (0-10); saved like the volume, once its slider is let go.
    [ObservableProperty]
    public partial int GroupFrameAlertQuietSeconds { get; set; } = 5;

    [ObservableProperty]
    public partial string? GroupFrameAlertSound { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<string> GroupFrameAlertSounds { get; set; } = [];

    public AlertSounds AlertSounds { get; }

    // The player's character as last named by the game (see AppSettings.LocalPlayerServerId).
    public (int ServerId, string Nickname)? RememberedLocalPlayer =>
        _settingsService.Current is { LocalPlayerServerId: > 0 and var serverId, LocalPlayerNickname: { Length: > 0 } nickname } ? (serverId, nickname) : null;

    public void RememberLocalPlayer(int serverId, string nickname)
    {
        _playerNameDisplay.HomeServerId = serverId;
        if (RememberedLocalPlayer != (serverId, nickname))
            _settingsService.Update(s => (s.LocalPlayerServerId, s.LocalPlayerNickname) = (serverId, nickname));
    }

    // Updates from the overlay's release page (only an install from a release package has them): on, a check and
    // download at every start and the install when the overlay closes; off, only "Update now".
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UpdateAutomaticallyDisplay))]
    public partial bool UpdateAutomatically { get; set; }

    public string UpdateAutomaticallyDisplay => Localization[UpdateAutomatically ? "Settings_SkillMonitor_On" : "Settings_SkillMonitor_Off"];

    // Digital twins: on, party members are looked up on the official character website as they show up in the meter (off,
    // only one at a time from the details' Digital twin tab).
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LookUpDigitalTwinsDisplay))]
    public partial bool LookUpDigitalTwins { get; set; }

    public string LookUpDigitalTwinsDisplay => Localization[LookUpDigitalTwins ? "Settings_SkillMonitor_On" : "Settings_SkillMonitor_Off"];

    partial void OnLookUpDigitalTwinsChanged(bool value) => PersistSettings();

    // The twin library's "Update myself on overlay start", also a row of its tab here (see MainViewModel.LookUpMyselfOnce).
    [ObservableProperty]
    public partial bool UpdateMyselfOnStart { get; set; }

    partial void OnUpdateMyselfOnStartChanged(bool value) => PersistSettings();

    // "Use last battle's skill levels": a row of the Digital twin library tab here, and a check box at the top of the
    // library's twin and comparison tabs and of the details' Digital twin tab (kept in step by the main view model).
    [ObservableProperty]
    public partial bool UseSeenSkillLevels { get; set; } = true;

    partial void OnUseSeenSkillLevelsChanged(bool value) => PersistSettings();

    // The pause before each call to the official character website, in seconds (see DigitalTwinService.RequestGap); saved
    // once its slider is let go, like the other sliders.
    [ObservableProperty]
    public partial double TwinLookupPauseSeconds { get; set; } = 0.7;

    public void PlayAlertSound() => AlertSounds.Play(GroupFrameAlertSound, GroupFrameAlertVolumePercent);

    public void PlayPetFarmingSound() => AlertSounds.Play(PetFarmingSound, PetFarmingVolumePercent);

    public void PlayHiddenCubesSound() => AlertSounds.Play(HiddenCubesSoundName, HiddenCubesVolumePercent);

    public void PlayHiddenCubesLargeSound() => AlertSounds.Play(HiddenCubesLargeSoundName, HiddenCubesLargeVolumePercent);

    public void PlayPlayerListAlertSound() => AlertSounds.Play(PlayerListAlertSoundName, PlayerListAlertVolumePercent);

    public void PlayPlayerListStealthSound() => AlertSounds.Play(PlayerListStealthSoundName, PlayerListStealthVolumePercent);

    public void PlayWorldBossesSound() => AlertSounds.Play(WorldBossesSound, WorldBossesVolumePercent);

    public void PlayWorldBossesSecondSound() => AlertSounds.Play(WorldBossesSecondSound, WorldBossesSecondVolumePercent);

    // A sound from the alert editor: saved, first in the list, and the one the alert it was added for (use; the boss
    // alert's when none is named) plays from now on. The sixth takes the oldest's place: an alert left with that one plays
    // the chime again.
    public string AddAlertSound(AudioClip clip, string name, Action<string>? use = null)
    {
        var sounds = GroupFrameAlertSounds.ToList();
        var added = AlertSounds.Add(clip, name, sounds);
        GroupFrameAlertSounds = sounds;
        if (!AlertSounds.IsBuiltIn(GroupFrameAlertSound) && !sounds.Contains(GroupFrameAlertSound!))
            GroupFrameAlertSound = null;
        if (!AlertSounds.IsBuiltIn(PetFarmingSound) && !sounds.Contains(PetFarmingSound!))
            PetFarmingSound = null;
        if (!AlertSounds.IsBuiltIn(HiddenCubesSoundName) && !sounds.Contains(HiddenCubesSoundName!))
            HiddenCubesSoundName = null;
        if (!AlertSounds.IsBuiltIn(HiddenCubesLargeSoundName) && !sounds.Contains(HiddenCubesLargeSoundName!))
            HiddenCubesLargeSoundName = null;
        if (!AlertSounds.IsBuiltIn(PlayerListAlertSoundName) && !sounds.Contains(PlayerListAlertSoundName!))
            PlayerListAlertSoundName = null;
        if (!AlertSounds.IsBuiltIn(PlayerListStealthSoundName) && !sounds.Contains(PlayerListStealthSoundName!))
            PlayerListStealthSoundName = null;
        if (!AlertSounds.IsBuiltIn(WorldBossesSound) && !sounds.Contains(WorldBossesSound!))
            WorldBossesSound = null;
        if (!AlertSounds.IsBuiltIn(WorldBossesSecondSound) && !sounds.Contains(WorldBossesSecondSound!))
            WorldBossesSecondSound = null;
        (use ?? (sound => GroupFrameAlertSound = sound))(added);
        return added;
    }

    private static double ContentOpacity(int percent) => Math.Clamp((percent - 10) / 50d, 0.2, 1);

    // How far the panel's see-through backdrop is filled in towards solid.
    private static double BackdropFill(int percent) => Math.Clamp((percent - 60) / 40d, 0, 1);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LanguageDisplay))]
    public partial LanguageOption? SelectedLanguage { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResetHotkeyDisplay))]
    [NotifyPropertyChangedFor(nameof(HasResetHotkey))]
    public partial HotkeyDefinition? BattleResetHotkey { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResetHotkeyDisplay))]
    [NotifyPropertyChangedFor(nameof(OverlayInteractionHotkeyDisplay))]
    [NotifyPropertyChangedFor(nameof(MinimizeAllHotkeyDisplay))]
    [NotifyPropertyChangedFor(nameof(IsCapturingResetHotkey))]
    [NotifyPropertyChangedFor(nameof(IsCapturingOverlayInteractionHotkey))]
    public partial GlobalHotkeyAction? CapturingHotkeyAction { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(OverlayInteractionHotkeyDisplay))]
    [NotifyPropertyChangedFor(nameof(HasOverlayInteractionHotkey))]
    public partial HotkeyDefinition? OverlayInteractionHotkey { get; private set; }

    // Minimizes every frame and hides the meter, or brings them all back (see ToggleMinimizeAll).
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MinimizeAllHotkeyDisplay))]
    [NotifyPropertyChangedFor(nameof(HasMinimizeAllHotkey))]
    public partial HotkeyDefinition? MinimizeAllHotkey { get; private set; }

    public string MinimizeAllHotkeyDisplay => CapturingHotkeyAction == GlobalHotkeyAction.MinimizeAllFrames
        ? Localization["Settings_Hotkey_PressKeys"]
        : MinimizeAllHotkey?.Display ?? Localization["Settings_Hotkey_None"];

    public bool HasMinimizeAllHotkey => MinimizeAllHotkey is not null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HotkeyRegistrationErrorText))]
    public partial bool HasHotkeyRegistrationError { get; private set; }

    public string ResetHotkeyDisplay
    {
        get
        {
            if (IsCapturingResetHotkey)
            {
                return Localization["Settings_Hotkey_PressKeys"];
            }
            return BattleResetHotkey?.Display ?? Localization["Settings_Hotkey_None"];
        }
    }

    public bool HasResetHotkey => BattleResetHotkey is not null;

    public bool IsCapturingResetHotkey => CapturingHotkeyAction == GlobalHotkeyAction.BattleReset;

    public string OverlayInteractionHotkeyDisplay
    {
        get
        {
            if (IsCapturingOverlayInteractionHotkey)
            {
                return Localization["Settings_Hotkey_PressKeys"];
            }
            return OverlayInteractionHotkey?.Display ?? Localization["Settings_Hotkey_None"];
        }
    }

    public bool HasOverlayInteractionHotkey => OverlayInteractionHotkey is not null;

    public bool IsCapturingOverlayInteractionHotkey => CapturingHotkeyAction == GlobalHotkeyAction.CycleOverlayInteraction;

    public string HotkeyRegistrationErrorText => Localization["Settings_Hotkey_RegistrationUnavailable"];

    public bool IsAlwaysOnTop => TopmostMode switch
    {
        TopmostMode.Always => true,
        TopmostMode.Never => false,
        _ => IsTopMost
    };

    public string TopmostModeDisplay => Localization[$"Settings_Topmost_{TopmostMode}"];

    internal void RefreshTargetProcessForegroundState() => IsTopMost = _processForegroundWatcher.IsTargetProcessForeground();

    // The count, or the grip's word while the grip sets the rows.
    public string MaxVisibleCombatantRowsDisplay => IsMeterHeightSet ? Localization["Settings_VisibleRows_Grip"] : MaxVisibleCombatantRows.ToString();

    public string CombatantSortMetricDisplay => Localization[$"Settings_CombatantSortMetric_{CombatantSortMetric}"];

    public string CombatantSortOrderDisplay => Localization[CombatantSortAscending ? "Settings_CombatantSortOrder_Ascending" : "Settings_CombatantSortOrder_Descending"];

    public string CombatantStatisticsScopeDisplay => Localization[$"Settings_CombatantStatisticsScope_{CombatantStatisticsScope}"];

    public string SceneKindDisplay => Localization[$"Settings_SceneKind_{SceneKind}"];

    public string UseCompactMainMetricsDisplay => Localization[UseCompactMainMetrics ? "Settings_MainMetricsCompact_On" : "Settings_MainMetricsCompact_Off"];

    public string ShowDamagePerSecondColumnDisplay => ResolveMainMetricVisibilityDisplay(ShowDamagePerSecondColumn);

    public string ShowDamageColumnDisplay => ResolveMainMetricVisibilityDisplay(ShowDamageColumn);

    public string ShowHealingPerSecondColumnDisplay => ResolveMainMetricVisibilityDisplay(ShowHealingPerSecondColumn);

    public string ShowHealingColumnDisplay => ResolveMainMetricVisibilityDisplay(ShowHealingColumn);

    public string IncludeOverhealingDisplay => ResolveMainMetricVisibilityDisplay(IncludeOverhealing);

    public string ShowDamageTakenColumnDisplay => ResolveMainMetricVisibilityDisplay(ShowDamageTakenColumn);

    public string ShowUnhealedHealthColumnDisplay => ResolveMainMetricVisibilityDisplay(ShowUnhealedHealthColumn);

    public string ShowAggroColumnDisplay => AggroColumn == AggroColumnMode.Auto ? Localization["Settings_MainMetricVisibility_Auto"] : ResolveMainMetricVisibilityDisplay(ShowAggroColumn);

    public string ShowRecoveryTimeColumnDisplay => RecoveryTimeColumn == AggroColumnMode.Auto ? Localization["Settings_MainMetricVisibility_Auto"] : ResolveMainMetricVisibilityDisplay(ShowRecoveryTimeColumn);

    public string ShowStaggerColumnDisplay => ResolveMainMetricVisibilityDisplay(ShowStaggerColumn);

    public string ShowKillsColumnDisplay => ResolveMainMetricVisibilityDisplay(ShowKillsColumn);

    public string ShowLastHitsColumnDisplay => ResolveMainMetricVisibilityDisplay(ShowLastHitsColumn);

    public string ShowCreditedColumnDisplay => ResolveMainMetricVisibilityDisplay(ShowCreditedColumn);

    public string ShowDeathsColumnDisplay => ResolveMainMetricVisibilityDisplay(ShowDeathsColumn);

    public string ShowTimeAliveColumnDisplay => ResolveMainMetricVisibilityDisplay(ShowTimeAliveColumn);

    public string ShowDamagePerSecondAliveColumnDisplay => ResolveMainMetricVisibilityDisplay(ShowDamagePerSecondAliveColumn);

    public string ShowCombatPowerColumnDisplay => ResolveMainMetricVisibilityDisplay(ShowCombatPowerColumn);

    public string ShowGearScoreColumnDisplay => ResolveMainMetricVisibilityDisplay(ShowGearScoreColumn);

    public string ShowBossShareColumnDisplay => ResolveMainMetricVisibilityDisplay(ShowBossShareColumn);

    public string ShowTotalDamagePerSecondDisplay => ResolveMainMetricVisibilityDisplay(ShowTotalDamagePerSecond);

    public string ShowColumnHeadersDisplay => ResolveMainMetricVisibilityDisplay(ShowColumnHeaders);

    public string MainMetricVisibilityDisplay => $"{Convert.ToInt32(ShowDamagePerSecondColumn) + Convert.ToInt32(ShowDamageColumn) + Convert.ToInt32(ShowHealingPerSecondColumn) + Convert.ToInt32(ShowHealingColumn) + Convert.ToInt32(ShowDamageTakenColumn) + Convert.ToInt32(ShowUnhealedHealthColumn) + Convert.ToInt32(ShowRecoveryTimeColumn) + Convert.ToInt32(ShowAggroColumn) + Convert.ToInt32(ShowStaggerColumn) + Convert.ToInt32(ShowKillsColumn) + Convert.ToInt32(ShowLastHitsColumn) + Convert.ToInt32(ShowCreditedColumn) + Convert.ToInt32(ShowDeathsColumn) + Convert.ToInt32(ShowTimeAliveColumn) + Convert.ToInt32(ShowDamagePerSecondAliveColumn) + Convert.ToInt32(ShowCombatPowerColumn) + Convert.ToInt32(ShowGearScoreColumn) + Convert.ToInt32(ShowBossShareColumn) + Convert.ToInt32(ShowTotalDamagePerSecond)}/19";

    public string BossTimeLimitDisplay => FormatBossTimeLimit(BossTimeLimitMinutes);

    public string FormatBossTimeLimit(int minutes) => minutes > 0 ? $"{minutes}:00" : Localization["Settings_BossTimeLimit_Off"];

    public static IReadOnlyList<int> DummyPullOptions { get; } = [0, 30, 60, 120, 180, 300];

    public Cloris.Aion2Flow.SceneRuntime.Stores.TrainingDummyRules TrainingDummyRules => new(DummyPullSeconds * 1_000L, DummyCutoffSeconds * 1_000L);

    public string FormatDummyPull(int seconds) => seconds > 0 ? $"{seconds / 60}:{seconds % 60:00}" : Localization["Settings_DummyPull_Off"];

    // The PvP death recap's damage counted: since your HP was last full (0), or that of the last seconds before your death.
    public static IReadOnlyList<int> PvpRecapWindowOptions { get; } = [0, 10, 20, 30, 60];

    public string FormatPvpRecapWindow(int seconds) => seconds > 0
        ? string.Format(System.Globalization.CultureInfo.CurrentCulture, Localization["Settings_PvpRecap_WindowLast"], seconds)
        : Localization["Settings_PvpRecap_WindowSinceFull"];

    // Players in sight's high-rank alert, from which Abyss rank grade up (1 the highest; the names not confirmed): General,
    // 5★, 3★ (at first) or 1★ Officer, or every enemy.
    public static IReadOnlyList<int> PlayerListAlertRankOptions { get; } = [4, 5, 7, 9, 19];

    public string FormatPlayerListAlertRank(int rank) => Localization[$"Settings_PlayerList_AlertRank_{rank}"];

    public static string FormatMeters(int meters) => $"{meters} m";

    public string EncounterTimeDisplayFormatDisplay => Localization[$"Settings_TimeDisplayFormat_{EncounterTimeDisplayFormat}"];

    public string ShowFocusStatusBarDisplay => Localization[ShowFocusStatusBar ? "Settings_FocusStatusBar_On" : "Settings_FocusStatusBar_Off"];

    public string ShowPlayerNamesDisplay => Localization[ShowPlayerNames ? "Settings_ShowPlayerNames_On" : "Settings_ShowPlayerNames_Off"];

    public string PlayerSelfMarkerDisplayModeDisplay => Localization[$"Settings_PlayerSelfMarker_{PlayerSelfMarkerDisplayMode}"];

    public string ShowPlayerLegionNameDisplay => Localization[ShowPlayerLegionName ? "Settings_PlayerLegionName_On" : "Settings_PlayerLegionName_Off"];

    public string TintPlayerNamesByFactionDisplay => Localization[TintPlayerNamesByFaction ? "Settings_PlayerFactionTint_On" : "Settings_PlayerFactionTint_Off"];

    public string SkillMonitorEnabledDisplay => Localization[SkillMonitorEnabled ? "Settings_SkillMonitor_On" : "Settings_SkillMonitor_Off"];

    public string GroupFrameEnabledDisplay => Localization[GroupFrameEnabled ? "Settings_SkillMonitor_On" : "Settings_SkillMonitor_Off"];

    public string FightGraphsEnabledDisplay => Localization[FightGraphsEnabled ? "Settings_SkillMonitor_On" : "Settings_SkillMonitor_Off"];

    public string PlayerNameSettingsDisplay => ShowPlayerNamesDisplay;

    public string LanguageDisplay => SelectedLanguage?.DisplayName ?? string.Empty;

    public bool IsUpdateSectionVisible => _updateService.IsManagedByVelopack;

    public string? CurrentVersion => _updateService.CurrentVersion ?? BuildVersion;

    // The exe's own version when Velopack didn't install it (a local build's -p:Version), without the commit after the '+'.
    private static readonly string? BuildVersion = typeof(SettingsFlyoutViewModel).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0];

    public AppUpdateState UpdateState => _updateService.State;

    public int DownloadProgress => _updateService.DownloadProgress;

    public string? AvailableVersion => _updateService.AvailableVersion;

    public string? UpdateStatusMessage => _updateService.StatusMessage;

    public bool IsCheckingUpdate => UpdateState == AppUpdateState.Checking;

    public bool IsDownloadingUpdate => UpdateState == AppUpdateState.Downloading;

    public bool CanCheckForUpdates => UpdateState is AppUpdateState.Idle or AppUpdateState.UpToDate or AppUpdateState.Failed;

    public bool CanRestartToUpdate => UpdateState == AppUpdateState.ReadyToRestart;

    public string UpdateStatusText => UpdateState switch
    {
        AppUpdateState.Checking => Localization["Settings_Update_Checking"],
        AppUpdateState.Downloading => string.Format(Localization["Settings_Update_DownloadingFormat"], DownloadProgress),
        AppUpdateState.UpToDate => Localization["Settings_Update_UpToDate"],
        AppUpdateState.ReadyToRestart => string.Format(Localization["Settings_Update_ReadyFormat"], AvailableVersion ?? string.Empty),
        AppUpdateState.Failed => Localization["Settings_Update_Failed"],
        _ => string.Empty
    };

    public string CurrentVersionText
    {
        get
        {
            var version = CurrentVersion;
            return string.IsNullOrWhiteSpace(version)
                ? string.Empty
                : string.Format(Localization["Settings_Update_CurrentVersionFormat"], version);
        }
    }

    // The patch notes (System tab): every version CHANGELOG.md has, newest first, the installed one marked and shown at first
    // (a local build of a version without notes marks none and shows the newest). Read when the settings first ask.
    public IReadOnlyList<PatchNotesOption> PatchNotesVersions => _patchNotesVersions ??= PatchNotesOption.For(PatchNotes.Sections, CurrentVersion);

    private PatchNotesOption[]? _patchNotesVersions;

    public PatchNotesOption? SelectedPatchNotes
    {
        get => _selectedPatchNotes ??= PatchNotesVersions.FirstOrDefault(static option => option.IsInstalled) ?? PatchNotesVersions.FirstOrDefault();
        set => SetProperty(ref _selectedPatchNotes, value);
    }

    private PatchNotesOption? _selectedPatchNotes;

    // The notes are in English only: the other languages say so under the heading.
    public bool IsPatchNotesHintVisible => Localization.CurrentLanguage != LanguageService.English;

    // A downloaded update restarts into it; otherwise a check, then the download and the restart.
    public bool CanUpdateNow => CanCheckForUpdates || CanRestartToUpdate;

    [RelayCommand(CanExecute = nameof(CanUpdateNow))]
    private Task UpdateNowAsync() => _updateService.UpdateNowAsync();

    partial void OnTopmostModeChanged(TopmostMode value) => PersistSettings();

    partial void OnMaxVisibleCombatantRowsChanged(int value) => PersistSettings();

    partial void OnMeterGrowsUpChanged(bool value) => PersistSettings();

    partial void OnCombatantSortMetricChanged(CombatantSortMetric value) => PersistSettings();

    partial void OnCombatantSortAscendingChanged(bool value) => PersistSettings();

    partial void OnCombatantStatisticsScopeChanged(CombatantStatisticsScope value) => PersistSettings();

    partial void OnSceneKindChanged(SceneKind value) => PersistSettings();

    partial void OnUseCompactMainMetricsChanged(bool value) => PersistSettings();

    partial void OnShowDamagePerSecondColumnChanged(bool value) => PersistSettings();

    partial void OnShowDamageColumnChanged(bool value) => PersistSettings();

    partial void OnShowHealingPerSecondColumnChanged(bool value) => PersistSettings();

    partial void OnShowHealingColumnChanged(bool value) => PersistSettings();

    partial void OnIncludeOverhealingChanged(bool value) => PersistSettings();

    partial void OnBarColorsByClassChanged(bool value) => PersistSettings();

    partial void OnShowDamageTakenColumnChanged(bool value) => PersistSettings();

    partial void OnShowUnhealedHealthColumnChanged(bool value) => PersistSettings();

    partial void OnAggroColumnChanged(AggroColumnMode value) => PersistSettings();

    partial void OnRecoveryTimeColumnChanged(AggroColumnMode value) => PersistSettings();

    partial void OnShowStaggerColumnChanged(bool value) => PersistSettings();

    partial void OnShowKillsColumnChanged(bool value) => PersistSettings();

    partial void OnShowLastHitsColumnChanged(bool value) => PersistSettings();

    partial void OnShowCreditedColumnChanged(bool value) => PersistSettings();

    partial void OnShowDeathsColumnChanged(bool value) => PersistSettings();

    partial void OnMeterShowDeathsChanged(bool value) => PersistSettings();

    partial void OnShowTimeAliveColumnChanged(bool value) => PersistSettings();

    partial void OnShowDamagePerSecondAliveColumnChanged(bool value) => PersistSettings();

    partial void OnShowCombatPowerColumnChanged(bool value) => PersistSettings();

    partial void OnShowGearScoreColumnChanged(bool value) => PersistSettings();

    partial void OnMeterColumnOrderChanged(CombatantSortMetric[] value) => PersistSettings();

    partial void OnMeterFooterColumnsChanged(CombatantSortMetric[]? value) => PersistSettings();

    partial void OnMeterFooterPartyColumnsChanged(CombatantSortMetric[]? value) => PersistSettings();

    partial void OnSoloMeterColumnsChanged(SkillColumn[]? value) => PersistSettings();

    partial void OnAlwaysShowSoloMeterChanged(bool value) => PersistSettings();

    partial void OnShowBossShareColumnChanged(bool value) => PersistSettings();

    partial void OnBossSectionExpandedChanged(bool value) => PersistSettings();

    partial void OnShowOverviewSumRowChanged(bool value) => PersistSettings();

    partial void OnShowBossSumRowChanged(bool value) => PersistSettings();

    partial void OnMeterShowsDungeonOverviewChanged(bool value) => PersistSettings();

    partial void OnMeterShowsBossFightListChanged(bool value) => PersistSettings();

    partial void OnMeterShowPartyNumbersChanged(bool value) => PersistSettings();

    partial void OnMeterGroupByPartyChanged(bool value) => PersistSettings();

    partial void OnShowPartySumRowsChanged(bool value) => PersistSettings();

    partial void OnBossTimeLimitMinutesChanged(int value) => PersistSettings();

    partial void OnDummyPullSecondsChanged(int value) => PersistSettings();

    partial void OnDummyCutoffSecondsChanged(int value) => PersistSettings();

    partial void OnFrameRatePollMillisecondsChanged(int value) => PersistSettings();

    partial void OnPingGraphSmoothChanged(bool value) => PersistSettings();

    partial void OnFrameRateGraphSmoothChanged(bool value) => PersistSettings();

    partial void OnOdyleDisplayChanged(OdyleDisplay value) => PersistSettings();

    partial void OnOdylePerRewardChanged(int value) => PersistSettings();

    partial void OnShowTotalDamagePerSecondChanged(bool value) => PersistSettings();

    partial void OnShowColumnHeadersChanged(bool value) => PersistSettings();

    partial void OnEncounterTimeDisplayFormatChanged(EncounterTimeDisplayFormat value) => PersistSettings();

    partial void OnShowFocusStatusBarChanged(bool value) => PersistSettings();

    partial void OnShowPaceLineChanged(bool value) => PersistSettings();

    partial void OnShowPlayerNamesChanged(bool value)
    {
        _playerNameDisplay.ShowPlayerNames = value;
        PersistSettings();
    }

    partial void OnPlayerSelfMarkerDisplayModeChanged(PlayerSelfMarkerDisplayMode value)
    {
        _playerNameDisplay.SelfMarkerDisplayMode = value;
        PersistSettings();
    }

    partial void OnShowPlayerShortServerNameChanged(bool value)
    {
        _playerNameDisplay.ShowShortServerName = value;
        PersistSettings();
    }

    partial void OnServerNamesByFrameChanged(IReadOnlyDictionary<string, AggroColumnMode> value)
    {
        _playerNameDisplay.ServerNamesByFrame = value;
        PersistSettings();
    }

    partial void OnShowPlayerLegionNameChanged(bool value)
    {
        _playerNameDisplay.ShowLegionName = value;
        PersistSettings();
    }

    partial void OnTintPlayerNamesByFactionChanged(bool value)
    {
        _playerNameDisplay.TintPlayerNamesByFaction = value;
        PersistSettings();
    }

    partial void OnSkillMonitorEnabledChanged(bool value) => PersistSettings();

    partial void OnSkillMonitorBuffsFromAnyoneChanged(bool value) => PersistSettings();

    partial void OnSkillMonitorDebuffsFromAnyoneChanged(bool value) => PersistSettings();

    partial void OnGroupFrameEnabledChanged(bool value) => PersistSettings();

    partial void OnFightGraphsEnabledChanged(bool value) => PersistSettings();

    partial void OnFightGraphsShowMembersChanged(bool value) => PersistSettings();

    partial void OnFightGraphsShowOtherDeathsChanged(bool value) => PersistSettings();

    partial void OnFightGraphsSmoothCurvesChanged(bool value) => PersistSettings();

    partial void OnFightGraphsOverviewThousandsChanged(bool value) => PersistSettings();

    partial void OnFightGraphsOverviewOtherDeathsChanged(bool value) => PersistSettings();

    partial void OnFightGraphsShowOverviewChanged(bool value) => PersistSettings();

    partial void OnFightGraphsNewBestsInTitleChanged(bool value) => PersistSettings();

    partial void OnGroupFrameShowMyBuffsChanged(bool value) => PersistSettings();

    partial void OnGroupFrameShowDebuffsChanged(bool value) => PersistSettings();

    partial void OnGroupFrameLearnDebuffsChanged(bool value) => PersistSettings();

    partial void OnGroupFrameShowOtherBuffsChanged(bool value) => PersistSettings();

    partial void OnGroupFrameShowPermanentBuffsChanged(bool value) => PersistSettings();

    partial void OnGroupFrameShowItemBuffsChanged(bool value) => PersistSettings();

    partial void OnGroupFrameShieldOnRightChanged(bool value) => PersistSettings();

    partial void OnGroupFrameShieldAnimationChanged(bool value) => PersistSettings();

    partial void OnGroupFrameGreenMetersChanged(int value) => PersistSettings();

    partial void OnGroupFrameOrangeMetersChanged(int value) => PersistSettings();

    partial void OnGroupFrameRangeMetersChanged(int value) => PersistSettings();

    partial void OnGroupFrameShowDeathsChanged(bool value) => PersistSettings();

    partial void OnGroupFrameShowClassIconsChanged(bool value) => PersistSettings();

    partial void OnHiddenCubesEnabledChanged(bool value) => PersistSettings();

    partial void OnHiddenCubesSoundChanged(bool value) => PersistSettings();

    partial void OnHiddenCubesSoundNameChanged(string? value) => PersistSettings();

    partial void OnHiddenCubesLargeSoundNameChanged(string? value) => PersistSettings();

    partial void OnPetFarmingEnabledChanged(bool value) => PersistSettings();

    partial void OnPetFarmingArrowSideChanged(GroupFrameSide value) => PersistSettings();

    partial void OnPetFarmingDistanceSideChanged(GroupFrameSide value) => PersistSettings();

    partial void OnPetFarmingSoundEnabledChanged(bool value) => PersistSettings();

    partial void OnPetFarmingSoundChanged(string? value) => PersistSettings();

    // The listing follows at once, also at load; saved once its slider is let go, like the other sliders.
    partial void OnPetFarmingListedMinutesChanged(int value) => PetProgress.ListedMinutes = value;

    partial void OnMapEnabledChanged(bool value) => PersistSettings();

    partial void OnMapShowPetsChanged(bool value) => PersistSettings();

    partial void OnMapShowCubesChanged(bool value) => PersistSettings();

    partial void OnMapShowSafeSquareChanged(bool value) => PersistSettings();

    partial void OnMapShowEnemiesChanged(bool value) => PersistSettings();

    partial void OnMapShowAlliesChanged(bool value) => PersistSettings();

    partial void OnMapShowGroupChanged(bool value) => PersistSettings();

    partial void OnMapPartyByHpChanged(AggroColumnMode value) => PersistSettings();

    partial void OnMapShowLegionChanged(bool value) => PersistSettings();

    partial void OnMapShowRanksChanged(bool value) => PersistSettings();

    partial void OnMapRankPlacementChanged(MapRankPlacement value) => PersistSettings();

    // The capture and every frame follow at once, also at load.
    partial void OnUseMomentumChanged(bool value)
    {
        PlayerPositions.Momentum = value;
        PersistSettings();
    }

    partial void OnSmoothPositionUpdatesChanged(bool value) => PersistSettings();

    // The capture follows at once, also at load.
    partial void OnSmoothPlayerMovementChanged(bool value)
    {
        PlayerPositions.SmoothPlayerMovement = value;
        PersistSettings();
    }

    partial void OnPvpRecapEnabledChanged(bool value) => PersistSettings();

    partial void OnPvpRecapWindowSecondsChanged(int value) => PersistSettings();

    partial void OnPlayerListEnabledChanged(bool value) => PersistSettings();

    partial void OnPlayerListHideGroupChanged(bool value) => PersistSettings();

    partial void OnPlayerListShowArrowsChanged(bool value) => PersistSettings();

    partial void OnPlayerListSortChanged(PlayerListSort value) => PersistSettings();

    partial void OnPlayerListSortReversedChanged(bool value) => PersistSettings();

    partial void OnPlayerListAlertChanged(bool value) => PersistSettings();

    partial void OnPlayerListAlertRankChanged(int value) => PersistSettings();

    partial void OnPlayerListAlertSoundNameChanged(string? value) => PersistSettings();

    partial void OnPlayerListStealthNoteChanged(bool value) => PersistSettings();

    partial void OnPlayerListStealthSoundNameChanged(string? value) => PersistSettings();

    partial void OnMvpEnabledChanged(bool value) => PersistSettings();

    partial void OnMvpPicturesChanged(bool value) => PersistSettings();

    partial void OnPlayerRecapEnabledChanged(bool value) => PersistSettings();

    partial void OnPlayerRecapShowsForceMembersChanged(bool value) => PersistSettings();

    partial void OnPlayerRecapShowsJoinRequestsChanged(bool value) => PersistSettings();

    partial void OnCenterLineShownChanged(bool value) => PersistSettings();

    partial void OnLudraTrialEnabledChanged(bool value) => PersistSettings();

    partial void OnNextMechanicEnabledChanged(bool value) => PersistSettings();

    partial void OnNextMechanicForecastChanged(bool value) => PersistSettings();

    partial void OnNextMechanicToDoOnlyChanged(bool value) => PersistSettings();

    partial void OnWorldBossesEnabledChanged(bool value) => PersistSettings();

    partial void OnWorldBossesSoundEnabledChanged(bool value) => PersistSettings();

    partial void OnWorldBossesSoundChanged(string? value) => PersistSettings();

    partial void OnWorldBossesSecondEnabledChanged(bool value) => PersistSettings();

    partial void OnWorldBossesSecondSoundChanged(string? value) => PersistSettings();

    partial void OnWorldBossesNextThreeChanged(bool value) => PersistSettings();

    partial void OnWorldBossesMapChanged(AggroColumnMode value) => PersistSettings();

    partial void OnBattleRoyaleEnabledChanged(bool value) => PersistSettings();

    partial void OnLeaderBoardEnabledChanged(bool value) => PersistSettings();

    partial void OnGroupFrameAuraSideChanged(GroupFrameSide value) => PersistSettings();

    partial void OnGroupFrameArrowSideChanged(GroupFrameSide value) => PersistSettings();

    partial void OnGroupFrameDistanceSideChanged(GroupFrameSide value) => PersistSettings();

    partial void OnGroupFrameAlertEnabledChanged(bool value) => PersistSettings();

    partial void OnGroupFrameAlertSoundChanged(string? value) => PersistSettings();

    partial void OnGroupFrameAlertSoundsChanged(IReadOnlyList<string> value) => PersistSettings();

    // Switched on, it starts right away rather than at the next start.
    partial void OnUpdateAutomaticallyChanged(bool value)
    {
        PersistSettings();
        if (value && !_isApplyingPersistedSettings)
            _ = _updateService.Start(automatic: true);
    }

    partial void OnUiScalePercentChanged(int value)
    {
        _uiScale.SetScalePercent(value);
        PersistSettings();
    }

    public void SetUiScalePercent(int percent)
    {
        if (UiScalePercent != percent)
            UiScalePercent = percent;
        else
            _uiScale.SetScalePercent(percent);
    }

    partial void OnFontChanged(string? value) => ApplyFont();

    partial void OnFontSizePercentChanged(int value) => ApplyFont();

    // At the start the application does it (App), once Avalonia runs.
    private void ApplyFont()
    {
        if (!_isApplyingPersistedSettings)
            AppFont.Choose(Font, FontSizePercent);
        PersistSettings();
    }

    public void SaveOverlayOpacity() => PersistSettings();

    partial void OnSelectedLanguageChanged(LanguageOption? value)
    {
        if (value is not null)
        {
            _languageService.SetLanguage(value.Code);
            PersistSettings();
        }
    }

    public void BeginCaptureHotkey(GlobalHotkeyAction action)
    {
        ValidateAction(action);
        CapturingHotkeyAction = action;
    }

    // A deleted scene's row may still let go of the focus: its action needs no scene here.
    public void CancelCaptureHotkey(GlobalHotkeyAction action)
    {
        if (!GlobalHotkeyService.IsSupported(action))
            throw new ArgumentOutOfRangeException(nameof(action), action, "Unsupported global hotkey action.");
        if (CapturingHotkeyAction == action)
        {
            CapturingHotkeyAction = null;
        }
    }

    [RelayCommand]
    public void ClearHotkey(GlobalHotkeyAction action)
    {
        CancelCaptureHotkey(action);
        if (GetHotkey(action) is null)
        {
            return;
        }

        if (!_globalHotkeyService.TrySetHotkey(action, null))
        {
            HasHotkeyRegistrationError = true;
            return;
        }

        SetHotkeyValue(action, null);
        RefreshHotkeyRegistrationError();
        PersistSettings();
    }

    public bool ApplyCapturedHotkey(GlobalHotkeyAction action, HotkeyDefinition definition)
    {
        ValidateAction(action);
        ArgumentNullException.ThrowIfNull(definition);
        if (CapturingHotkeyAction != action)
        {
            return false;
        }

        CapturingHotkeyAction = null;
        // The same keys on another action move here (the service does so too).
        GlobalHotkeyAction? conflictingAction = null;
        foreach (var other in AllHotkeyActions())
        {
            if (other != action && definition == GetHotkey(other))
                conflictingAction = other;
        }

        var changed = definition != GetHotkey(action) || conflictingAction is not null;
        if (!_globalHotkeyService.TrySetHotkey(action, definition))
        {
            HasHotkeyRegistrationError = true;
            return false;
        }

        if (!changed)
        {
            RefreshHotkeyRegistrationError();
            return true;
        }

        if (conflictingAction is { } conflicting)
        {
            SetHotkeyValue(conflicting, null);
        }
        SetHotkeyValue(action, definition);
        RefreshHotkeyRegistrationError();
        PersistSettings();
        return true;
    }

    public void RefreshHotkeyRegistrationState(bool isRegistrationWindowAttached)
    {
        _hasObservedHotkeyRegistrationState = true;
        _isHotkeyRegistrationWindowAttached = isRegistrationWindowAttached;
        RefreshHotkeyRegistrationError();
    }

    private void SetHotkeyValue(GlobalHotkeyAction action, HotkeyDefinition? definition)
    {
        switch (action)
        {
            case GlobalHotkeyAction.BattleReset:
                BattleResetHotkey = definition;
                break;
            case GlobalHotkeyAction.CycleOverlayInteraction:
                OverlayInteractionHotkey = definition;
                break;
            case GlobalHotkeyAction.MinimizeAllFrames:
                MinimizeAllHotkey = definition;
                break;
            case GlobalHotkeyAction.SaveScene:
                SaveSceneHotkey = definition;
                break;
            default:
                if (!GlobalHotkeyService.TryGetSceneId(action, out var sceneId) || FindScene(sceneId) is not { } scene)
                    throw new ArgumentOutOfRangeException(nameof(action), action, "Unsupported global hotkey action.");
                scene.Hotkey = definition;
                break;
        }
    }

    private HotkeyDefinition? GetHotkey(GlobalHotkeyAction action) => action switch
    {
        GlobalHotkeyAction.BattleReset => BattleResetHotkey,
        GlobalHotkeyAction.CycleOverlayInteraction => OverlayInteractionHotkey,
        GlobalHotkeyAction.MinimizeAllFrames => MinimizeAllHotkey,
        GlobalHotkeyAction.SaveScene => SaveSceneHotkey,
        _ => GlobalHotkeyService.TryGetSceneId(action, out var sceneId) && FindScene(sceneId) is { } scene
            ? scene.Hotkey
            : throw new ArgumentOutOfRangeException(nameof(action), action, "Unsupported global hotkey action.")
    };

    // A named action, or a scene's that's still there.
    private void ValidateAction(GlobalHotkeyAction action)
    {
        if (!Enum.IsDefined(action) && !(GlobalHotkeyService.TryGetSceneId(action, out var sceneId) && FindScene(sceneId) is not null))
            throw new ArgumentOutOfRangeException(nameof(action), action, "Unsupported global hotkey action.");
    }

    private static HotkeyDefinition? CreateHotkey(uint? modifiers, uint? virtualKey) =>
        modifiers is { } mods && virtualKey is { } vk
            ? HotkeyDefinition.TryCreate((HotkeyModifiers)mods, vk)
            : null;

    private void RefreshHotkeyRegistrationError()
    {
        if (_hasObservedHotkeyRegistrationState)
        {
            HasHotkeyRegistrationError =
                (!_isHotkeyRegistrationWindowAttached && (BattleResetHotkey is not null || OverlayInteractionHotkey is not null)) ||
                HasUnavailableRegisteredHotkey();
        }
        else
        {
            HasHotkeyRegistrationError = false;
        }
    }

    private bool HasUnavailableRegisteredHotkey() =>
        AllHotkeyActions().Any(action => GetHotkey(action) is not null && !_globalHotkeyService.IsRegistered(action));

    private void PersistSettings()
    {
        if (_isApplyingPersistedSettings)
        {
            return;
        }

        _settingsService.Update(s =>
        {
            s.TopmostMode = TopmostMode;
            s.MaxVisibleCombatantRows = MaxVisibleCombatantRows;
            s.MeterGrowsUp = MeterGrowsUp;
            s.CombatantSortMetric = CombatantSortMetric;
            s.CombatantSortAscending = CombatantSortAscending;
            s.CombatantStatisticsScope = CombatantStatisticsScope;
            s.SceneKind = SceneKind;
            s.UseCompactMainMetrics = UseCompactMainMetrics;
            s.ShowDamagePerSecondColumn = ShowDamagePerSecondColumn;
            s.ShowDamageColumn = ShowDamageColumn;
            s.ShowHealingPerSecondColumn = ShowHealingPerSecondColumn;
            s.ShowHealingColumn = ShowHealingColumn;
            s.IncludeOverhealing = IncludeOverhealing;
            s.BarColorsByClass = BarColorsByClass;
            s.ShowDamageTakenColumn = ShowDamageTakenColumn;
            s.ShowUnhealedHealthColumn = ShowUnhealedHealthColumn;
            s.ShowAggroColumn = ShowAggroColumn;
            s.AggroColumn = AggroColumn;
            s.RecoveryTimeColumn = RecoveryTimeColumn;
            s.ShowStaggerColumn = ShowStaggerColumn;
            s.ShowKillsColumn = ShowKillsColumn;
            s.ShowLastHitsColumn = ShowLastHitsColumn;
            s.ShowCreditedColumn = ShowCreditedColumn;
            s.ShowDeathsColumn = ShowDeathsColumn;
            s.MeterShowDeaths = MeterShowDeaths;
            s.ShowTimeAliveColumn = ShowTimeAliveColumn;
            s.ShowDamagePerSecondAliveColumn = ShowDamagePerSecondAliveColumn;
            s.ShowCombatPowerColumn = ShowCombatPowerColumn;
            s.ShowGearScoreColumn = ShowGearScoreColumn;
            // Nothing while as they come, so a column a later version adds sits where that version puts it.
            s.MeterColumnOrder = MeterColumnOrder.SequenceEqual(Enum.GetValues<CombatantSortMetric>()) ? [] : [.. MeterColumnOrder.Select(static column => column.ToString())];
            s.MeterFooterColumns = MeterFooterColumns is { } footer ? [.. footer.Select(static column => column.ToString())] : null;
            s.MeterFooterPartyColumns = MeterFooterPartyColumns is { } party ? [.. party.Select(static column => column.ToString())] : null;
            s.SoloMeterColumns = SoloMeterColumns is { } solo ? [.. solo.Select(static column => column.ToString())] : null;
            s.AlwaysShowSoloMeter = AlwaysShowSoloMeter;
            s.ShowBossShareColumn = ShowBossShareColumn;
            s.ShowTotalDamagePerSecond = ShowTotalDamagePerSecond;
            s.ShowColumnHeaders = ShowColumnHeaders;
            s.BossSectionExpanded = BossSectionExpanded;
            s.ShowOverviewSumRow = ShowOverviewSumRow;
            s.ShowBossSumRow = ShowBossSumRow;
            s.MeterShowsDungeonOverview = MeterShowsDungeonOverview;
            s.MeterShowsBossFightList = MeterShowsBossFightList;
            s.MeterShowPartyNumbers = MeterShowPartyNumbers;
            s.MeterGroupByParty = MeterGroupByParty;
            s.ShowPartySumRows = ShowPartySumRows;
            s.BossTimeLimitMinutes = BossTimeLimitMinutes;
            s.DummyPullSeconds = DummyPullSeconds;
            s.DummyCutoffSeconds = DummyCutoffSeconds;
            s.FrameRatePollMilliseconds = FrameRatePollMilliseconds;
            s.PingGraphSmooth = PingGraphSmooth;
            s.FrameRateGraphSmooth = FrameRateGraphSmooth;
            s.FooterGraphsScalePercent = FooterGraphsScalePercent;
            s.FooterGraphsOpacityPercent = FooterGraphsOpacityPercent;
            s.OdyleDisplay = OdyleDisplay;
            s.OdylePerReward = OdylePerReward;
            s.EncounterTimeDisplayFormat = EncounterTimeDisplayFormat;
            s.ShowFocusStatusBar = ShowFocusStatusBar;
            s.ShowPaceLine = ShowPaceLine;
            s.ShowPlayerNames = ShowPlayerNames;
            s.PlayerSelfMarkerDisplayMode = PlayerSelfMarkerDisplayMode;
            s.ShowPlayerShortServerName = ShowPlayerShortServerName;
            s.ServerNamesByFrame = new(ServerNamesByFrame);
            s.ShowPlayerLegionName = ShowPlayerLegionName;
            s.TintPlayerNamesByFaction = TintPlayerNamesByFaction;
            s.SkillMonitorEnabled = SkillMonitorEnabled;
            s.SkillMonitorBuffsFromAnyone = SkillMonitorBuffsFromAnyone;
            s.SkillMonitorDebuffsFromAnyone = SkillMonitorDebuffsFromAnyone;
            s.GroupFrameEnabled = GroupFrameEnabled;
            s.FightGraphsEnabled = FightGraphsEnabled;
            s.FightGraphsShowMembers = FightGraphsShowMembers;
            s.FightGraphsShowOtherDeaths = FightGraphsShowOtherDeaths;
            s.FightGraphsSmoothCurves = FightGraphsSmoothCurves;
            s.FightGraphsOverviewThousands = FightGraphsOverviewThousands;
            s.FightGraphsOverviewOtherDeaths = FightGraphsOverviewOtherDeaths;
            s.FightGraphsShowOverview = FightGraphsShowOverview;
            s.FightGraphsNewBestsInTitle = FightGraphsNewBestsInTitle;
            s.FightGraphsScalePercent = FightGraphsScalePercent;
            s.FightGraphsGrowsUp = FightGraphsGrowsUp;
            s.FightGraphsBestMetric = FightGraphsBestMetric;
            s.FightGraphsUhs = FightGraphsUhs;
            s.FightGraphsTaken = FightGraphsTaken;
            s.FightGraphsRec = FightGraphsRec;
            s.ClickableWithoutFocus = [.. ClickableWithoutFocus];
            s.MeterClickableAdded = true;
            s.RotationExplorerClickableAdded = true;
            s.PlayerHistoryClickableAdded = true;
            s.TitleClickable = [.. TitleClickable];
            s.FightGraphsOpacityPercent = FightGraphsOpacityPercent;
            s.SkillMonitorOpacityPercent = SkillMonitorOpacityPercent;
            s.TwinLibraryScalePercent = TwinLibraryScalePercent;
            s.TwinLibraryOpacityPercent = TwinLibraryOpacityPercent;
            s.RotationExplorerScalePercent = RotationExplorerScalePercent;
            s.RotationExplorerOpacityPercent = RotationExplorerOpacityPercent;
            s.RotationExplorerLeftOutAsPercent = RotationExplorerLeftOutAsPercent;
            s.RotationExplorerBuffStarts = RotationExplorerBuffStarts;
            s.RotationExplorerBuffEnds = RotationExplorerBuffEnds;
            s.RotationExplorerDebuffStarts = RotationExplorerDebuffStarts;
            s.RotationExplorerDebuffEnds = RotationExplorerDebuffEnds;
            s.SkillMonitorScalePercent = SkillMonitorScalePercent;
            s.UiScalePercent = UiScalePercent;
            s.Font = Font;
            s.FontSizePercent = FontSizePercent;
            s.OverlayOpacityPercent = OverlayOpacityPercent;
            s.DetailOpacityPercent = DetailOpacityPercent;
            s.GroupFrameScalePercent = GroupFrameScalePercent;
            s.GroupFrameShowMyBuffs = GroupFrameShowMyBuffs;
            s.GroupFrameShowDebuffs = GroupFrameShowDebuffs;
            s.GroupFrameLearnDebuffs = GroupFrameLearnDebuffs;
            s.GroupFrameShowOtherBuffs = GroupFrameShowOtherBuffs;
            s.GroupFrameShowPermanentBuffs = GroupFrameShowPermanentBuffs;
            s.GroupFrameShowItemBuffs = GroupFrameShowItemBuffs;
            s.GroupFrameShieldOnRight = GroupFrameShieldOnRight;
            s.GroupFrameShieldAnimation = GroupFrameShieldAnimation;
            s.GroupFrameGreenMeters = GroupFrameGreenMeters;
            s.GroupFrameOrangeMeters = GroupFrameOrangeMeters;
            s.GroupFrameRangeMeters = GroupFrameRangeMeters;
            s.GroupFrameShowDeaths = GroupFrameShowDeaths;
            s.GroupFrameShowClassIcons = GroupFrameShowClassIcons;
            s.GroupFrameAuraSide = GroupFrameAuraSide;
            s.GroupFrameArrowSide = GroupFrameArrowSide;
            s.GroupFrameDistanceSide = GroupFrameDistanceSide;
            s.GroupFrameHpOpacityPercent = GroupFrameHpOpacityPercent;
            s.GroupFrameAuraOpacityPercent = GroupFrameAuraOpacityPercent;
            s.GroupFrameArrowOpacityPercent = GroupFrameArrowOpacityPercent;
            s.GroupFrameDistanceOpacityPercent = GroupFrameDistanceOpacityPercent;
            s.GroupFrameAlertEnabled = GroupFrameAlertEnabled;
            s.GroupFrameAlertVolumePercent = GroupFrameAlertVolumePercent;
            s.GroupFrameAlertQuietSeconds = GroupFrameAlertQuietSeconds;
            s.GroupFrameAlertSound = GroupFrameAlertSound;
            s.GroupFrameAlertSounds = [.. GroupFrameAlertSounds];
            s.UpdateAutomatically = UpdateAutomatically;
            s.LookUpDigitalTwins = LookUpDigitalTwins;
            s.UpdateMyselfOnStart = UpdateMyselfOnStart;
            s.UseSeenSkillLevels = UseSeenSkillLevels;
            s.TwinLookupPauseSeconds = TwinLookupPauseSeconds;
            s.Language =SelectedLanguage?.Code ?? _languageService.CurrentLanguage;
            s.BattleResetHotkeyModifiers = BattleResetHotkey is null ? null : (uint)BattleResetHotkey.Modifiers;
            s.BattleResetHotkeyVirtualKey = BattleResetHotkey?.VirtualKey;
            s.OverlayInteractionHotkeyModifiers = OverlayInteractionHotkey is null ? null : (uint)OverlayInteractionHotkey.Modifiers;
            s.OverlayInteractionHotkeyVirtualKey = OverlayInteractionHotkey?.VirtualKey;
            s.MinimizeAllHotkeyModifiers = MinimizeAllHotkey is null ? null : (uint)MinimizeAllHotkey.Modifiers;
            s.MinimizeAllHotkeyVirtualKey = MinimizeAllHotkey?.VirtualKey;
            s.MinimizedFrames = [.. MinimizedFrames];
            s.MeterFolded = IsMinimized(MeterKey);
            s.HiddenCubesEnabled = HiddenCubesEnabled;
            s.HiddenCubesSound = HiddenCubesSound;
            s.HiddenCubesSoundName = HiddenCubesSoundName;
            s.HiddenCubesVolumePercent = HiddenCubesVolumePercent;
            s.HiddenCubesLargeSound = _hiddenCubesLargeSound;
            s.HiddenCubesLargeSoundName = HiddenCubesLargeSoundName;
            s.HiddenCubesLargeVolumePercent = HiddenCubesLargeVolumePercent;
            s.HiddenCubesScalePercent = HiddenCubesScalePercent;
            s.HiddenCubesOpacityPercent = HiddenCubesOpacityPercent;
            s.GroupFrameCubeFinder = !HiddenCubesEnabled ? GroupFrameCubeFinder.Off : HiddenCubesSound ? GroupFrameCubeFinder.Sound : GroupFrameCubeFinder.Show;
            s.PetFarmingEnabled = PetFarmingEnabled;
            s.PetFarmingScalePercent = PetFarmingScalePercent;
            s.PetFarmingOpacityPercent = PetFarmingOpacityPercent;
            s.PetFarmingArrowSide = PetFarmingArrowSide;
            s.PetFarmingDistanceSide = PetFarmingDistanceSide;
            s.PetFarmingSoundEnabled = PetFarmingSoundEnabled;
            s.PetFarmingSound = PetFarmingSound;
            s.PetFarmingVolumePercent = PetFarmingVolumePercent;
            s.PetFarmingTrackedPets = PetFarmingTrackedPets;
            s.PetFarmingListedMinutes = PetFarmingListedMinutes;
            s.MapEnabled = MapEnabled;
            s.MapShowPets = MapShowPets;
            s.MapPetRingWidth = MapPetRingWidth;
            s.MapShowCubes = MapShowCubes;
            s.MapShowSafeSquare = MapShowSafeSquare;
            s.MapShowEnemies = MapShowEnemies;
            s.MapShowAllies = MapShowAllies;
            s.MapShowGroup = MapShowGroup;
            s.MapPartyByHp = MapPartyByHp;
            s.MapLowHpPercent = MapLowHpPercent;
            s.MapShowLegion = MapShowLegion;
            s.MapRingWidth = MapRingWidth;
            s.MapMaxPlayers = MapMaxPlayers;
            s.MapPlayerIconSize = MapPlayerIconSize;
            s.MapCubeIconSize = MapCubeIconSize;
            s.MapArrowSize = MapArrowSize;
            s.MapShowRanks = MapShowRanks;
            s.MapRankPlacement = MapRankPlacement;
            s.MapOpacityPercent = MapOpacityPercent;
            s.MapFramesPerSecond = MapFramesPerSecond;
            s.UseMomentum = UseMomentum;
            s.SmoothPositionUpdates = SmoothPositionUpdates;
            s.SmoothPlayerMovement = SmoothPlayerMovement;
            s.PvpRecapEnabled = PvpRecapEnabled;
            s.PvpRecapScalePercent = PvpRecapScalePercent;
            s.PvpRecapOpacityPercent = PvpRecapOpacityPercent;
            s.PvpRecapWindowSeconds = PvpRecapWindowSeconds;
            s.PvpRecapPlayers = PvpRecapPlayers;
            s.PvpRecapSkills = PvpRecapSkills;
            s.PvpRecapAfterRespawnSeconds = PvpRecapAfterRespawnSeconds;
            s.PlayerListEnabled = PlayerListEnabled;
            s.PlayerListScalePercent = PlayerListScalePercent;
            s.PlayerListOpacityPercent = PlayerListOpacityPercent;
            s.PlayerListMaxEnemies = PlayerListMaxEnemies;
            s.PlayerListMaxAllies = PlayerListMaxAllies;
            s.PlayerListHideGroup = PlayerListHideGroup;
            s.PlayerListShowArrows = PlayerListShowArrows;
            s.PlayerListSort = PlayerListSort;
            s.PlayerListSortReversed = PlayerListSortReversed;
            s.PlayerListAlert = PlayerListAlert;
            s.PlayerListAlertRank = PlayerListAlertRank;
            s.PlayerListAlertSoundName = PlayerListAlertSoundName;
            s.PlayerListAlertVolumePercent = PlayerListAlertVolumePercent;
            s.PlayerListStealthNote = PlayerListStealthNote;
            s.PlayerListStealthSoundName = PlayerListStealthSoundName;
            s.PlayerListStealthVolumePercent = PlayerListStealthVolumePercent;
            s.MvpEnabled = MvpEnabled;
            s.MvpScalePercent = MvpScalePercent;
            s.MvpOpacityPercent = MvpOpacityPercent;
            s.MvpPictures = MvpPictures;
            s.PlayerRecapEnabled = PlayerRecapEnabled;
            s.PlayerRecapScalePercent = PlayerRecapScalePercent;
            s.PlayerRecapOpacityPercent = PlayerRecapOpacityPercent;
            s.PlayerRecapShowsForceMembers = PlayerRecapShowsForceMembers;
            s.PlayerRecapShowsJoinRequests = PlayerRecapShowsJoinRequests;
            s.CenterLineShown = CenterLineShown;
            s.LudraTrialEnabled = LudraTrialEnabled;
            s.LudraTrialSize = LudraTrialSize;
            s.LudraTrialOpacityPercent = LudraTrialOpacityPercent;
            s.NextMechanicEnabled = NextMechanicEnabled;
            s.NextMechanicForecast = NextMechanicForecast;
            s.NextMechanicToDoOnly = NextMechanicToDoOnly;
            s.NextMechanicScalePercent = NextMechanicScalePercent;
            s.NextMechanicOpacityPercent = NextMechanicOpacityPercent;
            s.WorldBossesEnabled = WorldBossesEnabled;
            s.WorldBossesScalePercent = WorldBossesScalePercent;
            s.WorldBossesOpacityPercent = WorldBossesOpacityPercent;
            s.WorldBossesMinutes = WorldBossesMinutes;
            s.WorldBossesSoundEnabled = WorldBossesSoundEnabled;
            s.WorldBossesSound = WorldBossesSound;
            s.WorldBossesVolumePercent = WorldBossesVolumePercent;
            s.WorldBossesSecondEnabled = WorldBossesSecondEnabled;
            s.WorldBossesSecondMinutes = WorldBossesSecondMinutes;
            s.WorldBossesSecondSound = WorldBossesSecondSound;
            s.WorldBossesSecondVolumePercent = WorldBossesSecondVolumePercent;
            s.WorldBossesNextThree = WorldBossesNextThree;
            s.WorldBossesMap = WorldBossesMap;
            s.WorldBossesMapSize = WorldBossesMapSize;
            s.BattleRoyaleEnabled = BattleRoyaleEnabled;
            s.BattleRoyaleScalePercent = BattleRoyaleScalePercent;
            s.BattleRoyaleOpacityPercent = BattleRoyaleOpacityPercent;
            s.LeaderBoardEnabled = LeaderBoardEnabled;
            s.LeaderBoardScalePercent = LeaderBoardScalePercent;
            s.LeaderBoardOpacityPercent = LeaderBoardOpacityPercent;
            s.LeaderBoardRows = LeaderBoardRows;
            s.PlayerHistoryScalePercent = PlayerHistoryScalePercent;
            s.PlayerHistoryOpacityPercent = PlayerHistoryOpacityPercent;
            s.DisabledFeatures = [.. DisabledFeatures];
            s.MapFeature = MapFeature;
            s.DirectionArrows = DirectionArrows;
            SaveScenes(s);
            SaveWorkflows(s);
            s.TutorialDone = TutorialDone;
            s.BossParticipationWarning = BossParticipationWarning;
            s.BossParticipationPercent = BossParticipationPercent;
        });
    }

    private void OnForegroundChanged() => Dispatcher.UIThread.Post(RefreshTargetProcessForegroundState);

    private void OnLocalizationLanguageChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(SaveSceneHotkeyDisplay));
        foreach (var scene in Scenes)
            scene.Refresh();
        RefreshWorkflowTriggerLabels();
        BossParticipation.Refresh();
        OnPropertyChanged(nameof(TopmostModeDisplay));
        OnPropertyChanged(nameof(CombatantSortMetricDisplay));
        OnPropertyChanged(nameof(CombatantSortOrderDisplay));
        OnPropertyChanged(nameof(CombatantStatisticsScopeDisplay));
        OnPropertyChanged(nameof(SceneKindDisplay));
        OnPropertyChanged(nameof(UseCompactMainMetricsDisplay));
        OnPropertyChanged(nameof(ShowDamagePerSecondColumnDisplay));
        OnPropertyChanged(nameof(ShowDamageColumnDisplay));
        OnPropertyChanged(nameof(ShowHealingPerSecondColumnDisplay));
        OnPropertyChanged(nameof(ShowHealingColumnDisplay));
        OnPropertyChanged(nameof(IncludeOverhealingDisplay));
        OnPropertyChanged(nameof(ShowDamageTakenColumnDisplay));
        OnPropertyChanged(nameof(ShowUnhealedHealthColumnDisplay));
        OnPropertyChanged(nameof(ShowAggroColumnDisplay));
        OnPropertyChanged(nameof(ShowRecoveryTimeColumnDisplay));
        OnPropertyChanged(nameof(ShowStaggerColumnDisplay));
        OnPropertyChanged(nameof(ShowKillsColumnDisplay));
        OnPropertyChanged(nameof(ShowLastHitsColumnDisplay));
        OnPropertyChanged(nameof(ShowCreditedColumnDisplay));
        OnPropertyChanged(nameof(ShowDeathsColumnDisplay));
        OnPropertyChanged(nameof(ShowTimeAliveColumnDisplay));
        OnPropertyChanged(nameof(ShowDamagePerSecondAliveColumnDisplay));
        OnPropertyChanged(nameof(ShowCombatPowerColumnDisplay));
        OnPropertyChanged(nameof(ShowGearScoreColumnDisplay));
        OnPropertyChanged(nameof(ShowBossShareColumnDisplay));
        OnPropertyChanged(nameof(ShowTotalDamagePerSecondDisplay));
        OnPropertyChanged(nameof(ShowColumnHeadersDisplay));
        OnPropertyChanged(nameof(BossTimeLimitDisplay));
        OnPropertyChanged(nameof(MainMetricVisibilityDisplay));
        OnPropertyChanged(nameof(EncounterTimeDisplayFormatDisplay));
        OnPropertyChanged(nameof(ShowFocusStatusBarDisplay));
        OnPropertyChanged(nameof(ShowPlayerNamesDisplay));
        OnPropertyChanged(nameof(PlayerSelfMarkerDisplayModeDisplay));
        OnPropertyChanged(nameof(ShowPlayerLegionNameDisplay));
        OnPropertyChanged(nameof(TintPlayerNamesByFactionDisplay));
        OnPropertyChanged(nameof(SkillMonitorEnabledDisplay));
        OnPropertyChanged(nameof(GroupFrameEnabledDisplay));
        OnPropertyChanged(nameof(FightGraphsEnabledDisplay));
        OnPropertyChanged(nameof(PlayerNameSettingsDisplay));
        OnPropertyChanged(nameof(LanguageDisplay));
        OnPropertyChanged(nameof(UpdateStatusText));
        OnPropertyChanged(nameof(UpdateAutomaticallyDisplay));
        OnPropertyChanged(nameof(LookUpDigitalTwinsDisplay));
        OnPropertyChanged(nameof(CurrentVersionText));
        OnPropertyChanged(nameof(IsPatchNotesHintVisible));
        OnPropertyChanged(nameof(MinimizeAllHotkeyDisplay));
        OnPropertyChanged(nameof(ResetHotkeyDisplay));
        OnPropertyChanged(nameof(OverlayInteractionHotkeyDisplay));
        OnPropertyChanged(nameof(HotkeyRegistrationErrorText));
    }

    private string ResolveMainMetricVisibilityDisplay(bool isVisible) => Localization[isVisible ? "Settings_MainMetricVisibility_Show" : "Settings_MainMetricVisibility_Hide"];

    private void RebuildLanguageOptions()
    {
        var selectedCode = SelectedLanguage?.Code ?? _languageService.CurrentLanguage;
        Languages.Clear();
        Languages.Add(new LanguageOption(LanguageService.TraditionalChinese, "繁體中文"));
        Languages.Add(new LanguageOption(LanguageService.English, "English"));
        Languages.Add(new LanguageOption(LanguageService.German, "Deutsch"));
        Languages.Add(new LanguageOption(LanguageService.Korean, "한국어"));
        SelectedLanguage = Languages.FirstOrDefault(x => x.Code == selectedCode) ?? Languages.FirstOrDefault();
    }

    private void OnUpdatePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(AppUpdateService.State):
                OnPropertyChanged(nameof(UpdateState));
                OnPropertyChanged(nameof(IsCheckingUpdate));
                OnPropertyChanged(nameof(IsDownloadingUpdate));
                OnPropertyChanged(nameof(IsBusyOrChecking));
                OnPropertyChanged(nameof(CanCheckForUpdates));
                OnPropertyChanged(nameof(CanRestartToUpdate));
                OnPropertyChanged(nameof(CanUpdateNow));
                OnPropertyChanged(nameof(UpdateStatusText));
                UpdateNowCommand.NotifyCanExecuteChanged();
                break;
            case nameof(AppUpdateService.DownloadProgress):
                OnPropertyChanged(nameof(DownloadProgress));
                OnPropertyChanged(nameof(UpdateStatusText));
                break;
            case nameof(AppUpdateService.AvailableVersion):
                OnPropertyChanged(nameof(AvailableVersion));
                OnPropertyChanged(nameof(UpdateStatusText));
                break;
            case nameof(AppUpdateService.StatusMessage):
                OnPropertyChanged(nameof(UpdateStatusMessage));
                break;
        }
    }

    public bool IsBusyOrChecking => IsCheckingUpdate || IsDownloadingUpdate;
}
