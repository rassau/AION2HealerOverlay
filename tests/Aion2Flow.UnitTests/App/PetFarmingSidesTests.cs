using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Cloris.Aion2Flow.Assets.Icons;
using Cloris.Aion2Flow.Capture;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Hotkeys;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.ViewModels;
using Cloris.Aion2Flow.Views;

namespace Cloris.Aion2Flow.Tests.App;

[Collection(AvaloniaTestCollection.Name)]
public sealed class PetFarmingSidesTests
{
    // A pet's line left to right: outwards from its name the distance and the arrow, each on its own side or off, mirrored
    // on the left like the group frame's. Whatever the sides, the names line up, and the frame keeps its width and its top
    // left corner as names change (the name's width is fixed; a long one is cut short) and as the first pets come in (empty,
    // it's its title line alone, no text under it).
    [Theory]
    [InlineData(GroupFrameSide.Right, GroupFrameSide.Right, "name distance arrow")]
    [InlineData(GroupFrameSide.Left, GroupFrameSide.Left, "arrow distance name")]
    [InlineData(GroupFrameSide.Left, GroupFrameSide.Right, "arrow name distance")]
    [InlineData(GroupFrameSide.Right, GroupFrameSide.Left, "distance name arrow")]
    [InlineData(GroupFrameSide.Off, GroupFrameSide.Right, "name distance")]
    [InlineData(GroupFrameSide.Right, GroupFrameSide.Off, "name arrow")]
    public void Each_Part_Goes_On_Its_Own_Side(GroupFrameSide arrow, GroupFrameSide distance, string order)
    {
        AvaloniaTestHost.Run(() =>
        {
            var (localization, _) = ViewTestServices.Get();
            var icons = new IconGeometries();
            Application.Current!.Resources.MergedDictionaries.Add(icons);
            var settingsService = new SettingsService(Path.Combine(Path.GetTempPath(), $"aion2flow-petframe-{Guid.NewGuid():N}.json"));
            var language = new LanguageService();
            using var uiScale = new UiScaleService(settingsService);
            using var watcher = new ProcessForegroundWatcher();
            var settings = new SettingsFlyoutViewModel(localization, language, settingsService, new PlayerNameDisplayService(settingsService, localization), uiScale,
                new AppUpdateService(), watcher, new GlobalHotkeyService())
            {
                PetFarmingEnabled = true,
                PetFarmingArrowSide = arrow,
                PetFarmingDistanceSide = distance,
            };
            using var resources = new GameResourceService(language);
            var viewModel = new PetFarmingViewModel(new WinDivertCaptureService(new ProcessPortDiscoveryService()), localization, settings, resources);
            var frameClock = new AvaloniaFrameClockService();
            var window = new PetFarmingWindow(frameClock, localization, uiScale, settingsService) { DataContext = viewModel };
            // Mid-screen, so Windows doesn't push it back (the CI machines' screens are 1024 x 768).
            var screen = window.Screens.Primary!.WorkingArea;
            var corner = new System.Drawing.Point(screen.X + screen.Width / 2, screen.Y + 100);
            settingsService.Update(value => value.PetFarmingPosition = corner);
            try
            {
                window.Show();
                Dispatcher.UIThread.RunJobs();
                // Without capture every frame empties the lines: none from here on.
                frameClock.Dispose();
                viewModel.Pets.Clear();
                Dispatcher.UIThread.RunJobs();
                var empty = window.Bounds.Width;
                Assert.Equal(["FrameTitle"], window.GetVisualDescendants().OfType<TextBlock>().Select(static text => text.Name));

                var (brief, wordy) = (Row(1022, "Abcd"), Row(1110, "Efgh Ijkl Mnop Efgh Ijkl Mnop Efgh Ijkl Mnop"));
                viewModel.Pets.Add(brief);
                viewModel.Pets.Add(wordy);
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(empty, window.Bounds.Width);

                var parts = Parts(window, brief);
                Assert.Equal(order, string.Join(' ', parts.OrderBy(part => X(window, part.Value)).Select(part => part.Key)));
                Assert.Equal(X(window, parts["name"]), X(window, Parts(window, wordy)["name"]));

                var width = window.Bounds.Width;
                wordy.Name = "Ab";
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(width, window.Bounds.Width);
                Assert.Equal(new PixelPoint(corner.X, corner.Y), window.Position);

                window.Close();
                // And once more, already gone, as Avalonia's Shutdown() closes it after the meter did: the place stays.
                window.Close();
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(corner, settingsService.Current.PetFarmingPosition);
            }
            finally
            {
                if (window.IsVisible)
                    window.Close();
                Dispatcher.UIThread.RunJobs();
                Application.Current.Resources.MergedDictionaries.Remove(icons);
                File.Delete(settingsService.FilePath);
            }
        });
    }

    // Pins the direction arrows' setting (build 138): hidden, a pet's line has neither its distance nor its arrow, whatever
    // their sides; shown again they're back at once.
    [Fact]
    public void Hidden_Direction_Arrows_Take_The_Distance_And_The_Arrow_Off()
    {
        AvaloniaTestHost.Run(() =>
        {
            var (localization, _) = ViewTestServices.Get();
            var icons = new IconGeometries();
            Application.Current!.Resources.MergedDictionaries.Add(icons);
            var settingsService = new SettingsService(Path.Combine(Path.GetTempPath(), $"aion2flow-petframe-{Guid.NewGuid():N}.json"));
            var language = new LanguageService();
            using var uiScale = new UiScaleService(settingsService);
            using var watcher = new ProcessForegroundWatcher();
            var settings = new SettingsFlyoutViewModel(localization, language, settingsService, new PlayerNameDisplayService(settingsService, localization), uiScale,
                new AppUpdateService(), watcher, new GlobalHotkeyService())
            {
                PetFarmingEnabled = true,
                DirectionArrows = AggroColumnMode.Hide,
            };
            using var resources = new GameResourceService(language);
            var viewModel = new PetFarmingViewModel(new WinDivertCaptureService(new ProcessPortDiscoveryService()), localization, settings, resources);
            var frameClock = new AvaloniaFrameClockService();
            var window = new PetFarmingWindow(frameClock, localization, uiScale, settingsService) { DataContext = viewModel };
            try
            {
                window.Show();
                Dispatcher.UIThread.RunJobs();
                // Without capture every frame empties the lines: none from here on.
                frameClock.Dispose();
                viewModel.Pets.Clear();
                var pet = Row(1022, "Abcd");
                viewModel.Pets.Add(pet);
                string Shown()
                {
                    Dispatcher.UIThread.RunJobs();
                    return string.Join(' ', Parts(window, pet).OrderBy(part => X(window, part.Value)).Select(part => part.Key));
                }

                Assert.Equal("name", Shown());
                settings.DirectionArrows = AggroColumnMode.Show;
                Assert.Equal("name distance arrow", Shown());
            }
            finally
            {
                if (window.IsVisible)
                    window.Close();
                Dispatcher.UIThread.RunJobs();
                Application.Current.Resources.MergedDictionaries.Remove(icons);
                File.Delete(settingsService.FilePath);
            }
        });
    }

    private static GroupFrameMemberRow Row(int pet, string name) =>
        new(pet) { Name = name, HpText = "3/5", HasArrow = true, DistanceText = "23 m", ArrowYaw = 90 };

    // The parts of a pet's line that show, by name.
    private static Dictionary<string, Control> Parts(Window window, GroupFrameMemberRow row)
    {
        var grid = window.GetVisualDescendants().OfType<Grid>().Single(grid => grid.Classes.Contains("PetFrameRow") && ReferenceEquals(grid.DataContext, row));
        var parts = new Dictionary<string, Control?>
        {
            ["name"] = grid.Children[0],
            ["distance"] = grid.Children.Single(child => child.Classes.Contains("PetFrameDistanceSlot")),
            ["arrow"] = grid.Children.Single(child => child.Classes.Contains("PetFrameArrowSlot")),
        };
        return parts.Where(part => part.Value is { IsEffectivelyVisible: true }).ToDictionary(part => part.Key, part => part.Value!);
    }

    private static double X(Window window, Control part) => part.TranslatePoint(default, window)!.Value.X;
}
