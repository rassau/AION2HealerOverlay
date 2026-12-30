using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.ViewModels;

namespace Cloris.Aion2Flow.Tests.App;

// Which pulls a boss's review covers (MainViewModel.ReviewTargetOf, PullsOf, OpenBossReview; build 157).
public sealed class BossReviewPullsTests
{
    private const int Boss = 900_002, OtherBoss = 900_003, BossAgain = 900_004, BossCode = 2_100_351, OtherBossCode = 2_100_353;
    private const uint Dungeon = 600_123;

    // The run's first pull is in an entry of its own (the meter was reset after it), the next three are in the live scene, with
    // another boss's among them; in the last one he came anew, and the meter gives him another number. The same boss's of
    // another run isn't his here. A review of one pull has that alone; one of all of them is the same whichever pull and
    // entry it's opened from, and once the live scene is an entry.
    [Fact]
    public void All_Pulls_Are_The_Bosss_In_The_Whole_Run()
    {
        var fixture = MainViewModelCombatantFilterTests.MainViewModelFixture.Create();
        var main = fixture.ViewModel;
        Pull(fixture, 38_325, Boss, BossCode);
        var otherRun = Archive(fixture);
        Pull(fixture, 37_456, Boss, BossCode);
        var first = Archive(fixture);
        Pull(fixture, 37_456, Boss, BossCode);
        Pull(fixture, 37_456, OtherBoss, OtherBossCode, at: 20_000);
        Pull(fixture, 37_456, Boss, BossCode, at: 40_000);
        Pull(fixture, 37_456, BossAgain, BossCode, at: 60_000);
        main.RefreshCombatStatsForTesting();
        var frame = fixture.Scene.CreateFrame();
        var live = frame.Snapshot.EncounterId;
        Assert.Equal([1, 2, 1, 3], frame.BossFights.Select(static fight => fight.BossNumber));

        using var mechanics = new Mechanics();
        Assert.Equal([(live, 3)], Pulls(main.ReviewTargetOf(main.CurrentBossFight, allPulls: false)));
        var all = main.ReviewTargetOf(main.CurrentBossFight, allPulls: true);
        Assert.Equal([(live, 3), (live, 0), (live, 2), (first, 0)], Pulls(all));
        var review = main.OpenBossReview(all!, mechanics.All);
        Assert.Same(review, main.OpenBossReview(main.ReviewTargetOf(main.BossFights.Single(static fight => fight.Key == 0), allPulls: true)!, mechanics.All));
        Assert.NotSame(review, main.OpenBossReview(main.ReviewTargetOf(main.BossFights.Single(static fight => fight.Key == 1), allPulls: true)!, mechanics.All));

        Assert.Equal(live, Archive(fixture));
        Assert.Equal([(live, 3), (live, 0), (live, 2), (first, 0)], Pulls(all));
        main.SelectedEncounterHistory = main.EncounterHistory.Single(entry => entry.Record.ScenePayload.Snapshot.EncounterId == first);
        all = main.ReviewTargetOf(main.CurrentBossFight, allPulls: true);
        Assert.Equal([(first, 0), (live, 0), (live, 2), (live, 3)], Pulls(all));
        Assert.Same(review, main.OpenBossReview(all!, mechanics.All));

        List<(Guid, int)> Pulls(BossReviewTarget? target) => [.. main.PullsOf(target!).Select(static pull => (pull.Source.EncounterId, pull.Index))];
    }

    // "Boss battles only" makes each pull an entry of its own, and the history keeps ten of them: a review of all pulls opened in
    // the first one goes on counting when that has dropped out of the list.
    [Fact]
    public void An_Open_Review_Outlives_Its_Entrys_Place_In_The_History()
    {
        var fixture = MainViewModelCombatantFilterTests.MainViewModelFixture.Create();
        var main = fixture.ViewModel;
        using var mechanics = new Mechanics();
        BossReviewViewModel? review = null;
        for (var pull = 1; pull <= 12; pull++)
        {
            Pull(fixture, 37_456, Boss, BossCode);
            main.RefreshCombatStatsForTesting();
            review ??= main.OpenBossReview(main.ReviewTargetOf(main.CurrentBossFight, allPulls: true)!, mechanics.All);
            Assert.Equal(pull, main.PullsOf(review.Target).Count);
            Archive(fixture);
            main.RefreshCombatStatsForTesting();
        }

        Assert.DoesNotContain(main.EncounterHistory, entry => entry.Record.ScenePayload.Snapshot.EncounterId == review!.Target.EncounterId);
    }

    // The history has a pull still going as its scene ended as a failed attempt: the review open on it says so too.
    [Fact]
    public void An_Open_Review_Takes_Its_Entrys_Title()
    {
        var fixture = MainViewModelCombatantFilterTests.MainViewModelFixture.Create();
        var main = fixture.ViewModel;
        using var mechanics = new Mechanics();
        Pull(fixture, 37_456, Boss, BossCode, over: false);
        main.RefreshCombatStatsForTesting();
        var review = main.OpenBossReview(main.ReviewTargetOf(main.CurrentBossFight, allPulls: false)!, mechanics.All);
        var live = main.CurrentBossFight.Title;
        Assert.Equal(live, review.FrameTitle);

        Archive(fixture);
        review.BuiltAt = 0;
        main.RefreshCombatStatsForTesting();
        Assert.NotEqual(live, review.FrameTitle);
        Assert.Equal(Assert.Single(main.PullsOf(review.Target)).Source.Titles[0], review.FrameTitle);
    }

    // A training dummy has no review.
    [Fact]
    public void A_Training_Dummy_Has_No_Review()
    {
        var fixture = MainViewModelCombatantFilterTests.MainViewModelFixture.Create();
        fixture.AppendSceneIdentity(300, "Abcd", isLocalPlayer: true, characterClass: CharacterClass.Cleric);
        fixture.AppendSceneBossFocus(Boss, 2_100_351, NpcKind.TrainingDummy, 100_000, 100_000, 500);
        fixture.AppendSceneDamage(300, Boss, 11000010, 1_000, 1_000, 1);
        fixture.AppendSceneDamage(300, Boss, 11000010, 1_000, 2_000, 2);
        fixture.ViewModel.RefreshCombatStatsForTesting();

        Assert.True(fixture.ViewModel.CurrentBossFight.IsVisible);
        Assert.Null(fixture.ViewModel.ReviewTargetOf(fixture.ViewModel.CurrentBossFight, allPulls: false));
        Assert.Null(fixture.ViewModel.ReviewTargetOf(fixture.ViewModel.CurrentBossFight, allPulls: true));
    }

    // No attack's name is needed here.
    private sealed class Mechanics : IDisposable
    {
        private readonly GameResourceService _resources = new(new LanguageService());

        public Mechanics() =>
            All = new BossMechanics(new MemoryStream("""{"mechanics":[],"fights":[]}"""u8.ToArray()), _resources, new SettingsService(MainViewModelCombatantFilterTests.MainViewModelFixture.NewSettingsPath()));

        public BossMechanics All { get; }

        public void Dispose() => _resources.Dispose();
    }

    // A pull of a few seconds that ends in a wipe (over: the boss is back at full HP).
    private static void Pull(MainViewModelCombatantFilterTests.MainViewModelFixture fixture, uint instance, int boss, int code, long at = 1_000, bool over = true)
    {
        if (at == 1_000)
        {
            fixture.AppendSceneMap(Dungeon, instance);
            fixture.AppendSceneIdentity(300, "Abcd", isLocalPlayer: true, characterClass: CharacterClass.Cleric);
        }

        var flush = at * 10;
        fixture.AppendSceneBossFocus(boss, code, NpcKind.Boss, 50_000, 50_000, at);
        fixture.AppendSceneDamage(300, boss, 11000010, 1_000, at + 1_000, ++flush);
        fixture.AppendSceneHp(boss, 49_000, at + 1_100, ++flush);
        fixture.AppendSceneDamage(boss, 300, 1802520, 700, at + 2_000, ++flush);
        fixture.AppendSceneDamage(300, boss, 11000010, 1_000, at + 3_000, ++flush);
        if (over)
            fixture.AppendSceneHp(boss, 50_000, at + 9_000, ++flush);
    }

    // The live scene into the history, and a new one some minutes on.
    private static Guid Archive(MainViewModelCombatantFilterTests.MainViewModelFixture fixture)
    {
        fixture.ViewModel.RefreshCombatStatsForTesting();
        fixture.Clock.Now += TimeSpan.FromMinutes(5);
        fixture.ViewModel.ArchiveCurrentEncounterCommand.Execute(null);
        fixture.ViewModel.ReturnToLiveCommand.Execute(null);
        return fixture.ViewModel.EncounterHistory.MaxBy(static entry => entry.Record.ScenePayload.SceneStarted)!.Record.ScenePayload.Snapshot.EncounterId;
    }
}
