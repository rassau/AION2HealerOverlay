using Cloris.Aion2Flow.SceneRuntime.Identity;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.ViewModels;
using Fixture = Cloris.Aion2Flow.Tests.App.MainViewModelCombatantFilterTests.MainViewModelFixture;

namespace Cloris.Aion2Flow.Tests.Services;

// The solo meter (Settings → DPS meter → Solo content DPS meter, build 144): a table you fight alone shows a row for each of
// your skills in place of its players (MainViewModel.RefreshSkills), the players' rows worked out as ever. Abcd (300) is
// you, a Cleric with two attacks and a heal; Efgh (301) a member of your party, Ijkl (302) and Mnop (303) strangers. It
// opens no window, so it runs with the windowless tests; each change is followed by the poll's refresh and a setting's.
public sealed class SoloMeterTests
{
    private const int You = 300, Mate = 301, Stranger = 302, Healer = 303;
    private const int Boss = 900_002, Mob = 900_003;
    // Slash at its level 3: its row is the skill's, as in the details (SlashRow).
    private const int Strike = 11000010, Slash = 11390030, SlashRow = 11390000, Heal = 17000010;

    // Alone a row for each skill, the most DPS first (a heal's row last), with a bar against the highest; they add up to
    // your row, which stays in the table for the bottom bar.
    [Fact]
    public void Alone_The_Overview_Shows_A_Row_For_Each_Of_Your_Skills()
    {
        var fixture = Alone();
        var meter = fixture.ViewModel;
        fixture.Settings.IncludeOverhealing = true;
        fixture.Settings.ToggleFooterColumn(CombatantSortMetric.TotalDamage);
        fixture.AppendSceneDamage(You, Mob, Strike, 1_000, 1_000, 1);
        fixture.AppendSceneDamage(You, Mob, Slash, 3_000, 2_000, 2);
        fixture.AppendSceneHealing(You, You, Heal, 500, 3_000, 3);
        fixture.AppendSceneDamage(You, Mob, Strike, 1_000, 5_000, 4);
        Count(fixture);

        Assert.True(meter.ShowsSkills);
        Assert.Same(meter.Skills.Rows, meter.SkillRows);
        Assert.Same(meter.CombatantColumns, meter.SkillHeads);
        Assert.True(meter.CombatantColumns.ShowsSkillTables);
        Assert.Equal(SettingsFlyoutViewModel.DefaultSoloColumns, meter.CombatantColumns.SkillColumns);
        var skills = meter.Skills.Rows;
        Assert.Equal([SlashRow, Strike, Heal], skills.Select(static skill => skill.SkillCode));
        Assert.Equal([3_000L, 2_000L, 0L], skills.Select(static skill => skill.TotalAmount));
        Assert.Equal(500L, skills[2].Healing);
        Assert.Equal(1d, skills[0].BarSegment!.Value.Ratio, 6);
        Assert.Equal(2d / 3, skills[1].BarSegment!.Value.Ratio, 6);
        Assert.Null(skills[2].BarSegment);
        var own = Assert.Single(meter.Combatants);
        Assert.Equal(own.Damage, (double)skills.Sum(static skill => skill.TotalAmount));
        Assert.Equal(own.DamagePerSecond, skills.Sum(static skill => skill.DamagePerSecond), 6);
        Assert.Equal(own.Healing, (double)skills.Sum(static skill => skill.Healing));
        Assert.Same(own, meter.OwnRow);
    }

    // Live a table waits until it has run 3 seconds (a group's pull starts with one player's hit), a pull from its first
    // blow; before that the players.
    [Fact]
    public void A_Live_Table_Shows_Your_Skills_Once_It_Has_Run_3_Seconds()
    {
        var fixture = Alone();
        var meter = fixture.ViewModel;
        fixture.AppendSceneDamage(You, Mob, Strike, 1_000, 1_000, 1);
        fixture.AppendSceneDamage(You, Mob, Strike, 1_000, 2_500, 2);
        Count(fixture);
        Assert.False(meter.ShowsSkills);
        Assert.Null(meter.SkillRows);
        Assert.Null(meter.SkillHeads);
        Assert.Empty(meter.Skills.Rows);
        Assert.False(meter.CombatantColumns.ShowsSkillTables);

        fixture.AppendSceneDamage(You, Mob, Strike, 1_000, 4_000, 3);
        Count(fixture);
        Assert.True(meter.ShowsSkills);
        Assert.Equal(3_000L, Assert.Single(meter.Skills.Rows).TotalAmount);

        fixture.AppendSceneBossFocus(Boss, "Scene Boss", 50_000, 50_000, 5_500);
        fixture.AppendSceneDamage(You, Boss, Strike, 1_000, 6_000, 4);
        fixture.AppendSceneDamage(You, Boss, Strike, 1_000, 7_000, 5);
        Count(fixture);
        var fight = meter.CurrentBossFight;
        Assert.True(fight.IsVisible);
        Assert.False(fight.ShowsSkills);
        Assert.True(fight.IsPlayerListVisible);
        Assert.Null(fight.SkillRows);
        Assert.Empty(fight.Skills.Rows);

        fixture.AppendSceneDamage(You, Boss, Strike, 1_000, 9_500, 6);
        Count(fixture);
        Assert.True(fight.ShowsSkills);
        Assert.False(fight.IsPlayerListVisible);
        Assert.Same(fight.Skills.Rows, fight.SkillRows);
        Assert.Equal(3_000L, Assert.Single(fight.Skills.Rows).TotalAmount);
    }

    // The live poll counts a table that only grew at most every 500 ms; what that puts off shows by the first poll after,
    // also without a change to bring it (a fight's last blows).
    [Fact]
    public void What_The_Poll_Put_Off_Shows_Once_Half_A_Second_Is_Past()
    {
        var fixture = Alone();
        var meter = fixture.ViewModel;
        meter.IsCapturing = true;
        fixture.AppendSceneDamage(You, Mob, Strike, 1_000, 1_000, 1);
        fixture.AppendSceneDamage(You, Mob, Strike, 1_000, 4_000, 2);
        Count(fixture);
        Assert.Equal(2_000L, Assert.Single(meter.Skills.Rows).TotalAmount);

        fixture.AppendSceneDamage(You, Mob, Strike, 1_000, 5_000, 3);
        meter.RefreshCombatStatsForTesting();
        Thread.Sleep(600);
        meter.ProcessUiFrameForTesting();
        Assert.Equal(3_000L, Assert.Single(meter.Skills.Rows).TotalAmount);
    }

    // A member of your party who healed you before the pull: the overview and the pull, yours alone, show the players, also
    // once the pull is 3 seconds old.
    [Fact]
    public void A_Party_Member_Before_The_Pull_Keeps_The_Players_Of_Your_Pull()
    {
        var fixture = Alone();
        var meter = fixture.ViewModel;
        fixture.AppendSceneIdentity(Mate, "Efgh");
        fixture.AppendScenePlayerGroupMember(You, PlayerGroupMembership.Party(1));
        fixture.AppendScenePlayerGroupMember(Mate, PlayerGroupMembership.Party(2));
        fixture.AppendSceneHealing(Mate, You, Heal, 400, 1_000, 1);
        fixture.AppendSceneBossFocus(Boss, "Scene Boss", 50_000, 50_000, 5_500);
        fixture.AppendSceneDamage(You, Boss, Strike, 1_000, 6_000, 2);
        Count(fixture);
        Assert.True(meter.CurrentBossFight.IsVisible);
        Assert.False(meter.CurrentBossFight.ShowsSkills);

        fixture.AppendSceneDamage(You, Boss, Strike, 1_000, 10_000, 3);
        Count(fixture);
        Assert.Equal([You], meter.CurrentBossFight.Rows.Select(static row => row.Id));
        Assert.False(meter.CurrentBossFight.ShowsSkills);
        Assert.False(meter.ShowsSkills);
        Assert.False(meter.CombatantColumns.ShowsSkillTables);
    }

    // A stranger's heal never counts, their damage only while the Statistics scope lists them: under All (at first) the
    // players come back, under Party your skills.
    [Fact]
    public void A_Strangers_Damage_Counts_Only_While_The_Statistics_Scope_Lists_Them()
    {
        var fixture = Alone();
        var meter = fixture.ViewModel;
        fixture.AppendSceneIdentity(Stranger, "Ijkl", characterClass: CharacterClass.Gladiator);
        fixture.AppendSceneIdentity(Healer, "Mnop", characterClass: CharacterClass.Cleric);
        fixture.AppendSceneDamage(You, Mob, Strike, 1_000, 1_000, 1);
        fixture.AppendSceneHealing(Healer, You, Heal, 400, 2_000, 2);
        fixture.AppendSceneDamage(You, Mob, Strike, 1_000, 5_000, 3);
        Count(fixture);
        Assert.Equal(2, meter.Combatants.Count);
        Assert.True(meter.ShowsSkills);

        fixture.AppendSceneDamage(Stranger, Mob, Strike, 500, 5_500, 4);
        Count(fixture);
        Assert.False(meter.ShowsSkills);
        Assert.Empty(meter.Skills.Rows);

        fixture.Settings.CombatantStatisticsScope = CombatantStatisticsScope.Party;
        Count(fixture);
        Assert.Equal([You], meter.Combatants.Select(static row => row.Id));
        Assert.True(meter.ShowsSkills);
        Assert.Equal(2_000L, Assert.Single(meter.Skills.Rows).TotalAmount);
    }

    // A member of your party in the table, though they only healed you, brings the players back whatever the scope.
    [Theory]
    [InlineData(CombatantStatisticsScope.All)]
    [InlineData(CombatantStatisticsScope.Self)]
    [InlineData(CombatantStatisticsScope.Party)]
    [InlineData(CombatantStatisticsScope.Force)]
    public void A_Member_Of_Your_Group_Brings_The_Players_Back_Under_Every_Scope(CombatantStatisticsScope scope)
    {
        var fixture = Alone();
        var meter = fixture.ViewModel;
        fixture.Settings.CombatantStatisticsScope = scope;
        fixture.AppendSceneDamage(You, Mob, Strike, 1_000, 1_000, 1);
        fixture.AppendSceneDamage(You, Mob, Strike, 1_000, 5_000, 2);
        Count(fixture);
        Assert.True(meter.ShowsSkills);

        fixture.AppendSceneIdentity(Mate, "Efgh");
        fixture.AppendScenePlayerGroupMember(Mate, PlayerGroupMembership.Party(2));
        fixture.AppendSceneHealing(Mate, You, Heal, 400, 5_200, 3);
        Count(fixture);
        Assert.False(meter.ShowsSkills);
        Assert.False(meter.CombatantColumns.ShowsSkillTables);
    }

    // A pull counts your damage on its boss only, as its rows do, so its skills add up to your row of the pull (an add hit
    // in it left out); the overview all of it. Another player's hit on a mob after the kill turns the overview to the
    // players; the pull keeps your skills, and the meter its width.
    [Fact]
    public void A_Boss_Fight_Counts_Your_Skills_On_Its_Boss_The_Overview_All_Of_Them()
    {
        var fixture = Alone();
        var meter = fixture.ViewModel;
        fixture.AppendSceneDamage(You, Mob, Strike, 700, 1_000, 1);
        fixture.AppendSceneBossFocus(Boss, "Scene Boss", 50_000, 50_000, 5_500);
        fixture.AppendSceneDamage(You, Boss, Strike, 1_000, 6_000, 2);
        fixture.AppendSceneDamage(You, Mob, Slash, 900, 7_000, 3);
        fixture.AppendSceneDamage(You, Boss, Slash, 2_000, 9_500, 4);
        fixture.AppendSceneHp(Boss, 0, 10_000, 5);
        Count(fixture);

        var fight = meter.CurrentBossFight;
        Assert.True(fight.ShowsSkills);
        var own = Assert.Single(fight.Rows);
        Assert.Equal(3_000d, own.Damage);
        Assert.Equal(own.Damage, (double)fight.Skills.Rows.Sum(static skill => skill.TotalAmount));
        Assert.Equal([SlashRow, Strike], fight.Skills.Rows.Select(static skill => skill.SkillCode));
        Assert.False(fight.IsSumVisible);
        Assert.True(meter.ShowsSkills);
        Assert.Equal(4_600d, Assert.Single(meter.Combatants).Damage);
        Assert.Equal(4_600L, meter.Skills.Rows.Sum(static skill => skill.TotalAmount));

        fixture.AppendSceneIdentity(Stranger, "Ijkl");
        fixture.AppendSceneDamage(Stranger, Mob, Strike, 500, 11_000, 6);
        Count(fixture);
        Assert.False(meter.ShowsSkills);
        Assert.True(fight.ShowsSkills);
        Assert.True(meter.CombatantColumns.ShowsSkillTables);
    }

    // A training dummy pull of yours shows your skills at once, also in a group and with your party member in it; the
    // overview the players.
    [Fact]
    public void A_Training_Dummy_Pull_Shows_Your_Skills_At_Once_Also_In_A_Group()
    {
        const int dummy = 900_005, dummyNpcCode = 2_400_032;
        var fixture = Alone();
        var meter = fixture.ViewModel;
        fixture.AppendSceneIdentity(Mate, "Efgh");
        fixture.AppendScenePlayerGroupMember(Mate, PlayerGroupMembership.Party(2));
        fixture.AppendSceneHealing(Mate, You, Heal, 400, 1_000, 1);
        fixture.AppendSceneBossFocus(dummy, dummyNpcCode, NpcKind.TrainingDummy, 80_000, 100_000, 1_500);
        fixture.AppendSceneDamage(You, dummy, Strike, 1_000, 2_000, 2);
        fixture.AppendSceneHealing(Mate, You, Heal, 400, 2_500, 3);
        Count(fixture);

        var pull = meter.CurrentBossFight;
        Assert.True(pull.IsVisible);
        Assert.True(pull.ShowsSkills);
        Assert.Equal(1_000L, Assert.Single(pull.Skills.Rows).TotalAmount);
        Assert.False(meter.ShowsSkills);
        Assert.True(meter.CombatantColumns.ShowsSkillTables);
    }

    // Boss battles only: its table is the boss fight, alone your skills; another player's hit on the boss brings the players.
    [Fact]
    public void Boss_Battles_Only_Shows_Your_Skills_While_You_Fight_Its_Boss_Alone()
    {
        var fixture = Fixture.Create(SceneKind.Boss);
        var meter = fixture.ViewModel;
        fixture.AppendSceneIdentity(You, "Abcd", isLocalPlayer: true, characterClass: CharacterClass.Cleric);
        fixture.AppendSceneBossFocus(Boss, "Scene Boss", 50_000, 50_000, 500);
        fixture.AppendSceneDamage(You, Boss, Strike, 1_000, 1_000, 1);
        fixture.AppendSceneDamage(You, Boss, Strike, 1_000, 5_000, 2);
        Count(fixture);
        Assert.True(meter.ShowsSkills);
        Assert.Equal(2_000L, Assert.Single(meter.Skills.Rows).TotalAmount);

        fixture.AppendSceneIdentity(Stranger, "Ijkl");
        fixture.AppendSceneDamage(Stranger, Boss, Strike, 500, 5_500, 3);
        Count(fixture);
        Assert.False(meter.ShowsSkills);
    }

    // Always show Solo content DPS meter: every table your skills at once, in company too; your character unknown, none.
    [Fact]
    public void Always_Shows_Your_Skills_In_Every_Table_At_Once()
    {
        var fixture = Alone();
        var meter = fixture.ViewModel;
        fixture.Settings.AlwaysShowSoloMeter = true;
        fixture.AppendSceneIdentity(Stranger, "Ijkl");
        fixture.AppendSceneDamage(Stranger, Mob, Strike, 500, 900, 1);
        fixture.AppendSceneBossFocus(Boss, "Scene Boss", 50_000, 50_000, 950);
        fixture.AppendSceneDamage(You, Boss, Strike, 1_000, 1_000, 2);
        fixture.AppendSceneDamage(Stranger, Boss, Strike, 500, 1_100, 3);
        Count(fixture);
        Assert.Equal(2, meter.Combatants.Count);
        Assert.True(meter.ShowsSkills);
        Assert.Equal(1_000L, Assert.Single(meter.Skills.Rows).TotalAmount);
        Assert.True(meter.CurrentBossFight.ShowsSkills);
        Assert.Equal(1_000L, Assert.Single(meter.CurrentBossFight.Skills.Rows).TotalAmount);

        var unknown = Fixture.Create();
        unknown.Settings.AlwaysShowSoloMeter = true;
        unknown.AppendSceneNickname(Stranger, "Ijkl");
        unknown.AppendSceneDamage(Stranger, Mob, Strike, 500, 1_000, 1);
        Count(unknown);
        Assert.True(unknown.ViewModel.ShowsSkills);
        Assert.NotNull(unknown.ViewModel.SkillRows);
        Assert.Empty(unknown.ViewModel.Skills.Rows);
    }

    // A history entry shows your skills as the live meter did; the tour's example entry keeps its players, also with Always.
    [Fact]
    public void A_History_Entry_Shows_Your_Skills_As_Live_But_The_Tour_Keeps_Its_Players()
    {
        var fixture = Alone();
        var meter = fixture.ViewModel;
        fixture.AppendSceneDamage(You, Mob, Strike, 1_000, 1_000, 1);
        fixture.AppendSceneDamage(You, Mob, Slash, 3_000, 2_000, 2);
        fixture.AppendSceneBossFocus(Boss, "Scene Boss", 50_000, 50_000, 2_500);
        fixture.AppendSceneDamage(You, Boss, Strike, 2_000, 3_000, 3);
        fixture.AppendSceneDamage(You, Boss, Slash, 500, 6_500, 4);
        Count(fixture);
        var (overview, pull) = (Skills(meter.Skills), Skills(Pull(meter).Skills));
        Assert.Equal([(SlashRow, 3_500L, 2), (Strike, 3_000L, 2)], overview);
        Assert.Equal([(Strike, 2_000L, 1), (SlashRow, 500L, 1)], pull);

        meter.ArchiveCurrentEncounterCommand.Execute(null);
        Assert.True(meter.IsViewingArchivedEncounter);
        Assert.True(meter.ShowsSkills);
        Assert.Equal(overview, Skills(meter.Skills));
        Assert.True(Pull(meter).ShowsSkills);
        Assert.Equal(pull, Skills(Pull(meter).Skills));

        fixture.Settings.AlwaysShowSoloMeter = true;
        meter.ShowHistoryEntry(TutorialDemoScene.Build(DateTimeOffset.Now - TutorialDemoScene.Length).Record);
        Assert.NotEmpty(meter.Combatants);
        Assert.False(meter.ShowsSkills);
        Assert.False(meter.CurrentBossFight.ShowsSkills);
        Assert.All(meter.BossFights, static fight => Assert.False(fight.ShowsSkills));
        Assert.False(meter.CombatantColumns.ShowsSkillTables);
    }

    // Your skills' healing adds up to your row's, the HP restored with overhealing off (300 of the 400, then nothing at full
    // HP), all of it on.
    [Theory]
    [InlineData(false, 300d)]
    [InlineData(true, 800d)]
    public void Your_Skills_Healing_Adds_Up_To_Your_Rows_With_Or_Without_Overhealing(bool includeOverhealing, double healing)
    {
        var fixture = Alone();
        var meter = fixture.ViewModel;
        fixture.Settings.IncludeOverhealing = includeOverhealing;
        fixture.AppendSceneDamage(You, Mob, Strike, 500, 1_000, 1);
        fixture.AppendSceneHp(You, 1_000, 3_100, 2);
        fixture.AppendSceneHealing(You, You, Heal, 400, 3_200, 3);
        fixture.AppendSceneHp(You, 1_300, 3_250, 4);
        fixture.AppendSceneHealing(You, You, Heal, 400, 4_000, 5);
        fixture.AppendSceneDamage(You, Mob, Strike, 500, 5_000, 6);
        Count(fixture);

        var own = Assert.Single(meter.Combatants);
        Assert.Equal(healing, own.Healing);
        Assert.Equal(own.Healing, (double)meter.Skills.Rows.Sum(static skill => skill.Healing));
        Assert.Equal(own.Damage, (double)meter.Skills.Rows.Sum(static skill => skill.TotalAmount));
    }

    // A click on a skill opens your details for its table: your row of the overview, of the pull (MainWindow.SkillRowTapped).
    [Fact]
    public void A_Skill_Row_Opens_Your_Details_For_Its_Table()
    {
        var fixture = Alone();
        var meter = fixture.ViewModel;
        fixture.AppendSceneDamage(You, Mob, Strike, 700, 1_000, 1);
        fixture.AppendSceneBossFocus(Boss, "Scene Boss", 50_000, 50_000, 5_500);
        fixture.AppendSceneDamage(You, Boss, Strike, 1_000, 6_000, 2);
        fixture.AppendSceneDamage(You, Boss, Strike, 1_000, 9_500, 3);
        Count(fixture);

        Assert.Same(Assert.Single(meter.Combatants), meter.OwnRowOf(Assert.Single(meter.Skills.Rows)));
        var fight = meter.CurrentBossFight;
        Assert.Same(Assert.Single(fight.Rows), meter.OwnRowOf(Assert.Single(fight.Skills.Rows)));
        Assert.Null(meter.OwnRowOf(new SkillMeterRowViewModel(new UiFrameBatchService(), meter.CombatantColumns) { BaseKey = fight.Skills.Rows[0].BaseKey }));
    }

    // The meter is as wide as the skill tables' columns make it while one shows (56 a column past the first two), as before
    // once none does; a reset empties the overview's.
    [Fact]
    public void Skill_Tables_Widen_The_Meter_While_One_Shows()
    {
        var columns = new CombatantColumnLayoutViewModel(new UiFrameBatchService());
        columns.SetSkillColumns(SettingsFlyoutViewModel.DefaultSoloColumns);
        Assert.Equal(334d, columns.OverlayWidth);
        columns.ShowsSkillTables = true;
        Assert.Equal(670d, columns.OverlayWidth);
        columns.SetSkillColumns([SkillColumn.DamagePerSecond]);
        Assert.Equal(334d, columns.OverlayWidth);

        var fixture = Alone();
        var meter = fixture.ViewModel;
        fixture.AppendSceneDamage(You, Mob, Strike, 1_000, 1_000, 1);
        fixture.AppendSceneDamage(You, Mob, Strike, 1_000, 5_000, 2);
        Count(fixture);
        Assert.True(meter.CombatantColumns.ShowsSkillTables);
        Assert.Equal(670d, meter.CombatantColumns.OverlayWidth);

        fixture.AppendSceneIdentity(Stranger, "Ijkl");
        fixture.AppendSceneDamage(Stranger, Mob, Strike, 500, 5_500, 3);
        Count(fixture);
        Assert.False(meter.CombatantColumns.ShowsSkillTables);
        Assert.True(meter.CombatantColumns.OverlayWidth < 670d);

        var again = Alone();
        again.AppendSceneDamage(You, Mob, Strike, 1_000, 1_000, 1);
        again.AppendSceneDamage(You, Mob, Strike, 1_000, 5_000, 2);
        Count(again);
        Assert.True(again.ViewModel.ShowsSkills);
        again.ViewModel.ResetCommand.Execute(null);
        Assert.False(again.ViewModel.ShowsSkills);
        Assert.Empty(again.ViewModel.Skills.Rows);
        Assert.False(again.ViewModel.CombatantColumns.ShowsSkillTables);
    }

    private static Fixture Alone()
    {
        var fixture = Fixture.Create();
        fixture.AppendSceneIdentity(You, "Abcd", isLocalPlayer: true, characterClass: CharacterClass.Cleric);
        return fixture;
    }

    // The live poll's refresh, then a setting's (which the app posts; the poll counts a table that only grew every 500 ms).
    private static void Count(Fixture fixture)
    {
        fixture.ViewModel.RefreshCombatStatsForTesting();
        fixture.ViewModel.RefreshDisplayedSnapshotForTesting();
    }

    // The pull under the bar, or in the list once its boss left it.
    private static BossFightViewModel Pull(MainViewModel meter) => meter.CurrentBossFight.IsVisible ? meter.CurrentBossFight : Assert.Single(meter.BossFights);

    private static (int Skill, long Damage, int Hits)[] Skills(SkillTable table) =>
        [.. table.Rows.Select(static skill => (skill.SkillCode, skill.TotalAmount, skill.Hits))];
}
