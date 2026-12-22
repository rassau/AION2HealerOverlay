using System.Collections.Concurrent;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Hotkeys;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.ViewModels;

namespace Cloris.Aion2Flow.Tests.Services;

// The meter shown or hidden (MeterShown): its row in Settings → DPS meter, a scene, a scene's shortcut, a workflow or another
// start of the overlay. The meter's window follows it (MainWindow, NativeOverlayWindowStyles.SetShown; see
// OverlayWindowInputStateTests). It opens no window, so it runs with the windowless tests.
public sealed class MeterShownTests
{
    // On at first and at every start: hidden, it isn't saved with the rest, so the next start shows it.
    [Fact]
    public void The_Meter_Shows_At_Every_Start()
    {
        using var overlay = new Overlay();
        var settings = overlay.Start();
        Assert.True(settings.MeterShown);

        settings.MeterShown = false;
        settings.MaxVisibleCombatantRows = 7;

        Assert.DoesNotContain(nameof(SettingsFlyoutViewModel.MeterShown), File.ReadAllText(overlay.SettingsPath));
        var next = overlay.Start();
        Assert.Equal((true, 7), (next.MeterShown, next.MaxVisibleCombatantRows));
    }

    // The meter's Dungeon overview (build 135), unlike the meter itself, stays hidden: saved as it's switched, read at the
    // next start.
    [Fact]
    public void The_Dungeon_Overview_Stays_Hidden_At_The_Next_Start()
    {
        using var overlay = new Overlay();
        Assert.True(overlay.Start().MeterShowsDungeonOverview);
        overlay.Start().MeterShowsDungeonOverview = false;

        Assert.False(new SettingsService(overlay.SettingsPath).Current.MeterShowsDungeonOverview);
        Assert.False(overlay.Start().MeterShowsDungeonOverview);
    }

    // The meter's Boss fight list (build 136) likewise, the Dungeon overview left shown.
    [Fact]
    public void The_Boss_Fight_List_Stays_Hidden_At_The_Next_Start()
    {
        using var overlay = new Overlay();
        Assert.True(overlay.Start().MeterShowsBossFightList);
        overlay.Start().MeterShowsBossFightList = false;

        Assert.False(new SettingsService(overlay.SettingsPath).Current.MeterShowsBossFightList);
        var next = overlay.Start();
        Assert.Equal((false, true), (next.MeterShowsBossFightList, next.MeterShowsDungeonOverview));
    }

    // The bottom bar's values (builds 142 and 145): until picked under Bottom bar none of yours and, as before, UHS* while the
    // UHS column shows and Rec.* while the Rec. column shows (Auto: for a Cleric), with a change notice each time, nothing
    // saved. A click on one of yours makes both lists the user's own from what they show, saved by name and read at the next
    // start, whatever the columns do then, and so does a click on a starred one; another click takes a value out, the last
    // one too (none picked is not never picked). Its row says how many of the 21 show.
    [Fact]
    public void The_Bottom_Bar_Shows_UHS_And_Rec_With_Their_Columns_Until_Picked()
    {
        using var overlay = new Overlay();
        var settings = overlay.Start();
        Assert.Empty(settings.FooterColumnsShown);
        Assert.Empty(settings.FooterPartyColumnsShown);
        Assert.Equal("0/21", settings.FooterColumnsDisplay);
        var changed = new List<string?>();
        settings.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        settings.ShowUnhealedHealthColumn = true;
        Assert.Equal([CombatantSortMetric.UnhealedHealth], settings.FooterPartyColumnsShown);
        settings.LocalPlayerClass = CharacterClass.Cleric;
        Assert.Equal([CombatantSortMetric.UnhealedHealth, CombatantSortMetric.RecoveryTime], settings.FooterPartyColumnsShown);
        Assert.Equal("2/21", settings.FooterColumnsDisplay);
        settings.ShowUnhealedHealthColumn = false;
        Assert.Equal([CombatantSortMetric.RecoveryTime], settings.FooterPartyColumnsShown);
        Assert.Empty(settings.FooterColumnsShown);
        Assert.Equal(3, changed.Count(static name => name == nameof(SettingsFlyoutViewModel.FooterPartyColumnsShown)));
        var saved = new SettingsService(overlay.SettingsPath).Current;
        Assert.True(saved.MeterFooterColumns is null && saved.MeterFooterPartyColumns is null);

        settings.ToggleFooterColumn(CombatantSortMetric.Kills);
        Assert.Equal([CombatantSortMetric.Kills], settings.MeterFooterColumns);
        Assert.Equal([CombatantSortMetric.RecoveryTime], settings.MeterFooterPartyColumns);
        settings.RecoveryTimeColumn = AggroColumnMode.Hide;
        Assert.Equal([CombatantSortMetric.RecoveryTime], settings.FooterPartyColumnsShown);
        settings.ToggleFooterColumn(CombatantSortMetric.RecoveryTime);
        settings.ToggleFooterColumn(CombatantSortMetric.RecoveryTime, party: true);
        Assert.Equal([CombatantSortMetric.Kills, CombatantSortMetric.RecoveryTime], settings.FooterColumnsShown);
        Assert.Empty(settings.FooterPartyColumnsShown);
        Assert.Equal("2/21", settings.FooterColumnsDisplay);
        saved = new SettingsService(overlay.SettingsPath).Current;
        Assert.Equal(["Kills", "RecoveryTime"], saved.MeterFooterColumns);
        Assert.NotNull(saved.MeterFooterPartyColumns);
        Assert.Empty(saved.MeterFooterPartyColumns);

        var next = overlay.Start();
        Assert.Equal([CombatantSortMetric.Kills, CombatantSortMetric.RecoveryTime], next.FooterColumnsShown);
        next.ShowUnhealedHealthColumn = true;
        Assert.Empty(next.FooterPartyColumnsShown);
        next.ToggleFooterColumn(CombatantSortMetric.Kills);
        next.ToggleFooterColumn(CombatantSortMetric.RecoveryTime);
        var last = overlay.Start();
        Assert.NotNull(last.MeterFooterColumns);
        Assert.Empty(last.FooterColumnsShown);
        Assert.Empty(last.FooterPartyColumnsShown);

        using var other = new Overlay();
        var starred = other.Start();
        starred.ShowUnhealedHealthColumn = true;
        starred.ToggleFooterColumn(CombatantSortMetric.DamageTaken, party: true);
        Assert.Equal([CombatantSortMetric.UnhealedHealth, CombatantSortMetric.DamageTaken], starred.MeterFooterPartyColumns);
        Assert.NotNull(starred.MeterFooterColumns);
        Assert.Empty(starred.MeterFooterColumns);
        starred.ShowUnhealedHealthColumn = false;
        Assert.Equal([CombatantSortMetric.UnhealedHealth, CombatantSortMetric.DamageTaken], other.Start().FooterPartyColumnsShown);
    }

    // A bar picked in builds 142-144 (never released) saved one list, its UHS and Rec. the party's: at the next start they're
    // UHS* and Rec.*, the rest stays yours.
    [Fact]
    public void A_Bottom_Bar_Picked_Before_Build_145_Keeps_Its_UHS_And_Rec_Starred()
    {
        using var overlay = new Overlay();
        new SettingsService(overlay.SettingsPath).Update(static s => s.MeterFooterColumns = ["TotalDamage", "UnhealedHealth", "RecoveryTime"]);

        var settings = overlay.Start();

        Assert.Equal([CombatantSortMetric.TotalDamage], settings.FooterColumnsShown);
        Assert.Equal([CombatantSortMetric.UnhealedHealth, CombatantSortMetric.RecoveryTime], settings.FooterPartyColumnsShown);
        Assert.Equal("3/21", settings.FooterColumnsDisplay);
    }

    // The solo meter's columns (build 144): the eight of the user's wish until picked under Solo content DPS meter, its row
    // saying how many of the 30 show. A click makes the list the user's own, saved by name and read at the next start, a
    // name this version doesn't know skipped. Always show Solo content DPS meter, off at first, stays as well.
    [Fact]
    public void The_Solo_Meter_Shows_The_Eight_Columns_Until_Picked()
    {
        using var overlay = new Overlay();
        var settings = overlay.Start();
        Assert.Null(settings.SoloMeterColumns);
        Assert.Equal(SettingsFlyoutViewModel.DefaultSoloColumns, settings.SoloColumnsShown);
        Assert.Equal("8/30", settings.SoloColumnsDisplay);
        Assert.False(settings.AlwaysShowSoloMeter);

        settings.ToggleSoloColumn(SkillColumn.Max);
        Assert.Equal("9/30", settings.SoloColumnsDisplay);
        settings.ToggleSoloColumn(SkillColumn.Evade);
        settings.AlwaysShowSoloMeter = true;
        var saved = new SettingsService(overlay.SettingsPath).Current;
        Assert.Equal(["DamagePerSecond", "TotalDamage", "TotalHealing", "Hits", "Critical", "Smite", "MultiHit", "Max"], saved.SoloMeterColumns);
        Assert.True(saved.AlwaysShowSoloMeter);

        var next = overlay.Start();
        Assert.Equal(settings.SoloColumnsShown, next.SoloColumnsShown);
        Assert.Equal("8/30", next.SoloColumnsDisplay);
        Assert.True(next.AlwaysShowSoloMeter);

        new SettingsService(overlay.SettingsPath).Update(static s => s.SoloMeterColumns = ["Max", "Retired", "Max"]);
        Assert.Equal([SkillColumn.Max], overlay.Start().SoloColumnsShown);
    }

    // The player recap's Force members and Join requests (build 136, Settings → Player history) likewise: shown at first,
    // each saved as it's switched, read at the next start.
    [Fact]
    public void The_Recaps_Force_And_Join_Requests_Stay_Hidden_At_The_Next_Start()
    {
        using var overlay = new Overlay();
        var settings = overlay.Start();
        Assert.Equal((true, true), (settings.PlayerRecapShowsForceMembers, settings.PlayerRecapShowsJoinRequests));
        settings.PlayerRecapShowsForceMembers = false;
        Assert.False(new SettingsService(overlay.SettingsPath).Current.PlayerRecapShowsForceMembers);
        settings.PlayerRecapShowsJoinRequests = false;
        Assert.False(new SettingsService(overlay.SettingsPath).Current.PlayerRecapShowsJoinRequests);

        var next = overlay.Start();
        Assert.Equal((false, false), (next.PlayerRecapShowsForceMembers, next.PlayerRecapShowsJoinRequests));
        next.PlayerRecapShowsForceMembers = true;
        var last = overlay.Start();
        Assert.Equal((true, false), (last.PlayerRecapShowsForceMembers, last.PlayerRecapShowsJoinRequests));
    }

    // "All minimized": a scene saved with the meter hidden keeps it closed like every frame, and applied (also by its
    // shortcut) it hides them all; a scene with the meter open or folded shows it again, folded as it was saved, and so does
    // a workflow applying one.
    [Fact]
    public void A_Scene_Hides_The_Meter_With_Every_Frame_And_Another_Brings_It_Back()
    {
        using var overlay = new Overlay();
        var settings = overlay.Start();
        settings.GroupFrameEnabled = true;
        var everything = settings.AddScene("Everything")!;
        settings.ToggleMinimized(SettingsFlyoutViewModel.MeterKey);
        var folded = settings.AddScene("Folded")!;
        (settings.MeterShown, settings.GroupFrameEnabled, settings.SkillMonitorEnabled) = (false, false, false);
        var away = settings.AddScene("All minimized")!;

        Assert.All(away.Frames, static frame => Assert.Equal(SceneFrameState.Closed, frame.State));
        Assert.Equal(SceneFrameState.Closed, overlay.Stored("All minimized")[SettingsFlyoutViewModel.MeterKey].State);
        Assert.Equal(SceneFrameState.Folded, overlay.Stored("Folded")[SettingsFlyoutViewModel.MeterKey].State);

        settings.ApplyScene(everything);
        Assert.Equal((true, false, true, true), (settings.MeterShown, settings.IsMinimized(SettingsFlyoutViewModel.MeterKey), settings.GroupFrameEnabled, settings.SkillMonitorEnabled));
        Assert.True(settings.ApplyScene(away.Id));
        Assert.Equal((false, false, false), (settings.MeterShown, settings.GroupFrameEnabled, settings.SkillMonitorEnabled));
        settings.ApplyScene(folded);
        Assert.Equal((true, true), (settings.MeterShown, settings.IsMinimized(SettingsFlyoutViewModel.MeterKey)));

        settings.ApplyScene(away);
        var workflow = settings.AddWorkflow()!;
        Assert.Same(everything, workflow.Scene);
        settings.RunWorkflows(WorkflowTrigger.BossFightStarted);
        Assert.Equal((true, false, true), (settings.MeterShown, settings.IsMinimized(SettingsFlyoutViewModel.MeterKey), settings.GroupFrameEnabled));
    }

    // In a scene the meter can be closed like any frame, and it stays closed there at the next start (until build 117 a
    // closed meter read as open).
    [Fact]
    public void The_Meter_Can_Be_Closed_In_A_Scene()
    {
        using var overlay = new Overlay();
        var scene = overlay.Start().AddScene("Raid")!;
        var meter = scene.Frames.Single(static frame => frame.Frame == SettingsFlyoutViewModel.MeterKey);
        Assert.Equal(SceneFrameState.Open, meter.State);

        meter.IsClosed = true;

        Assert.Equal((SceneFrameState.Closed, true, false), (meter.State, meter.IsClosed, meter.IsOpen));
        Assert.Equal(SceneFrameState.Closed, overlay.Stored("Raid")[SettingsFlyoutViewModel.MeterKey].State);
        var next = overlay.Start();
        Assert.Equal(SceneFrameState.Closed, next.Scenes.Single().Frames.Single(static frame => frame.Frame == SettingsFlyoutViewModel.MeterKey).State);
        next.ApplyScene(next.Scenes.Single());
        Assert.False(next.MeterShown);
    }

    // The Minimize all frames shortcut (the user's wish, 7 Dec 2026): a press hides the meter and minimizes every frame, the
    // meter's key too, so a meter shown meanwhile (its settings row, another start) shows folded; the next press brings them
    // all back and shows the meter, also one hidden before the first press. During the tour a press does nothing.
    [Fact]
    public void Minimize_All_Hides_The_Meter_And_Brings_It_Back()
    {
        using var overlay = new Overlay();
        var settings = overlay.Start();

        settings.ToggleMinimizeAll();
        Assert.False(settings.MeterShown);
        Assert.True(SettingsFlyoutViewModel.Frames.All(settings.IsMinimized));
        Assert.Equal(SettingsFlyoutViewModel.Frames, new SettingsService(overlay.SettingsPath).Current.MinimizedFrames);

        settings.MeterShown = true;
        Assert.True(settings.IsMinimized(SettingsFlyoutViewModel.MeterKey));
        settings.ToggleMinimizeAll();
        Assert.Equal((true, 0), (settings.MeterShown, settings.MinimizedFrames.Count));

        settings.MeterShown = false;
        settings.ToggleMinimizeAll();
        settings.ToggleMinimizeAll();
        Assert.Equal((true, 0), (settings.MeterShown, settings.MinimizedFrames.Count));

        settings.ToggleMinimizeAll();
        var next = overlay.Start();
        Assert.Equal((true, true), (next.MeterShown, next.IsMinimized(SettingsFlyoutViewModel.MeterKey)));
        next.TutorialRunning = true;
        next.ToggleMinimizeAll();
        Assert.True(SettingsFlyoutViewModel.Frames.All(next.IsMinimized));
        next.TutorialRunning = false;
        next.ToggleMinimizeAll();
        next.TutorialRunning = true;
        next.ToggleMinimizeAll();
        Assert.Equal((true, 0), (next.MeterShown, next.MinimizedFrames.Count));
    }

    // A frame that's off counts as minimized: with every frame minimized by an older version (its list without the MVP frame,
    // new in build 118), the first press brings them back rather than hiding the meter.
    [Fact]
    public void Minimize_All_Brings_Back_What_An_Older_Version_Minimized()
    {
        using var overlay = new Overlay();
        overlay.Start().MinimizedFrames = [.. SettingsFlyoutViewModel.Frames.Where(static frame => frame != SettingsFlyoutViewModel.MvpKey)];
        var settings = overlay.Start();
        Assert.Equal((true, true, false), (settings.MeterShown, settings.IsMinimized(SettingsFlyoutViewModel.MeterKey), settings.MvpEnabled));

        settings.ToggleMinimizeAll();

        Assert.Equal((true, 0), (settings.MeterShown, settings.MinimizedFrames.Count));
    }

    // Another start of the overlay while one runs: the running one shows its meter (Program.ShowMeterOnSecondStart), so with
    // every frame closed, the meter too, starting the overlay again brings it back. The knock comes on a pool thread and is
    // posted to the UI thread (here the test's); the first start doesn't knock on itself, and every later start knocks anew.
    [Fact]
    public void Starting_The_Overlay_Again_Shows_The_Meter()
    {
        using var overlay = new Overlay();
        var settings = overlay.Start();
        var name = $@"Global\Cloris.Aion2Flow.Tests.{Guid.NewGuid():N}";
        using var posted = new BlockingCollection<Action>();
        using var running = AppSingleInstance.TryAcquire(name);
        Assert.True(running.IsPrimary);
        Program.ShowMeterOnSecondStart(running, settings, posted.Add);
        Assert.False(posted.TryTake(out _, 200, TestContext.Current.CancellationToken));

        for (var start = 0; start < 2; start++)
        {
            settings.MeterShown = false;
            using (var second = AppSingleInstance.TryAcquire(name))
                Assert.False(second.IsPrimary);

            Assert.True(posted.TryTake(out var show, 10_000, TestContext.Current.CancellationToken));
            Assert.False(settings.MeterShown);
            show();
            Assert.True(settings.MeterShown);
        }
    }

    // The overlay's settings in a folder of their own; each start reads them anew, as the overlay does (newInstall: as the
    // overlay's own settings file, a new install's while there's none). FeatureSwitchTests start it too.
    internal sealed class Overlay : IDisposable
    {
        private readonly string _folder = Path.Combine(Path.GetTempPath(), $"aion2flow-meter-{Guid.NewGuid():N}");
        private readonly LanguageService _language = new();
        private readonly LocalizationService _localization;
        private readonly ProcessForegroundWatcher _watcher = new();
        private readonly List<IDisposable> _started = [];

        public Overlay()
        {
            _language.SetLanguage(LanguageService.English);
            _localization = new LocalizationService(_language);
        }

        public string SettingsPath => Path.Combine(_folder, "settings.json");

        public SettingsFlyoutViewModel Start(bool newInstall = false)
        {
            var settingsService = new SettingsService(SettingsPath, newInstall: newInstall);
            var uiScale = new UiScaleService(settingsService);
            var names = new PlayerNameDisplayService(settingsService, _localization);
            _started.Add(uiScale);
            _started.Add(names);
            return new SettingsFlyoutViewModel(_localization, _language, settingsService, names, uiScale, new AppUpdateService(), _watcher, new GlobalHotkeyService());
        }

        // A scene's frames as saved.
        public Dictionary<string, SceneFrame> Stored(string scene) =>
            new SettingsService(SettingsPath).Current.Scenes.Single(saved => saved.Name == scene).Frames;

        public void Dispose()
        {
            foreach (var started in _started)
                started.Dispose();
            _watcher.Dispose();
            _localization.Dispose();
            if (Directory.Exists(_folder))
                Directory.Delete(_folder, recursive: true);
        }
    }
}
