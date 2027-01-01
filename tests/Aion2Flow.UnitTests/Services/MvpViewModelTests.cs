using System.Globalization;
using System.Net;
using Cloris.Aion2Flow.Capture;
using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.SceneRuntime.Identity;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.SceneRuntime.Projection;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Hotkeys;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.ViewModels;
using Cloris.Aion2Flow.Tests.SceneRuntime;

namespace Cloris.Aion2Flow.Tests.Services;

// The MVP frame's model (MvpViewModel): which boss fight it shows, who of it places where, how the numbers and names read,
// and that it does nothing while not in use. You are Qrst; Abcd and Mnop are of your party (Mnop left it on this map),
// Efgh of your force's other party, Ijkl a stranger; all made up. It opens no window, so it runs with the windowless tests;
// its pictures come from a stand-in for the website. GroupLeaves is the capture's, hence the collection.
[Collection(CaptureStoresCollection.Name)]
public sealed class MvpViewModelTests
{
    private const int Qrst = 300, Abcd = 301, Efgh = 302, Ijkl = 303, Mnop = 304;
    private const long Own = 0x0901_0000_0001_2345;

    // The last fight that ended with you or your group in it: not one still on, nor a training dummy's; one who left your
    // party on this map still counts. A new record of that fight (a kill's is made anew for a moment after it) is worked out
    // again, the same one not; a fight of strangers alone after it leaves it shown.
    [Fact]
    public async Task Picks_The_Last_Ended_Fight_With_You_Or_Your_Group()
    {
        using var mvp = new Mvp();
        var mine = Fight(1, BossFightOutcome.Killed, (Qrst, 5_000, 100), (Abcd, 9_000, 200), (Ijkl, 7_000, 50), (Mnop, 1_000, 0));
        var strangers = Fight(2, BossFightOutcome.Reset, (Ijkl, 9_000, 100));
        Assert.Equal([Qrst, Abcd, Mnop], MvpViewModel.Pick(mvp.Frame(), mine)!.Players.Select(static player => player.Id));
        Assert.Null(MvpViewModel.Pick(mvp.Frame(), strangers));

        mvp.ViewModel.Observe(mvp.Frame(Fight(3, BossFightOutcome.Ongoing, (Qrst, 1, 1))));
        mvp.ViewModel.Observe(mvp.Frame(Fight(4, BossFightOutcome.TimeUp, (Qrst, 1, 1)) with { IsTrainingDummy = true }));
        Assert.Same(Task.CompletedTask, mvp.ViewModel.Pending);
        Assert.Null(mvp.ViewModel.Subtitle);

        mvp.ViewModel.Observe(mvp.Frame(mine));
        await mvp.ViewModel.Pending;
        Assert.Equal("Boss #1", mvp.ViewModel.Subtitle);
        Assert.Equal(["Mnop", "Abcd", null, null], mvp.ViewModel.Categories.Select(static category => category.First?.Name));

        var worked = mvp.ViewModel.Pending;
        mvp.ViewModel.Observe(mvp.Frame(mine));
        Assert.Same(worked, mvp.ViewModel.Pending);
        mine = mine with { BossHp = 0 };
        mvp.ViewModel.Observe(mvp.Frame(mine));
        Assert.NotSame(worked, mvp.ViewModel.Pending);
        await mvp.ViewModel.Pending;

        mvp.ViewModel.Observe(mvp.Frame(mine, strangers));
        await mvp.ViewModel.Pending;
        Assert.Equal("Boss #1", mvp.ViewModel.Subtitle);
        Assert.Equal(["Mnop", "Abcd", null, null], mvp.ViewModel.Categories.Select(static category => category.First?.Name));
    }

    // Least damage taken: who died after who didn't, then the least, ties by entity; 0 is a fine first. The others only for
    // players with some (a metre at least, a known distance), the most first, ties by entity. Three at most.
    [Fact]
    public void Ranks_Three_A_Category_As_Asked()
    {
        MvpPlayer[] players =
        [
            new(Qrst, CharacterClass.Cleric, Damage: 0, Taken: 0, PerfectDodges: 0, Meters: null, Died: true),
            new(Abcd, CharacterClass.Ranger, Damage: 9_000, Taken: 300, PerfectDodges: 4, Meters: 0.5),
            new(Efgh, CharacterClass.Gladiator, Damage: 9_000, Taken: 300, PerfectDodges: 4, Meters: 120),
            new(Ijkl, CharacterClass.Ranger, Damage: 7_000, Taken: 100, PerfectDodges: 0, Meters: 120),
            new(Mnop, CharacterClass.Ranger, Damage: 8_000, Taken: 900, PerfectDodges: 2, Meters: 1),
        ];

        int[] Ranked(MvpCategoryKind kind) => [.. MvpViewModel.Rank(kind, players).Select(static row => row.Player.Id)];

        Assert.Equal([Ijkl, Abcd, Efgh], Ranked(MvpCategoryKind.LeastTaken));
        Assert.Equal([Abcd, Efgh, Mnop], Ranked(MvpCategoryKind.MostDamage));
        Assert.Equal([Abcd, Efgh, Mnop], Ranked(MvpCategoryKind.MostDodged));
        Assert.Equal([Efgh, Ijkl, Mnop], Ranked(MvpCategoryKind.Farthest));
        Assert.Equal([Qrst], MvpViewModel.Rank(MvpCategoryKind.LeastTaken, [players[0]]).Select(static row => row.Player.Id));
        Assert.Empty(MvpViewModel.Rank(MvpCategoryKind.MostDamage, [players[0]]));
    }

    // Damage as the meter's columns show it (3 significant digits), perfect dodges and metres whole; the same in German.
    [Fact]
    public void Numbers_Read_As_The_Meters()
    {
        var culture = CultureInfo.CurrentCulture;
        try
        {
            foreach (var name in (string[])["en-US", "de-DE"])
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(name);
                string[] shown =
                [
                    MvpViewModel.Format(MvpCategoryKind.LeastTaken, 76_300), MvpViewModel.Format(MvpCategoryKind.MostDamage, 120_000),
                    MvpViewModel.Format(MvpCategoryKind.MostDamage, 1_250_000), MvpViewModel.Format(MvpCategoryKind.LeastTaken, 0),
                    MvpViewModel.Format(MvpCategoryKind.MostDodged, 23), MvpViewModel.Format(MvpCategoryKind.MostDodged, 1_234),
                    MvpViewModel.Format(MvpCategoryKind.Farthest, 412.4),
                ];
                Assert.Equal(["76.3k", "120k", "1.25m", "0", "23", "1,234", "412 m"], shown);
            }
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    // Not in use (the frame off and no scene that shows it): a fight of yours that ends is not read and no picture asked
    // for, nor one still waiting (the pictures paused). A scene that shows the frame puts it in use, the frame itself still
    // off (a workflow may open it at a fight's end); the switch off pauses the pictures at once.
    [Fact]
    public async Task Nothing_Is_Read_Or_Asked_While_The_Frame_Is_Off()
    {
        using var mvp = new Mvp(enabled: false);
        GroupLeaves.SetOwnCharacter(Own);
        var fight = Fight(1, BossFightOutcome.Killed, (Qrst, 5_000, 100), (Abcd, 9_000, 200));

        mvp.ViewModel.Observe(mvp.Frame(fight));
        await mvp.Pictures.Pending;

        Assert.Same(Task.CompletedTask, mvp.ViewModel.Pending);
        Assert.Equal((null, 0, true), (mvp.ViewModel.Subtitle, mvp.Website.Requests.Count, mvp.Pictures.Paused));

        mvp.Settings.MvpEnabled = true;
        Assert.False(mvp.Pictures.Paused);
        mvp.Settings.AddScene("Boss");
        mvp.Settings.MvpEnabled = false;
        mvp.ViewModel.Observe(mvp.Frame(fight));
        await mvp.ViewModel.Pending;
        await mvp.Pictures.Pending;

        Assert.Equal("Boss #1", mvp.ViewModel.Subtitle);
        Assert.Equal([ProfilePictures.UrlOf(Own)], mvp.Website.Requests);
        Assert.False(mvp.Pictures.Paused);
        mvp.Settings.MvpPictures = false;
        Assert.True(mvp.Pictures.Paused);
    }

    // Pins the MVP frame's feature switched off (build 138): not in use, its own switch on and a scene showing it or not (no
    // scene shows it then): a fight of yours that ends is not read, no picture asked for, the pictures paused at once; on
    // again, the next frame reads the fight.
    [Fact]
    public async Task Nothing_Is_Read_Or_Asked_While_The_Feature_Is_Switched_Off()
    {
        using var mvp = new Mvp();
        GroupLeaves.SetOwnCharacter(Own);
        mvp.Settings.AddScene("Boss");
        Assert.True(mvp.Settings.SceneShows(SettingsFlyoutViewModel.MvpKey));
        mvp.Settings.SetFeatureEnabled(SettingsFlyoutViewModel.MvpKey, false);
        Assert.Equal((false, true, true), (mvp.Settings.SceneShows(SettingsFlyoutViewModel.MvpKey), mvp.Settings.MvpEnabled, mvp.Pictures.Paused));
        var fight = Fight(1, BossFightOutcome.Killed, (Qrst, 5_000, 100), (Abcd, 9_000, 200));

        mvp.ViewModel.Observe(mvp.Frame(fight));
        await mvp.Pictures.Pending;
        Assert.Same(Task.CompletedTask, mvp.ViewModel.Pending);
        Assert.Equal((null, 0, true), (mvp.ViewModel.Subtitle, mvp.Website.Requests.Count, mvp.Pictures.Paused));

        mvp.Settings.SetFeatureEnabled(SettingsFlyoutViewModel.MvpKey, true);
        Assert.False(mvp.Pictures.Paused);
        mvp.ViewModel.Observe(mvp.Frame(fight));
        await mvp.ViewModel.Pending;
        Assert.Equal("Boss #1", mvp.ViewModel.Subtitle);
    }

    // Before a fight ended only the empty text shows (no title, no cards); once one ends, the four cards in the user's order.
    [Fact]
    public async Task Empty_Until_A_Fight_Ended()
    {
        using var mvp = new Mvp();
        mvp.ViewModel.Observe(mvp.Frame());
        mvp.ViewModel.Observe(mvp.Frame(Fight(1, BossFightOutcome.Ongoing, (Qrst, 5_000, 100))));
        await mvp.ViewModel.Pending;
        Assert.Equal((null, 0), (mvp.ViewModel.Subtitle, mvp.ViewModel.Categories.Count));

        mvp.ViewModel.Observe(mvp.Frame(Fight(1, BossFightOutcome.Reset, (Qrst, 5_000, 100))));
        await mvp.ViewModel.Pending;

        Assert.Equal("Boss #1 failed attempt 1", mvp.ViewModel.Subtitle);
        Assert.Equal(["Took the least damage", "Dealt the most damage", "Most perfect dodges", "Traveled the farthest"],
            mvp.ViewModel.Categories.Select(static category => category.Title));
        Assert.Equal([true, true, false, false], mvp.ViewModel.Categories.Select(static category => category.First is not null));
    }

    // As the meter names players: by name with "Show player names" on, else by class and the number the meter gives them
    // (Ijkl, a stranger not shown, is Ranger 2), and with the servers (build 168), here by the frame's own setting, behind the
    // names of those who aren't on yours; the cards follow a change at once.
    [Fact]
    public async Task Names_Follow_The_Player_Name_Settings()
    {
        using var mvp = new Mvp();
        mvp.From(Abcd, "Abcd", 1_001);
        mvp.From(Mnop, "Mnop", 1_301);
        mvp.ViewModel.Observe(mvp.Frame(Fight(1, BossFightOutcome.Killed, (Abcd, 9_000, 200), (Ijkl, 7_000, 50), (Mnop, 8_000, 900))));
        await mvp.ViewModel.Pending;
        Assert.Equal(["Abcd", "Mnop"], Damage(mvp));

        mvp.Settings.ShowPlayerNames = false;
        Assert.Equal(["Ranger 1", "Ranger 3"], Damage(mvp));

        mvp.Settings.ShowPlayerNames = true;
        Assert.Equal(["Abcd", "Mnop"], Damage(mvp));

        mvp.Settings.RememberLocalPlayer(1_301, "Qrst");
        mvp.Settings.ServerNamesByFrame = new Dictionary<string, AggroColumnMode> { [SettingsFlyoutViewModel.MvpKey] = AggroColumnMode.Show };
        Assert.Equal(["Abcd[SIE]", "Mnop"], Damage(mvp));

        static string[] Damage(Mvp mvp)
        {
            var card = mvp.ViewModel.Categories[1];
            return [card.First!.Name, .. card.Others.Select(static place => place.Name)];
        }
    }

    // One character on two ids in the fight (build 121: their row is the later one): their perfect dodges and metres added,
    // died as they did on the first; one without moves keeps theirs as they were.
    [Fact]
    public void A_Players_Moves_Over_All_Their_Ids()
    {
        var moves = new Dictionary<int, Cloris.Aion2Flow.SceneRuntime.Stores.FightMoves.Moves>
        {
            [Abcd] = new(PerfectDodges: 3, Meters: 40.5, Died: true),
            [Efgh] = new(PerfectDodges: 2, Meters: null, Died: false),
        };

        var player = new MvpPlayer(Efgh, CharacterClass.Ranger, 5_000, 300);
        Assert.Equal((5, 40.5, true), Moved(MvpViewModel.WithMoves(player, [Efgh, Abcd], moves)));
        Assert.Equal((0, (double?)null, false), Moved(MvpViewModel.WithMoves(player, [Ijkl], moves)));

        static (int, double?, bool) Moved(MvpPlayer moved) => (moved.PerfectDodges, moved.Meters, moved.Died);
    }

    // A pull from 10 s to 40 s of the scene with these players (entity, damage on the boss, damage taken) as the meter's boss
    // fight has them.
    private static SceneBossFight Fight(int number, BossFightOutcome outcome, params (int Id, long Damage, long Taken)[] players) =>
        new(BossId: 900 + number, BossNumber: number, Attempt: 1, outcome, BossHp: 1, BossMaxHp: 1_000_000,
            SceneSnapshotTestFactory.Create(encounterStartTime: 10_000, encounterEndTime: 40_000, encounterTime: 30_000,
                combatants: players.Select(static player => SceneSnapshotTestFactory.Combatant(player.Id,
                    SceneSnapshotTestFactory.VisibleMetrics(player.Id == Qrst ? CharacterClass.Cleric : player.Id == Efgh ? CharacterClass.Gladiator : CharacterClass.Ranger,
                        player.Damage) with { DamageTakenAmount = player.Taken }))));

    // The model with its settings in a folder of their own and the website's stand-in; the capture's group state empty.
    private sealed class Mvp : IDisposable
    {
        private readonly string _folder = Path.Combine(Path.GetTempPath(), $"aion2flow-mvp-{Guid.NewGuid():N}");
        private readonly LanguageService _language = new();
        private readonly LocalizationService _localization;
        private readonly UiScaleService _uiScale;
        private readonly ProcessForegroundWatcher _watcher = new();
        private readonly PlayerNameDisplayService _names;
        private readonly GameResourceService _resources;
        private readonly HttpClient _http;
        private readonly WinDivertCaptureService _capture = new(new ProcessPortDiscoveryService());
        private readonly RuntimeMetadataRegistry _registry = new();

        public Mvp(bool enabled = true)
        {
            GroupLeaves.Clear();
            _language.SetLanguage(LanguageService.English);
            _localization = new LocalizationService(_language);
            var settingsService = new SettingsService(Path.Combine(_folder, "settings.json"));
            _uiScale = new UiScaleService(settingsService);
            _names = new PlayerNameDisplayService(settingsService, _localization);
            Settings = new SettingsFlyoutViewModel(_localization, _language, settingsService, _names, _uiScale, new AppUpdateService(), _watcher, new GlobalHotkeyService())
            {
                MvpEnabled = enabled
            };
            _resources = new GameResourceService(_language);
            _http = new HttpClient(Website);
            Pictures = new ProfilePictures(_http, static () => TimeSpan.Zero);
            ViewModel = new MvpViewModel(_capture, Settings, _localization, _resources, _names, Pictures);
            _registry.UpsertPcMetadata(Qrst, "Qrst", characterClass: CharacterClass.Cleric, isLocalPlayer: true);
            foreach (var (id, name) in (ReadOnlySpan<(int, string)>)[(Abcd, "Abcd"), (Efgh, "Efgh"), (Ijkl, "Ijkl"), (Mnop, "Mnop")])
                _registry.UpsertPcMetadata(id, name, characterClass: id == Efgh ? CharacterClass.Gladiator : CharacterClass.Ranger);
            foreach (var (id, slot) in (ReadOnlySpan<(int, byte)>)[(Qrst, 1), (Abcd, 2), (Mnop, 3)])
            {
                _registry.UpsertPlayerGroupMembership(id, PlayerGroupMembership.Party(slot));
                _registry.UpsertPlayerGroupMembership(id, PlayerGroupMembership.Force(0, 1, slot));
            }

            _registry.UpsertPlayerGroupMembership(Efgh, PlayerGroupMembership.Force(0, 3, 1));
            _registry.MarkPlayerGroupLeft(Mnop, "Mnop");
        }

        public SettingsFlyoutViewModel Settings { get; }

        public FakeWebsite Website { get; } = new();

        public ProfilePictures Pictures { get; }

        public MvpViewModel ViewModel { get; }

        // That player is of this server.
        public void From(int id, string name, int serverId) => _registry.UpsertPcMetadata(id, name, originServerId: serverId);

        // A live frame of the capture's scene with these pulls.
        public SceneReadModelFrame Frame(params SceneBossFight[] fights) => new()
        {
            Snapshot = SceneSnapshotTestFactory.Create(encounterId: _capture.Scene.Owner.EncounterId),
            MetadataRegistry = _registry,
            BossFights = fights,
        };

        public void Dispose()
        {
            GroupLeaves.Clear();
            _http.Dispose();
            _resources.Dispose();
            _names.Dispose();
            _uiScale.Dispose();
            _watcher.Dispose();
            _localization.Dispose();
            if (Directory.Exists(_folder))
                Directory.Delete(_folder, recursive: true);
        }
    }

    // The website's stand-in: every address asked for, and a few bytes for each.
    private sealed class FakeWebsite : HttpMessageHandler
    {
        public List<string> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            lock (Requests)
                Requests.Add(request.RequestUri!.AbsoluteUri);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([1, 2, 3]) });
        }
    }
}
