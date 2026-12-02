using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Cloris.Aion2Flow.Assets.Icons;
using Cloris.Aion2Flow.Capture;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.SceneRuntime.Stores;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Hotkeys;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.ViewModels;
using Cloris.Aion2Flow.Views;

namespace Cloris.Aion2Flow.Tests.App;

// The PvP death recap's window: as wide without a recap (its title line alone) as with one; a death shows how long you
// lasted and each player with their skills and debuffs, each line with its hover text; the eye folds it to its title line,
// as wide, and back; the set time after the respawn it's the title line alone again. The players are made up, the skill
// codes the game data's.
[Collection(AvaloniaTestCollection.Name)]
public sealed class PvpRecapWindowTests
{
    private const long Died = 1_796_164_769_630;

    [Fact]
    public void A_Death_Shows_Its_Players_And_The_Frame_Keeps_Its_Width()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new RecapServices();
            var window = services.Open();
            // No frame ticks from here on: the recap comes from the test alone.
            services.StopFrames(window);
            try
            {
                window.UpdateLayout();
                var empty = window.Bounds.Size;
                Assert.False(window.Recap.IsVisible);

                var recap = new DeathRecap(1, Died, Died - 10_000, null, 30_000, 10_000,
                [
                    new DeathRecapPlayer(101, "Abcd", CharacterClass.Ranger, 0, 7_000,
                        [new DeathRecapSkill(14_340_000, 5_000, 3, Died - 4_800), new DeathRecapSkill(14_100_000, 2_000, 1, Died - 2_000)],
                        [new DeathRecapDebuff(14_050_057, 140_500_001, 17, 6_000, Died - 3_000, 1)]),
                    new DeathRecapPlayer(102, "Efgh", CharacterClass.Sorcerer, 0, 3_000, [new DeathRecapSkill(15_090_000, 3_000, 2, Died - 1_500)], []),
                ]);
                window.DataContext.Update(recap, 0, Died + 100);
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                Assert.True(window.Recap.IsEffectivelyVisible);
                Assert.Equal(empty.Width, window.Bounds.Width);
                Assert.True(window.Bounds.Height > empty.Height + 100, $"{window.Bounds.Height} with the recap, {empty.Height} without");
                // Each skill's and debuff's line says what it does on hover (SkillTipTemplate); a debuff's is framed red.
                var lines = window.GetVisualDescendants().OfType<Grid>().Where(static grid => grid.DataContext is PvpRecapLine).ToArray();
                Assert.Equal(4, lines.Length);
                Assert.All(lines, static line => Assert.IsType<SkillTip>(ToolTip.GetTip(line)));
                Assert.Equal([false, false, true, false], lines.Select(static line => line.Classes.Contains("debuff")));

                services.Settings.ToggleMinimized(SettingsFlyoutViewModel.PvpRecapKey);
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                Assert.False(window.Recap.IsEffectivelyVisible);
                Assert.True(window.Bounds.Height <= empty.Height + 0.5, $"{window.Bounds.Height} folded, {empty.Height} without a recap");
                // Folded, the title line keeps the frame's width, so the eye stays under the mouse.
                Assert.Equal(empty.Width, window.Bounds.Width);
                services.Settings.ToggleMinimized(SettingsFlyoutViewModel.PvpRecapKey);
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                Assert.True(window.Recap.IsEffectivelyVisible);

                window.DataContext.Update(recap with { RespawnedAtMilliseconds = Died + 4_000 }, 25_000, Died + 34_000);
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                Assert.False(window.Recap.IsVisible);
                Assert.Equal(empty, window.Bounds.Size);
            }
            finally
            {
                window.Close();
                Dispatcher.UIThread.RunJobs();
            }
        });
    }

    // The frame's settings in a folder of their own; it opens mid-screen, so Windows doesn't push it back.
    private sealed class RecapServices : IDisposable
    {
        private readonly IconGeometries _icons = new();
        private readonly ProcessForegroundWatcher _watcher = new();
        private readonly AvaloniaFrameClockService _frameClock = new();
        private readonly LanguageService _language = new();
        private readonly GameResourceService _resources;
        private readonly PlayerNameDisplayService _names;

        public RecapServices()
        {
            (Localization, _) = ViewTestServices.Get();
            Application.Current!.Resources.MergedDictionaries.Add(_icons);
            SettingsService = new SettingsService(Path.Combine(Path.GetTempPath(), $"aion2flow-recap-{Guid.NewGuid():N}", "settings.json"));
            UiScale = new UiScaleService(SettingsService);
            _names = new PlayerNameDisplayService(SettingsService, Localization);
            Settings = new SettingsFlyoutViewModel(Localization, _language, SettingsService, _names, UiScale, new AppUpdateService(), _watcher, new GlobalHotkeyService())
            {
                PvpRecapEnabled = true
            };
            _resources = new GameResourceService(_language);
        }

        public LocalizationService Localization { get; }

        public SettingsService SettingsService { get; }

        public UiScaleService UiScale { get; }

        public SettingsFlyoutViewModel Settings { get; }

        public PvpRecapWindow Open()
        {
            var window = new PvpRecapWindow(_frameClock, UiScale, SettingsService)
            {
                DataContext = new PvpRecapViewModel(new WinDivertCaptureService(new ProcessPortDiscoveryService()), Localization, Settings, _resources, _names)
            };
            var screen = window.Screens.Primary!.WorkingArea;
            SettingsService.Update(s => s.PvpRecapPosition ??= new System.Drawing.Point(screen.X + screen.Width / 2 - 150, screen.Y + 100));
            window.Show();
            Dispatcher.UIThread.RunJobs();
            return window;
        }

        // No more frame ticks for that window.
        public void StopFrames(PvpRecapWindow window) => _frameClock.Detach(window);

        public void Dispose()
        {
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
