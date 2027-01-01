using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Threading;
using Cloris.Aion2Flow.Capture;
using Cloris.Aion2Flow.Capture.Diagnostics;
using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.Collections;
using Cloris.Aion2Flow.Controls;
using Cloris.Aion2Flow.Presentation;
using Cloris.Aion2Flow.SceneRuntime.Archive;
using Cloris.Aion2Flow.SceneRuntime.Combat;
using Cloris.Aion2Flow.SceneRuntime.Identity;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.SceneRuntime.Playback;
using Cloris.Aion2Flow.SceneRuntime.Projection;
using Cloris.Aion2Flow.SceneRuntime.Stores;
using Cloris.Aion2Flow.SceneRuntime.Twins;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Logging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Cloris.Aion2Flow.ViewModels;

public sealed partial class MainViewModel : FrameBatchedObservableObject, IAsyncDisposable
{
    internal static readonly TimeSpan LiveProjectionInterval = TimeSpan.FromMilliseconds(40);
    internal static readonly TimeSpan CaptureIndicatorRefreshInterval = TimeSpan.FromSeconds(1);
    private static readonly BossDamageContribution[] EmptyBossDamageContributions = [];
    private static readonly IBrush BossRemainingHpBrush = new ImmutableSolidColorBrush(Color.FromArgb(0xF0, 0xDF, 0x21, 0x4A));
    private static readonly IBrush BossStaggerBrush = new ImmutableSolidColorBrush(Color.FromArgb(0xF0, 0xE8, 0xB0, 0x4A));

    private const string IndicatorIdleColor = "#6F7A8A";
    private const string IndicatorOkColor = "#6FD38A";
    private const string IndicatorWarnColor = "#F3C969";
    private const string IndicatorErrorColor = "#F07C82";
    private const int GoodLatencyUpperBoundMilliseconds = 100;
    private const int WarningLatencyUpperBoundMilliseconds = 200;
    private const double BarColorMinSaturation = 0.52d;
    private const double BarColorSaturationRange = 0.16d;
    private const double BarColorMinLightness = 0.52d;
    private const double BarColorLightnessRange = 0.12d;
    // The bar is the row's background, behind its text (white, and the metrics' own light colours): each player's colour
    // at this luminance (WCAG's), so every row reads alike, the palest coloured values at about 4.5:1.
    private const double BarLuminance = 0.065d;
    private const int BarHueGap = 40;
    private const int BarHueRingSize = 360 / BarHueGap;

    private readonly WinDivertCaptureService _captureService;
    private readonly ProcessPortDiscoveryService _processPortDiscoveryService;
    private readonly LanguageService _languageService;
    private readonly GameResourceService _gameResourceService;
    private readonly EncounterArchiveService _encounterArchiveService;
    private readonly CombatantDetailsFlyoutViewModel _combatantDetails;
    private readonly UiFrameBatchService _frameBatchService;

    private SceneCombatSnapshot _latestLiveSnapshot = new();
    private SceneCombatSnapshot _displayedSnapshot = new();
    private SceneReadModelFrame _latestLiveFrame = new();
    private SceneCombatSnapshot? _displayContextSnapshot;
    private ArchivedEncounterRecord? _displayContextArchivedRecord;
    private readonly Dictionary<int, IBrush> _combatantBarBrushes = [];
    private readonly List<BossFocusDisplayGroup> _bossFocusDisplayGroups = [];
    private readonly List<BossFocusDisplayGroup> _bossFocusDisplayCandidates = [];
    private readonly List<SceneBossFocusSnapshot> _frozenBossFocusSnapshots = [];
    private readonly List<BossDamageContribution> _frozenBossDamageContributions = [];
    private readonly List<BossFocusDisplayGroup> _killedBossShareGroups = [];
    private readonly List<SceneBossFocusSnapshot> _archivedBossFocusSnapshots = [];
    private readonly List<BossDamageContribution> _archivedBossDamageContributions = [];
    // The main table's parties (Settings → DPS meter: Party numbers, Group rows by party, Add party sum rows), a count that
    // moves whenever a row's block or Counted does, or its combat power or gear score (the earlier pulls fill again with
    // it), and each row's facts while they're worked out (ResolvePartyGroups).
    private readonly PartyRows _meterParty;
    private int _partyVersion;
    private readonly List<(byte Number, bool IsYou, PlayerGroupRelation Relation, bool Counted)> _partyFacts = [];
    private Guid _bossFightListEncounterId;
    private int _currentBossFightIndex = -1;
    // A row of a boss fight section opens the detail of that fight (by its index in the encounter) instead of the
    // whole encounter.
    private int _detailFightIndex = -1;
    // The details flyout and what its tabs worked out; each frame of Open details in own frame has a panel of its own.
    private readonly DetailsPanel _flyoutPanel;
    private readonly List<DetailsPanel> _popOuts = [];
    private readonly List<BossReviewViewModel> _reviews = [];
    // The Time alive and DPS alive columns (RefreshTimeAliveColumn): everyone's dead stretches in the entry the meter shows, which its rows
    // and its boss fights' share; that entry (its id, and the history entry or null live), when its last read started, the
    // read under way, and a count of the reads that came in (a boss fight of the list fills again with each).
    private AllDeadStretches? _timeAliveRead;
    private (Guid Encounter, ArchivedEncounterRecord? Record)? _timeAliveShown;
    private long _timeAliveReadAt;
    private Task? _timeAliveTask;
    private CancellationTokenSource? _timeAliveCancellation;
    private int _timeAliveVersion;
    // Digital twins (null in tests without them).
    private readonly DigitalTwinService? _digitalTwins;
    private readonly BestRunRecorder? _bestRuns;
    // The MVP frame's (null in tests without it).
    private readonly MvpViewModel? _mvp;
    // The player history's runs (null in tests without it).
    private readonly PlayerHistoryRecorder? _playerHistory;
    // The live frames as the workflows' triggers (Settings → Workflows).
    private readonly WorkflowTriggerTracker _workflowTriggers = new();
    private readonly List<Cloris.Aion2Flow.Services.Settings.WorkflowTrigger> _firedWorkflows = [];
    private Guid _detailFightEncounterId;
    private SceneBossFight? _detailFightShown;
    private CombatDetailDelta _detailFightDelta = new();
    private long _detailFightBuiltAt;
    private bool _selectingCombatantRow;
    private int _displayContextVersion;
    private int _displayContextBuiltVersion = -1;
    private long _displayContextMetadataRevision = -1;
    private RuntimeMetadataRegistry? _displayContextMetadataRegistry;
    private bool _displayContextIsArchived;
    private SceneDisplayContext? _displayContext;
    // The live context stayed for a snapshot with the same players (UpdateDisplayContext); its flush looks the names up
    // again only if the registry or the language moved meanwhile (OnPropertyChanged).
    private bool _displayContextKept;
    // The language the context was built in. SetLanguage reloads the game data at once, while _displayContextVersion
    // follows only in the posts of OnLanguageChanged and OnResourcesChanged (Default priority), after the next render
    // tick and its refresh.
    private System.Globalization.CultureInfo? _displayContextCulture;
    private Guid _barBrushEncounterId;
    private uint _barBrushSeed;
    private int _barBrushBaseHue;
    private int _nextBarHueIndex;
    private Guid _frozenBossFocusEncounterId;
    private long _lastLiveProjectionPollTimestampTicks = long.MinValue;
    private long _lastCaptureIndicatorRefreshTimestampTicks = long.MinValue;
    private volatile bool _suppressRefresh;
    private bool _isDisposed;
    private readonly CancellationTokenSource _frameRateStop = new();
    private PeriodicTimer? _frameRateTimer;

    public LocalizationService Localization { get; }
    public CombatantDetailsFlyoutViewModel CombatantDetails => _combatantDetails;
    public SettingsFlyoutViewModel SettingsFlyout { get; }
    public CombatantColumnLayoutViewModel CombatantColumns { get; }
    public BossFightViewModel CurrentBossFight { get; }
    public KeyedObservableCollection<int, BossFightViewModel> BossFights { get; } = new(x => x.Key);

    // The list of the map's other boss fights under the table shows: it has one, and it isn't hidden (HidesBossFightList).
    public bool HasBossFights
    {
        get;
        private set => SetFrameProperty(ref field, value);
    }

    // Settings → DPS meter → Dungeon overview hidden (the user's wish, 17 Dec 2026): the meter of an All fights scene leaves
    // out the table, its boss fight section showing the fight going on or the latest pull (RefreshBossFights); the list below
    // has a setting of its own since build 136 (HidesBossFightList). A history entry too since build 137, its boss fight in
    // the table's place; one without a boss fight keeps its table, as does the tour's example entry. With Boss battles only
    // the table is the boss fight. Set with each snapshot shown.
    public bool HidesDungeonOverview
    {
        get;
        private set => SetFrameProperty(ref field, value);
    }

    // Settings → DPS meter → Boss fight list hidden (the user's wish, 17 Dec 2026): the meter leaves out the list, in either
    // scene kind (with Boss battles only it holds the pull's other boss fights, with the Target status bar off the pull too);
    // BossFights is filled as ever. A history entry too since build 137, but for the tour's example entry. Set with each
    // snapshot shown.
    public bool HidesBossFightList
    {
        get;
        private set => SetFrameProperty(ref field, value);
    }

    // With it hidden, no pull since the map change or the last reset: a line says so where the table was.
    public bool HasNoBossFightYet
    {
        get;
        private set => SetFrameProperty(ref field, value);
    }

    public bool IsBossFightListExpanded
    {
        get;
        private set => SetFrameProperty(ref field, value);
    }

    // "Boss fights (3)".
    public string BossFightListTitle
    {
        get;
        private set => SetFrameProperty(ref field, value);
    } = string.Empty;
    public ObservableCollection<BossFocusViewModel> BossFocuses { get; } = [];
    public KeyedObservableCollection<int, CombatantRowViewModel> Combatants { get; } = new(x => x.Id);

    // What the main table shows: its players (Combatants, which everything else reads), with each party's Sum row after its
    // last player while Add party sum rows is on and the overview's Sum row last while Add overview sum row is
    // (PartyRows.Show).
    public KeyedObservableCollection<int, CombatantRowViewModel> MeterRows => _meterParty.SumsShown ? _meterParty.List : Combatants;

    // The solo meter (the user's wish, 21 Dec 2026): your skills in place of the overview's players while ShowsSkills
    // (RefreshSkills); their heads and rows are there only then, so a table of players builds none (MainWindow.axaml).
    public SkillTable Skills { get; }

    public bool ShowsSkills
    {
        get;
        private set
        {
            if (SetFrameProperty(ref field, value))
            {
                QueueFramePropertyChanged(nameof(SkillHeads));
                QueueFramePropertyChanged(nameof(SkillRows));
            }
        }
    }

    public CombatantColumnLayoutViewModel? SkillHeads => ShowsSkills ? CombatantColumns : null;

    public KeyedObservableCollection<SkillBaseKey, SkillMeterRowViewModel>? SkillRows => ShowsSkills ? Skills.Rows : null;

    private readonly SkillCounter _skillCounter = new();
    private readonly Func<int, SkillTip?> _describeSkill;
    // When a count the live poll put off is due (FillSkills); long.MaxValue: none.
    private long _skillsDueAt = long.MaxValue;

    public ObservableCollection<EncounterHistoryItemViewModel> EncounterHistory { get; } = [];

    public SceneDisplayContext? DisplayContext
    {
        get => _displayContext;
        set => SetFrameProperty(ref _displayContext, value);
    }

    [ObservableProperty]
    public partial string Status { get; set; } = string.Empty;

    public int RoundTripTimeMilliseconds
    {
        get;
        set => SetFrameProperty(ref field, value);
    }

    // The footer's "(41)" beside the ping: what 99 % of the last two minutes' pings stayed at or below.
    public string? PingPercentileText
    {
        get;
        private set => SetFrameProperty(ref field, value);
    }

    // The last hour's pings, for the percentile and the ping graph under the footer.
    public PingHistory PingHistory { get; } = new();

    // The game's frames per second beside the ping (GameFrameRate), while they're counted: the game runs, the session was
    // allowed.
    public double FrameRate
    {
        get;
        private set => SetFrameProperty(ref field, value);
    }

    public bool HasFrameRate
    {
        get;
        private set => SetFrameProperty(ref field, value);
    }

    // The last ten minutes' frame rates, for the FPS graph under the footer.
    public PingHistory FrameRateHistory { get; } = new(keptMilliseconds: 600_000);

    // The odyle energy beside the FPS, as the game shows it ("120", "(+160)", "/840"; see OdyleEnergy).
    public bool HasOdyle
    {
        get;
        private set => SetFrameProperty(ref field, value);
    }

    public string OdyleValueText
    {
        get;
        private set => SetFrameProperty(ref field, value);
    } = string.Empty;

    public string OdyleBracketText
    {
        get;
        private set => SetFrameProperty(ref field, value);
    } = string.Empty;

    public string OdyleMaximumText { get; } = "/" + OdyleEnergy.Maximum.ToString(System.Globalization.CultureInfo.InvariantCulture);

    // Shown instead of the three above when the settings pick the rewards or the runs with premium ("7 rewards", "3.5 runs").
    public string? OdyleCountText
    {
        get;
        private set => SetFrameProperty(ref field, value);
    }

    // Everything: the energy, the rewards, the runs and the time to the next +15.
    public string OdyleToolTip
    {
        get;
        private set => SetFrameProperty(ref field, value);
    } = string.Empty;

    private (int Value, int Bracket)? _shownOdyle;
    private long _shownOdyleSecond;

    // The bottom bar's time, which its per-second values go by: that of what the bar counts (RefreshFooterTotals), a boss
    // fight's or the scene's.
    public TimeSpan EncounterDuration
    {
        get;
        set => SetFrameProperty(ref field, value);
    }

    public double TotalFilteredDamagePerSecond
    {
        get;
        private set => SetFrameProperty(ref field, value);
    }

    public double TotalUnhealedHealthSeconds
    {
        get;
        private set => SetFrameProperty(ref field, value);
    }

    // The group's damage taken while their missing HP counted (Taken*, the user's wish of 21 Dec 2026), which
    // TotalRecoveryTime divides by.
    public double TotalDamageTaken
    {
        get;
        private set => SetFrameProperty(ref field, value);
    }

    // The group's recovery time as shown (FightGraph.ShownSeconds); NaN for none ("–").
    public double TotalRecoveryTime
    {
        get;
        private set => SetFrameProperty(ref field, value);
    } = double.NaN;

    // Your row (by any of its ids) among the rows the bottom bar counts (RefreshFooterTotals: the table's or a boss fight's),
    // for your own values there (the user's wish, 21 Dec 2026; CombatantColumns.FooterColumns); a blank one ("–") while
    // you're not among them.
    public CombatantRowViewModel OwnRow
    {
        get => field ?? _noOwnRow;
        private set => SetFrameProperty(ref field, value);
    }

    private readonly CombatantRowViewModel _noOwnRow;
    // The boss fight the bottom bar counts (RefreshFooterTotals); null: the table.
    private BossFightViewModel? _footerFight;

    public Guid NumericStableWidthScopeKey
    {
        get;
        set => SetFrameProperty(ref field, value);
    }

    public uint LiveSceneMapId
    {
        get;
        set => SetFrameProperty(ref field, value);
    }

    public string DriverIndicatorColor
    {
        get;
        set => SetFrameProperty(ref field, value);
    } = IndicatorIdleColor;

    public string GamePortIndicatorColor
    {
        get;
        set => SetFrameProperty(ref field, value);
    } = IndicatorIdleColor;

    public string CaptureLockIndicatorColor
    {
        get;
        set => SetFrameProperty(ref field, value);
    } = IndicatorIdleColor;

    public string LatencyIndicatorColor
    {
        get;
        set => SetFrameProperty(ref field, value);
    } = IndicatorIdleColor;

    public string DriverIndicatorToolTip
    {
        get;
        set => SetFrameProperty(ref field, value);
    } = string.Empty;

    public string GamePortIndicatorToolTip
    {
        get;
        set => SetFrameProperty(ref field, value);
    } = string.Empty;

    public string CaptureLockIndicatorToolTip
    {
        get;
        set => SetFrameProperty(ref field, value);
    } = string.Empty;

    public string LatencyToolTip
    {
        get;
        set => SetFrameProperty(ref field, value);
    } = string.Empty;

    [ObservableProperty]
    public partial bool IsCapturing { get; set; }

    [ObservableProperty]
    public partial CombatantRowViewModel? SelectedCombatant { get; set; }

    [ObservableProperty]
    public partial EncounterHistoryItemViewModel? SelectedEncounterHistory { get; set; }

    // Only the title and the bottom bar show; capture goes on. The window keeps it in the settings.
    [ObservableProperty]
    public partial bool IsMeterFolded { get; set; }

    // How many rows each list of the meter shows at once (the table, the current pull, each open earlier pull; a party's Sum
    // row is one): as many as fit while the grip sets how tall the meter may grow, or growing upward once Visible rows don't
    // fit in the room above it (FittedRows, worked out by the meter, MainWindow.FitRows), otherwise Settings → DPS meter →
    // Visible rows.
    public int VisibleRows => FittedRows ?? SettingsFlyout.MaxVisibleCombatantRows;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(VisibleRows))]
    public partial int? FittedRows { get; set; }

    [ObservableProperty]
    public partial bool IsViewingArchivedEncounter { get; set; }

    public MainViewModel(
        WinDivertCaptureService captureService,
        ProcessPortDiscoveryService processPortDiscoveryService,
        LanguageService languageService,
        GameResourceService gameResourceService,
        EncounterArchiveService encounterArchiveService,
        CombatantDetailsFlyoutViewModel combatantDetails,
        LocalizationService localization,
        SettingsFlyoutViewModel settingsFlyout,
        UiFrameBatchService frameBatchService,
        DigitalTwinService? digitalTwins = null,
        BestRunRecorder? bestRuns = null,
        MvpViewModel? mvp = null,
        PlayerHistoryRecorder? playerHistory = null)
        : base(frameBatchService)
    {
        _digitalTwins = digitalTwins;
        _bestRuns = bestRuns;
        _mvp = mvp;
        _playerHistory = playerHistory;
        _captureService = captureService;
        _processPortDiscoveryService = processPortDiscoveryService;
        _languageService = languageService;
        _gameResourceService = gameResourceService;
        _encounterArchiveService = encounterArchiveService;
        _combatantDetails = combatantDetails;
        _frameBatchService = frameBatchService;
        Localization = localization;
        SettingsFlyout = settingsFlyout;
        _flyoutPanel = new DetailsPanel(combatantDetails);
        Wire(_flyoutPanel);
        if (_digitalTwins is not null)
        {
            _digitalTwins.AutoLookup = SettingsFlyout.LookUpDigitalTwins;
            _digitalTwins.RequestGap = TimeSpan.FromSeconds(SettingsFlyout.TwinLookupPauseSeconds);
            _digitalTwins.Changed += (serverId, name) => Dispatcher.UIThread.Post(() =>
            {
                foreach (var panel in Panels)
                {
                    if (panel.TwinShown is { } shown && shown.ServerId == serverId && string.Equals(shown.Name, name.Trim(), StringComparison.OrdinalIgnoreCase))
                        RefreshDigitalTwin(panel);
                    if (_digitalTwins.Get(serverId, name).State != DigitalTwinState.Ready)
                        continue;
                    panel.View.RefreshSkillTips();
                    // The Buffs tab's hover texts take the casters' levels from their twins.
                    if (panel.View.IsBuffsSelected)
                    {
                        panel.BuffUptimeShown = default;
                        Refresh(panel);
                    }
                }
            });
        }
        if (_captureService.Scene.Kind != SettingsFlyout.SceneKind)
            _captureService.Scene.ChangeKind(SettingsFlyout.SceneKind, _captureService.Scene.SessionStarted, archiveCurrent: false);
        _captureService.Scene.SetCombatantStatisticsScope(SettingsFlyout.CombatantStatisticsScope);
        _captureService.Scene.SetTrainingDummyRules(SettingsFlyout.TrainingDummyRules);
        if (SettingsFlyout.RememberedLocalPlayer is { } localPlayer)
            _captureService.Scene.RememberLocalPlayer(localPlayer.ServerId, localPlayer.Nickname);
        CombatantColumns = new CombatantColumnLayoutViewModel(frameBatchService);
        _noOwnRow = new CombatantRowViewModel(frameBatchService, CombatantColumns, 0, null, double.NaN, double.NaN, double.NaN, double.NaN, double.NaN, double.NaN)
        {
            RecoveryTime = double.NaN, AggroShare = double.NaN, StaggerShare = double.NaN, Kills = double.NaN, LastHits = double.NaN, Credited = double.NaN, Deaths = double.NaN,
            BossShareRatio = double.NaN,
        };
        _meterParty = new PartyRows(frameBatchService, CombatantColumns);
        CurrentBossFight = new BossFightViewModel(frameBatchService, CombatantColumns, -1, SettingsFlyout.BossSectionExpanded, expanded => SettingsFlyout.BossSectionExpanded = expanded)
        {
            ShowSum = SettingsFlyout.ShowBossSumRow,
        };
        Skills = new SkillTable(frameBatchService, CombatantColumns);
        _describeSkill = DescribeSkill;
        ApplyCombatantMetricDisplaySettings();
        CombatantColumns.SetBossShareColumnVisibility(false);
        DisplayContext = CreateDisplayContext(
            _displayedSnapshot,
            SceneIdentityScope.Empty,
            _captureService.Scene.Owner.MetadataRegistry);
        _combatantDetails.DisplayContext = DisplayContext;

        _captureService.StatusChanged += OnCaptureStatusChanged;
        _captureService.RttResolved += OnRttResolved;
        _processPortDiscoveryService.Discovered += OnProcessPortChanged;
        _processPortDiscoveryService.Removed += OnProcessPortChanged;
        _languageService.LanguageChanged += OnLanguageChanged;
        _gameResourceService.ResourcesChanged += OnResourcesChanged;
        _encounterArchiveService.HistoryChanged += OnEncounterHistoryChanged;
        SettingsFlyout.PropertyChanged += OnSettingsFlyoutPropertyChanged;

        RebuildEncounterHistory();
        ApplyLocalizedUiText();
        RefreshCaptureIndicators();
    }

    public Task InitializeAsync() => StartCaptureAsync();

    private void OnRttResolved(double rtt)
    {
        // The wall clock, not the capture clock: the ping graph shows these at the time of day, and only sets them against
        // each other (the fight graphs take the pings from the journal).
        var at = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        Dispatcher.UIThread.Post(() =>
        {
            PingHistory.Add(at, rtt);
            RefreshCaptureIndicators();
        });
    }

    // The game's frame rate every so often (Settings → DPS meter → Game FPS), on the UI thread: counted while
    // the game runs (the session only then), over the time since the last value up to a moment ago, whose frames are all
    // in (GameFrameRate.DeliveryMilliseconds).
    private async Task MeasureFrameRateAsync()
    {
        using var timer = _frameRateTimer = new PeriodicTimer(TimeSpan.FromMilliseconds(SettingsFlyout.FrameRatePollMilliseconds));
        var start = 0L;
        try
        {
            while (await timer.WaitForNextTickAsync(_frameRateStop.Token))
            {
                var now = Stopwatch.GetTimestamp();
                if (!_processPortDiscoveryService.HasGameProcess)
                {
                    GameFrameRate.Stop();
                    HasFrameRate = false;
                }
                else if (!GameFrameRate.IsRunning)
                {
                    // Counted from the session's start (refused, it stays off).
                    if (GameFrameRate.Start(_processPortDiscoveryService.IsGameProcess))
                        start = now;
                }
                else if (now - GameFrameRate.DeliveryMilliseconds * Stopwatch.Frequency / 1_000 is var end && end > start)
                {
                    var rate = GameFrameRate.FramesPerSecond(start, end, HasFrameRate ? FrameRate : 0);
                    start = end;
                    // Shown from the first frame on (not a 0 while the game hasn't drawn since the session began).
                    if (rate > 0 || HasFrameRate)
                    {
                        (FrameRate, HasFrameRate) = (rate, true);
                        FrameRateHistory.Add(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - GameFrameRate.DeliveryMilliseconds, rate,
                            GameFrameRate.OnePercentLow(end - GameFrameRate.LowMilliseconds * Stopwatch.Frequency / 1_000, end));
                    }
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            _frameRateTimer = null;
            GameFrameRate.Stop();
        }
    }

    private void OnProcessPortChanged(uint processId, ushort port)
    {
        Dispatcher.UIThread.Post(RefreshCaptureIndicators);
    }

    private void OnCaptureStatusChanged(string message)
    {
        Dispatcher.UIThread.Post(() =>
        {
            Status = message;
            RefreshCaptureIndicators();
        });
    }

    private void OnLanguageChanged(object? sender, string language)
    {
        Dispatcher.UIThread.Post(() =>
        {
            _displayContextVersion++;
            RebuildEncounterHistory();
            ApplyLocalizedUiText();
            RefreshCaptureIndicators();
            RefreshDisplayedSnapshot(forceDetailRefresh: true);
            RefreshDetailsPopOuts(force: true);
        });
    }

    private void OnResourcesChanged(object? sender, string language)
    {
        Dispatcher.UIThread.Post(() =>
        {
            _displayContextVersion++;
            RebuildEncounterHistory();
            RefreshDisplayedSnapshot(forceDetailRefresh: true);
            RefreshDetailsPopOuts(force: true);
        });
    }

    private void OnEncounterHistoryChanged(object? sender, EventArgs e)
    {
        Dispatcher.UIThread.Post(() =>
        {
            RebuildEncounterHistory();
            // An archive made while a history entry is shown pushed that entry out of the history (10 at most): back to
            // live, as removing it does. Import and ShowHistoryEntry select their new entry before this runs.
            if (IsViewingArchivedEncounter && SelectedEncounterHistory is null)
                ReturnToLive();
        });
    }

    private void OnSettingsFlyoutPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(SettingsFlyoutViewModel.CombatantSortMetric) or nameof(SettingsFlyoutViewModel.CombatantSortAscending)
            or nameof(SettingsFlyoutViewModel.BarColorsByClass) or nameof(SettingsFlyoutViewModel.MeterShowPartyNumbers)
            or nameof(SettingsFlyoutViewModel.MeterGroupByParty) or nameof(SettingsFlyoutViewModel.ShowPartySumRows)
            or nameof(SettingsFlyoutViewModel.ShowOverviewSumRow)
            or nameof(SettingsFlyoutViewModel.MeterShowsDungeonOverview) or nameof(SettingsFlyoutViewModel.MeterShowsBossFightList)
            or nameof(SettingsFlyoutViewModel.AlwaysShowSoloMeter))
            Dispatcher.UIThread.Post(() => RefreshDisplayedSnapshot());
        else if (e.PropertyName == nameof(SettingsFlyoutViewModel.LookUpDigitalTwins) && _digitalTwins is not null)
        {
            _digitalTwins.AutoLookup = SettingsFlyout.LookUpDigitalTwins;
            Dispatcher.UIThread.Post(() => RefreshDisplayedSnapshot());
        }
        else if (e.PropertyName == nameof(SettingsFlyoutViewModel.TwinLookupPauseSeconds) && _digitalTwins is not null)
            _digitalTwins.RequestGap = TimeSpan.FromSeconds(SettingsFlyout.TwinLookupPauseSeconds);
        else if (e.PropertyName == nameof(SettingsFlyoutViewModel.UseSeenSkillLevels))
        {
            foreach (var panel in Panels)
                panel.View.UseSeenSkillLevels = SettingsFlyout.UseSeenSkillLevels;
        }
        else if (e.PropertyName == nameof(SettingsFlyoutViewModel.TwinLibraryFeatureEnabled))
        {
            foreach (var panel in Panels)
                panel.View.ShowsTwinTab = SettingsFlyout.TwinLibraryFeatureEnabled;
            // Switched off, it looks nobody up any more: the lookups still waiting go too.
            if (!SettingsFlyout.TwinLibraryFeatureEnabled)
                _digitalTwins?.ClearQueued();
        }
        else if (e.PropertyName == nameof(SettingsFlyoutViewModel.PlayerHistoryFeatureEnabled) && !SettingsFlyout.PlayerHistoryFeatureEnabled)
        {
            // A run still on as the player history is switched off ends there, kept as far as it went (as when you leave its
            // map), so that nothing is written for it later (at the overlay's end, or as it's switched on again on another
            // map) and no later clear counts for it.
            _playerHistory?.End(DateTimeOffset.Now);
        }
        else if (e.PropertyName == nameof(SettingsFlyoutViewModel.IncludeOverhealing))
        {
            foreach (var panel in Panels)
                panel.View.IncludeOverhealing = SettingsFlyout.IncludeOverhealing;
            Dispatcher.UIThread.Post(() =>
            {
                RefreshDisplayedSnapshot(forceDetailRefresh: true);
                RefreshDetailsPopOuts(force: true);
            });
        }
        else if (e.PropertyName == nameof(SettingsFlyoutViewModel.SceneKind))
            Dispatcher.UIThread.Post(ChangeSceneKind);
        else if (e.PropertyName is nameof(SettingsFlyoutViewModel.ShowTimeAliveColumn) or nameof(SettingsFlyoutViewModel.ShowDamagePerSecondAliveColumn)
                 or nameof(SettingsFlyoutViewModel.FooterColumnsShown) or nameof(SettingsFlyoutViewModel.FooterPartyColumnsShown))
        {
            ApplyCombatantMetricDisplaySettings();
            // Worked out only while one is shown, in the table or the bottom bar (RefreshTimeAliveColumn).
            Dispatcher.UIThread.Post(() => RefreshDisplayedSnapshot());
        }
        else if (e.PropertyName == nameof(SettingsFlyoutViewModel.UseCompactMainMetrics) ||
                 e.PropertyName == nameof(SettingsFlyoutViewModel.ShowDamagePerSecondColumn) ||
                 e.PropertyName == nameof(SettingsFlyoutViewModel.ShowDamageColumn) ||
                 e.PropertyName == nameof(SettingsFlyoutViewModel.ShowHealingPerSecondColumn) ||
                 e.PropertyName == nameof(SettingsFlyoutViewModel.ShowHealingColumn) ||
                 e.PropertyName == nameof(SettingsFlyoutViewModel.ShowDamageTakenColumn) ||
                 e.PropertyName == nameof(SettingsFlyoutViewModel.ShowUnhealedHealthColumn) ||
                 e.PropertyName == nameof(SettingsFlyoutViewModel.ShowRecoveryTimeColumn) ||
                 e.PropertyName == nameof(SettingsFlyoutViewModel.ShowAggroColumn) ||
                 e.PropertyName == nameof(SettingsFlyoutViewModel.ShowStaggerColumn) ||
                 e.PropertyName == nameof(SettingsFlyoutViewModel.ShowKillsColumn) ||
                 e.PropertyName == nameof(SettingsFlyoutViewModel.ShowLastHitsColumn) ||
                 e.PropertyName == nameof(SettingsFlyoutViewModel.ShowCreditedColumn) ||
                 e.PropertyName == nameof(SettingsFlyoutViewModel.ShowDeathsColumn) ||
                 e.PropertyName == nameof(SettingsFlyoutViewModel.MeterShowDeaths) ||
                 e.PropertyName == nameof(SettingsFlyoutViewModel.ShowCombatPowerColumn) ||
                 e.PropertyName == nameof(SettingsFlyoutViewModel.ShowGearScoreColumn) ||
                 e.PropertyName == nameof(SettingsFlyoutViewModel.ShowBossShareColumn) ||
                 e.PropertyName == nameof(SettingsFlyoutViewModel.ShowTotalDamagePerSecond) ||
                 e.PropertyName == nameof(SettingsFlyoutViewModel.MeterColumnOrder) ||
                 e.PropertyName == nameof(SettingsFlyoutViewModel.SoloColumnsShown))
            ApplyCombatantMetricDisplaySettings();
        else if (e.PropertyName == nameof(SettingsFlyoutViewModel.EncounterTimeDisplayFormat))
        {
            foreach (var panel in Panels)
                panel.View.EncounterTimeDisplayFormat = SettingsFlyout.EncounterTimeDisplayFormat;
        }
        else if (e.PropertyName == nameof(SettingsFlyoutViewModel.CombatantStatisticsScope))
        {
            ClearBossFocusProjection();
            _captureService.Scene.SetCombatantStatisticsScope(SettingsFlyout.CombatantStatisticsScope);
            Dispatcher.UIThread.Post(() => RefreshDisplayedSnapshot());
        }
        else if (e.PropertyName is nameof(SettingsFlyoutViewModel.ShowFocusStatusBar) or nameof(SettingsFlyoutViewModel.ShowPaceLine) or
                 nameof(SettingsFlyoutViewModel.BossTimeLimitMinutes))
            Dispatcher.UIThread.Post(() => RefreshDisplayedSnapshot());
        else if (e.PropertyName is nameof(SettingsFlyoutViewModel.DummyPullSeconds) or nameof(SettingsFlyoutViewModel.DummyCutoffSeconds))
            _captureService.Scene.SetTrainingDummyRules(SettingsFlyout.TrainingDummyRules);
        else if (e.PropertyName == nameof(SettingsFlyoutViewModel.FrameRatePollMilliseconds) && _frameRateTimer is { } timer)
            timer.Period = TimeSpan.FromMilliseconds(SettingsFlyout.FrameRatePollMilliseconds);
        else if (e.PropertyName == nameof(SettingsFlyoutViewModel.ShowBossSumRow))
        {
            CurrentBossFight.ShowSum = SettingsFlyout.ShowBossSumRow;
            foreach (var fight in BossFights)
                fight.ShowSum = SettingsFlyout.ShowBossSumRow;
        }
        else if (e.PropertyName == nameof(SettingsFlyoutViewModel.MaxVisibleCombatantRows))
            OnPropertyChanged(nameof(VisibleRows));
    }

    [RelayCommand]
    private void SelectCombatant(CombatantRowViewModel? combatant)
    {
        SelectedCombatant = combatant;
        // Null comes only from the details flyout's closing (MainWindow.FlyoutClosed); every open after it rebuilds the
        // details in full. Other ways the selection empties (the row leaving the table) leave the flyout open, so they
        // keep the events its filters re-read.
        if (combatant is null)
        {
            CombatantDetails.ReleaseDetailEvents();
            _detailFightShown = null;
            _detailFightDelta = new();
            // Its last Time alive reads hold the journal they read, a history entry's too.
            _flyoutPanel.TimeAliveRead = null;
            _flyoutPanel.TimeAliveAllRead = null;
        }
    }

    private async Task StartCaptureAsync()
    {
        if (IsCapturing) return;
        try
        {
            await _processPortDiscoveryService.StartAsync();
            Dispatcher.UIThread.Post(() => _ = MeasureFrameRateAsync());
            await _captureService.StartAsync();
            IsCapturing = true;
            RefreshCaptureIndicators();
        }
        catch (Exception ex)
        {
            Status = ex.Message;
            RefreshCaptureIndicators();
        }
    }

    private async Task StopCaptureAsync()
    {
        if (!IsCapturing) return;
        // The session stopped here too: the loop's own stop may not come round once the app is closing.
        _frameRateStop.Cancel();
        GameFrameRate.Stop();
        await _captureService.StopAsync();
        await _processPortDiscoveryService.StopAsync();
        IsCapturing = false;
        RefreshCaptureIndicators();
    }

    [RelayCommand]
    private async Task ResetAsync()
    {
        if (_suppressRefresh)
        {
            return;
        }

        _suppressRefresh = true;
        try
        {
            CloseCurrentArchiveScope("manual-reset", isAutomatic: true);
            ResetLivePresentation();
            RefreshCaptureIndicators();
        }
        finally
        {
            _suppressRefresh = false;
        }
    }

    // A tapped row of the main table or of a boss fight section; a fight's row opens the detail of that fight. The
    // selection itself stays on the player's row of the main table, which lets go of rows it doesn't hold.
    public void SelectCombatantRow(CombatantRowViewModel row)
    {
        var fightIndex = FindBossFightIndex(row);
        var tableRow = Combatants.TryGetValue(row.Id, out var mainRow) ? mainRow : row;
        if (fightIndex == _detailFightIndex && ReferenceEquals(tableRow, SelectedCombatant))
            return;

        _selectingCombatantRow = true;
        try
        {
            SelectedCombatant = tableRow;
        }
        finally
        {
            _selectingCombatantRow = false;
        }

        _detailFightIndex = fightIndex;
        _detailFightEncounterId = _displayedSnapshot.EncounterId;
        _detailFightShown = null;
        RefreshCombatantDetails(forceRefresh: true);
    }

    partial void OnSelectedCombatantChanged(CombatantRowViewModel? oldValue, CombatantRowViewModel? newValue)
    {
        if (_selectingCombatantRow)
            return;

        // Selected by the table itself (or cleared): the whole encounter.
        _detailFightIndex = -1;
        RefreshCombatantDetails(forceRefresh: true);
    }

    // The encounter's index of the fight whose section holds the row; -1 for a row of the main table.
    private int FindBossFightIndex(CombatantRowViewModel? row)
    {
        if (row is null)
            return -1;

        if (CurrentBossFight.IsVisible && CurrentBossFight.Rows.TryGetValue(row.Id, out var currentRow) && ReferenceEquals(currentRow, row))
            return _currentBossFightIndex;

        foreach (var fight in BossFights)
        {
            if (fight.Rows.TryGetValue(row.Id, out var fightRow) && ReferenceEquals(fightRow, row))
                return fight.Key;
        }

        return -1;
    }

    partial void OnSelectedEncounterHistoryChanged(EncounterHistoryItemViewModel? value)
    {
        if (value is null)
        {
            return;
        }

        IsViewingArchivedEncounter = true;
        _displayedSnapshot = value.Record.ScenePayload.Snapshot;
        ApplySnapshot(_displayedSnapshot);
    }

    [RelayCommand]
    private void ArchiveCurrentEncounter()
    {
        if (_suppressRefresh)
        {
            return;
        }

        _suppressRefresh = true;
        try
        {
            var record = CloseCurrentArchiveScope("manual", isAutomatic: false);
            ResetLivePresentation();
            RefreshCaptureIndicators();
            if (record is null)
            {
                return;
            }

            RebuildEncounterHistory();
            SelectedEncounterHistory = EncounterHistory.FirstOrDefault(x => x.Record.Id == record.Id);
        }
        finally
        {
            _suppressRefresh = false;
        }
    }

    [RelayCommand]
    private void ReturnToLive()
    {
        IsViewingArchivedEncounter = false;
        SelectedEncounterHistory = null;
        // What the meter shows from now on, also for a fight's row or a details frame picked before the next refresh.
        _displayedSnapshot = _latestLiveSnapshot;
        ApplySnapshot(_displayedSnapshot);
    }

    private void RefreshCombatStats()
    {
        if (_suppressRefresh)
        {
            return;
        }

        DrainPendingBossArchives();
        DrainMapTransitionArchives();
        var selectedCombatantId = IsViewingArchivedEncounter || _detailFightIndex >= 0 ? 0 : SelectedCombatant?.Id ?? 0;
        var nextLiveFrame = CreateLiveFrame(selectedCombatantId);
        DrainPendingBossArchives();

        _latestLiveFrame = nextLiveFrame;
        _latestLiveSnapshot = nextLiveFrame.Snapshot;
        // Kills go to the personal bests, whatever the meter shows meanwhile. A feature switched off (build 138) does no work
        // here: neither the fight graphs' bests, the group frame's loot bag, the MVP frame (MvpViewModel.InUse), the player
        // history nor the twin library's look-ups.
        // ponytail: kills of an encounter still on when the fight graphs are switched on again are kept then; mark them seen
        // meanwhile if that's ever unwanted.
        if (SettingsFlyout.FightGraphsFeatureEnabled)
            _bestRuns?.Observe(nextLiveFrame);
        // Each boss fight once over leaves its players' skill levels in the twin library.
        RememberSeenLevels(nextLiveFrame);
        // So do the workflows (Settings → Workflows): a fired one applies its scene once this refresh is through.
        _workflowTriggers.Observe(nextLiveFrame, _firedWorkflows);
        var inPvpArea = _workflowTriggers.FightInPvpArea;
        foreach (var trigger in _firedWorkflows)
            Dispatcher.UIThread.Post(() => SettingsFlyout.RunWorkflows(trigger, inPvpArea));
        _firedWorkflows.Clear();
        // And the group frame's loot bag: the player's share of the boss fight.
        if (SettingsFlyout.GroupFrameFeatureEnabled)
            SettingsFlyout.BossParticipation.Update(nextLiveFrame.BossFights, nextLiveFrame.MetadataRegistry?.LocalPlayerEntityId ?? 0);
        // And the MVP frame: the best of your group in the last boss fight that ended.
        _mvp?.Observe(nextLiveFrame);
        // And the player history: a dungeon run with your group, kept as you leave its map.
        if (SettingsFlyout.PlayerHistoryFeatureEnabled)
            _playerHistory?.Observe(nextLiveFrame);
        // And who the player is: their server goes unnamed in every frame (PlayerNameDisplayService.HomeServerId).
        RememberLocalPlayer();
        // And the player's own twin, once the game names them (Update myself on overlay start).
        LookUpMyselfOnce(nextLiveFrame.MetadataRegistry);
        RefreshCaptureIndicators();
        // The details frames, whatever the meter shows: a live one keeps up with its scene while a history entry shows.
        RefreshDetailsPopOuts(force: false);

        if (ShouldReturnToLiveAfterBoss(nextLiveFrame.Snapshot))
        {
            ReturnToLive();
            return;
        }

        if (IsViewingArchivedEncounter)
        {
            return;
        }

        _displayedSnapshot = _latestLiveSnapshot;
        ApplySnapshot(_displayedSnapshot, polled: true);
    }

    public void ProcessUiFrame(TimeSpan timestamp)
    {
        if (_isDisposed || !IsCapturing || _suppressRefresh)
            return;

        var timestampTicks = timestamp.Ticks;
        if (_lastLiveProjectionPollTimestampTicks != long.MinValue &&
            timestampTicks >= _lastLiveProjectionPollTimestampTicks &&
            timestampTicks - _lastLiveProjectionPollTimestampTicks < LiveProjectionInterval.Ticks)
        {
            return;
        }

        _lastLiveProjectionPollTimestampTicks = timestampTicks;
        ProcessPendingProjectionChanges();

        if (_lastCaptureIndicatorRefreshTimestampTicks == long.MinValue ||
            timestampTicks < _lastCaptureIndicatorRefreshTimestampTicks ||
            timestampTicks - _lastCaptureIndicatorRefreshTimestampTicks >= CaptureIndicatorRefreshInterval.Ticks)
        {
            _lastCaptureIndicatorRefreshTimestampTicks = timestampTicks;
            RefreshCaptureIndicators();
        }
    }

    internal void RefreshCombatStatsForTesting() => RefreshCombatStats();

    // The refresh a setting posts (OnSettingsFlyoutPropertyChanged), a history entry shown included.
    internal void RefreshDisplayedSnapshotForTesting() => RefreshDisplayedSnapshot();

    internal void ProcessUiFrameForTesting()
    {
        if (!_isDisposed && IsCapturing && !_suppressRefresh)
            ProcessPendingProjectionChanges();
    }

    internal void ProcessUiFrameForTesting(TimeSpan timestamp) => ProcessUiFrame(timestamp);

    internal void ResetLiveModelsForTesting() => ResetLiveModels(static () => DateTimeOffset.Now);

    private SceneReadModelFrame CreateLiveFrame(int detailCombatantId = 0, bool forceDetailRefresh = false) =>
        detailCombatantId > 0
            ? _captureService.Scene.CreateFrame(detailCombatantId, _combatantDetails, forceDetailRefresh)
            : _captureService.Scene.CreateFrame();

    private void ProcessPendingProjectionChanges()
    {
        if (_captureService.Scene.HasPendingProjectionChanges)
            RefreshCombatStats();
        // A skill table's count the 500 ms put off (FillSkills), once due also without a change to bring it: a fight's last
        // blows.
        else if (Environment.TickCount64 >= _skillsDueAt)
        {
            _skillsDueAt = long.MaxValue;
            RefreshDisplayedSnapshot();
        }

        // The pace lines go by the clock, not by what changed.
        var now = BossFocuses.Count > 0 ? _captureService.CaptureNow.ToUnixTimeMilliseconds() : 0;
        for (var i = 0; i < BossFocuses.Count; i++)
            BossFocuses[i].RefreshPace(now);
    }

    // polled: the live poll's refresh (RefreshCombatStats), which counts a skill table at most every 500 ms (FillSkills).
    private void ApplySnapshot(SceneCombatSnapshot snapshot, bool forceDetailRefresh = false, bool polled = false)
    {
        UpdateDisplayContext(snapshot);
        NumericStableWidthScopeKey = snapshot.EncounterId;
        LiveSceneMapId = snapshot.MapId;
        EnsureBarBrushScope(snapshot.EncounterId);
        RefreshTimeAliveColumn(snapshot);

        using var deferral = Combatants.SuspendNotifications();
        SyncCombatantRows(Combatants, snapshot, onlyTableRows: false);
        // Before the pulls copy the blocks (and the combat power and gear score) and their fills go by _partyVersion.
        ResolvePartyGroups();

        // A player whose row went over to another of their ids (they came back: SameCharacterIds) stays selected there, on
        // the fight the details show; they're read again in full below.
        if (SelectedCombatant is { } selectedCombatant && !Combatants.ContainsKey(selectedCombatant.Id))
        {
            if (DisplayedSamePlayers.TryGetValue(selectedCombatant.Id, out var row) && Combatants.TryGetValue(row, out var moved))
            {
                _selectingCombatantRow = true;
                try
                {
                    SelectedCombatant = moved;
                }
                finally
                {
                    _selectingCombatantRow = false;
                }

                forceDetailRefresh = true;
            }
            else
                SelectedCombatant = null;
        }

        // The boss shares first, as the rows can go by them; the boss fights by whether the overview and the list show. A
        // history entry hides its table only with a boss fight to show in its place; the tour's example entry hides neither,
        // as the tour points at the table's rows and headings.
        var entry = IsViewingArchivedEncounter ? SelectedEncounterHistory?.Record : null;
        var tour = entry?.Trigger == EncounterArchiveService.TutorialTrigger;
        HidesDungeonOverview = !tour && snapshot.Kind != SceneKind.Boss && !SettingsFlyout.MeterShowsDungeonOverview &&
                               (!IsViewingArchivedEncounter || entry?.ScenePayload.BossFights.Count > 0);
        HidesBossFightList = !tour && !SettingsFlyout.MeterShowsBossFightList;
        var liveFrame = IsViewingArchivedEncounter ? (SceneReadModelFrame?)null : _latestLiveFrame;
        RefreshBossFocus(liveFrame, snapshot);

        RefreshCombatantBars(Combatants, snapshot.EncounterId);
        SortRows(Combatants, _meterParty);
        // A toggle reloads the view, scrolled up; the players keep their containers.
        if (_meterParty.Show(Combatants, ShowsPartySums, SettingsFlyout.ShowOverviewSumRow))
            QueueFramePropertyChanged(nameof(MeterRows));
        // After the bars: your bar's colour is the rows' own.
        RefreshSkills(snapshot, entry is not null ? entry.ScenePayload.BossFights : liveFrame?.BossFights ?? [], tour, polled);
        RefreshFooterTotals(snapshot);

        RefreshCombatantDetails(forceDetailRefresh);
        RequestGroupTwins();
        TrackLocalPlayerClass();
    }

    // The player's character's class, for the aggro column's Auto (shown for tanks); kept while the live data doesn't say.
    private void TrackLocalPlayerClass()
    {
        if (_latestLiveFrame.MetadataRegistry is not { LocalPlayerEntityId: > 0 and var me } registry)
            return;

        var characterClass = _latestLiveFrame.Snapshot.Combatants.TryGetValue(me, out var mine) && mine.CharacterClass is { } known
            ? known
            : registry.TryGetPcMetadata(me, out var pc) ? pc.CharacterClass : null;
        if (characterClass is not null)
            SettingsFlyout.LocalPlayerClass = characterClass;
    }

    // The twin library's window is open: its button in the title bar is gold, like a frame that's on.
    [ObservableProperty]
    public partial bool IsTwinLibraryOpen { get; set; }

    // The rotation explorer's window is open (minimized too): its button in the title bar is gold.
    [ObservableProperty]
    public partial bool IsRotationExplorerOpen { get; set; }

    // The player history's window likewise.
    [ObservableProperty]
    public partial bool IsPlayerHistoryOpen { get; set; }

    // The characters "Update myself on overlay start" looked up this session.
    private readonly HashSet<(int OriginServerId, string Nickname)> _myselvesLookedUp = [];

    // "Update myself on overlay start" (the twin library, off by default): each character the player plays is looked up
    // once a session, on the first frame after the game points at them (0x3336 at login or a map change; started later,
    // the remembered character named in sight, 0x4a36 or their own skills); ticked mid-session, on the next frame. The
    // character remembered from the last session alone asks nothing. Request skips one looked up this session already or
    // under way.
    // ponytail: started late after switching characters while the overlay was closed, 0x4a36 can come before the game
    // names the new one, so the old one is looked up too (once); a "named this session" flag in the registry if that matters.
    private void LookUpMyselfOnce(RuntimeMetadataRegistry? registry)
    {
        if (!SettingsFlyout.UpdateMyselfOnStart || !SettingsFlyout.TwinLibraryFeatureEnabled || _digitalTwins is null ||
            registry is not { LocalPlayerEntityId: > 0, LocalPlayerIdentity: { } me } || !_myselvesLookedUp.Add(me))
            return;

        _digitalTwins.Request(me.OriginServerId, me.Nickname);
    }

    // The live boss fights whose skill levels went to the twin library, by encounter and fight (see RememberSeenLevels).
    private readonly HashSet<(Guid Encounter, int Fight)> _seenLevelsKept = [];

    // The levels being worked out and written (for tests).
    internal Task SeenLevelsPending { get; private set; } = Task.CompletedTask;

    // A live boss fight that's over (killed, wiped, a dummy's pull stopped), once: each of its players named with a
    // server goes to the twin library (DigitalTwinLibrary.RememberSeenLevels) with the skill levels the game sent for them
    // from the scene's start to the fight's last blow (see SeenSkillLevels.Read) and their stigmas' ranges from the
    // fight's own hits (see SkillSpecializations.StigmaLevelRange), for the library's twin and comparison tabs. A later
    // fight replaces a player's levels, an older one never does. Not on a battlefield, where every level reads 20 (see
    // SeenSkillLevels.IsBattlefield). The players and the journal are taken here on the UI thread, as the best runs take
    // theirs; the levels are read and written on the pool.
    // ponytail: live fights only; feed history entries and imports too if players met only in those should show.
    private void RememberSeenLevels(SceneReadModelFrame frame)
    {
        if (_digitalTwins?.Library is not { } library || frame.MetadataRegistry is not { } registry || frame.Snapshot.MapId == SeenSkillLevels.BattlefieldMapId)
            return;

        var fights = frame.BossFights;
        for (var i = 0; i < fights.Count; i++)
        {
            var fight = fights[i];
            if (fight.Outcome == BossFightOutcome.Ongoing || !_seenLevelsKept.Add((frame.Snapshot.EncounterId, i)))
                continue;

            var players = new List<(int Id, int ServerId, string Name)>();
            foreach (var id in BestRunRecorder.PlayersOf(fight))
            {
                if (registry.TryGetPcMetadata(id, out var pc) && pc.HasNickname && pc.OriginServerId is int serverId and > 0)
                    players.Add((id, serverId, pc.Nickname));
            }

            if (players.Count == 0)
                continue;

            // The journal, id and start of one scene, read under the owner's lock: a reset (a map change, the next pull
            // in boss mode) sets Scene.SessionStarted before the owner's id. After one since the frame, all three are
            // the next scene's.
            var journal = _captureService.Scene.Owner.CreateLiveTimelineSegment(out var encounterId, out var started).CreateBoundedSnapshot();
            var (from, to) = (fight.Snapshot.EncounterStartTime, fight.Snapshot.EncounterEndTime);
            var at = started.AddMilliseconds(to);
            if (encounterId != frame.Snapshot.EncounterId)
                return;

            // ponytail: two passes over the journal (the levels, then every player's picks), once a fight on the pool; fold
            // them into one if fight ends lag.
            SeenLevelsPending = Task.WhenAll(SeenLevelsPending, Task.Run(() =>
            {
                try
                {
                    var levels = SeenSkillLevels.Read(journal, to);
                    var picks = SkillSpecializationCodes.ReadBySource(journal, from, to, static skillId => SkillSpecializations.Get(skillId) is { IsStigma: true });
                    // A reset meanwhile changes the id, then trims the journal under the read: what's left would be the
                    // fight's later levels alone. A read that saw the trim sees the new id, unlocked too; the owner is
                    // read anew, as a map change swaps it.
                    if (_captureService.Scene.Owner.EncounterId != frame.Snapshot.EncounterId || SeenSkillLevels.IsBattlefield(frame.Snapshot.MapId, levels))
                        return;

                    library.RememberSeenLevels(players.Select(player => (player.ServerId, player.Name, (IReadOnlyDictionary<int, int>)(levels.GetValueOrDefault(player.Id) ?? []),
                        (IReadOnlyDictionary<int, SeenLevelRange>)SkillSpecializations.StigmaLevelRanges(picks.GetValueOrDefault(player.Id) ?? []))), at);
                }
                catch (Exception ex)
                {
                    AppLog.Write(AppLogLevel.Warning, $"Keeping the skill levels of a boss fight failed: {ex}");
                }
            }));
        }
    }

    // Who the player is, once the game says so, is kept for the next start (see RuntimeMetadataRegistry.RememberLocalPlayerIdentity).
    private void RememberLocalPlayer()
    {
        if (_latestLiveFrame.MetadataRegistry?.LocalPlayerIdentity is not { } localPlayer || SettingsFlyout.RememberedLocalPlayer == localPlayer)
            return;

        SettingsFlyout.RememberLocalPlayer(localPlayer.OriginServerId, localPlayer.Nickname);
        _captureService.Scene.RememberLocalPlayer(localPlayer.OriginServerId, localPlayer.Nickname);
    }

    // With automatic lookups on, the live meter's party and force members (and the player) get their digital twin; each
    // is looked up once (DigitalTwinService.Request skips players it knows). None while the twin library is switched off.
    private void RequestGroupTwins()
    {
        if (IsViewingArchivedEncounter || !SettingsFlyout.TwinLibraryFeatureEnabled || _digitalTwins is not { AutoLookup: true } twins ||
            DisplayContext is not { } context)
            return;

        foreach (var row in Combatants)
        {
            if (context.TryResolvePcMetadata(row.Id, out var pc) && pc.HasNickname && pc.OriginServerId is > 0 &&
                (pc.IsLocalPlayer || pc.GroupRelation != PlayerGroupRelation.Unknown))
                twins.Request(pc.OriginServerId.Value, pc.Nickname);
        }
    }

    // The details' Digital twin tab: for a history entry the twin saved with it, else the one looked up closest to the
    // entry's time; live the latest. Without one it says why, with "Look up" where that can help.
    private void RefreshDigitalTwin(DetailsPanel panel)
    {
        if (!panel.View.IsTwinSelected || panel.CombatantId == 0)
            return;

        if (_digitalTwins is null)
        {
            panel.TwinShown = null;
            panel.View.ShowDigitalTwin(null, Localization["Twin_Unavailable"], canLookUp: false);
            return;
        }

        if ((panel.Context ?? DisplayContext) is not { } context || !context.TryResolvePcMetadata(panel.CombatantId, out var pc) || !pc.HasNickname || pc.OriginServerId is not > 0)
        {
            panel.TwinShown = null;
            panel.View.ShowDigitalTwin(null, Localization["Twin_NoIdentity"], canLookUp: false);
            return;
        }

        var (serverId, name) = (pc.OriginServerId.Value, pc.Nickname.Trim());
        panel.TwinShown = (serverId, name);
        var lookup = _digitalTwins.Get(serverId, name, panel.Record?.ArchivedAt);
        var twin = TwinOf(panel, serverId, name);
        var (status, canLookUp) = lookup.State switch
        {
            DigitalTwinState.Queued or DigitalTwinState.Loading => (string.Format(Localization["Twin_Loading"], _digitalTwins.EstimatedMinutes), false),
            DigitalTwinState.NotFound => (Localization["Twin_NotFound"], true),
            DigitalTwinState.Unsupported => (Localization["Twin_Unsupported"], false),
            DigitalTwinState.Failed => (string.Format(Localization["Twin_Failed"], lookup.Error), true),
            _ when twin is null => (Localization["Twin_NotLookedUp"], true),
            _ => ((string?)null, true)
        };
        panel.View.ShowDigitalTwin(twin, status, canLookUp);
    }

    // The player's own server as the meter knows it (null before they've shown up), to look others up there.
    public int? LocalPlayerServerId
    {
        get
        {
            if (DisplayContext is not { } context)
                return null;

            foreach (var combatant in _displayedSnapshot.Combatants.AsSpan())
            {
                if (context.TryResolvePcMetadata(combatant.Id, out var pc) && pc.IsLocalPlayer && pc.OriginServerId is > 0)
                    return pc.OriginServerId;
            }

            return null;
        }
    }

    // A player's digital twin for what's shown: a history entry's saved one, else the one looked up closest to the entry's
    // time; live the latest.
    private DigitalTwin? TwinOf(DetailsPanel panel, int serverId, string name)
    {
        var record = panel.Record;
        return record?.Twins.FirstOrDefault(t => t.ServerId == serverId && string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase))
            ?? _digitalTwins?.Get(serverId, name, record?.ArchivedAt).Twin;
    }

    // A player's level of a skill and their name, from their digital twin (see DigitalTwin.SkillLevel), for the Buffs tab.
    private (int Level, string Caster)? CasterSkillLevel(DetailsPanel panel, int casterId, int skillCode)
    {
        if ((panel.Context ?? DisplayContext) is not { } context || !context.TryResolvePcMetadata(casterId, out var pc) || !pc.HasNickname || pc.OriginServerId is not > 0)
            return null;

        var name = pc.Nickname.Trim();
        return TwinOf(panel, pc.OriginServerId.Value, name)?.SkillLevel(skillCode) is { } level ? (level, name) : null;
    }

    // Exported history entries carry the twins of their players, so they show on another PC or after a restart too.
    public void AttachDigitalTwins(IEnumerable<ArchivedEncounterRecord> records)
    {
        if (_digitalTwins is null)
            return;

        foreach (var record in records)
        {
            var twins = record.Twins.ToList();
            foreach (var entry in record.ScenePayload.IdentityScope.PcMetadataSpan)
            {
                var pc = entry.Metadata;
                if (!pc.HasNickname || pc.OriginServerId is not > 0 ||
                    twins.Exists(t => t.ServerId == pc.OriginServerId && string.Equals(t.Name, pc.Nickname.Trim(), StringComparison.OrdinalIgnoreCase)))
                    continue;

                if (_digitalTwins.Get(pc.OriginServerId.Value, pc.Nickname, record.ArchivedAt).Twin is { } twin)
                    twins.Add(twin);
            }

            record.Twins = twins;
        }
    }

    // A history entry saved before build 122 kept no counted damage taken: its recovery times go by all of it, as then.
    private bool ShowsEntrySavedBeforeUhsRule => IsViewingArchivedEncounter && SelectedEncounterHistory?.Record.ScenePayload.SavedBeforeUhsRule == true;

    // Fight sections list the players the table lists (onlyTableRows), with the fight's numbers; the table's rows also get
    // their combat power and gear score, which the fight sections copy (CopySamePlayerNumbers).
    private void SyncCombatantRows(KeyedObservableCollection<int, CombatantRowViewModel> rows, SceneCombatSnapshot snapshot, bool onlyTableRows)
    {
        var includeOverhealing = SettingsFlyout.IncludeOverhealing;
        var savedBeforeUhsRule = ShowsEntrySavedBeforeUhsRule;
        var (context, samePlayers, live, powerFormat) = (DisplayContext, DisplayedSamePlayers, !IsViewingArchivedEncounter, Localization["GroupFrame_PowerTip"]);
        using var deferral = rows.SuspendNotifications();
        foreach (var row in deferral.Snapshot)
        {
            if (snapshot.Combatants.TryGetValue(row.Id, out var data) && ShouldDisplayRow(row.Id, data))
                UpdateRow(row, data);
            else
                rows.Remove(row);
        }

        foreach (ref readonly var entry in snapshot.Combatants.AsSpan())
        {
            if (rows.ContainsKey(entry.Id) || !ShouldDisplayRow(entry.Id, entry.Metrics))
                continue;

            var row = new CombatantRowViewModel(_frameBatchService, CombatantColumns, entry.Id, entry.Metrics.CharacterClass, 0, 0, 0, 0, 0, 0);
            UpdateRow(row, entry.Metrics);
            rows.Add(row);
        }

        if (onlyTableRows)
            CopySamePlayerNumbers(rows);
        else
            NumberSamePlayerRows(rows);

        bool ShouldDisplayRow(int id, SceneCombatantMetrics data) =>
            onlyTableRows ? Combatants.ContainsKey(id) : ShouldDisplayCombatant(id, data);

        void UpdateRow(CombatantRowViewModel row, SceneCombatantMetrics data)
        {
            row.CharacterClass = data.CharacterClass;
            row.DamagePerSecond = data.DamagePerSecond;
            row.HealingPerSecond = includeOverhealing ? data.HealingPerSecond : data.EffectiveHealingPerSecond;
            row.Damage = data.DamageAmount;
            row.Healing = includeOverhealing ? data.HealingAmount : data.EffectiveHealingAmount;
            row.DamageTaken = data.DamageTakenAmount;
            row.UnhealedHealthSeconds = data.UnhealedHealthSeconds;
            row.CountedDamageTaken = savedBeforeUhsRule ? data.DamageTakenAmount : data.CountedDamageTakenAmount;
            row.RecoveryTime = FightGraph.ShownSeconds(FightTimeline.RecoveryTime(data.UnhealedHealthSeconds, row.CountedDamageTaken));
            row.AggroShare = data.AggroShare;
            row.StaggerShare = data.StaggerShare;
            row.Kills = data.Kills;
            row.LastHits = data.LastHits;
            row.Credited = data.Credited;
            row.Deaths = data.Deaths;
            row.ShowAlive(DeadMillisecondsOf(row.Id, snapshot), snapshot.EncounterTime);
            // A change fills the pulls again (_partyVersion), as they can go by them.
            if (!onlyTableRows)
            {
                var (power, gear) = PowerOf(context, live, SamePlayerIdsOf(samePlayers, row.Id), row.Id);
                if (row.ShowPower(power, gear, powerFormat))
                    _partyVersion++;
            }
        }
    }

    // A row's combat power and gear score (the user's wish, 16 Dec 2026), 0 for a part not known, by all its ids
    // (SameCharacterIds, ids null for one), its own first: live, a member of your party or force from their heartbeats
    // (GroupLeaves.MemberPowerOf; you have none, and one who left goes back to their spawn's), else from their latest spawn,
    // yours from your own packets (PcMetadata). A history entry keeps what its PcMetadata had: the spawns' and yours (none
    // before build 133's gear score, nor before 1.0.110's combat power).
    // ponytail: heartbeat values aren't journaled, so a history entry shows a member's spawn values instead (a battlefield's
    // look normalised); journal them as PcMetadata if that ever matters. Per row and refresh a SamePlayerIdsOf walk and a
    // GroupLeaves lock, as ResolvePartyGroups' note says.
    private static (int Power, int Gear) PowerOf(SceneDisplayContext? context, bool live, List<int>? ids, int id)
    {
        var (power, gear, spawnPower, spawnGear) = (0, 0, 0, 0);
        for (var j = 0; j < (ids?.Count ?? 1) && context is not null; j++)
        {
            var each = ids?[j] ?? id;
            if (!context.TryResolvePcMetadata(each, out var pc))
                continue;

            var known = live && !pc.IsLocalPlayer ? GroupLeaves.MemberPowerOf(each) : default;
            (power, gear) = (power > 0 ? power : known.Power, gear > 0 ? gear : known.Gear);
            (spawnPower, spawnGear) = (spawnPower > 0 ? spawnPower : pc.CombatPower, spawnGear > 0 ? spawnGear : pc.GearScore);
        }

        return (power > 0 ? power : spawnPower, gear > 0 ? gear : spawnGear);
    }

    // The game gives a player who comes back (from another map or a log-out, say) a new id. The scene counts all of one
    // character's ids as one row (SameCharacterIds), but history entries saved before build 121 have a row per id: there, the
    // table's rows of one server and name get 1, 2, … beside the name, by id (the game's ids say nothing of who came first).
    // Other servers are other players, and a name without its server isn't one yet (as the twins and group profiles have it).
    private readonly List<(int Server, string Name, CombatantRowViewModel Row)> _samePlayerRows = [];

    private void NumberSamePlayerRows(KeyedObservableCollection<int, CombatantRowViewModel> rows)
    {
        var context = IsViewingArchivedEncounter && SelectedEncounterHistory?.Record.ScenePayload.SavedBeforeSameCharacters == true ? DisplayContext : null;
        for (var i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            if (context is not null && context.TryResolvePcMetadata(row.Id, out var pc) && pc.HasNickname && pc.OriginServerId is int server and > 0)
                _samePlayerRows.Add((server, pc.Nickname, row));
            else
                row.Repeat = 0;
        }

        _samePlayerRows.Sort(static (a, b) =>
            a.Server != b.Server ? a.Server.CompareTo(b.Server) :
            string.CompareOrdinal(a.Name, b.Name) is var byName and not 0 ? byName : a.Row.Id.CompareTo(b.Row.Id));
        for (var start = 0; start < _samePlayerRows.Count;)
        {
            var end = start + 1;
            while (end < _samePlayerRows.Count && _samePlayerRows[end].Server == _samePlayerRows[start].Server && _samePlayerRows[end].Name == _samePlayerRows[start].Name)
                end++;
            for (var i = start; i < end; i++)
                _samePlayerRows[i].Row.Repeat = end - start > 1 ? i - start + 1 : 0;
            start = end;
        }

        _samePlayerRows.Clear();
    }

    // A boss fight's rows are the table's players: each shows its table row's number, so an id has one number everywhere, and
    // its block and whether it counted (ResolvePartyGroups), so it's in the same party everywhere; and its combat power,
    // gear score and their hover text. Run on every refresh, also for a finished fight that isn't filled again, as a name or
    // server can come later (a block's change fills it again, as does a change of the combat power or gear score).
    private void CopySamePlayerNumbers(KeyedObservableCollection<int, CombatantRowViewModel> rows)
    {
        for (var i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            (row.Repeat, row.PartyGroup, row.Counted, row.CombatPower, row.GearScore, row.PowerTip) = Combatants.TryGetValue(row.Id, out var tableRow)
                ? (tableRow.Repeat, tableRow.PartyGroup, tableRow.Counted, tableRow.CombatPower, tableRow.GearScore, tableRow.PowerTip)
                : (0, 0, false, double.NaN, double.NaN, null);
        }
    }

    private void RefreshDisplayedSnapshot(bool forceDetailRefresh = false)
    {
        if (IsViewingArchivedEncounter && SelectedEncounterHistory is not null)
        {
            _displayedSnapshot = SelectedEncounterHistory.Record.ScenePayload.Snapshot;
            ApplySnapshot(_displayedSnapshot, forceDetailRefresh);
            return;
        }

        _displayedSnapshot = _latestLiveSnapshot;
        ApplySnapshot(_displayedSnapshot, forceDetailRefresh);
    }

    private void RefreshBossFocus(SceneReadModelFrame? liveFrame, SceneCombatSnapshot snapshot)
    {
        if (IsViewingArchivedEncounter)
        {
            BossFocuses.Clear();
            if (SelectedEncounterHistory is { Record.ScenePayload: var payload })
            {
                BuildArchivedBossShareProjection(payload);
                BossFocusDisplayBuilder.Build(
                    _archivedBossFocusSnapshots,
                    _archivedBossDamageContributions,
                    DisplayContext,
                    SettingsFlyout.CombatantStatisticsScope,
                    Combatants.ContainsKey,
                    _bossFocusDisplayGroups);
                if (SettingsFlyout.ShowFocusStatusBar)
                    SyncBossFocuses();
                RefreshCombatantBossShares(_bossFocusDisplayGroups, _archivedBossDamageContributions);
                RefreshBossFights(payload.BossFights, snapshot.EncounterId, archived: true);
            }
            else
            {
                _bossFocusDisplayGroups.Clear();
                RefreshCombatantBossShares(_bossFocusDisplayGroups, EmptyBossDamageContributions);
                RefreshBossFights([], snapshot.EncounterId, archived: true);
            }
            return;
        }

        var snapshots = liveFrame?.BossFocuses ?? snapshot.BossFocuses;
        var damageContributions = liveFrame?.BossDamageContributions ?? EmptyBossDamageContributions;
        BossFocusDisplayBuilder.Build(
            snapshots,
            damageContributions,
            DisplayContext,
            SettingsFlyout.CombatantStatisticsScope,
            Combatants.ContainsKey,
            _bossFocusDisplayCandidates);

        // Kept in every scene kind: boss scenes freeze on it, others keep a killed boss's share column (below).
        if (_bossFocusDisplayCandidates.Count > 0)
            CaptureFrozenBossProjection(snapshot.EncounterId, snapshots, damageContributions);

        var useFrozenBossProjection = snapshot.Kind == SceneKind.Boss &&
                                      _captureService.Scene.BossState == BossSceneState.Frozen &&
                                      _bossFocusDisplayCandidates.Count == 0 &&
                                      _frozenBossFocusEncounterId == snapshot.EncounterId &&
                                      _frozenBossFocusSnapshots.Count > 0;
        if (useFrozenBossProjection)
        {
            BossFocusDisplayBuilder.Build(
                _frozenBossFocusSnapshots,
                _frozenBossDamageContributions,
                DisplayContext,
                SettingsFlyout.CombatantStatisticsScope,
                Combatants.ContainsKey,
                _bossFocusDisplayCandidates);
            damageContributions = _frozenBossDamageContributions;
        }

        _bossFocusDisplayGroups.Clear();
        _bossFocusDisplayGroups.AddRange(_bossFocusDisplayCandidates);
        if (SettingsFlyout.ShowFocusStatusBar)
        {
            SyncBossFocuses();
        }
        else if (BossFocuses.Count > 0)
        {
            BossFocuses.Clear();
        }
        if (!TryRefreshKilledBossShares(snapshot.EncounterId))
            RefreshCombatantBossShares(_bossFocusDisplayGroups, damageContributions);
        var fights = liveFrame?.BossFights ?? [];
        RefreshBossFights(fights, snapshot.EncounterId, archived: false);
        // A paused boss scene's bar stands still.
        SetPulls(useFrozenBossProjection ? [] : fights);
    }

    // Each bar's pace line and the time beside it go by its boss's fight going on: from the pull on, with the HP the boss had
    // then and the setting's time limit, or, where the game gives it a limit, from that one's start, with full HP.
    private void SetPulls(IReadOnlyList<SceneBossFight> fights)
    {
        for (var row = 0; row < BossFocuses.Count; row++)
        {
            var (startedAt, hpThen, limit) = (0L, 1d, 0L);
            for (var i = fights.Count - 1; i >= 0 && SettingsFlyout.ShowPaceLine; i--)
            {
                if (fights[i].BossId != BossFocuses[row].InstanceId)
                    continue;

                var fight = fights[i];
                if (fight is { Outcome: BossFightOutcome.Ongoing, IsTrainingDummy: false })
                {
                    var byGame = fight.LengthMilliseconds > 0;
                    limit = TimeLimitOf(fight);
                    startedAt = _captureService.Scene.SessionStarted.ToUnixTimeMilliseconds() + (byGame ? fight.LimitEndsAt - limit : fight.Snapshot.EncounterStartTime);
                    if (!byGame && fight.BossTopHp > 0)
                        hpThen = Math.Min(1, fight.BossTopHp / (double)fight.BossMaxHp);
                }

                break;
            }

            BossFocuses[row].SetPull(startedAt, hpThen, limit, Localization["BossFocus_PaceTip"], Localization["BossFocus_DiesIn"], Localization["BossFocus_Enrage"]);
        }
    }

    // A boss fight's time limit: the game's where it gives the boss one, else the Boss time limit setting (0: off).
    private long TimeLimitOf(SceneBossFight fight) =>
        fight.LengthMilliseconds > 0 ? fight.LengthMilliseconds : SettingsFlyout.BossTimeLimitMinutes * 60_000L;

    // A killed boss leaves the bar once it's out of sight, but its share column stays, as in the history, until another
    // boss comes up or the scene ends. A boss that is merely out of sight still takes the column with it.
    private bool TryRefreshKilledBossShares(Guid encounterId)
    {
        if (_bossFocusDisplayGroups.Count > 0 || _frozenBossFocusEncounterId != encounterId)
            return false;

        BossFocusDisplayBuilder.Build(
            _frozenBossFocusSnapshots,
            _frozenBossDamageContributions,
            DisplayContext,
            SettingsFlyout.CombatantStatisticsScope,
            Combatants.ContainsKey,
            _killedBossShareGroups);
        if (_killedBossShareGroups.Count == 0 || !_killedBossShareGroups.TrueForAll(static group => group.Representative is { HasHp: true, Hp: <= 0 }))
            return false;

        RefreshCombatantBossShares(_killedBossShareGroups, _frozenBossDamageContributions);
        return true;
    }

    // The section under the bar shows the newest fight of a boss in the bar. Live, a wipe, or a training dummy pull (no
    // bar), stays there, bar or not, until the next pull; every other fight sits folded in the list below the table. With
    // the dungeon overview hidden, a boss the bar would show brings up its newest fight, bar or not (a boss-kind add killed
    // mid-fight doesn't hide the fight going on), else the map's latest pull stays, whatever its end, until the next one;
    // a history entry likewise, by the bar it saved, else its last pull.
    private void RefreshBossFights(IReadOnlyList<SceneBossFight> fights, Guid encounterId, bool archived)
    {
        var current = -1;
        for (var i = fights.Count - 1; i >= 0 && current < 0 && (SettingsFlyout.ShowFocusStatusBar || HidesDungeonOverview); i--)
        {
            foreach (var group in _bossFocusDisplayGroups)
            {
                if (group.Representative.InstanceId == fights[i].BossId)
                {
                    current = i;
                    break;
                }
            }
        }

        if (current < 0 && fights.Count > 0 &&
            (HidesDungeonOverview || !archived && SettingsFlyout.ShowFocusStatusBar && fights[^1] is { Outcome: BossFightOutcome.Reset } or { IsTrainingDummy: true }))
            current = fights.Count - 1;

        _currentBossFightIndex = current;
        CurrentBossFight.IsVisible = current >= 0;
        if (current >= 0)
            FillBossFight(CurrentBossFight, fights[current], encounterId, archived);
        else
        {
            if (CurrentBossFight.Rows.Count > 0)
                CurrentBossFight.Rows.Clear();
            // Its list shown empties too, its ItemsSource kept, so a pull's first rows come in with their entrance.
            CurrentBossFight.Party.Clear();
            CurrentBossFight.HasDpsCheck = false; // the bottom bar's gap goes with the section
            // So do its sums and time, which the bar counts with the overview hidden before the map's first pull: none.
            CurrentBossFight.RefreshSum(default);
            CurrentBossFight.Duration = TimeSpan.Zero;
        }

        if (_bossFightListEncounterId != encounterId)
        {
            BossFights.Clear();
            _bossFightListEncounterId = encounterId;
        }

        using (var deferral = BossFights.SuspendNotifications())
        {
            foreach (var fight in deferral.Snapshot)
            {
                if (fight.Key >= fights.Count || fight.Key == current)
                    BossFights.Remove(fight);
            }

            var (includeOverhealing, sortMetric, sortAscending, timeLimit) = (SettingsFlyout.IncludeOverhealing, SettingsFlyout.CombatantSortMetric,
                SettingsFlyout.CombatantSortAscending, SettingsFlyout.BossTimeLimitMinutes);
            for (var i = 0; i < fights.Count; i++)
            {
                if (i == current)
                    continue;

                if (!BossFights.TryGetValue(i, out var fight))
                {
                    fight = new BossFightViewModel(_frameBatchService, CombatantColumns, i, isExpanded: false) { ShowSum = SettingsFlyout.ShowBossSumRow };
                    BossFights.Add(fight);
                }

                // A finished fight keeps its SceneBossFight (BossFightTracker): filled again only when anything it shows
                // could differ. The current fight's section is filled every time (it's also cleared outside FillBossFight).
                var npcCode = DisplayContext is { } context && context.TryResolveNpcCode(fights[i].BossId, out var code) ? code : 0;
                var fill = new BossFightFill(fights[i], encounterId, archived, Combatants.Version, npcCode, _displayContextVersion,
                    _languageService.CurrentCulture, includeOverhealing, sortMetric, sortAscending, timeLimit, SettingsFlyout.BarColorsByClass, _timeAliveVersion,
                    GroupsByParty, ShowsPartySums, _partyVersion);
                if (fight.FilledFrom == fill)
                {
                    CopySamePlayerNumbers(fight.Rows);
                    continue;
                }

                FillBossFight(fight, fights[i], encounterId, archived);
                fight.FilledFrom = fill;
            }

            BossFights.Sort(static (left, right) => left.Key.CompareTo(right.Key));
        }

        HasBossFights = BossFights.Count > 0 && !HidesBossFightList;
        HasNoBossFightYet = HidesDungeonOverview && fights.Count == 0;
        BossFightListTitle = string.Format(Localization["BossFight_List"], BossFights.Count);
    }

    // Everything FillBossFight reads for a fight of the list: the fight, the table's players (Version), the boss's name
    // (its NPC code; game data and language go with _displayContextVersion, and at once with the culture), the settings,
    // the Time alive column's read, and the parties: grouped or not, their Sum rows shown or not, and the rows' blocks and
    // Counted, combat power and gear score (PartyVersion).
    internal readonly record struct BossFightFill(SceneBossFight Fight, Guid EncounterId, bool Archived, int TableVersion, int NpcCode, int DisplayVersion,
        System.Globalization.CultureInfo Culture, bool IncludeOverhealing, CombatantSortMetric SortMetric, bool SortAscending, int TimeLimitMinutes,
        bool BarColorsByClass, int TimeAliveVersion, bool GroupsByParty, bool PartySums, int PartyVersion);

    private void FillBossFight(BossFightViewModel view, SceneBossFight fight, Guid encounterId, bool archived)
    {
        var failed = IsFailed(fight, archived);
        view.Title = GetBossFightTitle(fight, archived);
        var hpLeft = failed && fight.BossMaxHp > 0 ? string.Format(Localization["BossFight_HpLeft"], (double)fight.BossHp / fight.BossMaxHp) : null;
        var staggers = fight.StaggerCount > 0 ? string.Format(Localization["BossFight_Staggers"], fight.StaggerCount) : null;
        view.DetailText = hpLeft is null ? staggers ?? string.Empty : staggers is null ? hpLeft : $"{hpLeft} · {staggers}";

        var damage = 0d;
        using (var deferral = view.Rows.SuspendNotifications())
        {
            SyncCombatantRows(view.Rows, fight.Snapshot, onlyTableRows: true);
            foreach (var row in view.Rows)
                damage += row.Damage;
            // A boss that gets HP back takes more damage than it has HP: the shares then split what the group took off.
            // Before the order, as the rows can go by them.
            var bossHp = Math.Max(fight.BossMaxHp, damage);
            foreach (var row in view.Rows)
                row.UpdateBossShare(bossHp > 0 ? row.Damage / bossHp : 0);
            RefreshCombatantBars(view.Rows, encounterId);
            SortRows(view.Rows, view.Party);
        }

        view.ShowPartyRows(ShowsPartySums);
        // The boss Sum row stays under all parties.
        view.RefreshSum(PartyHealerTotals(fight.Snapshot));
        var durationMilliseconds = fight.Snapshot.EncounterTime;
        view.Duration = TimeSpan.FromMilliseconds(durationMilliseconds);
        view.DamagePerSecond = durationMilliseconds > 0 ? damage / (durationMilliseconds / 1000d) : 0;

        // Needed = HP left / time left, against the group's DPS on the boss; a fight that ended shows where it stood. A
        // training dummy has none.
        var remainingHp = fight.Outcome == BossFightOutcome.Killed || fight.IsTrainingDummy ? 0 : fight.BossHp;
        var limitMilliseconds = SettingsFlyout.BossTimeLimitMinutes > 0 ? TimeLimitOf(fight) : 0;
        view.HasDpsCheck = limitMilliseconds > 0 && remainingHp > 0;
        if (!view.HasDpsCheck)
            return;

        if (durationMilliseconds >= limitMilliseconds)
        {
            view.DpsCheckText = string.Empty;
            view.DpsGapText = Localization["BossSection_TimeUp"];
            view.DpsGapShortText = "(−∞)";
            view.IsBehind = true;
            return;
        }

        var required = remainingHp / ((limitMilliseconds - durationMilliseconds) / 1000d);
        var gap = view.DamagePerSecond - required;
        view.IsBehind = gap < 0;
        view.DpsCheckText = string.Format(Localization["BossSection_Required"], FormatPerSecond(required));
        view.DpsGapText = string.Format(Localization[gap < 0 ? "BossSection_Missing" : "BossSection_Ahead"], FormatPerSecond(Math.Abs(gap)));
        view.DpsGapShortText = FormatCompact(Math.Abs(gap), 3, gap < 0 ? "(−" : "(+", ")");
    }

    // A history entry that ends mid-fight ended it too: the group left. A training dummy pull just ends.
    private static bool IsFailed(SceneBossFight fight, bool archived) =>
        !fight.IsTrainingDummy && (fight.Outcome == BossFightOutcome.Reset || archived && fight.Outcome == BossFightOutcome.Ongoing);

    // How long a live table runs before it shows your skills (RefreshSkills): a group's pull starts with one player's hit.
    private const long SkillsSettleMilliseconds = 3_000;

    // The solo meter (Settings → DPS meter → Solo content DPS meter, the user's wish of 21 Dec 2026): a table you fought
    // alone (FoughtAlone) shows a row for each of your skills in place of its players: the overview, the boss fight section
    // and each fight of the list, a fight also only in a scene without a member of your party or force. Live only once it
    // has run 3 seconds or, a fight, ended, so a group's pull doesn't flash your skills first; back to the players at once.
    // A training dummy pull of yours shows them at once, also in a group, and with Always show Solo content DPS meter every
    // table does. The players' rows are worked out as ever (the bottom bar, the details and the rest read them); the tour's
    // example entry keeps them. polled: the live poll's refresh.
    private void RefreshSkills(SceneCombatSnapshot snapshot, IReadOnlyList<SceneBossFight> fights, bool tour, bool polled)
    {
        var (you, archived, always) = (YourTableRowId(), IsViewingArchivedEncounter, !tour && SettingsFlyout.AlwaysShowSoloMeter);
        _skillsDueAt = long.MaxValue;
        bool? group = null; // a member of your party or force in the scene, looked for once a fight asks
        CombatDetailDelta? yours = null; // a history entry's events of yours, read once for all its tables

        ShowsSkills = !tour && !HidesDungeonOverview &&
                      (always || (archived || snapshot.EncounterTime >= SkillsSettleMilliseconds) && FoughtAlone(snapshot, you));
        Refresh(Skills, ShowsSkills, null, -1);

        var index = _currentBossFightIndex;
        var current = index >= 0 && index < fights.Count ? fights[index] : null;
        CurrentBossFight.ShowsSkills = !tour && current is not null && (always || Alone(current));
        Refresh(CurrentBossFight.Skills, CurrentBossFight.ShowsSkills, current, index);

        var any = ShowsSkills || CurrentBossFight.ShowsSkills;
        foreach (var listed in BossFights)
        {
            var fight = listed.Key < fights.Count ? fights[listed.Key] : null;
            listed.ShowsSkills = !tour && !HidesBossFightList && fight is not null && (always || Alone(fight));
            Refresh(listed.Skills, listed.ShowsSkills, fight, listed.Key);
            any |= listed.ShowsSkills;
        }

        CombatantColumns.ShowsSkillTables = any;

        bool Alone(SceneBossFight fight) => fight.IsTrainingDummy
            ? you != 0 && fight.Snapshot.Combatants.ContainsKey(you)
            : (archived || fight.Outcome != BossFightOutcome.Ongoing || fight.Snapshot.EncounterTime >= SkillsSettleMilliseconds) &&
              FoughtAlone(fight.Snapshot, you) && !(group ??= HasCompany(snapshot, groupOnly: true));

        void Refresh(SkillTable table, bool shown, SceneBossFight? fight, int at)
        {
            if (shown)
                FillSkills(table, fight, at, you, polled, ref yours);
            else if (table.From is not null)
                table.Clear();
        }
    }

    // A table you fought alone: you're in it, without company in it (HasCompany).
    private bool FoughtAlone(SceneCombatSnapshot table, int you) => you != 0 && table.Combatants.ContainsKey(you) && !HasCompany(table, groupOnly: false);

    // Someone in the table besides you (by any of your ids) who is a member of your party or force, whatever the Statistics
    // scope; or, but for groupOnly, a player the table lists under the scope who did damage in it (a boss fight's: on its
    // boss). So a stranger counts only while the scope lists strangers (All, at first), and not for healing or being hit.
    private bool HasCompany(SceneCombatSnapshot table, bool groupOnly)
    {
        var (context, samePlayers) = (DisplayContext, DisplayedSamePlayers);
        foreach (ref readonly var entry in table.Combatants.AsSpan())
        {
            if (!entry.Metrics.IsVisiblePlayerCombatant || InStatisticsScope(entry.Id, CombatantStatisticsScope.Self, context, samePlayers))
                continue;
            if (InStatisticsScope(entry.Id, CombatantStatisticsScope.Force, context, samePlayers) ||
                !groupOnly && entry.Metrics.DamageAmount > 0 && ShouldDisplayCombatant(entry.Id, entry.Metrics))
                return true;
        }

        return false;
    }

    // A table's skills counted anew once what they come from changed (SkillsFill), a live table whose amounts only grew at
    // most every 500 ms on the live poll (what that puts off by the first poll after, ProcessPendingProjectionChanges); then
    // each skill's time, the order and the bars at every refresh.
    // ponytail: counts from scratch (a fight from the first storage segment that reaches it), also while the meter is folded
    // or hidden; count on from the last read, as the fight graphs do (FightEventsCheckpoint), if long maps lag.
    private void FillSkills(SkillTable table, SceneBossFight? fight, int at, int you, bool polled, ref CombatDetailDelta? yours)
    {
        var (shown, now) = (_displayedSnapshot, Environment.TickCount64);
        var counted = fight?.Snapshot ?? shown;
        var entry = IsViewingArchivedEncounter ? SelectedEncounterHistory?.Record : null;
        // A table without you (Always show Solo content DPS meter) counts none of yours.
        var inIt = counted.Combatants.TryGetValue(you, out var mine);
        var (from, to) = fight is null ? (long.MinValue, long.MaxValue) : (counted.EncounterStartTime, counted.EncounterEndTime);
        var key = new SkillsFill(shown.EncounterId, entry, at, from, to, mine.DamageAmount, mine.HealingAmount, mine.EffectiveHealingAmount, you,
            SettingsFlyout.IncludeOverhealing, _displayContextVersion, _languageService.CurrentCulture);
        var grew = table.From is { } last && last with { From = from, To = to, Damage = key.Damage, Healing = key.Healing, EffectiveHealing = key.EffectiveHealing } == key;
        if (table.From != key && polled && grew && now - table.BuiltAt < 500)
            _skillsDueAt = Math.Min(_skillsDueAt, table.BuiltAt + 500);
        else if (table.From != key)
        {
            // Another language or game data: names and hover texts anew.
            if (table.From is { } before && (before.Culture != key.Culture || before.DisplayVersion != key.DisplayVersion))
                table.Rows.Clear();
            _skillCounter.Start(you, fight?.BossId ?? 0, key.IncludeOverhealing);
            if (inIt && entry is null)
                _captureService.Scene.WriteDetailEventsWithin(shown, you, _skillCounter, from, to);
            else if (inIt && entry is not null)
                _skillCounter.Add(yours ??= entry.ScenePayload.CreateDetailDelta(you), from, to);
            _skillCounter.Build(DisplayContext, Localization);
            table.Fill(_skillCounter.Skills, _describeSkill);
            (table.From, table.BuiltAt) = (key, now);
        }

        if (table.Rows.Count > 0)
            table.Show(counted.EncounterTime, ResolveCombatantBarBrush(shown.EncounterId, you));
    }

    // What a table's skill rows were counted from (FillSkills): the encounter, the history entry (null live; a class, so by
    // reference), the table (-1 the overview, else the fight's index), its window and your amounts in it (the overview's
    // window all of it), you, overhealing, game data and language. A miss alone changes none: it shows with your next hit.
    internal readonly record struct SkillsFill(Guid EncounterId, ArchivedEncounterRecord? Entry, int Table, long From, long To, long Damage, long Healing,
        long EffectiveHealing, int You, bool IncludeOverhealing, int DisplayVersion, System.Globalization.CultureInfo Culture);

    // Your row of the table that holds a skill's row (a click on it, MainWindow.SkillRowTapped): the overview's, the boss
    // fight section's or a listed fight's; SelectCombatantRow then opens your details for that table (FindBossFightIndex).
    internal CombatantRowViewModel? OwnRowOf(SkillMeterRowViewModel skill)
    {
        var rows = Holds(Skills) ? Combatants : Holds(CurrentBossFight.Skills) ? CurrentBossFight.Rows : BossFights.FirstOrDefault(fight => Holds(fight.Skills))?.Rows;
        return rows is not null && rows.TryGetValue(YourTableRowId(), out var own) ? own : null;

        bool Holds(SkillTable table) => table.Rows.TryGetValue(skill.BaseKey, out var row) && ReferenceEquals(row, skill);
    }

    // A skill's hover text as the details have it (CombatantDetailsFlyoutViewModel.DescribeSkill), without its level.
    private SkillTip DescribeSkill(int skillCode)
    {
        var context = DisplayContext;
        var name = context?.ResolveSkillName(skillCode) is { Length: > 0 } resolved ? resolved : skillCode.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return SkillTip.For(skillCode, name, context?.ResolveSkillName(skillCode / 10_000 * 10_000), Localization);
    }

    private string GetBossFightTitle(SceneBossFight fight, bool archived) => BossFightTitle(fight, DisplayContext, Localization, archived);

    // "Boss #1 (Kromede's Desolation)": with the boss's name where the game data knows the boss. A training dummy's:
    // "Dummy #1 (Training Scarecrow)", from its second pull on with the pull's number ("run 2"). The meter's with its own
    // context; a details frame and the MVP frame with theirs.
    internal static string BossFightTitle(SceneBossFight fight, SceneDisplayContext? context, LocalizationService localization, bool archived)
    {
        var number = context is not null && context.TryResolveNpcCode(fight.BossId, out var code) &&
                     context.ResolveNpcCodeCatalogEntry(code) is { Name: { Length: > 0 } name }
            ? $"{fight.BossNumber} ({name})"
            : fight.BossNumber.ToString(System.Globalization.CultureInfo.CurrentCulture);
        if (fight.IsTrainingDummy)
        {
            return fight.Attempt > 1
                ? string.Format(localization["BossFight_DummyRun"], number, fight.Attempt)
                : string.Format(localization["BossFight_Dummy"], number);
        }

        return IsFailed(fight, archived)
            ? string.Format(localization["BossFight_FailedAttempt"], number, fight.Attempt)
            : string.Format(localization["BossFight_Title"], number);
    }

    // The fight graphs' pulls: the boss fights of what the meter shows, live or a history entry, with their events and
    // journal for working one out second by second (see FightGraphsViewModel).
    internal FightGraphSource CreateFightGraphSource()
    {
        return IsViewingArchivedEncounter && SelectedEncounterHistory is { Record: var record } ? CreateFightGraphSource(record, DisplayContext) : CreateLiveFightGraphSource();
    }

    // The live scene's pulls, whatever the meter shows.
    private FightGraphSource CreateLiveFightGraphSource()
    {
        var (scene, snapshot, fights, context) = (_captureService.Scene, _latestLiveSnapshot, _latestLiveFrame.BossFights, LiveContext);
        return new FightGraphSource(
            snapshot.EncounterId,
            scene.SessionStarted,
            snapshot.MapId,
            fights,
            [.. fights.Select(fight => BossFightTitle(fight, context, Localization, archived: false))],
            (players, from, to, since) => scene.CreateFightEvents(snapshot, players, from, to, since),
            () => (scene.Owner.CreateLiveTimelineSegment(out _, out _, out var counted).CreateBoundedSnapshot(), counted),
            _latestLiveFrame.UhsCounted,
            () =>
            {
                var payload = scene.CreateArchivePayload();
                return new ArchivedEncounterRecord { ArchivedAt = payload.SceneStarted.ToLocalTime(), Trigger = "stored", ScenePayload = payload };
            },
            context,
            _latestLiveFrame.SamePlayers ?? NoSamePlayers,
            MapInstanceId: snapshot.MapInstanceId);
    }

    // A history entry's pulls: the meter's (with its context), or a stored run's for the fight graphs' comparison (with a
    // context of its own, as the meter may show something else).
    internal FightGraphSource CreateFightGraphSource(ArchivedEncounterRecord record, SceneDisplayContext? context = null)
    {
        var payload = record.ScenePayload;
        context ??= CreateArchivedDisplayContext(record);
        return new FightGraphSource(
            payload.Snapshot.EncounterId,
            payload.SceneStarted,
            payload.Snapshot.MapId,
            payload.BossFights,
            [.. payload.BossFights.Select(fight => BossFightTitle(fight, context, Localization, archived: true))],
            (_, from, to, _) => new FightEvents(combatantId => payload.CreateMetricEventsWithin(combatantId, from, to)),
            () => (payload.TimelineSegment, payload.UhsCounted),
            payload.UhsCounted,
            () => record,
            context,
            payload.SamePlayers,
            record.Trigger == EncounterArchiveService.TutorialTrigger,
            payload.Snapshot.MapInstanceId);
    }

    // The character playing (as the game said, or remembered from an earlier session): whose runs the fight graphs list.
    internal (int ServerId, string Name)? LocalCharacter => _latestLiveFrame.MetadataRegistry?.LocalPlayerIdentity ?? SettingsFlyout.RememberedLocalPlayer;

    // The own stat table of the last map arrival with the character it came for, once this map's own-character packet named
    // the id it came for (the rotation explorer's stats, asked for each second while it's open): none before the first, from
    // a log-in or another map until its own, while the name is only carried over, claimed or remembered, on a battlefield (a
    // template) or with Light of Protection already in (one log-in of 113 arrivals in the recordings).
    // ponytail: another buff in an arrival's table would count as the character's; none was in 112 of them.
    internal StatsArrival? ArrivalStats =>
        OwnStats.Arrival is { IsTemplate: false, OwnId: > 0 } table && table[StatIds.LightOfProtection] == 0
        && _latestLiveFrame.MetadataRegistry is { LocalPlayerNamedByOwnPacket: true, LocalPlayerIdentity: { } me } registry
        && registry.LocalPlayerEntityId == table.OwnId
            ? new StatsArrival(me.OriginServerId, me.Nickname, table.Values, table.At)
            : null;

    private readonly List<GroupFrameMember> _partyMembers = [];
    private readonly List<GroupFrameAura> _partyAuras = [];

    // The live party as the group frame has it, without the player and members not named yet, by id (the fight graphs'
    // legend before and between pulls); none while a history entry is shown.
    internal int[] PartyMemberIds()
    {
        if (IsViewingArchivedEncounter)
            return [];

        _captureService.Scene.CopyGroupFrameTo(_partyMembers, _partyAuras);
        return [.. _partyMembers.Where(static member => !member.IsLocalPlayer && member.Nickname.Length > 0).Select(static member => member.EntityId).Order()];
    }

    // A stored run's history entry (fight graphs): into the history unless it's there already, and shown in the meter.
    internal void ShowHistoryEntry(ArchivedEncounterRecord record)
    {
        var encounterId = record.ScenePayload.Snapshot.EncounterId;
        if (_encounterArchiveService.Import([record]) > 0)
            RebuildEncounterHistory();
        SelectedEncounterHistory = EncounterHistory.FirstOrDefault(item => item.Record.ScenePayload.Snapshot.EncounterId == encounterId);
    }

    [RelayCommand]
    private void ToggleBossFightList() => IsBossFightListExpanded = !IsBossFightListExpanded;

    private static string FormatPerSecond(double value) => FormatCompact(value, 4, null, "/s");

    internal static string FormatCompact(double value, int significantDigits, string? prefix, string? suffix)
    {
        Span<char> buffer = stackalloc char[32];
        return NumericFormatter.TryFormat(value, buffer, new NumericFormatOptions(true, 1000, significantDigits, "N0", prefix, suffix), out var written)
            ? buffer[..written].ToString()
            : string.Empty;
    }

    private void CaptureFrozenBossProjection(
        Guid encounterId,
        IReadOnlyList<SceneBossFocusSnapshot> snapshots,
        IReadOnlyList<BossDamageContribution> damageContributions)
    {
        _frozenBossFocusSnapshots.Clear();
        for (var i = 0; i < snapshots.Count; i++)
            _frozenBossFocusSnapshots.Add(snapshots[i]);

        _frozenBossDamageContributions.Clear();
        for (var i = 0; i < damageContributions.Count; i++)
            _frozenBossDamageContributions.Add(damageContributions[i]);

        _frozenBossFocusEncounterId = encounterId;
    }

    private void BuildArchivedBossShareProjection(SceneArchivePayload payload)
    {
        _archivedBossFocusSnapshots.Clear();
        _archivedBossDamageContributions.Clear();
        if (payload.Bosses.Count == 0)
            return;

        var latestObservedAtMilliseconds = 0L;
        for (var i = 0; i < payload.Bosses.Count; i++)
            latestObservedAtMilliseconds = Math.Max(latestObservedAtMilliseconds, payload.Bosses[i].LastObservedAtMilliseconds);

        var activeBossIds = new HashSet<int>();
        for (var i = 0; i < payload.Bosses.Count; i++)
        {
            var boss = payload.Bosses[i];
            if (Math.Max(0, latestObservedAtMilliseconds - boss.LastObservedAtMilliseconds) > SceneReadModelOwner.BossFocusVisibilityTimeoutMilliseconds)
                continue;

            activeBossIds.Add(boss.InstanceId);
            _archivedBossFocusSnapshots.Add(new SceneBossFocusSnapshot
            {
                InstanceId = boss.InstanceId,
                Kind = ResolveArchivedBossKind(payload, boss.InstanceId),
                Hp = boss.Hp,
                MaxHp = boss.MaxHp,
                CumulativeLostHp = boss.CumulativeLostHp,
                LastObservedAtMilliseconds = boss.LastObservedAtMilliseconds,
                HasHp = boss.HasHp,
                HasMaxHp = boss.HasMaxHp
            });
        }

        for (var i = 0; i < payload.Pairs.Count; i++)
        {
            var pair = payload.Pairs[i];
            if (pair.TotalDamage <= 0 || !activeBossIds.Contains(pair.Key.TargetId))
                continue;

            _archivedBossDamageContributions.Add(new BossDamageContribution(
                pair.Key.TargetId,
                pair.Key.SourceId,
                pair.TotalDamage,
                pair.LastObserved));
        }

        _archivedBossDamageContributions.Sort(static (left, right) =>
        {
            var comparison = left.BossId.CompareTo(right.BossId);
            return comparison != 0 ? comparison : left.SourceCombatantId.CompareTo(right.SourceCombatantId);
        });
    }

    private static NpcKind ResolveArchivedBossKind(SceneArchivePayload payload, int instanceId)
    {
        for (var i = 0; i < payload.Entities.Count; i++)
        {
            var entity = payload.Entities[i];
            if (entity.EntityId == instanceId)
                return entity.Kind;
        }

        return NpcKind.Boss;
    }

    private void SyncBossFocuses()
    {
        for (var i = BossFocuses.Count - 1; i >= 0; i--)
        {
            var existing = BossFocuses[i];
            var stillPresent = false;
            for (var j = 0; j < _bossFocusDisplayGroups.Count; j++)
            {
                if (_bossFocusDisplayGroups[j].DisplayKey == existing.DisplayKey)
                {
                    stillPresent = true;
                    break;
                }
            }
            if (!stillPresent)
            {
                BossFocuses.RemoveAt(i);
            }
        }

        for (var i = 0; i < _bossFocusDisplayGroups.Count; i++)
        {
            var group = _bossFocusDisplayGroups[i];
            BossFocusViewModel? row = null;
            for (var j = 0; j < BossFocuses.Count; j++)
            {
                if (BossFocuses[j].DisplayKey == group.DisplayKey)
                {
                    row = BossFocuses[j];
                    break;
                }
            }

            if (row is null)
            {
                row = new BossFocusViewModel(
                    _frameBatchService,
                    group.DisplayKey,
                    group.Representative.InstanceId,
                    group.NpcCode,
                    group.InstanceCount,
                    BossFocusDisplayBuilder.NormalizeHpForDisplay(group.Representative.Kind, group.NpcCode, group.Representative.Hp),
                    BossFocusDisplayBuilder.NormalizeHpForDisplay(group.Representative.Kind, group.NpcCode, group.Representative.MaxHp),
                    group.Representative.HasHp,
                    group.Representative.HasMaxHp);
                BossFocuses.Add(row);
            }
            else
            {
                row.Update(
                    group.Representative.InstanceId,
                    group.NpcCode,
                    group.InstanceCount,
                    BossFocusDisplayBuilder.NormalizeHpForDisplay(group.Representative.Kind, group.NpcCode, group.Representative.Hp),
                    BossFocusDisplayBuilder.NormalizeHpForDisplay(group.Representative.Kind, group.NpcCode, group.Representative.MaxHp),
                    group.Representative.HasHp,
                    group.Representative.HasMaxHp);
            }

            row.UpdateSegment(CreateBossSegment(group.Representative));
            var stagger = group.Representative;
            row.UpdateStagger(
                stagger.StaggerMax > 0 ? new ProgressSegment((double)stagger.StaggerCurrent / stagger.StaggerMax, BossStaggerBrush) : null,
                stagger.StaggerMax > 0 ? string.Format(Localization["BossFocus_Stagger"], stagger.StaggerCurrent, stagger.StaggerMax) : string.Empty);
        }
    }

    private static ProgressSegment? CreateBossSegment(SceneBossFocusSnapshot boss)
    {
        if (!boss.HasHp || !boss.HasMaxHp)
            return null;

        var maxHp = Math.Max(1, boss.MaxHp);
        var hpRatio = Math.Clamp(Math.Max(0, boss.Hp) / (double)maxHp, 0d, 1d);
        return hpRatio > 0
            ? new ProgressSegment(hpRatio, BossRemainingHpBrush)
            : null;
    }

    private void RefreshCombatantBossShares(
        IReadOnlyList<BossFocusDisplayGroup> focusGroups,
        IReadOnlyList<BossDamageContribution> damageContributions)
    {
        var scope = BossFocusDisplayBuilder.CreateShareScope(focusGroups);
        var hasBossShareScope = scope.EffectiveHp > 0;
        var hasBossFocusProjection = focusGroups.Count > 0;
        CombatantColumns.SetBossShareColumnVisibility(hasBossFocusProjection);

        if (!hasBossShareScope)
        {
            for (var i = 0; i < Combatants.Count; i++)
                Combatants[i].UpdateBossShare(0);
            return;
        }

        // A boss that gets HP back between its HP updates takes more damage than they show: the shares then split the damage.
        var total = 0L;
        for (var i = 0; i < Combatants.Count; i++)
            total += BossFocusDisplayBuilder.FindAggregateContributionAmount(focusGroups, damageContributions, Combatants[i].Id);
        var bossHp = (double)Math.Max(scope.EffectiveHp, total);
        for (var i = 0; i < Combatants.Count; i++)
        {
            var row = Combatants[i];
            var damage = BossFocusDisplayBuilder.FindAggregateContributionAmount(
                focusGroups,
                damageContributions,
                row.Id);
            row.UpdateBossShare(damage > 0 ? damage / bossHp : 0);
        }
    }

    private void ApplyCombatantMetricDisplaySettings()
    {
        CombatantColumns.ApplyMetricDisplaySettings(
            SettingsFlyout.ShowDamagePerSecondColumn,
            SettingsFlyout.ShowDamageColumn,
            SettingsFlyout.ShowHealingPerSecondColumn,
            SettingsFlyout.ShowHealingColumn,
            SettingsFlyout.ShowDamageTakenColumn,
            SettingsFlyout.ShowUnhealedHealthColumn,
            SettingsFlyout.ShowRecoveryTimeColumn,
            SettingsFlyout.ShowAggroColumn,
            SettingsFlyout.ShowStaggerColumn,
            SettingsFlyout.ShowKillsColumn,
            SettingsFlyout.ShowLastHitsColumn,
            SettingsFlyout.ShowCreditedColumn,
            SettingsFlyout.ShowDeathsColumn,
            SettingsFlyout.ShowTimeAliveColumn,
            SettingsFlyout.ShowDamagePerSecondAliveColumn,
            SettingsFlyout.ShowCombatPowerColumn,
            SettingsFlyout.ShowGearScoreColumn,
            SettingsFlyout.ShowBossShareColumn,
            SettingsFlyout.ShowTotalDamagePerSecond,
            SettingsFlyout.UseCompactMainMetrics);
        CombatantColumns.ShowDeathsBesideName = SettingsFlyout.MeterShowDeaths;
        CombatantColumns.Order = SettingsFlyout.MeterColumnOrder;
        CombatantColumns.SetFooterColumns(SettingsFlyout.FooterColumnsShown, SettingsFlyout.FooterPartyColumnsShown);
        CombatantColumns.SetSkillColumns(SettingsFlyout.SoloColumnsShown);
        // A value just picked for the bar shows at once, not at the next refresh.
        RefreshOwnRow();
    }

    private void RefreshCombatantBars(IReadOnlyList<CombatantRowViewModel> rows, Guid encounterId)
    {
        var maxMetric = 0d;
        for (var i = 0; i < rows.Count; i++)
            maxMetric = Math.Max(maxMetric, BarMetric(rows[i]));

        for (var i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            var ratio = maxMetric > 0 ? BarMetric(row) / maxMetric : 0d;
            row.UpdateBar(ratio, ResolveCombatantBarBrush(encounterId, row.Id));
        }

        // A row without a value ("–", a recovery time without damage taken) has no bar.
        double BarMetric(CombatantRowViewModel row) => ResolveCombatantSortMetric(row) is var value && double.IsNaN(value) ? 0 : value;
    }

    // Settings → DPS meter: Group rows by party counts only with Party numbers on, Add party sum rows only with both (each
    // keeps its own value while the one before is off).
    private bool GroupsByParty => SettingsFlyout.MeterShowPartyNumbers && SettingsFlyout.MeterGroupByParty;

    private bool ShowsPartySums => GroupsByParty && SettingsFlyout.ShowPartySumRows;

    // Each table row's block (PartyRows.GroupOf) and whether its missing HP counted, from the facts of all its ids
    // (SameCharacterIds), its own first: the number of the first with one (its own latest block first), you by any id, a
    // member of your party if any id is, else of your force if any is (as InStatisticsScope takes any id), and counted if
    // any id is in the frame's or entry's counted (all of them in an entry saved before build 122). Grouped at all once any
    // row has a number or a relation: alone, every row is outside and the table looks as before. Your row's number goes to
    // your party's members without one (b125). While Party numbers is off only a pass that puts the blocks to 0, but for
    // the overview's Sum row (Add overview sum row), whose UHS goes by Counted too: then the blocks are 0 and Counted is set.
    private void ResolvePartyGroups()
    {
        var (changed, numbered, numbers) = (false, false, SettingsFlyout.MeterShowPartyNumbers);
        if (!numbers && !SettingsFlyout.ShowOverviewSumRow)
        {
            for (var i = 0; i < Combatants.Count; i++)
            {
                if (Combatants[i].PartyGroup != 0)
                    (Combatants[i].PartyGroup, changed) = (0, true);
            }
        }
        else
        {
            var (context, counted, samePlayers) = (DisplayContext, DisplayedUhsCounted, DisplayedSamePlayers);
            var (grouped, yours) = (false, (byte)0);
            _partyFacts.Clear();
            for (var i = 0; i < Combatants.Count; i++)
            {
                var id = Combatants[i].Id;
                // ponytail: SamePlayerIdsOf walks the whole same-character map for every row and makes a list for each row of
                // several ids, every refresh (scope All in a crowded PvP scene: rows × entries); invert DisplayedSamePlayers
                // once per refresh (first id → its ids) if that shows.
                var ids = SamePlayerIdsOf(samePlayers, id);
                var (number, isYou, relation, rowCounted) = ((byte)0, false, PlayerGroupRelation.Unknown, counted is null);
                for (var j = 0; j < (ids?.Count ?? 1); j++)
                {
                    var each = ids?[j] ?? id;
                    rowCounted |= counted?.ContainsKey(each) == true;
                    if (context is null || !context.TryResolvePcMetadata(each, out var pc))
                        continue;

                    number = number != 0 ? number : pc.Party;
                    isYou |= pc.IsLocalPlayer;
                    relation = relation == PlayerGroupRelation.PartyMember || pc.GroupRelation == PlayerGroupRelation.Unknown ? relation : pc.GroupRelation;
                }

                grouped |= number != 0 || relation != PlayerGroupRelation.Unknown;
                yours = isYou && yours == 0 ? number : yours;
                _partyFacts.Add((number, isYou, relation, rowCounted));
            }

            for (var i = 0; i < Combatants.Count; i++)
            {
                var row = Combatants[i];
                var (number, isYou, relation, rowCounted) = _partyFacts[i];
                var group = numbers ? PartyRows.GroupOf(number, isYou, relation, grouped, yours) : 0;
                if (row.PartyGroup != group || row.Counted != rowCounted)
                    (row.PartyGroup, row.Counted, changed) = (group, rowCounted, true);
                numbered |= row.HasPartyNumber;
            }
        }

        if (changed)
            _partyVersion++;
        // An emptied table (a new map) keeps the boxes' room, so the meter's width doesn't jump at every map.
        CombatantColumns.ShowPartyNumbers = SettingsFlyout.MeterShowPartyNumbers && (Combatants.Count == 0 ? CombatantColumns.ShowPartyNumbers : numbered);
    }

    // The table's order, or a pull's: by the sorted column, and while Group rows by party counts block by block, the blocks
    // by their Sum rows (PartyRows.Rank).
    private void SortRows(KeyedObservableCollection<int, CombatantRowViewModel> rows, PartyRows party)
    {
        if (!GroupsByParty)
        {
            rows.Sort(CompareCombatantRows);
            return;
        }

        party.Rank(rows, CompareCombatantRows);
        rows.Sort(party.ByParty);
    }

    // By the column picked, the highest first or the lowest; ties the most damage first, then by id. Rows without a value
    // ("–") go last either way.
    private int CompareCombatantRows(CombatantRowViewModel left, CombatantRowViewModel right)
    {
        var (leftValue, rightValue) = (ResolveCombatantSortMetric(left), ResolveCombatantSortMetric(right));
        if (double.IsNaN(leftValue) != double.IsNaN(rightValue))
            return double.IsNaN(leftValue) ? 1 : -1;

        var cmp = rightValue.CompareTo(leftValue);
        if (cmp != 0)
            return SettingsFlyout.CombatantSortAscending ? -cmp : cmp;

        cmp = right.Damage.CompareTo(left.Damage);
        return cmp != 0 ? cmp : left.Id.CompareTo(right.Id);
    }

    private double ResolveCombatantSortMetric(CombatantRowViewModel row) =>
        SettingsFlyout.CombatantSortMetric switch
        {
            CombatantSortMetric.TotalDamage => row.Damage,
            CombatantSortMetric.HealingPerSecond => row.HealingPerSecond,
            CombatantSortMetric.TotalHealing => row.Healing,
            CombatantSortMetric.DamageTaken => row.DamageTaken,
            CombatantSortMetric.UnhealedHealth => row.UnhealedHealthSeconds,
            CombatantSortMetric.RecoveryTime => row.RecoveryTime,
            CombatantSortMetric.Aggro => row.AggroShare,
            CombatantSortMetric.Stagger => row.StaggerShare,
            CombatantSortMetric.Kills => row.Kills,
            CombatantSortMetric.LastHits => row.LastHits,
            CombatantSortMetric.Credited => row.Credited,
            CombatantSortMetric.Deaths => row.Deaths,
            CombatantSortMetric.TimeAlive => row.TimeAlive,
            CombatantSortMetric.DamagePerSecondAlive => row.DamagePerSecondAlive,
            CombatantSortMetric.CombatPower => row.CombatPower,
            CombatantSortMetric.GearScore => row.GearScore,
            CombatantSortMetric.BossShare => row.BossShareRatio,
            _ => row.DamagePerSecond
        };

    // What the bottom bar counts (the user's wish, 21 Dec 2026): live in an All fights scene a boss fight going on that you're
    // in (FightGoingOnWithYou), else the table (the dungeon overview), or with it hidden the fight in its place, whoever's (the
    // emptied section before the map's first pull: nothing). A history entry has none going on; with Boss battles only the
    // table is the boss fight. Its rows' DPS added up, its time and your row in it; Taken*, UHS* and Rec.* always you and
    // your party's (PartyHealerTotals, which a fight's Sum row has over the fight).
    private void RefreshFooterTotals(SceneCombatSnapshot snapshot)
    {
        _footerFight = FightGoingOnWithYou(snapshot) ?? (HidesDungeonOverview ? CurrentBossFight : null);
        if (_footerFight is { Sum: var sum } fight)
        {
            (TotalFilteredDamagePerSecond, TotalDamageTaken, TotalUnhealedHealthSeconds, TotalRecoveryTime) =
                (sum.DamagePerSecond, sum.DamageTaken, sum.UnhealedHealthSeconds, sum.RecoveryTime);
            EncounterDuration = fight.Duration;
        }
        else
        {
            var total = 0d;
            for (var i = 0; i < Combatants.Count; i++)
                total += Combatants[i].DamagePerSecond;

            var (unhealed, taken) = PartyHealerTotals(snapshot);
            TotalFilteredDamagePerSecond = total;
            TotalDamageTaken = taken;
            TotalUnhealedHealthSeconds = unhealed;
            TotalRecoveryTime = FightGraph.ShownSeconds(FightTimeline.RecoveryTime(unhealed, taken));
            EncounterDuration = TimeSpan.FromMilliseconds(snapshot.EncounterTime);
        }

        RefreshOwnRow();
    }

    // Live in an All fights scene, a boss fight going on (a training dummy pull while you keep hitting) that's yours: its rows
    // hold yours, and you or your party (InHealerGroup, whatever the Statistics scope) hit its boss, a fight's damage being
    // the damage on its boss. A fight lists anyone in combat while it's on (BossFightTracker.ObserveCombat), so without the
    // hit, fighting or healing near another group's field boss would hand the bar their fight. The section's, else the
    // newest; null for none.
    private BossFightViewModel? FightGoingOnWithYou(SceneCombatSnapshot snapshot)
    {
        if (IsViewingArchivedEncounter || snapshot.Kind == SceneKind.Boss)
            return null;

        var (fights, you) = (_latestLiveFrame.BossFights, (int?)null);
        var (counted, context, samePlayers) = (DisplayedUhsCounted, DisplayContext, DisplayedSamePlayers);
        if (Yours(_currentBossFightIndex, CurrentBossFight))
            return CurrentBossFight;
        for (var i = fights.Count - 1; i >= 0; i--)
        {
            if (BossFights.TryGetValue(i, out var listed) && Yours(i, listed))
                return listed;
        }

        return null;

        // Your row is looked up once, at the first fight going on.
        bool Yours(int index, BossFightViewModel fight) =>
            index >= 0 && index < fights.Count && fights[index].Outcome == BossFightOutcome.Ongoing && fight.Rows.ContainsKey(you ??= YourTableRowId()) &&
            HitByYourParty(fights[index].Snapshot);

        bool HitByYourParty(SceneCombatSnapshot fight)
        {
            foreach (ref readonly var entry in fight.Combatants.AsSpan())
            {
                if (entry.Metrics.DamageAmount > 0 && InHealerGroup(entry.Id, counted, context, samePlayers))
                    return true;
            }

            return false;
        }
    }

    // Your row among the rows the bar counts (_footerFight's, else the table's), looked up only while the bar shows one of
    // your own values, else the blank row.
    private void RefreshOwnRow()
    {
        var you = CombatantColumns.FooterColumns.Length > 0 ? YourTableRowId() : 0;
        OwnRow = (_footerFight?.Rows ?? Combatants).TryGetValue(you, out var own) ? own : _noOwnRow;
    }

    // The id of your row of the table (by any of its ids), 0 while you're not in it; a boss fight's rows go by the same ids.
    // ponytail: walks the rows and, per row, the same-character map, at every refresh while the bar shows a value of yours and
    // again while a fight goes on; keep the row ResolvePartyGroups finds you in (isYou) if that shows.
    private int YourTableRowId()
    {
        var (context, samePlayers) = (DisplayContext, DisplayedSamePlayers);
        for (var i = 0; context is not null && i < Combatants.Count; i++)
        {
            var ids = SamePlayerIdsOf(samePlayers, Combatants[i].Id);
            for (var j = 0; j < (ids?.Count ?? 1); j++)
            {
                if (context.TryResolvePcMetadata(ids?[j] ?? Combatants[i].Id, out var pc) && pc.IsLocalPlayer)
                    return Combatants[i].Id;
            }
        }

        return 0;
    }

    private void EnsureBarBrushScope(Guid encounterId)
    {
        if (_barBrushEncounterId == encounterId)
            return;

        _barBrushEncounterId = encounterId;
        _barBrushSeed = CreateColorSeed(encounterId);
        _barBrushBaseHue = (int)(_barBrushSeed % 360);
        _nextBarHueIndex = 0;
        _combatantBarBrushes.Clear();
    }

    // The bars by class ("Bar colours" with the meter's visuals, at first): the other meter's colours for the Cleric, Sorcerer,
    // Elementalist and Gladiator (teal, steel blue, indigo, plum: #2F6869, #2F5D7D, #3E457D, #683764 there, brought to the
    // bars' brightness here), the other classes evenly on the hues between theirs (OKLab 8°, 46°, 84°, 122°, 160°) as soft
    // (chroma 0.075), about 5 apart in OKLab; the class icon beside the name tells them apart too. A player whose class
    // isn't known yet is slate grey.
    private static readonly Dictionary<CharacterClass, IBrush> ClassBarBrushes = new()
    {
        [CharacterClass.Brawler] = ClassBarBrush("#6D3843"),
        [CharacterClass.Chanter] = ClassBarBrush("#6B3C25"),
        [CharacterClass.Templar] = ClassBarBrush("#5C450E"),
        [CharacterClass.Assassin] = ClassBarBrush("#404D1B"),
        [CharacterClass.Ranger] = ClassBarBrush("#185238"),
        [CharacterClass.Cleric] = ClassBarBrush("#224F50"),
        [CharacterClass.Sorcerer] = ClassBarBrush("#254C67"),
        [CharacterClass.Elementalist] = ClassBarBrush("#3D447B"),
        [CharacterClass.Gladiator] = ClassBarBrush("#673763"),
    };

    private static readonly IBrush UnknownClassBarBrush = ClassBarBrush("#404953");

    private static IBrush ClassBarBrush(string color) => new ImmutableSolidColorBrush(WithLuminance(Color.Parse(color), BarLuminance));

    // A class's bar colour, also the Players in sight frame's.
    internal static IBrush ClassBarBrushOf(CharacterClass? characterClass) =>
        characterClass is { } known && ClassBarBrushes.TryGetValue(known, out var brush) ? brush : UnknownClassBarBrush;

    private IBrush ResolveCombatantBarBrush(Guid encounterId, int combatantId)
    {
        if (SettingsFlyout.BarColorsByClass)
            return ClassBarBrushOf(DisplayContext?.ResolvePcClass(combatantId));

        EnsureBarBrushScope(encounterId);
        if (_combatantBarBrushes.TryGetValue(combatantId, out var brush))
            return brush;

        brush = CreateGeneratedBrush(_nextBarHueIndex++);
        _combatantBarBrushes.Add(combatantId, brush);
        return brush;
    }

    private SolidColorBrush CreateGeneratedBrush(int index)
    {
        var hue = AllocateBarHue(index);
        var variant = MixHash(_barBrushSeed, unchecked((uint)index));
        var saturation = BarColorMinSaturation + BarColorSaturationRange * ((variant & 0xffff) / 65_535d);
        var lightness = BarColorMinLightness + BarColorLightnessRange * (((variant >> 16) & 0xffff) / 65_535d);
        return new SolidColorBrush(WithLuminance(HslColor.ToRgb(hue, saturation, lightness, 1d), BarLuminance));
    }

    // The colour scaled in linear light to the luminance asked for, its hue kept.
    internal static Color WithLuminance(Color color, double luminance)
    {
        static double Linear(byte channel) => channel / 255d is var c && c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        static byte Srgb(double linear) => (byte)Math.Round(255 * (linear <= 0.0031308 ? linear * 12.92 : 1.055 * Math.Pow(linear, 1 / 2.4) - 0.055));
        var (r, g, b) = (Linear(color.R), Linear(color.G), Linear(color.B));
        var scale = luminance / Math.Max(0.2126 * r + 0.7152 * g + 0.0722 * b, 1e-6);
        return Color.FromArgb(color.A, Srgb(Math.Min(1, r * scale)), Srgb(Math.Min(1, g * scale)), Srgb(Math.Min(1, b * scale)));
    }

    private int AllocateBarHue(int index)
    {
        var ring = index / BarHueRingSize;
        var slot = index % BarHueRingSize;
        var offset = GetHueRingOffset(ring);
        return NormalizeHue(_barBrushBaseHue + offset + slot * BarHueGap);
    }

    private static int GetHueRingOffset(int ring)
    {
        if (ring == 0)
            return 0;

        var level = 0;
        var value = ring;
        while (value > 1)
        {
            value >>= 1;
            level++;
        }

        var denominator = 1 << (level + 1);
        var odd = ((ring - (1 << level)) << 1) + 1;
        return BarHueGap * odd / denominator;
    }

    private static int NormalizeHue(int hue)
    {
        hue %= 360;
        return hue < 0 ? hue + 360 : hue;
    }

    private static uint CreateColorSeed(Guid encounterId)
    {
        Span<byte> bytes = stackalloc byte[16];
        encounterId.TryWriteBytes(bytes);
        var hash = 2_166_136_261u;
        for (var i = 0; i < bytes.Length; i++)
            hash = (hash ^ bytes[i]) * 16_777_619u;
        return hash;
    }

    private static uint MixHash(uint hash, uint value)
    {
        hash = (hash ^ (byte)value) * 16_777_619u;
        hash = (hash ^ (byte)(value >> 8)) * 16_777_619u;
        hash = (hash ^ (byte)(value >> 16)) * 16_777_619u;
        return (hash ^ (byte)(value >> 24)) * 16_777_619u;
    }

    private bool ShouldDisplayCombatant(int combatantId, SceneCombatantMetrics data)
    {
        if (!data.IsVisiblePlayerCombatant)
        {
            return false;
        }

        var scope = SettingsFlyout.CombatantStatisticsScope;
        return scope == CombatantStatisticsScope.All
            ? data.CharacterClass is not null
            : InStatisticsScope(combatantId, scope, DisplayContext, DisplayedSamePlayers);
    }

    // Whether the Statistics scope takes a player in by their relation in a context (the meter's, a pull's of the fight
    // graphs): All everyone (the meter also wants a class), else you and your party, with Force its other parties too.
    internal static bool InStatisticsScope(int combatantId, CombatantStatisticsScope scope, SceneDisplayContext? context, IReadOnlyDictionary<int, int> samePlayers)
    {
        if (scope == CombatantStatisticsScope.All)
        {
            return true;
        }

        if (context is null)
        {
            return false;
        }

        // A row of one character's ids (SameCharacterIds) counts if any of them does: one who left your group on this map,
        // a member here still, can come back on an id that isn't one.
        return InScope(combatantId) || SamePlayerIdsOf(samePlayers, combatantId) is { } ids && ids.Exists(InScope);

        bool InScope(int id) =>
            context.TryResolvePcMetadata(id, out var metadata) &&
            (metadata.IsLocalPlayer || scope switch
            {
                CombatantStatisticsScope.Party => metadata.GroupRelation == PlayerGroupRelation.PartyMember,
                CombatantStatisticsScope.Force => metadata.GroupRelation is PlayerGroupRelation.PartyMember or PlayerGroupRelation.ForceMember,
                _ => false
            });
    }

    // Who the healer values add up (the bottom bar's and the fight graphs' UHS*, Taken* and Rec.*, a boss fight's Sum row, a
    // stored run's group values, a live best's), whatever the Statistics scope: whose missing HP counted in the frame or
    // entry (counted, GroupPresence: every id of yours on the map, your party's and your force's members), a row by any of
    // its ids, but not one the registry has in the force's other parties, whom the scene counts, as an entry saved by
    // 1.0.122 did. Not by who is you now: an id of yours the registry took another for (a group row naming your character
    // on the next map's id just before the map change, two battlefield recordings: 915,905 and 396,021 HP·s) counts as it
    // counted, as does a member's id another player was named on since. An entry saved before build 122 knows no one who
    // counted: the Party scope's players.
    internal static bool InHealerGroup(int combatantId, IReadOnlyDictionary<int, UhsCount>? counted, SceneDisplayContext? context, IReadOnlyDictionary<int, int> samePlayers)
    {
        if (counted is null)
        {
            return InStatisticsScope(combatantId, CombatantStatisticsScope.Party, context, samePlayers);
        }

        return Counts(combatantId) || SamePlayerIdsOf(samePlayers, combatantId) is { } ids && ids.Exists(Counts);

        // ponytail: by the relation the registry has last. A member moved from your party to another party of the force keeps
        // their party row, so they count in your party's values for the whole scene, also while in the other party (their box
        // and that party's Sum row show the new one; fixture 20260702200648, and the user's force run of 11 Dec 2026, where
        // from build 125 a member who left your party and came back into the other one shows there: your party's Sum row
        // then adds up less than the bottom bar's UHS*); one who came into your party from another brings their part from
        // before; a force member's id another player was named on since counts as it counted (0 in 69 recordings). Count by
        // the time of the move, or leave out an id whose own number isn't yours: due, now that moves showed up.
        bool Counts(int id) =>
            counted.ContainsKey(id) &&
            !(context is not null && context.TryResolvePcMetadata(id, out var metadata) && metadata.GroupRelation == PlayerGroupRelation.ForceMember);
    }

    // The healer values' sums (the bottom bar's UHS*, Taken* and Rec.*, a boss fight's Sum row) are always you and your
    // party's (InHealerGroup), whatever scope is picked (the user's wish, 10 Dec 2026: they tell how well the party's healer
    // heals): their UHS, and the damage taken while it counted of those with UHS, which the recovery time divides by (all
    // of it in an entry saved before build 122).
    private (double Unhealed, double Taken) PartyHealerTotals(SceneCombatSnapshot snapshot)
    {
        var savedBeforeUhsRule = ShowsEntrySavedBeforeUhsRule;
        var (counted, context, samePlayers) = (DisplayedUhsCounted, DisplayContext, DisplayedSamePlayers);
        var (unhealed, taken) = (0d, 0d);
        foreach (ref readonly var entry in snapshot.Combatants.AsSpan())
        {
            var data = entry.Metrics;
            if (data.UnhealedHealthSeconds <= 0 || !data.IsVisiblePlayerCombatant || !InHealerGroup(entry.Id, counted, context, samePlayers))
                continue;

            unhealed += data.UnhealedHealthSeconds;
            taken += savedBeforeUhsRule ? data.DamageTakenAmount : data.CountedDamageTakenAmount;
        }

        return (unhealed, taken);
    }

    public async ValueTask DisposeAsync()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        // A run still on as the overlay ends is kept as far as it went, and a save that failed (that one, a note typed just
        // before) is tried again.
        _playerHistory?.End(DateTimeOffset.Now);
        _playerHistory?.Store.Flush();
        _captureService.StatusChanged -= OnCaptureStatusChanged;
        _captureService.RttResolved -= OnRttResolved;
        _processPortDiscoveryService.Discovered -= OnProcessPortChanged;
        _processPortDiscoveryService.Removed -= OnProcessPortChanged;
        _languageService.LanguageChanged -= OnLanguageChanged;
        _gameResourceService.ResourcesChanged -= OnResourcesChanged;
        _encounterArchiveService.HistoryChanged -= OnEncounterHistoryChanged;
        SettingsFlyout.PropertyChanged -= OnSettingsFlyoutPropertyChanged;
        foreach (var panel in _popOuts.ToArray())
            CloseDetailsPopOut(panel);
        foreach (var review in _reviews.ToArray())
            CloseBossReview(review);
        _combatantDetails.Dispose();
        await StopCaptureAsync().ConfigureAwait(false);
        await _processPortDiscoveryService.DisposeAsync().ConfigureAwait(false);
    }

    private void ApplyLocalizedUiText()
    {
        Status = Localization["Status_Ready"];
        NumericStableWidthScopeKey = _displayedSnapshot.EncounterId;
        EncounterDuration = TimeSpan.Zero;
        RoundTripTimeMilliseconds = 0;
        LiveSceneMapId = _displayedSnapshot.MapId;
        UpdateDisplayContext(_displayedSnapshot);
    }

    private void RebuildEncounterHistory()
    {
        var selectedId = SelectedEncounterHistory?.Record.Id;
        EncounterHistory.Clear();
        foreach (var record in _encounterArchiveService.History)
        {
            var displayContext = CreateArchivedDisplayContext(record);
            var archivedAt = record.ArchivedAt.ToLocalTime();
            EncounterHistory.Add(new EncounterHistoryItemViewModel(
                record,
                displayContext,
                displayContext.ResolveSceneName(record.ScenePayload.Kind, record.ScenePayload.Snapshot.MapId, record.ScenePayload.BossNpcCodes),
                archivedAt.ToString(archivedAt.Date == DateTime.Today ? "HH:mm:ss" : "MM-dd HH:mm")));
        }

        SelectedEncounterHistory = EncounterHistory.FirstOrDefault(x => x.Record.Id == selectedId);
    }

    internal void RenameEncounterHistory(EncounterHistoryItemViewModel item, string? name)
        => _encounterArchiveService.Rename(item.Record, name);

    // Each entry holds its own events, so removing it frees them; the memory goes back right away, not at some later
    // collection.
    internal void RemoveEncounterHistory(EncounterHistoryItemViewModel item)
    {
        if (IsViewingArchivedEncounter && ReferenceEquals(SelectedEncounterHistory?.Record, item.Record))
            ReturnToLive();
        _encounterArchiveService.Remove(item.Record);
        ReleaseMemoryAfterRebuild();
    }

    internal void ClearEncounterHistory()
    {
        if (IsViewingArchivedEncounter)
            ReturnToLive();
        _encounterArchiveService.Clear();
        ReleaseMemoryAfterRebuild();
    }

    // The history list is rebuilt at normal priority; after that nothing holds the entries.
    private static void ReleaseMemoryAfterRebuild() =>
        Dispatcher.UIThread.Post(static () => GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true), DispatcherPriority.Background);

    // Shows the newest imported entry, like a freshly archived one.
    internal void ImportEncounterHistory(IReadOnlyList<ArchivedEncounterRecord> records)
    {
        if (_encounterArchiveService.Import(records) == 0)
            return;

        RebuildEncounterHistory();
        SelectedEncounterHistory = EncounterHistory.FirstOrDefault();
    }

    private void UpdateDisplayContext(SceneCombatSnapshot snapshot)
    {
        var isArchived = IsViewingArchivedEncounter && SelectedEncounterHistory is not null;
        var archivedRecord = isArchived ? SelectedEncounterHistory!.Record : null;
        var metadataRegistry = isArchived ? null : _latestLiveFrame.MetadataRegistry;
        var metadataRevision = metadataRegistry?.Revision ?? -1;
        if (ReferenceEquals(_displayContextSnapshot, snapshot) &&
            ReferenceEquals(_displayContextArchivedRecord, archivedRecord) &&
            ReferenceEquals(_displayContextMetadataRegistry, metadataRegistry) &&
            _displayContextBuiltVersion == _displayContextVersion &&
            _displayContextMetadataRevision == metadataRevision &&
            _displayContextIsArchived == isArchived)
        {
            return;
        }

        // A live snapshot with the same players reads the same (SceneDisplayContext.ReadsSameAs): the context stays, so the
        // meter's and the details' names aren't all looked up again. The change still goes out at the flush, as a new
        // context's would (OnPropertyChanged).
        if (!isArchived && !_displayContextIsArchived && _displayContext is { } kept &&
            ReferenceEquals(_displayContextMetadataRegistry, metadataRegistry) &&
            _displayContextBuiltVersion == _displayContextVersion &&
            ReferenceEquals(_displayContextCulture, _languageService.CurrentCulture) &&
            _displayContextMetadataRevision == metadataRevision &&
            kept.ReadsSameAs(snapshot))
        {
            _displayContextSnapshot = snapshot;
            _displayContextKept = true;
            QueueFramePropertyChanged(nameof(DisplayContext));
            return;
        }

        _displayContextKept = false;
        _displayContextCulture = _languageService.CurrentCulture;
        _displayContextSnapshot = snapshot;
        _displayContextArchivedRecord = archivedRecord;
        _displayContextBuiltVersion = _displayContextVersion;
        _displayContextMetadataRevision = metadataRevision;
        _displayContextMetadataRegistry = metadataRegistry;
        _displayContextIsArchived = isArchived;
        DisplayContext = isArchived
            ? CreateArchivedDisplayContext(archivedRecord!)
            : CreateDisplayContext(snapshot, SceneIdentityScope.Empty, metadataRegistry);
        _combatantDetails.DisplayContext = DisplayContext;
    }

    // The flush of a kept context (UpdateDisplayContext): if the registry moved since it was built (a details frame, or
    // another window applying the journal this frame) or the language changed since the refresh, the meter gets a new one
    // now, so its names are looked up again at this flush as with a new context. The details looked theirs up when it was
    // kept, before anything moved.
    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        if (_displayContextKept && e.PropertyName == nameof(DisplayContext))
        {
            _displayContextKept = false;
            if (_displayContext is { MetadataRegistry: { } registry } kept &&
                (registry.Revision != _displayContextMetadataRevision || !ReferenceEquals(_displayContextCulture, _languageService.CurrentCulture)))
                _displayContext = new SceneDisplayContext(kept.IdentityScope, registry, _displayContextSnapshot, kept.Resources, kept.UnknownSceneName);
        }

        base.OnPropertyChanged(e);
    }

    // The live scene's names as the meter has them, also while it shows a history entry.
    private SceneDisplayContext? LiveContext =>
        IsViewingArchivedEncounter ? CreateDisplayContext(_latestLiveSnapshot, SceneIdentityScope.Empty, _latestLiveFrame.MetadataRegistry) : DisplayContext;

    private SceneDisplayContext CreateArchivedDisplayContext(ArchivedEncounterRecord record)
        => CreateDisplayContext(record.ScenePayload.Snapshot, record.ScenePayload.IdentityScope, null);

    internal ScenePlaybackOpenContext CreateLivePlaybackContext()
    {
        var source = _captureService.Scene.CreatePlaybackSource(out var metadataRegistry);
        var displayContext = CreateDisplayContext(source.CreateSnapshot(), SceneIdentityScope.Empty, metadataRegistry);
        return new ScenePlaybackOpenContext(source, displayContext);
    }

    internal static ScenePlaybackOpenContext CreatePlaybackContext(EncounterHistoryItemViewModel item)
        => new(new ArchivedScenePlaybackSource(item.Record.ScenePayload), item.DisplayContext);

    private SceneDisplayContext CreateDisplayContext(SceneCombatSnapshot snapshot, SceneIdentityScope scope, RuntimeMetadataRegistry? metadataRegistry)
        => new(scope, metadataRegistry, snapshot, _gameResourceService, Localization["Scene_Unknown"]);

    private ArchivedEncounterRecord? CloseCurrentArchiveScope(string trigger, bool isAutomatic)
    {
        DrainPendingBossArchives();
        var payload = _captureService.Scene.ArchiveAndReset(StartNewScene);
        return _encounterArchiveService.Archive(payload, trigger, isAutomatic);
    }

    // A reset's or a kind switch's new scene starts on the capture clock, which stamps its entries (map changes start on
    // their packet's time). The wall clock can stand apart from it, after a time sync: ahead, the first seconds' entries
    // would all count as the scene's start; behind, they would come late.
    private DateTimeOffset StartNewScene()
    {
        RawPacketDump.RotateLogs();
        return _captureService.CaptureNow;
    }

    private void ResetLiveModels(Func<DateTimeOffset> resolveSessionStarted)
    {
        _captureService.Scene.Reset(resolveSessionStarted);
    }

    private void ChangeSceneKind()
    {
        if (_isDisposed || _suppressRefresh || _captureService.Scene.Kind == SettingsFlyout.SceneKind)
            return;

        _suppressRefresh = true;
        try
        {
            DrainPendingBossArchives();
            var archive = _captureService.Scene.ChangeKind(SettingsFlyout.SceneKind, StartNewScene, archiveCurrent: true);
            if (archive is { } payload)
                _encounterArchiveService.Archive(payload, "scene-kind-change", isAutomatic: true);
            ResetLivePresentation();
        }
        finally
        {
            _suppressRefresh = false;
        }
    }

    private void DrainPendingBossArchives()
    {
        while (_captureService.Scene.TryDequeuePendingArchive(out var payload))
            _encounterArchiveService.Archive(payload, "boss-encounter-completed", isAutomatic: true);
    }

    // A new map starts the meter empty, with "Boss battles only" too (it kept showing the last map's boss fight until the
    // next pull before); the last map's fights go to the history.
    private void DrainMapTransitionArchives()
    {
        while (_captureService.Scene.TryDequeueMapTransition(out var payload))
        {
            RawPacketDump.RotateLogs();
            if (payload is not null)
                _encounterArchiveService.Archive(payload, "map-transition", isAutomatic: true);
        }
    }

    private bool ShouldReturnToLiveAfterBoss(SceneCombatSnapshot liveSnapshot) =>
        IsViewingArchivedEncounter &&
        liveSnapshot.Kind == SceneKind.Boss &&
        liveSnapshot.BossFocuses.Count > 0;

    private void ResetLivePresentation()
    {
        _latestLiveSnapshot = new SceneCombatSnapshot();
        _displayedSnapshot = new SceneCombatSnapshot();
        _latestLiveFrame = new SceneReadModelFrame();
        Combatants.Clear();
        // The table's list with the parties' Sum rows too: emptied without a refresh, while not capturing none follows.
        _meterParty.Clear();
        // So are its skills; the boss fights keep theirs, and the meter's width with them.
        ShowsSkills = false;
        Skills.Clear();
        CombatantColumns.ShowsSkillTables = CurrentBossFight.ShowsSkills || BossFights.Any(static fight => fight.ShowsSkills);
        TotalFilteredDamagePerSecond = 0;
        TotalDamageTaken = 0;
        TotalUnhealedHealthSeconds = 0;
        TotalRecoveryTime = double.NaN;
        (OwnRow, _footerFight) = (_noOwnRow, null);
        _flyoutPanel.BuffUptimeShown = null;
        _flyoutPanel.SpecializationsShown = null;
        _flyoutPanel.TimeAliveShown = null;
        CombatantDetails.Clear();
        ClearBossFocusProjection();
        ApplyCombatantMetricDisplaySettings();
        CombatantColumns.SetBossShareColumnVisibility(false);
        SelectedCombatant = null;
        SelectedEncounterHistory = null;
        IsViewingArchivedEncounter = false;
        ApplyLocalizedUiText();
    }

    private void ClearBossFocusProjection()
    {
        BossFocuses.Clear();
        _bossFocusDisplayGroups.Clear();
        _bossFocusDisplayCandidates.Clear();
        _frozenBossFocusSnapshots.Clear();
        _frozenBossDamageContributions.Clear();
        _frozenBossFocusEncounterId = Guid.Empty;
    }

    // A details panel's view takes the settings it shows by. Opening its Buffs or Digital twin tab works out what it shows
    // (see RefreshBuffUptime, RefreshSeenSpecializations and RefreshDigitalTwin); the twin tab's "Use last battle's skill
    // levels" is the setting.
    private void Wire(DetailsPanel panel)
    {
        var view = panel.View;
        view.EncounterTimeDisplayFormat = SettingsFlyout.EncounterTimeDisplayFormat;
        view.IncludeOverhealing = SettingsFlyout.IncludeOverhealing;
        view.UseSeenSkillLevels = SettingsFlyout.UseSeenSkillLevels;
        view.ShowsTwinTab = SettingsFlyout.TwinLibraryFeatureEnabled;
        view.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(CombatantDetailsFlyoutViewModel.IsBuffsSelected) && view.IsBuffsSelected)
            {
                panel.BuffUptimeShown = null;
                Refresh(panel);
            }
            else if (e.PropertyName == nameof(CombatantDetailsFlyoutViewModel.IsTwinSelected) && view.IsTwinSelected)
            {
                panel.SpecializationsShown = null;
                Refresh(panel);
            }
            else if (e.PropertyName == nameof(CombatantDetailsFlyoutViewModel.UseSeenSkillLevels))
                SettingsFlyout.UseSeenSkillLevels = view.UseSeenSkillLevels;
        };
        view.TwinLookUpRequested += () =>
        {
            if (panel.TwinShown is { } shown && SettingsFlyout.TwinLibraryFeatureEnabled)
                _digitalTwins?.Request(shown.ServerId, shown.Name, again: true);
        };
        // The hover texts of the player's skills in the details take their levels from the player's twin.
        if (_digitalTwins is not null)
            view.SkillLevels = (casterId, skillCode) => CasterSkillLevel(panel, casterId, skillCode);
    }

    // A panel's details again, as they're shown: the flyout's by the meter's selection, a frame's by its own.
    private void Refresh(DetailsPanel panel)
    {
        if (panel == _flyoutPanel)
            RefreshCombatantDetails();
        else
            RefreshPopOut(panel, force: false);
    }

    // The flyout's panel and the frames'.
    private DetailsPanel[] Panels => [_flyoutPanel, .. _popOuts];

    private void RefreshCombatantDetails(bool forceRefresh = false)
    {
        _flyoutPanel.CombatantId = SelectedCombatant?.Id ?? 0;
        _flyoutPanel.Record = IsViewingArchivedEncounter ? SelectedEncounterHistory?.Record : null;
        if (SelectedCombatant is null)
        {
            CombatantDetails.Deactivate();
            return;
        }

        if (_detailFightIndex >= 0)
        {
            IReadOnlyList<SceneBossFight> fights = IsViewingArchivedEncounter
                ? SelectedEncounterHistory?.Record.ScenePayload.BossFights ?? (IReadOnlyList<SceneBossFight>)[]
                : _latestLiveFrame.BossFights;
            if (_displayedSnapshot.EncounterId == _detailFightEncounterId && _detailFightIndex < fights.Count)
            {
                RefreshBossFightDetails(fights[_detailFightIndex], forceRefresh);
                return;
            }

            // Another encounter is shown now: back to the whole of it.
            _detailFightIndex = -1;
            forceRefresh = true;
        }

        CombatantDetails.ScopeText = null;
        var encounterContextId = IsViewingArchivedEncounter
            ? SelectedEncounterHistory?.Record.ScenePayload.Snapshot.EncounterId ?? Guid.Empty
            : _displayedSnapshot.EncounterId;

        var snapshot = IsViewingArchivedEncounter && SelectedEncounterHistory is not null
            ? SelectedEncounterHistory.Record.ScenePayload.Snapshot
            : _displayedSnapshot;

        if (IsViewingArchivedEncounter && SelectedEncounterHistory is { } history)
        {
            var detail = history.Record.ScenePayload.CreateDetailDelta(SelectedCombatant.Id);
            CombatantDetails.SelectSceneEncounterCombatant(encounterContextId, SelectedCombatant.Id, snapshot, detail, forceRefresh);
            RefreshBuffUptime(_flyoutPanel, snapshot, SelectedCombatant.Id, forceRefresh);
            RefreshSeenSpecializations(_flyoutPanel, snapshot, SelectedCombatant.Id, forceRefresh);
            RefreshTimeAlive(_flyoutPanel, snapshot, SelectedCombatant.Id, forceRefresh);
            RefreshDigitalTwin(_flyoutPanel);
            return;
        }

        if (!IsViewingArchivedEncounter)
        {
            var selectedCombatantId = SelectedCombatant.Id;
            var detailContextChanged = _latestLiveFrame.DetailCombatantId != selectedCombatantId ||
                                       _latestLiveFrame.DetailUpdate.CombatantId != selectedCombatantId;
            var requiresFullDetail = forceRefresh || detailContextChanged;
            if (requiresFullDetail)
            {
                _latestLiveFrame = CreateLiveFrame(selectedCombatantId, forceDetailRefresh: true);
                _latestLiveSnapshot = _latestLiveFrame.Snapshot;
                _displayedSnapshot = _latestLiveFrame.Snapshot;
                snapshot = _displayedSnapshot;
            }

            CombatantDetails.SelectLiveSceneEncounterCombatant(snapshot.EncounterId, selectedCombatantId, snapshot, _latestLiveFrame.DetailUpdate, requiresFullDetail);
            RefreshBuffUptime(_flyoutPanel, snapshot, selectedCombatantId, requiresFullDetail);
            RefreshSeenSpecializations(_flyoutPanel, snapshot, selectedCombatantId, requiresFullDetail);
            RefreshTimeAlive(_flyoutPanel, snapshot, selectedCombatantId, requiresFullDetail);
            RefreshDigitalTwin(_flyoutPanel);
            return;
        }

        _flyoutPanel.BuffUptimeShown = null;
        _flyoutPanel.SpecializationsShown = null;
        _flyoutPanel.TimeAliveShown = null;
        CombatantDetails.Clear();
    }

    // The details' Buffs tab, over what they cover (the encounter, or one boss fight), from the journal: the history entry's,
    // or the live one, then again at most every 2 s. Worked out off the UI thread, and only while the tab is open.
    private void RefreshBuffUptime(DetailsPanel panel, SceneCombatSnapshot scope, int combatantId, bool forceRefresh)
    {
        if (!panel.View.IsBuffsSelected)
            return;

        var archived = panel.Record is not null;
        (Guid, long, long, int) key = (scope.EncounterId, scope.EncounterStartTime, archived ? scope.EncounterEndTime : 0, combatantId);
        var now = Environment.TickCount64;
        if (!forceRefresh && panel.BuffUptimeShown == key && (archived || now - panel.BuffUptimeComputedAt < 2_000))
            return;

        panel.BuffUptimeShown = key;
        panel.BuffUptimeComputedAt = now;
        var segment = archived
            ? panel.Record!.ScenePayload.TimelineSegment
            : _captureService.Scene.Owner.CreateLiveTimelineSegment().CreateBoundedSnapshot();
        var players = (panel.Record?.ScenePayload.Snapshot ?? _latestLiveSnapshot).Combatants.AsSpan().ToArray()
            .Where(static c => c.Metrics.IsVisiblePlayerCombatant).Select(static c => c.Id).ToHashSet();
        var (from, to, range) = (scope.EncounterStartTime, scope.EncounterEndTime, SettingsFlyout.GroupFrameRangeMeters);
        panel.BuffUptimeCancellation?.Cancel();
        var cancellation = panel.BuffUptimeCancellation = new CancellationTokenSource();
        Task.Run(() => Cloris.Aion2Flow.SceneRuntime.Stores.BuffUptime.Compute(segment, from, to, players, range, cancellation.Token), cancellation.Token).ContinueWith(
            task => Dispatcher.UIThread.Post(() =>
            {
                if (task.IsCompletedSuccessfully && !cancellation.IsCancellationRequested && panel.CombatantId == combatantId)
                    panel.View.ShowBuffUptime(task.Result, combatantId, (casterId, skillCode) => CasterSkillLevel(panel, casterId, skillCode));
            }),
            TaskScheduler.Default);
    }

    // The meter's Time alive column (the user's wish, 8 Dec 2026) and DPS alive (13 Dec 2026), only while one is shown, in the
    // table or the bottom bar (build 142), or the meter goes by one: everyone's dead stretches in the entry shown, read in one
    // pass off the UI thread (TimeAlive.ReadAll), a history entry's once, the live scene's at most every 2 s, each read going
    // on from the last; the table's rows and its boss fights' take theirs from it, each over its own time (DeadMillisecondsOf),
    // and the meter shows again once one is in. Another entry shows "–" until its read is in; a read for an entry no longer
    // shown is dropped.
    private void RefreshTimeAliveColumn(SceneCombatSnapshot snapshot)
    {
        if (!SettingsFlyout.ShowTimeAliveColumn && !SettingsFlyout.ShowDamagePerSecondAliveColumn
            && SettingsFlyout.CombatantSortMetric is not (CombatantSortMetric.TimeAlive or CombatantSortMetric.DamagePerSecondAlive)
            && !Array.Exists(CombatantColumns.FooterColumns, static column => column is CombatantSortMetric.TimeAlive or CombatantSortMetric.DamagePerSecondAlive))
        {
            if (_timeAliveShown is not null)
            {
                _timeAliveCancellation?.Cancel();
                (_timeAliveRead, _timeAliveShown, _timeAliveTask) = (null, null, null);
                _timeAliveVersion++;
            }

            return;
        }

        var record = IsViewingArchivedEncounter ? SelectedEncounterHistory?.Record : null;
        (Guid, ArchivedEncounterRecord?) key = (snapshot.EncounterId, record);
        var now = Environment.TickCount64;
        if (_timeAliveShown == key && (record is not null || now - _timeAliveReadAt < 2_000 || _timeAliveTask is { IsCompleted: false }))
            return;

        if (_timeAliveShown != key)
        {
            _timeAliveCancellation?.Cancel();
            (_timeAliveRead, _timeAliveShown, _timeAliveTask) = (null, null, null);
            _timeAliveVersion++;
        }

        var encounterId = snapshot.EncounterId;
        var segment = record is not null ? record.ScenePayload.TimelineSegment
            : _captureService.Scene.Owner.CreateLiveTimelineSegment(out encounterId, out _).CreateBoundedSnapshot();
        // Live, the scene's own journal: one a reset has moved on to waits for its snapshot.
        if (encounterId != snapshot.EncounterId)
            return;

        (_timeAliveShown, _timeAliveReadAt) = (key, now);
        var resume = _timeAliveRead;
        var cancellation = _timeAliveCancellation = new CancellationTokenSource();
        var read = Task.Run(() => TimeAlive.ReadAll(segment, resume, token: cancellation.Token), cancellation.Token);
        _timeAliveTask = read;
        read.ContinueWith(
            task => Dispatcher.UIThread.Post(() =>
            {
                if (_isDisposed || !task.IsCompletedSuccessfully || cancellation.IsCancellationRequested || _timeAliveShown != key)
                    return;

                _timeAliveRead = task.Result;
                _timeAliveVersion++;
                RefreshDisplayedSnapshot();
            }),
            TaskScheduler.Default);
    }

    // A row's dead milliseconds of its snapshot's time (the table's, or a boss fight's), from the column's read, as the details
    // count them (CombatantRowViewModel.ShowAlive); null ("–") without HP of theirs, without a time (the details show none
    // then), or until the read is in. A row of one character on several ids goes by all of them (TimeAlive.DeadMilliseconds).
    private long? DeadMillisecondsOf(int combatantId, SceneCombatSnapshot scope)
    {
        if (scope.EncounterTime <= 0 || _timeAliveRead is not { } read)
            return null;

        var (from, to) = (scope.EncounterStartTime, scope.EncounterStartTime + scope.EncounterTime);
        return SamePlayerIdsOf(DisplayedSamePlayers, combatantId) is { } ids
            ? TimeAlive.DeadMilliseconds(ids.Select(id => read.Entities.GetValueOrDefault(id)).OfType<DeadStretches>(), from, to)
            : read.DeadMilliseconds(combatantId, from, to);
    }

    private static readonly IReadOnlyDictionary<int, int> NoSamePlayers = new Dictionary<int, int>();

    // One character's other ids and the row each counts under, in the entry shown (SameCharacterIds).
    private IReadOnlyDictionary<int, int> DisplayedSamePlayers =>
        (IsViewingArchivedEncounter ? SelectedEncounterHistory?.Record.ScenePayload.SamePlayers : _latestLiveFrame.SamePlayers) ?? NoSamePlayers;

    // Whose missing HP counted when in the entry shown (GroupPresence); none in one saved before build 122.
    private IReadOnlyDictionary<int, UhsCount>? DisplayedUhsCounted =>
        IsViewingArchivedEncounter ? SelectedEncounterHistory?.Record.ScenePayload.UhsCounted : _latestLiveFrame.UhsCounted;

    // All the ids a row counts as one character, its own first; null for a row of one id.
    private static List<int>? SamePlayerIdsOf(IReadOnlyDictionary<int, int> samePlayers, int combatantId)
    {
        if (samePlayers.Count == 0)
            return null;

        List<int>? ids = null;
        foreach (var (id, first) in samePlayers)
        {
            if (first == combatantId)
                (ids ??= [combatantId]).Add(id);
        }

        return ids;
    }

    // The details' Time alive (see TimeAlive) over what they cover, on every tab: a history entry's worked out once, the
    // live scene's at most every 2 s, each read going on from the last; off the UI thread. Another stretch or player shows
    // nothing until it's known.
    // ponytail: each panel reads on its own, the first time from the scene's start (0.1 s for 3.3 M entries); share the
    // reads between panels of the same player if many open frames make that show.
    private void RefreshTimeAlive(DetailsPanel panel, SceneCombatSnapshot scope, int combatantId, bool forceRefresh)
    {
        var archived = panel.Record is not null;
        (Guid, long, long, int) key = (scope.EncounterId, scope.EncounterStartTime, archived ? scope.EncounterEndTime : 0, combatantId);
        var now = Environment.TickCount64;
        if (!forceRefresh && panel.TimeAliveShown == key && (archived || now - panel.TimeAliveComputedAt < 2_000))
            return;

        if (panel.TimeAliveShown != key)
            panel.View.TimeAliveText = null;
        panel.TimeAliveShown = key;
        panel.TimeAliveComputedAt = now;
        var segment = archived
            ? panel.Record!.ScenePayload.TimelineSegment
            : _captureService.Scene.Owner.CreateLiveTimelineSegment().CreateBoundedSnapshot();
        var (from, to, total, resume) = (scope.EncounterStartTime, scope.EncounterStartTime + scope.EncounterTime, scope.EncounterTime, panel.TimeAliveRead);
        panel.TimeAliveCancellation?.Cancel();
        var cancellation = panel.TimeAliveCancellation = new CancellationTokenSource();
        // One character on several ids: everyone's read, theirs together (TimeAlive.DeadMilliseconds).
        if (SamePlayerIdsOf((archived ? panel.Record!.ScenePayload.SamePlayers : _latestLiveFrame.SamePlayers) ?? NoSamePlayers, combatantId) is { } ids)
        {
            var resumeAll = panel.TimeAliveAllRead;
            Task.Run(() => TimeAlive.ReadAll(segment, resumeAll, archived ? to : long.MaxValue, cancellation.Token), cancellation.Token).ContinueWith(
                task => Dispatcher.UIThread.Post(() =>
                {
                    if (!task.IsCompletedSuccessfully || cancellation.IsCancellationRequested || panel.CombatantId != combatantId)
                        return;

                    panel.TimeAliveAllRead = task.Result;
                    panel.View.ShowTimeAlive(TimeAlive.DeadMilliseconds(ids.Select(id => task.Result.Entities.GetValueOrDefault(id)).OfType<DeadStretches>(), from, to), total);
                }),
                TaskScheduler.Default);
            return;
        }

        Task.Run(() => TimeAlive.Read(segment, combatantId, resume, archived ? to : long.MaxValue, cancellation.Token), cancellation.Token).ContinueWith(
            task => Dispatcher.UIThread.Post(() =>
            {
                if (!task.IsCompletedSuccessfully || cancellation.IsCancellationRequested || panel.CombatantId != combatantId)
                    return;

                panel.TimeAliveRead = task.Result;
                panel.View.ShowTimeAlive(task.Result.DeadMilliseconds(from, to), total);
            }),
            TaskScheduler.Default);
    }

    // The twin tab's specializations over what the details cover (see SkillSpecializationCodes.Read), from the journal
    // like RefreshBuffUptime: the history entry's, or the live one at most every 2 s; off the UI thread, only while the tab
    // is open. With them the skill levels the game sent for the player (see SeenSkillLevels.Read) from the scene's start to
    // the end of what's shown, so the zone-in passives count and a later fight's levels don't, and their stigmas' ranges
    // from the specializations shown (see SkillSpecializations.StigmaLevelRange); none on a battlefield, where every level
    // reads 20 (see SeenSkillLevels.IsBattlefield).
    private void RefreshSeenSpecializations(DetailsPanel panel, SceneCombatSnapshot scope, int combatantId, bool forceRefresh)
    {
        if (!panel.View.IsTwinSelected)
            return;

        var archived = panel.Record is not null;
        (Guid, long, long, int) key = (scope.EncounterId, scope.EncounterStartTime, archived ? scope.EncounterEndTime : 0, combatantId);
        var now = Environment.TickCount64;
        if (!forceRefresh && panel.SpecializationsShown == key && (archived || now - panel.SpecializationsComputedAt < 2_000))
            return;

        panel.SpecializationsShown = key;
        panel.SpecializationsComputedAt = now;
        var segment = archived
            ? panel.Record!.ScenePayload.TimelineSegment
            : _captureService.Scene.Owner.CreateLiveTimelineSegment().CreateBoundedSnapshot();
        var (mapId, started) = archived
            ? (panel.Record!.ScenePayload.Snapshot.MapId, panel.Record.ScenePayload.SceneStarted)
            : (_latestLiveSnapshot.MapId, _captureService.Scene.SessionStarted);
        var (from, to) = (scope.EncounterStartTime, scope.EncounterEndTime);
        panel.SpecializationsCancellation?.Cancel();
        var cancellation = panel.SpecializationsCancellation = new CancellationTokenSource();
        // ponytail: two passes over the journal; fold them into one if the live tab lags.
        Task.Run(() =>
            {
                var specializations = SkillSpecializationCodes.Read(segment, combatantId, from, to, SkillSpecializations.Has, cancellation.Token);
                var all = mapId == SeenSkillLevels.BattlefieldMapId ? null : SeenSkillLevels.Read(segment, to, cancellation.Token);
                return (specializations, all is null || SeenSkillLevels.IsBattlefield(mapId, all) ? null : all.GetValueOrDefault(combatantId) ?? []);
            }, cancellation.Token).ContinueWith(
            task => Dispatcher.UIThread.Post(() =>
            {
                if (!task.IsCompletedSuccessfully || cancellation.IsCancellationRequested || panel.CombatantId != combatantId)
                    return;

                var (specializations, levels) = task.Result;
                panel.View.ShowSeenSpecializations(specializations);
                panel.View.ShowSeenLevels(levels is null ? null
                    : new SeenSkillLevels(started.AddMilliseconds(to), levels) { Ranges = SkillSpecializations.StigmaLevelRanges(specializations) });
            }),
            TaskScheduler.Default);
    }

    // A boss fight's detail: the encounter's events from the fight's first to its last blow, as if the meter had been
    // reset right before the pull and stopped after it.
    // ponytail: rebuilt from scratch, so a live fight at most every 500 ms; feed it like the live detail if that lags.
    private void RefreshBossFightDetails(SceneBossFight fight, bool forceRefresh)
    {
        var combatantId = SelectedCombatant!.Id;
        var now = Environment.TickCount64;
        if (forceRefresh || _detailFightShown is null ||
            !ReferenceEquals(fight, _detailFightShown) && now - _detailFightBuiltAt >= 500)
        {
            var from = fight.Snapshot.EncounterStartTime;
            var to = fight.Snapshot.EncounterEndTime;
            _detailFightDelta = IsViewingArchivedEncounter && SelectedEncounterHistory is { } history
                ? history.Record.ScenePayload.CreateDetailDelta(combatantId).Within(from, to)
                : _captureService.Scene.CreateDetailDeltaWithin(_displayedSnapshot, combatantId, from, to);
            _detailFightShown = fight;
            _detailFightBuiltAt = now;
            forceRefresh = true;
            CombatantDetails.ScopeText = GetBossFightTitle(fight, IsViewingArchivedEncounter);
        }

        CombatantDetails.SelectSceneEncounterCombatant(_displayedSnapshot.EncounterId, combatantId, _detailFightShown.Snapshot, _detailFightDelta, forceRefresh);
        RefreshBuffUptime(_flyoutPanel, _detailFightShown.Snapshot, combatantId, forceRefresh);
        RefreshSeenSpecializations(_flyoutPanel, _detailFightShown.Snapshot, combatantId, forceRefresh);
        RefreshTimeAlive(_flyoutPanel, _detailFightShown.Snapshot, combatantId, forceRefresh);
        RefreshDigitalTwin(_flyoutPanel);
    }

    // The open details frames, for the tests.
    internal IReadOnlyList<DetailsPanel> DetailsPopOuts => _popOuts;

    // What a row's frame would show now: the entry the meter shows (live or a history entry), the row's boss fight or the
    // whole entry, and its player. Taken at the right-click (MainWindow), as the meter can go live or on to the next fight
    // while the menu is open.
    internal DetailsTarget DetailsTargetOf(CombatantRowViewModel row) =>
        new(IsViewingArchivedEncounter ? SelectedEncounterHistory?.Record : null, _displayedSnapshot.EncounterId, FindBossFightIndex(row), row.Id);

    internal DetailsPanel OpenDetailsPopOut(CombatantRowViewModel row) => OpenDetailsPopOut(DetailsTargetOf(row));

    // Open details in own frame (the user's wish, 7 Dec 2026): a row's details as a left click shows them, kept on its entry,
    // fight and player (DetailsTargetOf), whatever the meter shows later. The same entry, fight and player again: the frame
    // open for them. A frame's window: see DetailsPopOutWindowController.
    internal DetailsPanel OpenDetailsPopOut(DetailsTarget target)
    {
        if (_popOuts.Find(open => ReferenceEquals(open.Record, target.Record) && open.EncounterId == target.EncounterId && open.FightIndex == target.FightIndex
                && open.CombatantId == target.CombatantId) is { } shown)
            return shown;

        var panel = new DetailsPanel(new CombatantDetailsFlyoutViewModel(Localization, _frameBatchService))
        {
            CombatantId = target.CombatantId,
            Record = target.Record,
            EncounterId = target.EncounterId,
            FightIndex = target.FightIndex,
        };
        Wire(panel);
        _popOuts.Add(panel);
        RefreshPopOut(panel, force: true);
        return panel;
    }

    // A frame's cross: its panel goes, and what its tabs are still working out finds no one.
    internal void CloseDetailsPopOut(DetailsPanel panel)
    {
        if (!_popOuts.Remove(panel))
            return;

        panel.CombatantId = 0;
        panel.BuffUptimeCancellation?.Cancel();
        panel.SpecializationsCancellation?.Cancel();
        panel.TimeAliveCancellation?.Cancel();
        panel.View.Dispose();
    }

    // The frames' details again (see RefreshPopOut), and the bosses' reviews; force: built anew (shown again, another language
    // or game data, the overhealing setting).
    internal void RefreshDetailsPopOuts(bool force)
    {
        foreach (var panel in _popOuts)
            RefreshPopOut(panel, force);
        foreach (var review in _reviews)
            RefreshReview(review, force);
    }

    // What a boss fight's review covers, for what the meter shows now (as DetailsTargetOf); none for a training dummy.
    internal BossReviewTarget? ReviewTargetOf(BossFightViewModel view, bool allPulls)
    {
        var record = IsViewingArchivedEncounter ? SelectedEncounterHistory?.Record : null;
        var fights = record?.ScenePayload.BossFights ?? _latestLiveFrame.BossFights;
        var index = view.Key < 0 ? _currentBossFightIndex : view.Key;
        return index >= 0 && index < fights.Count && !fights[index].IsTrainingDummy ? new BossReviewTarget(record, _displayedSnapshot.EncounterId, index, allPulls) : null;
    }

    // The pulls a review covers: its own, then with all pulls the boss's others in its entry and in the run's other ones (the
    // same instance: the meter was reset in between, or the group came back). His NPC code tells him: after a wipe he can be
    // Boss #4 where he was #3 (BossFightTracker.ListPull). Not a pull at the same time as one it has, which counts the same
    // hits: an imported entry's of another player, or that of a second one of his kind. None once its entry is gone from the
    // history.
    internal List<(FightGraphSource Source, int Index)> PullsOf(BossReviewTarget target)
    {
        if (Entries().FirstOrDefault(entry => entry.EncounterId == target.EncounterId) is not { } own || target.FightIndex >= own.Fights.Count)
            return [];

        var pulls = new List<(FightGraphSource Source, int Index)> { (own, target.FightIndex) };
        if (!target.AllPulls)
            return pulls;

        var (code, number) = (CodeOf(own, target.FightIndex), own.Fights[target.FightIndex].BossNumber);
        foreach (var entry in Entries())
        {
            var isOwn = entry.EncounterId == own.EncounterId;
            if (!isOwn && (own.MapInstanceId == 0 || (entry.MapId, entry.MapInstanceId) != (own.MapId, own.MapInstanceId)))
                continue;

            for (var i = 0; i < entry.Fights.Count; i++)
            {
                var (from, to) = When(entry, i);
                if ((code > 0 ? CodeOf(entry, i) == code : isOwn && entry.Fights[i].BossNumber == number)
                    && !pulls.Exists(pull => When(pull.Source, pull.Index) is var other && other.From <= to && from <= other.To))
                    pulls.Add((entry, i));
            }
        }

        return pulls;

        IEnumerable<FightGraphSource> Entries()
        {
            if (target.Record is { } record)
                yield return CreateFightGraphSource(record);
            yield return CreateLiveFightGraphSource();
            foreach (var item in EncounterHistory)
                yield return CreateFightGraphSource(item.Record, item.DisplayContext);
        }

        static int CodeOf(FightGraphSource entry, int index) =>
            entry.Context is { } context && context.TryResolveNpcCode(entry.Fights[index].BossId, out var code) ? code : 0;

        static (DateTimeOffset From, DateTimeOffset To) When(FightGraphSource entry, int index) =>
            (entry.SceneStarted.AddMilliseconds(entry.Fights[index].Snapshot.EncounterStartTime), entry.SceneStarted.AddMilliseconds(entry.Fights[index].Snapshot.EncounterEndTime));
    }

    // A boss's review, kept on its entry and pulls whatever the meter shows later. The same again, or all pulls from the bar of
    // another one of them: the one open for them.
    internal BossReviewViewModel OpenBossReview(BossReviewTarget target, BossMechanics mechanics)
    {
        var review = _reviews.Find(open => open.Target == target || target.AllPulls && open.Target.AllPulls
            && PullsOf(open.Target).Exists(pull => (pull.Source.EncounterId, pull.Index) == (target.EncounterId, target.FightIndex)));
        if (review is null)
            _reviews.Add(review = new BossReviewViewModel(target, Localization, mechanics));
        RefreshReview(review, force: true);
        return review;
    }

    internal void CloseBossReview(BossReviewViewModel review)
    {
        _reviews.Remove(review);
        review.Dispose();
    }

    // At most once a second, as a fight still going changes all the time; nothing while it's hidden with the meter. Its scene
    // over, it goes by the history entry made from it (its title too: a pull cut off has failed), as a details frame does
    // (RefreshPopOut), and keeps that when it drops out of the list.
    private void RefreshReview(BossReviewViewModel review, bool force)
    {
        if (review.Target is { Record: null } target && target.EncounterId != _latestLiveSnapshot.EncounterId
            && EncounterHistory.FirstOrDefault(item => item.Record.ScenePayload.Snapshot.EncounterId == target.EncounterId) is { } ended)
            (review.Target, force) = (target with { Record = ended.Record }, true);

        var now = Environment.TickCount64;
        if (!review.Shown || !force && now - review.BuiltAt < 1_000)
            return;

        review.BuiltAt = now;
        if (PullsOf(review.Target) is { Count: > 0 } pulls)
            review.Show(pulls, SettingsFlyout.CombatantStatisticsScope, force);
    }

    // A frame's details: a history entry's built once (again on force), the live scene's at most every 500 ms as it changes,
    // like a live boss fight's in the flyout; once that scene is over, the history entry made from it (none yet: what it
    // showed last stays). Its tabs keep their own pace (see RefreshBuffUptime). Nothing while it's hidden with the meter.
    // ponytail: rebuilt from scratch (CreateDetailDeltaWithin); give each frame a detail subscription of its own if that lags.
    private void RefreshPopOut(DetailsPanel panel, bool force)
    {
        if (!panel.Shown || panel.CombatantId == 0)
            return;

        if (panel.Record is null && panel.EncounterId != _latestLiveSnapshot.EncounterId)
        {
            if (EncounterHistory.FirstOrDefault(item => item.Record.ScenePayload.Snapshot.EncounterId == panel.EncounterId) is not { } ended)
                return;

            (panel.Record, force) = (ended.Record, true);
        }

        var live = panel.Record is null;
        var now = Environment.TickCount64;
        if (force || live && now - panel.BuiltAt >= 500 && panel.BuiltRevision != _latestLiveFrame.ReadModelRevision)
        {
            (panel.BuiltAt, panel.BuiltRevision) = (now, _latestLiveFrame.ReadModelRevision);
            var payload = panel.Record?.ScenePayload;
            var entry = payload?.Snapshot ?? _latestLiveSnapshot;
            // A player whose row went over to another of their ids (they came back: SameCharacterIds) is shown there.
            if ((payload?.SamePlayers ?? _latestLiveFrame.SamePlayers)?.TryGetValue(panel.CombatantId, out var row) == true)
                panel.CombatantId = row;
            // A live frame names the players as the meter does, also while the meter shows a history entry.
            panel.Context = payload is not null ? CreateArchivedDisplayContext(panel.Record!) : LiveContext;
            panel.View.DisplayContext = panel.Context;
            panel.View.FrameTitle = live ? Localization["Action_Live"]
                : EncounterHistory.FirstOrDefault(history => ReferenceEquals(history.Record, panel.Record)) is { } item ? $"{item.Title} · {item.ArchivedAtText}" : panel.View.FrameTitle;
            var (scope, from, to, title) = (entry, long.MinValue, long.MaxValue, (string?)null);
            if (panel.FightIndex >= 0)
            {
                IReadOnlyList<SceneBossFight> fights = payload?.BossFights ?? _latestLiveFrame.BossFights;
                if (panel.FightIndex >= fights.Count)
                    return;

                var fight = fights[panel.FightIndex];
                (scope, from, to, title) = (fight.Snapshot, fight.Snapshot.EncounterStartTime, fight.Snapshot.EncounterEndTime,
                    BossFightTitle(fight, panel.Context, Localization, archived: !live));
            }

            var delta = payload is null ? _captureService.Scene.CreateDetailDeltaWithin(entry, panel.CombatantId, from, to)
                : panel.FightIndex >= 0 ? payload.CreateDetailDelta(panel.CombatantId).Within(from, to)
                : payload.CreateDetailDelta(panel.CombatantId);
            panel.View.ScopeText = title;
            panel.View.SelectSceneEncounterCombatant(panel.EncounterId, panel.CombatantId, scope, delta, forceRefresh: true);
            panel.Scope = scope;
        }

        if (panel.Scope is not { } shown)
            return;

        RefreshBuffUptime(panel, shown, panel.CombatantId, force);
        RefreshSeenSpecializations(panel, shown, panel.CombatantId, force);
        RefreshTimeAlive(panel, shown, panel.CombatantId, force);
        RefreshDigitalTwin(panel);
    }

    private void RefreshCaptureIndicators()
    {
        // The odyle energy beside the FPS while the game runs, once it sent it (at log-in or a change), as the settings pick;
        // put together at most once a second (the meter refreshes this more often), as its hover text counts down.
        var odyle = _processPortDiscoveryService.HasGameProcess ? OdyleEnergy.Current : null;
        HasOdyle = odyle is not null;
        var now = DateTimeOffset.UtcNow;
        if (odyle is { } shown && (odyle != _shownOdyle || now.ToUnixTimeSeconds() != _shownOdyleSecond))
        {
            (_shownOdyle, _shownOdyleSecond) = (odyle, now.ToUnixTimeSeconds());
            var texts = OdyleTexts(shown.Value, shown.Bracket, SettingsFlyout.OdylePerReward, OdyleEnergy.UntilRecharge(now), Localization.Get,
                _languageService.CurrentCulture);
            (OdyleValueText, OdyleBracketText, OdyleToolTip) = (shown.Value.ToString(System.Globalization.CultureInfo.InvariantCulture),
                $"(+{shown.Bracket.ToString(System.Globalization.CultureInfo.InvariantCulture)})", texts.ToolTip);
            OdyleCountText = SettingsFlyout.OdyleDisplay switch
            {
                OdyleDisplay.Rewards => texts.Rewards,
                OdyleDisplay.Runs => texts.Runs,
                _ => null,
            };
        }

        DriverIndicatorColor = _captureService.HasDriverError
            ? IndicatorErrorColor
            : _captureService.IsDriverActive
                ? IndicatorOkColor
                : IndicatorIdleColor;
        DriverIndicatorToolTip = _captureService.HasDriverError && !string.IsNullOrWhiteSpace(_captureService.LastStatusMessage)
            ? _captureService.LastStatusMessage
            : _captureService.IsDriverActive
                ? Localization["Status_DriverReady"]
                : Localization["Status_DriverIdle"];

        if (!_processPortDiscoveryService.IsMonitoring)
        {
            GamePortIndicatorColor = IndicatorIdleColor;
            GamePortIndicatorToolTip = Localization["Status_PortIdle"];
        }
        else if (_processPortDiscoveryService.AllPorts.Length > 0)
        {
            GamePortIndicatorColor = IndicatorOkColor;
            GamePortIndicatorToolTip = Localization["Status_PortReady"];
        }
        else
        {
            GamePortIndicatorColor = IndicatorWarnColor;
            GamePortIndicatorToolTip = Localization["Status_PortWaiting"];
        }

        var isCaptureLocked = CaptureConnectionGate.IsLocked;
        if (!isCaptureLocked)
        {
            CaptureLockIndicatorColor = IndicatorIdleColor;
            CaptureLockIndicatorToolTip = Localization["Status_Unlocked"];
        }
        else
        {
            CaptureLockIndicatorColor = IndicatorOkColor;
            CaptureLockIndicatorToolTip = Localization["Status_Locked"];
        }

        var currentRttMilliseconds = _captureService.CurrentRoundTripTimeMilliseconds;
        if (!currentRttMilliseconds.HasValue || currentRttMilliseconds.Value <= 0)
        {
            RoundTripTimeMilliseconds = 0;
            PingPercentileText = null;
            LatencyIndicatorColor = IndicatorIdleColor;
            LatencyToolTip = LatencyToolTips().Unavailable;
            return;
        }

        RoundTripTimeMilliseconds = Math.Max(1, (int)Math.Round(currentRttMilliseconds.Value));
        PingPercentileText = PingHistory.Percentile99(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()) is { } percentile
            ? $"({Math.Max(1, (int)Math.Round(percentile))})"
            : null;
        LatencyIndicatorColor = RoundTripTimeMilliseconds switch
        {
            <= GoodLatencyUpperBoundMilliseconds => IndicatorOkColor,
            <= WarningLatencyUpperBoundMilliseconds => IndicatorWarnColor,
            _ => IndicatorErrorColor
        };
        LatencyToolTip = LatencyToolTips().Measured;
    }

    // The odyle energy's count for the bottom bar and its hover text: the rewards it pays for at the set price (what there
    // is and the bracket together), the runs with premium (2 rewards each; "run" up to 1, plural above), and the time to
    // the next +15 ("1h 30m", "59m", under a minute "45s").
    internal static (string Rewards, string Runs, string ToolTip) OdyleTexts(int value, int bracket, int perReward, TimeSpan untilRecharge,
        Func<string, string> text, System.Globalization.CultureInfo culture)
    {
        var rewards = (value + bracket) / perReward;
        var runs = rewards / 2d;
        var rewardsText = string.Format(culture, text(rewards == 1 ? "Footer_OdyleReward" : "Footer_OdyleRewards"), rewards);
        var runsText = string.Format(culture, text(runs <= 1 ? "Footer_OdyleRun" : "Footer_OdyleRuns"), runs);
        var seconds = (int)Math.Ceiling(untilRecharge.TotalSeconds);
        var countdown = seconds < 60 ? $"{seconds}s" : seconds < 3_600 ? $"{seconds / 60}m" : $"{seconds / 3_600}h {seconds % 3_600 / 60}m";
        return (rewardsText, runsText, string.Join(Environment.NewLine,
            string.Format(culture, text("Footer_OdyleTip_Energy"), $"{value}(+{bracket})/{OdyleEnergy.Maximum}"),
            string.Format(culture, text("Footer_OdyleTip_Rewards"), rewardsText, perReward),
            string.Format(culture, text("Footer_OdyleTip_Runs"), runsText),
            string.Format(culture, text("Footer_OdyleTip_Recharge"), OdyleEnergy.Recharge, countdown)));
    }

    // The latency tooltips, put together once per language (Localization reads LanguageService.CurrentCulture): the
    // capture indicators refresh with every meter refresh.
    private (System.Globalization.CultureInfo Culture, string Measured, string Unavailable) _latencyToolTips;

    private (System.Globalization.CultureInfo Culture, string Measured, string Unavailable) LatencyToolTips()
    {
        var culture = _languageService.CurrentCulture;
        if (!ReferenceEquals(_latencyToolTips.Culture, culture))
        {
            _latencyToolTips = (culture,
                Localization["Status_LatencyMeasured"] + Environment.NewLine + Localization["Status_PingPercentileTip"] + Environment.NewLine + Localization["Status_PingGraphTip"],
                Localization["Status_LatencyUnavailable"] + Environment.NewLine + Localization["Status_PingGraphTip"]);
        }

        return _latencyToolTips;
    }

}
