using Cloris.Aion2Flow.SceneRuntime.Identity;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.ViewModels;

namespace Cloris.Aion2Flow.Tests.App;

// The Sum row under a boss fight's rows.
public sealed class BossFightSumTests
{
    private readonly UiFrameBatchService _frameBatch = new();

    // The rows added up, the shares to the group's. UHS, Taken and Rec. are your party's as the bottom bar's UHS*, Taken*
    // and Rec.* (MainViewModel.PartyHealerTotals): 800 UHS over the 400 taken while it counted, not the 1,200 the column
    // above adds up to (301, of no group of yours, took 700), and not the rows' recovery times added up. Without UHS there
    // is none ("–").
    [Fact]
    public void The_Sum_Adds_The_Rows_Up_But_Uhs_Taken_And_Recovery_Time_Are_Your_Partys()
    {
        var fight = Fight(
            Row(300, dps: 1_000, damage: 30_000, taken: 400, uhs: 600, aggro: 0.6, stagger: 0.5, boss: 0.3, kills: 3, lastHits: 2, deaths: 1),
            Row(301, dps: 500, damage: 15_000, taken: 700, aggro: 0.3, stagger: 0.25, boss: 0.15, kills: 1, credited: 5),
            Row(302, dps: 100, damage: 3_000, hps: 2_000, healing: 60_000, taken: 100, uhs: 200, aggro: 0.1, boss: 0.03, lastHits: 1, deaths: 2));

        fight.RefreshSum((800, 400));

        var sum = fight.Sum;
        Assert.True(fight.HasSum);
        Assert.Equal((1_600d, 48_000d, 2_000d, 60_000d, 400d, 800d),
            (sum.DamagePerSecond, sum.Damage, sum.HealingPerSecond, sum.Healing, sum.DamageTaken, sum.UnhealedHealthSeconds));
        Assert.Equal(2, sum.RecoveryTime);
        Assert.Equal(1, sum.AggroShare, 6);
        Assert.Equal(0.75, sum.StaggerShare, 6);
        Assert.Equal(0.48, sum.BossShareRatio, 6);
        Assert.Equal((4d, 3d, 5d, 3d), (sum.Kills, sum.LastHits, sum.Credited, sum.Deaths));

        var strangers = Fight(Row(400, taken: 500), Row(401, taken: 300));
        strangers.RefreshSum((0, 0));
        Assert.True(double.IsNaN(strangers.Sum.RecoveryTime));
    }

    // UHS, Taken and Rec. of the Sum row and the bottom bar's UHS* and Rec.* are you and your party's whatever the Statistics
    // scope (the user's wish, 10 Dec 2026): you (Abcd) and Efgh, of party 1 of your force, each miss 400 of their 1,000 HP
    // for a second after the boss's 400, 800 over the 800 they took; Ijkl, of the force's party 3, takes as much and has UHS
    // in their own row (build 124), and Mnop, of no group, takes as much and counts like anyone else, but neither is in the
    // sums, so the Sum's Taken isn't the column above added up. With Self the table lists only you (no Sum row shows: one
    // row is its own sum), and the sums are still the party's.
    [Theory]
    [InlineData(CombatantStatisticsScope.Self, 1)]
    [InlineData(CombatantStatisticsScope.Party, 2)]
    [InlineData(CombatantStatisticsScope.Force, 3)]
    [InlineData(CombatantStatisticsScope.All, 4)]
    public void The_Sum_And_The_Bottom_Bar_Have_Your_Partys_Uhs_Taken_And_Recovery_Time_Whatever_The_Scope(CombatantStatisticsScope scope, int rows)
    {
        var fixture = MainViewModelCombatantFilterTests.MainViewModelFixture.Create();
        fixture.Settings.CombatantStatisticsScope = scope;
        fixture.AppendSceneIdentity(100, "Abcd", isLocalPlayer: true);
        fixture.AppendSceneIdentity(200, "Efgh");
        fixture.AppendSceneIdentity(300, "Ijkl");
        fixture.AppendSceneIdentity(400, "Mnop");
        fixture.AppendScenePlayerGroupMember(100, PlayerGroupMembership.Party(1));
        fixture.AppendScenePlayerGroupMember(100, PlayerGroupMembership.Force(0, 1, 1));
        fixture.AppendScenePlayerGroupMember(200, PlayerGroupMembership.Party(2));
        fixture.AppendScenePlayerGroupMember(200, PlayerGroupMembership.Force(0, 1, 2));
        fixture.AppendScenePlayerGroupMember(300, PlayerGroupMembership.Force(0, 3, 1));
        int[] players = [100, 200, 300, 400];
        foreach (var id in players)
            Hp(id, 1_000, 1_000);
        fixture.AppendSceneBossFocus(900_002, "Scene Boss", 50_000, 50_000, 2_500);
        var flush = 0;
        foreach (var id in players)
            fixture.AppendSceneDamage(id, 900_002, 11000010, 500, 3_000, ++flush);
        foreach (var id in players)
        {
            fixture.AppendSceneDamage(900_002, id, 1802520, 400, 3_500, ++flush);
            Hp(id, 600, 3_500);
        }

        foreach (var id in players)
            Hp(id, 1_000, 4_500);
        fixture.AppendSceneDamage(100, 900_002, 11000010, 500, 5_000, ++flush);

        fixture.ViewModel.RefreshCombatStatsForTesting();

        var fight = fixture.ViewModel.CurrentBossFight;
        Assert.Equal(rows, fight.Rows.Count);
        Assert.Equal((800d, 800d, 1d), (fight.Sum.UnhealedHealthSeconds, fight.Sum.DamageTaken, fight.Sum.RecoveryTime));
        Assert.Equal((800d, 1d), (fixture.ViewModel.TotalUnhealedHealthSeconds, fixture.ViewModel.TotalRecoveryTime));
        if (scope is CombatantStatisticsScope.Force or CombatantStatisticsScope.All)
            Assert.Equal(400, fight.Rows.Single(static row => row.Id == 300).UnhealedHealthSeconds);

        // A direct HP update with the max HP (0x008D), as the game sends for anyone in sight.
        void Hp(int id, long hp, long at) =>
            fixture.CreateLiveSink().AppendNpcHp(SyntheticObservationExtensions.Source(fixture.SceneStartedMilliseconds + at, 0x008D), id, hp, 1_000);
    }

    // The Sum row and the bottom bar's UHS* and Rec.* add up whose missing HP counted (MainViewModel.InHealerGroup), not who
    // is you or of your party now: the same pull, and you log in again on 105 before your new id did anything, so the
    // registry has your earlier id 100 as you no more, though it counted all through (GroupPresence; its party row keeps it
    // of your party). Ijkl (300), of the force's other party, counted too (build 124, as an entry saved by 1.0.122 did), and
    // the entry here has UHS for Mnop (400) too, whom no one counted: both stay out and your earlier id in, live and in the
    // entry, 800 over 800.
    [Fact]
    public async Task The_Sum_And_The_Bottom_Bar_Add_Up_Whose_Missing_Hp_Counted()
    {
        var older = MainViewModelCombatantFilterTests.MainViewModelFixture.Create();
        older.AppendSceneIdentity(100, "Abcd", isLocalPlayer: true);
        older.AppendSceneIdentity(200, "Efgh");
        older.AppendSceneIdentity(300, "Ijkl");
        older.AppendSceneIdentity(400, "Mnop");
        older.AppendScenePlayerGroupMember(100, PlayerGroupMembership.Party(1));
        older.AppendScenePlayerGroupMember(100, PlayerGroupMembership.Force(0, 1, 1));
        older.AppendScenePlayerGroupMember(200, PlayerGroupMembership.Party(2));
        older.AppendScenePlayerGroupMember(200, PlayerGroupMembership.Force(0, 1, 2));
        older.AppendScenePlayerGroupMember(300, PlayerGroupMembership.Force(0, 2, 1));
        int[] players = [100, 200, 300, 400];
        foreach (var id in players)
            Hp(id, 1_000, 1_000);
        older.AppendSceneBossFocus(900_002, "Scene Boss", 50_000, 50_000, 2_500);
        var flush = 0;
        foreach (var id in players)
            older.AppendSceneDamage(id, 900_002, 11000010, 500, 3_000, ++flush);
        foreach (var id in players)
        {
            older.AppendSceneDamage(900_002, id, 1802520, 400, 3_500, ++flush);
            Hp(id, 600, 3_500);
        }

        foreach (var id in players)
            Hp(id, 1_000, 4_500);
        older.AppendSceneDamage(100, 900_002, 11000010, 500, 5_000, ++flush);
        older.AppendSceneIdentity(105, "Abcd", isLocalPlayer: true);
        older.ViewModel.RefreshCombatStatsForTesting();
        Assert.Equal((800d, 1d), (older.ViewModel.TotalUnhealedHealthSeconds, older.ViewModel.TotalRecoveryTime));
        older.ViewModel.ArchiveCurrentEncounterCommand.Execute(null);

        var entry = await MainViewModelCombatantFilterTests.Resaved(Assert.Single(older.ViewModel.EncounterHistory).Record, static saved =>
        {
            Assert.NotNull(saved["UhsCounted"]!["300"]);
            foreach (var snapshot in saved["BossFights"]!.AsArray().Select(static fight => fight!["Snapshot"]!).Prepend(saved["Snapshot"]!))
            {
                foreach (var row in snapshot["Combatants"]!.AsArray())
                {
                    if (row!["Id"]!.GetValue<int>() == 400)
                    {
                        row["Metrics"]!["UnhealedHealthSeconds"] = 400;
                        row["Metrics"]!["CountedDamageTakenAmount"] = 400;
                    }
                }
            }
        });
        var fixture = MainViewModelCombatantFilterTests.MainViewModelFixture.Create();
        fixture.ViewModel.ImportEncounterHistory([entry]);
        fixture.ViewModel.SelectedEncounterHistory = fixture.ViewModel.EncounterHistory.Single(history => history.Record.Id == entry.Id);
        fixture.ViewModel.RefreshCombatStatsForTesting();

        Assert.Equal([(300, 400d), (400, 400d)], fixture.ViewModel.Combatants.Where(static row => row.Id >= 300).OrderBy(static row => row.Id).Select(static row => (row.Id, row.UnhealedHealthSeconds)));
        Assert.Equal((800d, 1d), (fixture.ViewModel.TotalUnhealedHealthSeconds, fixture.ViewModel.TotalRecoveryTime));
        var sum = fixture.ViewModel.CurrentBossFight.Sum;
        Assert.Equal((800d, 800d, 1d), (sum.UnhealedHealthSeconds, sum.DamageTaken, sum.RecoveryTime));

        void Hp(int id, long hp, long at) =>
            older.CreateLiveSink().AppendNpcHp(SyntheticObservationExtensions.Source(older.SceneStartedMilliseconds + at, 0x008D), id, hp, 1_000);
    }

    // One row is its own sum: no Sum row. A folded fight shows none either, until it's unfolded; nor does any while "Add
    // boss sum row" is off.
    [Fact]
    public void The_Sum_Row_Shows_From_Two_Rows_On_While_The_Fight_Is_Unfolded()
    {
        var fight = Fight(Row(300, damage: 1_000));
        fight.ShowSum = true;
        var changed = new List<string?>();
        fight.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        fight.RefreshSum((0, 0));
        _frameBatch.FlushFrame();
        Assert.False(fight.HasSum);
        Assert.False(fight.IsSumVisible);

        fight.Rows.Add(Row(301, damage: 500));
        fight.RefreshSum((0, 0));
        _frameBatch.FlushFrame();
        Assert.True(fight.IsSumVisible);
        Assert.Equal(1_500, fight.Sum.Damage);
        Assert.Contains(nameof(BossFightViewModel.IsSumVisible), changed);

        changed.Clear();
        fight.IsExpanded = false;
        _frameBatch.FlushFrame();
        Assert.False(fight.IsSumVisible);
        Assert.Contains(nameof(BossFightViewModel.IsSumVisible), changed);

        fight.IsExpanded = true;
        _frameBatch.FlushFrame();
        changed.Clear();
        fight.ShowSum = false;
        _frameBatch.FlushFrame();
        Assert.False(fight.IsSumVisible);
        Assert.Contains(nameof(BossFightViewModel.IsSumVisible), changed);
    }

    // "Add boss sum row" is off at first: the sums are there, the rows aren't shown. Turned on, the current pull's and the
    // list's fights show theirs at once (a fight of the list once it's unfolded); off, they go.
    [Fact]
    public void The_Sum_Row_Shows_Only_With_Add_Boss_Sum_Row_On()
    {
        var fixture = MainViewModelCombatantFilterTests.MainViewModelFixture.Create();
        var viewModel = fixture.ViewModel;
        fixture.AppendSceneNickname(300, "First");
        fixture.AppendSceneNickname(301, "Second");
        fixture.AppendSceneBossFocus(900_002, "Scene Boss", 50_000, 50_000, 2_500);
        fixture.AppendSceneDamage(300, 900_002, 11000010, 1_000, 3_000, 1);
        fixture.AppendSceneDamage(301, 900_002, 11000010, 3_000, 3_100, 2);
        fixture.AppendSceneHp(900_002, 46_000, 3_200, 3);
        fixture.AppendSceneHp(900_002, 50_000, 9_000, 4);
        fixture.AppendSceneDamage(300, 900_002, 11000010, 500, 15_000, 5);
        fixture.AppendSceneDamage(301, 900_002, 11000010, 1_500, 15_100, 6);
        viewModel.RefreshCombatStatsForTesting();
        var (current, wipe) = (viewModel.CurrentBossFight, Assert.Single(viewModel.BossFights));
        wipe.IsExpanded = true;

        Assert.False(fixture.Settings.ShowBossSumRow);
        Assert.True(current.HasSum && wipe.HasSum);
        Assert.False(current.IsSumVisible || wipe.IsSumVisible);

        fixture.Settings.ShowBossSumRow = true;
        Assert.True(current.IsSumVisible && wipe.IsSumVisible);

        fixture.Settings.ShowBossSumRow = false;
        Assert.False(current.IsSumVisible || wipe.IsSumVisible);
    }

    // Live, the current pull's Sum row follows its rows and the wipe in the list keeps its own; a history entry's fights
    // get theirs when it's opened, filled fresh from the archive. The wipe's add went to Second (a kill).
    [Fact]
    public void Every_Boss_Fight_Gets_Its_Sum_Live_And_In_A_History_Entry()
    {
        var fixture = MainViewModelCombatantFilterTests.MainViewModelFixture.Create();
        var viewModel = fixture.ViewModel;
        fixture.AppendSceneNickname(300, "First");
        fixture.AppendSceneNickname(301, "Second");
        fixture.AppendSceneBossFocus(900_002, "Scene Boss", 50_000, 50_000, 2_500);
        fixture.AppendSceneDamage(300, 900_002, 11000010, 1_000, 3_000, 1);
        fixture.AppendSceneDamage(301, 900_002, 11000010, 3_000, 3_100, 2);
        fixture.AppendSceneHp(900_002, 46_000, 3_200, 3);
        fixture.AppendSceneNpc(900_100, 2_100_352, NpcKind.Monster);
        fixture.AppendSceneHp(900_100, 1_000, 3_300, 8);
        fixture.AppendSceneDamage(301, 900_100, 11000010, 1_000, 3_400, 9);
        fixture.AppendSceneHp(900_100, 0, 3_400, 10);
        fixture.AppendSceneHp(900_002, 50_000, 9_000, 4);
        fixture.AppendSceneDamage(300, 900_002, 11000010, 500, 15_000, 5);
        fixture.AppendSceneDamage(301, 900_002, 11000010, 1_500, 15_100, 6);
        viewModel.RefreshCombatStatsForTesting();

        AssertSum(Assert.Single(viewModel.BossFights), damage: 4_000, bossShare: 0.08, kills: 1);
        AssertSum(viewModel.CurrentBossFight, damage: 2_000, bossShare: 0.04, kills: 0);

        fixture.AppendSceneDamage(301, 900_002, 11000010, 1_000, 16_000, 7);
        viewModel.RefreshCombatStatsForTesting();
        AssertSum(viewModel.CurrentBossFight, damage: 3_000, bossShare: 0.06, kills: 0);

        viewModel.ArchiveCurrentEncounterCommand.Execute(null);
        var history = Assert.Single(viewModel.EncounterHistory);
        viewModel.ReturnToLiveCommand.Execute(null);
        Assert.Empty(viewModel.BossFights);

        viewModel.SelectedEncounterHistory = history;

        List<BossFightViewModel> shown = [.. viewModel.BossFights];
        if (viewModel.CurrentBossFight.IsVisible)
            shown.Add(viewModel.CurrentBossFight);
        Assert.Equal(2, shown.Count);
        AssertSum(shown[0], damage: 4_000, bossShare: 0.08, kills: 1);
        AssertSum(shown[1], damage: 3_000, bossShare: 0.06, kills: 0);

        static void AssertSum(BossFightViewModel fight, double damage, double bossShare, double kills)
        {
            Assert.Equal(2, fight.Rows.Count);
            Assert.True(fight.HasSum);
            Assert.Equal(damage, fight.Sum.Damage);
            Assert.Equal(fight.Rows.Sum(static row => row.DamagePerSecond), fight.Sum.DamagePerSecond, 6);
            Assert.Equal(bossShare, fight.Sum.BossShareRatio, 6);
            Assert.Equal(kills, fight.Sum.Kills);
        }
    }

    private BossFightViewModel Fight(params CombatantRowViewModel[] rows)
    {
        var fight = new BossFightViewModel(_frameBatch, new CombatantColumnLayoutViewModel(_frameBatch), 0, isExpanded: true);
        foreach (var row in rows)
            fight.Rows.Add(row);
        return fight;
    }

    private CombatantRowViewModel Row(int id, double dps = 0, double damage = 0, double hps = 0, double healing = 0, double taken = 0, double uhs = 0,
        double aggro = 0, double stagger = 0, double boss = 0, double kills = 0, double lastHits = 0, double credited = 0, double deaths = 0)
    {
        var row = new CombatantRowViewModel(_frameBatch, new CombatantColumnLayoutViewModel(_frameBatch), id, null, dps, hps, damage, healing, taken, uhs)
        {
            AggroShare = aggro,
            StaggerShare = stagger,
            Kills = kills,
            LastHits = lastHits,
            Credited = credited,
            Deaths = deaths,
        };
        row.UpdateBossShare(boss);
        return row;
    }
}
