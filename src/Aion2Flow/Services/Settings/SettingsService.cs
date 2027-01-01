using System.Text.Json;
using Cloris.Aion2Flow.Services.Logging;
using Cloris.Aion2Flow.ViewModels;

namespace Cloris.Aion2Flow.Services.Settings;

public sealed class SettingsService
{
    private const string SettingsFileName = "settings.json";
    // A failed save is tried again 10 s, 1 min and 5 min after it failed (the user's wish, 10 Dec 2026), each time with
    // the settings as they are then: until build 123 only the next change or the exit (Flush) saved them again, so a crash
    // in between lost them. A save that works meanwhile (the next change's) ends the retries; after the third fails they
    // wait for the next change, whose failed save starts them over. One timer, set for the next retry.
    private static readonly TimeSpan[] RetryAfter = [TimeSpan.FromSeconds(10), TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5)];
    private readonly Lock _writeLock = new();
    private readonly TimeProvider _time;
    private AppSettings _current;
    // The last save failed, mostly as another process (OneDrive, a virus scanner) held settings.json for a moment.
    private bool _unsaved;
    private ITimer? _retry;
    // The retries made since the save that failed (RetryAfter); null while none is due.
    private int? _retried;

    public AppSettings Current => _current;

    public string FilePath { get; }

    public event EventHandler? Changed;

    // ponytail: only the overlay's own settings file is a new install when it's missing; the tests' files in temp folders
    // read as everything on, as before build 138, unless a test asks for a new install.
    public SettingsService() : this(Path.Combine(WorkingDirectoryResolver.GetWorkingDirectory(), SettingsFileName), newInstall: true)
    {
    }

    public SettingsService(string filePath, TimeProvider? timeProvider = null, bool newInstall = false)
    {
        FilePath = filePath;
        _time = timeProvider ?? TimeProvider.System;
        _current = Load(newInstall);
    }

    // What a new install starts with (the user's choice, 18 Dec 2026): the frames most players never use switched off, the
    // map and the direction arrows by class (Auto). A settings file from before keeps everything on, and so does one that
    // can't be read: it isn't a new install.
    public static AppSettings NewInstall() => new()
    {
        DisabledFeatures =
        [
            SettingsFlyoutViewModel.SkillMonitorKey, SettingsFlyoutViewModel.PvpRecapKey, SettingsFlyoutViewModel.PlayerListKey,
            SettingsFlyoutViewModel.MvpKey, SettingsFlyoutViewModel.TwinLibraryKey, SettingsFlyoutViewModel.RotationExplorerKey
        ],
        MapFeature = AggroColumnMode.Auto,
        DirectionArrows = AggroColumnMode.Auto
    };


    public void Update(Action<AppSettings> mutate)
    {
        var snapshot = Clone(_current);
        mutate(snapshot);
        _current = snapshot;
        Save(snapshot);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    // At exit, after the windows' last saves: a failed save is tried again, as those holds last milliseconds. Each save
    // writes all the settings, so a failed one only loses anything when no later save works.
    public void Flush()
    {
        for (var attempt = 0; _unsaved && attempt < 5; attempt++)
        {
            Thread.Sleep(50);
            Save(_current);
        }
    }

    private AppSettings Load(bool newInstall)
    {
        try
        {
            if (!File.Exists(FilePath))
            {
                return newInstall ? NewInstall() : new AppSettings();
            }

            using var stream = File.OpenRead(FilePath);
            var settings = JsonSerializer.Deserialize(stream, AppSettingsJsonContext.Default.AppSettings);
            return settings ?? new AppSettings();
        }
        catch (Exception ex)
        {
            AppLog.Write(AppLogLevel.Warning, $"Failed to load settings from '{FilePath}': {ex}");
            return new AppSettings();
        }
    }

    private void Save(AppSettings settings)
    {
        lock (_writeLock)
        {
            if (Write(settings))
            {
                _retried = null;
                _retry?.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            }
            else if (_retried is null)
            {
                _retried = 0;
                _retry ??= _time.CreateTimer(_ => Retry(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
                _retry.Change(RetryAfter[0], Timeout.InfiniteTimeSpan);
            }
        }
    }

    // On the timer's thread: the newest settings, read under the lock, so a change saved meanwhile is never overwritten
    // with older ones.
    private void Retry()
    {
        lock (_writeLock)
        {
            // Saved (also meanwhile), or the third retry failed: none is due until a change's save fails.
            if (_retried is not { } retried || Write(_current) || ++retried == RetryAfter.Length)
                _retried = null;
            else
            {
                _retried = retried;
                _retry!.Change(RetryAfter[retried] - RetryAfter[retried - 1], Timeout.InfiniteTimeSpan);
            }
        }
    }

    private bool Write(AppSettings settings)
    {
        try
        {
            var directory = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var tempPath = FilePath + ".tmp";
            using (var stream = File.Create(tempPath))
            {
                JsonSerializer.Serialize(stream, settings, AppSettingsJsonContext.Default.AppSettings);
            }

            File.Move(tempPath, FilePath, overwrite: true);
            _unsaved = false;
            return true;
        }
        catch (Exception ex)
        {
            _unsaved = true;
            AppLog.Write(AppLogLevel.Warning, $"Failed to save settings to '{FilePath}': {ex}");
            return false;
        }
    }

    private static AppSettings Clone(AppSettings source) => new()
    {
        TopmostMode = source.TopmostMode,
        MaxVisibleCombatantRows = source.MaxVisibleCombatantRows,
        MeterMaxHeight = source.MeterMaxHeight,
        MeterWidth = source.MeterWidth,
        MeterGrowsUp = source.MeterGrowsUp,
        CombatantSortMetric = source.CombatantSortMetric,
        CombatantSortAscending = source.CombatantSortAscending,
        CombatantStatisticsScope = source.CombatantStatisticsScope,
        SceneKind = source.SceneKind,
        UseCompactMainMetrics = source.UseCompactMainMetrics,
        ShowDamagePerSecondColumn = source.ShowDamagePerSecondColumn,
        ShowDamageColumn = source.ShowDamageColumn,
        ShowHealingPerSecondColumn = source.ShowHealingPerSecondColumn,
        ShowHealingColumn = source.ShowHealingColumn,
        IncludeOverhealing = source.IncludeOverhealing,
        BarColorsByClass = source.BarColorsByClass,
        ShowDamageTakenColumn = source.ShowDamageTakenColumn,
        ShowUnhealedHealthColumn = source.ShowUnhealedHealthColumn,
        ShowAggroColumn = source.ShowAggroColumn,
        AggroColumn = source.AggroColumn,
        RecoveryTimeColumn = source.RecoveryTimeColumn,
        ShowStaggerColumn = source.ShowStaggerColumn,
        ShowKillsColumn = source.ShowKillsColumn,
        ShowLastHitsColumn = source.ShowLastHitsColumn,
        ShowCreditedColumn = source.ShowCreditedColumn,
        ShowDeathsColumn = source.ShowDeathsColumn,
        MeterShowDeaths = source.MeterShowDeaths,
        ShowTimeAliveColumn = source.ShowTimeAliveColumn,
        ShowDamagePerSecondAliveColumn = source.ShowDamagePerSecondAliveColumn,
        ShowCombatPowerColumn = source.ShowCombatPowerColumn,
        ShowGearScoreColumn = source.ShowGearScoreColumn,
        MeterColumnOrder = [.. source.MeterColumnOrder],
        MeterFooterColumns = source.MeterFooterColumns is { } footer ? [.. footer] : null,
        MeterFooterPartyColumns = source.MeterFooterPartyColumns is { } party ? [.. party] : null,
        SoloMeterColumns = source.SoloMeterColumns is { } solo ? [.. solo] : null,
        AlwaysShowSoloMeter = source.AlwaysShowSoloMeter,
        ShowBossShareColumn = source.ShowBossShareColumn,
        ShowTotalDamagePerSecond = source.ShowTotalDamagePerSecond,
        ShowColumnHeaders = source.ShowColumnHeaders,
        BossSectionExpanded = source.BossSectionExpanded,
        ShowOverviewSumRow = source.ShowOverviewSumRow,
        ShowBossSumRow = source.ShowBossSumRow,
        MeterShowsDungeonOverview = source.MeterShowsDungeonOverview,
        MeterShowsBossFightList = source.MeterShowsBossFightList,
        MeterShowPartyNumbers = source.MeterShowPartyNumbers,
        MeterGroupByParty = source.MeterGroupByParty,
        ShowPartySumRows = source.ShowPartySumRows,
        BossTimeLimitMinutes = source.BossTimeLimitMinutes,
        DummyPullSeconds = source.DummyPullSeconds,
        DummyCutoffSeconds = source.DummyCutoffSeconds,
        FrameRatePollMilliseconds = source.FrameRatePollMilliseconds,
        PingGraphSmooth = source.PingGraphSmooth,
        FrameRateGraphSmooth = source.FrameRateGraphSmooth,
        FooterGraphsScalePercent = source.FooterGraphsScalePercent,
        FooterGraphsOpacityPercent = source.FooterGraphsOpacityPercent,
        OdyleDisplay = source.OdyleDisplay,
        OdylePerReward = source.OdylePerReward,
        EncounterTimeDisplayFormat = source.EncounterTimeDisplayFormat,
        ShowFocusStatusBar = source.ShowFocusStatusBar,
        ShowPaceLine = source.ShowPaceLine,
        ShowPlayerNames = source.ShowPlayerNames,
        PlayerSelfMarkerDisplayMode = source.PlayerSelfMarkerDisplayMode,
        ShowPlayerShortServerName = source.ShowPlayerShortServerName,
        ServerNamesByFrame = new(source.ServerNamesByFrame),
        ShowPlayerLegionName = source.ShowPlayerLegionName,
        TintPlayerNamesByFaction = source.TintPlayerNamesByFaction,
        SkillMonitorEnabled = source.SkillMonitorEnabled,
        SkillMonitorBuffSelectAll = source.SkillMonitorBuffSelectAll,
        SkillMonitorBuffSkillIds = [.. source.SkillMonitorBuffSkillIds],
        SkillMonitorCooldownSelectAll = source.SkillMonitorCooldownSelectAll,
        SkillMonitorCooldownSkillIds = [.. source.SkillMonitorCooldownSkillIds],
        SkillMonitorDebuffSelectAll = source.SkillMonitorDebuffSelectAll,
        SkillMonitorDebuffSkillIds = [.. source.SkillMonitorDebuffSkillIds],
        SkillMonitorBuffsFromAnyone = source.SkillMonitorBuffsFromAnyone,
        SkillMonitorDebuffsFromAnyone = source.SkillMonitorDebuffsFromAnyone,
        SkillMonitorScalePercent = source.SkillMonitorScalePercent,
        SkillMonitorPosition = source.SkillMonitorPosition,
        SkillMonitorWidth = source.SkillMonitorWidth,
        GroupFrameEnabled = source.GroupFrameEnabled,
        GroupFramePosition = source.GroupFramePosition,
        GroupFrameScalePercent = source.GroupFrameScalePercent,
        GroupFrameBarWidth = source.GroupFrameBarWidth,
        GroupFrameBarHeight = source.GroupFrameBarHeight,
        GroupFrameShowMyBuffs = source.GroupFrameShowMyBuffs,
        GroupFrameShowDebuffs = source.GroupFrameShowDebuffs,
        GroupFrameLearnDebuffs = source.GroupFrameLearnDebuffs,
        GroupFrameDebuffsLearned = new(source.GroupFrameDebuffsLearned),
        GroupFrameShowOtherBuffs = source.GroupFrameShowOtherBuffs,
        GroupFrameShowPermanentBuffs = source.GroupFrameShowPermanentBuffs,
        GroupFrameShowItemBuffs = source.GroupFrameShowItemBuffs,
        GroupFrameShieldOnRight = source.GroupFrameShieldOnRight,
        GroupFrameShieldAnimation = source.GroupFrameShieldAnimation,
        GroupFrameGreenMeters = source.GroupFrameGreenMeters,
        GroupFrameOrangeMeters = source.GroupFrameOrangeMeters,
        GroupFrameRangeMeters = source.GroupFrameRangeMeters,
        GroupFrameShowDeaths = source.GroupFrameShowDeaths,
        GroupFrameShowClassIcons = source.GroupFrameShowClassIcons,
        GroupFrameCubeFinder = source.GroupFrameCubeFinder,
        GroupFrameAuraSide = source.GroupFrameAuraSide,
        GroupFrameArrowSide = source.GroupFrameArrowSide,
        GroupFrameDistanceSide = source.GroupFrameDistanceSide,
        GroupFrameHpOpacityPercent = source.GroupFrameHpOpacityPercent,
        GroupFrameAuraOpacityPercent = source.GroupFrameAuraOpacityPercent,
        GroupFrameArrowOpacityPercent = source.GroupFrameArrowOpacityPercent,
        GroupFrameDistanceOpacityPercent = source.GroupFrameDistanceOpacityPercent,
        GroupFrameAlertEnabled = source.GroupFrameAlertEnabled,
        GroupFrameAlertVolumePercent = source.GroupFrameAlertVolumePercent,
        GroupFrameAlertQuietSeconds = source.GroupFrameAlertQuietSeconds,
        GroupFrameAlertSound = source.GroupFrameAlertSound,
        GroupFrameAlertSounds = [.. source.GroupFrameAlertSounds],
        FightGraphsEnabled = source.FightGraphsEnabled,
        FightGraphsPosition = source.FightGraphsPosition,
        FightGraphsBottomCorner = source.FightGraphsBottomCorner,
        FightGraphsHeight = source.FightGraphsHeight,
        FightGraphsGrowsUp = source.FightGraphsGrowsUp,
        FightGraphsScalePercent = source.FightGraphsScalePercent,
        FightGraphsBestMetric = source.FightGraphsBestMetric,
        FightGraphsUhs = source.FightGraphsUhs,
        FightGraphsTaken = source.FightGraphsTaken,
        FightGraphsRec = source.FightGraphsRec,
        FightGraphsOpacityPercent = source.FightGraphsOpacityPercent,
        SkillMonitorOpacityPercent = source.SkillMonitorOpacityPercent,
        TwinLibraryScalePercent = source.TwinLibraryScalePercent,
        TwinLibraryOpacityPercent = source.TwinLibraryOpacityPercent,
        SettingsWindowPosition = source.SettingsWindowPosition,
        FightGraphsShowMembers = source.FightGraphsShowMembers,
        FightGraphsShowOtherDeaths = source.FightGraphsShowOtherDeaths,
        FightGraphsSmoothCurves = source.FightGraphsSmoothCurves,
        FightGraphsOverviewThousands = source.FightGraphsOverviewThousands,
        FightGraphsOverviewOtherDeaths = source.FightGraphsOverviewOtherDeaths,
        FightGraphsShowOverview = source.FightGraphsShowOverview,
        FightGraphsNewBestsInTitle = source.FightGraphsNewBestsInTitle,
        FightGraphsOverviewHidden = [.. source.FightGraphsOverviewHidden],
        FightGraphsHiddenCurves = [.. source.FightGraphsHiddenCurves],
        FightGraphsFolded = [.. source.FightGraphsFolded],
        FightGraphsHiddenMembers = [.. source.FightGraphsHiddenMembers],
        FightGraphsCompareEqualTime = source.FightGraphsCompareEqualTime,
        ClickableWithoutFocus = [.. source.ClickableWithoutFocus],
        MeterClickableAdded = source.MeterClickableAdded,
        TitleClickable = [.. source.TitleClickable],
        UiScalePercent = source.UiScalePercent,
        Font = source.Font,
        FontSizePercent = source.FontSizePercent,
        OverlayOpacityPercent = source.OverlayOpacityPercent,
        DetailOpacityPercent = source.DetailOpacityPercent,
        UpdateAutomatically = source.UpdateAutomatically,
        LookUpDigitalTwins = source.LookUpDigitalTwins,
        UpdateMyselfOnStart = source.UpdateMyselfOnStart,
        UseSeenSkillLevels = source.UseSeenSkillLevels,
        TwinLookupPauseSeconds = source.TwinLookupPauseSeconds,
        LocalPlayerServerId = source.LocalPlayerServerId,
        LocalPlayerNickname = source.LocalPlayerNickname,
        Language = source.Language,
        BattleResetHotkeyModifiers = source.BattleResetHotkeyModifiers,
        BattleResetHotkeyVirtualKey = source.BattleResetHotkeyVirtualKey,
        OverlayInteractionHotkeyModifiers = source.OverlayInteractionHotkeyModifiers,
        OverlayInteractionHotkeyVirtualKey = source.OverlayInteractionHotkeyVirtualKey,
        MinimizeAllHotkeyModifiers = source.MinimizeAllHotkeyModifiers,
        MinimizeAllHotkeyVirtualKey = source.MinimizeAllHotkeyVirtualKey,
        SaveSceneHotkeyModifiers = source.SaveSceneHotkeyModifiers,
        SaveSceneHotkeyVirtualKey = source.SaveSceneHotkeyVirtualKey,
        Scenes = [.. source.Scenes.Select(static scene => scene.Clone())],
        NextSceneId = source.NextSceneId,
        Workflows = [.. source.Workflows.Select(static workflow => workflow.Clone())],
        TutorialDone = source.TutorialDone,
        TutorialRestore = source.TutorialRestore?.Clone(),
        TutorialRestoreMinimized = source.TutorialRestoreMinimized is { } minimized ? [.. minimized] : null,
        BossParticipationWarning = source.BossParticipationWarning,
        BossParticipationPercent = source.BossParticipationPercent,
        MainWindowPosition = source.MainWindowPosition,
        MeterFolded = source.MeterFolded,
        MinimizedFrames = [.. source.MinimizedFrames],
        HiddenCubesEnabled = source.HiddenCubesEnabled,
        HiddenCubesSound = source.HiddenCubesSound,
        HiddenCubesSoundName = source.HiddenCubesSoundName,
        HiddenCubesVolumePercent = source.HiddenCubesVolumePercent,
        HiddenCubesLargeSound = source.HiddenCubesLargeSound,
        HiddenCubesLargeSoundName = source.HiddenCubesLargeSoundName,
        HiddenCubesLargeVolumePercent = source.HiddenCubesLargeVolumePercent,
        HiddenCubesPosition = source.HiddenCubesPosition,
        HiddenCubesScalePercent = source.HiddenCubesScalePercent,
        HiddenCubesOpacityPercent = source.HiddenCubesOpacityPercent,
        PetFarmingEnabled = source.PetFarmingEnabled,
        PetFarmingPosition = source.PetFarmingPosition,
        PetFarmingScalePercent = source.PetFarmingScalePercent,
        PetFarmingOpacityPercent = source.PetFarmingOpacityPercent,
        PetFarmingArrowSide = source.PetFarmingArrowSide,
        PetFarmingDistanceSide = source.PetFarmingDistanceSide,
        PetFarmingSoundEnabled = source.PetFarmingSoundEnabled,
        PetFarmingSound = source.PetFarmingSound,
        PetFarmingVolumePercent = source.PetFarmingVolumePercent,
        PetFarmingTrackedPets = source.PetFarmingTrackedPets,
        PetFarmingListedMinutes = source.PetFarmingListedMinutes,
        MapEnabled = source.MapEnabled,
        MapPosition = source.MapPosition,
        MapWidth = source.MapWidth,
        MapHeight = source.MapHeight,
        MapMetersAcross = source.MapMetersAcross,
        MapDungeonMetersAcross = source.MapDungeonMetersAcross,
        MapStretchXPercent = source.MapStretchXPercent,
        MapStretchYPercent = source.MapStretchYPercent,
        MapShowPets = source.MapShowPets,
        MapPetRingWidth = source.MapPetRingWidth,
        MapShowCubes = source.MapShowCubes,
        MapShowSafeSquare = source.MapShowSafeSquare,
        MapShowEnemies = source.MapShowEnemies,
        MapShowAllies = source.MapShowAllies,
        MapShowGroup = source.MapShowGroup,
        MapPartyByHp = source.MapPartyByHp,
        MapLowHpPercent = source.MapLowHpPercent,
        MapShowLegion = source.MapShowLegion,
        MapRingWidth = source.MapRingWidth,
        MapMaxPlayers = source.MapMaxPlayers,
        MapPlayerIconSize = source.MapPlayerIconSize,
        MapCubeIconSize = source.MapCubeIconSize,
        MapArrowSize = source.MapArrowSize,
        MapShowRanks = source.MapShowRanks,
        MapRankPlacement = source.MapRankPlacement,
        MapOpacityPercent = source.MapOpacityPercent,
        MapFramesPerSecond = source.MapFramesPerSecond,
        UseMomentum = source.UseMomentum,
        SmoothPositionUpdates = source.SmoothPositionUpdates,
        SmoothPlayerMovement = source.SmoothPlayerMovement,
        PvpRecapEnabled = source.PvpRecapEnabled,
        PvpRecapPosition = source.PvpRecapPosition,
        PvpRecapScalePercent = source.PvpRecapScalePercent,
        PvpRecapOpacityPercent = source.PvpRecapOpacityPercent,
        PvpRecapWindowSeconds = source.PvpRecapWindowSeconds,
        PvpRecapPlayers = source.PvpRecapPlayers,
        PvpRecapSkills = source.PvpRecapSkills,
        PvpRecapAfterRespawnSeconds = source.PvpRecapAfterRespawnSeconds,
        PlayerListEnabled = source.PlayerListEnabled,
        PlayerListPosition = source.PlayerListPosition,
        PlayerListScalePercent = source.PlayerListScalePercent,
        PlayerListOpacityPercent = source.PlayerListOpacityPercent,
        PlayerListMaxEnemies = source.PlayerListMaxEnemies,
        PlayerListMaxAllies = source.PlayerListMaxAllies,
        PlayerListHideGroup = source.PlayerListHideGroup,
        PlayerListShowArrows = source.PlayerListShowArrows,
        PlayerListSort = source.PlayerListSort,
        PlayerListSortReversed = source.PlayerListSortReversed,
        PlayerListAlert = source.PlayerListAlert,
        PlayerListAlertRank = source.PlayerListAlertRank,
        PlayerListAlertSoundName = source.PlayerListAlertSoundName,
        PlayerListAlertVolumePercent = source.PlayerListAlertVolumePercent,
        PlayerListStealthNote = source.PlayerListStealthNote,
        PlayerListStealthSoundName = source.PlayerListStealthSoundName,
        PlayerListStealthVolumePercent = source.PlayerListStealthVolumePercent,
        MvpEnabled = source.MvpEnabled,
        MvpPosition = source.MvpPosition,
        MvpScalePercent = source.MvpScalePercent,
        MvpOpacityPercent = source.MvpOpacityPercent,
        MvpPictures = source.MvpPictures,
        PlayerHistoryPosition = source.PlayerHistoryPosition,
        PlayerHistoryClickableAdded = source.PlayerHistoryClickableAdded,
        PlayerHistorySort = source.PlayerHistorySort,
        PlayerHistorySortReversed = source.PlayerHistorySortReversed,
        PlayerHistoryScalePercent = source.PlayerHistoryScalePercent,
        PlayerHistoryOpacityPercent = source.PlayerHistoryOpacityPercent,
        PlayerRecapEnabled = source.PlayerRecapEnabled,
        PlayerRecapPosition = source.PlayerRecapPosition,
        PlayerRecapScalePercent = source.PlayerRecapScalePercent,
        PlayerRecapOpacityPercent = source.PlayerRecapOpacityPercent,
        PlayerRecapShowsForceMembers = source.PlayerRecapShowsForceMembers,
        PlayerRecapShowsJoinRequests = source.PlayerRecapShowsJoinRequests,
        CenterLineShown = source.CenterLineShown,
        LudraTrialEnabled = source.LudraTrialEnabled,
        LudraTrialPosition = source.LudraTrialPosition,
        LudraTrialSize = source.LudraTrialSize,
        LudraTrialOpacityPercent = source.LudraTrialOpacityPercent,
        NextMechanicEnabled = source.NextMechanicEnabled,
        NextMechanicForecast = source.NextMechanicForecast,
        NextMechanicToDoOnly = source.NextMechanicToDoOnly,
        NextMechanicPosition = source.NextMechanicPosition,
        NextMechanicScalePercent = source.NextMechanicScalePercent,
        NextMechanicOpacityPercent = source.NextMechanicOpacityPercent,
        BossAttackNames = new(source.BossAttackNames),
        BossAttacksShown = new(source.BossAttacksShown),
        BossesMet = [.. source.BossesMet],
        WorldBossesEnabled = source.WorldBossesEnabled,
        WorldBossesPosition = source.WorldBossesPosition,
        WorldBossesScalePercent = source.WorldBossesScalePercent,
        WorldBossesOpacityPercent = source.WorldBossesOpacityPercent,
        WorldBossesMinutes = source.WorldBossesMinutes,
        WorldBossesSoundEnabled = source.WorldBossesSoundEnabled,
        WorldBossesSound = source.WorldBossesSound,
        WorldBossesVolumePercent = source.WorldBossesVolumePercent,
        WorldBossesSecondEnabled = source.WorldBossesSecondEnabled,
        WorldBossesSecondMinutes = source.WorldBossesSecondMinutes,
        WorldBossesSecondSound = source.WorldBossesSecondSound,
        WorldBossesSecondVolumePercent = source.WorldBossesSecondVolumePercent,
        WorldBossesNextThree = source.WorldBossesNextThree,
        WorldBossesMap = source.WorldBossesMap,
        WorldBossesMapSize = source.WorldBossesMapSize,
        BattleRoyaleEnabled = source.BattleRoyaleEnabled,
        BattleRoyalePosition = source.BattleRoyalePosition,
        BattleRoyaleScalePercent = source.BattleRoyaleScalePercent,
        BattleRoyaleOpacityPercent = source.BattleRoyaleOpacityPercent,
        LeaderBoardEnabled = source.LeaderBoardEnabled,
        LeaderBoardPosition = source.LeaderBoardPosition,
        LeaderBoardScalePercent = source.LeaderBoardScalePercent,
        LeaderBoardOpacityPercent = source.LeaderBoardOpacityPercent,
        LeaderBoardRows = source.LeaderBoardRows,
        WorldBossesNotified = [.. source.WorldBossesNotified],
        WorldBossesAlways = [.. source.WorldBossesAlways],
        WorldBossReports = [.. source.WorldBossReports],
        LowerAbyssSiege = source.LowerAbyssSiege,
        MiddleAbyssSiege = source.MiddleAbyssSiege,
        BossReviewPlayersDown = source.BossReviewPlayersDown,
        BossReviewColours = source.BossReviewColours,
        BossReviewByDamage = source.BossReviewByDamage,
        RotationExplorerPosition = source.RotationExplorerPosition,
        RotationExplorerWidth = source.RotationExplorerWidth,
        RotationExplorerHeight = source.RotationExplorerHeight,
        RotationExplorerScalePercent = source.RotationExplorerScalePercent,
        RotationExplorerOpacityPercent = source.RotationExplorerOpacityPercent,
        RotationExplorerClickableAdded = source.RotationExplorerClickableAdded,
        RotationExplorerLeftOutAsPercent = source.RotationExplorerLeftOutAsPercent,
        RotationExplorerBuffStarts = source.RotationExplorerBuffStarts,
        RotationExplorerBuffEnds = source.RotationExplorerBuffEnds,
        RotationExplorerDebuffStarts = source.RotationExplorerDebuffStarts,
        RotationExplorerDebuffEnds = source.RotationExplorerDebuffEnds,
        DisabledFeatures = [.. source.DisabledFeatures],
        MapFeature = source.MapFeature,
        DirectionArrows = source.DirectionArrows,
        LastPlayerClass = source.LastPlayerClass
    };
}
