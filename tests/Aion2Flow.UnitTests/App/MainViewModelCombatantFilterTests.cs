using System.Text.Json.Nodes;
using Avalonia.Media;
using Avalonia.Threading;
using Cloris.Aion2Flow.Capture;
using Cloris.Aion2Flow.Presentation;
using Cloris.Aion2Flow.Resources.Catalog;
using Cloris.Aion2Flow.SceneRuntime;
using Cloris.Aion2Flow.SceneRuntime.Archive;
using Cloris.Aion2Flow.SceneRuntime.Identity;
using Cloris.Aion2Flow.SceneRuntime.Journal;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.SceneRuntime.Observation;
using Cloris.Aion2Flow.SceneRuntime.Playback;
using Cloris.Aion2Flow.SceneRuntime.Projection;
using Cloris.Aion2Flow.SceneRuntime.Stores;
using Cloris.Aion2Flow.SceneRuntime.Twins;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Hotkeys;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.Tests.SceneRuntime;
using Cloris.Aion2Flow.ViewModels;

namespace Cloris.Aion2Flow.Tests.App;

public sealed class MainViewModelCombatantFilterTests
{
    [Fact]
    public void EncounterTimeDisplayFormat_PropagatesToCombatantDetails()
    {
        var fixture = MainViewModelFixture.Create();

        fixture.Settings.EncounterTimeDisplayFormat =
            EncounterTimeDisplayFormat.MinutesSeconds;

        Assert.Equal(
            EncounterTimeDisplayFormat.MinutesSeconds,
            fixture.ViewModel.CombatantDetails
                .OutgoingDetail.EncounterTimeDisplayFormat);
        Assert.Equal(
            EncounterTimeDisplayFormat.MinutesSeconds,
            fixture.ViewModel.CombatantDetails
                .IncomingDetail.EncounterTimeDisplayFormat);
    }

    [Fact]
    public void LivePlaybackContextUsesSessionBoundSource()
    {
        var fixture = MainViewModelFixture.Create();

        var context = fixture.ViewModel.CreateLivePlaybackContext();

        Assert.Equal(ScenePlaybackSourceKind.Live, context.Source.SourceKind);
        Assert.Equal(fixture.SceneId, context.Source.EncounterId);
        Assert.Same(fixture.MetadataRegistry, context.DisplayContext.MetadataRegistry);
        Assert.True(context.Source.CreateTimelineSegment().IsLiveGrowing);
        context.Source.Dispose();
    }

    [Fact]
    public void LivePlaybackContextRemainsLiveWhenArchivedSceneIsSelected()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.AppendSceneEncounter(300, "Archived Player", 400, 3_000, 5_000);
        fixture.ViewModel.RefreshCombatStatsForTesting();
        fixture.ViewModel.ArchiveCurrentEncounterCommand.Execute(null);
        var history = Assert.Single(fixture.ViewModel.EncounterHistory);
        fixture.ViewModel.SelectedEncounterHistory = history;

        var context = fixture.ViewModel.CreateLivePlaybackContext();

        Assert.Equal(ScenePlaybackSourceKind.Live, context.Source.SourceKind);
        Assert.Equal(fixture.SceneId, context.Source.EncounterId);
        Assert.Same(fixture.MetadataRegistry, context.DisplayContext.MetadataRegistry);
        Assert.True(context.Source.CreateTimelineSegment().IsLiveGrowing);
        context.Source.Dispose();
    }

    [Fact]
    public void ShouldDisplayCombatant_Hides_Known_Npc_Even_If_Class_Was_Previously_Inferred()
    {
        const int npcInstanceId = 19945;
        var fixture = MainViewModelFixture.Create();
        fixture.AppendSceneNpc(npcInstanceId, 2100350, NpcKind.Monster);
        fixture.AppendSceneDamage(npcInstanceId, 100, 11000010, 200, 1_000, 1);
        fixture.ViewModel.RefreshCombatStatsForTesting();

        Assert.DoesNotContain(fixture.ViewModel.Combatants, x => x.Id == npcInstanceId);
    }

    [Fact]
    public void ShouldDisplayCombatant_Hides_Combatants_Without_Player_Class()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.AppendSceneDamage(38924, 100, 999_999, 200, 1_000, 1);
        fixture.ViewModel.RefreshCombatStatsForTesting();

        Assert.DoesNotContain(fixture.ViewModel.Combatants, x => x.Id == 38924);
    }

    [Fact]
    public void ShouldDisplayCombatant_Keeps_Player_Class_When_Not_Npc()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.AppendSceneEncounter(12669, "Player", 400, 1_000, 2_000);
        fixture.ViewModel.RefreshCombatStatsForTesting();

        Assert.Contains(fixture.ViewModel.Combatants, x => x.Id == 12669);
    }

    [Fact]
    public void RefreshCombatStats_AllScope_UsesExistingVisiblePlayerLogic()
    {
        var fixture = MainViewModelFixture.Create();
        AppendScopedCombatants(fixture);

        fixture.ViewModel.RefreshCombatStatsForTesting();

        Assert.Equal([100, 200, 300, 400], fixture.ViewModel.Combatants.Select(static row => row.Id));
    }

    [Fact]
    public void RefreshCombatStats_SelfScope_ShowsOnlyLocalPlayer()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.Settings.CombatantStatisticsScope = CombatantStatisticsScope.Self;
        AppendScopedCombatants(fixture);

        fixture.ViewModel.RefreshCombatStatsForTesting();

        Assert.Equal([100], fixture.ViewModel.Combatants.Select(static row => row.Id));
    }

    [Fact]
    public void RefreshCombatStats_SelfScope_UsesLocalPlayerIdentityWithoutClass()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.Settings.CombatantStatisticsScope = CombatantStatisticsScope.Self;
        fixture.AppendSceneIdentity(100, "Self", isLocalPlayer: true);
        fixture.AppendSceneIdentity(200, "Other");
        fixture.AppendSceneDamage(100, 900_002, 999_999, 500, 3_000, 1);
        fixture.AppendSceneDamage(200, 900_002, 11000010, 1_000, 3_100, 2);

        fixture.ViewModel.RefreshCombatStatsForTesting();

        var row = Assert.Single(fixture.ViewModel.Combatants);
        Assert.Equal(100, row.Id);
        Assert.Null(row.CharacterClass);
    }

    // The bottom bar's own values (build 142) are your row of the table (OwnRow; of a boss fight you're in while it goes on
    // since build 143, DungeonOverviewTests), looked up while the bar shows one of them (UHS and Rec. too since build 145), at
    // once when one is picked; while you aren't in the table, or the bar shows none, a blank row, "–" everywhere.
    [Fact]
    public void The_Bottom_Bars_Own_Values_Come_From_Your_Row()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.AppendSceneIdentity(100, "Abcd", isLocalPlayer: true);
        fixture.AppendSceneIdentity(200, "Efgh");
        fixture.AppendSceneDamage(200, 900_002, 11000010, 800, 3_000, 1);
        fixture.ViewModel.RefreshCombatStatsForTesting();
        fixture.Settings.ToggleFooterColumn(CombatantSortMetric.TotalDamage);

        var blank = fixture.ViewModel.OwnRow;
        Assert.Equal([CombatantSortMetric.TotalDamage], fixture.ViewModel.CombatantColumns.FooterColumns);
        Assert.DoesNotContain(fixture.ViewModel.Combatants, row => ReferenceEquals(row, blank));
        Assert.True(double.IsNaN(blank.Damage) && double.IsNaN(blank.DamagePerSecond) && double.IsNaN(blank.Kills) && double.IsNaN(blank.RecoveryTime) && double.IsNaN(blank.BossShareRatio));
        Assert.Equal("–", blank.CombatPowerText);

        fixture.AppendSceneDamage(100, 900_002, 11000010, 1_000, 3_100, 2);
        fixture.ViewModel.RefreshCombatStatsForTesting();
        var own = fixture.ViewModel.OwnRow;
        Assert.Same(fixture.ViewModel.Combatants.Single(static row => row.Id == 100), own);
        Assert.Equal(1_000d, own.Damage);

        fixture.Settings.ToggleFooterColumn(CombatantSortMetric.TotalDamage);
        Assert.Empty(fixture.ViewModel.CombatantColumns.FooterColumns);
        Assert.Same(blank, fixture.ViewModel.OwnRow);
        fixture.Settings.ToggleFooterColumn(CombatantSortMetric.Kills);
        Assert.Same(own, fixture.ViewModel.OwnRow);
    }

    // The bar's Time alive (build 142) is worked out while only the bar shows it, not its column in the table.
    [Fact]
    public void The_Bottom_Bars_Time_Alive_Is_Worked_Out_Without_Its_Column()
    {
        AvaloniaTestHost.Run(() =>
        {
            var fixture = MainViewModelFixture.Create();
            fixture.AppendSceneIdentity(300, "Abcd", isLocalPlayer: true);
            fixture.AppendSceneHp(300, 9_000, 1_000, 1);
            fixture.AppendSceneDamage(300, 900_002, 11000010, 1_000, 3_000, 2);
            // A second hit, so the fight has a time (with none, Time alive is "–" anyway).
            fixture.AppendSceneDamage(300, 900_002, 11000010, 1_000, 6_000, 3);
            fixture.ViewModel.RefreshCombatStatsForTesting();
            Assert.True(fixture.ViewModel.EncounterDuration > TimeSpan.Zero);
            var abcd = fixture.ViewModel.Combatants.Single(static row => row.Id == 300);
            Assert.True(double.IsNaN(abcd.TimeAlive));

            fixture.Settings.ToggleFooterColumn(CombatantSortMetric.TimeAlive);
            Assert.False(fixture.ViewModel.CombatantColumns.ShowTimeAliveColumn);
            Assert.Same(abcd, fixture.ViewModel.OwnRow);
            RunUntil(() => !double.IsNaN(fixture.ViewModel.OwnRow.TimeAlive));
            Assert.Equal(" (100%)", fixture.ViewModel.OwnRow.TimeAliveShare);
        });
    }

    [Fact]
    public void RefreshCombatStats_PartyScope_ShowsLocalPlayerAndPartyMembers()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.Settings.CombatantStatisticsScope = CombatantStatisticsScope.Party;
        AppendScopedCombatants(fixture);

        fixture.ViewModel.RefreshCombatStatsForTesting();

        Assert.Equal([100, 200], fixture.ViewModel.Combatants.Select(static row => row.Id));
    }

    [Fact]
    public void RefreshCombatStats_ForceScope_ShowsLocalPlayerPartyAndForceMembers()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.Settings.CombatantStatisticsScope = CombatantStatisticsScope.Force;
        AppendScopedCombatants(fixture);

        fixture.ViewModel.RefreshCombatStatsForTesting();

        Assert.Equal([100, 200, 300], fixture.ViewModel.Combatants.Select(static row => row.Id));
    }

    [Fact]
    public void RefreshCombatStats_SceneMode_DisplaysSceneSnapshot()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.AppendSceneEncounter(300, "Scene Player", 400, 3_000, 5_000);

        fixture.ViewModel.RefreshCombatStatsForTesting();

        var row = Assert.Single(fixture.ViewModel.Combatants);
        Assert.Equal(300, row.Id);
        Assert.Equal(400, row.Damage);
        Assert.Equal(TimeSpan.FromSeconds(2), fixture.ViewModel.EncounterDuration);
    }

    [Fact]
    public void RefreshCombatStats_SceneMode_UsesSceneDisplayName()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.AppendSceneEncounter(300, "Scene Name", 400, 3_000, 5_000);

        fixture.ViewModel.RefreshCombatStatsForTesting();

        var row = Assert.Single(fixture.ViewModel.Combatants);
        Assert.Equal("Scene Name", fixture.ViewModel.DisplayContext!.ResolveEntityName(row.Id));
    }

    [Fact]
    public void RefreshCombatStats_SceneMode_RebuildsDisplayContextWhenMetadataChanges()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.AppendSceneEncounter(300, "Scene Player", 400, 3_000, 5_000);
        fixture.ViewModel.RefreshCombatStatsForTesting();
        var contextBeforeMetadata = fixture.ViewModel.DisplayContext;

        fixture.MetadataRegistry.UpsertPcMetadata(300, "Scene Player", legionName: "Aether");
        fixture.ViewModel.RefreshCombatStatsForTesting();

        Assert.NotSame(contextBeforeMetadata, fixture.ViewModel.DisplayContext);
        Assert.True(fixture.ViewModel.DisplayContext!.TryResolvePcMetadata(300, out var metadata));
        Assert.Equal("Aether", metadata.LegionName);
    }

    [Fact]
    public void RefreshCombatStats_SceneMode_FiltersNpcFromSceneStore()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.AppendSceneEncounter(300, "Scene Player", 400, 3_000, 5_000);
        fixture.AppendSceneNpc(900_002, 2_100_350, NpcKind.Monster);

        fixture.ViewModel.RefreshCombatStatsForTesting();

        var row = Assert.Single(fixture.ViewModel.Combatants);
        Assert.Equal(300, row.Id);
    }

    [Fact]
    public void RefreshCombatStats_SceneMode_UsesSceneBossFocus()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.AppendSceneEncounter(300, "Scene Player", 400, 3_000, 5_000);
        fixture.AppendSceneBossFocus(900_002, "Scene Boss", 25_000, 50_000, 5_500);

        fixture.ViewModel.RefreshCombatStatsForTesting();

        var focus = Assert.Single(fixture.ViewModel.BossFocuses);
        Assert.Equal(900_002, focus.InstanceId);
        Assert.Equal("NPC-2100351", fixture.ViewModel.DisplayContext!.ResolveNpcName(focus.InstanceId));
        Assert.Equal(25_000, focus.Hp);
        Assert.Equal(50_000, focus.MaxHp);
    }

    // A boss fight's title names the boss where the game data knows it ("Boss #1 (Kromede's Desolation)"); an NPC it
    // doesn't know keeps the number alone (as in the other tests here).
    [Fact]
    public void Boss_Fight_Title_Names_The_Boss()
    {
        var fixture = MainViewModelFixture.Create();
        var localization = fixture.ViewModel.Localization;
        fixture.AppendSceneEncounter(300, "Scene Player", 400, 3_000, 5_000);
        fixture.AppendSceneBossFocus(900_002, 2_300_261, NpcKind.Boss, 50_000, 50_000, 5_500);
        fixture.AppendSceneDamage(300, 900_002, 11000010, 1_000, 6_000, 3);

        fixture.ViewModel.RefreshCombatStatsForTesting();

        var name = fixture.ViewModel.DisplayContext!.ResolveNpcCodeName(2_300_261);
        Assert.DoesNotContain("NPC-", name);
        Assert.True(fixture.ViewModel.CurrentBossFight.IsVisible);
        Assert.Equal(string.Format(localization["BossFight_Title"], $"1 ({name})"), fixture.ViewModel.CurrentBossFight.Title);
    }

    // The fight graphs follow the meter's pulls on the frame's clock: the first frame looks right away, later ones once a
    // second (a pull that starts after the frame opened shows up within a second).
    [Fact]
    public void Fight_Graphs_Pick_Up_A_Live_Pull_Within_A_Second()
    {
        var fixture = MainViewModelFixture.Create();
        var settingsService = new SettingsService(MainViewModelFixture.NewSettingsPath());
        var graphs = new FightGraphsViewModel(fixture.ViewModel, fixture.Settings,
            new PlayerNameDisplayService(settingsService, fixture.ViewModel.Localization), settingsService);
        var now = Environment.TickCount64;
        graphs.RefreshIfDue(now);
        Assert.False(graphs.HasFight);

        fixture.AppendSceneEncounter(300, "Scene Player", 400, 3_000, 5_000);
        fixture.AppendSceneBossFocus(900_002, "Scene Boss", 50_000, 50_000, 5_500);
        fixture.AppendSceneDamage(300, 900_002, 11000010, 1_000, 6_000, 3);
        fixture.ViewModel.RefreshCombatStatsForTesting();
        graphs.RefreshIfDue(now + 500);
        Assert.False(graphs.HasFight);

        graphs.RefreshIfDue(now + 1_000);
        Assert.True(graphs.HasFight);
        Assert.Equal(0, graphs.SelectedFightIndex);
    }

    // Minimized or on another tab, the fight graphs follow the pulls, the pick and the banner as a frame on view does, but
    // don't work out the live pull still going on; the first frame they show again works it out at once, not a second later.
    [Fact]
    public void Fight_Graphs_Work_Out_No_Live_Pull_Unseen_And_Catch_Up_When_Shown()
    {
        var fixture = MainViewModelFixture.Create();
        var settingsService = new SettingsService(MainViewModelFixture.NewSettingsPath());
        var names = new PlayerNameDisplayService(settingsService, fixture.ViewModel.Localization);
        var seen = new FightGraphsViewModel(fixture.ViewModel, fixture.Settings, names, settingsService);
        var otherTab = new FightGraphsViewModel(fixture.ViewModel, fixture.Settings, names, settingsService) { Tab = FightGraphsTab.Best };
        var building = typeof(FightGraphsViewModel).GetField("_building", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var buildingFight = typeof(FightGraphsViewModel).GetField("_buildingFight", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        fixture.AppendSceneEncounter(300, "Scene Player", 400, 3_000, 5_000);
        fixture.AppendSceneBossFocus(900_002, "Scene Boss", 50_000, 50_000, 5_500);
        fixture.AppendSceneDamage(300, 900_002, 11000010, 1_000, 6_000, 3);
        fixture.ViewModel.RefreshCombatStatsForTesting();
        var now = Environment.TickCount64;

        seen.RefreshIfDue(now);
        otherTab.RefreshIfDue(now);
        Assert.NotNull(building.GetValue(seen));
        Assert.Null(building.GetValue(otherTab));
        Assert.Equal(Shown(seen), Shown(otherTab));

        otherTab.Tab = FightGraphsTab.Fight;
        otherTab.RefreshIfDue(now + 1);
        Assert.NotNull(building.GetValue(otherTab));
        Assert.Equal(buildingFight.GetValue(seen), buildingFight.GetValue(otherTab));

        // Minimized the same.
        fixture.Settings.ToggleMinimized(SettingsFlyoutViewModel.FightGraphsKey);
        var minimized = new FightGraphsViewModel(fixture.ViewModel, fixture.Settings, names, settingsService);
        minimized.RefreshIfDue(now);
        Assert.Null(building.GetValue(minimized));
        Assert.Equal(Shown(seen), Shown(minimized));
        minimized.RefreshIfDue(now + 1);
        Assert.Null(building.GetValue(minimized));
        fixture.Settings.ToggleMinimized(SettingsFlyoutViewModel.FightGraphsKey);
        minimized.RefreshIfDue(now + 2);
        Assert.NotNull(building.GetValue(minimized));
        Assert.Equal(buildingFight.GetValue(seen), buildingFight.GetValue(minimized));

        static string Shown(FightGraphsViewModel graphs) =>
            string.Join("|", string.Join(",", graphs.Fights), graphs.SelectedFightIndex, graphs.HasFight, graphs.StatusText, graphs.BannerText, graphs.IsPullStored, graphs.StoreStatus);
    }

    // Unseen, a pull that's over is still worked out (once, as before), and so is a history entry's pull, even one saved
    // while it went on: their graphs are final when the frame shows again. Only the live pull still going on waits.
    [Fact]
    public void Fight_Graphs_Still_Work_Out_Pulls_That_Are_Over_Unseen()
    {
        var building = typeof(FightGraphsViewModel).GetField("_building", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var now = Environment.TickCount64;

        var killed = MainViewModelFixture.Create();
        killed.AppendSceneEncounter(300, "Scene Player", 400, 3_000, 5_000);
        killed.AppendSceneBossFocus(900_002, "Scene Boss", 50_000, 50_000, 5_500);
        killed.AppendSceneDamage(300, 900_002, 11000010, 1_000, 6_000, 3);
        killed.AppendSceneHp(900_002, 0, 7_000, 4);
        killed.ViewModel.RefreshCombatStatsForTesting();
        Assert.Equal(global::Cloris.Aion2Flow.SceneRuntime.Combat.BossFightOutcome.Killed, killed.ViewModel.CreateFightGraphSource().Fights[^1].Outcome);
        var unseenKill = Unseen(killed);
        unseenKill.RefreshIfDue(now);
        Assert.True(unseenKill.HasFight);
        Assert.NotNull(building.GetValue(unseenKill));

        var saved = MainViewModelFixture.Create();
        saved.AppendSceneEncounter(300, "Scene Player", 400, 3_000, 5_000);
        saved.AppendSceneBossFocus(900_002, "Scene Boss", 50_000, 50_000, 5_500);
        saved.AppendSceneDamage(300, 900_002, 11000010, 1_000, 6_000, 3);
        saved.ViewModel.RefreshCombatStatsForTesting();
        saved.ViewModel.ArchiveCurrentEncounterCommand.Execute(null);
        Assert.Equal(global::Cloris.Aion2Flow.SceneRuntime.Combat.BossFightOutcome.Ongoing, saved.ViewModel.SelectedEncounterHistory!.Record.ScenePayload.BossFights[^1].Outcome);
        var unseenHistory = Unseen(saved);
        unseenHistory.RefreshIfDue(now);
        Assert.True(unseenHistory.HasFight);
        Assert.NotNull(building.GetValue(unseenHistory));

        static FightGraphsViewModel Unseen(MainViewModelFixture fixture)
        {
            var settingsService = new SettingsService(MainViewModelFixture.NewSettingsPath());
            return new FightGraphsViewModel(fixture.ViewModel, fixture.Settings, new PlayerNameDisplayService(settingsService, fixture.ViewModel.Localization), settingsService)
            {
                Tab = FightGraphsTab.Best,
            };
        }
    }

    // A pull that's over is worked out once, and again when who counts in it changes, as its row in the meter is: Efgh,
    // 400 HP short from 1.5 s to the last blow at 3 s, is named a member of your party only after the kill (a membership
    // from the scene's start, as one carried in from the map before), and the party's UHS line then has their 600.
    [Fact]
    public void A_Pull_That_Is_Over_Is_Worked_Out_Anew_When_Who_Counts_Changes()
    {
        AvaloniaTestHost.Run(() =>
        {
            var fixture = MainViewModelFixture.Create();
            var settingsService = new SettingsService(MainViewModelFixture.NewSettingsPath());
            var graphs = new FightGraphsViewModel(fixture.ViewModel, fixture.Settings, new PlayerNameDisplayService(settingsService, fixture.ViewModel.Localization), settingsService);
            fixture.AppendSceneIdentity(301, "Abcd", isLocalPlayer: true, characterClass: CharacterClass.Cleric);
            fixture.AppendSceneIdentity(300, "Efgh", characterClass: CharacterClass.Gladiator);
            fixture.AppendSceneBossFocus(900_002, "Scene Boss", 50_000, 50_000, 500);
            fixture.AppendSceneDamage(300, 900_002, 11000010, 1_000, 1_000, 1);
            fixture.AppendSceneGroupStatus(300, 600, 1_000, 1_500, 2);
            fixture.AppendSceneDamage(301, 900_002, 11000010, 1_000, 3_000, 3);
            fixture.AppendSceneHp(900_002, 0, 3_100, 4);
            fixture.ViewModel.RefreshCombatStatsForTesting();
            var now = Environment.TickCount64;
            graphs.RefreshIfDue(now);
            RunUntil(() => PartyUhs(graphs) is not null);
            Assert.Equal(0, PartyUhs(graphs));

            fixture.AppendScenePlayerGroupMember(300, PlayerGroupMembership.Party(1));
            fixture.ViewModel.RefreshCombatStatsForTesting();
            graphs.RefreshIfDue(now + 1_000);
            RunUntil(() => PartyUhs(graphs) > 0);
            Assert.Equal(600, PartyUhs(graphs));
        });

        static double? PartyUhs(FightGraphsViewModel graphs) =>
            graphs.Graphs.Single(static graph => graph.Metric == FightMetric.UnhealedHealth).Model?.Series
                .Single(series => series.Label == graphs.Settings.Localization["FightGraphs_Party"]).Values.Sum();
    }

    [Fact]
    public void RefreshCombatStats_Wipe_Stays_Under_The_Boss_Bar_Until_The_Next_Pull()
    {
        var fixture = MainViewModelFixture.Create();
        var localization = fixture.ViewModel.Localization;
        fixture.AppendSceneEncounter(300, "Scene Player", 400, 3_000, 5_000);
        fixture.AppendSceneBossFocus(900_002, "Scene Boss", 50_000, 50_000, 5_500);
        fixture.AppendSceneDamage(300, 900_002, 11000010, 1_000, 6_000, 3);
        fixture.AppendSceneHp(900_002, 49_000, 6_100, 4);
        fixture.AppendSceneHp(900_002, 50_000, 9_000, 5);

        fixture.ViewModel.RefreshCombatStatsForTesting();

        var section = fixture.ViewModel.CurrentBossFight;
        Assert.True(section.IsVisible);
        Assert.Equal(string.Format(localization["BossFight_FailedAttempt"], 1, 1), section.Title);
        Assert.Equal(1_000, Assert.Single(section.Rows).Damage);
        Assert.Empty(fixture.ViewModel.BossFights);

        // The boss bar times out while the group runs back; the wipe stays up.
        fixture.ExpireBossFocusData();
        fixture.ViewModel.RefreshCombatStatsForTesting();
        Assert.Empty(fixture.ViewModel.BossFocuses);
        Assert.True(section.IsVisible);
        Assert.Equal(string.Format(localization["BossFight_FailedAttempt"], 1, 1), section.Title);

        fixture.AppendSceneDamage(300, 900_002, 11000010, 2_000, 15_000, 6);
        fixture.ViewModel.RefreshCombatStatsForTesting();

        Assert.Equal(string.Format(localization["BossFight_Title"], 1), section.Title);
        Assert.Equal(2_000, Assert.Single(section.Rows).Damage);
        var failed = Assert.Single(fixture.ViewModel.BossFights);
        Assert.Equal(string.Format(localization["BossFight_FailedAttempt"], 1, 1), failed.Title);
        Assert.False(failed.IsExpanded);
        Assert.Equal(1_000, Assert.Single(failed.Rows).Damage);

        // A fight's row opens the detail of that fight only, the table's row the whole encounter. The table keeps the
        // selection either way (it lets go of rows it doesn't hold).
        var details = fixture.ViewModel.CombatantDetails;
        var tableRow = Assert.Single(fixture.ViewModel.Combatants);
        fixture.ViewModel.SelectCombatantRow(Assert.Single(failed.Rows));
        Assert.Same(tableRow, fixture.ViewModel.SelectedCombatant);
        Assert.Equal(1_000, details.OutgoingDamage.Total);
        Assert.Equal(failed.Title, details.ScopeText);

        fixture.ViewModel.RefreshCombatStatsForTesting();
        Assert.Equal(1_000, details.OutgoingDamage.Total);

        fixture.ViewModel.SelectCombatantRow(tableRow);
        Assert.Equal(3_400, details.OutgoingDamage.Total);
        Assert.Null(details.ScopeText);
    }

    [Fact]
    public void The_Bottom_Bar_Gets_The_Boss_Sections_Dps_Check_In_Short()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.ViewModel.SettingsFlyout.BossTimeLimitMinutes = 5;
        fixture.AppendSceneEncounter(300, "Scene Player", 400, 3_000, 5_000);
        fixture.AppendSceneBossFocus(900_002, "Scene Boss", 50_000, 50_000, 5_500);
        fixture.AppendSceneDamage(300, 900_002, 11000010, 1_000, 6_000, 3);
        fixture.AppendSceneDamage(300, 900_002, 11000010, 2_000, 8_000, 4);
        fixture.AppendSceneHp(900_002, 47_000, 8_100, 5);

        fixture.ViewModel.RefreshCombatStatsForTesting();

        var section = fixture.ViewModel.CurrentBossFight;
        Assert.True(section.HasDpsCheck);
        Assert.False(section.IsBehind);
        Assert.Equal("(+1.34k)", section.DpsGapShortText); // 3,000 in 2 s against 47,000 HP in 298 s: 1,500/s - 157.7/s

        fixture.AppendSceneDamage(300, 900_002, 11000010, 1_000, 108_000, 6);
        fixture.AppendSceneHp(900_002, 46_000, 108_100, 7);
        fixture.ViewModel.RefreshCombatStatsForTesting();
        Assert.True(section.IsBehind);
        Assert.Equal("(−193)", section.DpsGapShortText); // 4,000 in 102 s against 46,000 HP in 198 s: 39.2/s - 232.3/s

        fixture.AppendSceneDamage(300, 900_002, 11000010, 1_000, 308_000, 8);
        fixture.AppendSceneHp(900_002, 45_000, 308_100, 9);
        fixture.ViewModel.RefreshCombatStatsForTesting();
        Assert.True(section.IsBehind);
        Assert.Equal("(−∞)", section.DpsGapShortText);

        fixture.ViewModel.SettingsFlyout.ShowFocusStatusBar = false; // no section under the bar, no gap below
        fixture.ViewModel.RefreshCombatStatsForTesting();
        Assert.False(section.HasDpsCheck);
    }

    [Fact]
    public void RefreshCombatStats_BossSceneWithoutBossFocus_HidesBossShareColumn()
    {
        var fixture = MainViewModelFixture.Create(SceneKind.Boss);
        fixture.AppendSceneEncounter(300, "Scene Player", 400, 3_000, 5_000);

        fixture.ViewModel.RefreshCombatStatsForTesting();

        Assert.Empty(fixture.ViewModel.BossFocuses);
        Assert.False(fixture.ViewModel.CombatantColumns.ShowBossShareColumn);
    }

    [Fact]
    public void BossShareColumn_Can_Be_Turned_Off_In_The_Settings()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.AppendSceneEncounter(300, "Scene Player", 400, 3_000, 5_000);
        fixture.AppendSceneBossFocus(900_002, "Scene Boss", 700, 1_000, 5_500);
        fixture.ViewModel.RefreshCombatStatsForTesting();
        Assert.True(fixture.ViewModel.CombatantColumns.ShowBossShareColumn);

        fixture.Settings.ShowBossShareColumn = false;
        Assert.False(fixture.ViewModel.CombatantColumns.ShowBossShareColumn);
        fixture.ViewModel.RefreshCombatStatsForTesting();
        Assert.False(fixture.ViewModel.CombatantColumns.ShowBossShareColumn);

        fixture.Settings.ShowBossShareColumn = true;
        Assert.True(fixture.ViewModel.CombatantColumns.ShowBossShareColumn);
    }

    [Fact]
    public void RefreshCombatStats_StandardScene_BossFocusTimeoutHidesBossShareColumn()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.AppendSceneEncounter(300, "Scene Player", 400, 3_000, 5_000);
        fixture.AppendSceneBossFocus(900_002, "Scene Boss", 700, 1_000, 5_500);

        fixture.ViewModel.RefreshCombatStatsForTesting();
        Assert.True(fixture.ViewModel.CombatantColumns.ShowBossShareColumn);

        fixture.ExpireBossFocusData();
        fixture.ViewModel.RefreshCombatStatsForTesting();

        Assert.Empty(fixture.ViewModel.BossFocuses);
        Assert.False(fixture.ViewModel.CombatantColumns.ShowBossShareColumn);
        Assert.Equal(0d, Assert.Single(fixture.ViewModel.Combatants).BossShareRatio);
    }

    // A killed boss leaves the bar 10 s after it was last seen, but its share column stays, as in the history (a boss
    // that is merely out of sight takes it along, see above).
    [Fact]
    public void RefreshCombatStats_StandardScene_KilledBossKeepsBossShareColumnAfterFocusTimeout()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.AppendSceneNickname(300, "First");
        fixture.AppendSceneDamage(300, 900_002, 11000010, 500, 3_000, 1);
        fixture.AppendSceneBossFocus(900_002, "Scene Boss", 0, 1_000, 3_500);
        fixture.ViewModel.RefreshCombatStatsForTesting();
        var share = Assert.Single(fixture.ViewModel.Combatants).BossShareRatio;
        Assert.True(share > 0);

        fixture.ExpireBossFocusData();
        fixture.ViewModel.RefreshCombatStatsForTesting();

        Assert.Empty(fixture.ViewModel.BossFocuses);
        Assert.True(fixture.ViewModel.CombatantColumns.ShowBossShareColumn);
        Assert.Equal(share, Assert.Single(fixture.ViewModel.Combatants).BossShareRatio);
    }

    [Fact]
    public void RefreshCombatStats_FrozenBossScene_KeepsBossShareColumnAfterFocusTimeout()
    {
        var fixture = MainViewModelFixture.Create(SceneKind.Boss);
        var sink = fixture.CreateLiveSink();
        var origin = fixture.SceneStartedMilliseconds;
        var metadataSource = new PacketObservationSource(origin + 100, 0, 0, 0, 100, default);
        sink.AppendNickname(in metadataSource, 100, "Player", characterClass: CharacterClass.Gladiator);
        sink.AppendNpcCode(in metadataSource, 300, 2_100_002);
        sink.AppendNpcKind(in metadataSource, 300, NpcKind.Boss);

        AppendDamage(sink, 100, 300, 11000010, 700, origin + 1_000, 1);
        sink.CompleteFlush(1);
        fixture.ViewModel.RefreshCombatStatsForTesting();

        Assert.Equal(BossSceneState.Recording, fixture.BossState);
        var beforeFreeze = Assert.Single(fixture.ViewModel.BossFocuses);
        Assert.Single(fixture.ViewModel.Combatants);

        var deathSource = new PacketObservationSource(origin + 2_000, 2, 0, 0, 2_000, default);
        sink.AppendNpcHp(in deathSource, 300, 0, 1_000);
        sink.CompleteFlush(2);
        fixture.ViewModel.RefreshCombatStatsForTesting();

        Assert.Equal(BossSceneState.Frozen, fixture.BossState);
        Assert.Single(fixture.ViewModel.BossFocuses);
        Assert.True(fixture.ViewModel.CombatantColumns.ShowBossShareColumn);
        var beforeTimeoutShare = Assert.Single(fixture.ViewModel.Combatants).BossShareRatio;

        fixture.ExpireBossFocusData();
        fixture.ViewModel.RefreshCombatStatsForTesting();

        var afterTimeout = Assert.Single(fixture.ViewModel.BossFocuses);
        Assert.Equal(beforeFreeze.InstanceId, afterTimeout.InstanceId);
        Assert.Equal(BossSceneState.Frozen, fixture.BossState);
        Assert.True(fixture.ViewModel.CombatantColumns.ShowBossShareColumn);
        Assert.Equal(beforeTimeoutShare, Assert.Single(fixture.ViewModel.Combatants).BossShareRatio);
    }

    [Fact]
    public void RefreshCombatStats_FrozenBossScene_RestoresFocusAfterViewingArchive()
    {
        var fixture = MainViewModelFixture.Create(SceneKind.Boss);
        fixture.AppendSceneEncounter(901, "Archived Player", 400, 3_000, 5_000);
        fixture.ViewModel.RefreshCombatStatsForTesting();
        fixture.ViewModel.ArchiveCurrentEncounterCommand.Execute(null);
        var history = Assert.Single(fixture.ViewModel.EncounterHistory);
        fixture.ViewModel.ReturnToLiveCommand.Execute(null);

        var sink = fixture.CreateLiveSink();
        var origin = fixture.SceneStartedMilliseconds;
        var metadataSource = new PacketObservationSource(origin + 100, 0, 0, 0, 100, default);
        sink.AppendNickname(in metadataSource, 100, "Player", characterClass: CharacterClass.Gladiator);
        sink.AppendNpcCode(in metadataSource, 300, 2_100_002);
        sink.AppendNpcKind(in metadataSource, 300, NpcKind.Boss);
        AppendDamage(sink, 100, 300, 11000010, 700, origin + 1_000, 1);
        sink.CompleteFlush(1);
        fixture.ViewModel.RefreshCombatStatsForTesting();

        var deathSource = new PacketObservationSource(origin + 2_000, 2, 0, 0, 2_000, default);
        sink.AppendNpcHp(in deathSource, 300, 0, 1_000);
        sink.CompleteFlush(2);
        fixture.ViewModel.RefreshCombatStatsForTesting();
        fixture.ExpireBossFocusData();
        fixture.ViewModel.RefreshCombatStatsForTesting();

        var expectedFocus = Assert.Single(fixture.ViewModel.BossFocuses);
        var expectedShare = Assert.Single(fixture.ViewModel.Combatants).BossShareRatio;

        fixture.ViewModel.SelectedEncounterHistory = history;
        fixture.ViewModel.ReturnToLiveCommand.Execute(null);

        var restoredFocus = Assert.Single(fixture.ViewModel.BossFocuses);
        Assert.Equal(expectedFocus.InstanceId, restoredFocus.InstanceId);
        Assert.True(fixture.ViewModel.CombatantColumns.ShowBossShareColumn);
        Assert.Equal(expectedShare, Assert.Single(fixture.ViewModel.Combatants).BossShareRatio);
    }

    [Fact]
    public void RefreshCombatStats_FocusStatusSetting_HidesOnlyFocusRows()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.AppendSceneEncounter(300, "Scene Player", 400, 3_000, 5_000);
        fixture.AppendSceneBossFocus(900_002, "Scene Boss", 25_000, 50_000, 5_500);
        fixture.ViewModel.RefreshCombatStatsForTesting();

        Assert.Single(fixture.ViewModel.BossFocuses);
        Assert.True(fixture.ViewModel.CombatantColumns.ShowBossShareColumn);

        fixture.Settings.ShowFocusStatusBar = false;
        fixture.ViewModel.RefreshCombatStatsForTesting();

        Assert.Empty(fixture.ViewModel.BossFocuses);
        Assert.True(fixture.ViewModel.CombatantColumns.ShowBossShareColumn);

        fixture.Settings.ShowFocusStatusBar = true;
        fixture.ViewModel.RefreshCombatStatsForTesting();

        Assert.Single(fixture.ViewModel.BossFocuses);
        Assert.True(fixture.ViewModel.CombatantColumns.ShowBossShareColumn);
    }

    [Fact]
    public void RefreshCombatStats_ScopeSelf_HidesTrainingDummyFocusActivatedOnlyByOutOfScopeCombatant()
    {
        const int dummyNpcCode = 2_400_032;
        var fixture = MainViewModelFixture.Create();
        fixture.Settings.CombatantStatisticsScope = CombatantStatisticsScope.Self;
        fixture.AppendSceneIdentity(100, "Self", isLocalPlayer: true);
        fixture.AppendSceneIdentity(400, "Other");
        fixture.AppendSceneDamage(400, 900_002, 11000010, 400, 3_000, 1);
        fixture.AppendSceneBossFocus(900_002, dummyNpcCode, NpcKind.TrainingDummy, 80_000, 100_000, 3_500);

        fixture.ViewModel.RefreshCombatStatsForTesting();

        Assert.Empty(fixture.ViewModel.Combatants);
        Assert.Empty(fixture.ViewModel.BossFocuses);
    }

    [Fact]
    public void RefreshCombatStats_ScopeSelf_HidesOutOfScopeBossFocusAndBossShare()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.Settings.CombatantStatisticsScope = CombatantStatisticsScope.Self;
        fixture.AppendSceneIdentity(100, "Self", isLocalPlayer: true);
        fixture.AppendSceneIdentity(400, "Other");
        fixture.AppendSceneDamage(100, 900_010, 11000010, 600, 2_500, 1);
        fixture.AppendSceneDamage(400, 900_002, 11000010, 400, 3_000, 2);
        fixture.AppendSceneBossFocus(900_002, "Scene Boss", 700, 1_000, 3_500);

        fixture.ViewModel.RefreshCombatStatsForTesting();

        var row = Assert.Single(fixture.ViewModel.Combatants);
        Assert.Equal(100, row.Id);
        Assert.Empty(fixture.ViewModel.BossFocuses);
        Assert.False(fixture.ViewModel.CombatantColumns.ShowBossShareColumn);
    }

    [Fact]
    public void RefreshCombatStats_ScopeSelf_ShowsBossFocusActivatedByLocalCombatant()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.Settings.CombatantStatisticsScope = CombatantStatisticsScope.Self;
        fixture.AppendSceneIdentity(100, "Self", isLocalPlayer: true);
        fixture.AppendSceneIdentity(400, "Other");
        fixture.AppendSceneDamage(100, 900_002, 11000010, 600, 2_500, 1);
        fixture.AppendSceneDamage(400, 900_003, 11000010, 400, 3_000, 2);
        fixture.AppendSceneBossFocus(900_002, "Scene Boss", 700, 1_000, 3_500);
        fixture.AppendSceneBossFocus(900_003, "Other Boss", 700, 1_000, 3_600);

        fixture.ViewModel.RefreshCombatStatsForTesting();

        var row = Assert.Single(fixture.ViewModel.Combatants);
        var focus = Assert.Single(fixture.ViewModel.BossFocuses);
        Assert.Equal(100, row.Id);
        Assert.Equal(900_002, focus.InstanceId);
        Assert.True(fixture.ViewModel.CombatantColumns.ShowBossShareColumn);
    }

    [Fact]
    public void RefreshCombatStats_ScopeSelf_ShowsBossFocusActivatedByClasslessLocalCombatant()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.Settings.CombatantStatisticsScope = CombatantStatisticsScope.Self;
        fixture.AppendSceneIdentity(100, "Self", isLocalPlayer: true);
        fixture.AppendSceneDamage(100, 900_002, 999_999, 300, 2_500, 1);
        fixture.AppendSceneDamage(100, 900_002, 999_999, 300, 2_600, 2);
        fixture.AppendSceneBossFocus(900_002, "Scene Boss", 700, 1_000, 3_500);

        fixture.ViewModel.RefreshCombatStatsForTesting();

        var row = Assert.Single(fixture.ViewModel.Combatants);
        var focus = Assert.Single(fixture.ViewModel.BossFocuses);
        Assert.Equal(100, row.Id);
        Assert.Null(row.CharacterClass);
        Assert.Equal(900_002, focus.InstanceId);
        Assert.True(fixture.ViewModel.CombatantColumns.ShowBossShareColumn);
    }

    [Fact]
    public void RefreshCombatStats_ScopeSelf_OutOfScopeDamageDoesNotRefreshBossFocusTimeout()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.Settings.CombatantStatisticsScope = CombatantStatisticsScope.Self;
        fixture.AppendSceneIdentity(100, "Self", isLocalPlayer: true);
        fixture.AppendSceneIdentity(400, "Other");
        fixture.AppendSceneDamage(100, 900_002, 11000010, 600, 1_000, 1);
        fixture.AppendSceneDamage(400, 900_002, 11000010, 400, 12_000, 2);
        fixture.AppendSceneBossFocus(900_002, "Scene Boss", 700, 1_000, 12_000);
        var beforeExpiry = fixture.CreateSceneSnapshot();
        Assert.Equal(1_000, Assert.Single(beforeExpiry.BossFocuses).LastObservedAtMilliseconds);
        fixture.ExpireBossFocusDataAt(12_001);

        fixture.ViewModel.RefreshCombatStatsForTesting();

        var row = Assert.Single(fixture.ViewModel.Combatants);
        Assert.Equal(100, row.Id);
        Assert.Empty(fixture.ViewModel.BossFocuses);
        Assert.False(fixture.ViewModel.CombatantColumns.ShowBossShareColumn);
    }

    [Fact]
    public void RefreshCombatStats_SceneMode_DoesNotDisplayTrainingDummyFocus()
    {
        const int dummyNpcCode = 2_400_032;
        var fixture = MainViewModelFixture.Create();
        fixture.AppendSceneEncounter(300, "Scene Player", 400, 3_000, 5_000);
        fixture.AppendSceneBossFocus(900_002, dummyNpcCode, NpcKind.TrainingDummy, 80_000, 100_000, 5_000);
        fixture.AppendSceneBossFocus(900_003, dummyNpcCode, NpcKind.TrainingDummy, 60_000, 100_000, 5_500);
        fixture.AppendSceneBossFocus(900_004, dummyNpcCode, NpcKind.TrainingDummy, 40_000, 100_000, 5_200);

        fixture.ViewModel.RefreshCombatStatsForTesting();

        Assert.Empty(fixture.ViewModel.BossFocuses);
        Assert.Equal(3, fixture.ViewModel.DisplayContext!.Snapshot.BossFocuses.Count);
    }

    [Fact]
    public void RefreshCombatStats_SceneMode_TrainingDummyFocusDoesNotShowBossShareColumn()
    {
        const int dummyNpcCode = 2_400_032;
        var fixture = MainViewModelFixture.Create();
        fixture.AppendSceneNickname(300, "First");
        fixture.AppendSceneDamage(300, 900_002, 11000010, 100, 3_000, 1);
        fixture.AppendSceneDamage(300, 900_003, 11000010, 200, 3_100, 2);
        fixture.AppendSceneDamage(300, 900_004, 11000010, 300, 3_200, 3);
        fixture.AppendSceneBossFocus(900_002, dummyNpcCode, NpcKind.TrainingDummy, 80_000, 100_000, 5_000);
        fixture.AppendSceneBossFocus(900_003, dummyNpcCode, NpcKind.TrainingDummy, 60_000, 100_000, 5_500);
        fixture.AppendSceneBossFocus(900_004, dummyNpcCode, NpcKind.TrainingDummy, 40_000, 100_000, 5_200);

        fixture.ViewModel.RefreshCombatStatsForTesting();

        var row = Assert.Single(fixture.ViewModel.Combatants);
        Assert.False(fixture.ViewModel.CombatantColumns.ShowBossShareColumn);
        Assert.Equal(0d, row.BossShareRatio);
    }

    [Fact]
    public void RefreshCombatStats_SceneMode_CalculatesRelativeDpsBars()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.AppendSceneNickname(300, "First");
        fixture.AppendSceneNickname(301, "Second");
        fixture.AppendSceneDamage(300, 900_002, 11000010, 500, 3_000, 1);
        fixture.AppendSceneDamage(300, 900_002, 11000010, 500, 5_000, 2);
        fixture.AppendSceneDamage(301, 900_002, 11000010, 250, 3_000, 3);
        fixture.AppendSceneDamage(301, 900_002, 11000010, 250, 5_000, 4);

        fixture.ViewModel.RefreshCombatStatsForTesting();

        Assert.Equal([300, 301], fixture.ViewModel.Combatants.Select(static row => row.Id));
        var firstBar = fixture.ViewModel.Combatants[0].BarSegment;
        var secondBar = fixture.ViewModel.Combatants[1].BarSegment;
        Assert.True(firstBar.HasValue);
        Assert.True(secondBar.HasValue);
        Assert.Equal(1d, firstBar.Value.Ratio, 6);
        Assert.Equal(0.5d, secondBar.Value.Ratio, 6);
        Assert.NotNull(firstBar.Value.Brush);
    }

    [Fact]
    public void RefreshCombatStats_SceneMode_TotalDamageBarMode_UsesStableColors()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.Settings.CombatantSortMetric = CombatantSortMetric.TotalDamage;
        fixture.AppendSceneNickname(300, "First");
        fixture.AppendSceneNickname(301, "Second");
        fixture.AppendSceneDamage(300, 900_002, 11000010, 500, 3_000, 1);
        fixture.AppendSceneDamage(300, 900_002, 11000010, 500, 5_000, 2);
        fixture.AppendSceneDamage(301, 900_002, 11000010, 250, 3_000, 3);
        fixture.AppendSceneDamage(301, 900_002, 11000010, 250, 5_000, 4);

        fixture.ViewModel.RefreshCombatStatsForTesting();
        var firstColor = fixture.ViewModel.Combatants[0].BarSegment!.Value.Brush;
        var secondColor = fixture.ViewModel.Combatants[1].BarSegment!.Value.Brush;

        fixture.ViewModel.RefreshCombatStatsForTesting();

        Assert.Equal([300, 301], fixture.ViewModel.Combatants.Select(static row => row.Id));
        Assert.Equal(1d, fixture.ViewModel.Combatants[0].BarSegment!.Value.Ratio, 6);
        Assert.Equal(0.5d, fixture.ViewModel.Combatants[1].BarSegment!.Value.Ratio, 6);
        Assert.Same(firstColor, fixture.ViewModel.Combatants[0].BarSegment!.Value.Brush);
        Assert.Same(secondColor, fixture.ViewModel.Combatants[1].BarSegment!.Value.Brush);
    }

    [Theory]
    [InlineData(CombatantSortMetric.DamagePerSecond, new[] { 300, 301, 302, 303 })]
    [InlineData(CombatantSortMetric.TotalDamage, new[] { 300, 301, 302, 303 })]
    [InlineData(CombatantSortMetric.HealingPerSecond, new[] { 302, 303, 300, 301 })]
    [InlineData(CombatantSortMetric.TotalHealing, new[] { 302, 303, 300, 301 })]
    public void RefreshCombatStats_SceneMode_SortMetric_OrdersRowsAndScalesBars(CombatantSortMetric sortMetric, int[] expectedOrder)
    {
        var fixture = MainViewModelFixture.Create();
        fixture.Settings.CombatantSortMetric = sortMetric;
        // The heals here have no HP updates after them: they count with overhealing (off at first).
        fixture.Settings.IncludeOverhealing = true;
        fixture.AppendSceneNickname(300, "Gladiator");
        fixture.AppendSceneNickname(301, "Second Gladiator");
        fixture.AppendSceneNickname(302, "Cleric");
        fixture.AppendSceneNickname(303, "Second Cleric");
        fixture.AppendSceneDamage(300, 900_002, 11000010, 500, 3_000, 1);
        fixture.AppendSceneDamage(300, 900_002, 11000010, 500, 5_000, 2);
        fixture.AppendSceneDamage(301, 900_002, 11000010, 250, 3_000, 3);
        fixture.AppendSceneDamage(301, 900_002, 11000010, 250, 5_000, 4);
        fixture.AppendSceneHealing(302, 300, 17000010, 400, 3_000, 5);
        fixture.AppendSceneHealing(302, 300, 17000010, 400, 5_000, 6);
        fixture.AppendSceneHealing(303, 301, 17000010, 200, 3_000, 7);
        fixture.AppendSceneHealing(303, 301, 17000010, 200, 5_000, 8);

        fixture.ViewModel.RefreshCombatStatsForTesting();

        var rows = fixture.ViewModel.Combatants;
        Assert.Equal(expectedOrder, rows.Select(static row => row.Id));
        Assert.Equal(1d, rows[0].BarSegment!.Value.Ratio, 6);
        Assert.Equal(0.5d, rows[1].BarSegment!.Value.Ratio, 6);
        Assert.Null(rows[2].BarSegment);
        Assert.Null(rows[3].BarSegment);
    }

    // A click on a column's head sorts the meter by it, the highest first; a second click the other way round; another
    // column the highest first again.
    [Fact]
    public void SortBy_A_Column_Twice_Turns_The_Order_Round()
    {
        var fixture = MainViewModelFixture.Create();
        // The heals here have no HP updates after them: they count with overhealing (off at first).
        fixture.Settings.IncludeOverhealing = true;
        fixture.AppendSceneNickname(300, "Gladiator");
        fixture.AppendSceneNickname(301, "Second Gladiator");
        fixture.AppendSceneNickname(302, "Cleric");
        fixture.AppendSceneNickname(303, "Second Cleric");
        fixture.AppendSceneDamage(300, 900_002, 11000010, 500, 3_000, 1);
        fixture.AppendSceneDamage(300, 900_002, 11000010, 500, 5_000, 2);
        fixture.AppendSceneDamage(301, 900_002, 11000010, 250, 3_000, 3);
        fixture.AppendSceneDamage(301, 900_002, 11000010, 250, 5_000, 4);
        fixture.AppendSceneHealing(302, 300, 17000010, 400, 3_000, 5);
        fixture.AppendSceneHealing(302, 300, 17000010, 400, 5_000, 6);
        fixture.AppendSceneHealing(303, 301, 17000010, 200, 3_000, 7);
        fixture.AppendSceneHealing(303, 301, 17000010, 200, 5_000, 8);

        fixture.Settings.SortByCommand.Execute(CombatantSortMetric.TotalHealing);
        fixture.ViewModel.RefreshCombatStatsForTesting();
        Assert.Equal((CombatantSortMetric.TotalHealing, false), (fixture.Settings.CombatantSortMetric, fixture.Settings.CombatantSortAscending));
        Assert.Equal(new[] { 302, 303, 300, 301 }, fixture.ViewModel.Combatants.Select(static row => row.Id));

        // Ties (no healing) stay the most damage first.
        fixture.Settings.SortByCommand.Execute(CombatantSortMetric.TotalHealing);
        fixture.ViewModel.RefreshCombatStatsForTesting();
        Assert.True(fixture.Settings.CombatantSortAscending);
        Assert.Equal(new[] { 300, 301, 303, 302 }, fixture.ViewModel.Combatants.Select(static row => row.Id));

        fixture.Settings.SortByCommand.Execute(CombatantSortMetric.TotalDamage);
        Assert.Equal((CombatantSortMetric.TotalDamage, false), (fixture.Settings.CombatantSortMetric, fixture.Settings.CombatantSortAscending));
    }

    // Deaths (build 119), in the main table's rows and the boss fight's: both templates show a grave cross and the count
    // beside the name while Columns.ShowDeathsBesideName (on at first) and HasDeaths are, the count Deaths; the column, off
    // at first, shows with its setting, widens the meter like the others and sorts the most deaths first. Efgh (301) died
    // before the pull and in it, Abcd (300) not at all.
    [Fact]
    public void Deaths_Show_Beside_The_Name_And_In_Their_Column()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.AppendSceneNickname(300, "Abcd");
        fixture.AppendSceneNickname(301, "Efgh");
        fixture.AppendSceneHp(301, 9_000, 1_000, 1);
        fixture.AppendSceneHp(301, 0, 2_000, 2);
        fixture.AppendSceneHp(301, 9_000, 4_000, 3);
        fixture.AppendSceneBossFocus(900_002, "Scene Boss", 50_000, 50_000, 5_500);
        fixture.AppendSceneDamage(300, 900_002, 11000010, 1_000, 6_000, 4);
        fixture.AppendSceneDamage(301, 900_002, 11000010, 500, 6_100, 5);
        fixture.AppendSceneHp(900_002, 48_500, 6_200, 6);
        fixture.AppendSceneHp(301, 0, 6_500, 7);

        fixture.ViewModel.RefreshCombatStatsForTesting();

        var columns = fixture.ViewModel.CombatantColumns;
        var fight = fixture.ViewModel.CurrentBossFight;
        Assert.True(fight.IsVisible);
        Assert.Equal((true, false), (columns.ShowDeathsBesideName, columns.ShowDeathsColumn));
        Assert.Equal([(300, 0d, false), (301, 2d, true)], fixture.ViewModel.Combatants.OrderBy(static row => row.Id).Select(static row => (row.Id, row.Deaths, row.HasDeaths)));
        Assert.Equal([(300, 0d, false), (301, 1d, true)], fight.Rows.OrderBy(static row => row.Id).Select(static row => (row.Id, row.Deaths, row.HasDeaths)));
        Assert.All(fight.Rows, row => Assert.Same(columns, row.Columns));

        fixture.Settings.MeterShowDeaths = false;
        Assert.False(columns.ShowDeathsBesideName);
        fixture.Settings.MeterShowDeaths = true;
        Assert.True(columns.ShowDeathsBesideName);

        fixture.Settings.ShowDeathsColumn = true;
        Assert.True(columns.ShowDeathsColumn);
        Assert.Equal(374d, columns.OverlayWidth);
        fixture.Settings.SortByCommand.Execute(CombatantSortMetric.Deaths);
        fixture.ViewModel.RefreshCombatStatsForTesting();
        Assert.Equal((CombatantSortMetric.Deaths, false), (fixture.Settings.CombatantSortMetric, fixture.Settings.CombatantSortAscending));
        Assert.Equal([301, 300], fixture.ViewModel.Combatants.Select(static row => row.Id));
        Assert.Equal([301, 300], fight.Rows.Select(static row => row.Id));
        Assert.Equal(1d, fixture.ViewModel.Combatants[0].BarSegment!.Value.Ratio, 6);
        Assert.Null(fixture.ViewModel.Combatants[1].BarSegment);
    }

    // One player on more than one id (build 121): the game gives one who comes back a new id, and the meter counts all of a
    // character's as one row under the one that came last: Abcd's (305 first, 300 at 9 s) is one row of both hits without a
    // number, in the table and the boss fight; Efgh and the Abcd of another server are rows of their own. A history entry
    // saved before, with a row per id (here Abcd's server came only after the save), numbers such rows beside the name, by
    // id, and the live meter never does.
    [Fact]
    public async Task One_Players_Ids_Are_One_Row_And_Older_Entries_Number_Theirs()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.AppendSceneIdentity(305, "Abcd", originServerId: 2304);
        fixture.AppendSceneIdentity(300, "Abcd", originServerId: 2304);
        fixture.AppendSceneIdentity(301, "Efgh", originServerId: 2304);
        fixture.AppendSceneIdentity(302, "Abcd", originServerId: 2303);
        fixture.AppendSceneIdentity(306, "Qrst", originServerId: 2304);
        fixture.AppendSceneIdentity(307, "Qrst", originServerId: 2304);
        fixture.AppendSceneBossFocus(900_002, "Scene Boss", 50_000, 50_000, 500);
        fixture.AppendSceneDamage(305, 900_002, 11000010, 1_000, 1_000, 1);
        fixture.AppendSceneDamage(301, 900_002, 11000010, 1_000, 1_500, 2);
        fixture.AppendSceneDamage(302, 900_002, 11000010, 1_000, 1_800, 3);
        fixture.AppendSceneDamage(306, 900_002, 11000010, 1_000, 2_000, 4);
        fixture.AppendSceneDamage(307, 900_002, 11000010, 1_000, 3_000, 5);
        fixture.AppendSceneDamage(306, 900_002, 11000010, 1_000, 8_000, 6);
        fixture.AppendSceneDamage(300, 900_002, 11000010, 1_000, 9_000, 7);

        fixture.ViewModel.RefreshCombatStatsForTesting();

        // Qrst's two ids hit at the same time: two players of one name, two rows, and no number live.
        (int, double, int)[] merged = [(300, 2_000d, 0), (301, 1_000d, 0), (302, 1_000d, 0), (306, 2_000d, 0), (307, 1_000d, 0)];
        Assert.Equal(merged, fixture.ViewModel.Combatants.OrderBy(static row => row.Id).Select(static row => (row.Id, row.Damage, row.Repeat)));
        Assert.Equal(merged, fixture.ViewModel.CurrentBossFight.Rows.OrderBy(static row => row.Id).Select(static row => (row.Id, row.Damage, row.Repeat)));

        var older = MainViewModelFixture.Create();
        older.AppendSceneIdentity(305, "Abcd");
        older.AppendSceneIdentity(300, "Abcd");
        older.AppendSceneIdentity(301, "Efgh", originServerId: 2304);
        older.AppendSceneDamage(305, 900_002, 11000010, 1_000, 1_000, 1);
        older.AppendSceneDamage(301, 900_002, 11000010, 1_000, 1_500, 2);
        older.AppendSceneDamage(300, 900_002, 11000010, 1_000, 9_000, 3);
        older.ViewModel.RefreshCombatStatsForTesting();
        older.ViewModel.ArchiveCurrentEncounterCommand.Execute(null);
        var token = TestContext.Current.CancellationToken;
        using var file = new MemoryStream();
        await SceneArchiveFile.WriteAsync(file, [Assert.Single(older.ViewModel.EncounterHistory).Record], token);
        // As saved before build 121: no SamePlayers, and the server of both of Abcd's ids, each a row.
        var json = Gunzip(file.ToArray()).Replace("\"Nickname\":\"Abcd\"", "\"Nickname\":\"Abcd\",\"OriginServerId\":2304", StringComparison.Ordinal)
            .Replace(",\"SamePlayers\":{}", string.Empty, StringComparison.Ordinal);
        Assert.DoesNotContain("\"SamePlayers\"", json, StringComparison.Ordinal);
        var entry = Assert.Single(await SceneArchiveFile.ReadAsync(new MemoryStream(Gzip(json)), token));
        fixture.ViewModel.ImportEncounterHistory([entry]);
        fixture.ViewModel.SelectedEncounterHistory = fixture.ViewModel.EncounterHistory.Single(history => history.Record.Id == entry.Id);
        fixture.ViewModel.RefreshCombatStatsForTesting();

        Assert.Equal([(300, 1), (301, 0), (305, 2)], fixture.ViewModel.Combatants.OrderBy(static row => row.Id).Select(static row => (row.Id, row.Repeat)));
    }

    // A history entry as an older build saved it: its file's JSON with edit's changes, read back.
    internal static async Task<ArchivedEncounterRecord> Resaved(ArchivedEncounterRecord record, Action<JsonObject> edit)
    {
        var token = TestContext.Current.CancellationToken;
        using var file = new MemoryStream();
        await SceneArchiveFile.WriteAsync(file, [record], token);
        var json = JsonNode.Parse(Gunzip(file.ToArray()))!;
        edit(json[0]!.AsObject());
        return Assert.Single(await SceneArchiveFile.ReadAsync(new MemoryStream(Gzip(json.ToJsonString())), token));
    }

    private static string Gunzip(byte[] bytes)
    {
        using var gzip = new System.IO.Compression.GZipStream(new MemoryStream(bytes), System.IO.Compression.CompressionMode.Decompress);
        using var reader = new StreamReader(gzip, System.Text.Encoding.UTF8);
        return reader.ReadToEnd();
    }

    private static byte[] Gzip(string text)
    {
        using var file = new MemoryStream();
        using (var gzip = new System.IO.Compression.GZipStream(file, System.IO.Compression.CompressionLevel.Fastest, leaveOpen: true))
            gzip.Write(System.Text.Encoding.UTF8.GetBytes(text));
        return file.ToArray();
    }

    // Time alive (build 120) and DPS alive (build 130), in the main table's rows and the boss fight's: hidden at first and not
    // worked out ("–"). DPS alive shown alone has the dead stretches read too: each player's damage over their time alive,
    // Abcd (300) dead from 8 s to 10 s, so the fight's 2,000 over 8 s alive (250/s) and the table's over 2 s less than its
    // time; Efgh (301) alive throughout, as the DPS column (200/s); Ijkl (302) with no HP "–", without "/s"; the fight's Sum
    // row adds them up. Time alive shown, each player's seconds alive over what the row counts, as their details show it,
    // with its share after them: 8 of the fight's 10 s (80%). Time alive takes two columns' room, DPS alive one. The heads
    // sort the meter and the fight, the most first and "–" last, and the fight's Sum row has no Time alive. A history
    // entry's rows read the entry's own journal.
    [Fact]
    public void Time_Alive_Shows_In_Its_Column_And_Sorts_The_Meter()
    {
        AvaloniaTestHost.Run(() =>
        {
            var fixture = MainViewModelFixture.Create();
            fixture.AppendSceneIdentity(300, "Abcd");
            fixture.AppendSceneIdentity(301, "Efgh");
            fixture.AppendSceneIdentity(302, "Ijkl");
            fixture.AppendSceneHp(301, 9_000, 1_000, 1);
            fixture.AppendSceneDamage(300, 900_003, 11000010, 100, 2_000, 2);
            fixture.AppendSceneBossFocus(900_002, "Scene Boss", 50_000, 50_000, 5_500);
            fixture.AppendSceneDamage(300, 900_002, 11000010, 1_000, 6_000, 3);
            fixture.AppendSceneDamage(301, 900_002, 11000010, 2_000, 6_100, 4);
            fixture.AppendSceneDamage(302, 900_002, 11000010, 3_000, 6_200, 5);
            fixture.AppendSceneHp(300, 0, 8_000, 6);
            fixture.AppendSceneHp(300, 900, 10_000, 7);
            fixture.AppendSceneDamage(300, 900_002, 11000010, 1_000, 16_000, 8);
            fixture.AppendSceneHp(900_002, 0, 16_500, 9);
            fixture.ViewModel.RefreshCombatStatsForTesting();
            var columns = fixture.ViewModel.CombatantColumns;
            var fight = fixture.ViewModel.CurrentBossFight;
            var table = fixture.ViewModel.Combatants;
            Assert.True(fight.IsVisible);
            Assert.False(columns.ShowTimeAliveColumn || columns.ShowDamagePerSecondAliveColumn);
            Assert.All(table, static row => Assert.True(double.IsNaN(row.TimeAlive) && double.IsNaN(row.DamagePerSecondAlive)));
            CombatantRowViewModel FightRow(int id) => fight.Rows.TryGetValue(id, out var row) ? row : throw new InvalidOperationException($"no row {id}");

            fixture.Settings.ShowDamagePerSecondAliveColumn = true;
            Assert.True(columns.ShowDamagePerSecondAliveColumn);
            Assert.Equal(374d, columns.OverlayWidth);
            RunUntil(() => fight.Rows.TryGetValue(300, out var row) && !double.IsNaN(row.DamagePerSecondAlive));
            var fightTime = fight.Duration.TotalMilliseconds;
            Assert.Equal(2_000_000 / (fightTime - 2_000), FightRow(300).DamagePerSecondAlive, 6);
            Assert.Equal(FightRow(301).DamagePerSecond, FightRow(301).DamagePerSecondAlive, 6);
            Assert.Equal(("/s", "/s"), (FightRow(300).DamagePerSecondAliveSuffix, FightRow(301).DamagePerSecondAliveSuffix));
            Assert.True(double.IsNaN(FightRow(302).DamagePerSecondAlive));
            Assert.Null(FightRow(302).DamagePerSecondAliveSuffix);
            Assert.Equal(FightRow(300).DamagePerSecondAlive + FightRow(301).DamagePerSecondAlive, fight.Sum.DamagePerSecondAlive, 6);
            var scene = (long)fixture.ViewModel.EncounterDuration.TotalMilliseconds;
            var abcd = table.Single(static row => row.Id == 300);
            Assert.Equal(abcd.Damage * 1000 / (scene - 2_000), abcd.DamagePerSecondAlive, 6);

            fixture.Settings.SortByCommand.Execute(CombatantSortMetric.DamagePerSecondAlive);
            fixture.ViewModel.RefreshCombatStatsForTesting();
            Assert.Equal([300, 301, 302], table.Select(static row => row.Id));
            Assert.Equal([300, 301, 302], fight.Rows.Select(static row => row.Id));

            fixture.Settings.ShowTimeAliveColumn = true;
            Assert.True(columns.ShowTimeAliveColumn);
            Assert.Equal(454d, columns.OverlayWidth);
            (double, double, double)[] expected = [(300, CombatantDetailsFlyoutViewModel.AliveSeconds(2_000, scene), 8), (301, CombatantDetailsFlyoutViewModel.AliveSeconds(0, scene), 10),
                (302, double.NaN, double.NaN)];
            RunUntil(() => expected.SequenceEqual(table.OrderBy(static row => row.Id)
                .Select(row => ((double)row.Id, row.TimeAlive, fight.Rows.TryGetValue(row.Id, out var fightRow) ? fightRow.TimeAlive : -1))));
            Assert.Equal((" (80%)", " (100%)", (string?)null), (FightRow(300).TimeAliveShare, FightRow(301).TimeAliveShare, FightRow(302).TimeAliveShare));
            Assert.True(double.IsNaN(fight.Sum.TimeAlive));

            fixture.Settings.SortByCommand.Execute(CombatantSortMetric.TimeAlive);
            fixture.ViewModel.RefreshCombatStatsForTesting();
            Assert.Equal((CombatantSortMetric.TimeAlive, false), (fixture.Settings.CombatantSortMetric, fixture.Settings.CombatantSortAscending));
            Assert.Equal([301, 300, 302], table.Select(static row => row.Id));
            Assert.Equal([301, 300, 302], fight.Rows.Select(static row => row.Id));
            Assert.Equal(1d, table[0].BarSegment!.Value.Ratio, 6);
            Assert.Null(table[2].BarSegment);

            fixture.ViewModel.ArchiveCurrentEncounterCommand.Execute(null);
            var entry = fixture.ViewModel.SelectedEncounterHistory!.Record.ScenePayload.Snapshot;
            RunUntil(() => table.FirstOrDefault(static row => row.Id == 300)?.TimeAlive == CombatantDetailsFlyoutViewModel.AliveSeconds(2_000, entry.EncounterTime));
        });
    }

    [Fact]
    public void RefreshCombatStats_SceneMode_RowShowsDamageTaken()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.AppendSceneNickname(300, "Gladiator");
        fixture.AppendSceneNickname(302, "Cleric");
        fixture.AppendSceneDamage(300, 900_002, 11000010, 500, 3_000, 1);
        fixture.AppendSceneDamage(300, 900_002, 11000010, 500, 5_000, 2);
        fixture.AppendSceneDamage(900_002, 300, 1802520, 250, 3_500, 3);
        fixture.AppendSceneDamage(900_002, 300, 1802520, 150, 4_500, 4);
        fixture.AppendSceneHealing(302, 300, 17000010, 200, 3_600, 5);
        fixture.AppendSceneHealing(302, 300, 17000010, 200, 4_600, 6);

        fixture.ViewModel.RefreshCombatStatsForTesting();

        Assert.Equal(400, Assert.Single(fixture.ViewModel.Combatants, static row => row.Id == 300).DamageTaken);
        Assert.Equal(0, Assert.Single(fixture.ViewModel.Combatants, static row => row.Id == 302).DamageTaken);
    }

    // 300 is of your party (only you and your group's members have UHS).
    [Fact]
    public void RefreshCombatStats_SceneMode_RowShowsUnhealedHealthSeconds()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.AppendSceneNickname(300, "Gladiator");
        fixture.AppendSceneNickname(302, "Cleric");
        fixture.AppendScenePlayerGroupMember(300, PlayerGroupMembership.Party(1));
        fixture.AppendSceneGroupStatus(300, 1_000, 1_000, 1_000, 1);
        fixture.AppendSceneDamage(300, 900_002, 11000010, 500, 3_000, 2);
        fixture.AppendSceneGroupStatus(300, 600, 1_000, 3_500, 3);
        fixture.AppendSceneHealing(302, 300, 17000010, 200, 3_600, 4);
        fixture.AppendSceneHp(300, 800, 4_000, 5);
        fixture.AppendSceneGroupStatus(300, 1_000, 1_000, 4_500, 6);
        fixture.AppendSceneHealing(302, 300, 17000010, 200, 4_500, 7);
        fixture.AppendSceneGroupStatus(300, 0, 1_000, 4_800, 8);
        fixture.AppendSceneDamage(300, 900_002, 11000010, 500, 5_000, 9);
        fixture.AppendSceneGroupStatus(300, 500, 1_000, 5_500, 10);

        fixture.ViewModel.RefreshCombatStatsForTesting();

        // 400 missing for 0.5 s, then 200 for 0.5 s; dead from 4.8 s counts nothing, and the drop after
        // the last hit at 5 s is outside the fight.
        Assert.Equal(300, Assert.Single(fixture.ViewModel.Combatants, static row => row.Id == 300).UnhealedHealthSeconds);
        Assert.Equal(0, Assert.Single(fixture.ViewModel.Combatants, static row => row.Id == 302).UnhealedHealthSeconds);
        Assert.Equal(300, fixture.ViewModel.TotalUnhealedHealthSeconds);
    }

    // UHS ÷ counted damage taken: 300, of your party, is 400 HP short for a second after the boss's 400. 301 took 700 but
    // isn't of your group (no UHS, no counted damage taken), 302 took nothing: none for both ("–"), left out of the bottom
    // bar's and last however the column sorts, without a bar.
    [Fact]
    public void RefreshCombatStats_SceneMode_RowShowsRecoveryTime()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.AppendSceneNickname(300, "Gladiator");
        fixture.AppendSceneNickname(301, "Stranger");
        fixture.AppendSceneNickname(302, "Cleric");
        fixture.AppendScenePlayerGroupMember(300, PlayerGroupMembership.Party(1));
        fixture.AppendSceneGroupStatus(300, 1_000, 1_000, 1_000, 1);
        fixture.AppendSceneDamage(300, 900_002, 11000010, 500, 3_000, 2);
        fixture.AppendSceneDamage(900_002, 300, 1802520, 400, 3_500, 3);
        fixture.AppendSceneGroupStatus(300, 600, 1_000, 3_500, 4);
        fixture.AppendSceneDamage(900_002, 301, 1802520, 700, 3_600, 5);
        fixture.AppendSceneHealing(302, 300, 17000010, 200, 3_600, 6);
        fixture.AppendSceneDamage(301, 900_002, 11000010, 100, 4_000, 7);
        fixture.AppendSceneHealing(302, 300, 17000010, 200, 4_500, 8);
        fixture.AppendSceneGroupStatus(300, 1_000, 1_000, 4_500, 9);
        fixture.AppendSceneDamage(300, 900_002, 11000010, 500, 5_000, 10);

        fixture.ViewModel.RefreshCombatStatsForTesting();

        var rows = fixture.ViewModel.Combatants;
        Assert.Equal(1, Assert.Single(rows, static row => row.Id == 300).RecoveryTime);
        Assert.True(double.IsNaN(Assert.Single(rows, static row => row.Id == 301).RecoveryTime));
        Assert.True(double.IsNaN(Assert.Single(rows, static row => row.Id == 302).RecoveryTime));
        Assert.Equal(1, fixture.ViewModel.TotalRecoveryTime);

        fixture.Settings.SortByCommand.Execute(CombatantSortMetric.RecoveryTime);
        fixture.ViewModel.RefreshCombatStatsForTesting();
        Assert.Equal(new[] { 300, 301, 302 }, rows.Select(static row => row.Id));
        Assert.Equal(1d, rows[0].BarSegment!.Value.Ratio, 6);
        Assert.Null(rows[1].BarSegment);
        fixture.Settings.SortByCommand.Execute(CombatantSortMetric.RecoveryTime);
        fixture.ViewModel.RefreshCombatStatsForTesting();
        Assert.True(fixture.Settings.CombatantSortAscending);
        Assert.Equal(new[] { 300, 301, 302 }, rows.Select(static row => row.Id));
    }

    // The row's recovery time and the bottom bar's Rec.* go by the damage taken while one counted: Abcd (300) takes 600 at
    // 3.2 s, healed by 3.25 s, before a membership row names them of your party at 3.3 s, then the boss's 400 at 3.5 s, 400
    // HP short for a second: 400 ÷ 400, not ÷ all 1,000. Efgh (301), of no group, takes 700 at 3.6 s and misses it to the
    // end with their max HP known (0x008D, as in PvP areas): no UHS, no recovery time, nothing in the bottom bar's.
    [Fact]
    public void A_Members_Recovery_Time_Leaves_Out_What_They_Took_Before_They_Counted()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.AppendSceneNickname(300, "Abcd");
        fixture.AppendSceneNickname(301, "Efgh");
        fixture.AppendSceneGroupStatus(300, 1_000, 1_000, 1_000, 1);
        fixture.AppendSceneDamage(300, 900_002, 11000010, 500, 3_000, 2);
        fixture.AppendSceneDamage(900_002, 300, 1802520, 600, 3_200, 3);
        fixture.AppendSceneGroupStatus(300, 400, 1_000, 3_200, 4);
        fixture.AppendSceneGroupStatus(300, 1_000, 1_000, 3_250, 5);
        fixture.CreateLiveSink().AppendPlayerGroupMember(SyntheticObservationExtensions.Source(fixture.SceneStartedMilliseconds + 3_300), 300, PlayerGroupMembership.Party(1));
        fixture.AppendSceneDamage(900_002, 300, 1802520, 400, 3_500, 6);
        fixture.AppendSceneGroupStatus(300, 600, 1_000, 3_500, 7);
        fixture.AppendSceneDamage(900_002, 301, 1802520, 700, 3_600, 8);
        fixture.CreateLiveSink().AppendNpcHp(SyntheticObservationExtensions.Source(fixture.SceneStartedMilliseconds + 3_600, 0x008D), 301, 300, 1_000);
        fixture.AppendSceneDamage(301, 900_002, 11000010, 100, 4_000, 9);
        fixture.AppendSceneGroupStatus(300, 1_000, 1_000, 4_500, 10);
        fixture.AppendSceneDamage(300, 900_002, 11000010, 500, 5_000, 11);

        fixture.ViewModel.RefreshCombatStatsForTesting();

        var rows = fixture.ViewModel.Combatants;
        var member = Assert.Single(rows, static row => row.Id == 300);
        Assert.Equal((400d, 1_000d, 400d, 1d), (member.UnhealedHealthSeconds, member.DamageTaken, member.CountedDamageTaken, member.RecoveryTime));
        var stranger = Assert.Single(rows, static row => row.Id == 301);
        Assert.Equal(0, stranger.UnhealedHealthSeconds);
        Assert.True(double.IsNaN(stranger.RecoveryTime));
        Assert.Equal(1, fixture.ViewModel.TotalRecoveryTime);
    }

    // A history entry saved before build 122 kept no damage taken while UHS counted (nor who counted when): its recovery time
    // goes by all of the damage taken, as then. Abcd (300), of your party, is 400 HP short for a second after the boss's
    // 400: 1 s, in the row, the bottom bar's Rec.* and the boss fight.
    [Fact]
    public async Task A_History_Entry_Saved_Before_Build_122_Keeps_Its_Recovery_Time()
    {
        var older = MainViewModelFixture.Create();
        older.AppendSceneNickname(300, "Abcd");
        older.AppendScenePlayerGroupMember(300, PlayerGroupMembership.Party(1));
        older.AppendSceneBossFocus(900_002, "Scene Boss", 50_000, 50_000, 2_500);
        older.AppendSceneGroupStatus(300, 1_000, 1_000, 1_000, 1);
        older.AppendSceneDamage(300, 900_002, 11000010, 500, 3_000, 2);
        older.AppendSceneDamage(900_002, 300, 1802520, 400, 3_500, 3);
        older.AppendSceneGroupStatus(300, 600, 1_000, 3_500, 4);
        older.AppendSceneGroupStatus(300, 1_000, 1_000, 4_500, 5);
        older.AppendSceneDamage(300, 900_002, 11000010, 500, 5_000, 6);
        older.ViewModel.RefreshCombatStatsForTesting();
        older.ViewModel.ArchiveCurrentEncounterCommand.Execute(null);
        var token = TestContext.Current.CancellationToken;
        using var file = new MemoryStream();
        await SceneArchiveFile.WriteAsync(file, [Assert.Single(older.ViewModel.EncounterHistory).Record], token);
        var saved = Gunzip(file.ToArray());
        Assert.Contains("\"CountedDamageTakenAmount\":400", saved, StringComparison.Ordinal);
        var json = System.Text.RegularExpressions.Regex.Replace(saved, ",\"(UhsCounted\":\\{(?:[^{}]|\\{[^{}]*\\})*\\}|CountedDamageTakenAmount\":\\d+)", string.Empty);
        Assert.DoesNotContain("UhsCounted", json, StringComparison.Ordinal);
        Assert.DoesNotContain("CountedDamageTakenAmount", json, StringComparison.Ordinal);
        var entry = Assert.Single(await SceneArchiveFile.ReadAsync(new MemoryStream(Gzip(json)), token));
        Assert.True(entry.ScenePayload.SavedBeforeUhsRule);

        var fixture = MainViewModelFixture.Create();
        fixture.ViewModel.ImportEncounterHistory([entry]);
        fixture.ViewModel.SelectedEncounterHistory = fixture.ViewModel.EncounterHistory.Single(history => history.Record.Id == entry.Id);
        fixture.ViewModel.RefreshCombatStatsForTesting();

        Assert.Equal(1, Assert.Single(fixture.ViewModel.Combatants, static row => row.Id == 300).RecoveryTime);
        Assert.Equal(1, fixture.ViewModel.TotalRecoveryTime);
        Assert.Equal(1, fixture.ViewModel.CurrentBossFight.Rows.Single(static row => row.Id == 300).RecoveryTime);
    }

    [Theory]
    [InlineData(true, 800, 600)]
    [InlineData(false, 300, 0)]
    public void IncludeOverhealing_SwitchesHealingBetweenRawAndRestoredHp(bool includeOverhealing, double expectedHealing, double expectedFullHpSelfHealing)
    {
        var fixture = MainViewModelFixture.Create();
        fixture.Settings.IncludeOverhealing = includeOverhealing;
        fixture.AppendSceneNickname(300, "Gladiator");
        fixture.AppendSceneNickname(302, "Cleric");
        fixture.AppendSceneNickname(303, "Full HP Cleric");
        fixture.AppendSceneDamage(300, 900_002, 11000010, 500, 3_000, 1);
        fixture.AppendSceneDamage(300, 900_002, 11000010, 500, 5_000, 2);
        fixture.AppendSceneHp(300, 1_000, 3_100, 3);
        fixture.AppendSceneHealing(302, 300, 17000010, 400, 3_200, 4);
        fixture.AppendSceneHp(300, 1_300, 3_250, 5); // only 300 of the 400 restored missing HP
        fixture.AppendSceneHealing(302, 300, 17000010, 400, 4_000, 6); // target full: no HP update follows
        // 303 never loses HP, so the server never sends its HP at all: its self-heals restore nothing.
        fixture.AppendSceneHealing(303, 303, 17000010, 300, 3_300, 7);
        fixture.AppendSceneHealing(303, 303, 17000010, 300, 3_400, 8);

        fixture.ViewModel.RefreshCombatStatsForTesting();

        Assert.Equal(expectedHealing, Assert.Single(fixture.ViewModel.Combatants, static row => row.Id == 302).Healing);
        Assert.Equal(expectedFullHpSelfHealing, Assert.Single(fixture.ViewModel.Combatants, static row => row.Id == 303).Healing);
    }

    [Fact]
    public void RefreshCombatStats_SceneMode_GeneratesBarHuesFromEncounterBase()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.Settings.BarColorsByClass = false;
        for (var i = 0; i < 10; i++)
        {
            var playerId = 300 + i;
            fixture.AppendSceneNickname(playerId, $"Player {i}");
            fixture.AppendSceneDamage(playerId, 900_002, 11000010, 1_000 - i * 50, 3_000 + i, i + 1);
        }

        fixture.ViewModel.RefreshCombatStatsForTesting();

        // Each player's hue 40° on from the last (20° between the rings), all at the luminance the row's text reads on (the
        // darkening moves a hue by 1.4° at most).
        var colors = fixture.ViewModel.Combatants.Select(static row => Assert.IsType<SolidColorBrush>(row.BarSegment!.Value.Brush).Color).ToArray();
        Assert.All(colors, static color => Assert.Equal(byte.MaxValue, color.A));
        Assert.All(colors, static color => Assert.InRange(Luminance(color), 0.063d, 0.067d));
        for (var i = 1; i < 9; i++)
            Assert.InRange(GetHueDistance(colors[i - 1], colors[i]), 37d, 43d);
        Assert.InRange(GetHueDistance(colors[0], colors[9]), 17d, 23d);
    }

    // By class (at first): every player of a class has the class's colour (two gladiators alike, a cleric another), at the
    // luminance the text reads on; by player again, each their own.
    [Fact]
    public void RefreshCombatStats_Colours_The_Bars_By_Class()
    {
        var fixture = MainViewModelFixture.Create();
        Assert.True(fixture.Settings.BarColorsByClass);
        fixture.AppendSceneNickname(300, "Abcd");
        fixture.AppendSceneNickname(301, "Efgh");
        fixture.AppendSceneIdentity(302, "Ijkl", characterClass: CharacterClass.Cleric);
        fixture.AppendSceneDamage(300, 900_002, 11000010, 500, 3_000, 1);
        fixture.AppendSceneDamage(301, 900_002, 11000010, 400, 3_100, 2);
        fixture.AppendSceneDamage(302, 900_002, 99_999_999, 300, 3_250, 3);
        fixture.ViewModel.RefreshCombatStatsForTesting();

        var context = fixture.ViewModel.DisplayContext!;
        Assert.Equal((CharacterClass.Gladiator, CharacterClass.Gladiator, CharacterClass.Cleric), (context.ResolvePcClass(300), context.ResolvePcClass(301), context.ResolvePcClass(302)));
        IBrush Bar(int id) => fixture.ViewModel.Combatants.Single(row => row.Id == id).BarSegment!.Value.Brush;
        Assert.Same(Bar(300), Bar(301));
        Assert.NotSame(Bar(300), Bar(302));
        Assert.All((int[])[300, 302], id => Assert.InRange(Luminance(Assert.IsAssignableFrom<ISolidColorBrush>(Bar(id)).Color), 0.063d, 0.067d));

        fixture.Settings.BarColorsByClass = false;
        fixture.ViewModel.RefreshCombatStatsForTesting();
        Assert.NotSame(Bar(300), Bar(301));
    }

    private static double Luminance(Color color)
    {
        static double Linear(byte channel) => channel / 255d is var c && c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        return 0.2126 * Linear(color.R) + 0.7152 * Linear(color.G) + 0.0722 * Linear(color.B);
    }

    [Fact]
    public void RefreshCombatStats_SceneMode_BossBarRendersOnlyRemainingHp()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.AppendSceneNickname(300, "First");
        fixture.AppendSceneNickname(301, "Second");
        fixture.AppendSceneDamage(300, 900_002, 11000010, 500, 3_000, 1);
        fixture.AppendSceneDamage(300, 900_002, 11000010, 500, 5_000, 2);
        fixture.AppendSceneDamage(301, 900_002, 11000010, 250, 3_000, 3);
        fixture.AppendSceneDamage(301, 900_002, 11000010, 250, 5_000, 4);
        fixture.AppendSceneBossFocus(900_002, "Scene Boss", 700, 1_000, 5_500);

        fixture.ViewModel.RefreshCombatStatsForTesting();

        var focus = Assert.Single(fixture.ViewModel.BossFocuses);
        var remainingHp = Assert.IsType<ProgressSegment>(focus.BarSegment);
        Assert.Equal(0.7d, remainingHp.Ratio, 6);
        Assert.Equal(Color.FromArgb(0xF0, 0xDF, 0x21, 0x4A), Assert.IsAssignableFrom<ISolidColorBrush>(remainingHp.Brush).Color);
    }

    [Fact]
    public void RefreshCombatStats_SceneMode_BossBarsIgnoreDamageContributionDistribution()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.AppendSceneNickname(300, "First");
        fixture.AppendSceneNickname(301, "Second");
        fixture.AppendSceneDamage(300, 900_002, 11000010, 900, 3_000, 1);
        fixture.AppendSceneDamage(301, 900_002, 11000010, 100, 5_000, 2);
        fixture.AppendSceneDamage(300, 900_003, 11000010, 100, 6_000, 3);
        fixture.AppendSceneDamage(301, 900_003, 11000010, 900, 7_000, 4);
        fixture.AppendSceneBossFocus(900_002, "Boss A", 500, 1_000, 7_500);
        fixture.AppendSceneBossFocus(900_003, "Boss B", 500, 1_000, 7_500);

        fixture.ViewModel.RefreshCombatStatsForTesting();

        Assert.Equal(2, fixture.ViewModel.BossFocuses.Count);
        var firstBoss = fixture.ViewModel.BossFocuses.Single(static boss => boss.InstanceId == 900_002);
        var secondBoss = fixture.ViewModel.BossFocuses.Single(static boss => boss.InstanceId == 900_003);
        Assert.Equal(0.5d, Assert.IsType<ProgressSegment>(firstBoss.BarSegment).Ratio, 6);
        Assert.Equal(0.5d, Assert.IsType<ProgressSegment>(secondBoss.BarSegment).Ratio, 6);
    }

    [Fact]
    public void RefreshCombatStats_SceneMode_BossBarIsEmptyWhenHpUnknown()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.AppendSceneNickname(300, "First");
        fixture.AppendSceneDamage(300, 900_002, 11000010, 1_000, 3_000, 1);
        fixture.AppendSceneBossFocusUnknownHp(900_002, "Scene Boss", 3_500);

        fixture.ViewModel.RefreshCombatStatsForTesting();

        var focus = Assert.Single(fixture.ViewModel.BossFocuses);
        Assert.False(focus.HasHp);
        Assert.Null(focus.BarSegment);
    }

    [Fact]
    public void RefreshCombatStats_SceneMode_NoBoss_ShowsDpsAndTotalColumns()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.AppendSceneEncounter(300, "Scene Player", 400, 3_000, 5_000);

        fixture.ViewModel.RefreshCombatStatsForTesting();

        var row = Assert.Single(fixture.ViewModel.Combatants);
        Assert.Same(fixture.ViewModel.CombatantColumns, row.Columns);
        Assert.True(fixture.ViewModel.CombatantColumns.ShowDamagePerSecondColumn);
        Assert.True(fixture.ViewModel.CombatantColumns.ShowDamageColumn);
        Assert.False(fixture.ViewModel.CombatantColumns.ShowBossShareColumn);
        Assert.Equal(0d, row.BossShareRatio);
    }

    [Fact]
    public void MainMetricVisibility_UpdatesImmediatelyWithoutChangingTotals()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.AppendSceneEncounter(300, "Scene Player", 400, 3_000, 5_000);
        fixture.ViewModel.RefreshCombatStatsForTesting();
        var totalDamagePerSecond = fixture.ViewModel.TotalFilteredDamagePerSecond;

        Assert.Equal(334d, fixture.ViewModel.CombatantColumns.OverlayWidth);
        Assert.False(fixture.ViewModel.CombatantColumns.ShowHealingPerSecondColumn);
        Assert.False(fixture.ViewModel.CombatantColumns.ShowHealingColumn);
        fixture.Settings.ShowHealingPerSecondColumn = true;
        Assert.True(fixture.ViewModel.CombatantColumns.ShowHealingPerSecondColumn);
        fixture.Settings.ShowHealingColumn = true;
        Assert.True(fixture.ViewModel.CombatantColumns.ShowHealingColumn);
        Assert.False(fixture.ViewModel.CombatantColumns.ShowDamageTakenColumn);
        fixture.Settings.ShowDamageTakenColumn = true;
        Assert.True(fixture.ViewModel.CombatantColumns.ShowDamageTakenColumn);
        Assert.False(fixture.ViewModel.CombatantColumns.ShowUnhealedHealthColumn);
        fixture.Settings.ShowUnhealedHealthColumn = true;
        Assert.True(fixture.ViewModel.CombatantColumns.ShowUnhealedHealthColumn);
        // The overlay widens with each column past the first two (40 px each with compact numbers).
        Assert.Equal(494d, fixture.ViewModel.CombatantColumns.OverlayWidth);
        // The recovery time column shows by itself for Clerics only (no character known here), or when set to.
        Assert.False(fixture.ViewModel.CombatantColumns.ShowRecoveryTimeColumn);
        fixture.Settings.RecoveryTimeColumn = AggroColumnMode.Show;
        Assert.True(fixture.ViewModel.CombatantColumns.ShowRecoveryTimeColumn);
        Assert.Equal(534d, fixture.ViewModel.CombatantColumns.OverlayWidth);
        fixture.Settings.RecoveryTimeColumn = AggroColumnMode.Hide;

        fixture.Settings.ShowDamagePerSecondColumn = false;
        fixture.Settings.ShowDamageColumn = false;
        fixture.Settings.ShowTotalDamagePerSecond = false;
        Assert.Equal(414d, fixture.ViewModel.CombatantColumns.OverlayWidth);

        Assert.False(fixture.ViewModel.CombatantColumns.ShowDamagePerSecondColumn);
        Assert.False(fixture.ViewModel.CombatantColumns.ShowDamageColumn);
        Assert.False(fixture.ViewModel.CombatantColumns.ShowTotalDamagePerSecond);
        Assert.True(totalDamagePerSecond > 0);
        Assert.Equal(totalDamagePerSecond, fixture.ViewModel.TotalFilteredDamagePerSecond);

        // The kill columns are off at first and widen it like the others.
        Assert.False(fixture.ViewModel.CombatantColumns.ShowKillsColumn || fixture.ViewModel.CombatantColumns.ShowLastHitsColumn || fixture.ViewModel.CombatantColumns.ShowCreditedColumn);
        fixture.Settings.ShowKillsColumn = true;
        Assert.True(fixture.ViewModel.CombatantColumns.ShowKillsColumn);
        Assert.Equal(454d, fixture.ViewModel.CombatantColumns.OverlayWidth);

        // Never narrower than the meter's title line needs (its buttons and room for the map's name, MainWindow).
        fixture.ViewModel.CombatantColumns.TitleWidth = 470;
        Assert.Equal(470d, fixture.ViewModel.CombatantColumns.OverlayWidth);
        fixture.Settings.ShowKillsColumn = false;
        Assert.Equal(470d, fixture.ViewModel.CombatantColumns.OverlayWidth);
        fixture.ViewModel.CombatantColumns.TitleWidth = 354;
        Assert.Equal(414d, fixture.ViewModel.CombatantColumns.OverlayWidth);
    }

    [Theory]
    [InlineData(20, 0.2, 0)]
    [InlineData(40, 0.6, 0)]
    [InlineData(60, 1, 0)]
    [InlineData(80, 1, 0.5)]
    [InlineData(100, 1, 1)]
    public void Opacity_Slider_Fades_The_Overlay_Below_60_And_Fills_The_Panel_Above(int percent, double content, double fill)
    {
        var fixture = MainViewModelFixture.Create();

        fixture.Settings.OverlayOpacityPercent = percent;

        Assert.Equal(content, fixture.Settings.OverlayContentOpacity, 6);
        Assert.Equal(fill, fixture.Settings.OverlayBackdropFill, 6);

        // The details panel has its own slider on the same scale.
        fixture.Settings.OverlayOpacityPercent = 60;
        fixture.Settings.DetailOpacityPercent = percent;
        Assert.Equal(content, fixture.Settings.DetailContentOpacity, 6);
        Assert.Equal(fill, fixture.Settings.DetailBackdropFill, 6);
    }

    [Theory]
    [InlineData(SceneKind.Boss)]
    [InlineData(SceneKind.Standard)]
    public void ArchivedEncounter_WithoutBossFocus_HidesBossShareColumn(SceneKind archivedSceneKind)
    {
        var fixture = MainViewModelFixture.Create(archivedSceneKind);
        fixture.AppendSceneEncounter(300, "Scene Player", 400, 3_000, 5_000);
        fixture.ViewModel.RefreshCombatStatsForTesting();
        fixture.ViewModel.ArchiveCurrentEncounterCommand.Execute(null);
        var history = Assert.Single(fixture.ViewModel.EncounterHistory);

        fixture.ViewModel.ReturnToLiveCommand.Execute(null);
        fixture.ViewModel.SelectedEncounterHistory = history;

        Assert.False(fixture.ViewModel.CombatantColumns.ShowBossShareColumn);
    }

    [Fact]
    public void RefreshCombatStats_SceneMode_BossColumn_DpsSortShowsDpsTotalAndBossShare()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.AppendSceneNickname(300, "First");
        fixture.AppendSceneDamage(300, 900_002, 11000010, 250, 3_000, 1);
        fixture.AppendSceneDamage(300, 900_002, 11000010, 250, 3_100, 2);
        fixture.AppendSceneBossFocus(900_002, "Scene Boss", 700, 1_000, 3_500);

        fixture.ViewModel.RefreshCombatStatsForTesting();

        var row = Assert.Single(fixture.ViewModel.Combatants);
        Assert.Same(fixture.ViewModel.CombatantColumns, row.Columns);
        Assert.True(fixture.ViewModel.CombatantColumns.ShowDamagePerSecondColumn);
        Assert.True(fixture.ViewModel.CombatantColumns.ShowDamageColumn);
        Assert.True(fixture.ViewModel.CombatantColumns.ShowBossShareColumn);
        Assert.Equal(0.5d, row.BossShareRatio, 6);
    }

    [Fact]
    public void RefreshCombatStats_SceneMode_BossColumn_TotalDamageSortShowsDpsTotalAndBossShare()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.Settings.CombatantSortMetric = CombatantSortMetric.TotalDamage;
        fixture.AppendSceneNickname(300, "First");
        fixture.AppendSceneDamage(300, 900_002, 11000010, 125, 3_000, 1);
        fixture.AppendSceneDamage(300, 900_002, 11000010, 125, 3_100, 2);
        fixture.AppendSceneBossFocus(900_002, "Scene Boss", 500, 1_000, 3_500);

        fixture.ViewModel.RefreshCombatStatsForTesting();

        var row = Assert.Single(fixture.ViewModel.Combatants);
        Assert.Same(fixture.ViewModel.CombatantColumns, row.Columns);
        Assert.True(fixture.ViewModel.CombatantColumns.ShowDamagePerSecondColumn);
        Assert.True(fixture.ViewModel.CombatantColumns.ShowDamageColumn);
        Assert.True(fixture.ViewModel.CombatantColumns.ShowBossShareColumn);
        Assert.Equal(0.25d, row.BossShareRatio, 6);
    }

    [Fact]
    public void RefreshCombatStats_SceneMode_BossColumn_ShowsZeroShareRows()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.AppendSceneNickname(300, "First");
        fixture.AppendSceneNickname(301, "Second");
        fixture.AppendSceneDamage(300, 900_002, 11000010, 500, 3_000, 1);
        fixture.AppendSceneDamage(301, 900_900, 11000010, 250, 3_100, 2);
        fixture.AppendSceneBossFocus(900_002, "Scene Boss", 700, 1_000, 3_500);

        fixture.ViewModel.RefreshCombatStatsForTesting();

        Assert.True(fixture.ViewModel.CombatantColumns.ShowBossShareColumn);
        var zeroShareRow = fixture.ViewModel.Combatants.Single(static row => row.Id == 301);
        Assert.Equal(0d, zeroShareRow.BossShareRatio);
    }

    [Fact]
    public void RefreshCombatStats_SceneMode_BossColumn_UsesEffectiveHpAfterHealing()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.AppendSceneNickname(300, "First");
        fixture.AppendSceneBossFocus(900_002, "Scene Boss", 1_000, 1_000, 1_000);
        fixture.AppendSceneBossFocus(900_002, "Scene Boss", 500, 1_000, 2_000);
        fixture.AppendSceneBossFocus(900_002, "Scene Boss", 800, 1_000, 3_000);
        fixture.AppendSceneDamage(300, 900_002, 11000010, 325, 3_500, 1);
        fixture.AppendSceneDamage(300, 900_002, 11000010, 325, 3_600, 2);

        fixture.ViewModel.RefreshCombatStatsForTesting();

        var row = Assert.Single(fixture.ViewModel.Combatants);
        Assert.True(fixture.ViewModel.CombatantColumns.ShowBossShareColumn);
        Assert.Equal(0.5d, row.BossShareRatio, 6);
    }

    // A boss that gets HP back between its HP updates takes more damage than its HP: the shares then split the damage
    // (here 1,500 on a 1,000 HP boss), in the table and in the fight's section, instead of adding up to 150 %.
    [Fact]
    public void RefreshCombatStats_SceneMode_BossColumn_SplitsDamageBeyondTheBossHp()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.AppendSceneNickname(300, "First");
        fixture.AppendSceneNickname(301, "Second");
        fixture.AppendSceneBossFocus(900_002, "Scene Boss", 1_000, 1_000, 1_000);
        fixture.AppendSceneDamage(300, 900_002, 11000010, 1_000, 2_000, 1);
        fixture.AppendSceneDamage(301, 900_002, 11000010, 500, 2_100, 2);

        fixture.ViewModel.RefreshCombatStatsForTesting();

        (int, double)[] expected = [(300, Math.Round(2 / 3d, 6)), (301, Math.Round(1 / 3d, 6))];
        Assert.Equal(expected, fixture.ViewModel.Combatants.OrderBy(static row => row.Id).Select(static row => (row.Id, Math.Round(row.BossShareRatio, 6))));
        Assert.True(fixture.ViewModel.CurrentBossFight.IsVisible);
        Assert.Equal(expected, fixture.ViewModel.CurrentBossFight.Rows.OrderBy(static row => row.Id).Select(static row => (row.Id, Math.Round(row.BossShareRatio, 6))));
    }

    [Fact]
    public void RefreshCombatStats_SceneMode_BossColumn_AggregatesMultipleBossShares()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.AppendSceneNickname(300, "First");
        fixture.AppendSceneDamage(300, 900_003, 11000010, 50, 3_000, 1);
        fixture.AppendSceneDamage(300, 900_002, 11000010, 100, 3_100, 2);
        fixture.AppendSceneBossFocus(900_003, "Boss B", 250, 500, 3_500);
        fixture.AppendSceneBossFocus(900_002, "Boss A", 700, 1_000, 3_500);

        fixture.ViewModel.RefreshCombatStatsForTesting();

        var row = Assert.Single(fixture.ViewModel.Combatants);
        Assert.True(fixture.ViewModel.CombatantColumns.ShowBossShareColumn);
        Assert.Equal(0.1d, row.BossShareRatio, 6);
    }

    [Fact]
    public void RefreshCombatStats_SceneMode_RefreshesLiveDetailFromSceneProjection()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.AppendSceneEncounter(300, "Scene Player", 400, 3_000, 5_000);

        fixture.ViewModel.RefreshCombatStatsForTesting();
        fixture.ViewModel.SelectedCombatant = Assert.Single(fixture.ViewModel.Combatants);

        Assert.Equal(300, fixture.ViewModel.CombatantDetails.SelectedCombatantId);
        Assert.Equal("Scene Player", fixture.ViewModel.CombatantDetails.DisplayContext!.ResolveEntityName(300));
        Assert.Equal(400, fixture.ViewModel.CombatantDetails.OutgoingDamage.Total);
        Assert.Equal(2, fixture.ViewModel.CombatantDetails.OutgoingDamage.Hits);
        Assert.Single(fixture.ViewModel.CombatantDetails.OutgoingDetail.DamageCounterpartFilter.Counterparts);
    }

    [Fact]
    public void RefreshCombatStats_SceneMode_DoesNotRebuildLiveDetailForIrrelevantSceneCombat()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.AppendSceneEncounter(300, "Scene Player", 400, 3_000, 5_000);

        fixture.ViewModel.RefreshCombatStatsForTesting();
        fixture.ViewModel.SelectedCombatant = Assert.Single(fixture.ViewModel.Combatants);
        var row = fixture.ViewModel.CombatantDetails.OutgoingDamage.Rows[0];

        fixture.AppendSceneEncounter(301, "Other Player", 600, 6_000, 7_000);
        fixture.ViewModel.RefreshCombatStatsForTesting();

        Assert.Same(row, fixture.ViewModel.CombatantDetails.OutgoingDamage.Rows[0]);
    }

    [Fact]
    public void RefreshCombatStats_SceneMode_RebuildsLiveDetailForRelevantSceneCombat()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.AppendSceneEncounter(300, "Scene Player", 400, 3_000, 5_000);

        fixture.ViewModel.RefreshCombatStatsForTesting();
        fixture.ViewModel.SelectedCombatant = Assert.Single(fixture.ViewModel.Combatants);
        var firstTotal = fixture.ViewModel.CombatantDetails.OutgoingDamage.Total;

        fixture.AppendSceneDamage(300, 900_002, 11000010, 200, 6_000, 3);
        fixture.ViewModel.RefreshCombatStatsForTesting();

        Assert.Equal(600, fixture.ViewModel.CombatantDetails.OutgoingDamage.Total);
        Assert.True(fixture.ViewModel.CombatantDetails.OutgoingDamage.Total > firstTotal);
    }

    [Fact]
    public void RefreshCombatStats_SceneMode_DeactivatingDetailKeepsRowsWarmForFlyoutReopen()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.AppendSceneEncounter(300, "Scene Player", 400, 3_000, 5_000);

        fixture.ViewModel.RefreshCombatStatsForTesting();
        var row = Assert.Single(fixture.ViewModel.Combatants);
        fixture.ViewModel.SelectedCombatant = row;
        var detailRow = fixture.ViewModel.CombatantDetails.OutgoingDamage.Rows[0];

        fixture.ViewModel.SelectedCombatant = null;

        Assert.Same(detailRow, fixture.ViewModel.CombatantDetails.OutgoingDamage.Rows[0]);

        fixture.ViewModel.SelectedCombatant = row;

        Assert.Same(detailRow, fixture.ViewModel.CombatantDetails.OutgoingDamage.Rows[0]);
    }

    [Fact]
    public void ClosingTheDetailsFlyout_ReleasesItsEventsAndReopeningShowsTheSameDetail()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.AppendSceneEncounter(300, "Scene Player", 400, 3_000, 5_000);
        fixture.ViewModel.RefreshCombatStatsForTesting();
        var row = Assert.Single(fixture.ViewModel.Combatants);
        fixture.ViewModel.SelectCombatantRow(row);
        var detailRow = fixture.ViewModel.CombatantDetails.OutgoingDamage.Rows[0];
        var events = (List<CombatMetricDetailEvent>)typeof(CombatantDetailsFlyoutViewModel)
            .GetField("_metricDetailEvents", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
            .GetValue(fixture.ViewModel.CombatantDetails)!;
        Assert.NotEmpty(events);

        // What MainWindow.FlyoutClosed does.
        fixture.ViewModel.SelectCombatantCommand.Execute(null);

        Assert.Equal(0, events.Capacity);

        fixture.ViewModel.SelectCombatantRow(row);

        Assert.Equal(400, fixture.ViewModel.CombatantDetails.OutgoingDamage.Total);
        Assert.Same(detailRow, fixture.ViewModel.CombatantDetails.OutgoingDamage.Rows[0]);
        Assert.NotEmpty(events);
    }

    [Fact]
    public void RefreshCombatStats_SceneMode_SwitchingBackToPlayerReplacesDetailEventContext()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.AppendSceneIdentity(300, "First Player");
        fixture.AppendSceneIdentity(301, "Second Player");
        fixture.AppendSceneDamage(300, 900_002, 11000010, 400, 3_000, 1);
        fixture.AppendSceneDamage(301, 900_002, 11000010, 600, 4_000, 2);
        fixture.ViewModel.RefreshCombatStatsForTesting();

        var firstPlayer = fixture.ViewModel.Combatants.Single(static row => row.Id == 300);
        var secondPlayer = fixture.ViewModel.Combatants.Single(static row => row.Id == 301);

        fixture.ViewModel.SelectedCombatant = firstPlayer;
        Assert.Equal(400, fixture.ViewModel.CombatantDetails.OutgoingDamage.Total);

        fixture.ViewModel.SelectedCombatant = secondPlayer;
        Assert.Equal(600, fixture.ViewModel.CombatantDetails.OutgoingDamage.Total);

        fixture.ViewModel.SelectedCombatant = firstPlayer;
        Assert.Equal(400, fixture.ViewModel.CombatantDetails.OutgoingDamage.Total);
        Assert.Equal(300, fixture.ViewModel.CombatantDetails.SelectedCombatantId);
    }

    [Fact]
    public void ArchiveCurrentEncounter_SceneMode_WritesScenePayload()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.AppendSceneEncounter(300, "Scene Player", 400, 3_000, 5_000);
        fixture.ViewModel.RefreshCombatStatsForTesting();

        fixture.ViewModel.ArchiveCurrentEncounterCommand.Execute(null);

        var history = Assert.Single(fixture.ViewModel.EncounterHistory);
        Assert.NotNull(history.Record.ScenePayload);
        var detail = history.Record.ScenePayload!.CreateDetailDelta(300);
        Assert.True(history.Record.ScenePayload!.IdentityScope.TryGetPcMetadata(300, out var archivedPc));
        Assert.Equal("Scene Player", archivedPc.Nickname);
        Assert.Equal(400, detail.Combatant!.Value.OutgoingDamage);
        Assert.Empty(fixture.CreateSceneSnapshot().Combatants);
    }

    [Fact]
    public void ArchiveCurrentEncounter_WithoutValidCombat_ResetsArchiveScopeWithoutAddingHistory()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.AppendSceneMap(1010, 123);
        fixture.AppendSceneIdentity(300, "Scene Player");
        fixture.AppendSceneDamage(300, 900_002, 11000010, 100, 3_000, 1);
        var previous = fixture.CreateSceneSnapshot();

        fixture.ViewModel.ArchiveCurrentEncounterCommand.Execute(null);

        Assert.Empty(fixture.Archive.History);
        var reset = fixture.CreateSceneSnapshot();
        Assert.NotEqual(previous.EncounterId, reset.EncounterId);
        Assert.Empty(reset.Combatants);
        Assert.Equal(1010u, reset.MapId);
        Assert.Equal(123u, reset.MapInstanceId);
        Assert.True(fixture.MetadataRegistry.TryGetPcMetadata(300, out var livePc));
        Assert.Equal("Scene Player", livePc.Nickname);

        fixture.AppendSceneEncounter(300, "Scene Player", 400, 6_000, 8_000);
        var next = fixture.CreateSceneSnapshot();
        Assert.Equal(400, next.Combatants[300].DamageAmount);
    }

    [Fact]
    public void ArchiveCurrentEncounter_SceneMode_ArchivedDetailUsesScenePayload()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.AppendSceneEncounter(300, "Scene Player", 400, 3_000, 5_000);
        fixture.ViewModel.RefreshCombatStatsForTesting();

        fixture.ViewModel.ArchiveCurrentEncounterCommand.Execute(null);

        var row = Assert.Single(fixture.ViewModel.Combatants);
        fixture.ViewModel.SelectedCombatant = null;
        fixture.ViewModel.SelectedCombatant = row;

        Assert.Equal(300, fixture.ViewModel.CombatantDetails.SelectedCombatantId);
        Assert.Equal("Scene Player", fixture.ViewModel.CombatantDetails.DisplayContext!.ResolveEntityName(300));
        Assert.Equal(400, fixture.ViewModel.CombatantDetails.OutgoingDamage.Total);
        Assert.NotNull(fixture.ViewModel.EncounterHistory[0].Record.ScenePayload);
    }

    [Fact]
    public void ArchiveCurrentEncounter_SceneMode_ArchivedDisplayUsesSnapshot()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.AppendSceneEncounter(300, "Scene Player", 400, 3_000, 5_000);
        fixture.ViewModel.RefreshCombatStatsForTesting();

        fixture.ViewModel.ArchiveCurrentEncounterCommand.Execute(null);
        var history = Assert.Single(fixture.ViewModel.EncounterHistory);
        fixture.ViewModel.ReturnToLiveCommand.Execute(null);
        fixture.ViewModel.SelectedEncounterHistory = history;

        var row = Assert.Single(fixture.ViewModel.Combatants);
        Assert.Equal(300, row.Id);
        Assert.Equal("Scene Player", fixture.ViewModel.DisplayContext!.ResolveEntityName(row.Id));
        Assert.NotNull(history.Record.ScenePayload);
    }

    [Fact]
    public void RefreshCombatStats_SceneMode_AutoArchiveWritesScenePayloadOnMapTransition()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.AppendSceneMap(200003, 113515);
        fixture.AppendSceneEncounter(300, "Scene Player", 400, 3_000, 5_000);
        fixture.ViewModel.RefreshCombatStatsForTesting();
        fixture.AppendScenePing(9_400);

        fixture.AppendSceneMap(200004, 113516);
        fixture.ViewModel.RefreshCombatStatsForTesting();

        var record = Assert.Single(fixture.Archive.History);
        Assert.Equal("map-transition", record.Trigger);
        Assert.True(record.IsAutomatic);
        Assert.NotNull(record.ScenePayload);
        Assert.Equal(400, record.ScenePayload!.CreateDetailDelta(300).Combatant!.Value.OutgoingDamage);
        // The entry keeps the time up to the map change; its window still ends at the last hit.
        Assert.Equal((5_000L, 6_000L), (record.ScenePayload.Snapshot.EncounterEndTime, record.ScenePayload.Snapshot.EncounterTime));
        Assert.NotNull(record.ScenePayload);
        Assert.False(fixture.ViewModel.IsViewingArchivedEncounter);
    }

    [Fact]
    public void RefreshCombatStats_SceneMode_AutoArchiveKeepsPreviousEncounterMapOnMapTransition()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.AppendSceneMap(600002, 396972);
        fixture.AppendSceneEncounter(300, "Scene Player", 400, 3_000, 5_000);
        fixture.ViewModel.RefreshCombatStatsForTesting();

        fixture.AppendSceneMap(1010, 0);
        fixture.ViewModel.RefreshCombatStatsForTesting();

        var record = Assert.Single(fixture.Archive.History);
        Assert.Equal("map-transition", record.Trigger);
        Assert.True(record.IsAutomatic);
        Assert.Equal(600002u, record.ScenePayload.Snapshot.MapId);
        Assert.Equal(396972u, record.ScenePayload.Snapshot.MapInstanceId);
        Assert.Equal(400, record.ScenePayload!.CreateDetailDelta(300).Combatant!.Value.OutgoingDamage);
    }

    // "Boss battles only": a new map starts the meter empty, as with "All fights"; the last map's boss fight is in the
    // history, and the next boss pull shows live.
    [Fact]
    public void RefreshCombatStats_BossScene_MapTransitionStartsEmpty()
    {
        var fixture = MainViewModelFixture.Create(SceneKind.Boss);
        var sink = fixture.CreateLiveSink();
        var origin = fixture.SceneStartedMilliseconds;
        var mapSource = new PacketObservationSource(origin + 1, 0, 0x2136, 0, 1, default);
        sink.SetCurrentMap(in mapSource, 200003);

        var metadataSource = new PacketObservationSource(origin + 100, 0, 0, 0, 100, default);
        sink.AppendNickname(in metadataSource, 100, "Player", characterClass: CharacterClass.Gladiator);
        sink.AppendNpcCode(in metadataSource, 300, 2_100_002);
        sink.AppendNpcKind(in metadataSource, 300, NpcKind.Boss);
        AppendDamage(sink, 100, 300, 11000010, 350, origin + 1_000, 1);
        AppendDamage(sink, 100, 300, 11000010, 350, origin + 2_000, 2);
        sink.CompleteFlush(1);
        sink.CompleteFlush(2);
        fixture.ViewModel.RefreshCombatStatsForTesting();

        var liveBoss = Assert.Single(fixture.ViewModel.BossFocuses);
        Assert.False(fixture.ViewModel.IsViewingArchivedEncounter);
        Assert.Equal(300, liveBoss.InstanceId);
        Assert.Equal(700, Assert.Single(fixture.ViewModel.Combatants).Damage);

        fixture.AppendSceneMap(200004, 113516);
        fixture.ViewModel.RefreshCombatStatsForTesting();

        var record = Assert.Single(fixture.Archive.History);
        Assert.Equal("map-transition", record.Trigger);
        Assert.Equal(SceneKind.Boss, record.ScenePayload.Kind);
        Assert.Equal(700, record.ScenePayload.CreateDetailDelta(100).Combatant!.Value.OutgoingDamage);
        Assert.False(fixture.ViewModel.IsViewingArchivedEncounter);
        Assert.Null(fixture.ViewModel.SelectedEncounterHistory);
        Assert.Equal(200004u, fixture.ViewModel.LiveSceneMapId);
        Assert.Empty(fixture.ViewModel.BossFocuses);
        Assert.Empty(fixture.ViewModel.Combatants);
        Assert.Equal(0, fixture.ViewModel.TotalFilteredDamagePerSecond);

        var nextSink = fixture.CreateLiveSink();
        var nextOrigin = fixture.SceneStartedMilliseconds;
        var nextMetadataSource = new PacketObservationSource(nextOrigin + 100, 3, 0, 0, 100, default);
        nextSink.AppendNpcCode(in nextMetadataSource, 301, 2_100_351);
        nextSink.AppendNpcKind(in nextMetadataSource, 301, NpcKind.Boss);
        AppendDamage(nextSink, 100, 301, 11000010, 900, nextOrigin + 1_000, 3);
        nextSink.CompleteFlush(3);
        fixture.ViewModel.RefreshCombatStatsForTesting();

        Assert.False(fixture.ViewModel.IsViewingArchivedEncounter);
        Assert.Null(fixture.ViewModel.SelectedEncounterHistory);
        Assert.Equal(200004u, fixture.ViewModel.LiveSceneMapId);
        Assert.Equal(900, Assert.Single(fixture.ViewModel.Combatants).Damage);
        Assert.Equal(301, Assert.Single(fixture.ViewModel.BossFocuses).InstanceId);
    }

    [Fact]
    public void RefreshCombatStats_SceneMode_AutoArchivesWhenPreviousMapIsUnknown()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.AppendSceneEncounter(300, "Scene Player", 400, 3_000, 5_000);
        fixture.ViewModel.RefreshCombatStatsForTesting();

        var sink = fixture.CreateLiveSink();
        var mapSource = new PacketObservationSource(fixture.SceneStartedMilliseconds + 6_000, 0, 0x2136, 0, 1, default);
        sink.SetCurrentMap(in mapSource, 20);
        fixture.ViewModel.RefreshCombatStatsForTesting();

        var record = Assert.Single(fixture.Archive.History);
        Assert.Equal("map-transition", record.Trigger);
        Assert.True(record.IsAutomatic);
        Assert.NotNull(record.ScenePayload);
        Assert.Equal(400, record.ScenePayload!.CreateDetailDelta(300).Combatant!.Value.OutgoingDamage);
    }

    [Fact]
    public void ResetCommand_SceneMode_ArchivesScenePayload()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.AppendSceneEncounter(300, "Scene Player", 400, 3_000, 5_000);
        fixture.ViewModel.RefreshCombatStatsForTesting();

        fixture.ViewModel.ResetCommand.Execute(null);

        var record = Assert.Single(fixture.Archive.History);
        Assert.Equal("manual-reset", record.Trigger);
        Assert.True(record.IsAutomatic);
        Assert.NotNull(record.ScenePayload);
        Assert.Equal(400, record.ScenePayload!.CreateDetailDelta(300).Combatant!.Value.OutgoingDamage);
        Assert.NotNull(record.ScenePayload);
    }

    // A manual reset and a switch between "All fights" and "Boss battles only" start the new scene on the capture clock,
    // which stamps its entries, not on the wall clock: set apart from it (a time sync while the overlay runs), the hits
    // right after keep their times.
    [Theory]
    [InlineData(5, false)]
    [InlineData(-5, false)]
    [InlineData(5, true)]
    [InlineData(-5, true)]
    public void A_Reset_Or_Kind_Switch_Starts_The_New_Scene_On_The_Capture_Clock(int wallClockAheadSeconds, bool switchKind)
    {
        AvaloniaTestHost.Run(() =>
        {
            var fixture = MainViewModelFixture.Create(switchKind ? SceneKind.Boss : SceneKind.Standard);
            fixture.Clock.Now += TimeSpan.FromMinutes(1);
            fixture.Clock.WallClockStep = TimeSpan.FromSeconds(wallClockAheadSeconds);
            var captureNow = fixture.Clock.Now.ToUnixTimeMilliseconds();

            if (switchKind)
            {
                fixture.Settings.SceneKind = SceneKind.Standard;
                Dispatcher.UIThread.RunJobs();
            }
            else
            {
                fixture.ViewModel.ResetCommand.Execute(null);
            }

            AppendLiveBattle(fixture.CreateLiveSink(), captureNow, 100, "Player", 800, 2_000, 4_000, 1);
            var snapshot = fixture.CreateSceneSnapshot();

            Assert.Equal((SceneKind.Standard, captureNow), (snapshot.Kind, fixture.SceneStartedMilliseconds));
            Assert.Equal((2_000L, 4_000L), (snapshot.EncounterStartTime, snapshot.EncounterEndTime));
        });
    }

    // The scene's now is the capture clock's too, set apart from the wall clock as above: "All fights" keeps a boss in
    // sight in the boss frame for 10 s after it was last seen, neither dropping it at once (ahead) nor keeping it on
    // (behind).
    [Theory]
    [InlineData(30)]
    [InlineData(-30)]
    public void The_Boss_Frame_Goes_By_The_Capture_Clock(int wallClockAheadSeconds)
    {
        var fixture = MainViewModelFixture.Create();
        fixture.Clock.WallClockStep = TimeSpan.FromSeconds(wallClockAheadSeconds);
        fixture.AppendSceneEncounter(300, "Scene Player", 400, 3_000, 5_000);
        fixture.AppendSceneBossFocus(900_002, "Scene Boss", 25_000, 50_000, 5_500);

        fixture.Clock.Now = fixture.SceneStarted.AddSeconds(14);
        fixture.ViewModel.RefreshCombatStatsForTesting();
        Assert.Single(fixture.ViewModel.BossFocuses);

        fixture.Clock.Now = fixture.SceneStarted.AddSeconds(16);
        fixture.ViewModel.RefreshCombatStatsForTesting();
        Assert.Empty(fixture.ViewModel.BossFocuses);
    }

    // A "Boss battles only" pull records from its first hit and freezes once the boss was quiet for 10 s.
    [Theory]
    [InlineData(30)]
    [InlineData(-30)]
    public void A_Boss_Only_Pull_Goes_By_The_Capture_Clock(int wallClockAheadSeconds)
    {
        var fixture = MainViewModelFixture.Create(SceneKind.Boss);
        fixture.Clock.WallClockStep = TimeSpan.FromSeconds(wallClockAheadSeconds);
        var started = fixture.SceneStarted;
        var sink = fixture.CreateLiveSink();
        var metadataSource = new PacketObservationSource(fixture.SceneStartedMilliseconds + 100, 0, 0, 0, 100, default);
        sink.AppendNickname(in metadataSource, 100, "Player", characterClass: CharacterClass.Gladiator);
        sink.AppendNpcCode(in metadataSource, 300, 2_100_002);
        sink.AppendNpcKind(in metadataSource, 300, NpcKind.Boss);
        AppendDamage(sink, 100, 300, 11000010, 700, fixture.SceneStartedMilliseconds + 1_000, 1);
        sink.CompleteFlush(1);

        fixture.Clock.Now = started.AddSeconds(1);
        fixture.ViewModel.RefreshCombatStatsForTesting();
        Assert.Equal(BossSceneState.Recording, fixture.BossState);

        fixture.Clock.Now = started.AddSeconds(12);
        fixture.ViewModel.RefreshCombatStatsForTesting();
        Assert.Equal(BossSceneState.Frozen, fixture.BossState);
    }

    // The group frame's now: your heal over time shows with the time it has left.
    [Theory]
    [InlineData(30)]
    [InlineData(-30)]
    public void The_Group_Frame_Goes_By_The_Capture_Clock(int wallClockAheadSeconds)
    {
        var fixture = MainViewModelFixture.Create();
        fixture.Clock.WallClockStep = TimeSpan.FromSeconds(wallClockAheadSeconds);
        fixture.AppendSceneIdentity(100, "Healer", isLocalPlayer: true);
        // 20 s on you, cast by you at 1 s (0x2A38: the target, its duration, then the caster).
        fixture.CreateLiveSink().RegisterObservation2A38(new PacketObservationSource(fixture.SceneStartedMilliseconds + 1_000, 0, 0x2A38, 0, 0, default),
            100, 1, 19, 1, 0, 20_000, 0, 0, 0, 100, 1, ResourceEffectRef.FromRaw(999_000_001), 0, 0, 0);
        fixture.Clock.Now = fixture.SceneStarted.AddSeconds(6);

        var auras = new List<GroupFrameAura>();
        var now = fixture.CopyGroupFrameTo(auras);

        Assert.Equal(15_000, Assert.Single(auras).ExpiresAtMilliseconds - now);
    }

    [Fact]
    public void ResetLiveModels_ResetsSceneSnapshot()
    {
        var fixture = MainViewModelFixture.Create();
        var sink = fixture.CreateLiveSink();
        AppendLiveBattle(sink, fixture.SceneStartedMilliseconds, 100, "Player", 800, 1_000, 2_000, 1);
        var firstScene = fixture.CreateSceneSnapshot();

        fixture.ViewModel.ResetLiveModelsForTesting();

        AppendLiveBattle(sink, fixture.SceneStartedMilliseconds, 100, "Player", 900, 3_000, 4_000, 3);
        var secondScene = fixture.CreateSceneSnapshot();

        Assert.NotEqual(firstScene.EncounterId, secondScene.EncounterId);
        Assert.Equal(900, secondScene.Combatants[100].DamageAmount);
        Assert.True(fixture.MetadataRegistry.TryGetPcMetadata(100, out var livePc));
        Assert.Equal("Player", livePc.Nickname);
    }

    [Fact]
    public void FrameTick_Stopped_DoesNotRefreshLiveStats()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.AppendSceneEncounter(300, "Scene Player", 400, 3_000, 5_000);

        fixture.ViewModel.ProcessUiFrameForTesting();

        Assert.Empty(fixture.ViewModel.Combatants);
    }

    [Fact]
    public void FrameTick_Capturing_RefreshesLiveStats()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.ViewModel.IsCapturing = true;
        fixture.AppendSceneEncounter(300, "Scene Player", 400, 3_000, 5_000);

        fixture.ViewModel.ProcessUiFrameForTesting();

        var row = Assert.Single(fixture.ViewModel.Combatants);
        Assert.Equal(300, row.Id);
        Assert.Equal(400, row.Damage);
    }

    [Fact]
    public void FrameTick_Capturing_ProjectsDirtyStateAtTwentyFiveHertz()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.ViewModel.IsCapturing = true;
        fixture.AppendSceneEncounter(300, "Scene Player", 400, 3_000, 5_000);

        fixture.ViewModel.ProcessUiFrameForTesting(TimeSpan.Zero);

        var row = Assert.Single(fixture.ViewModel.Combatants);
        Assert.Equal(400, row.Damage);
        Assert.Equal(1, fixture.ProjectionCacheStats.SnapshotBuilds);

        fixture.AppendSceneDamage(300, 900_002, 11000010, 100, 6_000, 3);
        fixture.ViewModel.ProcessUiFrameForTesting(TimeSpan.FromMilliseconds(20));

        Assert.Equal(400, row.Damage);
        Assert.Equal(1, fixture.ProjectionCacheStats.SnapshotBuilds);

        fixture.ViewModel.ProcessUiFrameForTesting(MainViewModel.LiveProjectionInterval);

        Assert.Equal(500, row.Damage);
        Assert.Equal(2, fixture.ProjectionCacheStats.SnapshotBuilds);

        fixture.ViewModel.ProcessUiFrameForTesting(TimeSpan.FromMilliseconds(80));

        Assert.Equal(2, fixture.ProjectionCacheStats.SnapshotBuilds);
    }

    // "All fights": the bottom bar's time runs on between pulls with the scene's entries (a ping here), and the per-second
    // values with it; the meter's own poll picks it up.
    [Fact]
    public void FrameTick_AllFights_TimeRunsBetweenPulls()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.ViewModel.IsCapturing = true;
        fixture.AppendSceneEncounter(300, "Scene Player", 400, 3_000, 5_000);
        fixture.ViewModel.ProcessUiFrameForTesting(TimeSpan.Zero);

        Assert.Equal(TimeSpan.FromSeconds(2), fixture.ViewModel.EncounterDuration);

        fixture.AppendScenePing(9_400);
        fixture.ViewModel.ProcessUiFrameForTesting(MainViewModel.LiveProjectionInterval);

        Assert.Equal(TimeSpan.FromSeconds(6), fixture.ViewModel.EncounterDuration);
        Assert.Equal(400d / 6, Assert.Single(fixture.ViewModel.Combatants).DamagePerSecond, 6);

        // Nothing new: the wall clock alone takes it to the next second.
        fixture.Clock.Now += TimeSpan.FromMilliseconds(600);
        fixture.ViewModel.ProcessUiFrameForTesting(MainViewModel.LiveProjectionInterval * 2);

        Assert.Equal(TimeSpan.FromSeconds(7), fixture.ViewModel.EncounterDuration);
    }

    [Fact]
    public void FrameTick_Capturing_RefreshesMapWithoutCombat()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.ViewModel.IsCapturing = true;
        var changed = new List<string?>();
        fixture.ViewModel.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        fixture.AppendSceneMap(1010, 0);
        fixture.ViewModel.ProcessUiFrameForTesting();
        fixture.FlushFrame();

        Assert.Equal(1010u, fixture.ViewModel.LiveSceneMapId);
        Assert.Contains(nameof(MainViewModel.LiveSceneMapId), changed);

        changed.Clear();
        fixture.AppendSceneMap(500015, 719460);
        fixture.ViewModel.ProcessUiFrameForTesting();
        fixture.FlushFrame();

        Assert.Equal(500015u, fixture.ViewModel.LiveSceneMapId);
        Assert.Contains(nameof(MainViewModel.LiveSceneMapId), changed);

        changed.Clear();
        fixture.AppendSceneMap(1010, 0);
        fixture.ViewModel.ProcessUiFrameForTesting();
        fixture.FlushFrame();

        Assert.Equal(1010u, fixture.ViewModel.LiveSceneMapId);
        Assert.Contains(nameof(MainViewModel.LiveSceneMapId), changed);
    }

    [Fact]
    public void FrameTick_ArchiveView_DoesNotOverwriteDisplayedArchive()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.AppendSceneEncounter(300, "Archived Player", 400, 3_000, 5_000);
        fixture.ViewModel.RefreshCombatStatsForTesting();
        fixture.ViewModel.ArchiveCurrentEncounterCommand.Execute(null);

        fixture.ViewModel.IsCapturing = true;
        fixture.AppendSceneEncounter(301, "Live Player", 800, 6_000, 8_000);
        fixture.ViewModel.ProcessUiFrameForTesting();

        var row = Assert.Single(fixture.ViewModel.Combatants);
        Assert.Equal(300, row.Id);
        Assert.Equal("Archived Player", fixture.ViewModel.DisplayContext!.ResolveEntityName(row.Id));
    }

    [Fact]
    public void SceneLiveReadModel_Reset_StartsNewBattleWithoutDroppingIdentity()
    {
        var scene = new SceneLiveReadModel();
        AppendSceneEncounter(scene, 300, "Scene Player", 400, 3_000, 5_000);
        var first = scene.Owner.CreateSnapshot();

        scene.Reset();
        var reset = scene.Owner.CreateSnapshot();

        AppendSceneEncounter(scene, 300, "Scene Player", 401, 6_000, 7_000);
        var second = scene.Owner.CreateSnapshot();

        Assert.NotEqual(first.EncounterId, reset.EncounterId);
        Assert.Empty(reset.Combatants);
        Assert.True(scene.Owner.MetadataRegistry.TryGetPcMetadata(300, out var scenePc));
        Assert.Equal("Scene Player", scenePc.Nickname);
        Assert.Equal(401, second.Combatants[300].DamageAmount);
    }

    // The meter keeps its display context while the same players fight (only their numbers change), so its names aren't
    // all looked up again every frame. The flush still says so, and looks them up again if the registry moved since: as a
    // new context did. The details get a new one at the next refresh; a new player gives a new one too.
    [Fact]
    public void DisplayContext_Stays_While_The_Same_Players_Fight()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.AppendSceneEncounter(300, "Scene Player", 400, 3_000, 5_000);
        fixture.ViewModel.RefreshCombatStatsForTesting();
        fixture.FlushFrame();
        var context = fixture.ViewModel.DisplayContext!;
        var raised = 0;
        fixture.ViewModel.PropertyChanged += (_, e) => raised += e.PropertyName == nameof(MainViewModel.DisplayContext) ? 1 : 0;

        fixture.AppendSceneDamage(300, 900_002, 11000010, 500, 6_000, 3);
        fixture.ViewModel.RefreshCombatStatsForTesting();
        fixture.FlushFrame();

        Assert.Same(context, fixture.ViewModel.DisplayContext);
        Assert.Same(context, fixture.ViewModel.CombatantDetails.DisplayContext);
        Assert.Equal(1, raised);
        var fresh = new SceneDisplayContext(SceneIdentityScope.Empty, fixture.MetadataRegistry, fixture.CreateSceneSnapshot(), context.Resources, context.UnknownSceneName);
        foreach (var id in (int[])[300, 900_002, 301])
        {
            Assert.Equal(fresh.ResolvePcClass(id), context.ResolvePcClass(id));
            Assert.Equal(fresh.ResolvePcAnonymousOrdinal(id), context.ResolvePcAnonymousOrdinal(id));
            Assert.Equal(fresh.ResolveEntityName(id), context.ResolveEntityName(id));
        }

        fixture.AppendSceneDamage(300, 900_002, 11000010, 500, 7_000, 4);
        fixture.ViewModel.RefreshCombatStatsForTesting();
        Assert.Same(context, fixture.ViewModel.DisplayContext);
        fixture.MetadataRegistry.UpsertPcMetadata(300, "Scene Player", legionName: "Aether");
        fixture.FlushFrame();
        Assert.Equal(2, raised);
        Assert.NotSame(context, fixture.ViewModel.DisplayContext);
        Assert.Same(context, fixture.ViewModel.CombatantDetails.DisplayContext);

        fixture.AppendSceneNickname(301, "Second Player");
        fixture.AppendSceneDamage(300, 900_002, 11000010, 500, 8_000, 5);
        fixture.ViewModel.RefreshCombatStatsForTesting();
        var beforeNewPlayer = fixture.ViewModel.DisplayContext;
        Assert.NotSame(context, beforeNewPlayer);
        Assert.Same(beforeNewPlayer, fixture.ViewModel.CombatantDetails.DisplayContext);

        var revision = fixture.MetadataRegistry.Revision;
        fixture.AppendSceneDamage(301, 900_002, 11000010, 500, 9_000, 6);
        fixture.ViewModel.RefreshCombatStatsForTesting();
        Assert.Equal(revision, fixture.MetadataRegistry.Revision);
        Assert.NotSame(beforeNewPlayer, fixture.ViewModel.DisplayContext);
        Assert.Equal(CharacterClass.Gladiator, fixture.ViewModel.DisplayContext!.ResolvePcClass(301));
    }

    // An earlier pull in the list below the table is filled again only when something it shows can differ (it stays the
    // same object while it's over): the table's players, the settings it goes by, and the boss's name (a late NPC code).
    [Fact]
    public void Earlier_Pulls_Follow_The_Table_And_The_Settings()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.Settings.CombatantStatisticsScope = CombatantStatisticsScope.Party;
        // With overhealing (off at first) the heal counts until the setting turns it off below.
        fixture.Settings.IncludeOverhealing = true;
        fixture.AppendSceneIdentity(100, "Self", isLocalPlayer: true);
        fixture.AppendSceneIdentity(200, "Mate");
        fixture.AppendScenePlayerGroupMember(100, PlayerGroupMembership.Party(1));
        fixture.AppendScenePlayerGroupMember(100, PlayerGroupMembership.Force(0, 1, 1));
        fixture.AppendScenePlayerGroupMember(200, PlayerGroupMembership.Force(0, 2, 1));
        fixture.AppendSceneBossFocus(900_002, "Scene Boss", 50_000, 50_000, 2_500);
        fixture.AppendSceneDamage(100, 900_002, 11000010, 1_000, 3_000, 1);
        fixture.AppendSceneDamage(200, 900_002, 11000010, 3_000, 3_100, 2);
        fixture.AppendSceneHealing(100, 200, 17000010, 600, 3_150, 3); // no HP update follows: it restores nothing
        fixture.AppendSceneHp(900_002, 46_000, 3_200, 4);
        fixture.AppendSceneHp(900_002, 50_000, 9_000, 5);
        fixture.AppendSceneDamage(100, 900_002, 11000010, 500, 15_000, 6);
        fixture.ViewModel.RefreshCombatStatsForTesting();
        var wipe = Assert.Single(fixture.ViewModel.BossFights);
        Assert.Equal([100], wipe.Rows.Select(static row => row.Id));
        fixture.ViewModel.RefreshCombatStatsForTesting();
        Assert.Equal([100], wipe.Rows.Select(static row => row.Id));

        fixture.AppendScenePlayerGroupMember(200, PlayerGroupMembership.Party(2));
        fixture.ViewModel.RefreshCombatStatsForTesting();
        Assert.Equal([200, 100], wipe.Rows.Select(static row => row.Id));

        fixture.Settings.CombatantSortAscending = true;
        fixture.ViewModel.RefreshCombatStatsForTesting();
        Assert.Equal([100, 200], wipe.Rows.Select(static row => row.Id));

        Assert.False(wipe.HasDpsCheck);
        fixture.Settings.BossTimeLimitMinutes = 10;
        fixture.ViewModel.RefreshCombatStatsForTesting();
        Assert.True(wipe.HasDpsCheck);

        fixture.Settings.CombatantSortMetric = CombatantSortMetric.TotalHealing;
        fixture.ViewModel.RefreshCombatStatsForTesting();
        Assert.Equal([200, 100], wipe.Rows.Select(static row => row.Id));

        Assert.Equal(600, wipe.Rows.Single(static row => row.Id == 100).Healing);
        fixture.Settings.IncludeOverhealing = false;
        fixture.ViewModel.RefreshCombatStatsForTesting();
        Assert.Equal(0, wipe.Rows.Single(static row => row.Id == 100).Healing);

        var name = fixture.ViewModel.DisplayContext!.ResolveNpcCodeName(2_300_261);
        fixture.AppendSceneNpc(900_002, 2_300_261, NpcKind.Boss);
        fixture.ViewModel.RefreshCombatStatsForTesting();
        Assert.Equal(string.Format(fixture.ViewModel.Localization["BossFight_FailedAttempt"], $"1 ({name})", 1), wipe.Title);
    }

    // A language switch (SetLanguage reloads the game data at once) shows at the next refresh, which in the app comes with
    // the render tick before MainViewModel's posted callbacks run (they don't run here): a new context for the meter's and
    // the details' names, and the earlier pulls filled again. A switch between a refresh that kept the context and its
    // flush gives the meter a new one at that flush, as that refresh's new context did.
    [Fact]
    public void A_Language_Switch_Shows_At_The_Next_Refresh_Before_Its_Posts_Run()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.Settings.CombatantStatisticsScope = CombatantStatisticsScope.Party;
        fixture.AppendSceneIdentity(100, "Self", isLocalPlayer: true);
        fixture.AppendSceneIdentity(200, "Mate");
        fixture.AppendScenePlayerGroupMember(100, PlayerGroupMembership.Party(1));
        fixture.AppendScenePlayerGroupMember(100, PlayerGroupMembership.Force(0, 1, 1));
        fixture.AppendScenePlayerGroupMember(200, PlayerGroupMembership.Party(2));
        fixture.AppendScenePlayerGroupMember(200, PlayerGroupMembership.Force(0, 1, 2));
        fixture.AppendSceneBossFocus(900_002, "Scene Boss", 50_000, 50_000, 2_500);
        fixture.AppendSceneDamage(100, 900_002, 11000010, 1_000, 3_000, 1);
        fixture.AppendSceneDamage(200, 900_002, 11000010, 3_000, 3_100, 2);
        fixture.AppendSceneHp(900_002, 46_000, 3_200, 3);
        fixture.AppendSceneHp(900_002, 50_000, 9_000, 4);
        fixture.AppendSceneDamage(100, 900_002, 11000010, 500, 15_000, 5);
        fixture.ViewModel.RefreshCombatStatsForTesting();
        fixture.FlushFrame();
        var wipe = Assert.Single(fixture.ViewModel.BossFights);
        var context = fixture.ViewModel.DisplayContext!;
        Assert.StartsWith("首領 #", wipe.Title);

        fixture.Settings.SelectedLanguage = fixture.Settings.Languages.First(static language => language.Code == LanguageService.English);
        fixture.AppendSceneDamage(100, 900_002, 11000010, 500, 15_500, 6);
        fixture.ViewModel.RefreshCombatStatsForTesting();
        fixture.FlushFrame();

        Assert.StartsWith("Boss #", wipe.Title);
        Assert.EndsWith("HP left", wipe.DetailText);
        Assert.NotSame(context, fixture.ViewModel.DisplayContext);
        Assert.Equal("Unknown Scene", fixture.ViewModel.DisplayContext!.UnknownSceneName);
        Assert.Same(fixture.ViewModel.DisplayContext, fixture.ViewModel.CombatantDetails.DisplayContext);

        context = fixture.ViewModel.DisplayContext;
        fixture.AppendSceneDamage(100, 900_002, 11000010, 500, 16_000, 7);
        fixture.ViewModel.RefreshCombatStatsForTesting();
        fixture.Settings.SelectedLanguage = fixture.Settings.Languages.First(static language => language.Code == LanguageService.TraditionalChinese);
        fixture.FlushFrame();
        Assert.NotSame(context, fixture.ViewModel.DisplayContext);
    }

    // "Update myself on overlay start" (off at first): the player's character is looked up once a session, on the first
    // frame after the game points at them; the character remembered from the last session alone asks nothing, and deleting
    // the snapshots meanwhile doesn't ask again. Off, a character switched to isn't looked up; ticked again, the next frame
    // asks for that one.
    [Fact]
    public void Update_Myself_On_Start_Looks_Each_Character_Up_Once_A_Session()
    {
        var website = new CountingWebsite();
        using var twins = new DigitalTwinService(new HttpClient(website), TimeSpan.Zero);
        var fixture = MainViewModelFixture.Create(twins: twins);
        // No pause before the website's answers (the view model gave the service the settings' 0.7 s).
        twins.RequestGap = TimeSpan.Zero;
        // A snapshot from an earlier session (on server 1301): due a fresh lookup.
        var kept = DigitalTwinBuilderTests.Build();
        twins.Preload([kept]);
        Assert.False(fixture.Settings.UpdateMyselfOnStart);
        fixture.Settings.UpdateMyselfOnStart = true;

        fixture.MetadataRegistry.RememberLocalPlayerIdentity(1301, kept.Name);
        fixture.ViewModel.RefreshCombatStatsForTesting();
        Assert.Equal((DigitalTwinState.Ready, 0), (twins.Get(1301, kept.Name).State, website.Requests));

        fixture.AppendSceneIdentity(101, kept.Name, isLocalPlayer: true, originServerId: 1301);
        fixture.ViewModel.RefreshCombatStatsForTesting();
        Assert.True(SpinWait.SpinUntil(() => twins.Get(1301, kept.Name).State == DigitalTwinState.Failed, TimeSpan.FromSeconds(10)));
        twins.Remove(kept);
        fixture.ViewModel.RefreshCombatStatsForTesting();
        Assert.Equal((DigitalTwinState.None, 1), (twins.Get(1301, kept.Name).State, website.Requests));

        fixture.Settings.UpdateMyselfOnStart = false;
        fixture.AppendSceneIdentity(102, "Alty", isLocalPlayer: true, originServerId: 1301);
        fixture.ViewModel.RefreshCombatStatsForTesting();
        Assert.Equal(DigitalTwinState.None, twins.Get(1301, "Alty").State);
        fixture.Settings.UpdateMyselfOnStart = true;
        fixture.ViewModel.RefreshCombatStatsForTesting();
        Assert.NotEqual(DigitalTwinState.None, twins.Get(1301, "Alty").State);
    }

    // Started after the own-character packet went by, with no character remembered: the player known by their id alone
    // (0x4a36) is the character the first packet naming them says (their own kill message, with their server), kept for the
    // next start.
    [Fact]
    public void The_Player_Known_By_Id_Alone_Is_Remembered_Once_A_Packet_Names_Them()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.AppendSceneIdentity(4507, string.Empty, isLocalPlayer: true);
        fixture.AppendSceneIdentity(4507, "Abcd", originServerId: 1001);

        fixture.ViewModel.RefreshCombatStatsForTesting();

        Assert.Equal((1001, "Abcd"), fixture.Settings.RememberedLocalPlayer);
    }

    // Another character, on another server, while the meter shows a history entry: they're who you are from then on, for the
    // names' servers too, not only once the meter is back on the live view.
    [Fact]
    public void Another_Character_Is_Remembered_While_A_History_Entry_Shows()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.AppendSceneIdentity(4507, "Abcd", isLocalPlayer: true, originServerId: 1001);
        fixture.AppendSceneEncounter(300, "Scene Player", 400, 3_000, 5_000);
        fixture.ViewModel.RefreshCombatStatsForTesting();
        Assert.Equal((1001, "Abcd"), fixture.Settings.RememberedLocalPlayer);
        fixture.ViewModel.ArchiveCurrentEncounterCommand.Execute(null);

        fixture.AppendSceneIdentity(4508, "Efgh", isLocalPlayer: true, originServerId: 1301);
        fixture.ViewModel.RefreshCombatStatsForTesting();

        Assert.True(fixture.ViewModel.IsViewingArchivedEncounter);
        Assert.Equal((1301, "Efgh"), fixture.Settings.RememberedLocalPlayer);
        Assert.Equal(1301, fixture.Settings.PlayerNames.HomeServerId);
    }

    // The pause before each call to the official website comes from the settings: at start, and each new one from then on.
    [Fact]
    public void The_Twin_Lookup_Pause_Follows_The_Setting()
    {
        using var twins = new DigitalTwinService(new HttpClient(new CountingWebsite()), TimeSpan.Zero);
        var fixture = MainViewModelFixture.Create(twins: twins);
        Assert.Equal(TimeSpan.FromSeconds(0.7), twins.RequestGap);

        fixture.Settings.TwinLookupPauseSeconds = 3;
        Assert.Equal(TimeSpan.FromSeconds(3), twins.RequestGap);
    }

    // A history entry's Digital twin tab: the player's Light of Regeneration at the level the game sent in the fight (16,
    // seen), over the website's 13, its hover text naming the fight. "Use last battle's skill levels" is the setting both
    // ways; off, the website's level.
    [Fact]
    public void A_History_Entry_s_Twin_Tab_Shows_The_Skill_Levels_Seen_In_It()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var twins = new DigitalTwinService();
            var fixture = SeenLevelsFixture(twins);
            fixture.ViewModel.RefreshCombatStatsForTesting();
            fixture.ViewModel.ArchiveCurrentEncounterCommand.Execute(null);
            var details = fixture.ViewModel.CombatantDetails;

            fixture.ViewModel.SelectedCombatant = Assert.Single(fixture.ViewModel.Combatants);
            details.IsTwinSelected = true;

            RunUntil(() => Regeneration(details)?.IsSeen == true);
            Assert.Equal("16", Regeneration(details)!.Value);
            var fightEnd = fixture.ViewModel.SelectedEncounterHistory!.Record.ScenePayload.SceneStarted.AddMilliseconds(5_000).ToLocalTime();
            Assert.Contains(fightEnd.ToString("g", System.Globalization.CultureInfo.CurrentCulture), Regeneration(details)!.Tip!.EffectNote);

            fixture.Settings.UseSeenSkillLevels = false;
            Assert.False(details.UseSeenSkillLevels);
            Assert.Equal(("13", false), (Regeneration(details)!.Value, Regeneration(details)!.IsSeen));
            details.UseSeenSkillLevels = true;
            Assert.True(fixture.Settings.UseSeenSkillLevels);
            Assert.Equal("16", Regeneration(details)!.Value);
        });
    }

    // Live, the whole scene reads the levels up to its last blow (19, sent after the boss fell), a boss fight opened from its
    // row up to the fight's (16).
    [Fact]
    public void A_Boss_Fight_s_Twin_Tab_Leaves_Out_The_Skill_Levels_Sent_After_It()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var twins = new DigitalTwinService();
            var fixture = SeenLevelsFixture(twins);
            fixture.AppendSceneBossFocus(900_002, "Scene Boss", 50_000, 50_000, 5_500);
            fixture.AppendSceneDamage(300, 900_002, 11000010, 1_000, 6_000, 3);
            fixture.AppendSceneHp(900_002, 0, 7_000, 4);
            OpenRegeneration(fixture, 300, 9_000, level: 19);
            fixture.AppendSceneDamage(300, 900_003, 11000010, 100, 10_000, 5);
            fixture.ViewModel.RefreshCombatStatsForTesting();
            var details = fixture.ViewModel.CombatantDetails;
            var tableRow = Assert.Single(fixture.ViewModel.Combatants);

            fixture.ViewModel.SelectedCombatant = tableRow;
            details.IsTwinSelected = true;
            RunUntil(() => Regeneration(details)?.Value == "19");

            Assert.True(fixture.ViewModel.CurrentBossFight.IsVisible);
            fixture.ViewModel.SelectCombatantRow(Assert.Single(fixture.ViewModel.CurrentBossFight.Rows));
            Assert.NotNull(details.ScopeText);
            RunUntil(() => Regeneration(details)?.Value == "16");
            Assert.True(Regeneration(details)!.IsSeen);
        });
    }

    // On a battlefield every level reads 20: no seen levels or stigma ranges (Benevolence's 4 would be 20+), the
    // website's stay.
    [Fact]
    public void A_Battlefield_Shows_No_Skill_Levels_Seen()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var twins = new DigitalTwinService();
            var fixture = SeenLevelsFixture(twins, SeenSkillLevels.BattlefieldMapId);
            // A hit with specializations: shown with the levels, so the tab is done once they are.
            fixture.AppendSceneDamage(300, 900_002, 17090350, 100, 4_500, 3);
            fixture.AppendSceneDamage(300, 900_002, 17160040, 100, 4_500, 4);
            fixture.ViewModel.RefreshCombatStatsForTesting();
            var details = fixture.ViewModel.CombatantDetails;

            fixture.ViewModel.SelectedCombatant = Assert.Single(fixture.ViewModel.Combatants);
            details.IsTwinSelected = true;
            RunUntil(() => details.HasTwinSpecializations);

            Assert.Equal(("13", false), (Regeneration(details)!.Value, Regeneration(details)!.IsSeen));
            Assert.Equal(("12", false), (Benevolence(details)!.Value, Benevolence(details)!.IsSeen));
        });
    }

    // While the map isn't known yet (the overlay started inside a battlefield), ten levels that all read 20 are a
    // battlefield's: none shown, nor stigma ranges. Varied ones there are a fight's, as in a dungeon before its first map
    // packet.
    [Theory]
    [InlineData(20, "13", false)]
    [InlineData(17, "20", true)]
    public void A_Map_Not_Known_Yet_Shows_No_Skill_Levels_Seen_Where_They_Read_Like_A_Battlefield(int othersLevel, string value, bool seen)
    {
        AvaloniaTestHost.Run(() =>
        {
            using var twins = new DigitalTwinService();
            var fixture = SeenLevelsFixture(twins);
            OpenRegeneration(fixture, 300, 4_200, level: 20);
            for (var caster = 301; caster < 310; caster++)
                OpenRegeneration(fixture, caster, 4_200, othersLevel);
            fixture.AppendSceneDamage(300, 900_002, 17090350, 100, 4_500, 3);
            fixture.AppendSceneDamage(300, 900_002, 17160040, 100, 4_500, 4);
            fixture.ViewModel.RefreshCombatStatsForTesting();
            var details = fixture.ViewModel.CombatantDetails;

            fixture.ViewModel.SelectedCombatant = Assert.Single(fixture.ViewModel.Combatants);
            details.IsTwinSelected = true;
            RunUntil(() => details.HasTwinSpecializations);

            Assert.Equal((value, seen), (Regeneration(details)!.Value, Regeneration(details)!.IsSeen));
            Assert.Equal(seen ? ("20+", true) : ("12", false), (Benevolence(details)!.Value, Benevolence(details)!.IsSeen));
        });
    }

    // A live boss fight once over (a kill) leaves its players' skill levels in the twin library, once: Healy's Light of
    // Regeneration at 16, from before the last blow (the 19 sent after it isn't the fight's), and Benevolence's range by
    // its 4 on the boss (20+). Neither on a battlefield, by its map or, while the map isn't known yet, by its 20s.
    [Fact]
    public async Task A_Boss_Fight_Once_Over_Leaves_Its_Players_Skill_Levels_In_The_Twin_Library()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"aion2heal-twins-{Guid.NewGuid():N}");
        try
        {
            var library = new DigitalTwinLibrary(folder);
            using var twins = new DigitalTwinService(new HttpClient(new CountingWebsite()), TimeSpan.Zero, library);
            var fixture = KilledWithSeenLevels(twins);
            fixture.ViewModel.RefreshCombatStatsForTesting();
            await fixture.ViewModel.SeenLevelsPending;

            var twin = DigitalTwinBuilderTests.Build();
            var fight = fixture.ViewModel.CreateFightGraphSource().Fights[^1];
            var seen = Assert.Single(library.LoadSeenLevels());
            Assert.Equal((twin.ServerId, twin.Name.ToLowerInvariant()), seen.Key);
            Assert.Equal(new Dictionary<int, int> { [17090000] = 16 }, seen.Value.Levels);
            Assert.Equal(new Dictionary<int, SeenLevelRange> { [17160000] = new(20, null) }, seen.Value.Ranges);
            Assert.Equal(fixture.SceneStarted.AddMilliseconds(fight.Snapshot.EncounterEndTime), seen.Value.At);

            File.Delete(Path.Combine(folder, "seen-levels.txt"));
            fixture.ViewModel.RefreshCombatStatsForTesting();
            await fixture.ViewModel.SeenLevelsPending;
            Assert.Empty(library.LoadSeenLevels());

            var battlefield = KilledWithSeenLevels(twins, SeenSkillLevels.BattlefieldMapId);
            battlefield.ViewModel.RefreshCombatStatsForTesting();
            await battlefield.ViewModel.SeenLevelsPending;
            Assert.Equal(global::Cloris.Aion2Flow.SceneRuntime.Combat.BossFightOutcome.Killed, battlefield.ViewModel.CreateFightGraphSource().Fights[^1].Outcome);
            Assert.Empty(library.LoadSeenLevels());

            // Nor where the map isn't known yet and ten levels read 20, as on a battlefield.
            var unknown = KilledWithSeenLevels(twins);
            for (var caster = 300; caster < 310; caster++)
                OpenRegeneration(unknown, caster, 4_200, 20);
            unknown.ViewModel.RefreshCombatStatsForTesting();
            await unknown.ViewModel.SeenLevelsPending;
            Assert.Empty(library.LoadSeenLevels());
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }

        static MainViewModelFixture KilledWithSeenLevels(DigitalTwinService twins, uint mapId = 0)
        {
            var fixture = SeenLevelsFixture(twins, mapId);
            fixture.AppendSceneBossFocus(900_002, "Scene Boss", 50_000, 50_000, 5_500);
            fixture.AppendSceneDamage(300, 900_002, 11000010, 1_000, 6_000, 3);
            fixture.AppendSceneDamage(300, 900_002, 17160040, 100, 6_500, 4);
            fixture.AppendSceneHp(900_002, 0, 7_000, 5);
            OpenRegeneration(fixture, 300, 9_000, level: 19);
            return fixture;
        }
    }

    // The next pull in boss mode (the capture thread) writes its scene's start before the owner's id changes: a fight seen
    // over just then still goes to the library at its own scene's start. A clock hook lines it up: the frame's refresh
    // leaves an entry for the journal read to apply; in there a reset (the next pull's) starts on another thread and stops
    // at the owner's lock, and its own refresh (an entry for it too) waits until the library holds a line.
    [Fact]
    public async Task A_Boss_Fight_s_Skill_Levels_Keep_Its_Scene_s_Start_While_The_Next_Pull_Starts()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"aion2heal-twins-{Guid.NewGuid():N}");
        try
        {
            var library = new DigitalTwinLibrary(folder);
            using var twins = new DigitalTwinService(new HttpClient(new CountingWebsite()), TimeSpan.Zero, library);
            var fixture = SeenLevelsFixture(twins);
            fixture.AppendSceneBossFocus(900_002, "Scene Boss", 50_000, 50_000, 5_500);
            fixture.AppendSceneDamage(300, 900_002, 11000010, 1_000, 6_000, 3);
            fixture.AppendSceneHp(900_002, 0, 7_000, 4);
            var (started, ui, step, applied) = (fixture.SceneStarted, Environment.CurrentManagedThreadId, 0, fixture.Scene.Journal.NextObservationOrdinal);
            Thread? reset = null;
            fixture.Clock.OnTimestamp = () =>
            {
                // On the refresh's thread, once all is applied: the frame's refresh (step 0), then the journal read's (1).
                if (step < 2 && Environment.CurrentManagedThreadId == ui && fixture.Scene.Owner.AppliedNextObservationOrdinal >= applied)
                {
                    fixture.AppendSceneDamage(300, 900_003, 11000010, 100, 10_000 + step * 1_000, 5 + step);
                    applied = fixture.Scene.Journal.NextObservationOrdinal;
                    if (++step < 2)
                        return;

                    reset = new Thread(() => fixture.Scene.Reset(started.AddMinutes(1)));
                    reset.Start();
                    Assert.True(SpinWait.SpinUntil(() => fixture.SceneStarted != started, TimeSpan.FromSeconds(10)));
                }
                // Then every timestamp read waits for the line, so whoever applies that last entry (the next pull, or the
                // meter first) does so before the id can change.
                else if (step == 2)
                {
                    SpinWait.SpinUntil(() => library.LoadSeenLevels().Count > 0, TimeSpan.FromSeconds(10));
                    step = 3;
                }
            };
            fixture.ViewModel.RefreshCombatStatsForTesting();
            await fixture.ViewModel.SeenLevelsPending;

            Assert.True(reset?.Join(TimeSpan.FromSeconds(10)));
            var end = fixture.ViewModel.CreateFightGraphSource().Fights[^1].Snapshot.EncounterEndTime;
            Assert.Equal(started.AddMilliseconds(end), Assert.Single(library.LoadSeenLevels()).Value.At);
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    // A map change or a reset (the next pull) while the levels are read trims the journal under the read, which would leave
    // the fight's later levels alone (a passive at 12, after a segment of pings) to replace the player's line: none are
    // kept. The test thread holds the journal's lock, which lets it back in, so the refresh and the map change or reset run
    // while the read waits.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_Boss_Fight_s_Skill_Levels_Read_Across_A_Map_Change_Or_Reset_Are_Not_Kept(bool mapChange)
    {
        var folder = Path.Combine(Path.GetTempPath(), $"aion2heal-twins-{Guid.NewGuid():N}");
        try
        {
            var library = new DigitalTwinLibrary(folder);
            using var twins = new DigitalTwinService(new HttpClient(new CountingWebsite()), TimeSpan.Zero, library);
            var fixture = SeenLevelsFixture(twins, 2001);
            for (var i = 0; i < ObservedEventJournal.SegmentCapacity; i++)
                fixture.AppendScenePing(5_000);
            fixture.CreateLiveSink().AppendSkillLevel(SyntheticObservationExtensions.Source(fixture.SceneStartedMilliseconds + 5_200), 300, 177_300_001, 12);
            fixture.AppendSceneBossFocus(900_002, "Scene Boss", 50_000, 50_000, 5_500);
            fixture.AppendSceneDamage(300, 900_002, 11000010, 1_000, 6_000, 3);
            fixture.AppendSceneHp(900_002, 0, 7_000, 4);

            var journal = fixture.Scene.Journal;
            journal.ReadEntries(journal.CreateCursor(journal.FirstObservationOrdinal), 1, _ =>
            {
                fixture.ViewModel.RefreshCombatStatsForTesting();
                if (mapChange)
                    fixture.AppendSceneMap(2002, 0);
                else
                    fixture.Scene.Reset(fixture.SceneStarted.AddMinutes(1));
            });
            await fixture.ViewModel.SeenLevelsPending;

            Assert.Empty(library.LoadSeenLevels());
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    // A stigma that only hits (Benevolence, 12 on the website) is in the range its hits' specializations give, from what
    // the tab shows: live the scene's hits (its 3 on two hits before the boss: 15–19, the website's 12 outside it), a boss
    // fight opened from its row the fight's own (its 2 on the boss: 10–14, the website's 12 inside it).
    [Fact]
    public void A_Stigma_s_Range_Comes_From_The_Hits_The_Twin_Tab_Covers()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var twins = new DigitalTwinService();
            var fixture = SeenLevelsFixture(twins);
            fixture.AppendSceneDamage(300, 900_003, 17160030, 100, 3_500, 3);
            fixture.AppendSceneDamage(300, 900_003, 17160030, 100, 4_500, 4);
            fixture.AppendSceneBossFocus(900_002, "Scene Boss", 50_000, 50_000, 5_500);
            fixture.AppendSceneDamage(300, 900_002, 17160020, 1_000, 6_000, 5);
            fixture.AppendSceneHp(900_002, 0, 7_000, 6);
            fixture.ViewModel.RefreshCombatStatsForTesting();
            var details = fixture.ViewModel.CombatantDetails;

            fixture.ViewModel.SelectedCombatant = Assert.Single(fixture.ViewModel.Combatants);
            details.IsTwinSelected = true;
            RunUntil(() => Benevolence(details)?.Value == "15–19");
            Assert.True(Benevolence(details)!.IsSeen);

            fixture.ViewModel.SelectCombatantRow(Assert.Single(fixture.ViewModel.CurrentBossFight.Rows));
            RunUntil(() => Benevolence(details)?.Value == "12");
            Assert.Equal((string.Format(System.Globalization.CultureInfo.CurrentCulture, fixture.ViewModel.Localization["Twin_SeenRange"], "10–14"), true),
                (Benevolence(details)!.Detail, Benevolence(details)!.IsSeen));
        });
    }

    // A boss fight once over leaves its players' stigma ranges in the twin library beside their levels, from the fight's
    // own hits: Healy's Benevolence by its 2 on the boss (10–14; its 3 before the pull doesn't count), and Stabby, whom
    // the fight gave no level for, with their stigma's 3 (15–19).
    [Fact]
    public async Task A_Boss_Fight_Once_Over_Leaves_Its_Players_Stigma_Ranges_In_The_Twin_Library()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"aion2heal-twins-{Guid.NewGuid():N}");
        try
        {
            var library = new DigitalTwinLibrary(folder);
            using var twins = new DigitalTwinService(new HttpClient(new CountingWebsite()), TimeSpan.Zero, library);
            var fixture = SeenLevelsFixture(twins);
            var twin = DigitalTwinBuilderTests.Build();
            fixture.AppendSceneIdentity(301, "Stabby", originServerId: twin.ServerId);
            fixture.AppendSceneDamage(300, 900_003, 17160030, 100, 3_500, 3);
            fixture.AppendSceneBossFocus(900_002, "Scene Boss", 50_000, 50_000, 5_500);
            fixture.AppendSceneDamage(301, 900_002, 11390030, 1_000, 5_800, 4);
            fixture.AppendSceneDamage(300, 900_002, 17160020, 1_000, 6_000, 5);
            fixture.AppendSceneHp(900_002, 0, 7_000, 6);

            fixture.ViewModel.RefreshCombatStatsForTesting();
            await fixture.ViewModel.SeenLevelsPending;

            var seen = library.LoadSeenLevels();
            Assert.Equal([(twin.ServerId, "healy"), (twin.ServerId, "stabby")], seen.Keys.Order());
            Assert.Equal(new Dictionary<int, int> { [17090000] = 16 }, seen[(twin.ServerId, "healy")].Levels);
            Assert.Equal(new Dictionary<int, SeenLevelRange> { [17160000] = new(10, 14) }, seen[(twin.ServerId, "healy")].Ranges);
            Assert.Empty(seen[(twin.ServerId, "stabby")].Levels);
            Assert.Equal(new Dictionary<int, SeenLevelRange> { [11390000] = new(15, 19) }, seen[(twin.ServerId, "stabby")].Ranges);
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    // The details' Time alive counts over what they cover: live the whole scene (a hit at 2 s before the pull), then the
    // boss fight opened from its row, its 10 s from the first blow to the last, of which the player lay dead 2 s.
    [Fact]
    public void Details_Of_A_Boss_Fight_Show_Time_Alive()
    {
        AvaloniaTestHost.Run(() =>
        {
            var fixture = MainViewModelFixture.Create();
            fixture.AppendSceneIdentity(300, "Abcd");
            fixture.AppendSceneDamage(300, 900_003, 11000010, 100, 2_000, 1);
            fixture.AppendSceneBossFocus(900_002, "Scene Boss", 50_000, 50_000, 5_500);
            fixture.AppendSceneDamage(300, 900_002, 11000010, 1_000, 6_000, 2);
            fixture.AppendSceneHp(300, 0, 8_000, 3);
            fixture.AppendSceneHp(300, 900, 10_000, 4);
            fixture.AppendSceneDamage(300, 900_002, 11000010, 1_000, 16_000, 5);
            fixture.AppendSceneHp(900_002, 0, 16_500, 6);
            fixture.ViewModel.RefreshCombatStatsForTesting();
            var details = fixture.ViewModel.CombatantDetails;

            fixture.ViewModel.SelectedCombatant = Assert.Single(fixture.ViewModel.Combatants);
            var scene = (long)fixture.ViewModel.EncounterDuration.TotalMilliseconds;
            RunUntil(() => details.TimeAliveText == TimeAliveText(fixture, scene - 2_000, scene));

            Assert.True(fixture.ViewModel.CurrentBossFight.IsVisible);
            fixture.ViewModel.SelectCombatantRow(Assert.Single(fixture.ViewModel.CurrentBossFight.Rows));
            Assert.NotNull(details.ScopeText);
            RunUntil(() => details.TimeAliveText == TimeAliveText(fixture, 8_000, 10_000));
        });
    }

    // A history entry's details read Time alive from the entry's own journal: dead from 5 s to 9 s of it.
    [Fact]
    public void A_History_Entry_s_Details_Show_Time_Alive_From_Its_Journal()
    {
        AvaloniaTestHost.Run(() =>
        {
            var fixture = MainViewModelFixture.Create();
            fixture.AppendSceneEncounter(300, "Abcd", 400, 3_000, 13_000);
            fixture.AppendSceneHp(300, 0, 5_000, 3);
            fixture.AppendSceneHp(300, 1_000, 9_000, 4);
            fixture.ViewModel.RefreshCombatStatsForTesting();
            fixture.ViewModel.ArchiveCurrentEncounterCommand.Execute(null);
            var entry = fixture.ViewModel.SelectedEncounterHistory!.Record.ScenePayload.Snapshot;
            var details = fixture.ViewModel.CombatantDetails;

            fixture.ViewModel.SelectedCombatant = Assert.Single(fixture.ViewModel.Combatants);

            RunUntil(() => details.TimeAliveText == TimeAliveText(fixture, entry.EncounterTime - 4_000, entry.EncounterTime));
        });
    }

    // Open details in own frame: a frame opened on a history entry keeps that entry's details, named in its title line, when
    // the meter goes live and then shows another entry.
    [Fact]
    public void A_Popped_Out_Detail_Stays_On_Its_History_Entry_When_The_Meter_Switches()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.AppendSceneEncounter(300, "Abcd", 400, 3_000, 5_000);
        fixture.ViewModel.RefreshCombatStatsForTesting();
        fixture.ViewModel.ArchiveCurrentEncounterCommand.Execute(null);
        var first = fixture.ViewModel.SelectedEncounterHistory!;
        var title = $"{first.Title} · {first.ArchivedAtText}";

        var frame = fixture.ViewModel.OpenDetailsPopOut(Assert.Single(fixture.ViewModel.Combatants));

        Assert.Same(first.Record, frame.Record);
        Assert.Equal(300, frame.View.SelectedCombatantId);
        Assert.Equal(title, frame.View.FrameTitle);
        Assert.Equal(400, frame.View.OutgoingDamage.Total);

        fixture.ViewModel.ReturnToLiveCommand.Execute(null);
        fixture.AppendSceneEncounter(300, "Abcd", 900, 6_000, 8_000);
        fixture.ViewModel.RefreshCombatStatsForTesting();
        fixture.ViewModel.ArchiveCurrentEncounterCommand.Execute(null);
        Assert.NotSame(first.Record, fixture.ViewModel.SelectedEncounterHistory!.Record);
        fixture.ViewModel.RefreshDetailsPopOuts(force: true);

        Assert.Same(first.Record, frame.Record);
        Assert.Equal(300, frame.View.SelectedCombatantId);
        Assert.Equal(title, frame.View.FrameTitle);
        Assert.Equal(400, frame.View.OutgoingDamage.Total);
    }

    // A frame opens for what the meter showed at the right-click (DetailsTargetOf): taken on a history entry, that entry even
    // though the meter went live before the menu's entry was picked; and right after going live, before the scene's next
    // refresh, a row's frame is the live scene's, not the entry's left.
    [Fact]
    public void A_Popped_Out_Detail_Opens_For_What_The_Meter_Showed_At_The_Right_Click()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.AppendSceneEncounter(300, "Abcd", 400, 3_000, 5_000);
        fixture.ViewModel.RefreshCombatStatsForTesting();
        fixture.ViewModel.ArchiveCurrentEncounterCommand.Execute(null);
        var entry = fixture.ViewModel.SelectedEncounterHistory!;
        fixture.AppendSceneEncounter(300, "Abcd", 900, 6_000, 8_000);
        fixture.ViewModel.RefreshCombatStatsForTesting();
        var target = fixture.ViewModel.DetailsTargetOf(Assert.Single(fixture.ViewModel.Combatants));

        fixture.ViewModel.ReturnToLiveCommand.Execute(null);
        var live = fixture.ViewModel.OpenDetailsPopOut(Assert.Single(fixture.ViewModel.Combatants));
        var picked = fixture.ViewModel.OpenDetailsPopOut(target);

        Assert.Null(live.Record);
        Assert.Equal(fixture.ViewModel.Localization["Action_Live"], live.View.FrameTitle);
        Assert.Equal(900, live.View.OutgoingDamage.Total);
        Assert.Same(entry.Record, picked.Record);
        Assert.Equal($"{entry.Title} · {entry.ArchivedAtText}", picked.View.FrameTitle);
        Assert.Equal(400, picked.View.OutgoingDamage.Total);
    }

    // A frame of the live scene keeps up with it (built anew at most every 500 ms as it changes); once the scene is archived
    // it shows the history entry made from it, named so in its title line.
    [Fact]
    public void A_Popped_Out_Live_Detail_Follows_The_Scene_Then_Its_History_Entry()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.AppendSceneEncounter(300, "Abcd", 400, 3_000, 5_000);
        fixture.ViewModel.RefreshCombatStatsForTesting();

        var frame = fixture.ViewModel.OpenDetailsPopOut(Assert.Single(fixture.ViewModel.Combatants));

        Assert.Null(frame.Record);
        Assert.Equal(fixture.ViewModel.Localization["Action_Live"], frame.View.FrameTitle);
        Assert.Equal(400, frame.View.OutgoingDamage.Total);

        fixture.AppendSceneDamage(300, 900_002, 11000010, 600, 6_000, 3);
        // As if half a second went by since it was built.
        frame.BuiltAt -= 500;
        fixture.ViewModel.RefreshCombatStatsForTesting();
        Assert.Equal(1_000, frame.View.OutgoingDamage.Total);

        fixture.ViewModel.ArchiveCurrentEncounterCommand.Execute(null);
        var entry = fixture.ViewModel.SelectedEncounterHistory!;
        fixture.ViewModel.RefreshCombatStatsForTesting();

        Assert.Same(entry.Record, frame.Record);
        Assert.Equal($"{entry.Title} · {entry.ArchivedAtText}", frame.View.FrameTitle);
        Assert.Equal(1_000, frame.View.OutgoingDamage.Total);
    }

    // A frame opened from a boss fight section's row covers that fight alone (its hits from the first blow on the boss to
    // the last, not the hit before the pull), named in its head as the section names it, whatever the meter selects next.
    [Fact]
    public void A_Popped_Out_Boss_Fight_Detail_Keeps_Its_Fight()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.AppendSceneIdentity(300, "Abcd");
        fixture.AppendSceneDamage(300, 900_003, 11000010, 100, 2_000, 1);
        fixture.AppendSceneBossFocus(900_002, "Scene Boss", 50_000, 50_000, 5_500);
        fixture.AppendSceneDamage(300, 900_002, 11000010, 1_000, 6_000, 2);
        fixture.AppendSceneDamage(300, 900_002, 11000010, 1_000, 16_000, 3);
        fixture.ViewModel.RefreshCombatStatsForTesting();
        Assert.True(fixture.ViewModel.CurrentBossFight.IsVisible);
        var fightRow = Assert.Single(fixture.ViewModel.CurrentBossFight.Rows);

        var frame = fixture.ViewModel.OpenDetailsPopOut(fightRow);

        Assert.Equal(fixture.ViewModel.CurrentBossFight.Title, frame.View.ScopeText);
        Assert.Equal(2_000, frame.View.OutgoingDamage.Total);

        fixture.ViewModel.SelectedCombatant = Assert.Single(fixture.ViewModel.Combatants);
        fixture.ViewModel.SelectCombatantRow(fightRow);
        fixture.ViewModel.SelectedCombatant = null;
        fixture.ViewModel.RefreshDetailsPopOuts(force: true);

        Assert.Equal(fixture.ViewModel.CurrentBossFight.Title, frame.View.ScopeText);
        Assert.Equal(2_000, frame.View.OutgoingDamage.Total);
    }

    // Two frames, two players: each shows its own. Closing one lets it go (gone from the list, its player 0, not built again)
    // while the other keeps up with the scene.
    [Fact]
    public void Popped_Out_Details_Are_Independent_And_Close_Alone()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.AppendSceneIdentity(300, "Abcd");
        fixture.AppendSceneIdentity(301, "Efgh");
        fixture.AppendSceneDamage(300, 900_002, 11000010, 400, 3_000, 1);
        fixture.AppendSceneDamage(301, 900_002, 11000010, 600, 4_000, 2);
        fixture.ViewModel.RefreshCombatStatsForTesting();

        var first = fixture.ViewModel.OpenDetailsPopOut(fixture.ViewModel.Combatants.Single(static row => row.Id == 300));
        var second = fixture.ViewModel.OpenDetailsPopOut(fixture.ViewModel.Combatants.Single(static row => row.Id == 301));

        Assert.Equal([first, second], fixture.ViewModel.DetailsPopOuts);
        Assert.Equal(400, first.View.OutgoingDamage.Total);
        Assert.Equal(600, second.View.OutgoingDamage.Total);

        fixture.ViewModel.CloseDetailsPopOut(first);
        fixture.AppendSceneDamage(300, 900_002, 11000010, 200, 5_000, 3);
        fixture.AppendSceneDamage(301, 900_002, 11000010, 500, 5_500, 4);
        (first.BuiltAt, second.BuiltAt) = (first.BuiltAt - 500, second.BuiltAt - 500);
        fixture.ViewModel.RefreshCombatStatsForTesting();

        Assert.Equal([second], fixture.ViewModel.DetailsPopOuts);
        Assert.Equal(0, first.CombatantId);
        Assert.Equal(400, first.View.OutgoingDamage.Total);
        Assert.Equal(1_100, second.View.OutgoingDamage.Total);
    }

    // The same row again gives the frame open for it; another player, or the same player's row of a boss fight section,
    // another frame.
    [Fact]
    public void Popping_Out_The_Same_Row_Twice_Gives_The_Same_Frame()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.AppendSceneIdentity(300, "Abcd");
        fixture.AppendSceneIdentity(301, "Efgh");
        fixture.AppendSceneBossFocus(900_002, "Scene Boss", 50_000, 50_000, 2_500);
        fixture.AppendSceneDamage(300, 900_002, 11000010, 400, 3_000, 1);
        fixture.AppendSceneDamage(301, 900_002, 11000010, 600, 4_000, 2);
        fixture.ViewModel.RefreshCombatStatsForTesting();
        var abcd = fixture.ViewModel.Combatants.Single(static row => row.Id == 300);

        var frame = fixture.ViewModel.OpenDetailsPopOut(abcd);

        Assert.Same(frame, fixture.ViewModel.OpenDetailsPopOut(abcd));
        Assert.NotSame(frame, fixture.ViewModel.OpenDetailsPopOut(fixture.ViewModel.Combatants.Single(static row => row.Id == 301)));
        Assert.True(fixture.ViewModel.CurrentBossFight.IsVisible);
        var fightRow = fixture.ViewModel.CurrentBossFight.Rows.Single(static row => row.Id == 300);
        var fight = fixture.ViewModel.OpenDetailsPopOut(fightRow);
        Assert.NotSame(frame, fight);
        Assert.Same(fight, fixture.ViewModel.OpenDetailsPopOut(fightRow));
        Assert.Equal(3, fixture.ViewModel.DetailsPopOuts.Count);
    }

    // A frame is the details of its own: the meter's selection and the flyout's details stay as they were, and closing the
    // flyout (MainWindow.FlyoutClosed) leaves the frame alone.
    [Fact]
    public void Popping_Out_Leaves_The_Selection_And_The_Flyout_Alone()
    {
        var fixture = MainViewModelFixture.Create();
        fixture.AppendSceneIdentity(300, "Abcd");
        fixture.AppendSceneIdentity(301, "Efgh");
        fixture.AppendSceneDamage(300, 900_002, 11000010, 400, 3_000, 1);
        fixture.AppendSceneDamage(301, 900_002, 11000010, 600, 4_000, 2);
        fixture.ViewModel.RefreshCombatStatsForTesting();
        var efgh = fixture.ViewModel.Combatants.Single(static row => row.Id == 301);
        fixture.ViewModel.SelectCombatantRow(efgh);

        var frame = fixture.ViewModel.OpenDetailsPopOut(fixture.ViewModel.Combatants.Single(static row => row.Id == 300));

        Assert.Same(efgh, fixture.ViewModel.SelectedCombatant);
        Assert.NotSame(fixture.ViewModel.CombatantDetails, frame.View);
        Assert.Equal(301, fixture.ViewModel.CombatantDetails.SelectedCombatantId);
        Assert.Equal(600, fixture.ViewModel.CombatantDetails.OutgoingDamage.Total);
        Assert.Equal(300, frame.View.SelectedCombatantId);
        Assert.Equal(400, frame.View.OutgoingDamage.Total);

        fixture.ViewModel.SelectCombatantCommand.Execute(null);
        fixture.ViewModel.RefreshCombatStatsForTesting();

        Assert.Equal(0, fixture.ViewModel.CombatantDetails.SelectedCombatantId);
        Assert.Same(frame, Assert.Single(fixture.ViewModel.DetailsPopOuts));
        Assert.Equal(300, frame.View.SelectedCombatantId);
        Assert.Equal(400, frame.View.OutgoingDamage.Total);
    }

    // A frame's Buffs tab works out its own player's uptime off the UI thread, as the flyout's does for whoever it shows: Abcd's
    // buff on them in the frame while the flyout shows Efgh without one, the same numbers once the flyout shows Abcd too.
    [Fact]
    public void A_Popped_Out_Detail_s_Buffs_Tab_Works_Out_Its_Own_Uptime()
    {
        AvaloniaTestHost.Run(() =>
        {
            var fixture = MainViewModelFixture.Create();
            fixture.AppendSceneIdentity(300, "Abcd");
            fixture.AppendSceneIdentity(301, "Efgh");
            fixture.AppendSceneDamage(300, 900_002, 11000010, 400, 3_000, 1);
            fixture.AppendSceneDamage(301, 900_002, 11000010, 600, 3_000, 2);
            // Abcd's own buff on them for 5 s (0x2A38: the target, then the time it runs, its caster and its effect).
            fixture.CreateLiveSink().RegisterObservation2A38(new PacketObservationSource(fixture.SceneStartedMilliseconds + 5_000, 0, 0x2A38, 0, 0, default),
                300, 1, 19, 1, 0, 5_000, 0, 0, 0, 300, 1, ResourceEffectRef.FromRaw(99_900_010), 0, 0, 0);
            fixture.AppendSceneDamage(300, 900_002, 11000010, 400, 13_000, 3);
            fixture.AppendSceneDamage(301, 900_002, 11000010, 600, 13_000, 4);
            fixture.ViewModel.RefreshCombatStatsForTesting();
            var details = fixture.ViewModel.CombatantDetails;
            fixture.ViewModel.SelectedCombatant = fixture.ViewModel.Combatants.Single(static row => row.Id == 301);
            details.IsBuffsSelected = true;

            var frame = fixture.ViewModel.OpenDetailsPopOut(fixture.ViewModel.Combatants.Single(static row => row.Id == 300));
            frame.View.IsBuffsSelected = true;

            RunUntil(() => frame.View.HasBuffsOnPlayer && details.HasNoBuffs);
            var buff = Assert.Single(frame.View.BuffsOnPlayer);
            Assert.Equal(300, buff.CasterId);
            Assert.True(buff.UptimeValue is > 0 and < 1, $"{buff.UptimeValue}");

            fixture.ViewModel.SelectedCombatant = fixture.ViewModel.Combatants.Single(static row => row.Id == 300);
            RunUntil(() => details.HasBuffsOnPlayer);
            Assert.Equal((buff.CasterId, buff.UptimeValue), (Assert.Single(details.BuffsOnPlayer).CasterId, details.BuffsOnPlayer[0].UptimeValue));
        });
    }

    // Time alive as the details write it (CombatantDetailsFlyoutViewModel.ShowTimeAlive).
    private static string TimeAliveText(MainViewModelFixture fixture, long alive, long total) =>
        string.Format(System.Globalization.CultureInfo.CurrentCulture, fixture.ViewModel.Localization["Detail_TimeAliveValue"],
            Math.Round(alive / 1000d, MidpointRounding.AwayFromZero), (double)alive / total);

    // A player with a twin (Healy, Light of Regeneration at 13 and the stigma Benevolence at 12 on the website) who hits
    // at 3 s and 5 s and casts Light of Regeneration at level 16 at 4 s; the scene on a map of its own when given.
    private static MainViewModelFixture SeenLevelsFixture(DigitalTwinService twins, uint mapId = 0)
    {
        var twin = DigitalTwinBuilderTests.Build() with
        {
            Skills = [new TwinSkill(17090000, "Light of Regeneration", 13, "Active", true), new TwinSkill(17160000, "Benevolence", 12, "Dp", true)],
        };
        twins.Preload([twin]);
        var fixture = MainViewModelFixture.Create(twins: twins);
        if (mapId != 0)
            fixture.AppendSceneMap(mapId, 0);
        fixture.AppendSceneEncounter(300, twin.Name, 400, 3_000, 5_000);
        fixture.AppendSceneIdentity(300, twin.Name, originServerId: twin.ServerId);
        OpenRegeneration(fixture, 300, 4_000, level: 16);
        return fixture;
    }

    // Light of Regeneration's heal over time on the player, by the player at a level (0x2A38: the caster, then the level).
    private static void OpenRegeneration(MainViewModelFixture fixture, int playerId, long timestamp, int level) =>
        fixture.CreateLiveSink().RegisterObservation2A38(new PacketObservationSource(fixture.SceneStartedMilliseconds + timestamp, 0, 0x2A38, 0, 0, default),
            playerId, 1, 19, (int)(timestamp / 1_000), 170_903_501, 0, 0, 0, 0, playerId, level, default, 0, 0, 0);

    private static DigitalTwinRowViewModel? Regeneration(CombatantDetailsFlyoutViewModel details) => details.TwinSheet?.Skills[0].Rows[0];

    private static DigitalTwinRowViewModel? Benevolence(CombatantDetailsFlyoutViewModel details) =>
        details.TwinSheet?.Skills.SelectMany(static group => group.Rows).SingleOrDefault(static row => row.Label == "Benevolence");

    private static void RunUntil(Func<bool> done)
    {
        var until = DateTime.UtcNow.AddSeconds(10);
        while (!done() && DateTime.UtcNow < until)
        {
            Dispatcher.UIThread.RunJobs();
            Thread.Sleep(10);
        }

        Assert.True(done());
    }

    // The website as far as a lookup's first request: it knows nobody, so each lookup fails there.
    private sealed class CountingWebsite : HttpMessageHandler
    {
        private int _requests;

        public int Requests => Volatile.Read(ref _requests);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _requests);
            return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.NotFound));
        }
    }

    internal sealed class MainViewModelFixture
    {
        // The test run's settings files, in a folder of the run's own that goes when the run ends (a file per test used to
        // stay in %TEMP% for good).
        private static readonly string SettingsFolder = CreateSettingsFolder();

        private readonly WinDivertCaptureService _captureService;
        private readonly UiFrameBatchService _frameBatch;

        internal static string NewSettingsPath() => Path.Combine(SettingsFolder, $"{Guid.NewGuid():N}.json");

        private static string CreateSettingsFolder()
        {
            var folder = Path.Combine(Path.GetTempPath(), $"aion2flow-test-{Environment.ProcessId}");
            AppDomain.CurrentDomain.ProcessExit += (_, _) =>
            {
                try
                {
                    Directory.Delete(folder, recursive: true);
                }
                catch (IOException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }
            };
            return folder;
        }

        private MainViewModelFixture(MainViewModel viewModel, WinDivertCaptureService captureService, EncounterArchiveService archive, UiFrameBatchService frameBatch, SceneClock clock)
        {
            ViewModel = viewModel;
            _captureService = captureService;
            Archive = archive;
            _frameBatch = frameBatch;
            Clock = clock;
        }

        public MainViewModel ViewModel { get; }
        // The scene's and the capture's clock: it stands still unless a test moves it, so times go by the entries alone.
        public SceneClock Clock { get; }
        public SettingsFlyoutViewModel Settings => ViewModel.SettingsFlyout;
        public EncounterArchiveService Archive { get; }
        public RuntimeMetadataRegistry MetadataRegistry => _captureService.Scene.Owner.MetadataRegistry;
        public ProjectionCacheStats ProjectionCacheStats => _captureService.Scene.Owner.ProjectionCacheStats;
        public BossSceneState BossState => _captureService.Scene.BossState;
        public Guid SceneId => _captureService.Scene.SessionId;
        public long SceneStartedMilliseconds => _captureService.Scene.SessionStarted.ToUnixTimeMilliseconds();
        public DateTimeOffset SceneStarted => _captureService.Scene.SessionStarted;
        public SceneLiveReadModel Scene => _captureService.Scene;

        public static MainViewModelFixture Create(SceneKind sceneKind = SceneKind.Standard, DigitalTwinService? twins = null, PlayerHistoryRecorder? history = null)
        {
            CombatResourceTestFixture.SetResources(BuildSkillMap(), ResourceCatalog.Load(ResourceLanguage.English).NpcCatalog);
            var settingsPath = MainViewModelFixture.NewSettingsPath();
            var settings = new SettingsService(settingsPath);
            settings.Update(s => s.SceneKind = sceneKind);
            var language = new LanguageService();
            language.SetLanguage(LanguageService.TraditionalChinese);
            var localization = new LocalizationService(language);
            var resources = new GameResourceService(language);
            var archive = new EncounterArchiveService();
            var ports = new ProcessPortDiscoveryService();
            var clock = new SceneClock(DateTimeOffset.Now);
            var capture = new WinDivertCaptureService(ports, clock);
            capture.Scene.Reset(clock.Now);
            var frameBatch = new UiFrameBatchService();
            var details = new CombatantDetailsFlyoutViewModel(localization, frameBatch);
            var playerNameDisplay = new PlayerNameDisplayService(settings, localization);
            var uiScale = new UiScaleService(settings);
            var settingsViewModel = new SettingsFlyoutViewModel(localization, language, settings, playerNameDisplay, uiScale, new AppUpdateService(), new ProcessForegroundWatcher(), new GlobalHotkeyService());
            var viewModel = new MainViewModel(capture, ports, language, resources, archive, details, localization, settingsViewModel, frameBatch, twins, playerHistory: history);
            return new MainViewModelFixture(viewModel, capture, archive, frameBatch, clock);
        }

        // Now moves the timestamp (the monotonic clock, which the capture clock runs on) with it; WallClockStep sets the
        // wall clock apart from both, as a time sync does.
        internal sealed class SceneClock(DateTimeOffset now) : TestTimeProvider
        {
            public DateTimeOffset Now { get; set; } = now;

            public TimeSpan WallClockStep { get; set; }

            // Called on each timestamp read, on the reading thread: a test's way in while the scene holds its locks.
            public Action? OnTimestamp { get; set; }

            public override DateTimeOffset GetUtcNow() => Now + WallClockStep;

            public override long GetTimestamp()
            {
                OnTimestamp?.Invoke();
                return Now.UtcTicks;
            }
        }

        public void AppendSceneEncounter(int playerId, string name, int damage, long start, long end) => MainViewModelCombatantFilterTests.AppendSceneEncounter(_captureService.Scene, playerId, name, damage, start, end);

        public void AppendSceneNickname(int playerId, string name) => MainViewModelCombatantFilterTests.AppendSceneNickname(_captureService.Scene, playerId, name);

        public void AppendSceneIdentity(int playerId, string name, bool isLocalPlayer = false, int? originServerId = null, CharacterClass? characterClass = null) =>
            MainViewModelCombatantFilterTests.AppendSceneIdentity(_captureService.Scene, playerId, name, isLocalPlayer, originServerId, characterClass);

        public void AppendScenePlayerGroupMember(int playerId, PlayerGroupMembership membership) => MainViewModelCombatantFilterTests.AppendScenePlayerGroupMember(_captureService.Scene, playerId, membership);

        public IRuntimeObservationSink CreateLiveSink() => SceneSinkFactory.CreateForLive(_captureService.Scene)();

        public void AppendScenePing(long timestamp) => CreateLiveSink().AppendPing(SyntheticObservationExtensions.Source(SceneStartedMilliseconds + timestamp), 9);

        public SceneCombatSnapshot CreateSceneSnapshot() => _captureService.Scene.Owner.CreateSnapshot();

        public long CopyGroupFrameTo(List<GroupFrameAura> auras) => _captureService.Scene.CopyGroupFrameTo([], auras);

        public void AppendSceneDamage(int sourceId, int targetId, int skillCode, int damage, long timestamp, long flushId) => MainViewModelCombatantFilterTests.AppendSceneDamage(_captureService.Scene, sourceId, targetId, skillCode, damage, timestamp, flushId);

        public void AppendSceneHealing(int sourceId, int targetId, int skillCode, int healing, long timestamp, long flushId) => MainViewModelCombatantFilterTests.AppendSceneDamage(_captureService.Scene, sourceId, targetId, skillCode, healing, timestamp, flushId, CombatResourceKind.Health);

        public void AppendSceneHp(int entityId, long hp, long timestamp, long flushId) => MainViewModelCombatantFilterTests.AppendSceneHp(_captureService.Scene, entityId, hp, timestamp, flushId);

        public void AppendSceneGroupStatus(int entityId, long hp, long maxHp, long timestamp, long flushId) => MainViewModelCombatantFilterTests.AppendSceneGroupStatus(_captureService.Scene, entityId, hp, maxHp, timestamp, flushId);

        public void AppendSceneNpc(int instanceId, int npcCode, NpcKind kind) => MainViewModelCombatantFilterTests.AppendSceneNpc(_captureService.Scene, instanceId, npcCode, kind);

        public void AppendSceneBossFocus(int instanceId, string name, int hp, int maxHp, long timestamp) => MainViewModelCombatantFilterTests.AppendSceneBossFocus(_captureService.Scene, instanceId, name, hp, maxHp, timestamp);

        public void AppendSceneBossFocus(int instanceId, int npcCode, NpcKind kind, int hp, int maxHp, long timestamp) => MainViewModelCombatantFilterTests.AppendSceneBossFocus(_captureService.Scene, instanceId, npcCode, kind, hp, maxHp, timestamp);

        public void AppendSceneBossFocusUnknownHp(int instanceId, string name, long timestamp) => MainViewModelCombatantFilterTests.AppendSceneBossFocusUnknownHp(_captureService.Scene, instanceId, name, timestamp);

        public void AppendSceneMap(uint mapId, uint instanceId) => MainViewModelCombatantFilterTests.AppendSceneMap(_captureService.Scene, mapId, instanceId, Clock.Now.ToUnixTimeMilliseconds());

        public void ExpireBossFocusData() => _captureService.Scene.Owner.BossFocus.GetObservedBosses(long.MaxValue, SceneReadModelOwner.BossFocusVisibilityTimeoutMilliseconds);

        public void ExpireBossFocusDataAt(long nowMilliseconds) => _captureService.Scene.Owner.BossFocus.GetObservedBosses(nowMilliseconds, SceneReadModelOwner.BossFocusVisibilityTimeoutMilliseconds);

        public void FlushFrame() => _frameBatch.FlushFrame();
    }

    private static void AppendSceneEncounter(SceneLiveReadModel scene, int playerId, string name, int damage, long start, long end)
    {
        var sink = new JournalingRuntimeObservationSink(scene.Journal, scene.Clock, () => scene.SessionId, scene.NextFlushId);
        var origin = scene.SessionStarted.ToUnixTimeMilliseconds();
        sink.AppendNickname(playerId, name);
        AppendDamage(sink, playerId, 900_002, 11000010, damage / 2, origin + start, 1);
        AppendDamage(sink, playerId, 900_002, 11000010, damage - damage / 2, origin + end, 2);
        sink.CompleteFlush(1);
        sink.CompleteFlush(2);
    }

    private static void AppendSceneNickname(SceneLiveReadModel scene, int playerId, string name)
        => AppendSceneIdentity(scene, playerId, name);

    private static void AppendSceneIdentity(SceneLiveReadModel scene, int playerId, string name, bool isLocalPlayer = false, int? originServerId = null,
        CharacterClass? characterClass = null)
    {
        var sink = new JournalingRuntimeObservationSink(scene.Journal, scene.Clock, () => scene.SessionId, scene.NextFlushId);
        sink.AppendNickname(playerId, name, characterClass: characterClass, isLocalPlayer: isLocalPlayer, originServerId: originServerId);
    }

    private static void AppendScenePlayerGroupMember(SceneLiveReadModel scene, int playerId, PlayerGroupMembership membership)
    {
        var sink = new JournalingRuntimeObservationSink(scene.Journal, scene.Clock, () => scene.SessionId, scene.NextFlushId);
        var source = SyntheticObservationExtensions.Source();
        sink.AppendPlayerGroupMember(in source, playerId, in membership);
    }

    private static void AppendLiveBattle(IRuntimeObservationSink sink, long sceneStartedMilliseconds, int playerId, string name, int damage, long start, long end, long firstFlushId)
    {
        sink.AppendNickname(playerId, name);
        AppendDamage(sink, playerId, 900_002, 11000010, damage / 2, sceneStartedMilliseconds + start, firstFlushId);
        AppendDamage(sink, playerId, 900_002, 11000010, damage - damage / 2, sceneStartedMilliseconds + end, firstFlushId + 1);
        sink.CompleteFlush(firstFlushId);
        sink.CompleteFlush(firstFlushId + 1);
    }

    private static void AppendSceneNpc(SceneLiveReadModel scene, int instanceId, int npcCode, NpcKind kind)
    {
        var sink = new JournalingRuntimeObservationSink(scene.Journal, scene.Clock, () => scene.SessionId, scene.NextFlushId);
        sink.AppendNpcCode(instanceId, npcCode);
        sink.AppendNpcKind(instanceId, kind);
    }

    private static void AppendSceneBossFocus(SceneLiveReadModel scene, int instanceId, string name, int hp, int maxHp, long timestamp)
    {
        var sink = new JournalingRuntimeObservationSink(scene.Journal, scene.Clock, () => scene.SessionId, scene.NextFlushId);
        var origin = scene.SessionStarted.ToUnixTimeMilliseconds();
        sink.AppendNpcName(2_100_351, name);
        sink.AppendNpcCode(instanceId, 2_100_351);
        sink.AppendNpcKind(instanceId, NpcKind.Boss);
        sink.SetNpcBattle(instanceId, true, origin + timestamp - 100);
        sink.AppendNpcHp(instanceId, hp, maxHp, origin + timestamp);
    }

    private static void AppendSceneBossFocus(SceneLiveReadModel scene, int instanceId, int npcCode, NpcKind kind, int hp, int maxHp, long timestamp)
    {
        var sink = new JournalingRuntimeObservationSink(scene.Journal, scene.Clock, () => scene.SessionId, scene.NextFlushId);
        var origin = scene.SessionStarted.ToUnixTimeMilliseconds();
        sink.AppendNpcCode(instanceId, npcCode);
        sink.AppendNpcKind(instanceId, kind);
        sink.SetNpcBattle(instanceId, true, origin + timestamp - 100);
        sink.AppendNpcHp(instanceId, hp, maxHp, origin + timestamp);
    }

    private static void AppendSceneBossFocusUnknownHp(SceneLiveReadModel scene, int instanceId, string name, long timestamp)
    {
        var sink = new JournalingRuntimeObservationSink(scene.Journal, scene.Clock, () => scene.SessionId, scene.NextFlushId);
        var origin = scene.SessionStarted.ToUnixTimeMilliseconds();
        sink.AppendNpcName(2_100_351, name);
        sink.AppendNpcCode(instanceId, 2_100_351);
        sink.AppendNpcKind(instanceId, NpcKind.Boss);
        sink.SetNpcBattle(instanceId, true, origin + timestamp);
    }

    private static void AppendSceneDamage(SceneLiveReadModel scene, int sourceId, int targetId, int skillCode, int damage, long timestamp, long flushId, CombatResourceKind resourceKind = CombatResourceKind.Unknown)
    {
        var sink = new JournalingRuntimeObservationSink(scene.Journal, scene.Clock, () => scene.SessionId, scene.NextFlushId);
        AppendDamage(sink, sourceId, targetId, skillCode, damage, scene.SessionStarted.ToUnixTimeMilliseconds() + timestamp, flushId, resourceKind);
        sink.CompleteFlush(flushId);
    }

    private static void AppendSceneHp(SceneLiveReadModel scene, int entityId, long hp, long timestamp, long flushId)
    {
        var sink = new JournalingRuntimeObservationSink(scene.Journal, scene.Clock, () => scene.SessionId, scene.NextFlushId);
        sink.AppendNpcHp(new PacketObservationSource(scene.SessionStarted.ToUnixTimeMilliseconds() + timestamp, flushId, 0, 0, 0, default), entityId, hp);
        sink.CompleteFlush(flushId);
    }

    private static void AppendSceneGroupStatus(SceneLiveReadModel scene, int entityId, long hp, long maxHp, long timestamp, long flushId)
    {
        var sink = new JournalingRuntimeObservationSink(scene.Journal, scene.Clock, () => scene.SessionId, scene.NextFlushId);
        sink.AppendNpcHp(new PacketObservationSource(scene.SessionStarted.ToUnixTimeMilliseconds() + timestamp, flushId, 0x1B92, 0, 0, default), entityId, hp, maxHp);
        sink.CompleteFlush(flushId);
    }

    private static void AppendDamage(
        IRuntimeObservationSink sink,
        int sourceId,
        int targetId,
        int skillCode,
        int damage,
        long timestamp,
        long flushId,
        CombatResourceKind resourceKind = CombatResourceKind.Unknown)
    {
        var source = new PacketObservationSource(timestamp, flushId, 0, 0, 0, default);
        var observation = new CombatWireObservation
        {
            SkillCode = skillCode,
            Damage = damage,
            ResourceKind = resourceKind,
            HitCount = 1,
            AttemptCount = 1
        };
        sink.AppendCombatWireObservation(in source, sourceId, targetId, in observation);
    }

    private static void AppendSceneMap(SceneLiveReadModel scene, uint mapId, uint instanceId, long capturedAtMilliseconds)
    {
        var sink = SceneSinkFactory.CreateForLive(scene)();
        var source = SyntheticObservationExtensions.Source(capturedAtMilliseconds);
        if (scene.Journal.Count == 0)
        {
            sink.SetCurrentMap(in source, mapId);
        }
        else
        {
            sink.StageMapCandidate(in source, mapId);
            sink.ConfirmDestinationMapArrival(in source);
        }

        if (instanceId != 0)
            sink.RegisterMapEvent(in source, instanceId);
    }

    private static void AppendScopedCombatants(MainViewModelFixture fixture)
    {
        fixture.AppendSceneIdentity(100, "Self", isLocalPlayer: true);
        fixture.AppendSceneIdentity(200, "Party");
        fixture.AppendSceneIdentity(300, "Force");
        fixture.AppendSceneIdentity(400, "Other");
        fixture.AppendScenePlayerGroupMember(100, PlayerGroupMembership.Party(1));
        fixture.AppendScenePlayerGroupMember(100, PlayerGroupMembership.Force(0, 1, 1));
        fixture.AppendScenePlayerGroupMember(200, PlayerGroupMembership.Party(2));
        fixture.AppendScenePlayerGroupMember(200, PlayerGroupMembership.Force(0, 1, 2));
        fixture.AppendScenePlayerGroupMember(300, PlayerGroupMembership.Force(0, 3, 1));
        fixture.AppendSceneDamage(100, 900_002, 11000010, 1_000, 3_000, 1);
        fixture.AppendSceneDamage(200, 900_002, 11000010, 800, 3_100, 2);
        fixture.AppendSceneDamage(300, 900_002, 11000010, 600, 3_200, 3);
        fixture.AppendSceneDamage(400, 900_002, 11000010, 400, 3_300, 4);
    }

    private static double GetHueDistance(Color left, Color right)
    {
        var delta = Math.Abs(GetHue(left) - GetHue(right));
        return Math.Min(delta, 360d - delta);
    }

    private static double GetHue(Color color) => GetHsl(color).Hue;

    private static (double Hue, double Saturation, double Lightness) GetHsl(Color color)
    {
        var r = color.R / 255d;
        var g = color.G / 255d;
        var b = color.B / 255d;
        var max = Math.Max(r, Math.Max(g, b));
        var min = Math.Min(r, Math.Min(g, b));
        var delta = max - min;
        var lightness = (max + min) / 2d;
        if (delta == 0)
            return (0, 0, lightness);

        var hue = max == r
            ? 60d * (((g - b) / delta) % 6d)
            : max == g
                ? 60d * ((b - r) / delta + 2d)
                : 60d * ((r - g) / delta + 4d);
        var saturation = delta / (1d - Math.Abs(2d * lightness - 1d));
        return (hue < 0 ? hue + 360d : hue, saturation, lightness);
    }

    private static SkillDisplayCatalog BuildSkillMap()
    {
        return
        [
            new SkillDisplayEntry(11000010, "Strike", SkillCategory.Gladiator, SkillSourceType.PcSkill),
            new SkillDisplayEntry(17000010, "Heal", SkillCategory.Cleric, SkillSourceType.PcSkill)
        ];
    }
}
