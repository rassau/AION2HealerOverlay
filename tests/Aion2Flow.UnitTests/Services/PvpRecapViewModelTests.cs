using System.Globalization;
using Cloris.Aion2Flow.Capture;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.SceneRuntime.Stores;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Hotkeys;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.ViewModels;

namespace Cloris.Aion2Flow.Tests.Services;

// The PvP death recap frame's rows (PvpRecapViewModel), updated as each frame tick does (Update) from the recap and the
// player's HP as the scene reads them (DeathRecapTracker; see DeathRecapTests); and the frame in the scenes. The players are
// made up, the skill codes the game data's (names from it). It opens no window, so it runs with the windowless tests.
public sealed class PvpRecapViewModelTests
{
    private const int Efgh = 101, Ijkl = 102, Mnop = 103, Qrst = 104;
    private const int Tempest = 14_340_000, GaleArrow = 14_100_000, IceChain = 15_090_000, Attack = 1_220_000;
    private const int RangerDebuff = 14_050_057, SorcererDebuff = 15_090_230;
    private const long Died = 1_796_164_769_630;

    // Each player as the meter names them, with their share of all the damage taken (NPCs' too, no decimals), their skills
    // with the damage done, then their debuffs; a skill the game data doesn't name (a DoT tick a shield took whole) says so.
    // Hovering one shows what it does, a debuff's at the level it came with (1: none). On top, the time from the first hit of
    // the skills shown to the death: Ijkl's debuff came 1.2 s before that hit, and doesn't stretch it (it can be from before
    // the window).
    [Fact]
    public void A_Death_Shows_Its_Players_With_Their_Share_Skills_And_Debuffs()
    {
        using var frame = new RecapFrame();
        var viewModel = frame.ViewModel;
        viewModel.Update(null, null, Died - 1_000);
        Assert.Equal((0, (string?)null), (viewModel.Players.Count, viewModel.TimeToDeath));

        viewModel.Update(Recap(), 0, Died + 100);

        Assert.Equal([("Efgh", "62%"), ("Ijkl", "28%"), ("Player 1", "5%")], viewModel.Players.Select(static player => (player.Name, player.Share)));
        Assert.Equal(
        [
            (frame.Name(Tempest), (string?)Number(4_000)), (frame.Name(GaleArrow), Number(2_200)), (frame.Name(RangerDebuff), null),
        ], viewModel.Players[0].Lines.Select(static line => (line.Name, line.Amount)));
        Assert.Equal([false, false, true], viewModel.Players[0].Lines.Select(static line => line.IsDebuff));
        Assert.Equal([(frame.Name(Tempest), false), (frame.Name(GaleArrow), false), (frame.Name(RangerDebuff), true)],
            viewModel.Players[0].Lines.Select(static line => (line.Tip.Name, line.Tip.Seen)));
        Assert.False(viewModel.Players[1].Lines[1].Tip.Seen);
        Assert.Equal(("Unresolved skill", "?", Number(500)), (viewModel.Players[2].Lines[0].Name, viewModel.Players[2].Lines[0].FallbackText, viewModel.Players[2].Lines[0].Amount));
        Assert.Equal($"Died {Seconds(4.8)} s after the first of these attacks", viewModel.TimeToDeath);
    }

    // As many players and skills each as set, at once; the time goes from the first hit of the skills shown. With nothing
    // changed the rows stay as they are (a recap read again with the respawn in it is the same death).
    [Fact]
    public void The_Counts_Apply_At_Once_And_The_Rows_Stay_Otherwise()
    {
        using var frame = new RecapFrame();
        var viewModel = frame.ViewModel;
        viewModel.Update(Recap(), 0, Died + 100);
        var efgh = viewModel.Players[0];
        viewModel.Update(Recap() with { RespawnedAtMilliseconds = Died + 4_000 }, 25_000, Died + 4_100);
        Assert.Same(efgh, viewModel.Players[0]);

        frame.Settings.PvpRecapPlayers = 1;
        frame.Settings.PvpRecapSkills = 1;
        viewModel.Update(Recap(), 25_000, Died + 4_200);

        var only = Assert.Single(viewModel.Players);
        Assert.Equal([frame.Name(Tempest), frame.Name(RangerDebuff)], only.Lines.Select(static line => line.Name));
        Assert.Equal($"Died {Seconds(4.8)} s after the first of these attacks", viewModel.TimeToDeath);

        frame.Settings.PvpRecapPlayers = 5;
        viewModel.Update(Recap(), 25_000, Died + 4_300);
        Assert.Equal(4, viewModel.Players.Count);
    }

    // With "Show player names" off, as the meter: by class and number in the recap's order, "Player" without a class.
    [Fact]
    public void Without_Player_Names_Players_Go_By_Class_And_Number()
    {
        using var frame = new RecapFrame();
        frame.Settings.ShowPlayerNames = false;
        frame.Settings.PvpRecapPlayers = 4;

        frame.ViewModel.Update(Recap(), 0, Died + 100);

        Assert.Equal(["Ranger 1", "Sorcerer 1", "Player 1", "Ranger 2"], frame.ViewModel.Players.Select(static player => player.Name));
    }

    // The server of a player from another one than yours behind their name (the user's wish, 1 Jan 2027), by the recap's own setting,
    // else by General's; a change shows in the death that's up, also once the game names your own server.
    [Fact]
    public void Players_Of_Other_Servers_Have_Theirs_Behind_Their_Name()
    {
        using var frame = new RecapFrame();
        var death = Recap();
        death = death with { Players = [.. death.Players.Select(static player => player with { OriginServerId = player.EntityId switch { Efgh => 1_001, Ijkl => 1_301, _ => 0 } })] };
        Shown("Efgh", "Ijkl", "Player 1");

        frame.Settings.ShowPlayerShortServerName = true;
        var ijkl = $"Ijkl[{frame.Resources.ResolveShortServerName(1_301)}]";
        Shown("Efgh[SIE]", ijkl, "Player 1");
        frame.Settings.RememberLocalPlayer(1_301, "Self");
        Shown("Efgh[SIE]", "Ijkl", "Player 1");
        frame.Settings.ServerNamesByFrame = new Dictionary<string, AggroColumnMode> { [SettingsFlyoutViewModel.PvpRecapKey] = AggroColumnMode.Hide };
        Shown("Efgh", "Ijkl", "Player 1");

        void Shown(params string[] names)
        {
            frame.ViewModel.Update(death, 0, Died + 100);
            Assert.Equal(names, frame.ViewModel.Players.Select(static player => player.Name));
        }
    }

    // From the death it stays however long the player is dead, until the set seconds after the respawn (a setting changed
    // applies at once); then nothing, and the same death doesn't come back.
    [Fact]
    public void It_Goes_The_Set_Seconds_After_The_Respawn()
    {
        using var frame = new RecapFrame();
        var viewModel = frame.ViewModel;
        viewModel.Update(Recap(), 0, Died + 100);
        viewModel.Update(Recap(), 0, Died + 600_000);
        Assert.Equal(3, viewModel.Players.Count);

        var back = Recap() with { RespawnedAtMilliseconds = Died + 700_000 };
        viewModel.Update(back, 25_000, Died + 729_999);
        Assert.Equal(3, viewModel.Players.Count);
        viewModel.Update(back, 25_000, Died + 730_000);
        Assert.Equal((0, (string?)null), (viewModel.Players.Count, viewModel.TimeToDeath));

        frame.Settings.PvpRecapAfterRespawnSeconds = 60;
        viewModel.Update(back, 25_000, Died + 730_000);
        Assert.Equal(3, viewModel.Players.Count);
        viewModel.Update(back, 25_000, Died + 760_000);
        Assert.Empty(viewModel.Players);
        viewModel.Update(back, 25_000, Died + 900_000);
        Assert.Empty(viewModel.Players);
    }

    // A map change or a reset starts a scene that never saw the death: no recap there, and what shows stays; the first tick
    // that reads the player's HP above 0 is the respawn. The recap of the same death without a respawn and HP above 0 too,
    // until the recap has the respawn's own time.
    [Fact]
    public void Without_The_Recaps_Respawn_The_First_Hp_Above_0_Is_It()
    {
        using var frame = new RecapFrame();
        var viewModel = frame.ViewModel;
        viewModel.Update(Recap(), 0, Died + 100);
        var efgh = viewModel.Players[0];

        viewModel.Update(null, null, Died + 2_000);
        Assert.Same(efgh, viewModel.Players[0]);
        viewModel.Update(null, 25_276, Died + 3_050);
        viewModel.Update(null, 25_276, Died + 33_049);
        Assert.Same(efgh, viewModel.Players[0]);
        viewModel.Update(null, 25_276, Died + 33_050);
        Assert.Empty(viewModel.Players);

        var later = Died + 100_000;
        viewModel.Update(Recap(later), 0, later + 100);
        viewModel.Update(Recap(later), 25_276, later + 4_000);
        viewModel.Update(Recap(later), 25_276, later + 33_999);
        Assert.Equal(3, viewModel.Players.Count);
        viewModel.Update(Recap(later) with { RespawnedAtMilliseconds = later + 3_000 }, 25_276, later + 33_999);
        Assert.Empty(viewModel.Players);
    }

    // With "Boss battles only" the scene journals no HP between pulls, so no respawn's either: from the first tick that finds
    // it not collecting, the recap goes the set seconds later as after an HP above 0. A pull resumed after that keeps the
    // tracker, whose first HP update then reads as a later respawn: the earlier one stays, so the recap doesn't come back.
    [Fact]
    public void A_Scene_Not_Collecting_Starts_The_Countdown()
    {
        using var frame = new RecapFrame();
        var viewModel = frame.ViewModel;
        viewModel.Update(Recap(), 0, Died + 100);
        viewModel.Update(Recap(), 0, Died + 600_000);
        Assert.Equal(3, viewModel.Players.Count);

        viewModel.Update(Recap(), 0, Died + 605_000, collecting: false);
        viewModel.Update(Recap(), 0, Died + 634_999, collecting: false);
        Assert.Equal(3, viewModel.Players.Count);
        viewModel.Update(Recap(), 0, Died + 635_000, collecting: false);
        Assert.Empty(viewModel.Players);

        viewModel.Update(Recap() with { RespawnedAtMilliseconds = Died + 660_000 }, 25_000, Died + 660_100);
        Assert.Empty(viewModel.Players);
    }

    // Another damage counted reads the same death anew: its recap takes the place of the one shown, and the rows are built
    // again at once.
    [Fact]
    public void Another_Damage_Counted_Rebuilds_The_Rows_Of_The_Same_Death()
    {
        using var frame = new RecapFrame();
        var viewModel = frame.ViewModel;
        viewModel.Update(Recap(), 0, Died + 100);
        Assert.Equal(3, viewModel.Players.Count);

        // The last 10 s before the death: Ijkl's hits alone.
        frame.Settings.PvpRecapWindowSeconds = 10;
        viewModel.Update(Recap() with { TotalDamage = 2_800, Players = [Recap().Players[1]] }, 0, Died + 200);

        Assert.Equal([("Ijkl", "100%")], viewModel.Players.Select(static player => (player.Name, player.Share)));
        Assert.Equal($"Died {Seconds(1.5)} s after the first of these attacks", viewModel.TimeToDeath);
    }

    // A death not shown yet takes the place of the one shown, even while that one shows; one by NPCs alone shows nothing.
    [Fact]
    public void A_New_Death_Takes_The_Place_Of_The_One_Shown()
    {
        using var frame = new RecapFrame();
        var viewModel = frame.ViewModel;
        viewModel.Update(Recap(), 0, Died + 100);

        var next = new DeathRecap(2, Died + 20_000, Died + 15_000, null, 30_000, 3_000,
            [new DeathRecapPlayer(Mnop, "Mnop", CharacterClass.Templar, 0, 3_000, [new DeathRecapSkill(Attack, 3_000, 2, Died + 18_500)], [])]);
        viewModel.Update(next, 0, Died + 20_100);
        Assert.Equal(["Mnop"], viewModel.Players.Select(static player => player.Name));
        Assert.Equal($"Died {Seconds(1.5)} s after the first of these attacks", viewModel.TimeToDeath);

        viewModel.Update(new DeathRecap(3, Died + 90_000, Died + 80_000, null, 30_000, 30_000, []), 0, Died + 90_100);
        Assert.Equal((0, (string?)null), (viewModel.Players.Count, viewModel.TimeToDeath));
    }

    // Under the players, all the damage counted, players' and NPCs': the sum their shares are of (10,000 in the recap here,
    // 2,800 with the last 10 s counted); gone with the players.
    [Fact]
    public void The_Damage_Taken_Shows_Under_The_Players()
    {
        using var frame = new RecapFrame();
        var viewModel = frame.ViewModel;
        viewModel.Update(Recap(), 0, Died + 100);
        Assert.Equal($"Damage taken: {Number(10_000)}", viewModel.TotalDamage);

        frame.Settings.PvpRecapWindowSeconds = 10;
        viewModel.Update(Recap() with { TotalDamage = 2_800, Players = [Recap().Players[1]] }, 0, Died + 200);
        Assert.Equal($"Damage taken: {Number(2_800)}", viewModel.TotalDamage);

        viewModel.Update(Recap() with { RespawnedAtMilliseconds = Died + 4_000 }, 25_000, Died + 34_000);
        Assert.Null(viewModel.TotalDamage);
    }

    // A scene keeps the recap frame like the others: on or off and its place, put back when applied.
    [Fact]
    public void A_Scene_Keeps_The_Recap_Frame_And_Its_Place()
    {
        using var frame = new RecapFrame();
        var settings = frame.Settings;
        frame.SettingsService.Update(static s => s.PvpRecapPosition = new System.Drawing.Point(50, 60));
        var scene = Assert.IsType<SceneViewModel>(settings.AddScene("Arena"));
        var kept = scene.ToModel().Frames[SettingsFlyoutViewModel.PvpRecapKey];
        Assert.Equal((SceneFrameState.Open, (System.Drawing.Point?)new System.Drawing.Point(50, 60)), (kept.State, kept.Position));
        Assert.Equal("PvP death recap", settings.Localization[SettingsFlyoutViewModel.FrameLabelKey(SettingsFlyoutViewModel.PvpRecapKey)]);

        settings.PvpRecapEnabled = false;
        frame.SettingsService.Update(static s => s.PvpRecapPosition = new System.Drawing.Point(1, 2));
        settings.ApplyScene(scene);
        Assert.Equal((true, (System.Drawing.Point?)new System.Drawing.Point(50, 60)), (settings.PvpRecapEnabled, frame.SettingsService.Current.PvpRecapPosition));
    }

    // Efgh and Ijkl (named Ranger and Sorcerer), an unnamed player of no known class, Qrst (another Ranger), and 200 damage from
    // NPCs: 10,000 in all.
    private static DeathRecap Recap(long diedAt = Died) => new(1, diedAt, diedAt - 10_000, null, 30_000, 10_000,
    [
        new DeathRecapPlayer(Efgh, "Efgh", CharacterClass.Ranger, 0, 6_200,
            [new DeathRecapSkill(Tempest, 4_000, 3, diedAt - 4_800), new DeathRecapSkill(GaleArrow, 2_200, 1, diedAt - 2_000)],
            [new DeathRecapDebuff(RangerDebuff, 140_500_001, 17, 6_000, diedAt - 3_000, 1)]),
        new DeathRecapPlayer(Ijkl, "Ijkl", CharacterClass.Sorcerer, 0, 2_800,
            [new DeathRecapSkill(IceChain, 2_800, 2, diedAt - 1_500)],
            [new DeathRecapDebuff(SorcererDebuff, 150_900_001, 1, 5_000, diedAt - 6_000, 1)]),
        new DeathRecapPlayer(Mnop, "", null, 0, 500, [new DeathRecapSkill(0, 500, 1, diedAt - 500)], []),
        new DeathRecapPlayer(Qrst, "Qrst", CharacterClass.Ranger, 0, 300, [new DeathRecapSkill(Tempest, 300, 1, diedAt - 300)], []),
    ]);

    private static string Number(long value) => value.ToString("N0", CultureInfo.CurrentCulture);

    private static string Seconds(double value) => value.ToString("0.0", CultureInfo.CurrentCulture);

    // The frame's view model with settings of its own, English texts and the game data.
    private sealed class RecapFrame : IDisposable
    {
        private readonly string _folder = Path.Combine(Path.GetTempPath(), $"aion2flow-recap-{Guid.NewGuid():N}");
        private readonly LanguageService _language = new();
        private readonly LocalizationService _localization;
        private readonly UiScaleService _uiScale;
        private readonly ProcessForegroundWatcher _watcher = new();
        private readonly PlayerNameDisplayService _names;

        public RecapFrame()
        {
            _language.SetLanguage(LanguageService.English);
            _localization = new LocalizationService(_language);
            SettingsService = new SettingsService(Path.Combine(_folder, "settings.json"));
            _uiScale = new UiScaleService(SettingsService);
            _names = new PlayerNameDisplayService(SettingsService, _localization);
            Settings = new SettingsFlyoutViewModel(_localization, _language, SettingsService, _names, _uiScale, new AppUpdateService(), _watcher, new GlobalHotkeyService())
            {
                PvpRecapEnabled = true
            };
            Resources = new GameResourceService(_language);
            ViewModel = new PvpRecapViewModel(new WinDivertCaptureService(new ProcessPortDiscoveryService()), _localization, Settings, Resources, _names);
        }

        public SettingsService SettingsService { get; }

        public SettingsFlyoutViewModel Settings { get; }

        public GameResourceService Resources { get; }

        public PvpRecapViewModel ViewModel { get; }

        public string Name(int skillCode) => Resources.ResolveSkillName(skillCode);

        public void Dispose()
        {
            Resources.Dispose();
            _names.Dispose();
            _uiScale.Dispose();
            _watcher.Dispose();
            _localization.Dispose();
            if (Directory.Exists(_folder))
                Directory.Delete(_folder, recursive: true);
        }
    }
}
