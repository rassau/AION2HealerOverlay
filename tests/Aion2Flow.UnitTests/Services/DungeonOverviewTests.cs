using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.Services;
using Fixture = Cloris.Aion2Flow.Tests.App.MainViewModelCombatantFilterTests.MainViewModelFixture;

namespace Cloris.Aion2Flow.Tests.Services;

// The meter's Dungeon overview hidden (Settings → DPS meter, build 135): the meter of an All fights scene leaves out the
// table, its boss fight section showing the fight going on or the latest pull (MainViewModel.HidesDungeonOverview); the
// Boss fight list below it hides on its own (build 136, MainViewModel.HidesBossFightList), both hidden the boss fight section
// shows alone; a history entry follows both (build 137). It opens no window, so it runs with the windowless tests; the
// refresh a setting posts doesn't run here, so each change is followed by one, as the app's next frame brings it.
public sealed class DungeonOverviewTests
{
    // Both hidden: before the map's first pull a line instead of the table; then the pull, also once its boss left the bar
    // (shown, it goes into the list as before), until the next pull takes its place and it goes into the list, hidden too. A
    // history entry hides both as well, its last pull in the table's place; Boss battles only shows the table.
    [Fact]
    public void Hidden_The_Live_Meter_Shows_Only_The_Boss_Fight()
    {
        var fixture = Fixture.Create();
        var meter = fixture.ViewModel;
        (fixture.Settings.MeterShowsDungeonOverview, fixture.Settings.MeterShowsBossFightList) = (false, false);
        fixture.AppendSceneNickname(300, "Abcd");
        fixture.AppendSceneDamage(300, 900_003, 11000010, 100, 2_000, 1);
        meter.RefreshCombatStatsForTesting();
        Assert.True(meter.HidesDungeonOverview);
        Assert.True(meter.HasNoBossFightYet);
        Assert.False(meter.CurrentBossFight.IsVisible);
        Assert.Single(meter.Combatants); // still counted, for the bottom bar

        fixture.AppendSceneBossFocus(900_002, "Scene Boss", 50_000, 50_000, 5_500);
        fixture.AppendSceneDamage(300, 900_002, 11000010, 1_000, 6_000, 2);
        fixture.AppendSceneHp(900_002, 0, 7_000, 3);
        meter.RefreshCombatStatsForTesting();
        fixture.ExpireBossFocusData();
        meter.RefreshCombatStatsForTesting();
        Assert.Empty(meter.BossFocuses);
        Assert.False(meter.HasNoBossFightYet);
        Assert.True(meter.CurrentBossFight.IsVisible);
        Assert.Equal(300, Assert.Single(meter.CurrentBossFight.Rows).Id);
        Assert.False(meter.HasBossFights);

        (fixture.Settings.MeterShowsDungeonOverview, fixture.Settings.MeterShowsBossFightList) = (true, true);
        meter.RefreshCombatStatsForTesting();
        Assert.False(meter.HidesDungeonOverview);
        Assert.False(meter.CurrentBossFight.IsVisible);
        Assert.Single(meter.BossFights);
        Assert.True(meter.HasBossFights);

        (fixture.Settings.MeterShowsDungeonOverview, fixture.Settings.MeterShowsBossFightList) = (false, false);
        meter.RefreshCombatStatsForTesting();
        Assert.True(meter.CurrentBossFight.IsVisible);
        Assert.Empty(meter.BossFights);

        fixture.AppendSceneBossFocus(900_004, 2_300_261, NpcKind.Boss, 20_000, 20_000, 8_500);
        fixture.AppendSceneDamage(300, 900_004, 11000010, 3_000, 9_000, 4);
        fixture.AppendSceneHp(900_004, 0, 10_000, 5);
        meter.RefreshCombatStatsForTesting();
        fixture.ExpireBossFocusData();
        meter.RefreshCombatStatsForTesting();
        Assert.Equal(3_000, Assert.Single(meter.CurrentBossFight.Rows).Damage);
        Assert.Equal(1_000, Assert.Single(Assert.Single(meter.BossFights).Rows).Damage);
        Assert.False(meter.HasBossFights);

        meter.ArchiveCurrentEncounterCommand.Execute(null);
        Assert.True(meter.IsViewingArchivedEncounter);
        Assert.True(meter.HidesDungeonOverview);
        Assert.True(meter.HidesBossFightList);
        Assert.False(meter.HasNoBossFightYet);
        Assert.Equal(3_000, Assert.Single(meter.CurrentBossFight.Rows).Damage);
        Assert.False(meter.HasBossFights);

        meter.ReturnToLiveCommand.Execute(null);
        meter.RefreshCombatStatsForTesting();
        Assert.True(meter.HidesDungeonOverview);
        Assert.True(meter.HasNoBossFightYet);
        Assert.False(meter.CurrentBossFight.IsVisible);

        var boss = Fixture.Create(SceneKind.Boss);
        boss.Settings.MeterShowsDungeonOverview = false;
        boss.ViewModel.RefreshCombatStatsForTesting();
        Assert.False(boss.ViewModel.HidesDungeonOverview);
        Assert.False(boss.ViewModel.HasNoBossFightYet);
    }

    // Both hidden, the fight going on shows also with the Target status bar off: a boss-kind add pulled mid-fight is a pull of
    // its own (BossFightTracker), and once it's dead and its bar would be gone, the main boss's pull comes back, as with the bar.
    // Its history entry likewise, by the bar it saved: the main boss's pull, not the add's, the map's last.
    [Fact]
    public void Hidden_Without_The_Bar_The_Fight_Going_On_Stays_Up()
    {
        var fixture = Fixture.Create();
        var meter = fixture.ViewModel;
        (fixture.Settings.MeterShowsDungeonOverview, fixture.Settings.MeterShowsBossFightList) = (false, false);
        fixture.Settings.ShowFocusStatusBar = false;
        fixture.AppendSceneNickname(300, "Abcd");
        fixture.AppendSceneBossFocus(900_002, "Scene Boss", 50_000, 50_000, 5_500);
        fixture.AppendSceneDamage(300, 900_002, 11000010, 1_000, 6_000, 1);
        fixture.AppendSceneBossFocus(900_004, 2_300_261, NpcKind.Boss, 20_000, 20_000, 6_500);
        fixture.AppendSceneDamage(300, 900_004, 11000010, 500, 7_000, 2);
        fixture.AppendSceneHp(900_004, 0, 8_000, 3);
        fixture.AppendSceneDamage(300, 900_002, 11000010, 1_000, 20_000, 4);
        meter.RefreshCombatStatsForTesting();
        fixture.ExpireBossFocusDataAt(19_000); // 11 s after its death the add's bar is gone; the main boss is still fought
        meter.RefreshCombatStatsForTesting();

        Assert.Empty(meter.BossFocuses);
        Assert.Equal(2_000, Assert.Single(meter.CurrentBossFight.Rows).Damage);
        Assert.Equal(500, Assert.Single(Assert.Single(meter.BossFights).Rows).Damage);
        Assert.False(meter.HasBossFights);

        meter.ArchiveCurrentEncounterCommand.Execute(null);
        Assert.True(meter.IsViewingArchivedEncounter);
        Assert.True(meter.HidesDungeonOverview);
        Assert.Equal(2_000, Assert.Single(meter.CurrentBossFight.Rows).Damage);
        var add = Assert.Single(meter.BossFights);
        Assert.Equal((1, 500d), (add.Key, Assert.Single(add.Rows).Damage));
        Assert.False(meter.HasBossFights);
    }

    // A history entry whose saved bar holds none of its pulls' bosses (the next boss came up 15 s after the wipe, never hit, so
    // it has no bar either): with the overview shown its wipe waits in the list, as only the live meter keeps a wipe up under
    // the bar; hidden, the wipe, its last pull, shows in the table's place.
    [Fact]
    public void A_History_Entry_Without_A_Boss_In_Its_Bar_Shows_Its_Last_Pull()
    {
        var fixture = Fixture.Create();
        var meter = fixture.ViewModel;
        fixture.AppendSceneEncounter(300, "Abcd", 400, 3_000, 5_000);
        fixture.AppendSceneBossFocus(900_002, "Scene Boss", 50_000, 50_000, 5_500);
        fixture.AppendSceneDamage(300, 900_002, 11000010, 1_000, 6_000, 3);
        fixture.AppendSceneHp(900_002, 49_000, 6_100, 4);
        fixture.AppendSceneHp(900_002, 50_000, 9_000, 5);
        fixture.AppendSceneBossFocus(900_006, 2_300_261, NpcKind.Boss, 20_000, 20_000, 25_000);
        meter.RefreshCombatStatsForTesting();
        Assert.True(meter.CurrentBossFight.IsVisible);

        meter.ArchiveCurrentEncounterCommand.Execute(null);
        Assert.True(meter.IsViewingArchivedEncounter);
        Assert.Empty(meter.BossFocuses);
        Assert.False(meter.CurrentBossFight.IsVisible);
        Assert.Single(meter.BossFights);

        fixture.Settings.MeterShowsDungeonOverview = false;
        meter.RefreshDisplayedSnapshotForTesting();
        Assert.Equal(1_000, Assert.Single(meter.CurrentBossFight.Rows).Damage);
        Assert.Empty(meter.BossFights);
    }

    // The table hidden alone (build 136): before the map's first pull the line in its place, as with both hidden; then the
    // section shows the latest pull, and the list under it the map's earlier one.
    [Fact]
    public void The_Table_Hides_On_Its_Own()
    {
        var fixture = Fixture.Create();
        var meter = fixture.ViewModel;
        fixture.Settings.MeterShowsDungeonOverview = false;
        meter.RefreshCombatStatsForTesting();
        Assert.True(meter.HasNoBossFightYet);
        TwoPulls(fixture);

        Assert.True(meter.HidesDungeonOverview);
        Assert.False(meter.HidesBossFightList);
        Assert.Equal(3_000, Assert.Single(meter.CurrentBossFight.Rows).Damage);
        Assert.Equal(1_000, Assert.Single(Assert.Single(meter.BossFights).Rows).Damage);
        Assert.True(meter.HasBossFights);
    }

    // The list hidden alone (build 136): the table stays (no line in its place before the map's first pull), and the map's
    // pulls, still in BossFights, don't show; nor in a history entry (build 137), which follows a switch while it's open.
    // With Boss battles only it goes too: there it holds the pull's other boss fights, and with the Target status bar off, as
    // here, the pull itself.
    [Fact]
    public void The_Boss_Fight_List_Hides_On_Its_Own()
    {
        var fixture = Fixture.Create();
        var meter = fixture.ViewModel;
        fixture.Settings.MeterShowsBossFightList = false;
        meter.RefreshCombatStatsForTesting();
        Assert.False(meter.HasNoBossFightYet);
        TwoPulls(fixture);

        Assert.False(meter.HidesDungeonOverview);
        Assert.True(meter.HidesBossFightList);
        Assert.Single(meter.Combatants);
        Assert.False(meter.CurrentBossFight.IsVisible);
        Assert.Equal([1_000d, 3_000d], meter.BossFights.Select(static fight => Assert.Single(fight.Rows).Damage));
        Assert.False(meter.HasBossFights);

        meter.ArchiveCurrentEncounterCommand.Execute(null);
        Assert.True(meter.IsViewingArchivedEncounter);
        Assert.True(meter.HidesBossFightList);
        Assert.NotEmpty(meter.BossFights);
        Assert.False(meter.HasBossFights);

        // The list shown and the table hidden while the entry is open: the refresh the settings post brings both, the
        // entry's last pull in the table's place.
        (fixture.Settings.MeterShowsDungeonOverview, fixture.Settings.MeterShowsBossFightList) = (false, true);
        meter.RefreshDisplayedSnapshotForTesting();
        Assert.True(meter.HidesDungeonOverview);
        Assert.Equal(3_000, Assert.Single(meter.CurrentBossFight.Rows).Damage);
        Assert.Equal(1_000, Assert.Single(Assert.Single(meter.BossFights).Rows).Damage);
        Assert.True(meter.HasBossFights);

        var boss = Fixture.Create(SceneKind.Boss);
        (boss.Settings.MeterShowsBossFightList, boss.Settings.ShowFocusStatusBar) = (false, false);
        boss.AppendSceneNickname(300, "Abcd");
        boss.AppendSceneBossFocus(900_002, "Scene Boss", 50_000, 50_000, 5_500);
        boss.AppendSceneDamage(300, 900_002, 11000010, 1_000, 6_000, 1);
        boss.ViewModel.RefreshCombatStatsForTesting();
        Assert.Equal(1_000, Assert.Single(Assert.Single(boss.ViewModel.BossFights).Rows).Damage);
        Assert.True(boss.ViewModel.HidesBossFightList);
        Assert.False(boss.ViewModel.HasBossFights);
    }

    // Hidden, a history entry without a boss fight keeps its table: there's none to show in its place, and the live line (no
    // boss fight yet since the map change or reset) isn't for an entry.
    [Fact]
    public void A_History_Entry_Without_A_Boss_Fight_Keeps_Its_Table()
    {
        var fixture = Fixture.Create();
        var meter = fixture.ViewModel;
        (fixture.Settings.MeterShowsDungeonOverview, fixture.Settings.MeterShowsBossFightList) = (false, false);
        fixture.AppendSceneEncounter(300, "Abcd", 400, 3_000, 5_000);
        meter.RefreshCombatStatsForTesting();
        Assert.True(meter.HasNoBossFightYet);

        meter.ArchiveCurrentEncounterCommand.Execute(null);
        Assert.True(meter.IsViewingArchivedEncounter);
        Assert.False(meter.HidesDungeonOverview);
        Assert.False(meter.HasNoBossFightYet);
    }

    // The tour's example entry (MainWindow.Tutorial.cs) keeps its table and its list whatever the settings: its steps point at
    // the table's rows, its headings and a row's details. It has a boss fight, Vakron's kill, so any other entry would hide both.
    [Fact]
    public void The_Tours_Example_Entry_Keeps_Its_Table_And_List()
    {
        var fixture = Fixture.Create();
        var meter = fixture.ViewModel;
        (fixture.Settings.MeterShowsDungeonOverview, fixture.Settings.MeterShowsBossFightList) = (false, false);
        var demo = TutorialDemoScene.Build(DateTimeOffset.Now - TutorialDemoScene.Length).Record;
        Assert.Single(demo.ScenePayload.BossFights);

        meter.ShowHistoryEntry(demo);
        Assert.True(meter.IsViewingArchivedEncounter);
        Assert.False(meter.HidesDungeonOverview);
        Assert.False(meter.HidesBossFightList);
    }

    // Two pulls on the map, each boss killed and gone from the bar: 1,000 damage on the first, 3,000 on the latest.
    private static void TwoPulls(Fixture fixture)
    {
        fixture.AppendSceneNickname(300, "Abcd");
        fixture.AppendSceneBossFocus(900_002, "Scene Boss", 50_000, 50_000, 5_500);
        fixture.AppendSceneDamage(300, 900_002, 11000010, 1_000, 6_000, 1);
        fixture.AppendSceneHp(900_002, 0, 7_000, 2);
        fixture.AppendSceneBossFocus(900_004, 2_300_261, NpcKind.Boss, 20_000, 20_000, 8_500);
        fixture.AppendSceneDamage(300, 900_004, 11000010, 3_000, 9_000, 3);
        fixture.AppendSceneHp(900_004, 0, 10_000, 4);
        fixture.ViewModel.RefreshCombatStatsForTesting();
        fixture.ExpireBossFocusData();
        fixture.ViewModel.RefreshCombatStatsForTesting();
    }
}
