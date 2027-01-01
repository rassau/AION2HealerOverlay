using Cloris.Aion2Flow.Capture;
using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Hotkeys;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.Tests.Capture;
using Cloris.Aion2Flow.Tests.Support;
using Cloris.Aion2Flow.ViewModels;

namespace Cloris.Aion2Flow.Tests.Services;

// What the frames "Battle royale" and "Leader board" tell of a match in the Abyss Outland (BattleRoyaleViewModel), stepped with
// made-up matches as the game's messages leave them (OutlandTests). It opens no window, so it runs with the windowless tests, but
// apart from the others that parse frames (CaptureStoresCollection).
[Collection(CaptureStoresCollection.Name)]
public sealed class BattleRoyaleTests
{
    private const long Began = 1_798_660_800_000;
    private const int You = 7;
    private const float Upper = 112_000, Middle = 97_000, Lower = 70_000;
    // When each phase begins, in seconds after the match, and the last one ends.
    private static readonly int[] Starts = [0, 20, 320, 380, 560, 590, 680];

    // From the waiting room on: what comes next on each level and how long until then, by the phase the game tells and how strong
    // the poison is there; a level is marked while it's closed, from half a minute before its poison and in it. The elite monsters
    // until they come. How many are left: at first the match's players. No timetable in a match the overlay came into before it's
    // told a phase, nor once it's decided.
    [Fact]
    public void Each_Level_Tells_What_Comes_Next()
    {
        using var frame = new Frame();
        var viewModel = frame.ViewModel;
        frame.Step(null, 0);
        Assert.False(viewModel.IsShown);
        frame.Step(new OutlandMatch(), -120);
        Assert.False(viewModel.IsShown);
        Shows(new OutlandMatch(Until: Began), -83, "The match begins in 1:23", "",
            "Upper level: opens in 10:43, shut", "Middle level: opens in 6:43, shut", "Lower level: opens in 1:43, shut", "Elite monsters: come in 4:43");
        Shows(Match(1), 5, "Phase 1 of 6", "100 left",
            "Upper level: opens in 9:15, shut", "Middle level: opens in 5:15, shut", "Lower level: opens in 0:15, shut", "Elite monsters: come in 3:15");
        Shows(Match(2) with { Left = 71 }, 80, "Phase 2 of 6", "71 left",
            "Upper level: opens in 8:00, shut", "Middle level: opens in 4:00, shut", "Lower level: poison in 5:00", "Elite monsters: come in 2:00");
        Shows(Match(2), 200, "Phase 2 of 6", "100 left", "Upper level: opens in 6:00, shut", "Middle level: opens in 2:00, shut", "Lower level: poison in 3:00");
        Shows(Match(3), 355.2, "Phase 3 of 6", "100 left", "Upper level: opens in 3:25, shut", "Middle level: poison in 3:55", "Lower level: poison in 0:25, soon");
        Shows(Match(4) with { Lower = 1 }, 390, "Phase 4 of 6", "100 left",
            "Upper level: opens in 2:50, shut", "Middle level: poison in 3:20", "Lower level: poison 1/3, stronger in 0:20, poisoned");
        Shows(Match(5) with { Lower = 3 }, 570, "Phase 5 of 6", "100 left", "Upper level: poison in 1:20", "Middle level: poison in 0:20, soon", "Lower level: poison 3/3, poisoned");
        Shows(Match(6) with { Lower = 3, Middle = 3, Upper = 1 }, 655, "Phase 6 of 6", "100 left",
            "Upper level: poison 1/3, stronger in 0:25, poisoned", "Middle level: poison 3/3, poisoned", "Lower level: poison 3/3, poisoned");
        Shows(Match(6) with { Left = 2, IsOver = true }, 620, "The match is over", "");
        Shows(new OutlandMatch(Left: 12), 400, "", "12 left");
        frame.Step(null, 700);
        Assert.Equal((false, ""), (viewModel.IsShown, viewModel.Left));

        void Shows(OutlandMatch match, double second, string head, string left, params string[] lines)
        {
            frame.Step(match, second);
            Assert.Equal((true, head, left), (viewModel.IsShown, viewModel.Head, viewModel.Left));
            Assert.Equal(lines, viewModel.Lines.Where(static line => line.IsShown).Select(static line =>
                $"{line.Name}: {line.What} {line.Left}{(line.IsShut ? ", shut" : "")}{(line.IsSoon ? ", soon" : "")}{(line.IsPoisoned ? ", poisoned" : "")}"));
        }
    }

    // The level you're on goes by your height, but is never one that's still closed: you glide down past those. None on the
    // platform the match begins on, while your position isn't known, and once you're out.
    [Theory]
    [InlineData(1, 148_700f, 0, "")]
    [InlineData(2, 148_700f, 0, "")]
    [InlineData(2, Upper, 0, "Lower level · you")]
    [InlineData(2, Lower, 0, "Lower level · you")]
    [InlineData(3, Upper, 0, "Middle level · you")]
    [InlineData(4, Lower, 0, "Lower level · you")]
    [InlineData(5, Upper, 0, "Upper level · you")]
    [InlineData(5, Middle, 0, "Middle level · you")]
    [InlineData(5, null, 0, "")]
    [InlineData(5, Middle, 52, "")]
    public void The_Level_You_Are_On_Is_Marked(int phase, float? height, int place, string name)
    {
        using var frame = new Frame();
        frame.Step(Match(phase) with { Place = place }, Starts[phase - 1] + 1, height);
        Assert.Equal(name, string.Join(", ", frame.ViewModel.Lines.Where(static line => line.IsYours).Select(static line => line.Name)));
    }

    // From half a minute before the poison comes to the level you're on the frame's head says so, and in it, with what each tick
    // takes from you, 3 s long, also while your position isn't known; on the lower and the middle level that you must go up, the next
    // one being open by then. Not for another level's poison, nor once you're out.
    [Fact]
    public void The_Poison_Of_Your_Level_Is_Told()
    {
        using var frame = new Frame();
        Told(Match(3), 349, Lower, "Phase 3 of 6");
        Told(Match(3), 350, Lower, "Poison in 0:30 · go up!", isSoon: true);
        Told(Match(3), 355, Middle, "Phase 3 of 6");
        Told(Match(3), 355, null, "Phase 3 of 6");
        var poisoned = Match(4) with { Lower = 1 };
        Told(poisoned, 385, Lower, "Poison! · go up!", isPoisoned: true);
        Told(poisoned, 385, Middle, "Phase 4 of 6");
        poisoned = poisoned with { Hit = 1_346, HitAt = At(384) };
        Told(poisoned, 385, Lower, $"Poison: −{1_346:N0} HP/s · go up!", isPoisoned: true);
        Told(poisoned, 386.9, null, $"Poison: −{1_346:N0} HP/s", isPoisoned: true);
        Told(poisoned, 387, null, "Phase 4 of 6");
        Told(poisoned with { Place = 52 }, 385, Lower, "Phase 4 of 6");
        Told(poisoned with { IsOver = true }, 385, Lower, "The match is over");
        Told(Match(5), 570, Middle, "Poison in 0:20 · go up!", isSoon: true);
        Told(Match(6), 640, Upper, "Poison in 0:10", isSoon: true);
        Told(Match(6) with { Upper = 1 }, 655, Upper, "Poison!", isPoisoned: true);

        void Told(OutlandMatch match, double second, float? height, string head, bool isSoon = false, bool isPoisoned = false)
        {
            frame.Step(match, second, height);
            Assert.Equal((head, isSoon, isPoisoned), (frame.ViewModel.Head, frame.ViewModel.IsSoon, frame.ViewModel.IsPoisoned));
        }
    }

    // Your level and the points of your gear, without the gear in a match the overlay came into, as a piece you had before isn't
    // known; once you're out your place.
    [Fact]
    public void Your_Level_And_Gear_Then_Your_Place()
    {
        using var frame = new Frame();
        Outland.Entering(190);
        Assert.Null(Shown());
        Outland.Observe(0x08, 0x8d, [5, 0, 0, 0]);
        Assert.Equal("You: level 5", Shown());
        Outland.Observe(0x04, 0x65, OutlandTests.Phase(1, Began, 20, players: 100));
        Assert.Equal("You: level 1 · gear 0 of 24", Shown());
        Outland.Observe(0x08, 0x8d, [3, 0, 0, 0]);
        Outland.Observe(0x1c, 0x56, OutlandTests.Change(You, pieces: 1, 0, 118_030_001));
        Assert.Equal("You: level 3 · gear 4 of 24", Shown());
        Outland.Observe(0x00, 0x65, [52, 0]);
        Assert.Equal("You: place 52", Shown());

        string? Shown()
        {
            frame.Step(Outland.Match, 10);
            return frame.ViewModel.You;
        }
    }

    // Everyone who killed someone, the most kills first, with their class, their level (yours as you gain it, not only with a kill)
    // and whether they're out, as many as set and your own line below them if you aren't among them. With names off each keeps a
    // number. A row that stays the same is left alone; on the next map they're all gone.
    [Fact]
    public void The_Leader_Board_Has_Who_Killed_How_Many()
    {
        using var frame = new Frame();
        var (match, killers) = (Match(2), frame.ViewModel.Killers);
        frame.Step(match, 80);
        Assert.Empty(killers);
        foreach (var victim in (string[])["Aaaa", "Bbbb", "Cccc"])
            OutlandTests.Kill(("Efgh", 3, 2_304), (victim, 4, 1_301));
        foreach (var victim in (string[])["Dddd", "Eeee"])
            OutlandTests.Kill(("Ijkl", 6, 1_301), (victim, 4, 1_301));
        OutlandTests.Kill(("Mnop", 12, 2_305), ("Ijkl", 6, 1_301), level: 12);
        OutlandTests.Kill(("Abcd", 6, 2_304), ("Ffff", 4, 1_301));
        Outland.Observe(0x08, 0x8d, [6, 0, 0, 0]);
        frame.Step(match, 81);
        LeaderBoardRow[] all =
        [
            new("Efgh", CharacterClass.Templar, 5, 3, IsOut: false, IsYou: false), new("Ijkl", CharacterClass.Elementalist, 12, 2, IsOut: true, IsYou: false),
            new("Mnop", CharacterClass.Brawler, 12, 1, IsOut: false, IsYou: false), new("Abcd", CharacterClass.Elementalist, 6, 1, IsOut: false, IsYou: true),
        ];
        Assert.Equal(all, killers);
        Assert.Equal(("12", "–"), (all[1].LevelText, (all[1] with { Level = 0 }).LevelText));

        frame.Settings.LeaderBoardRows = 2;
        frame.Step(match, 82);
        Assert.Equal([all[0], all[1], all[3]], killers);
        var first = killers[0];
        frame.Step(match, 83);
        Assert.Same(first, killers[0]);

        frame.Names.ShowPlayerNames = false;
        frame.Settings.LeaderBoardRows = 10;
        frame.Step(match, 84);
        string[] numbered = [Number(CharacterClass.Templar, 1), Number(CharacterClass.Elementalist, 1), Number(CharacterClass.Brawler, 1), Number(CharacterClass.Elementalist, 2)];
        Assert.Equal(numbered, killers.Select(static row => row.Name));
        OutlandTests.Kill(("Abcd", 6, 2_304), ("Mnop", 12, 2_305));
        frame.Step(match, 85);
        Assert.Equal([(numbered[0], 3), (numbered[3], 2), (numbered[1], 2), (numbered[2], 1)], killers.Select(static row => (row.Name, row.Kills)));

        // With the servers (build 168), here by the board's own setting: behind the names of those who aren't on yours.
        frame.Names.ShowPlayerNames = true;
        frame.Settings.RememberLocalPlayer(2_304, "Abcd");
        frame.Settings.ServerNamesByFrame = new Dictionary<string, AggroColumnMode> { [SettingsFlyoutViewModel.LeaderBoardKey] = AggroColumnMode.Show };
        frame.Step(match, 85.5);
        var (theirs, others) = (frame.ServerTag(1_301), frame.ServerTag(2_305));
        Assert.Equal(("[", "["), (theirs[..1], others[..1]));
        Assert.Equal(["Efgh", "Abcd", "Ijkl" + theirs, "Mnop" + others], killers.Select(static row => row.Name));
        frame.Step(null, 86);
        Assert.Empty(killers);

        string Number(CharacterClass characterClass, int number) => frame.Names.FormatAnonymousName(characterClass, number);
    }

    // The match in this phase, as the game tells it.
    private static OutlandMatch Match(int phase) => new(phase, At(Starts[phase - 1]), At(Starts[phase]), Players: 100);

    private static long At(double second) => Began + (long)Math.Round(1_000 * second);

    // The frames' view model with settings of its own, in English, and no match (Outland).
    private sealed class Frame : IDisposable
    {
        private readonly string _folder = Path.Combine(Path.GetTempPath(), $"aion2flow-battle-royale-{Guid.NewGuid():N}");
        private readonly LanguageService _language = new();
        private readonly LocalizationService _localization;
        private readonly UiScaleService _uiScale;
        private readonly ProcessForegroundWatcher _watcher = new();
        private readonly GameResourceService _resources;

        public Frame()
        {
            Outland.Clear();
            _language.SetLanguage(LanguageService.English);
            _localization = new LocalizationService(_language);
            var settingsService = new SettingsService(Path.Combine(_folder, "settings.json"));
            _uiScale = new UiScaleService(settingsService);
            Names = new PlayerNameDisplayService(settingsService, _localization);
            Settings = new SettingsFlyoutViewModel(_localization, _language, settingsService, Names, _uiScale, new AppUpdateService(), _watcher, new GlobalHotkeyService());
            _resources = new GameResourceService(_language);
            ViewModel = new BattleRoyaleViewModel(new WinDivertCaptureService(new ProcessPortDiscoveryService()), Settings, _resources, Names);
        }

        public PlayerNameDisplayService Names { get; }

        public SettingsFlyoutViewModel Settings { get; }

        public BattleRoyaleViewModel ViewModel { get; }

        public string ServerTag(int serverId) => Names.ServerTag(SettingsFlyoutViewModel.LeaderBoardKey, serverId, _resources);

        // A step, second after the match began: you are Abcd of server 2304, at this height.
        public void Step(OutlandMatch? match, double second, float? height = null) => ViewModel.Step(match, At(second), You, ("Abcd", 2_304), height);

        public void Dispose()
        {
            Outland.Clear();
            _resources.Dispose();
            Names.Dispose();
            _uiScale.Dispose();
            _watcher.Dispose();
            _localization.Dispose();
            if (Directory.Exists(_folder))
                Directory.Delete(_folder, recursive: true);
        }
    }
}
