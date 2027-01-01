using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Cloris.Aion2Flow.Assets.Icons;
using Cloris.Aion2Flow.Capture;
using Cloris.Aion2Flow.Controls;
using Cloris.Aion2Flow.Presentation;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.SceneRuntime.Stores;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Hotkeys;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.ViewModels;
using Cloris.Aion2Flow.Views;

namespace Cloris.Aion2Flow.Tests.App;

[Collection(AvaloniaTestCollection.Name)]
public sealed class GroupFrameSidesTests
{
    // A row left to right: outwards from the HP bar the distance, the arrow and the auras, each on its own side or off
    // ("first" and "last" are the member's first and last aura, mirrored on the left). Whatever the sides, the HP bars
    // line up whatever number of auras each row has, and stay where they are on screen as auras come and go: with the
    // auras on the left the frame grows leftwards, keeping its top right corner where it was saved. A Hidden Cube's
    // banner lines up with the bars too, its distance and arrow right of it whatever the members' sides (left of it,
    // mirrored, when the frame grows to the left).
    [Theory]
    [InlineData(GroupFrameSide.Right, GroupFrameSide.Right, GroupFrameSide.Right, "hp distance arrow first last")]
    [InlineData(GroupFrameSide.Left, GroupFrameSide.Left, GroupFrameSide.Left, "last first arrow distance hp")]
    [InlineData(GroupFrameSide.Left, GroupFrameSide.Right, GroupFrameSide.Right, "last first hp distance arrow")]
    [InlineData(GroupFrameSide.Right, GroupFrameSide.Left, GroupFrameSide.Right, "arrow hp distance first last")]
    [InlineData(GroupFrameSide.Off, GroupFrameSide.Right, GroupFrameSide.Left, "distance hp arrow")]
    [InlineData(GroupFrameSide.Left, GroupFrameSide.Off, GroupFrameSide.Off, "last first hp")]
    public void Each_Part_Goes_On_Its_Own_Side(GroupFrameSide auras, GroupFrameSide arrow, GroupFrameSide distance, string order)
    {
        AvaloniaTestHost.Run(() =>
        {
            var (localization, _) = ViewTestServices.Get();
            var icons = new IconGeometries();
            Application.Current!.Resources.MergedDictionaries.Add(icons);
            var settingsService = new SettingsService(Path.Combine(Path.GetTempPath(), $"aion2flow-groupframe-{Guid.NewGuid():N}.json"));
            var language = new LanguageService();
            using var uiScale = new UiScaleService(settingsService);
            var settings = new SettingsFlyoutViewModel(localization, language, settingsService, new PlayerNameDisplayService(settingsService, localization), uiScale,
                new AppUpdateService(), new ProcessForegroundWatcher(), new GlobalHotkeyService())
            {
                GroupFrameAuraSide = auras,
                GroupFrameArrowSide = arrow,
                GroupFrameDistanceSide = distance,
            };
            var viewModel = new GroupFrameViewModel(new WinDivertCaptureService(new ProcessPortDiscoveryService()), new GameResourceService(language), localization, settings);
            var frameClock = new AvaloniaFrameClockService();
            var window = new GroupFrameWindow(frameClock, localization, uiScale, settingsService) { DataContext = viewModel };
            // Mid-screen, so the frame fits whichever way it grows: off the screen Windows would push it back (the CI
            // machines' screens are 1024 x 768).
            var screen = window.Screens.Primary!.WorkingArea;
            var corner = new System.Drawing.Point(screen.X + screen.Width / 2, screen.Y + 100);
            settingsService.Update(value => value.GroupFramePosition = corner);
            try
            {
                window.Show();
                Dispatcher.UIThread.RunJobs();
                // Without capture every frame empties the rows: none from here on.
                frameClock.Dispose();
                var three = Row(1, 3);
                var none = Row(2, 0);
                viewModel.Members.Clear();
                viewModel.Members.Add(three);
                viewModel.Members.Add(none);
                Dispatcher.UIThread.RunJobs();

                var parts = Parts(window, three);
                Assert.Equal(order, string.Join(' ', parts.OrderBy(part => X(window, part.Value)).Select(part => part.Key)));
                var hp = parts["hp"];
                Assert.Equal(X(window, hp), X(window, Parts(window, none)["hp"]));
                Assert.Equal(corner.X, auras == GroupFrameSide.Left ? window.Position.X + (int)Math.Round(window.Bounds.Width * window.DesktopScaling) : window.Position.X);

                var hpOnScreen = ScreenX(window, hp);
                var width = window.Bounds.Width;
                for (var i = 0; i < 5; i++)
                    none.MyAuras.Add(Icon());
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(auras != GroupFrameSide.Off, window.Bounds.Width > width);
                Assert.InRange(ScreenX(window, hp), hpOnScreen - 1, hpOnScreen + 1);

                none.MyAuras.Clear();
                Dispatcher.UIThread.RunJobs();
                Assert.InRange(ScreenX(window, hp), hpOnScreen - 1, hpOnScreen + 1);

                window.Close();
                // And once more, already gone, as Avalonia's Shutdown() closes it after the meter did ("Update now",
                // Windows shutting down): the place stays.
                window.Close();
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(corner, settingsService.Current.GroupFramePosition);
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

    // Pins the direction arrows' setting (build 138): hidden, a member's row has neither its distance nor its arrow, whatever
    // their sides; shown again they're back on them at once, and Auto shows them for a Chanter (or a Cleric), not for a
    // Templar.
    [Fact]
    public void Hidden_Direction_Arrows_Take_The_Distance_And_The_Arrow_Off()
    {
        AvaloniaTestHost.Run(() =>
        {
            var (localization, _) = ViewTestServices.Get();
            var icons = new IconGeometries();
            Application.Current!.Resources.MergedDictionaries.Add(icons);
            var settingsService = new SettingsService(Path.Combine(Path.GetTempPath(), $"aion2flow-groupframe-{Guid.NewGuid():N}.json"));
            var language = new LanguageService();
            using var uiScale = new UiScaleService(settingsService);
            var settings = new SettingsFlyoutViewModel(localization, language, settingsService, new PlayerNameDisplayService(settingsService, localization), uiScale,
                new AppUpdateService(), new ProcessForegroundWatcher(), new GlobalHotkeyService())
            {
                DirectionArrows = AggroColumnMode.Hide,
            };
            var viewModel = new GroupFrameViewModel(new WinDivertCaptureService(new ProcessPortDiscoveryService()), new GameResourceService(language), localization, settings);
            var frameClock = new AvaloniaFrameClockService();
            var window = new GroupFrameWindow(frameClock, localization, uiScale, settingsService) { DataContext = viewModel };
            try
            {
                window.Show();
                Dispatcher.UIThread.RunJobs();
                // Without capture every frame empties the rows: none from here on.
                frameClock.Dispose();
                var row = Row(1, 3);
                viewModel.Members.Clear();
                viewModel.Members.Add(row);
                string Shown()
                {
                    Dispatcher.UIThread.RunJobs();
                    return string.Join(' ', Parts(window, row).OrderBy(part => X(window, part.Value)).Select(part => part.Key));
                }

                Assert.Equal("hp first last", Shown());
                settings.DirectionArrows = AggroColumnMode.Show;
                Assert.Equal("hp distance arrow first last", Shown());
                (settings.DirectionArrows, settings.LocalPlayerClass) = (AggroColumnMode.Auto, CharacterClass.Templar);
                Assert.Equal("hp first last", Shown());
                settings.LocalPlayerClass = CharacterClass.Chanter;
                Assert.Equal("hp distance arrow first last", Shown());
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

    // Each slider of the frame's "Opacity" submenu fades just its part, 100% being the part's own look; out of range
    // still dims the HP bar on top of it, and the value is kept with the settings.
    [Fact]
    public void Each_Part_Fades_As_Its_Slider_Says()
    {
        AvaloniaTestHost.Run(() =>
        {
            var (localization, _) = ViewTestServices.Get();
            var icons = new IconGeometries();
            Application.Current!.Resources.MergedDictionaries.Add(icons);
            var settingsService = new SettingsService(Path.Combine(Path.GetTempPath(), $"aion2flow-groupframe-{Guid.NewGuid():N}.json"));
            var language = new LanguageService();
            using var uiScale = new UiScaleService(settingsService);
            var settings = new SettingsFlyoutViewModel(localization, language, settingsService, new PlayerNameDisplayService(settingsService, localization), uiScale,
                new AppUpdateService(), new ProcessForegroundWatcher(), new GlobalHotkeyService())
            {
                GroupFrameHpOpacityPercent = 50,
                GroupFrameAuraOpacityPercent = 60,
                GroupFrameArrowOpacityPercent = 70,
                GroupFrameDistanceOpacityPercent = 80,
            };
            var viewModel = new GroupFrameViewModel(new WinDivertCaptureService(new ProcessPortDiscoveryService()), new GameResourceService(language), localization, settings);
            var frameClock = new AvaloniaFrameClockService();
            var window = new GroupFrameWindow(frameClock, localization, uiScale, settingsService) { DataContext = viewModel };
            try
            {
                window.Show();
                Dispatcher.UIThread.RunJobs();
                frameClock.Dispose();
                var row = Row(1, 1);
                viewModel.Members.Clear();
                viewModel.Members.Add(row);
                Dispatcher.UIThread.RunJobs();

                var parts = Parts(window, row);
                var hp = (Panel)parts["hp"];
                var bar = hp.Children[0];
                var auras = ((Grid)hp.Parent!).Children.OfType<ReversibleStackPanel>().Single();
                var arrow = ((Panel)parts["arrow"]).Children[0];
                var distance = ((Panel)parts["distance"]).Children[0];
                Assert.Equal(new[] { 1, 0.5, 0.6, 0.7, 0.8 }, new[] { hp.Opacity, bar.Opacity, auras.Opacity, arrow.Opacity, distance.Opacity });

                // The Visuals tab: the frame's scale, then the opacities. The frame's own tab has the buffs' opacity in its
                // "Buffs and debuffs" section instead, last there.
                var menu = new MenuItem();
                _ = new GroupFrameSettingsMenu(settings, menu.Items, GroupFrameRows.Visuals | GroupFrameRows.AuraOpacity);
                var sliders = menu.Items.Cast<MenuItem>().Skip(1).Select(item => ((Grid)item.Header!).Children.OfType<Slider>().Single()).ToList();
                Assert.Equal(new[] { 50d, 60, 70, 80 }, sliders.Select(slider => slider.Value));
                var frameVisuals = new MenuItem();
                _ = new GroupFrameSettingsMenu(settings, frameVisuals.Items, GroupFrameRows.Visuals);
                Assert.Equal(new[] { 50d, 70, 80 }, frameVisuals.Items.Cast<MenuItem>().Skip(1).Select(item => ((Grid)item.Header!).Children.OfType<Slider>().Single().Value));
                var aurasMenu = new MenuItem();
                _ = new GroupFrameSettingsMenu(settings, aurasMenu.Items, GroupFrameRows.Auras | GroupFrameRows.AuraOpacity);
                Assert.Equal(60, ((Grid)aurasMenu.Items.Cast<MenuItem>().Last().Header!).Children.OfType<Slider>().Single().Value);
                sliders[0].Value = 30;
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(30, settings.GroupFrameHpOpacityPercent);
                Assert.Equal(0.3, bar.Opacity);

                row.IsOutOfRange = true;
                Dispatcher.UIThread.RunJobs();
                Assert.Equal((0.45, 0.3), (hp.Opacity, bar.Opacity));

                settings.SaveOverlayOpacity();
                Assert.Equal(30, new SettingsService(settingsService.FilePath).Current.GroupFrameHpOpacityPercent);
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

    // The grip under the HP bars (seen and hit while the overlay has focus, keeping its room while the game has it) sets how
    // wide and how tall they are, every row's with them, the title line's middle as wide, in the frame's own units under its
    // scale.
    // Under the bars' right end, or their left end while the frame grows to the left (auras on the left), it stays under the
    // pointer while the bars' other end stays where it is. Never under the size the bars had before it (180 x 24) nor over
    // three times it; kept once let go, so a frame opened anew has it. Folded, it's gone; without rows it sets the width
    // alone. The frame's corner 40 px in from the side it grows away from, so it fits the CI machines' 1024 x 768 screens.
    [Theory]
    [InlineData(GroupFrameSide.Right, 100)]
    [InlineData(GroupFrameSide.Left, 100)]
    [InlineData(GroupFrameSide.Right, 150)]
    [InlineData(GroupFrameSide.Left, 150)]
    public void The_Grip_Sizes_Every_Bar_And_Follows_The_Pointer(GroupFrameSide auras, int scalePercent)
    {
        AvaloniaTestHost.Run(() =>
        {
            var (localization, _) = ViewTestServices.Get();
            var icons = new IconGeometries();
            Application.Current!.Resources.MergedDictionaries.Add(icons);
            var settingsService = new SettingsService(Path.Combine(Path.GetTempPath(), $"aion2flow-groupframe-{Guid.NewGuid():N}.json"));
            var language = new LanguageService();
            using var uiScale = new UiScaleService(settingsService);
            var settings = new SettingsFlyoutViewModel(localization, language, settingsService, new PlayerNameDisplayService(settingsService, localization), uiScale,
                new AppUpdateService(), new ProcessForegroundWatcher(), new GlobalHotkeyService())
            {
                GroupFrameAuraSide = auras,
            };
            var viewModel = new GroupFrameViewModel(new WinDivertCaptureService(new ProcessPortDiscoveryService()), new GameResourceService(language), localization, settings);
            var (left, scale) = (auras == GroupFrameSide.Left, scalePercent / 100d);
            var sign = left ? -1 : 1;
            var frameClock = new AvaloniaFrameClockService();
            var window = new GroupFrameWindow(frameClock, localization, uiScale, settingsService) { DataContext = viewModel };
            var screen = window.Screens.Primary!.WorkingArea;
            var corner = new System.Drawing.Point(left ? screen.Right - 40 : screen.X + 40, screen.Y + 100);
            settingsService.Update(value => value.GroupFramePosition = corner);
            GroupFrameWindow? again = null;
            try
            {
                window.SetScalePercent(scalePercent);
                window.Show();
                Dispatcher.UIThread.RunJobs();
                // Without capture every frame empties the rows: none from here on.
                frameClock.Dispose();
                var (one, two) = (Row(1, 3), Row(2, 0));
                viewModel.Members.Clear();
                viewModel.Members.Add(one);
                viewModel.Members.Add(two);
                window.SetAppFocusPresentation(true);
                Dispatcher.UIThread.RunJobs();
                var grip = window.Grip;
                Panel[] bars = [Bar(window, one), Bar(window, two)];
                var title = ((Grid)window.TitleLine.Children[0]).Children[0];

                // The game's focus: the grip can't be seen or hit, and keeps its room.
                var height = window.Bounds.Height;
                window.SetAppFocusPresentation(false);
                Dispatcher.UIThread.RunJobs();
                Assert.Equal((0d, false, true), (grip.Opacity, grip.IsHitTestVisible, grip.IsEffectivelyVisible));
                Assert.Equal(height, window.Bounds.Height);
                window.SetAppFocusPresentation(true);
                Dispatcher.UIThread.RunJobs();
                Assert.Equal((1d, true), (grip.Opacity, grip.IsHitTestVisible));

                // At first as large as before the grip; the grip's outer edge under the bars' end that moves.
                foreach (var bar in bars)
                    HasSize(bar, 180, 24);
                Near(180, title.Bounds.Width);
                Assert.Equal(left ? "BottomLeftCorner" : "BottomRightCorner", grip.Cursor?.ToString());
                Near(OnScreen(window, bars[1], left ? 0 : bars[1].Bounds.Width, 0).X, OnScreen(window, grip, left ? 0 : grip.Bounds.Width, 0).X);

                // 60 px outward and 60 down: the bars that much wider and, two rows, each half that taller, at 100 % (whole
                // units at 150 % too, so the grip lands where the pointer is at any display scaling).
                var (gripAt, fixedEnd, position) = (Middle(window, grip), FixedEnd(), window.Position);
                var press = RotationExplorerWindowTests.Drag(window, grip, new Vector(sign * 60, 60));
                Dispatcher.UIThread.RunJobs();
                Assert.True(press.Handled);
                foreach (var bar in bars)
                    HasSize(bar, 180 + 60 / scale, 24 + 30 / scale);
                Near(bars[0].Bounds.Width, title.Bounds.Width);
                var gripNow = Middle(window, grip);
                Near(gripAt.X + sign * 60 * window.DesktopScaling, gripNow.X, 2);
                Near(gripAt.Y + 60 * window.DesktopScaling, gripNow.Y, 2);
                Near(fixedEnd, FixedEnd());
                Assert.True(left ? window.Position.X < position.X : window.Position == position, $"{window.Position} after {position}");
                Near(180 + 60 / scale, Kept().Width);
                Near(24 + 30 / scale, Kept().Height);

                // Inward past the least: as large as before the grip, and kept.
                RotationExplorerWindowTests.Drag(window, grip, new Vector(-sign * 400, -400));
                Dispatcher.UIThread.RunJobs();
                foreach (var bar in bars)
                    HasSize(bar, 180, 24);
                Near(180, title.Bounds.Width);
                Assert.Equal((180, 24), Kept());

                // Outward past the most, at 100 % (larger, the frame wouldn't fit the screen): three times that, and kept.
                if (scalePercent == 100)
                {
                    RotationExplorerWindowTests.Drag(window, grip, new Vector(sign * 400, 200));
                    Dispatcher.UIThread.RunJobs();
                    foreach (var bar in bars)
                        HasSize(bar, 540, 72);
                    Assert.Equal((540, 72), Kept());
                }

                // Folded, the grip goes with the rows.
                settings.ToggleMinimized(SettingsFlyoutViewModel.GroupFrameKey);
                Dispatcher.UIThread.RunJobs();
                Assert.False(grip.IsEffectivelyVisible);
                settings.ToggleMinimized(SettingsFlyoutViewModel.GroupFrameKey);
                Dispatcher.UIThread.RunJobs();
                Assert.True(grip.IsEffectivelyVisible);

                // Without rows the grip sets the width alone: 100 px inward at 100 %, 60 px outward at 150 %.
                var (width, barHeight) = Kept();
                viewModel.Members.Clear();
                Dispatcher.UIThread.RunJobs();
                var by = scalePercent == 100 ? -100 : 60;
                RotationExplorerWindowTests.Drag(window, grip, new Vector(sign * by, 60));
                Dispatcher.UIThread.RunJobs();
                var kept = (Width: width + (int)(by / scale), Height: barHeight);
                Assert.Equal(kept, Kept());
                Near(kept.Width, title.Bounds.Width);

                // Opened anew over the same settings: at the size kept. Closing saved the corner the frame grows away from
                // where it was before all the drags.
                window.Close();
                Dispatcher.UIThread.RunJobs();
                Assert.InRange(settingsService.Current.GroupFramePosition!.Value.X, corner.X - 1, corner.X + 1);
                var againClock = new AvaloniaFrameClockService();
                again = new GroupFrameWindow(againClock, localization, uiScale, settingsService) { DataContext = viewModel };
                again.Show();
                Dispatcher.UIThread.RunJobs();
                againClock.Dispose();
                var three = Row(3, 0);
                viewModel.Members.Clear();
                viewModel.Members.Add(three);
                Dispatcher.UIThread.RunJobs();
                HasSize(Bar(again, three), kept.Width, kept.Height);
            }
            finally
            {
                if (window.IsVisible)
                    window.Close();
                if (again is { IsVisible: true })
                    again.Close();
                Dispatcher.UIThread.RunJobs();
                Application.Current.Resources.MergedDictionaries.Remove(icons);
                File.Delete(settingsService.FilePath);
            }

            // The bars' end that doesn't move, on the screen: their left one, or their right one while the frame grows to the left.
            int FixedEnd()
            {
                var bar = Bar(window, viewModel.Members[0]);
                return OnScreen(window, bar, left ? bar.Bounds.Width : 0, 0).X;
            }

            // The size kept in the settings, as the frame shows it (its resources).
            (int Width, int Height) Kept()
            {
                var saved = new SettingsService(settingsService.FilePath).Current;
                Assert.Equal(saved.GroupFrameBarWidth, (int)(double)window.Resources["GroupFrameBarWidth"]!);
                Assert.Equal(saved.GroupFrameBarHeight, (int)(double)window.Resources["GroupFrameBarHeight"]!);
                return (saved.GroupFrameBarWidth, saved.GroupFrameBarHeight);
            }
        });
    }

    // With a smaller text (Settings > Visuals > Font size, build 166) the bars are as much smaller, but for the 30 px of gaps in them. The grip stays
    // under the pointer and keeps what that makes at 100 %: with the text as before they're as wide as they look for their text now.
    [Fact]
    public void The_Bars_And_Their_Grip_Go_With_The_Font_Size()
    {
        AvaloniaTestHost.Run(() =>
        {
            var (localization, _) = ViewTestServices.Get();
            var icons = new IconGeometries();
            Application.Current!.Resources.MergedDictionaries.Add(icons);
            var settingsService = new SettingsService(Path.Combine(Path.GetTempPath(), $"aion2flow-groupframe-{Guid.NewGuid():N}.json"));
            var language = new LanguageService();
            using var uiScale = new UiScaleService(settingsService);
            var settings = new SettingsFlyoutViewModel(localization, language, settingsService, new PlayerNameDisplayService(settingsService, localization), uiScale,
                new AppUpdateService(), new ProcessForegroundWatcher(), new GlobalHotkeyService());
            var viewModel = new GroupFrameViewModel(new WinDivertCaptureService(new ProcessPortDiscoveryService()), new GameResourceService(language), localization, settings);
            var frameClock = new AvaloniaFrameClockService();
            var window = new GroupFrameWindow(frameClock, localization, uiScale, settingsService) { DataContext = viewModel };
            var screen = window.Screens.Primary!.WorkingArea;
            settingsService.Update(value => value.GroupFramePosition = new System.Drawing.Point(screen.X + 40, screen.Y + 100));
            window.Styles.Add(AppFont.CreateTopLevelStyle());
            try
            {
                window.Show();
                Dispatcher.UIThread.RunJobs();
                frameClock.Dispose();
                var row = Row(1, 3);
                viewModel.Members.Clear();
                viewModel.Members.Add(row);
                window.SetAppFocusPresentation(true);
                Dispatcher.UIThread.RunJobs();
                var (bar, whole) = (Bar(window, row), window.Bounds.Size);
                HasSize(bar, 180, 24);

                AppFont.Choose(null, 60);
                Dispatcher.UIThread.RunJobs();
                HasSize(bar, 30 + 150 * 0.6, 24 * 0.6);
                Assert.True(window.Bounds.Width < whole.Width - 60 && window.Bounds.Height < whole.Height - 8, $"{window.Bounds.Size} from {whole}");

                RotationExplorerWindowTests.Drag(window, window.Grip, new Vector(60, 0));
                Dispatcher.UIThread.RunJobs();
                HasSize(bar, 180, 24 * 0.6);
                var saved = new SettingsService(settingsService.FilePath).Current;
                Assert.Equal((280, 24), (saved.GroupFrameBarWidth, saved.GroupFrameBarHeight));

                AppFont.Choose(null, 100);
                Dispatcher.UIThread.RunJobs();
                HasSize(bar, 280, 24);
                Assert.Equal(whole.Height, window.Bounds.Height);
            }
            finally
            {
                AppFont.Choose(null, 100);
                window.Close();
                Dispatcher.UIThread.RunJobs();
                Application.Current.Resources.MergedDictionaries.Remove(icons);
                File.Delete(settingsService.FilePath);
            }
        });
    }

    // Each row's class icon at the start of its HP bar (Class icons, on at first): as tall as the bar inside its edge, the
    // fill and the texts right of it; a row whose class isn't known keeps the square empty, so the names line up. Taller
    // bars have larger icons, the names still in their middle. Switched off (its row right after Deaths per boss fight,
    // kept), the bars are as before the icons.
    [Fact]
    public void Class_Icons_Start_Each_Bar_And_The_Rows_Stay_In_Line()
    {
        AvaloniaTestHost.Run(() =>
        {
            var (localization, _) = ViewTestServices.Get();
            var icons = new IconGeometries();
            Application.Current!.Resources.MergedDictionaries.Add(icons);
            var settingsService = new SettingsService(Path.Combine(Path.GetTempPath(), $"aion2flow-groupframe-{Guid.NewGuid():N}.json"));
            var language = new LanguageService();
            using var uiScale = new UiScaleService(settingsService);
            var settings = new SettingsFlyoutViewModel(localization, language, settingsService, new PlayerNameDisplayService(settingsService, localization), uiScale,
                new AppUpdateService(), new ProcessForegroundWatcher(), new GlobalHotkeyService());
            var viewModel = new GroupFrameViewModel(new WinDivertCaptureService(new ProcessPortDiscoveryService()), new GameResourceService(language), localization, settings);
            var cleric = new GroupFrameMemberRow(1) { Name = "Abcd", Class = CharacterClass.Cleric };
            var unknown = new GroupFrameMemberRow(2) { Name = "Efgh" };
            GroupFrameMemberRow[] rows = [cleric, unknown];
            GroupFrameWindow? window = null;
            try
            {
                Assert.True(settings.GroupFrameShowClassIcons);
                window = Open();
                foreach (var row in rows)
                {
                    var (bar, icon, fill) = (Bar(window, row), Part<Viewbox>(window, row, "GroupFrameClassIcon"), Part<SlantedProgressBar>(window, row, "GroupFrameHpBar"));
                    Assert.True(icon.IsEffectivelyVisible);
                    HasSize(icon, 22, 22);
                    Near(1, In(icon, bar).X);
                    Near(1, In(icon, bar).Y);
                    Near(In(icon, bar).X + icon.Bounds.Width + 1, In(fill, bar).X);
                    Near(bar.Bounds.Width - 1, In(fill, bar).X + fill.Bounds.Width);
                    Near(24 + 5, In(Part<TextBlock>(window, row, "GroupFrameName"), bar).X);
                }

                Assert.Same(DisplayIconCache.ResolveClassIcon(CharacterClass.Cleric), Part<Viewbox>(window, cleric, "GroupFrameClassIcon").GetVisualDescendants().OfType<Image>().Single().Source);
                Assert.Null(Part<Viewbox>(window, unknown, "GroupFrameClassIcon").GetVisualDescendants().OfType<Image>().Single().Source);
                Assert.Equal(In(Part<TextBlock>(window, cleric, "GroupFrameName"), Bar(window, cleric)).X, In(Part<TextBlock>(window, unknown, "GroupFrameName"), Bar(window, unknown)).X);

                // Taller bars (the grip's, kept), the frame opened anew: larger icons, the names still in line and in the middle.
                settingsService.Update(static s => s.GroupFrameBarHeight = 48);
                window.Close();
                Dispatcher.UIThread.RunJobs();
                window = Open();
                foreach (var row in rows)
                {
                    var (bar, name) = (Bar(window, row), Part<TextBlock>(window, row, "GroupFrameName"));
                    HasSize(Part<Viewbox>(window, row, "GroupFrameClassIcon"), 46, 46);
                    Near(48 + 5, In(name, bar).X);
                    Near(24, In(name, bar).Y + name.Bounds.Height / 2);
                }

                // Its row in Settings → Group frame, right after the deaths: shown at first; a click hides the icons, kept.
                var menu = new MenuItem();
                var display = new GroupFrameSettingsMenu(settings, menu.Items, GroupFrameRows.Display);
                var items = menu.Items.Cast<MenuItem>().ToList();
                var classIcons = items[items.FindIndex(item => Header(item)[0] == localization["Settings_GroupFrame_Deaths"]) + 1];
                Assert.Equal(new[] { localization["Settings_GroupFrame_ClassIcons"], localization["Settings_MainMetricVisibility_Show"] }, Header(classIcons));
                Assert.Equal(localization["Settings_GroupFrame_ClassIconsTip"], ToolTip.GetTip(classIcons));
                classIcons.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                // As the settings window does on every change.
                display.Refresh();
                Assert.False(settings.GroupFrameShowClassIcons);
                Assert.Equal(localization["Settings_MainMetricVisibility_Hide"], Header(classIcons)[1]);
                Assert.False(new SettingsService(settingsService.FilePath).Current.GroupFrameShowClassIcons);
                Dispatcher.UIThread.RunJobs();
                foreach (var row in rows)
                {
                    var bar = Bar(window, row);
                    Assert.False(Part<Viewbox>(window, row, "GroupFrameClassIcon").IsEffectivelyVisible);
                    Near(1, In(Part<SlantedProgressBar>(window, row, "GroupFrameHpBar"), bar).X);
                    Near(6, In(Part<TextBlock>(window, row, "GroupFrameName"), bar).X);
                    Near(180, bar.Bounds.Width);
                }
            }
            finally
            {
                if (window is { IsVisible: true })
                    window.Close();
                Dispatcher.UIThread.RunJobs();
                Application.Current.Resources.MergedDictionaries.Remove(icons);
                File.Delete(settingsService.FilePath);
            }

            GroupFrameWindow Open()
            {
                var frameClock = new AvaloniaFrameClockService();
                var opened = new GroupFrameWindow(frameClock, localization, uiScale, settingsService) { DataContext = viewModel };
                opened.Show();
                Dispatcher.UIThread.RunJobs();
                // Without capture every frame empties the rows: none from here on.
                frameClock.Dispose();
                viewModel.Members.Clear();
                foreach (var row in rows)
                    viewModel.Members.Add(row);
                Dispatcher.UIThread.RunJobs();
                return opened;
            }
        });
    }

    private static GroupFrameMemberRow Row(int entityId, int auras)
    {
        var row = new GroupFrameMemberRow(entityId) { Name = "Member" };
        for (var i = 0; i < auras; i++)
            row.MyAuras.Add(Icon());
        return row;
    }

    private static GroupFrameAuraIcon Icon() => new(1, null, "Aura", "A", GroupFrameAuraKind.Mine);

    // The parts of a member's row that show, by name.
    private static Dictionary<string, Control> Parts(Window window, GroupFrameMemberRow row)
    {
        var grid = window.GetVisualDescendants().OfType<Grid>().Single(grid => grid.Classes.Contains("GroupFrameRow") && ReferenceEquals(grid.DataContext, row));
        var mine = grid.GetVisualDescendants().OfType<ItemsControl>().Single(items => ReferenceEquals(items.ItemsSource, row.MyAuras));
        var parts = new Dictionary<string, Control?>
        {
            ["hp"] = grid.Children[0],
            ["distance"] = grid.Children.Single(child => child.Classes.Contains("GroupFrameDistanceSlot")),
            ["arrow"] = grid.Children.Single(child => child.Classes.Contains("GroupFrameArrowSlot")),
            ["first"] = row.MyAuras.Count > 0 ? mine.ContainerFromIndex(0) : null,
            ["last"] = row.MyAuras.Count > 0 ? mine.ContainerFromIndex(row.MyAuras.Count - 1) : null,
        };
        return parts.Where(part => part.Value is { IsEffectivelyVisible: true }).ToDictionary(part => part.Key, part => part.Value!);
    }

    private static double X(Window window, Control part) => part.TranslatePoint(default, window)!.Value.X;

    private static int ScreenX(Window window, Control part) => window.PointToScreen(part.TranslatePoint(default, window)!.Value).X;

    // A member's HP bar (the panel its parts are on), and a part of their row by its class.
    private static Panel Bar(Window window, GroupFrameMemberRow row) => (Panel)Parts(window, row)["hp"];

    private static T Part<T>(Window window, GroupFrameMemberRow row, string name) where T : Control =>
        window.GetVisualDescendants().OfType<Grid>().Single(grid => grid.Classes.Contains("GroupFrameRow") && ReferenceEquals(grid.DataContext, row))
            .GetVisualDescendants().OfType<T>().Single(part => part.Classes.Contains(name));

    // Where a control is in another, in the frame's own units; where a point of it is on the screen, and its middle.
    private static Point In(Control control, Visual other) => control.TranslatePoint(default, other)!.Value;

    private static PixelPoint OnScreen(Window window, Control control, double x, double y) => window.PointToScreen(control.TranslatePoint(new Point(x, y), window)!.Value);

    private static PixelPoint Middle(Window window, Control control) => OnScreen(window, control, control.Bounds.Width / 2, control.Bounds.Height / 2);

    // Within the layout's rounding to the screen's pixels.
    private static void Near(double expected, double actual, double within = 1) => Assert.InRange(actual, expected - within, expected + within);

    private static void HasSize(Control control, double width, double height)
    {
        Near(width, control.Bounds.Width);
        Near(height, control.Bounds.Height);
    }

    // A settings row's label and value.
    private static string[] Header(MenuItem item) => [.. ((Grid)item.Header!).Children.OfType<TextBlock>().Select(static text => text.Text ?? string.Empty)];
}
