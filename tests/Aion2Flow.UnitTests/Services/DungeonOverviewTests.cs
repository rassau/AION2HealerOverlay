using Cloris.Aion2Flow.SceneRuntime.Identity;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.ViewModels;
using Fixture = Cloris.Aion2Flow.Tests.App.MainViewModelCombatantFilterTests.MainViewModelFixture;
using PartyMeter = Cloris.Aion2Flow.Tests.App.PartyRowsMeterTests;

namespace Cloris.Aion2Flow.Tests.Services;

// The meter's Dungeon overview hidden (Settings → DPS meter, build 135): the meter of an All fights scene leaves out the
// table, its boss fight section showing the fight going on or the latest pull (MainViewModel.HidesDungeonOverview); the
// Boss fight list below it hides on its own (build 136, MainViewModel.HidesBossFightList), both hidden the boss fight section
// shows alone; a history entry follows both (build 137). The overview's Sum row too (build 140), and what the bottom bar
// counts: a boss fight you're in while it goes on, else the table, hidden the fight in its place (build 143). It opens no
// window, so it runs with the windowless tests; the refresh a setting posts doesn't run here, so each change is followed by
// one, as the app's next frame brings it.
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
        Assert.Single(meter.Combatants); // still counted: the boss fights list the table's players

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

    // The overview's Sum row (Add overview sum row, the user's wish of 19 Dec 2026), on the wounded force of
    // PartyRowsMeterTests: off at first. On, the table's last row whatever the party settings: every row added up, both
    // parties and Qrst outside them (4,900 damage, the 1,600 the four took), its UHS and recovery time those of the four
    // whose UHS counted (2,400 over 1,600: 1.5 s), also with Party numbers off; the bottom bar's UHS* is you and your party's.
    // With the parties' Sum rows on it comes after them; the current pull's list never gets it. Off, the table as before.
    [Fact]
    public void The_Overview_Sum_Row_Adds_Up_The_Whole_Table_Last()
    {
        var fixture = PartyMeter.Wounded();
        var (meter, settings) = (fixture.ViewModel, fixture.Settings);
        meter.RefreshCombatStatsForTesting();
        Assert.False(settings.ShowOverviewSumRow);
        Assert.Same(meter.Combatants, meter.MeterRows);

        settings.ShowOverviewSumRow = true;
        meter.RefreshCombatStatsForTesting();
        Assert.Equal([500, 100, 300, 400, 200, PartyRows.OverviewSum], meter.MeterRows.Select(static row => row.Id));
        var total = meter.MeterRows[^1];
        Assert.Equal((4_900d, 1_600d, 2_400d, 1.5), (total.Damage, total.DamageTaken, total.UnhealedHealthSeconds, total.RecoveryTime));
        Assert.Equal(1_600d, meter.TotalUnhealedHealthSeconds);
        Assert.Same(meter.CurrentBossFight.Rows, meter.CurrentBossFight.ShownRows);

        PartyMeter.PartiesOn(fixture);
        meter.RefreshCombatStatsForTesting();
        Assert.Equal([300, 400, -6, 100, 200, -7, 500, PartyRows.OverviewSum], meter.MeterRows.Select(static row => row.Id));
        Assert.Equal([300, 400, -6, 100, 200, -7, 500], meter.CurrentBossFight.ShownRows.Select(static row => row.Id));

        settings.ShowOverviewSumRow = false;
        meter.RefreshCombatStatsForTesting();
        Assert.Equal([300, 400, -6, 100, 200, -7, 500], meter.MeterRows.Select(static row => row.Id));
    }

    // The bottom bar (the user's wish, 21 Dec 2026): while a boss fight you're in goes on, that fight's DPS, UHS* and Rec.*,
    // its time and your values in it (YourPull: 1,250 DPS, 800 over 400, 4 s, your 2,000), also from the list below the
    // table (the Target status bar off); once it's over the table again (the map's 8 s, your 2,100, 1,200 over 800). With Boss
    // battles only the table, though your pull goes on in the list.
    [Fact]
    public void The_Bottom_Bar_Counts_A_Boss_Fight_You_Are_In_While_It_Goes_On()
    {
        var fixture = Fixture.Create();
        var meter = fixture.ViewModel;
        YourPull(fixture);
        var fight = meter.CurrentBossFight;
        Assert.True(fight.IsVisible);
        Assert.Equal((1_250d, 800d, 2d, TimeSpan.FromSeconds(4)),
            (meter.TotalFilteredDamagePerSecond, meter.TotalUnhealedHealthSeconds, meter.TotalRecoveryTime, meter.EncounterDuration));
        Assert.Same(fight.Rows.Single(static row => row.Id == 300), meter.OwnRow);
        Assert.Equal(2_000d, meter.OwnRow.Damage);

        fixture.Settings.ShowFocusStatusBar = false;
        meter.RefreshCombatStatsForTesting();
        Assert.False(fight.IsVisible);
        Assert.Same(Assert.Single(meter.BossFights).Rows.Single(static row => row.Id == 300), meter.OwnRow);
        Assert.Equal((1_250d, TimeSpan.FromSeconds(4)), (meter.TotalFilteredDamagePerSecond, meter.EncounterDuration));

        fixture.AppendSceneHp(900_002, 0, 10_000, 7);
        meter.RefreshCombatStatsForTesting();
        var abcd = meter.Combatants.Single(static row => row.Id == 300);
        Assert.Same(abcd, meter.OwnRow);
        Assert.Equal(2_100d, abcd.Damage);
        Assert.Equal(meter.Combatants.Sum(static row => row.DamagePerSecond), meter.TotalFilteredDamagePerSecond);
        Assert.Equal((637.5, 1_200d, 1.5, TimeSpan.FromSeconds(8)),
            (meter.TotalFilteredDamagePerSecond, meter.TotalUnhealedHealthSeconds, meter.TotalRecoveryTime, meter.EncounterDuration));

        var boss = Fixture.Create(SceneKind.Boss);
        YourPull(boss);
        Assert.True(Assert.Single(boss.ViewModel.BossFights).Rows.ContainsKey(300));
        Assert.Same(boss.ViewModel.Combatants.Single(static row => row.Id == 300), boss.ViewModel.OwnRow);
        Assert.Equal((637.5, TimeSpan.FromSeconds(8)), (boss.ViewModel.TotalFilteredDamagePerSecond, boss.ViewModel.EncounterDuration));
    }

    // Hidden, the bar counts the boss fight in the table's place, whoever's: before the map's first pull none (no DPS, UHS* or
    // time, "–" for Rec.* and your values); then another group's pull you take no part in, its DPS and time, your values "–".
    // With the overview shown that fight isn't yours, so the bar keeps the table meanwhile.
    [Fact]
    public void Hidden_The_Bottom_Bar_Counts_The_Boss_Fight_In_The_Tables_Place()
    {
        var fixture = Fixture.Create();
        var meter = fixture.ViewModel;
        fixture.Settings.MeterShowsDungeonOverview = false;
        fixture.AppendSceneIdentity(300, "Abcd", isLocalPlayer: true);
        fixture.AppendSceneIdentity(301, "Efgh");
        fixture.Settings.ToggleFooterColumn(CombatantSortMetric.TotalDamage);
        fixture.AppendSceneDamage(300, 900_003, 11000010, 100, 2_000, 1);
        fixture.AppendSceneDamage(300, 900_003, 11000010, 100, 4_000, 2);
        meter.RefreshCombatStatsForTesting();
        Assert.True(meter.HasNoBossFightYet);
        Assert.Equal((0d, 0d, TimeSpan.Zero), (meter.TotalFilteredDamagePerSecond, meter.TotalUnhealedHealthSeconds, meter.EncounterDuration));
        Assert.True(double.IsNaN(meter.TotalRecoveryTime) && double.IsNaN(meter.OwnRow.Damage));

        fixture.AppendSceneBossFocus(900_002, "Scene Boss", 50_000, 50_000, 5_500);
        fixture.AppendSceneDamage(301, 900_002, 11000010, 2_000, 6_000, 3);
        fixture.AppendSceneDamage(301, 900_002, 11000010, 2_000, 8_000, 4);
        meter.RefreshCombatStatsForTesting();
        Assert.Equal(301, Assert.Single(meter.CurrentBossFight.Rows).Id);
        Assert.Equal((2_000d, TimeSpan.FromSeconds(2)), (meter.TotalFilteredDamagePerSecond, meter.EncounterDuration));
        Assert.True(double.IsNaN(meter.OwnRow.Damage));

        fixture.Settings.MeterShowsDungeonOverview = true;
        meter.RefreshCombatStatsForTesting();
        Assert.Same(meter.Combatants.Single(static row => row.Id == 300), meter.OwnRow);
        Assert.Equal((700d, TimeSpan.FromSeconds(6)), (meter.TotalFilteredDamagePerSecond, meter.EncounterDuration));
    }

    // A history entry has no fight going on: its bar counts its table, also when it was saved mid-pull; hidden, its boss fight
    // in the table's place.
    [Fact]
    public void A_History_Entrys_Bottom_Bar_Counts_Its_Table_Or_Hidden_Its_Boss_Fight()
    {
        var fixture = Fixture.Create();
        var meter = fixture.ViewModel;
        YourPull(fixture);
        meter.ArchiveCurrentEncounterCommand.Execute(null);
        Assert.True(meter.IsViewingArchivedEncounter);
        var abcd = meter.Combatants.Single(static row => row.Id == 300);
        Assert.Same(abcd, meter.OwnRow);
        Assert.Equal((2_100d, 1_200d, 1.5), (abcd.Damage, meter.TotalUnhealedHealthSeconds, meter.TotalRecoveryTime));
        Assert.Equal(meter.Combatants.Sum(static row => row.DamagePerSecond), meter.TotalFilteredDamagePerSecond);
        Assert.Equal(TimeSpan.FromMilliseconds(meter.SelectedEncounterHistory!.Record.ScenePayload.Snapshot.EncounterTime), meter.EncounterDuration);

        fixture.Settings.MeterShowsDungeonOverview = false;
        meter.RefreshDisplayedSnapshotForTesting();
        Assert.Same(meter.CurrentBossFight.Rows.Single(static row => row.Id == 300), meter.OwnRow);
        Assert.Equal((1_250d, 800d, 2d, TimeSpan.FromSeconds(4)),
            (meter.TotalFilteredDamagePerSecond, meter.TotalUnhealedHealthSeconds, meter.TotalRecoveryTime, meter.EncounterDuration));
    }

    // A fight is yours once you or your party hit its boss: Efgh (301) pulls a boss while you (300) hit a mob next to it, which
    // lists you in his fight (anyone in combat while it goes on), but the bar keeps the table; once Ijkl (302) of your party
    // hits the boss it's yours, your values the fight's (none on the boss), as a healer's are while the party hits.
    [Fact]
    public void The_Bottom_Bar_Counts_A_Boss_Fight_Once_You_Or_Your_Party_Hit_The_Boss()
    {
        var fixture = Fixture.Create();
        var meter = fixture.ViewModel;
        fixture.AppendSceneIdentity(300, "Abcd", isLocalPlayer: true);
        fixture.AppendSceneIdentity(301, "Efgh");
        fixture.AppendSceneIdentity(302, "Ijkl");
        fixture.AppendScenePlayerGroupMember(300, PlayerGroupMembership.Party(1));
        fixture.AppendScenePlayerGroupMember(302, PlayerGroupMembership.Party(2));
        fixture.Settings.ToggleFooterColumn(CombatantSortMetric.TotalDamage);
        fixture.AppendSceneBossFocus(900_002, "Scene Boss", 50_000, 50_000, 5_500);
        fixture.AppendSceneDamage(301, 900_002, 11000010, 2_000, 6_000, 1);
        fixture.AppendSceneDamage(300, 900_003, 11000010, 100, 7_000, 2);
        fixture.AppendSceneDamage(301, 900_002, 11000010, 2_000, 8_000, 3);
        meter.RefreshCombatStatsForTesting();
        var fight = meter.CurrentBossFight;
        Assert.True(fight.IsVisible);
        Assert.Equal(0d, fight.Rows.Single(static row => row.Id == 300).Damage);
        Assert.Same(meter.Combatants.Single(static row => row.Id == 300), meter.OwnRow);
        Assert.Equal(meter.Combatants.Sum(static row => row.DamagePerSecond), meter.TotalFilteredDamagePerSecond);

        fixture.AppendSceneDamage(302, 900_002, 11000010, 1_000, 9_000, 4);
        meter.RefreshCombatStatsForTesting();
        Assert.Same(fight.Rows.Single(static row => row.Id == 300), meter.OwnRow);
        Assert.Equal(0d, meter.OwnRow.Damage);
        Assert.Equal((fight.Sum.DamagePerSecond, fight.Duration), (meter.TotalFilteredDamagePerSecond, meter.EncounterDuration));
    }

    // Taken*, UHS* and Rec.* (the user's wish, 21 Dec 2026) on the wounded force of PartyRowsMeterTests, the boss hitting Qrst
    // too: you and your party's added up, while the pull goes on the fight's Sum row's (Taken* 800, not the 1,900 its column
    // adds up to with the force's other party and Qrst), then the table's. Never picked, the bar shows UHS* while its column
    // shows and none of yours, your row not looked up; your UHS picked, it's your row's (800 of the 1,600, 2 s), "–" while
    // you're not in what the bar counts.
    [Fact]
    public void The_Bottom_Bars_Starred_Values_Are_Your_Partys_And_The_Others_Yours()
    {
        var away = Fixture.Create();
        away.AppendSceneIdentity(100, "Abcd", isLocalPlayer: true);
        away.AppendSceneIdentity(200, "Efgh");
        away.Settings.ToggleFooterColumn(CombatantSortMetric.UnhealedHealth);
        away.AppendSceneDamage(200, 900_002, 11000010, 800, 3_000, 1);
        away.ViewModel.RefreshCombatStatsForTesting();
        Assert.True(double.IsNaN(away.ViewModel.OwnRow.UnhealedHealthSeconds) && double.IsNaN(away.ViewModel.OwnRow.RecoveryTime));

        var fixture = PartyMeter.Wounded();
        var (meter, settings) = (fixture.ViewModel, fixture.Settings);
        fixture.AppendSceneDamage(900_002, 500, 1802520, 300, 6_500, 11);
        settings.ShowUnhealedHealthColumn = true;
        meter.RefreshCombatStatsForTesting();
        var fight = meter.CurrentBossFight;
        Assert.Equal([CombatantSortMetric.UnhealedHealth], meter.CombatantColumns.FooterPartyColumns);
        Assert.True(meter.CombatantColumns.ShowsFooterColumns && meter.CombatantColumns.FooterColumns.Length == 0);
        Assert.True(double.IsNaN(meter.OwnRow.UnhealedHealthSeconds));
        Assert.Equal(1_900d, fight.Rows.Sum(static row => row.DamageTaken));
        Assert.Equal((800d, 1_600d, 2d), (fight.Sum.DamageTaken, fight.Sum.UnhealedHealthSeconds, fight.Sum.RecoveryTime));
        Assert.Equal((800d, 1_600d, 2d), (meter.TotalDamageTaken, meter.TotalUnhealedHealthSeconds, meter.TotalRecoveryTime));

        settings.ToggleFooterColumn(CombatantSortMetric.UnhealedHealth);
        var you = fight.Rows.Single(static row => row.Id == 100);
        Assert.Same(you, meter.OwnRow);
        Assert.Equal((800d, 2d), (you.UnhealedHealthSeconds, you.RecoveryTime));

        fixture.AppendSceneHp(900_002, 0, 7_000, 12);
        meter.RefreshCombatStatsForTesting();
        Assert.Same(meter.Combatants.Single(static row => row.Id == 100), meter.OwnRow);
        Assert.Equal(1_900d, meter.Combatants.Sum(static row => row.DamageTaken));
        Assert.Equal((800d, 1_600d, 2d), (meter.TotalDamageTaken, meter.TotalUnhealedHealthSeconds, meter.TotalRecoveryTime));
    }

    // You (Abcd, 300) on the map from 2 s, a mob taking 400 of your 1,000 HP from 3 s to 4 s; the boss pulled at 6 s, Efgh
    // (301) 3,000 on it, you 2,000 and the boss 400 of your HP from 7 s to 9 s, going on at 10 s. The bar shows your damage.
    private static void YourPull(Fixture fixture)
    {
        fixture.AppendSceneIdentity(300, "Abcd", isLocalPlayer: true);
        fixture.AppendSceneIdentity(301, "Efgh");
        fixture.Settings.ToggleFooterColumn(CombatantSortMetric.TotalDamage);
        Hp(fixture, 300, 1_000, 1_000);
        fixture.AppendSceneDamage(300, 900_003, 11000010, 100, 2_000, 1);
        fixture.AppendSceneDamage(900_003, 300, 1802520, 400, 3_000, 2);
        Hp(fixture, 300, 600, 3_000);
        Hp(fixture, 300, 1_000, 4_000);
        fixture.AppendSceneBossFocus(900_002, "Scene Boss", 50_000, 50_000, 5_500);
        fixture.AppendSceneDamage(300, 900_002, 11000010, 1_000, 6_000, 3);
        fixture.AppendSceneDamage(900_002, 300, 1802520, 400, 7_000, 4);
        Hp(fixture, 300, 600, 7_000);
        fixture.AppendSceneDamage(301, 900_002, 11000010, 3_000, 8_000, 5);
        Hp(fixture, 300, 1_000, 9_000);
        fixture.AppendSceneDamage(300, 900_002, 11000010, 1_000, 10_000, 6);
        fixture.ViewModel.RefreshCombatStatsForTesting();
    }

    // A direct HP update with the max HP (0x008D), as the game sends for anyone in sight.
    private static void Hp(Fixture fixture, int id, long hp, long at) =>
        fixture.CreateLiveSink().AppendNpcHp(SyntheticObservationExtensions.Source(fixture.SceneStartedMilliseconds + at, 0x008D), id, hp, 1_000);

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
