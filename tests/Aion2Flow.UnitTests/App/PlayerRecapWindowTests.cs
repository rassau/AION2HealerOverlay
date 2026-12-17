using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Cloris.Aion2Flow.Assets.Icons;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Hotkeys;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.ViewModels;
using Cloris.Aion2Flow.Views;

namespace Cloris.Aion2Flow.Tests.App;

// The player recap frame's window (build 133): its gear, and its own size and opacity. No one of your group is known, so it
// shows its title line alone; it opens mid-screen, so Windows doesn't push it back.
[Collection(AvaloniaTestCollection.Name)]
public sealed class PlayerRecapWindowTests
{
    // The gear (the user's wish, 16 Dec 2026): first in the title line, the frame's name on hover, only while the overlay has
    // focus, gone while the frame is folded; a click opens the settings at the tab the recap shares with the player history.
    // The frame's size and opacity follow their sliders.
    [Fact]
    public void The_Gear_Opens_The_Player_History_Tab_And_The_Frame_Has_Its_Own_Size_And_Opacity()
    {
        AvaloniaTestHost.Run(() =>
        {
            var (localization, _) = ViewTestServices.Get();
            var icons = new IconGeometries();
            Application.Current!.Resources.MergedDictionaries.Add(icons);
            var folder = Path.Combine(Path.GetTempPath(), $"aion2flow-recap-{Guid.NewGuid():N}");
            // Let go of after the windows have closed.
            var settingsService = new SettingsService(Path.Combine(folder, "settings.json"));
            using var uiScale = new UiScaleService(settingsService);
            using var watcher = new ProcessForegroundWatcher();
            using var names = new PlayerNameDisplayService(settingsService, localization);
            using var frameClock = new AvaloniaFrameClockService();
            PlayerRecapWindow? window = null;
            try
            {
                var settings = new SettingsFlyoutViewModel(localization, new LanguageService(), settingsService, names, uiScale, new AppUpdateService(), watcher,
                    new GlobalHotkeyService());
                window = new PlayerRecapWindow(frameClock, uiScale, settingsService, settings)
                {
                    DataContext = new PlayerRecapViewModel(new PlayerHistoryStore(Path.Combine(folder, "player-history.json")), localization, static _ => "",
                        static () => null, static () => [])
                };
                var screen = window.Screens.Primary!.WorkingArea;
                settingsService.Update(s => s.PlayerRecapPosition = new System.Drawing.Point(screen.X + screen.Width / 2 - 150, screen.Y + 100));
                window.Show();
                Dispatcher.UIThread.RunJobs();

                var gear = window.TitleLine.Children.OfType<Button>().First();
                Assert.Equal((1, localization["PlayerRecap_Title"]), (Grid.GetColumn(gear), ToolTip.GetTip(gear)));
                window.SetAppFocusPresentation(false);
                Assert.Equal((0d, false), (gear.Opacity, gear.IsHitTestVisible));
                window.SetAppFocusPresentation(true);
                Assert.True(gear.IsHitTestVisible && gear.Opacity > 0);
                gear.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(SettingsTab.PlayerHistory, settings.Tab);

                Assert.Equal((1d, 1d), (((Control)window.Content!).Opacity, uiScale.GetWindowScale(window)));
                (settings.PlayerRecapOpacityPercent, settings.PlayerRecapScalePercent) = (60, 125);
                Dispatcher.UIThread.RunJobs();
                Assert.Equal((0.6, 1.25), (((Control)window.Content!).Opacity, uiScale.GetWindowScale(window)));

                settings.ToggleMinimized(SettingsFlyoutViewModel.PlayerRecapKey);
                Dispatcher.UIThread.RunJobs();
                Assert.False(gear.IsEffectivelyVisible);
            }
            finally
            {
                // The gear's settings window is one for the whole app: left open, a later test would get it.
                SettingsWindow.CloseOpen();
                window?.Close();
                Dispatcher.UIThread.RunJobs();
                Application.Current.Resources.MergedDictionaries.Remove(icons);
                if (Directory.Exists(folder))
                    Directory.Delete(folder, recursive: true);
            }
        });
    }
}
