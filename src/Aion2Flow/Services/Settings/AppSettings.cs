using System.Drawing;
using System.Text.Json.Serialization;
using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.Presentation;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.Services.Audio;
using Cloris.Aion2Flow.ViewModels;

namespace Cloris.Aion2Flow.Services.Settings;

public sealed class AppSettings
{
    public TopmostMode TopmostMode { get; set; } = TopmostMode.GameForeground;

    public int MaxVisibleCombatantRows { get; set => field = Math.Clamp(value, 5, 10); } = 5;

    // How tall the meter may grow (its grip), in its own units at 100 % font size (window pixels ÷ the UI scale); 0: as tall as
    // its rows need, MaxVisibleCombatantRows then counting (at first).
    public int MeterMaxHeight { get; set => field = Math.Clamp(value, 0, 10_000); }

    // How wide the meter is (its grip too), in the same units; 0: as wide as its columns and its title line make it (at
    // first). Never narrower than its title line or its shown columns beside the least room for the names
    // (CombatantColumnLayoutViewModel.LeastWidth).
    public int MeterWidth { get; set => field = Math.Clamp(value, 0, 10_000); }

    // The meter grows upward from its bottom right corner (MainWindowPosition is that corner then); off: downward (at first).
    public bool MeterGrowsUp { get; set; }

    public CombatantSortMetric CombatantSortMetric { get; set; } = CombatantSortMetric.DamagePerSecond;

    // Off: the highest first.
    public bool CombatantSortAscending { get; set; }

    public CombatantStatisticsScope CombatantStatisticsScope { get; set; } = CombatantStatisticsScope.All;

    public SceneKind SceneKind { get; set; } = SceneKind.Standard;

    public bool UseCompactMainMetrics { get; set; } = true;

    public bool ShowDamagePerSecondColumn { get; set; } = true;

    public bool ShowDamageColumn { get; set; } = true;

    public bool ShowHealingPerSecondColumn { get; set; }

    public bool ShowHealingColumn { get; set; }

    // Healing and HPS with overhealing (every heal in full) or only the HP restored; off at first.
    public bool IncludeOverhealing { get; set; }

    // The meter's bars coloured by class (every cleric alike), or each player their own colour; by class at first.
    public bool BarColorsByClass { get; set; } = true;

    public bool ShowDamageTakenColumn { get; set; }

    public bool ShowUnhealedHealthColumn { get; set; }

    // The aggro column as shown when last saved, for versions before AggroColumn; read once into it (on = Show, off = Auto).
    public bool ShowAggroColumn { get; set; }

    // Auto: shown while the player's character is a Gladiator or Templar.
    public AggroColumnMode? AggroColumn { get; set; }

    // The recovery time column (UHS ÷ damage taken); Auto: shown while the player's character is a Cleric.
    public AggroColumnMode RecoveryTimeColumn { get; set; }

    public bool ShowStaggerColumn { get; set; }

    // The kill columns (most damage, last hits, the game's credited kills), off at first.
    public bool ShowKillsColumn { get; set; }

    public bool ShowLastHitsColumn { get; set; }

    public bool ShowCreditedColumn { get; set; }

    // The deaths column, off at first, and each player's deaths beside their name in the meter's rows, as the group frame
    // has them, shown at first (the user's wish, 7 Dec 2026).
    public bool ShowDeathsColumn { get; set; }

    public bool MeterShowDeaths { get; set; } = true;

    // The Time alive column (each player's seconds alive), off at first (the user's wish, 8 Dec 2026).
    public bool ShowTimeAliveColumn { get; set; }

    // The DPS alive column (each player's damage over their seconds alive), off at first (the user's wish, 13 Dec 2026).
    public bool ShowDamagePerSecondAliveColumn { get; set; }

    // The combat power and gear score columns (CP, GS), off at first (the user's wish, 16 Dec 2026).
    public bool ShowCombatPowerColumn { get; set; }

    public bool ShowGearScoreColumn { get; set; }

    // The meter's metric columns left to right as dragged by their heads (the user's wish, 13 Dec 2026), by name; empty: as
    // they come (CombatantSortMetric). A name this version doesn't know is skipped, a column the list lacks goes last
    // (SettingsFlyoutViewModel.ColumnOrder).
    public List<string> MeterColumnOrder { get; set => field = value ?? []; } = [];

    // Your own values in the bottom bar, by column name (the user's wish, 21 Dec 2026); they show in the columns' order
    // above. Null: never picked, none (SettingsFlyoutViewModel.FooterColumnsShown).
    public List<string>? MeterFooterColumns { get; set; }

    // The bar's Taken*, UHS* and Rec.*, you and your party's, by column name (DamageTaken, UnhealedHealth, RecoveryTime; the
    // user's wish, 21 Dec 2026). Null: never picked, so UHS* while its column shows and Rec.* while its column shows, as
    // before build 142 (SettingsFlyoutViewModel.FooterPartyColumnsShown).
    public List<string>? MeterFooterPartyColumns { get; set; }

    // The solo meter's columns by name (the user's wish, 21 Dec 2026); null: never picked, so the eight of the wish
    // (SettingsFlyoutViewModel.SoloColumnsShown). A name this version doesn't know is skipped.
    public List<string>? SoloMeterColumns { get; set; }

    // "Always show Solo content DPS meter": every table shows your skills, also in a group; off at first.
    public bool AlwaysShowSoloMeter { get; set; }

    public bool ShowBossShareColumn { get; set; } = true;

    public bool ShowTotalDamagePerSecond { get; set; } = true;

    public bool ShowColumnHeaders { get; set; } = true;

    public bool BossSectionExpanded { get; set; } = true;

    // A Sum row of the whole table under it ("Add overview sum row", the user's wish of 19 Dec 2026); off at first.
    public bool ShowOverviewSumRow { get; set; }

    // A Sum row under each boss fight's players ("Add boss sum row"); off at first.
    public bool ShowBossSumRow { get; set; }

    // The meter's "Dungeon overview": its table of the whole map, shown at first; hidden, the meter of an All fights
    // scene leaves it out, its boss fight section showing the fight going on or the latest pull (the user's wish, 17 Dec 2026).
    public bool MeterShowsDungeonOverview { get; set; } = true;

    // The meter's "Boss fight list": the folded list of the map's other boss fights under the table, shown at first; hidden,
    // the meter leaves it out, in either scene kind (the user's wish, 17 Dec 2026: each of the two on its own, b136).
    public bool MeterShowsBossFightList { get; set; } = true;

    // In a force each player's party number before their class icon ("Party numbers"), the rows grouped by party ("Group rows
    // by party") and a Sum row under each party ("Add party sum rows"): each needs the one before, all off at first (b124).
    public bool MeterShowPartyNumbers { get; set; }

    public bool MeterGroupByParty { get; set; }

    public bool ShowPartySumRows { get; set; }

    // 0 = none; with one set, the boss section shows the DPS needed to kill the boss in time.
    public int BossTimeLimitMinutes { get; set => field = Math.Clamp(value, 0, 30); }

    // A training dummy pull's length (0 = until the user stops; only full-length pulls can be bests), and the pause that
    // ends one.
    public int DummyPullSeconds { get; set => field = Math.Clamp(value, 0, 600); }

    public int DummyCutoffSeconds { get; set => field = Math.Clamp(value, 1, 60); } = 5;

    // How often the game's FPS beside the ping and in its graph take a new value.
    public int FrameRatePollMilliseconds { get; set => field = Math.Clamp(value, 100, 2_000); } = 250;

    // The ping graph's and the FPS graph's lines drawn smooth (PingGraph.Smooth); on at first.
    public bool PingGraphSmooth { get; set; } = true;

    public bool FrameRateGraphSmooth { get; set; } = true;

    // The ping and FPS graphs' own size (100 %: both side by side as wide as the meter) and opacity (as the meter's).
    public int FooterGraphsScalePercent { get; set => field = Math.Clamp(value, 50, 200); } = 100;

    public int FooterGraphsOpacityPercent { get; set => field = Math.Clamp(value, 20, 100); } = 60;

    // What the bottom bar shows of the odyle energy (as the game, at first), and what one reward costs (40 at first).
    public OdyleDisplay OdyleDisplay { get; set; }

    public int OdylePerReward { get; set => field = Math.Clamp(value, 5, 200); } = 40;

    public EncounterTimeDisplayFormat EncounterTimeDisplayFormat
    {
        get;
        set => field = Enum.IsDefined(value)
            ? value
            : EncounterTimeDisplayFormat.DecimalSeconds;
    } = EncounterTimeDisplayFormat.DecimalSeconds;

    public bool ShowFocusStatusBar { get; set; } = true;

    // The pace line on the target status bar and the time beside it (b151, b152).
    public bool ShowPaceLine { get; set; } = true;

    public bool ShowPlayerNames { get; set; } = true;

    public PlayerSelfMarkerDisplayMode PlayerSelfMarkerDisplayMode { get; set; } = PlayerSelfMarkerDisplayMode.WhenNamesHidden;

    // Settings → General → Add server postfixes: a player's server behind their name, for everyone who isn't of yours (the user's wish,
    // 1 Jan 2027; until build 168 in the DPS meter's tab, and for everyone). Each frame with player names goes by its own setting first,
    // by its key (SettingsFlyoutViewModel.MapKey and the like): Auto, or none, is as in General.
    public bool ShowPlayerShortServerName { get; set; }

    public Dictionary<string, AggroColumnMode> ServerNamesByFrame { get; set => field = value ?? []; } = [];

    public bool ShowPlayerLegionName { get; set; }

    public bool TintPlayerNamesByFaction { get; set; } = true;

    public bool SkillMonitorEnabled { get; set; } = true;

    public bool SkillMonitorBuffSelectAll { get; set; } = true;

    public List<int> SkillMonitorBuffSkillIds { get; set => field = value ?? []; } = [];

    public bool SkillMonitorCooldownSelectAll { get; set; } = true;

    public List<int> SkillMonitorCooldownSkillIds { get; set => field = value ?? []; } = [];

    // The debuffs shown on your target (yours, or everyone's with SkillMonitorDebuffsFromAnyone), by row base skill id;
    // all of them at first, like the buffs and cooldowns.
    public bool SkillMonitorDebuffSelectAll { get; set; } = true;

    public List<int> SkillMonitorDebuffSkillIds { get; set => field = value ?? []; } = [];

    // Off at first, as before them: the buffs on you show whoever cast them, on your target only your own (as debuffs).
    // On, about your target only: everyone's buffs there (yours too, as buffs) or everyone's debuffs there, buff or debuff as
    // the game data labels the skill, by the caster's side where it labels it both or neither
    // (SkillMonitorViewModel.RefreshSkillRows); what's on you and the cooldowns don't change (a buff on your target shows
    // only in a skill's slot with none on you, SkillMonitorSkillSlotBuilder).
    public bool SkillMonitorBuffsFromAnyone { get; set; }

    public bool SkillMonitorDebuffsFromAnyone { get; set; }

    public int SkillMonitorScalePercent { get; set => field = Math.Clamp(value, 50, 200); } = 100;

    public Point? SkillMonitorPosition { get; set; }

    public int SkillMonitorWidth { get; set => field = Math.Clamp(value, 100, 4_096); } = 680;

    public bool GroupFrameEnabled { get; set; }

    // The frame's top left corner; its top right one with the auras on the left, as it grows to the left then.
    public Point? GroupFramePosition { get; set; }

    public int GroupFrameScalePercent { get; set => field = Math.Clamp(value, 50, 200); } = 100;

    // How wide and how tall the group frame's HP bars are (its grip), in the frame's own units at 100 % font size;
    // GroupFrameScalePercent scales the whole frame on top. At least the size they had before the grip (180 x 24), at most three times it.
    internal const int GroupFrameBarMinWidth = 180, GroupFrameBarMaxWidth = 540, GroupFrameBarMinHeight = 24, GroupFrameBarMaxHeight = 72;

    public int GroupFrameBarWidth { get; set => field = Math.Clamp(value, GroupFrameBarMinWidth, GroupFrameBarMaxWidth); } = GroupFrameBarMinWidth;

    public int GroupFrameBarHeight { get; set => field = Math.Clamp(value, GroupFrameBarMinHeight, GroupFrameBarMaxHeight); } = GroupFrameBarMinHeight;

    public bool GroupFrameShowMyBuffs { get; set; } = true;

    public bool GroupFrameShowDebuffs { get; set; } = true;

    // Whether it goes on learning which debuffs a heal can take off, and what it learned beyond what the overlay comes with
    // (DebuffRemoval), by effect.
    public bool GroupFrameLearnDebuffs { get; set; } = true;

    public Dictionary<uint, bool> GroupFrameDebuffsLearned { get; set => field = value ?? []; } = [];

    public bool GroupFrameShowOtherBuffs { get; set; }

    public bool GroupFrameShowPermanentBuffs { get; set; } = true;

    // Buffs from scrolls, food and other items (the game data's Item category), yours and others'.
    public bool GroupFrameShowItemBuffs { get; set; } = true;

    // The group frame's shield bar from the right instead of the left.
    public bool GroupFrameShieldOnRight { get; set; }

    // Each shield on its own, blinking for its last 3 s; off: one value and bar for all.
    public bool GroupFrameShieldAnimation { get; set; } = true;

    // The distance beside each member's arrow: green up to the first mark, orange up to the second, red up to the range;
    // past the range a member is out of range (dimmed).
    public int GroupFrameGreenMeters { get; set => field = Math.Clamp(value, 1, 200); } = 25;

    public int GroupFrameOrangeMeters { get; set => field = Math.Clamp(value, 1, 200); } = 35;

    public int GroupFrameRangeMeters { get; set => field = Math.Clamp(value, 1, 200); } = 40;

    // Each member's deaths in the current boss fight beside their name.
    public bool GroupFrameShowDeaths { get; set; } = true;

    // Each member's class icon at the start of their HP bar.
    public bool GroupFrameShowClassIcons { get; set; } = true;

    // The Hidden Cube finder: off, shown, or shown with a sound for each new cube (experimental).
    public GroupFrameCubeFinder GroupFrameCubeFinder { get; set; } = GroupFrameCubeFinder.Show;

    // Where the group frame shows each member's auras, arrow and distance: right of the HP bar, left of it or not at all.
    public GroupFrameSide GroupFrameAuraSide { get; set; }

    public GroupFrameSide GroupFrameArrowSide { get; set; }

    public GroupFrameSide GroupFrameDistanceSide { get; set; }

    // How see-through the group frame's HP bars, auras, arrows and distances are: 100% is their own look, lower fades them.
    public int GroupFrameHpOpacityPercent { get; set => field = Math.Clamp(value, 10, 100); } = 100;

    public int GroupFrameAuraOpacityPercent { get; set => field = Math.Clamp(value, 10, 100); } = 100;

    public int GroupFrameArrowOpacityPercent { get; set => field = Math.Clamp(value, 10, 100); } = 100;

    public int GroupFrameDistanceOpacityPercent { get; set => field = Math.Clamp(value, 10, 100); } = 100;

    // The boss alert sound: off at first; how loud; which, by name (null: the chime); the user's own, newest first, at
    // most five (their WAV files are in "alert-sounds" beside the settings).
    public bool GroupFrameAlertEnabled { get; set; }

    // 100: as loud as the sound is; up to 200 for quiet ones of the user's own.
    public int GroupFrameAlertVolumePercent { get; set => field = Math.Clamp(value, 0, 200); } = 100;

    // No new alert this many seconds after the last one: the boss's target can flip back and forth.
    public int GroupFrameAlertQuietSeconds { get; set => field = Math.Clamp(value, 0, 10); } = 5;

    public string? GroupFrameAlertSound { get; set; }

    public List<string> GroupFrameAlertSounds { get; set => field = value ?? []; } = [];

    // The fight graphs frame: off at first; its top left corner, or its bottom right one (FightGraphsBottomCorner).
    public bool FightGraphsEnabled { get; set; }

    public Point? FightGraphsPosition { get; set; }

    // FightGraphsPosition is the frame's bottom right corner (it grew upward then), not its top left one; settings from before
    // keep the top left one. Kept with the place, so the frame opens where it was after its direction changed while it was
    // closed (or a scene gave it a place of the other kind).
    public bool FightGraphsBottomCorner { get; set; }

    // How tall the frame is (its grip), in its own units (window pixels ÷ its scale), the same on every tab; 0: as tall as
    // what it shows (at first). Either way no taller than the screen has room for.
    public int FightGraphsHeight { get; set => field = Math.Clamp(value, 0, 10_000); }

    // The frame grows upward from its bottom right corner; off: downward (at first).
    public bool FightGraphsGrowsUp { get; set; }

    // The frame's own size, apart from the main UI scale (like the group frame's).
    public int FightGraphsScalePercent { get; set => field = Math.Clamp(value, 50, 200); } = 100;

    // The metric that picks the best pull of a boss, drawn dotted in each graph (see BestRunStore).
    public Cloris.Aion2Flow.SceneRuntime.Stores.FightMetric FightGraphsBestMetric { get; set; }

    // The overview's UHS, Taken and Rec.: the group's (UHS*) or the user's own; Auto, the group's for a cleric. UHS and Rec.
    // also pick what the best runs are ranked by; those always go by the user's own damage taken.
    public GroupValueMode FightGraphsUhs { get; set; }

    public GroupValueMode FightGraphsTaken { get; set; }

    public GroupValueMode FightGraphsRec { get; set; }

    // Each frame's own opacity and size (the settings' Visuals): 20-100 % and 50-200 %.
    public int FightGraphsOpacityPercent { get; set => field = Math.Clamp(value, 20, 100); } = 100;

    public int SkillMonitorOpacityPercent { get; set => field = Math.Clamp(value, 20, 100); } = 100;

    public int TwinLibraryScalePercent { get; set => field = Math.Clamp(value, 50, 200); } = 100;

    public int TwinLibraryOpacityPercent { get; set => field = Math.Clamp(value, 20, 100); } = 100;



    // The settings window's top left corner.
    public Point? SettingsWindowPosition { get; set; }

    // A curve per party member in the metric graphs, and the other members' deaths marked as well as the player's.
    public bool FightGraphsShowMembers { get; set; }

    public bool FightGraphsShowOtherDeaths { get; set; }

    // The curves drawn as an average of the seconds around each (less spiky); the hover keeps each second's own values.
    public bool FightGraphsSmoothCurves { get; set; }

    // The overview's amounts (DPS, HPS, damage taken, UHS) on one scale in thousands instead of each to its own peak (100 %).
    public bool FightGraphsOverviewThousands { get; set; }

    // The overview marks the other members' deaths too, not only the user's (FightGraphsShowOtherDeaths: the metric graphs).
    public bool FightGraphsOverviewOtherDeaths { get; set; }

    // The folded frame's title line names the metrics the shown pull set new personal bests in.
    public bool FightGraphsNewBestsInTitle { get; set; } = true;

    // The overview above the metric graphs, and the metrics it leaves out (FightMetric names).
    public bool FightGraphsShowOverview { get; set; } = true;

    public List<string> FightGraphsOverviewHidden { get; set => field = value ?? []; } = [];

    // Curves the metric graphs leave out (You, Party, Ping) and the graphs folded away (FightMetric names).
    public List<string> FightGraphsHiddenCurves { get; set => field = value ?? []; } = [];

    public List<string> FightGraphsFolded { get; set => field = value ?? []; } = [];

    // Party members whose curves the user hid, by server and name ("2304:Name"), as their ids change with every map.
    // ponytail: grows only with members hidden by hand; trim to the newest few hundred if it ever matters.
    public List<string> FightGraphsHiddenMembers { get; set => field = value ?? []; } = [];

    // The comparison's "Equal time scale": a second as wide in every graph.
    public bool FightGraphsCompareEqualTime { get; set; }

    // The overlay's frames that take clicks while the game has focus (SettingsFlyoutViewModel.ClickableFrames); the others
    // let the mouse through until the overlay has focus. The twin library and the playback always took clicks, the meter
    // did in its old interactive mode; the rotation explorer and the player history do from their start, like the twin library.
    public List<string> ClickableWithoutFocus { get; set => field = value ?? []; } = ["TwinLibrary", "Playback", "Meter", "RotationExplorer", "PlayerHistory"];

    // The meter came into ClickableWithoutFocus on, in build 74: settings saved before don't have it there and get it once.
    public bool MeterClickableAdded { get; set; }

    // The frames whose title line takes clicks while the game has focus, also when they aren't clickable without focus (a
    // click there gives the overlay focus): the meter's at first, as before this setting.
    public List<string> TitleClickable { get; set => field = value ?? []; } = ["Meter"];

    public int UiScalePercent { get; set => field = Math.Clamp(value, 50, 200); } = 100;

    // The overlay's font, one of those installed in Windows by its name; null: its own, Segoe UI (AppFont).
    public string? Font { get; set; }

    // The size of every text, apart from the scales; 100: as the overlay is made.
    public int FontSizePercent { get; set => field = Math.Clamp(value, 50, 100); } = 100;

    public int OverlayOpacityPercent { get; set => field = Math.Clamp(value, 20, 100); } = 60;

    public int DetailOpacityPercent { get; set => field = Math.Clamp(value, 20, 100); } = 60;

    // Updates from the overlay's release page: off, only "Update now"; on, a check and download at every start and the
    // install when the overlay closes.
    public bool UpdateAutomatically { get; set; }

    // Digital twins: on, party members are looked up on the game's official character website as they show up in the meter.
    public bool LookUpDigitalTwins { get; set; }

    // The twin library's "Update myself on overlay start": each character the player plays looked up once each time the
    // overlay starts, as soon as the game names it (see MainViewModel.LookUpMyselfOnce).
    public bool UpdateMyselfOnStart { get; set; }

    // "Use last battle's skill levels": a twin's skills at the levels the game sent in the player's last boss fight (the
    // details' tab: in the fight shown there), the website's for the rest (see SeenSkillLevels and DigitalTwinSheet for the
    // stigmas). On at first.
    public bool UseSeenSkillLevels { get; set; } = true;

    // The pause before each call to the official character website (Settings → Digital twin library), in 0.1 s steps; a
    // shorter one risks a block by the website.
    public double TwinLookupPauseSeconds { get; set => field = Math.Clamp(Math.Round(value, 1), 0.5, 10); } = 0.7;

    // The player's character from the last time the game named it (0x3336, or a packet naming the id that a claim by id
    // alone, 0x4a36 or 0x0138, points at), so an overlay started in the middle of a session knows the player (see
    // RuntimeMetadataRegistry.RememberLocalPlayerIdentity).
    public int? LocalPlayerServerId { get; set; }

    public string? LocalPlayerNickname { get; set; }

    public string? Language { get; set; }

    public uint? BattleResetHotkeyModifiers { get; set; }

    public uint? BattleResetHotkeyVirtualKey { get; set; }

    public uint? OverlayInteractionHotkeyModifiers { get; set; }

    public uint? OverlayInteractionHotkeyVirtualKey { get; set; }

    public uint? MinimizeAllHotkeyModifiers { get; set; }

    public uint? MinimizeAllHotkeyVirtualKey { get; set; }

    public uint? SaveSceneHotkeyModifiers { get; set; }

    public uint? SaveSceneHotkeyVirtualKey { get; set; }

    // Saved layouts of the frames (Settings → Scenes), in their order. NextSceneId only goes up, so a deleted scene's id
    // (its shortcut's, a workflow's) never comes back for a new one.
    public List<FrameScene> Scenes { get; set => field = value?.OfType<FrameScene>().ToList() ?? []; } = [];

    public int NextSceneId { get; set => field = Math.Max(1, value); } = 1;

    // The group frame's loot bag: whether it warns while the player's share of a boss stays under what its loot needs, and
    // that share in percent (0.5 steps).
    public bool BossParticipationWarning { get; set; } = true;

    public double BossParticipationPercent { get; set => field = Math.Clamp(Math.Round(value * 2) / 2, 0.5, 10); } = 3.5;

    // The tutorial ran to its end once: the meter's "?" goes (Settings → General starts it again).
    public bool TutorialDone { get; set; }

    // The frames as they were when the tutorial started, kept until it ends: should the overlay close mid-tour, the next
    // start puts them back.
    public FrameScene? TutorialRestore { get; set; }

    // And which frames were folded then (a frame that was off keeps its fold for when it's on again).
    public List<string>? TutorialRestoreMinimized { get; set; }

    // When something happens in game, a scene (Settings → Workflows), in their order.
    public List<SceneWorkflow> Workflows { get; set => field = value?.OfType<SceneWorkflow>().ToList() ?? []; } = [];

    public Point? MainWindowPosition { get; set; }

    // The meter folded to its title (a click on the title or its eye); for versions before MinimizedFrames, which has it too.
    public bool MeterFolded { get; set; }

    // The frames minimized with their eye, down to their name and the eye (see SettingsFlyoutViewModel.Frames).
    public List<string> MinimizedFrames { get; set => field = value ?? []; } = [];

    // The Hidden Cube finder's own frame; null in settings from before it had one, when the group frame's choice decides.
    public bool? HiddenCubesEnabled { get; set; }

    public bool? HiddenCubesSound { get; set; }

    // The sound a new cube plays: which (the blip at first; null is the chime, as for the boss alert, written as null too:
    // left out, it would read back as the blip) and how loud (null in settings from before it had its own volume: it played
    // at the boss alert's then).
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? HiddenCubesSoundName { get; set; } = AlertSounds.BlipName;

    public int? HiddenCubesVolumePercent { get; set => field = value is { } percent ? Math.Clamp(percent, 0, 200) : null; }

    // A new Large Hidden Cube's own sound: on or off, which (the triple blip at first; null the chime, written as null too)
    // and how loud. On or off is null until switched itself, how loud in settings from before it had one: the cube's decide
    // then.
    public bool? HiddenCubesLargeSound { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? HiddenCubesLargeSoundName { get; set; } = AlertSounds.BlipTripleName;

    public int? HiddenCubesLargeVolumePercent { get; set => field = value is { } percent ? Math.Clamp(percent, 0, 200) : null; }

    public Point? HiddenCubesPosition { get; set; }

    public int HiddenCubesScalePercent { get; set => field = Math.Clamp(value, 50, 200); } = 100;

    public int HiddenCubesOpacityPercent { get; set => field = Math.Clamp(value, 20, 100); } = 100;

    // The pet farming frame, off at first: its top left corner, size and opacity, where each line's arrow and distance go,
    // and its sound: on at first, which (the pling at first; null is the chime, as for the boss alert) and how loud.
    public bool PetFarmingEnabled { get; set; }

    public Point? PetFarmingPosition { get; set; }

    public int PetFarmingScalePercent { get; set => field = Math.Clamp(value, 50, 200); } = 100;

    public int PetFarmingOpacityPercent { get; set => field = Math.Clamp(value, 20, 100); } = 100;

    public GroupFrameSide PetFarmingArrowSide { get; set; }

    public GroupFrameSide PetFarmingDistanceSide { get; set; }

    // Off at first (build 104); a settings file keeps what it was saved with.
    public bool PetFarmingSoundEnabled { get; set; }

    // Written as null too (the chime): left out, it would read back as the pling.
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? PetFarmingSound { get; set; } = AlertSounds.PlingName;

    public int PetFarmingVolumePercent { get; set => field = Math.Clamp(value, 0, 200); } = 100;

    // How many pets it lists at most, those whose points came last (the map frame's rings only theirs).
    public int PetFarmingTrackedPets { get; set => field = Math.Clamp(value, 1, 16); } = 16;

    // How long a pet stays listed after its last point, in minutes (the map frame's rings with it).
    public int PetFarmingListedMinutes { get; set => field = Math.Clamp(value, 1, 60); } = 5;

    // The map frame over the game's minimap, off at first: its top left corner, its body's size (the corner grip; at first
    // the small minimap's map area), how many metres its width spans (its zoom) and its stretch left-right and up-down on
    // top of that (all three set while calibrating), what it shows and its opacity.
    public bool MapEnabled { get; set; }

    public Point? MapPosition { get; set; }

    public int MapWidth { get; set => field = Math.Clamp(value, 80, 2000); } = 350;

    public int MapHeight { get; set => field = Math.Clamp(value, 80, 2000); } = 233;

    public int MapMetersAcross { get; set => field = Math.Clamp(value, 50, 1500); } = 299;

    // The zoom in dungeons (WorkflowTriggerTracker.IsDungeon; the user's report, 20 Dec 2026): their minimap shows about
    // 200 m across at its farthest zoom, the open world's 299 m (MinimapFit), so at 299 m a dungeon's marks sat at two
    // thirds of their distance. MapMetersAcross stays the zoom everywhere else; the map frame switches as you enter or
    // leave a dungeon. 200 at first, also in a settings file from before it.
    public int MapDungeonMetersAcross { get; set => field = Math.Clamp(value, 50, 1500); } = 200;

    public int MapStretchXPercent { get; set => field = Math.Clamp(value, 50, 150); } = 100;

    public int MapStretchYPercent { get; set => field = Math.Clamp(value, 50, 150); } = 100;

    public bool MapShowPets { get; set; } = true;

    // How wide the line of the pets' creatures' gold rings is, 1-10 px: 2 at first, as before (build 115; build 111's size
    // across is no longer read).
    public int MapPetRingWidth { get; set => field = Math.Clamp(value, 1, 10); } = 2;

    public bool MapShowCubes { get; set; } = true;

    // The floor's squares at Ludra's Trial, the safe one in green (MapViewModel.Squares).
    public bool MapShowSafeSquare { get; set; } = true;

    // The players in sight as their class icons (Players in sight's): enemies and your party and force shown, allies hidden
    // at first; your legion's green rings shown, and the green and blue rings 1-8 px wide, 2 at first (as before build 111's
    // slider); the icons 22 px.
    public bool MapShowEnemies { get; set; } = true;

    public bool MapShowAllies { get; set; }

    public bool MapShowGroup { get; set; } = true;

    // Your party drawn by HP on the map, the lowest on top (the user's wish, 16 Dec 2026): Auto at first, on while your
    // character is a Cleric (SettingsFlyoutViewModel.MapOrdersPartyByHp); and below which share of their HP a party member's
    // ring is red, 0-95 %, 50 at first, 0 none.
    public AggroColumnMode MapPartyByHp { get; set; }

    public int MapLowHpPercent { get; set => field = Math.Clamp(value, 0, 95); } = 50;

    public bool MapShowLegion { get; set; } = true;

    public int MapRingWidth { get; set => field = Math.Clamp(value, 1, 8); } = 2;

    // Players shown: how many players the map draws at most, 5-300, 50 at first (MapViewModel.Order says who).
    public int MapMaxPlayers { get; set => field = Math.Clamp(value, 5, 300); } = 50;

    public int MapPlayerIconSize { get; set => field = Math.Clamp(value, 12, 40); } = 22;

    // The Hidden Cubes' diamonds corner to corner (a Large one's 1.4 times that) and the arrows up and down beside cubes and
    // players, each so many px wide, 12 at first.
    public int MapCubeIconSize { get; set => field = Math.Clamp(value, 8, 40); } = 12;

    public int MapArrowSize { get; set => field = Math.Clamp(value, 8, 32); } = 12;

    // Each player's rank in short on their icon, hidden at first, and where: below it at first (any other value too).
    public bool MapShowRanks { get; set; }

    public MapRankPlacement MapRankPlacement { get; set => field = value is >= MapRankPlacement.Below and <= MapRankPlacement.OnTop ? value : MapRankPlacement.Below; }

    public int MapOpacityPercent { get; set => field = Math.Clamp(value, 20, 100); } = 100;

    // Map frame rate: how often the map is drawn anew at most, 10-60 a second, 10 at first (MapViewModel).
    public int MapFramesPerSecond { get; set => field = Math.Clamp(value, 10, 60); } = 10;

    // Use momentum (Settings → Map and → General, one setting), off at first: your own position moves on between the game's
    // updates (PlayerPositions.Momentum, OwnHeading). Off, only the positions of yours the game sent show.
    public bool UseMomentum { get; set; }

    // Smooth position updates (Settings → Map and → General, one setting), on at first: your position glides to each update
    // instead of jumping, on the map and in every distance (OwnHeading); only with Use momentum on.
    public bool SmoothPositionUpdates { get; set; } = true;

    // Smooth player movement (Settings → Map and → General, one setting), on at first, whatever Use momentum is: the other
    // players in sight move on between their positions by the speeds the game sends (PlayerPositions.SmoothPlayerMovement).
    // Off, only the positions the game sent show.
    public bool SmoothPlayerMovement { get; set; } = true;

    // The PvP death recap, off at first: its top left corner, size and opacity, which damage it counts, how many players it
    // lists and how many skills each, and how long it stays after you respawn.
    public bool PvpRecapEnabled { get; set; }

    public Point? PvpRecapPosition { get; set; }

    public int PvpRecapScalePercent { get; set => field = Math.Clamp(value, 50, 200); } = 100;

    public int PvpRecapOpacityPercent { get; set => field = Math.Clamp(value, 20, 100); } = 100;

    // The damage of the last 10, 20, 30 or 60 s before the death; 0 (anything else too): since the HP was last full.
    public int PvpRecapWindowSeconds { get; set => field = value is 10 or 20 or 30 or 60 ? value : 0; }

    public int PvpRecapPlayers { get; set => field = Math.Clamp(value, 1, 5); } = 3;

    public int PvpRecapSkills { get; set => field = Math.Clamp(value, 1, 10); } = 5;

    public int PvpRecapAfterRespawnSeconds { get; set => field = Math.Clamp(value, 10, 60); } = 30;

    // Players in sight, off at first: its top left corner, size and opacity, how many enemies (1-30) and allies (0-30: their
    // section hides) it lists, your party and force left out, the direction arrows, and the column it goes by and whether
    // that's turned round (rank, the highest first, at first). Its damage counted is the PvP death recap's.
    public bool PlayerListEnabled { get; set; }

    public Point? PlayerListPosition { get; set; }

    public int PlayerListScalePercent { get; set => field = Math.Clamp(value, 50, 200); } = 100;

    public int PlayerListOpacityPercent { get; set => field = Math.Clamp(value, 20, 100); } = 100;

    public int PlayerListMaxEnemies { get; set => field = Math.Clamp(value, 1, 30); } = 10;

    public int PlayerListMaxAllies { get; set => field = Math.Clamp(value, 0, 30); } = 5;

    public bool PlayerListHideGroup { get; set; } = true;

    public bool PlayerListShowArrows { get; set; }

    // ponytail: stored under its own name since build 109, so the Distance that build 108's test install saved as its
    // default then doesn't hide the new default; 108 never left that PC, so no one else has the old name.
    [JsonPropertyName("PlayerListSortColumn")]
    public PlayerListSort PlayerListSort { get; set; } = PlayerListSort.Rank;

    public bool PlayerListSortReversed { get; set; }

    // Its high-rank alert: on at first, from which Abyss rank grade (4 General, 5 5★ Officer, 7 3★ Officer at first, 9
    // 1★ Officer, 19 every enemy; anything else reads as 7), which sound (the sonar at first; null is the chime, written as
    // null too: left out, it would read back as the sonar) and how loud. Its stealth note alike, the knock at first.
    public bool PlayerListAlert { get; set; } = true;

    public int PlayerListAlertRank { get; set => field = value is 4 or 5 or 7 or 9 or 19 ? value : 7; } = 7;

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? PlayerListAlertSoundName { get; set; } = AlertSounds.SonarName;

    public int PlayerListAlertVolumePercent { get; set => field = Math.Clamp(value, 0, 200); } = 100;

    public bool PlayerListStealthNote { get; set; } = true;

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? PlayerListStealthSoundName { get; set; } = AlertSounds.KnockName;

    public int PlayerListStealthVolumePercent { get; set => field = Math.Clamp(value, 0, 200); } = 100;

    // The MVP frame (build 118), off at first: its top left corner, size and opacity, and the players' pictures from the
    // official website (on at first).
    public bool MvpEnabled { get; set; }

    public Point? MvpPosition { get; set; }

    public int MvpScalePercent { get; set => field = Math.Clamp(value, 50, 200); } = 100;

    public int MvpOpacityPercent { get; set => field = Math.Clamp(value, 20, 100); } = 100;

    public bool MvpPictures { get; set; } = true;

    // The player history window's top left corner, and the player recap frame (build 128), off at first, with its own.
    public Point? PlayerHistoryPosition { get; set; }

    // The player history came into ClickableWithoutFocus on, like the twin library: settings saved before get it once.
    public bool PlayerHistoryClickableAdded { get; set; }

    // The history's list: the column it goes by (a click on its heading) and whether that's turned round, last played the
    // newest first at first; and both windows' size and opacity, 100 % at first (the user's wishes, 16 Dec 2026).
    public PlayerHistorySort PlayerHistorySort { get; set; } = PlayerHistorySort.LastPlayed;

    public bool PlayerHistorySortReversed { get; set; }

    public int PlayerHistoryScalePercent { get; set => field = Math.Clamp(value, 50, 200); } = 100;

    public int PlayerHistoryOpacityPercent { get; set => field = Math.Clamp(value, 20, 100); } = 100;

    public bool PlayerRecapEnabled { get; set; }

    public Point? PlayerRecapPosition { get; set; }

    public int PlayerRecapScalePercent { get; set => field = Math.Clamp(value, 50, 200); } = 100;

    public int PlayerRecapOpacityPercent { get; set => field = Math.Clamp(value, 20, 100); } = 100;

    // Whom the player recap lists besides your party: your force's other players, and those asking to join your group finder
    // listing; each shown at first, also in a settings file from before them. Hidden, the recap leaves them out; the history
    // keeps everyone as before (the user's wish, 17 Dec 2026).
    public bool PlayerRecapShowsForceMembers { get; set; } = true;

    public bool PlayerRecapShowsJoinRequests { get; set; } = true;

    // The centre line (build 146, the user's wish of 21 Dec 2026; CenterLineWindow), off at first, also in a settings file
    // from before it.
    public bool CenterLineShown { get; set; }

    // The frame for Ludra's Trial (build 153, the user's wish of 28 Dec 2026; LudraTrialWindow), off at first, also in a
    // settings file from before it: its top left corner, the size of its floor (as wide as tall) and its opacity.
    public bool LudraTrialEnabled { get; set; }

    public Point? LudraTrialPosition { get; set; }

    public int LudraTrialSize { get; set => field = Math.Clamp(value, 100, 1000); } = 300;

    public int LudraTrialOpacityPercent { get; set => field = Math.Clamp(value, 20, 100); } = 100;

    // The frame "Next mechanic" (build 154, the user's wish of 28 Dec 2026; NextMechanicWindow), off at first, also in a
    // settings file from before it: its top left corner, its size and its opacity.
    public bool NextMechanicEnabled { get; set; }

    // Whether it also tells what comes next, worked out from the fights it knows, or only what the server tells (build 155,
    // the user's wish of 28 Dec 2026); on at first, also in a settings file from before it.
    public bool NextMechanicForecast { get; set; } = true;

    // Whether it shows of an attack only what to do about it, not its name (build 157, the user's wish of 28 Dec 2026); off at
    // first.
    public bool NextMechanicToDoOnly { get; set; }

    public Point? NextMechanicPosition { get; set; }

    public int NextMechanicScalePercent { get; set => field = Math.Clamp(value, 50, 200); } = 100;

    public int NextMechanicOpacityPercent { get; set => field = Math.Clamp(value, 20, 100); } = 100;

    // The bosses' attacks in that frame (build 156, the user's wish of 28 Dec 2026), changed by BossMechanics only: names of
    // the player's own and their ticks, whether the frame shows an attack, each by its number; one without goes by what the
    // overlay comes with. And the attacks met that it doesn't come with, by boss, in the order met.
    public Dictionary<int, string> BossAttackNames { get; set => field = value ?? []; } = [];

    public Dictionary<int, bool> BossAttacksShown { get; set => field = value ?? []; } = [];

    public List<BossMet> BossesMet { get; set => field = value?.OfType<BossMet>().ToList() ?? []; } = [];

    // The frame "World bosses" (build 159, the user's wish of 30 Dec 2026; WorldBossesWindow), off at first, also in a settings
    // file from before it: its top left corner, size and opacity, how many minutes before a boss comes its notice begins, and
    // the notice's sound: on at first (no boss is ticked at first), which (the dirty sonar at first; null is the chime, as for
    // the boss alert) and how loud.
    public bool WorldBossesEnabled { get; set; }

    public Point? WorldBossesPosition { get; set; }

    public int WorldBossesScalePercent { get; set => field = Math.Clamp(value, 50, 200); } = 100;

    public int WorldBossesOpacityPercent { get; set => field = Math.Clamp(value, 20, 100); } = 100;

    public int WorldBossesMinutes { get; set => field = Math.Clamp(value, 1, 60); } = 5;

    public bool WorldBossesSoundEnabled { get; set; } = true;

    // Written as null too (the chime): left out, it would read back as the sonar.
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? WorldBossesSound { get; set; } = AlertSounds.SonarDirtyName;

    public int WorldBossesVolumePercent { get; set => field = Math.Clamp(value, 0, 200); } = 100;

    // Its second reminder (build 161, the user's wish of 31 Dec 2026), on at first: how many minutes before a boss comes, which sound
    // (the clean sonar at first, null the chime) and how loud. And its map of your side's bosses, so many px wide and high: with the
    // game's own map at first (Auto), always (Show) or never (Hide).
    public bool WorldBossesSecondEnabled { get; set; } = true;

    public int WorldBossesSecondMinutes { get; set => field = Math.Clamp(value, 1, 60); } = 1;

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? WorldBossesSecondSound { get; set; } = AlertSounds.SonarName;

    public int WorldBossesSecondVolumePercent { get; set => field = Math.Clamp(value, 0, 200); } = 100;

    public AggroColumnMode WorldBossesMap { get; set; }

    public int WorldBossesMapSize { get; set => field = Math.Clamp(value, 200, 800); } = 320;

    // Whether it shows the next three to come on your side's home map all the time, ticked or not, on the map with their numbers
    // (build 162, the user's wish of 31 Dec 2026).
    public bool WorldBossesNextThree { get; set; } = true;

    // The frames "Battle royale" and "Leader board" (build 160, the user's wishes of 30 Dec 2026; BattleRoyaleWindow), both off at
    // first, also in a settings file from before them: each one's top left corner, size and opacity, and how many players the
    // leader board lists.
    public bool BattleRoyaleEnabled { get; set; }

    public Point? BattleRoyalePosition { get; set; }

    public int BattleRoyaleScalePercent { get; set => field = Math.Clamp(value, 50, 200); } = 100;

    public int BattleRoyaleOpacityPercent { get; set => field = Math.Clamp(value, 20, 100); } = 100;

    public bool LeaderBoardEnabled { get; set; }

    public Point? LeaderBoardPosition { get; set; }

    public int LeaderBoardScalePercent { get; set => field = Math.Clamp(value, 50, 200); } = 100;

    public int LeaderBoardOpacityPercent { get; set => field = Math.Clamp(value, 20, 100); } = 100;

    public int LeaderBoardRows { get; set => field = Math.Clamp(value, 1, 30); } = 10;

    // Changed by WorldBossesViewModel only: the bosses ticked for a notice and those ticked to always show, by their NPC codes;
    // what the game last told of each map's bosses, and of the next artifact siege in the lower and the Middle Abyss (epoch ms
    // by the server's clock, 0: nothing yet).
    public List<int> WorldBossesNotified { get; set => field = value ?? []; } = [];

    public List<int> WorldBossesAlways { get; set => field = value ?? []; } = [];

    public List<WorldBossReport> WorldBossReports { get; set => field = value?.Where(static report => report?.Bosses is not null).ToList() ?? []; } = [];

    public long LowerAbyssSiege { get; set; }

    public long MiddleAbyssSiege { get; set; }

    // A boss's review (build 158, the user's wish of 29 Dec 2026), as the last choice made in one: the players down the side
    // instead of the attacks, how its cells are coloured, and by the damage instead of the deaths.
    public bool BossReviewPlayersDown { get; set; }

    public BossReviewColours BossReviewColours { get; set => field = Enum.IsDefined(value) ? value : BossReviewColours.MaxPerPlayer; }

    public bool BossReviewByDamage { get; set; }

    // The rotation explorer's window: its top left corner, its body's size (the corner grip), its scale and opacity.
    public Point? RotationExplorerPosition { get; set; }

    public int RotationExplorerWidth { get; set => field = Math.Max(840, value); } = 1180;

    public int RotationExplorerHeight { get; set => field = Math.Max(420, value); } = 640;

    public int RotationExplorerScalePercent { get; set => field = Math.Clamp(value, 50, 200); } = 100;

    public int RotationExplorerOpacityPercent { get; set => field = Math.Clamp(value, 20, 100); } = 100;

    // It came into ClickableWithoutFocus on (build 86): settings saved before get it once.
    public bool RotationExplorerClickableAdded { get; set; }

    // Its plane: the skip badges as a share of the visits instead of the counts, and the marks where your buffs and the
    // target's debuffs start and end on each path; all off at first.
    public bool RotationExplorerLeftOutAsPercent { get; set; }

    public bool RotationExplorerBuffStarts { get; set; }

    public bool RotationExplorerBuffEnds { get; set; }

    public bool RotationExplorerDebuffStarts { get; set; }

    public bool RotationExplorerDebuffEnds { get; set; }

    // The features switched off at the top of their settings tabs, by their frames' keys (build 138, the user's wish, 18 Dec
    // 2026): one switched off shows nowhere, not by a scene either, and does no work in the background. The map's switch and
    // the direction arrows have Auto too: on while your character is a Cleric or a Chanter (the last one seen until the game
    // names it, LastPlayerClass). The initializers are what a settings file from before reads as, everything on as before; a
    // new install gets SettingsService.NewInstall.
    public List<string> DisabledFeatures { get; set => field = value ?? []; } = [];

    public AggroColumnMode MapFeature { get; set; } = AggroColumnMode.Show;

    public AggroColumnMode DirectionArrows { get; set; } = AggroColumnMode.Show;

    public CharacterClass? LastPlayerClass { get; set; }
}
