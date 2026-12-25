using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.Tests.Support;
using Cloris.Aion2Flow.ViewModels;
using Fixture = Cloris.Aion2Flow.Tests.App.MainViewModelCombatantFilterTests.MainViewModelFixture;

namespace Cloris.Aion2Flow.Tests.Services;

// The pace line on a boss's HP bar, how long the boss will be enraged (build 151) and when it dies (build 152). It opens no
// window, so it runs with the windowless tests; the refresh a setting posts doesn't run here, so each change is followed by
// one.
public sealed class PaceLineTests
{
    private const long Started = 1_798_200_000_000;

    // 240 s: the line goes down evenly from full HP to none. The boss at 80 % after a minute would live 5 minutes, so it's
    // enraged for one; at 75 % it dies just in time, 3 minutes from now. In the first 10 s and before anyone hurt it nothing is
    // said.
    [Theory]
    [InlineData(0, 100, 1, "")]
    [InlineData(5_000, 90, 0.979, "")]
    [InlineData(10_000, 90, 0.958, "Dies 1m 30s")]
    [InlineData(60_000, 80, 0.75, "Enrage 1m 00s")]
    [InlineData(60_000, 75, 0.75, "Dies 3m 00s")]
    [InlineData(60_000, 52, 0.75, "Dies 1m 05s")]
    [InlineData(60_000, 40, 0.75, "Dies 40s")]
    [InlineData(60_000, 100, 0.75, "")]
    [InlineData(60_000, 98, 0.75, "Enrage 46m 00s")]
    [InlineData(60_000, 99, 0.75, "Enrage 60m+")]
    [InlineData(220_000, 0, 0.083, "")]
    [InlineData(230_000, 1, 0.042, "Dies 2s")]
    [InlineData(239_000, 1, 0.004, "Enrage 1s")]
    [InlineData(240_000, 20, 0, "Enrage 1m 00s")]
    [InlineData(300_000, 5, 0, "Enrage 1m 16s")]
    public void The_Line_And_The_Time_Beside_It(long elapsed, long hp, double line, string text)
    {
        var boss = Boss(hp);
        Pull(boss, 1, 240_000);

        boss.RefreshPace(Started + elapsed);

        Assert.Equal((line, text, text.Length > 0, text.StartsWith("Enrage", StringComparison.Ordinal), "Limit 4:00"),
            (boss.PaceRatio, boss.PaceText, boss.HasPaceText, boss.IsTooSlow, boss.PaceTip));
    }

    // Without a time limit the boss is never too late, however slowly it dies. One that others had brought down to half before
    // the pull lost a fifth of that in a minute: it has four left, and the line starts where its HP did.
    [Theory]
    [InlineData(1, 0, 80, 0, "Dies 4m 00s")]
    [InlineData(1, 0, 95, 0, "Dies 19m 00s")]
    [InlineData(0.5, 0, 40, 0, "Dies 4m 00s")]
    [InlineData(0.5, 300_000, 40, 0.4, "Dies 4m 00s")]
    [InlineData(0.5, 240_000, 40, 0.375, "Enrage 1m 00s")]
    [InlineData(0.5, 0, 50, 0, "")]
    public void Without_A_Limit_And_From_Less_Than_Full_HP(double hpThen, long limit, long hp, double line, string text)
    {
        var boss = Boss(hp);
        Pull(boss, hpThen, limit);

        boss.RefreshPace(Started + 60_000);

        Assert.Equal((line, text, limit > 0), (boss.PaceRatio, boss.PaceText, boss.PaceTip is not null));
    }

    // The text goes by the second, not by every poll; the line and the fight's end show at once.
    [Fact]
    public void The_Text_Is_Worked_Out_Once_A_Second()
    {
        var boss = Boss(80);
        Pull(boss, 1, 240_000);
        boss.RefreshPace(Started + 60_000);
        boss.Update(300, 0, 1, 70, 100, hasHp: true, hasMaxHp: true);

        boss.RefreshPace(Started + 60_900);
        Assert.Equal((0.746, "Enrage 1m 00s", true), (boss.PaceRatio, boss.PaceText, boss.IsTooSlow));
        boss.RefreshPace(Started + 61_000);
        Assert.Equal(("Dies 2m 22s", false), (boss.PaceText, boss.IsTooSlow));

        boss.Update(300, 0, 1, 80, 100, hasHp: true, hasMaxHp: true);
        boss.RefreshPace(Started + 62_000);
        Assert.Equal("Enrage 1m 10s", boss.PaceText);
        boss.SetPull(0, 1, 0, "Limit {0}", "Dies {0}", "Enrage {0}");
        boss.RefreshPace(Started + 62_040);
        Assert.Equal((0, string.Empty, false, null), (boss.PaceRatio, boss.PaceText, boss.IsTooSlow, boss.PaceTip));
    }

    // A boss without a time limit of the game's has no line, only the time until it dies, or goes by the Boss time limit
    // setting from the pull's first hit. The line goes by the clock, whether or not anything comes in.
    [Fact]
    public void Without_A_Limit_Of_The_Games_The_Line_Goes_By_The_Setting()
    {
        var fixture = Fight(null);
        Assert.Equal((0, "擊殺還需 4m 00s", null), Shown(fixture, 66_000));

        // 80 % left after one minute of five: right on pace.
        fixture.Settings.BossTimeLimitMinutes = 5;
        var (line, text, tip) = Shown(fixture, 66_000);
        Assert.Equal((0.8, "擊殺還需 4m 00s"), (line, text));
        Assert.Contains("5:00", tip);
        Assert.False(fixture.ViewModel.CurrentBossFight.IsBehind);

        fixture.Clock.Now = fixture.SceneStarted.AddMilliseconds(69_600);
        fixture.ViewModel.ProcessUiFrameForTesting();
        Assert.Equal(0.788, Assert.Single(fixture.ViewModel.BossFocuses).PaceRatio);
    }

    // The game's own limit counts before the setting, for the DPS check too. The setting hides the line, and it ends with the
    // fight; a history entry shows none, nor does a bar whose boss's max HP isn't known.
    [Fact]
    public void The_Line_Goes_By_The_Games_Limit_While_The_Fight_Is_On()
    {
        var fixture = Fight(240_000);
        var (meter, settings) = (fixture.ViewModel, fixture.Settings);
        settings.BossTimeLimitMinutes = 5;

        // 80 % left after one minute of four: the boss would live for five.
        var (line, text, tip) = Shown(fixture, 66_000);
        Assert.Equal((0.75, "狂暴 1m 00s"), (line, text));
        Assert.Contains("4:00", tip);
        Assert.True(meter.CurrentBossFight.IsBehind);

        // The game's time is up; by the setting some 50 s would be left.
        fixture.AppendSceneDamage(300, 900_002, 11000010, 1_000, 256_000, 4);
        fixture.AppendSceneHp(900_002, 39_000, 256_100, 5);
        (line, text, _) = Shown(fixture, 256_200);
        Assert.Equal((0, "狂暴 14m 57s"), (line, text));
        Assert.Equal("(−∞)", meter.CurrentBossFight.DpsGapShortText);

        settings.ShowPaceLine = false;
        Assert.Equal(None, Shown(fixture, 256_200));
        settings.ShowPaceLine = true;
        Assert.NotEqual(None, Shown(fixture, 256_200));

        // A wipe: full HP again, the bar still there.
        fixture.AppendSceneHp(900_002, 50_000, 256_300, 6);
        Assert.Equal(None, Shown(fixture, 256_400));

        // Another boss, his time from the setting, and a history entry made in the middle of it.
        fixture.AppendSceneBossFocus(900_004, 2_300_261, NpcKind.Boss, 20_000, 20_000, 299_500);
        fixture.AppendSceneDamage(300, 900_004, 11000010, 500, 300_000, 7);
        fixture.AppendSceneHp(900_004, 20_000, 300_050, 7);
        fixture.AppendSceneDamage(300, 900_004, 11000010, 500, 329_800, 8);
        fixture.AppendSceneHp(900_004, 19_000, 329_900, 9);
        Assert.Equal(0.9, Shown(fixture, 330_000).Line);
        meter.ArchiveCurrentEncounterCommand.Execute(null);
        Assert.True(meter.IsViewingArchivedEncounter);
        meter.ProcessUiFrameForTesting();
        var saved = Assert.Single(meter.BossFocuses);
        Assert.Equal((None, 0.95), ((saved.PaceRatio, saved.PaceText, saved.PaceTip), saved.HpRatio));

        var unknown = new BossFocusViewModel(new UiFrameBatchService(), 1, 300, 0, 1, 80, 0, hasHp: true, hasMaxHp: false);
        Pull(unknown, 1, 240_000);
        unknown.RefreshPace(Started + 60_000);
        Assert.Equal((0, string.Empty), (unknown.PaceRatio, unknown.PaceText));
    }

    // You saw the boss at full HP, and others had brought it down to half when you joined: 20 % of its HP gone in the minute
    // since, 30 % left.
    [Fact]
    public void A_Boss_Joined_Late_Goes_By_The_HP_It_Had_Then()
    {
        var fixture = Fight(null, hp: 25_000, left: 15_000);

        Assert.Equal((0, "擊殺還需 1m 30s", null), Shown(fixture, 66_000));
    }

    private static readonly (double Line, string Text, string? Tip) None = (0, string.Empty, null);

    private static void Pull(BossFocusViewModel boss, double hpThen, long limit) =>
        boss.SetPull(Started, hpThen, limit, "Limit {0}", "Dies {0}", "Enrage {0}");

    // A boss of 50,000 HP pulled at 6 s, 10,000 of it gone a minute later. With a time limit of the game's, which starts at 6 s,
    // the first hit comes 2 s later (in the recordings up to 3.6 s).
    private static Fixture Fight(long? limit, int hp = 50_000, int left = 40_000)
    {
        var fixture = Fixture.Create();
        fixture.ViewModel.IsCapturing = true;
        fixture.AppendSceneNickname(300, "Abcd");
        fixture.AppendSceneBossFocus(900_002, "Scene Boss", 50_000, 50_000, 5_500);
        if (limit is { } milliseconds)
            fixture.CreateLiveSink().SetNpcBattle(900_002, true, fixture.SceneStartedMilliseconds + 6_000, milliseconds);
        var firstHit = limit is null ? 6_000 : 8_000;
        fixture.AppendSceneDamage(300, 900_002, 11000010, 9_500, firstHit, 1);
        fixture.AppendSceneHp(900_002, hp, firstHit + 50, 1);
        fixture.AppendSceneDamage(300, 900_002, 11000010, 500, 65_800, 2);
        fixture.AppendSceneHp(900_002, left, 65_900, 3);
        return fixture;
    }

    private static (double Line, string Text, string? Tip) Shown(Fixture fixture, long milliseconds)
    {
        fixture.Clock.Now = fixture.SceneStarted.AddMilliseconds(milliseconds);
        fixture.ViewModel.RefreshCombatStatsForTesting();
        fixture.ViewModel.ProcessUiFrameForTesting();
        var boss = Assert.Single(fixture.ViewModel.BossFocuses);
        return (boss.PaceRatio, boss.PaceText, boss.PaceTip);
    }

    private static BossFocusViewModel Boss(long hp) => new(new UiFrameBatchService(), 1, 300, 0, 1, hp, 100, hasHp: true, hasMaxHp: true);
}
