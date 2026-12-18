using System.Drawing;
using Cloris.Aion2Flow.SceneRuntime.Identity;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.ViewModels;
using Cloris.Aion2Flow.Views;
using Fixture = Cloris.Aion2Flow.Tests.App.MainViewModelCombatantFilterTests.MainViewModelFixture;
using Overlay = Cloris.Aion2Flow.Tests.Services.MeterShownTests.Overlay;

namespace Cloris.Aion2Flow.Tests.Services;

// The features switched on or off at the top of their settings tabs (build 138, the user's wish of 18 Dec 2026): what a
// switch keeps and raises, the map's and the direction arrows' Auto by class, the scenes, which leave a feature switched off
// alone and grey its row, the tour's steps, and the work the meter's live frames leave undone for one. It opens no window,
// so it runs with the windowless tests.
public sealed class FeatureSwitchTests
{
    private const string GroupFrame = SettingsFlyoutViewModel.GroupFrameKey;

    // Pins the switches: each feature, named as its settings tab (the window finds the switch's tab by it), on at first (a
    // settings file from before them, or the tests' own), the meter always; switched by its key or its own property, it
    // reads off by both, the player recap with the player history and the map by MapFeature, saved at once and read at the
    // next start. The frame's own switch and fold stay as they were; only the switched feature's property is raised (a frame
    // closed by Alt+F4, its own switch still on, would come back at each raise), the arrows' at each switch.
    [Fact]
    public void A_Switch_Keeps_The_Frames_Own_State_Raises_Only_Its_Feature_And_Is_Saved()
    {
        using var overlay = new Overlay();
        var settings = overlay.Start();
        Assert.All(SettingsFlyoutViewModel.Features, feature => Assert.Contains(feature, Enum.GetNames<SettingsTab>()));
        Assert.All(SettingsFlyoutViewModel.Features, feature => Assert.True(settings.IsFeatureEnabled(feature)));
        Assert.True(settings.IsFeatureEnabled(SettingsFlyoutViewModel.MeterKey) && settings.ShowDirectionArrows);
        settings.SkillMonitorEnabled = true;
        settings.ToggleMinimized(SettingsFlyoutViewModel.SkillMonitorKey);
        List<string?> raised = [];
        settings.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        settings.SetFeatureEnabled(SettingsFlyoutViewModel.SkillMonitorKey, false);
        settings.SetFeatureEnabled(SettingsFlyoutViewModel.PlayerRecapKey, false);
        settings.MapFeatureEnabled = false;
        settings.SetFeatureEnabled(SettingsFlyoutViewModel.MeterKey, false);

        Assert.Equal((false, false, false, false, true), (settings.SkillMonitorFeatureEnabled, settings.PlayerHistoryFeatureEnabled,
            settings.IsFeatureEnabled(SettingsFlyoutViewModel.PlayerRecapKey), settings.MapFeatureEnabled, settings.IsFeatureEnabled(SettingsFlyoutViewModel.MeterKey)));
        Assert.Equal([SettingsFlyoutViewModel.SkillMonitorKey, SettingsFlyoutViewModel.PlayerHistoryKey], settings.DisabledFeatures);
        Assert.Equal(AggroColumnMode.Hide, settings.MapFeature);
        Assert.Equal((true, true), (settings.SkillMonitorEnabled, settings.IsMinimized(SettingsFlyoutViewModel.SkillMonitorKey)));
        Assert.All(SettingsFlyoutViewModel.Features.Select(static feature => feature + "FeatureEnabled").Append(nameof(SettingsFlyoutViewModel.ShowDirectionArrows)),
            static name => Assert.NotNull(typeof(SettingsFlyoutViewModel).GetProperty(name)));
        Assert.Equal([nameof(SettingsFlyoutViewModel.SkillMonitorFeatureEnabled), nameof(SettingsFlyoutViewModel.PlayerHistoryFeatureEnabled), nameof(SettingsFlyoutViewModel.MapFeatureEnabled)],
            raised.Where(static name => name!.EndsWith("FeatureEnabled", StringComparison.Ordinal)));
        Assert.Equal(3, raised.Count(static name => name == nameof(SettingsFlyoutViewModel.ShowDirectionArrows)));

        var next = overlay.Start();
        Assert.Equal((false, false, false, true, true), (next.SkillMonitorFeatureEnabled, next.PlayerHistoryFeatureEnabled, next.MapFeatureEnabled,
            next.GroupFrameFeatureEnabled, next.SkillMonitorEnabled));
        next.SkillMonitorFeatureEnabled = true;
        Assert.True(next.SkillMonitorFeatureEnabled);
        Assert.Equal([SettingsFlyoutViewModel.PlayerHistoryKey], new SettingsService(overlay.SettingsPath).Current.DisabledFeatures);
    }

    // Pins a new install's switches in the settings and the two Autos: six features off, the map and the direction arrows on
    // for a Cleric or a Chanter only, off before any class is known. The class the game names is saved at once when it's
    // another than the last, so at the next start both are as they were before the game names it again; Show and Hide hold
    // whatever the class.
    [Fact]
    public void Auto_Goes_By_The_Class_And_The_Last_One_Until_The_Game_Names_It()
    {
        using var overlay = new Overlay();
        var settings = overlay.Start(newInstall: true);
        string[] off = [SettingsFlyoutViewModel.SkillMonitorKey, SettingsFlyoutViewModel.PvpRecapKey, SettingsFlyoutViewModel.PlayerListKey,
            SettingsFlyoutViewModel.MvpKey, SettingsFlyoutViewModel.TwinLibraryKey, SettingsFlyoutViewModel.RotationExplorerKey];
        Assert.Equal(SettingsFlyoutViewModel.Features.Where(feature => feature != SettingsFlyoutViewModel.MapKey && !off.Contains(feature)),
            SettingsFlyoutViewModel.Features.Where(settings.IsFeatureEnabled));
        Assert.Equal((AggroColumnMode.Auto, AggroColumnMode.Auto, (CharacterClass?)null, false, false),
            (settings.MapFeature, settings.DirectionArrows, settings.AutoClass, settings.MapFeatureEnabled, settings.ShowDirectionArrows));

        settings.LocalPlayerClass = CharacterClass.Cleric;
        Assert.Equal((true, true), (settings.MapFeatureEnabled, settings.ShowDirectionArrows));
        Assert.Equal(CharacterClass.Cleric, new SettingsService(overlay.SettingsPath).Current.LastPlayerClass);

        var next = overlay.Start(newInstall: true);
        Assert.Equal(((CharacterClass?)null, (CharacterClass?)CharacterClass.Cleric, true, true),
            (next.LocalPlayerClass, next.AutoClass, next.MapFeatureEnabled, next.ShowDirectionArrows));
        next.LocalPlayerClass = CharacterClass.Templar;
        Assert.Equal((false, false), (next.MapFeatureEnabled, next.ShowDirectionArrows));
        next.LocalPlayerClass = CharacterClass.Chanter;
        Assert.Equal((true, true), (next.MapFeatureEnabled, next.ShowDirectionArrows));
        Assert.Equal(CharacterClass.Chanter, overlay.Start().LastPlayerClass);

        (next.MapFeature, next.DirectionArrows) = (AggroColumnMode.Hide, AggroColumnMode.Show);
        next.LocalPlayerClass = CharacterClass.Templar;
        Assert.Equal((false, true), (next.MapFeatureEnabled, next.ShowDirectionArrows));
    }

    // Pins the scenes with a feature switched off (the user's wish: scenes keep Open, Folded and Closed and switch no
    // feature): a scene, by its row or its shortcut, leaves the frame as it is, on or off, folded or not, and its place, and
    // no scene shows it meanwhile; switched on again, the frame is as its own switch left it, and scenes apply to it again.
    [Fact]
    public void A_Scene_Leaves_A_Feature_Switched_Off_Alone()
    {
        using var overlay = new Overlay();
        var (first, second) = (new Point(10, 20), new Point(30, 40));
        new SettingsService(overlay.SettingsPath).Update(s => s.GroupFramePosition = first);
        var settings = overlay.Start();
        settings.GroupFrameEnabled = true;
        settings.AddScene("Open");
        settings.GroupFrameEnabled = false;
        settings.AddScene("Closed");
        new SettingsService(overlay.SettingsPath).Update(s => s.GroupFramePosition = second);
        settings = overlay.Start();
        var (open, closed) = (settings.Scenes[0], settings.Scenes[1]);
        Assert.True(settings.SceneShows(GroupFrame));

        settings.SetFeatureEnabled(GroupFrame, false);
        Assert.False(settings.SceneShows(GroupFrame));
        settings.ApplyScene(open);
        Assert.Equal((false, false, (Point?)second),
            (settings.GroupFrameEnabled, settings.IsMinimized(GroupFrame), new SettingsService(overlay.SettingsPath).Current.GroupFramePosition));

        settings.GroupFrameEnabled = true;
        settings.ToggleMinimized(GroupFrame);
        Assert.True(settings.ApplyScene(closed.Id));
        Assert.Equal((true, true), (settings.GroupFrameEnabled, settings.IsMinimized(GroupFrame)));
        settings.ApplyScene(open);
        Assert.True(settings.IsMinimized(GroupFrame));

        settings.SetFeatureEnabled(GroupFrame, true);
        Assert.Equal((true, true), (settings.GroupFrameEnabled, settings.IsMinimized(GroupFrame)));
        settings.ApplyScene(closed);
        Assert.False(settings.GroupFrameEnabled);
    }

    // Pins saving the frames with a feature switched off: it's captured closed with no place, so a new scene has it closed;
    // a scene saved again (its name once more, Overwrite or its positions button) keeps what it had for it, its state, place
    // and clicks, while the other frames are saved anew.
    [Fact]
    public void A_Scene_Saved_Again_Keeps_What_It_Had_For_A_Feature_Switched_Off()
    {
        using var overlay = new Overlay();
        new SettingsService(overlay.SettingsPath).Update(static s => s.GroupFramePosition = new Point(10, 20));
        var settings = overlay.Start();
        settings.GroupFrameEnabled = true;
        settings.ToggleClickableWithoutFocus(GroupFrame);
        var raid = settings.AddScene("Raid")!;
        settings.SetFeatureEnabled(GroupFrame, false);

        var captured = settings.CaptureFrames().Frames[GroupFrame];
        Assert.Equal((SceneFrameState.Closed, (Point?)null), (captured.State, captured.Position));
        Assert.Equal(SceneFrameState.Closed, settings.AddScene("Other")!.Frames.Single(static row => row.Frame == GroupFrame).State);

        settings.SkillMonitorEnabled = false;
        Assert.Same(raid, settings.AddScene("Raid"));
        settings.OverwriteSceneOrAsk(raid);
        settings.OverwriteSceneOrAsk(raid);
        settings.OverwriteScenePositionsOrAsk(raid);
        settings.OverwriteScenePositionsOrAsk(raid);
        var kept = overlay.Stored("Raid");
        Assert.Equal((SceneFrameState.Open, (Point?)new Point(10, 20), (bool?)true),
            (kept[GroupFrame].State, kept[GroupFrame].Position, kept[GroupFrame].ClickableWithoutFocus));
        Assert.Equal(SceneFrameState.Closed, kept[SettingsFlyoutViewModel.SkillMonitorKey].State);
    }

    // Pins a scene's row of a feature switched off (the settings grey it, build 138): it says so, raised as the switch goes,
    // the map's by its Auto too, the meter's never; the scene's choice for it stays.
    [Fact]
    public void A_Scenes_Row_Says_When_Its_Feature_Is_Switched_Off()
    {
        using var overlay = new Overlay();
        var settings = overlay.Start(newInstall: true);
        settings.GroupFrameEnabled = true;
        var scene = settings.AddScene("Raid")!;
        SceneFrameViewModel Row(string frame) => scene.Frames.Single(row => row.Frame == frame);
        var (group, map, meter) = (Row(GroupFrame), Row(SettingsFlyoutViewModel.MapKey), Row(SettingsFlyoutViewModel.MeterKey));
        List<string?> raised = [];
        group.PropertyChanged += (_, e) => raised.Add(e.PropertyName);
        Assert.Equal((true, false, true), (group.IsFeatureEnabled, map.IsFeatureEnabled, meter.IsFeatureEnabled));
        Assert.False(Row(SettingsFlyoutViewModel.SkillMonitorKey).IsFeatureEnabled);

        settings.SetFeatureEnabled(GroupFrame, false);
        settings.LocalPlayerClass = CharacterClass.Chanter;
        Assert.Equal((false, true, true), (group.IsFeatureEnabled, map.IsFeatureEnabled, meter.IsFeatureEnabled));
        Assert.Contains(nameof(SceneFrameViewModel.IsFeatureEnabled), raised);
        Assert.Equal(SceneFrameState.Open, group.State);
    }

    // Pins the tour's steps (build 138): all of them with every feature on, none about a feature switched off, a new
    // install's skill monitor and twin library, the group frame's three and the fight graphs' alike; the map has none.
    [Fact]
    public void The_Tour_Leaves_Out_The_Steps_Of_A_Feature_Switched_Off()
    {
        string[] all = ["Welcome", "Rows", "Sorting", "Uhs", "Details", "BossSection", "History", "Playback", "Ping", "Hand", "Frames", "GroupFrame", "LootBag",
            "TitleClick", "SkillMonitor", "FightGraphs", "TwinLibrary", "Scenes", "Workflows", "Shortcuts", "Done"];
        using var overlay = new Overlay();
        var settings = overlay.Start(newInstall: true);
        Assert.Equal(all.Except(["SkillMonitor", "TwinLibrary"]), MainWindow.TutorialStepKeys(settings));

        (settings.SkillMonitorFeatureEnabled, settings.TwinLibraryFeatureEnabled) = (true, true);
        Assert.Equal(all, MainWindow.TutorialStepKeys(settings));
        (settings.GroupFrameFeatureEnabled, settings.FightGraphsFeatureEnabled) = (false, false);
        Assert.Equal(all.Except(["GroupFrame", "LootBag", "TitleClick", "FightGraphs"]), MainWindow.TutorialStepKeys(settings));
    }

    // Pins the three windows without a switch of their own (the twin library, the player history, the rotation explorer):
    // open, each is closed (MainWindow, by its Wanted event; closing detaches its place) as its feature is switched off, the
    // player recap's switch being the player history's; switched on again none opens, nor by a scene meanwhile.
    [Fact]
    public void The_Three_Windows_Close_As_Their_Feature_Is_Switched_Off()
    {
        using var overlay = new Overlay();
        var settings = overlay.Start();
        var placement = new FramePlacement(static () => default, static _ => { });
        List<string> wanted = [];
        void Track(string key, bool open)
        {
            wanted.Add($"{key} {open}");
            if (!open)
                settings.DetachFramePlacement(key, placement);
        }

        settings.TwinLibraryWanted += open => Track(SettingsFlyoutViewModel.TwinLibraryKey, open);
        settings.PlayerHistoryWanted += open => Track(SettingsFlyoutViewModel.PlayerHistoryKey, open);
        settings.RotationExplorerWanted += open => Track(SettingsFlyoutViewModel.RotationExplorerKey, open);
        string[] windows = [SettingsFlyoutViewModel.TwinLibraryKey, SettingsFlyoutViewModel.PlayerHistoryKey, SettingsFlyoutViewModel.RotationExplorerKey];
        foreach (var key in windows)
            settings.AttachFramePlacement(key, placement);
        var scene = settings.AddScene("All")!;

        settings.SetFeatureEnabled(SettingsFlyoutViewModel.TwinLibraryKey, false);
        settings.SetFeatureEnabled(SettingsFlyoutViewModel.PlayerRecapKey, false);
        settings.SetFeatureEnabled(SettingsFlyoutViewModel.RotationExplorerKey, false);
        settings.ApplyScene(scene);
        foreach (var key in windows)
            settings.SetFeatureEnabled(key, true);

        Assert.Equal(["TwinLibrary False", "PlayerHistory False", "RotationExplorer False"], wanted);
    }

    // Pins the group frame's loot bag with the group frame switched off: the meter's live frames don't work it out, so it
    // shows nothing; on again, the next frame does.
    [Fact]
    public void The_Loot_Bag_Is_Not_Worked_Out_While_The_Group_Frame_Is_Switched_Off()
    {
        var fixture = Fixture.Create();
        var bag = fixture.Settings.BossParticipation;
        fixture.AppendSceneIdentity(300, "Abcd", isLocalPlayer: true);
        fixture.AppendSceneBossFocus(900_002, "Scene Boss", 50_000, 50_000, 5_500);
        fixture.AppendSceneDamage(300, 900_002, 11000010, 1_000, 6_000, 1);
        fixture.Settings.SetFeatureEnabled(GroupFrame, false);
        fixture.ViewModel.RefreshCombatStatsForTesting();
        Assert.False(bag.IsShown);

        fixture.Settings.SetFeatureEnabled(GroupFrame, true);
        fixture.ViewModel.RefreshCombatStatsForTesting();
        Assert.True(bag.IsShown);
    }

    // Pins the player history switched off in the middle of a run: the run ends there, kept as far as it went (as when you
    // leave its map), so that nothing more is written for it at the overlay's end (End) and no later clear counts for it.
    [Fact]
    public void A_Run_Ends_As_The_Player_History_Is_Switched_Off()
    {
        var clears = 0L;
        var store = new PlayerHistoryStore(Fixture.NewSettingsPath());
        var recorder = new PlayerHistoryRecorder(store, () => clears, static () => (0, 0));
        var fixture = Fixture.Create(history: recorder);
        fixture.AppendSceneMap(600_013, 1);
        fixture.AppendSceneIdentity(300, "Abcd", isLocalPlayer: true, originServerId: 1301);
        fixture.AppendSceneIdentity(301, "Efgh", originServerId: 1301);
        fixture.AppendScenePlayerGroupMember(301, PlayerGroupMembership.Party(1));
        fixture.ViewModel.RefreshCombatStatsForTesting();
        Assert.Empty(store.Summaries());

        fixture.Settings.SetFeatureEnabled(SettingsFlyoutViewModel.PlayerHistoryKey, false);
        clears++;
        recorder.End(DateTimeOffset.Now);
        var run = Assert.Single(store.RunsWith(1301, "Efgh"));
        Assert.Equal((600_013u, false), (run.MapId, run.Cleared));
    }

    // Pins the twin library switched off: nobody is looked up, not you (Update myself on overlay start) nor your group (Look up
    // automatically), and the details' Digital twin tab is hidden, an open one going back to the first tab; on again, the tab
    // is back and the next frame looks you up.
    [Fact]
    public void Nobody_Is_Looked_Up_And_The_Twin_Tab_Hides_While_The_Twin_Library_Is_Switched_Off()
    {
        var website = new Website();
        using var twins = new DigitalTwinService(new HttpClient(website), TimeSpan.Zero);
        var fixture = Fixture.Create(twins: twins);
        twins.RequestGap = TimeSpan.Zero;
        (fixture.Settings.UpdateMyselfOnStart, fixture.Settings.LookUpDigitalTwins) = (true, true);
        var details = fixture.ViewModel.CombatantDetails;
        details.IsTwinSelected = true;

        fixture.Settings.SetFeatureEnabled(SettingsFlyoutViewModel.TwinLibraryKey, false);
        Assert.Equal((false, true), (details.ShowsTwinTab, details.IsOutgoingSelected));
        fixture.AppendSceneIdentity(300, "Abcd", isLocalPlayer: true, originServerId: 1301);
        fixture.AppendSceneDamage(300, 900_003, 11000010, 100, 2_000, 1);
        fixture.ViewModel.RefreshCombatStatsForTesting();
        Assert.Equal((DigitalTwinState.None, 0), (twins.Get(1301, "Abcd").State, website.Requests));

        fixture.Settings.SetFeatureEnabled(SettingsFlyoutViewModel.TwinLibraryKey, true);
        Assert.True(details.ShowsTwinTab);
        fixture.ViewModel.RefreshCombatStatsForTesting();
        Assert.NotEqual(DigitalTwinState.None, twins.Get(1301, "Abcd").State);
    }

    // The website as far as a lookup's first request: it knows nobody.
    private sealed class Website : HttpMessageHandler
    {
        private int _requests;

        public int Requests => Volatile.Read(ref _requests);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _requests);
            return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.NotFound));
        }
    }
}
