using System.Numerics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Cloris.Aion2Flow.Assets.Icons;
using Cloris.Aion2Flow.Capture;
using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.Controls;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.SceneRuntime.Projection;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Audio;
using Cloris.Aion2Flow.Services.Hotkeys;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.Tests.Capture;
using Cloris.Aion2Flow.Tests.Services;
using Cloris.Aion2Flow.ViewModels;
using Cloris.Aion2Flow.Views;

namespace Cloris.Aion2Flow.Tests.App;

// The Players in sight window: as wide with no one in sight as with players (a long name trims), and folded to its title
// line, which keeps its gear; a line per player shown, the red frame round the enemy who aims at you, the sum of the damage
// taken below. The players and their numbers are made up; positions in cm.
[Collection(AvaloniaTestCollection.Name)]
public sealed class PlayerListWindowTests
{
    private static readonly Vector3 Me = new(50_000, 50_000, 1_000);

    [Fact]
    public void The_Frame_Keeps_Its_Width_And_Its_Gear_When_Folded()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new ListServices();
            var window = services.Open();
            // No frame ticks from here on: the players come from the test alone.
            services.StopFrames(window);
            try
            {
                // Without capture: the heads and no one.
                window.DataContext.ProcessUiFrame();
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                var empty = window.Bounds.Size;
                // The body's 360 and the root's padding (4) and border (1) on each side, give or take the screen's rounding.
                Assert.Equal(370, empty.Width, 0);

                window.DataContext.Update(
                [
                    new PlayerPositions.Seen(11, Me + new Vector3(2_300, 0, 0), 1),
                    new PlayerPositions.Seen(12, Me + new Vector3(0, -3_000, 0), 0),
                    new PlayerPositions.Seen(21, Me + new Vector3(4_500, 0, 0), 0),
                ],
                [
                    new SightPlayer(11, Known: true, "AbcdEfghIjklMnopQrstAbcd", CharacterClass.Ranger, IsEnemy: true, Rank: 1, CombatPower: 1_234_567, Damage: 3_000),
                    new SightPlayer(12, Known: true, "Efgh", CharacterClass.Sorcerer, IsEnemy: true, Rank: 7, CombatPower: 192_378, Damage: 1_000),
                    new SightPlayer(21, Known: true, "Ijkl", CharacterClass.Cleric),
                ], alive: true, 4_000, 1, Me, false, 0);
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                Assert.Equal(empty.Width, window.Bounds.Width);
                Assert.True(window.Bounds.Height > empty.Height + 60, $"{window.Bounds.Height} with three players, {empty.Height} without");
                var lines = window.GetVisualDescendants().OfType<Grid>().Where(static grid => grid.DataContext is PlayerListRow && grid.ColumnDefinitions.Count > 2).ToArray();
                Assert.Equal(3, lines.Length);
                Assert.Equal([true, false, false], window.GetVisualDescendants().OfType<Border>()
                    .Where(static border => border.Classes.Contains("PlayerListAggroFrame")).Select(static border => border.IsEffectivelyVisible));
                // The sum of the damage taken under the lines; the alert's line above them, wrapped (the frame kept its
                // width), and the ranks of the alert's (3★ Officer and up) in gold.
                var total = window.DataContext.TotalDamage;
                Assert.NotNull(total);
                Assert.True(window.GetVisualDescendants().OfType<TextBlock>().Single(text => text.Text == total).IsEffectivelyVisible);
                // (In the view tests' language, Traditional Chinese.)
                var (localization, supreme, officer) = (services.Localization, PlayerListViewModel.RankName(1, services.Localization),
                    PlayerListViewModel.RankName(7, services.Localization));
                Assert.Equal(string.Format(localization["PlayerList_AlertNote"], $"AbcdEfghIjklMnopQrstAbcd ({supreme})") + " · 23 m", window.DataContext.Note);
                Assert.True(window.GetVisualDescendants().OfType<TextBlock>().Single(text => text.Text == window.DataContext.Note).IsEffectivelyVisible);
                Assert.Equal([true, true], window.GetVisualDescendants().OfType<TextBlock>().Where(text => text.Text == supreme || text.Text == officer)
                    .Select(static text => text.Classes.Contains("highRank")));

                services.Settings.ToggleMinimized(SettingsFlyoutViewModel.PlayerListKey);
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                Assert.False(window.Lines.IsEffectivelyVisible);
                Assert.True(window.Bounds.Height < empty.Height, $"{window.Bounds.Height} folded, {empty.Height} with no one in sight");
                Assert.Equal(empty.Width, window.Bounds.Width);
                // Folded, the gear stays (left of the hand), so the eye stays under the mouse.
                var gear = window.TitleLine.GetVisualDescendants().OfType<Button>().OrderBy(button => button.TranslatePoint(default, window)!.Value.X).First();
                Assert.True(gear.IsEffectivelyVisible);

                services.Settings.ToggleMinimized(SettingsFlyoutViewModel.PlayerListKey);
                Dispatcher.UIThread.RunJobs();
                Assert.True(window.Lines.IsEffectivelyVisible);
            }
            finally
            {
                window.Close();
                Dispatcher.UIThread.RunJobs();
            }
        });
    }

    // With the servers behind the names (the user's wish, 1 Jan 2027) the frame is 38 px wider, with no one in sight and folded too;
    // each stands whole right behind its player's name, however long that is, and your own server's players have none.
    [Fact]
    public void With_The_Servers_The_Frame_Is_Wider_And_They_Stay_Whole()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new ListServices();
            services.Settings.RememberLocalPlayer(1_301, "Self");
            var window = services.Open();
            services.StopFrames(window);
            try
            {
                services.Settings.ShowPlayerShortServerName = true;
                NoOne();
                Assert.Equal(408, window.Bounds.Width, 0);

                window.DataContext.Update(
                    [new PlayerPositions.Seen(11, Me + new Vector3(2_300, 0, 0), 0), new PlayerPositions.Seen(12, Me + new Vector3(3_300, 0, 0), 0), new PlayerPositions.Seen(13, Me + new Vector3(4_300, 0, 0), 0)],
                    [
                        new SightPlayer(11, Known: true, "AbcdEfghIjklMnopQrstAbcdEfghIjkl", CharacterClass.Ranger, 1_001, IsEnemy: true), new SightPlayer(12, Known: true, "Efgh", CharacterClass.Sorcerer, 1_001, IsEnemy: true),
                        new SightPlayer(13, Known: true, "Ijkl", CharacterClass.Cleric, 1_301, IsEnemy: true),
                    ], alive: true, 0, 1, Me, false, 0);
                Settle();
                Assert.Equal(408, window.Bounds.Width, 0);
                var server = window.DataContext.Enemies[0].Server;
                Assert.Equal((true, server, ""), (server.Length > 2, window.DataContext.Enemies[1].Server, window.DataContext.Enemies[2].Server));
                var (names, servers) = (Texts("AbcdEfghIjklMnopQrstAbcdEfghIjkl").Concat(Texts("Efgh")).ToArray(), Texts(server));
                Assert.Equal((2, 2), (names.Length, servers.Length));
                for (var i = 0; i < 2; i++)
                {
                    Assert.True(servers[i].TextLayout.WidthIncludingTrailingWhitespace <= servers[i].Bounds.Width + 0.5, $"{servers[i].Bounds} for the server");
                    Assert.Equal(names[i].TranslatePoint(new Point(names[i].Bounds.Width, 0), window)!.Value.X, servers[i].TranslatePoint(default, window)!.Value.X, 1d);
                }

                Assert.True(names[0].TextLayout.TextLines[0].HasCollapsed && !names[1].TextLayout.TextLines[0].HasCollapsed, $"{names[0].Bounds} and {names[1].Bounds} for the names");

                services.Settings.ToggleMinimized(SettingsFlyoutViewModel.PlayerListKey);
                Settle();
                Assert.Equal(408, window.Bounds.Width, 0);
                services.Settings.ToggleMinimized(SettingsFlyoutViewModel.PlayerListKey);
                services.Settings.ShowPlayerShortServerName = false;
                NoOne();
                Assert.Equal(370, window.Bounds.Width, 0);
            }
            finally
            {
                window.Close();
                Dispatcher.UIThread.RunJobs();
            }

            TextBlock[] Texts(string shown) => [.. window.GetVisualDescendants().OfType<TextBlock>().Where(text => text.Text == shown)];

            void NoOne()
            {
                window.DataContext.Update([], [], alive: true, 0, 1, Me, false, 0);
                Settle();
            }

            void Settle()
            {
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
            }
        });
    }

    // In the Abyss Outland the six slots stand at the end of the gear's column and reach into the level's, clear of the widest
    // text it can have, and the kills at the end of the name's, under their head and clear of the level, however long the name is;
    // the frame stays as wide. Anywhere else both take no room.
    [Fact]
    public void In_The_Outland_The_Slots_And_The_Kills_Stand_Clear_Of_The_Level()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new ListServices();
            var window = services.Open();
            services.StopFrames(window);
            try
            {
                Outland.Clear();
                Outland.Entering(190);
                Outland.Spawned(11, PlayerListViewModelTests.Spawn(level: 15, 118_030_001, 118_130_001, 218_030_001, 218_130_001, 218_230_001, 218_330_001), "AbcdEfghIjklMnop");
                foreach (var victim in "abcdefghijkl")
                    OutlandTests.Kill(("AbcdEfghIjklMnop", 3, 2_304), ($"Qrs{victim}", 4, 1_301));
                Update();
                var slots = window.GetVisualDescendants().OfType<GearMarks>().Single();
                var level = window.GetVisualDescendants().OfType<TextBlock>().Single(static text => text.Text == "15 (24)");
                var (end, start) = (level.TranslatePoint(new Point(level.TextLayout.WidthIncludingTrailingWhitespace, 0), window)!.Value.X, slots.TranslatePoint(default, window)!.Value.X);
                Assert.True(level.TextLayout.WidthIncludingTrailingWhitespace <= level.Bounds.Width && end + 2 <= start, $"the level ends at {end}, the slots start at {start}");
                Assert.Equal(370, window.Bounds.Width, 0);
                var (name, kills) = (Text("AbcdEfghIjklMnop"), Text("12"));
                var head = window.GetVisualDescendants().OfType<Button>().Single(static button => button.CommandParameter is PlayerListSort.Kills);
                var (from, to) = (kills.TranslatePoint(default, window)!.Value.X, kills.TranslatePoint(new Point(kills.Bounds.Width, 0), window)!.Value.X);
                Assert.True(kills.TextLayout.WidthIncludingTrailingWhitespace <= kills.Bounds.Width + 0.5, $"{kills.Bounds} for the kills");
                Assert.True(name.Bounds.Width > 50 && name.TranslatePoint(new Point(name.Bounds.Width, 0), window)!.Value.X <= from, $"the name in {name.Bounds}, the kills from {from}");
                Assert.True(to + 6 <= level.TranslatePoint(default, window)!.Value.X, $"the kills end at {to}, the level starts at {level.TranslatePoint(default, window)}");
                Assert.True(head.IsEffectivelyVisible);
                Assert.Equal(to, head.TranslatePoint(new Point(head.Bounds.Width, 0), window)!.Value.X, 1d);

                Outland.Clear();
                Update();
                Assert.Equal((0d, null), (slots.Bounds.Width, slots.Gear));
                Assert.Equal((false, false), (head.IsEffectivelyVisible, kills.IsEffectivelyVisible));
            }
            finally
            {
                Outland.Clear();
                window.Close();
                Dispatcher.UIThread.RunJobs();
            }

            TextBlock Text(string shown) => window.GetVisualDescendants().OfType<TextBlock>().Single(text => text.Text == shown);

            void Update()
            {
                window.DataContext.Update([new PlayerPositions.Seen(11, Me + new Vector3(2_300, 0, 0), 0)], [new SightPlayer(11, Known: true, "AbcdEfghIjklMnop", CharacterClass.Ranger, IsEnemy: true)],
                    alive: true, 0, 1, Me, false, 0);
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
            }
        });
    }

    // The frame's settings in a folder of their own; it opens mid-screen, so Windows doesn't push it back.
    private sealed class ListServices : IDisposable
    {
        private readonly IconGeometries _icons = new();
        private readonly ProcessForegroundWatcher _watcher = new();
        private readonly AvaloniaFrameClockService _frameClock = new();
        private readonly LanguageService _language = new();
        private readonly GameResourceService _resources;
        private readonly PlayerNameDisplayService _names;

        public ListServices()
        {
            // The alert's sound stays quiet.
            AlertSoundPlayer.Muted = true;
            (Localization, _) = ViewTestServices.Get();
            Application.Current!.Resources.MergedDictionaries.Add(_icons);
            SettingsService = new SettingsService(Path.Combine(Path.GetTempPath(), $"aion2flow-players-{Guid.NewGuid():N}", "settings.json"));
            UiScale = new UiScaleService(SettingsService);
            _names = new PlayerNameDisplayService(SettingsService, Localization);
            Settings = new SettingsFlyoutViewModel(Localization, _language, SettingsService, _names, UiScale, new AppUpdateService(), _watcher, new GlobalHotkeyService())
            {
                PlayerListEnabled = true
            };
            _resources = new GameResourceService(_language);
        }

        public LocalizationService Localization { get; }

        public SettingsService SettingsService { get; }

        public UiScaleService UiScale { get; }

        public SettingsFlyoutViewModel Settings { get; }

        public PlayerListWindow Open()
        {
            var window = new PlayerListWindow(_frameClock, UiScale, SettingsService)
            {
                DataContext = new PlayerListViewModel(new WinDivertCaptureService(new ProcessPortDiscoveryService()), Localization, Settings, _resources, _names)
            };
            var screen = window.Screens.Primary!.WorkingArea;
            SettingsService.Update(s => s.PlayerListPosition ??= new System.Drawing.Point(screen.X + screen.Width / 2 - 200, screen.Y + 100));
            window.Show();
            Dispatcher.UIThread.RunJobs();
            return window;
        }

        // No more frame ticks for that window.
        public void StopFrames(PlayerListWindow window) => _frameClock.Detach(window);

        public void Dispose()
        {
            AlertSoundPlayer.Muted = false;
            _frameClock.Dispose();
            _resources.Dispose();
            _names.Dispose();
            UiScale.Dispose();
            _watcher.Dispose();
            Application.Current!.Resources.MergedDictionaries.Remove(_icons);
            var folder = Path.GetDirectoryName(SettingsService.FilePath)!;
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }
}
