using System.Globalization;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Cloris.Aion2Flow.Assets.Icons;
using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.Localization;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.SceneRuntime.Twins;
using Cloris.Aion2Flow.Presentation;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Hotkeys;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.ViewModels;
using Cloris.Aion2Flow.Views;

namespace Cloris.Aion2Flow.Tests.App;

[Collection(AvaloniaTestCollection.Name)]
public sealed class SettingsWindowTests
{
    [Fact]
    public void A_Frame_Tab_Fades_While_The_Frame_Is_Off_And_A_Gear_Opens_Its_Tab()
    {
        AvaloniaTestHost.Run(() =>
        {
            var (localization, _) = ViewTestServices.Get();
            var icons = new IconGeometries();
            Application.Current!.Resources.MergedDictionaries.Add(icons);
            var folder = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
            SettingsWindow? window = null;
            try
            {
                var settingsService = new SettingsService(Path.Combine(folder, "settings.json"));
                using var uiScale = new UiScaleService(settingsService);
                var settings = new SettingsFlyoutViewModel(localization, new LanguageService(), settingsService, new PlayerNameDisplayService(settingsService, localization), uiScale,
                    new AppUpdateService(), new ProcessForegroundWatcher(), new GlobalHotkeyService());

                // The group frame's gear: its tab, the rest hidden.
                window = SettingsWindow.Open(settings, SettingsTab.GroupFrame, uiScale);
                Dispatcher.UIThread.RunJobs();
                var view = window.GetLogicalDescendants().OfType<SettingsFlyoutView>().Single();
                var groupFrame = view.FindControl<Menu>("GroupFrameMenu")!;
                var fightGraphs = view.FindControl<Menu>("FightGraphsMenu")!;
                Assert.True(groupFrame.IsEffectivelyVisible);
                Assert.False(fightGraphs.IsEffectivelyVisible);

                // Off at first: the frame's settings below its switch fade and take no clicks, but still show their hover texts.
                var faded = (StackPanel)groupFrame.Parent!;
                Assert.False(settings.GroupFrameEnabled);
                Assert.Equal((false, 0.4), (faded.IsEffectivelyEnabled, faded.Opacity));
                Assert.True(ToolTip.GetShowOnDisabled((MenuItem)groupFrame.Items[0]!));
                var enable = (MenuItem)view.FindControl<Menu>("GroupFrameEnableMenu")!.Items[0]!;
                enable.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                Assert.True(settings.GroupFrameEnabled);
                Assert.Equal((true, 1d), (faded.IsEffectivelyEnabled, faded.Opacity));

                // The fight graphs' gear: the same window, at their tab.
                Assert.Same(window, SettingsWindow.Open(settings, SettingsTab.FightGraphs, uiScale));
                Dispatcher.UIThread.RunJobs();
                Assert.True(fightGraphs.IsEffectivelyVisible);
                Assert.False(groupFrame.IsEffectivelyVisible);
            }
            finally
            {
                window?.Close();
                Dispatcher.UIThread.RunJobs();
                Application.Current.Resources.MergedDictionaries.Remove(icons);
                if (Directory.Exists(folder))
                    Directory.Delete(folder, recursive: true);
            }
        });
    }

    // The app's tabs down the left, System last; the frames' and windows' in a column of their own under its heading (build
    // 134), the player history's (build 133) after the twin library's: the tab shown ticks its button alone, the one the
    // tour finds, and a click on the player history's button shows its tab, the history's rows and the recap frame's. Not
    // the skill monitor's tab, whose lists take the game data from the app's services. The frame column, heading and all,
    // is no taller than the page, so the page's fixed 600 (build 138: the grid's) sets the window's height.
    [Fact]
    public void The_Frames_Tabs_Have_A_Column_Of_Their_Own_Beside_The_Others()
    {
        AvaloniaTestHost.Run(() =>
        {
            var (localization, _) = ViewTestServices.Get();
            var icons = new IconGeometries();
            Application.Current!.Resources.MergedDictionaries.Add(icons);
            var folder = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
            SettingsWindow? window = null;
            try
            {
                var settingsService = new SettingsService(Path.Combine(folder, "settings.json"));
                using var uiScale = new UiScaleService(settingsService);
                var settings = new SettingsFlyoutViewModel(localization, new LanguageService(), settingsService, new PlayerNameDisplayService(settingsService, localization), uiScale,
                    new AppUpdateService(), new ProcessForegroundWatcher(), new GlobalHotkeyService());
                window = SettingsWindow.Open(settings, SettingsTab.General, uiScale);
                Dispatcher.UIThread.RunJobs();
                var view = window.GetLogicalDescendants().OfType<SettingsFlyoutView>().Single();
                var app = view.FindControl<StackPanel>("SettingsTabsPanel")!.Children.Cast<ToggleButton>().ToArray();
                var frameColumn = view.FindControl<StackPanel>("FrameTabsPanel")!;
                var frames = frameColumn.Children.Skip(1).Cast<ToggleButton>().ToArray();
                SettingsTab[] appTabs = [SettingsTab.General, SettingsTab.Shortcuts, SettingsTab.Scenes, SettingsTab.Workflows, SettingsTab.Visuals, SettingsTab.Audio, SettingsTab.System];
                Assert.Equal(appTabs, app.Select(static button => (SettingsTab)button.Tag!));
                Assert.Equal(localization["Settings_TabFrames"], Assert.IsType<TextBlock>(frameColumn.Children[0]).Text);
                Assert.Equal(Enum.GetValues<SettingsTab>().Except(appTabs), frames.Select(static button => (SettingsTab)button.Tag!));
                ToggleButton[] buttons = [.. app, .. frames];
                foreach (var tab in Enum.GetValues<SettingsTab>().Where(static tab => tab != SettingsTab.SkillMonitor))
                {
                    settings.Tab = tab;
                    Dispatcher.UIThread.RunJobs();
                    Assert.Same(view.TabButton(tab), Assert.Single(buttons, static button => button.IsChecked == true));
                }

                settings.Tab = SettingsTab.General;
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                var page = view.FindControl<ScrollViewer>("PageScroll")!;
                // Also with a smaller text, with which the window is smaller too (build 166).
                window.Styles.Add(AppFont.CreateTopLevelStyle());
                var heights = new List<double>();
                foreach (var percent in (int[])[50, 65, 80, 100])
                {
                    AppFont.Choose(null, percent);
                    Dispatcher.UIThread.RunJobs();
                    window.UpdateLayout();
                    Assert.True(frameColumn.DesiredSize.Height <= page.Bounds.Height, $"{percent} %: frame column {frameColumn.DesiredSize.Height} > page {page.Bounds.Height}");
                    heights.Add(window.Bounds.Height);
                }

                Assert.Equal(heights.Order().Distinct(), heights);
                var playerHistory = view.TabButton(SettingsTab.PlayerHistory)!;
                Assert.Equal(localization["PlayerHistory_Title"], playerHistory.Content);
                ControlAutomationPeer.CreatePeerForElement(playerHistory).GetProvider<IToggleProvider>()!.Toggle();
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(SettingsTab.PlayerHistory, settings.Tab);
                Assert.All(["PlayerHistoryMenu", "PlayerRecapEnableMenu", "PlayerRecapMenu"], name => Assert.True(view.FindControl<Menu>(name)!.IsEffectivelyVisible));
            }
            finally
            {
                AppFont.Choose(null, 100);
                window?.Close();
                Dispatcher.UIThread.RunJobs();
                Application.Current.Resources.MergedDictionaries.Remove(icons);
                if (Directory.Exists(folder))
                    Directory.Delete(folder, recursive: true);
            }
        });
    }

    // A feature's switch on top of its tab (build 138, the user's wish of 18 Dec 2026), above the scrolling page, on each of
    // the 16 features' tabs: named as the tab, Enabled and ticked at first, with its hover text. A click disables the
    // feature, kept (not while the tour runs); its tab then shows only the switch, its name greys in the Frames column
    // (still a tab to click), and its rows elsewhere hide: General's loot bag and its Clickable without focus row, its
    // Visuals and Audio sections; a scene's row of it greys. Enabled again, all is back. The skill monitor disabled makes
    // no lists on its tab (they'd take the game data). The meter's tab has no switch, and a frame's own on/off row is
    // called Shown.
    [Fact]
    public void A_Feature_Disabled_At_The_Top_Of_Its_Tab_Leaves_Only_Its_Switch_And_Greys_Its_Name()
    {
        AvaloniaTestHost.Run(() =>
        {
            var (localization, _) = ViewTestServices.Get();
            var icons = new IconGeometries();
            Application.Current!.Resources.MergedDictionaries.Add(icons);
            var folder = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
            SettingsWindow? window = null;
            try
            {
                var settingsService = new SettingsService(Path.Combine(folder, "settings.json"));
                using var uiScale = new UiScaleService(settingsService);
                var settings = new SettingsFlyoutViewModel(localization, new LanguageService(), settingsService, new PlayerNameDisplayService(settingsService, localization), uiScale,
                    new AppUpdateService(), new ProcessForegroundWatcher(), new GlobalHotkeyService());
                settings.AddScene("Farming");
                window = SettingsWindow.Open(settings, SettingsTab.GroupFrame, uiScale);
                Dispatcher.UIThread.RunJobs();
                var view = window.GetLogicalDescendants().OfType<SettingsFlyoutView>().Single();
                var (switches, pages) = (view.FindControl<Menu>("FeatureMenu")!, view.FindControl<Panel>("Pages")!);
                var feature = Assert.IsType<MenuItem>(Assert.Single(switches.Items));
                var tab = view.TabButton(SettingsTab.GroupFrame)!;
                Assert.True(feature.IsEffectivelyVisible && pages.IsVisible);
                Assert.Equal([localization["Settings_GroupFrame"], localization["Settings_Feature_Enabled"]], Header(feature));
                Assert.Equal((true, (object?)localization["Settings_FeatureTip"]), (feature.Icon is not null, ToolTip.GetTip(feature)));
                Assert.Equal(localization["Settings_SkillMonitor_Enable"], Header(view.FindControl<Menu>("GroupFrameEnableMenu")!.Items[0])[0]);
                Assert.Equal("Shown", Strings.ResourceManager.GetString("Settings_SkillMonitor_Enable", CultureInfo.InvariantCulture));
                // Not while the tour runs: its end puts the frames back by the features of its start.
                settings.TutorialRunning = true;
                feature.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                Assert.True(settings.GroupFrameFeatureEnabled);
                settings.TutorialRunning = false;

                feature.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                Assert.False(settings.GroupFrameFeatureEnabled);
                Assert.Equal([SettingsFlyoutViewModel.GroupFrameKey], new SettingsService(settingsService.FilePath).Current.DisabledFeatures);
                Assert.Equal([localization["Settings_GroupFrame"], localization["Settings_Feature_Disabled"]], Header(feature));
                Assert.Equal((false, true, false), (feature.Icon is not null, feature.IsEffectivelyVisible, pages.IsVisible));
                var frames = view.FindControl<StackPanel>("FrameTabsPanel")!.Children.OfType<ToggleButton>().ToArray();
                Assert.Equal([tab], frames.Where(static button => button.Classes.Contains("off")));
                Assert.Equal((0.45, true, true), (tab.Opacity, tab.IsEffectivelyEnabled, tab.IsChecked == true));

                // Its rows on the other tabs: General's loot bag, which debuffs a heal takes off, and its Clickable without focus row (the others stay), its
                // Visuals and Audio sections; a scene's row of it greys, the others don't. No switch on the app's tabs.
                settings.Tab = SettingsTab.General;
                Dispatcher.UIThread.RunJobs();
                Assert.Equal((false, true, false, false), (switches.IsEffectivelyVisible, pages.IsVisible, view.FindControl<Menu>("GeneralLootMenu")!.IsEffectivelyVisible,
                    view.FindControl<Menu>("GeneralDebuffsMenu")!.IsEffectivelyVisible));
                Assert.Equal(SettingsFlyoutViewModel.ClickableFrames.Select(static frame => frame != SettingsFlyoutViewModel.GroupFrameKey),
                    view.FindControl<Menu>("ClickableMenu")!.Items.Cast<MenuItem>().Select(static row => row.IsVisible));
                settings.Tab = SettingsTab.Visuals;
                Dispatcher.UIThread.RunJobs();
                Assert.Equal((false, true), (view.FindControl<Menu>("VisualsGroupFrameMenu")!.IsEffectivelyVisible, view.FindControl<Menu>("VisualsFightGraphsMenu")!.IsEffectivelyVisible));
                settings.Tab = SettingsTab.Audio;
                Dispatcher.UIThread.RunJobs();
                Assert.Equal((false, true), (view.FindControl<Menu>("AudioMenu")!.IsEffectivelyVisible, view.FindControl<Menu>("AudioHiddenCubesMenu")!.IsEffectivelyVisible));
                settings.Tab = SettingsTab.Scenes;
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                Grid[] Greyed() => [.. view.GetVisualDescendants().OfType<Grid>().Where(static row => row.Classes.Contains("SceneFrameOff"))];
                var greyed = Assert.Single(Greyed());
                Assert.Equal((SettingsFlyoutViewModel.GroupFrameKey, 0.4), (Assert.IsType<SceneFrameViewModel>(greyed.DataContext).Frame, greyed.Opacity));

                // Enabled again from its tab: the page, its name and its rows back.
                settings.Tab = SettingsTab.GroupFrame;
                Dispatcher.UIThread.RunJobs();
                feature.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                Assert.Equal((true, true, false, 1d), (settings.GroupFrameFeatureEnabled, pages.IsVisible, tab.Classes.Contains("off"), tab.Opacity));
                Assert.Empty(Greyed());

                // Every feature's tab has the switch (the tab is found by the feature's key), named as the tab's button in
                // the Frames column, with its hover text, the map's its own; the page shows while the feature is enabled.
                // The skill monitor disabled: its tab makes no lists, nor does enabling it on another tab.
                settings.SkillMonitorFeatureEnabled = false;
                foreach (var key in SettingsFlyoutViewModel.Features)
                {
                    var featureTab = Enum.Parse<SettingsTab>(key);
                    settings.Tab = featureTab;
                    Dispatcher.UIThread.RunJobs();
                    Assert.True(feature.IsEffectivelyVisible, key);
                    Assert.Equal(view.TabButton(featureTab)!.Content, Header(feature)[0]);
                    Assert.Equal(localization[key == SettingsFlyoutViewModel.MapKey ? "Settings_Feature_MapTip" : "Settings_FeatureTip"], ToolTip.GetTip(feature));
                    Assert.Equal(key != SettingsFlyoutViewModel.SkillMonitorKey, pages.IsVisible);
                }

                settings.Tab = SettingsTab.SkillMonitor;
                Dispatcher.UIThread.RunJobs();
                var lists = view.FindControl<ContentControl>("SkillMonitorSettingsHost")!;
                Assert.Equal([localization["Settings_SkillMonitor"], localization["Settings_Feature_Disabled"]], Header(feature));
                Assert.Equal((false, (object?)null), (pages.IsVisible, lists.Content));
                settings.Tab = SettingsTab.Meter;
                Dispatcher.UIThread.RunJobs();
                settings.SkillMonitorFeatureEnabled = true;
                Dispatcher.UIThread.RunJobs();
                Assert.Equal((false, (object?)null), (switches.IsEffectivelyVisible, lists.Content));
            }
            finally
            {
                window?.Close();
                Dispatcher.UIThread.RunJobs();
                Application.Current.Resources.MergedDictionaries.Remove(icons);
                if (Directory.Exists(folder))
                    Directory.Delete(folder, recursive: true);
            }
        });
    }

    // The map's switch goes through Auto, Enabled and Disabled, with a hover text of its own; on Auto it's ticked, and the
    // page shows, only while the class it goes by is a Cleric's or a Chanter's. Direction arrows and distances, the first of
    // General's position rows and right above the group frame's Direction arrow, goes through Auto, On and Off, both rows
    // saying so, ticked as it applies, and kept.
    [Fact]
    public void The_Maps_Switch_And_The_Direction_Arrows_Go_Through_Auto()
    {
        AvaloniaTestHost.Run(() =>
        {
            var (localization, _) = ViewTestServices.Get();
            var icons = new IconGeometries();
            Application.Current!.Resources.MergedDictionaries.Add(icons);
            var folder = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
            SettingsWindow? window = null;
            try
            {
                var settingsService = new SettingsService(Path.Combine(folder, "settings.json"));
                using var uiScale = new UiScaleService(settingsService);
                var settings = new SettingsFlyoutViewModel(localization, new LanguageService(), settingsService, new PlayerNameDisplayService(settingsService, localization), uiScale,
                    new AppUpdateService(), new ProcessForegroundWatcher(), new GlobalHotkeyService());
                window = SettingsWindow.Open(settings, SettingsTab.Map, uiScale);
                Dispatcher.UIThread.RunJobs();
                var view = window.GetLogicalDescendants().OfType<SettingsFlyoutView>().Single();
                var (feature, pages) = (Assert.IsType<MenuItem>(Assert.Single(view.FindControl<Menu>("FeatureMenu")!.Items)), view.FindControl<Panel>("Pages")!);
                var (enabled, disabled, auto) = (localization["Settings_Feature_Enabled"], localization["Settings_Feature_Disabled"], localization["Settings_MainMetricVisibility_Auto"]);
                Assert.Equal([localization["Map_Title"], enabled], Header(feature));
                Assert.Equal(localization["Settings_Feature_MapTip"], ToolTip.GetTip(feature));
                foreach (var (mode, value) in new[] { (AggroColumnMode.Hide, disabled), (AggroColumnMode.Auto, auto) })
                {
                    feature.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                    Dispatcher.UIThread.RunJobs();
                    Assert.Equal((mode, value, false, false), (settings.MapFeature, Header(feature)[1], feature.Icon is not null, pages.IsVisible));
                }

                settings.LocalPlayerClass = CharacterClass.Cleric;
                Dispatcher.UIThread.RunJobs();
                Assert.Equal((auto, true, true), (Header(feature)[1], feature.Icon is not null, pages.IsVisible));
                feature.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                Assert.Equal((AggroColumnMode.Show, enabled), (settings.MapFeature, Header(feature)[1]));
                Assert.Equal(AggroColumnMode.Show, new SettingsService(settingsService.FilePath).Current.MapFeature);

                // Direction arrows and distances: On at first (as on an install from before build 138).
                var general = view.FindControl<Menu>("GeneralPositionMenu")!.Items.Cast<MenuItem>().First();
                var groupFrame = view.FindControl<Menu>("GroupFrameMenu")!.Items.Cast<MenuItem>().ToArray();
                var side = Array.FindIndex(groupFrame, row => row.Header is Grid && Header(row)[0] == localization["Settings_GroupFrame_ArrowSide"]);
                MenuItem[] arrows = [general, groupFrame[side - 1]];
                var (on, off) = (localization["Settings_SkillMonitor_On"], localization["Settings_SkillMonitor_Off"]);
                Assert.All(arrows, row => Assert.Equal((localization["Settings_DirectionArrows"], on, true, (object?)localization["Settings_DirectionArrowsTip"]),
                    (Header(row)[0], Header(row)[1], row.Icon is not null, ToolTip.GetTip(row))));
                foreach (var (row, mode, value) in new[] { (arrows[0], AggroColumnMode.Hide, off), (arrows[1], AggroColumnMode.Auto, auto), (arrows[0], AggroColumnMode.Show, on) })
                {
                    row.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                    Dispatcher.UIThread.RunJobs();
                    Assert.Equal(mode, settings.DirectionArrows);
                    Assert.All(arrows, each => Assert.Equal((value, mode != AggroColumnMode.Hide), (Header(each)[1], each.Icon is not null)));
                }

                Assert.Equal(AggroColumnMode.Show, new SettingsService(settingsService.FilePath).Current.DirectionArrows);
                (settings.DirectionArrows, settings.LocalPlayerClass) = (AggroColumnMode.Auto, CharacterClass.Templar);
                Dispatcher.UIThread.RunJobs();
                Assert.All(arrows, each => Assert.Equal((auto, false), (Header(each)[1], each.Icon is not null)));
            }
            finally
            {
                window?.Close();
                Dispatcher.UIThread.RunJobs();
                Application.Current.Resources.MergedDictionaries.Remove(icons);
                if (Directory.Exists(folder))
                    Directory.Delete(folder, recursive: true);
            }
        });
    }

    // General: how long a training dummy pull runs (a choice) and the pause that ends one (a slider, set once let go).
    [Fact]
    public void The_General_Tab_Sets_How_Training_Dummy_Pulls_Run()
    {
        AvaloniaTestHost.Run(() =>
        {
            var (localization, _) = ViewTestServices.Get();
            var icons = new IconGeometries();
            Application.Current!.Resources.MergedDictionaries.Add(icons);
            var folder = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
            SettingsWindow? window = null;
            try
            {
                var settingsService = new SettingsService(Path.Combine(folder, "settings.json"));
                using var uiScale = new UiScaleService(settingsService);
                var settings = new SettingsFlyoutViewModel(localization, new LanguageService(), settingsService, new PlayerNameDisplayService(settingsService, localization), uiScale,
                    new AppUpdateService(), new ProcessForegroundWatcher(), new GlobalHotkeyService());
                window = SettingsWindow.Open(settings, SettingsTab.General, uiScale);
                Dispatcher.UIThread.RunJobs();
                var rows = window.GetLogicalDescendants().OfType<SettingsFlyoutView>().Single().FindControl<Menu>("TrainingDummyMenu")!.Items.Cast<MenuItem>().ToArray();
                Assert.Equal((0, 5), (settings.DummyPullSeconds, settings.DummyCutoffSeconds));

                var minute = rows[0].Items.Cast<MenuItem>().Single(static option => option.Tag is 60);
                minute.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                var slider = rows[1].GetLogicalDescendants().OfType<Slider>().Single();
                slider.Value = 8;
                slider.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyUpEvent, Key = Key.Right });
                Dispatcher.UIThread.RunJobs();

                Assert.Equal((60, 8), (settings.DummyPullSeconds, settings.DummyCutoffSeconds));
                Assert.Equal((60, 8), (settingsService.Current.DummyPullSeconds, settingsService.Current.DummyCutoffSeconds));
                Assert.Equal(new Cloris.Aion2Flow.SceneRuntime.Stores.TrainingDummyRules(60_000, 8_000), settings.TrainingDummyRules);
            }
            finally
            {
                window?.Close();
                Dispatcher.UIThread.RunJobs();
                Application.Current.Resources.MergedDictionaries.Remove(icons);
                if (Directory.Exists(folder))
                    Directory.Delete(folder, recursive: true);
            }
        });
    }

    // General's Add server postfixes (the user's wish, 1 Jan 2027), off at first, and the row of the same name of each frame that
    // shows players' names, the meter's among its names' settings: As in General at first and ticked as that applies; a click goes
    // to On, Off and As in General again, each kept, and leaves the other frames' alone.
    [Fact]
    public void Each_Frame_With_Player_Names_Has_A_Row_Of_Its_Own_For_Their_Servers()
    {
        AvaloniaTestHost.Run(() =>
        {
            var (localization, _) = ViewTestServices.Get();
            var icons = new IconGeometries();
            Application.Current!.Resources.MergedDictionaries.Add(icons);
            var folder = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
            SettingsWindow? window = null;
            try
            {
                var settingsService = new SettingsService(Path.Combine(folder, "settings.json"));
                using var uiScale = new UiScaleService(settingsService);
                var settings = new SettingsFlyoutViewModel(localization, new LanguageService(), settingsService, new PlayerNameDisplayService(settingsService, localization), uiScale,
                    new AppUpdateService(), new ProcessForegroundWatcher(), new GlobalHotkeyService());
                window = SettingsWindow.Open(settings, SettingsTab.Meter, uiScale);
                Dispatcher.UIThread.RunJobs();
                settings.Tab = SettingsTab.General;
                Dispatcher.UIThread.RunJobs();
                var view = window.GetLogicalDescendants().OfType<SettingsFlyoutView>().Single();
                var (label, on, off) = (localization["Settings_PlayerShortServerName"], localization["Settings_SkillMonitor_On"], localization["Settings_SkillMonitor_Off"]);
                var asInGeneral = localization["Settings_PlayerShortServerName_General"];

                var general = Assert.IsType<MenuItem>(Assert.Single(view.FindControl<Menu>("GeneralNamesMenu")!.Items));
                Assert.True(general.IsEffectivelyVisible);
                Assert.Equal((label, off, false, (object?)localization["Settings_PlayerShortServerNameTip"]),
                    (Header(general)[0], Header(general)[1], general.Icon is not null, ToolTip.GetTip(general)));

                (ItemsControl? Rows, string Frame)[] frames =
                [
                    (view.FindControl<MenuItem>("PlayerNameSettingsMenuItem"), SettingsFlyoutViewModel.MeterKey), (view.FindControl<Menu>("GroupFrameMenu"), SettingsFlyoutViewModel.GroupFrameKey),
                    (view.FindControl<Menu>("FightGraphsMenu"), SettingsFlyoutViewModel.FightGraphsKey), (view.FindControl<Menu>("MapMenu"), SettingsFlyoutViewModel.MapKey),
                    (view.FindControl<Menu>("PvpRecapMenu"), SettingsFlyoutViewModel.PvpRecapKey), (view.FindControl<Menu>("PlayerListMenu"), SettingsFlyoutViewModel.PlayerListKey),
                    (view.FindControl<Menu>("MvpMenu"), SettingsFlyoutViewModel.MvpKey), (view.FindControl<Menu>("LeaderBoardMenu"), SettingsFlyoutViewModel.LeaderBoardKey),
                ];
                MenuItem[] own = [.. frames.Select(frame => frame.Rows!.Items.OfType<MenuItem>().Single(row => row.Header is Grid && Header(row)[0] == label))];
                Assert.All(own, row => Assert.Equal((asInGeneral, false, (object?)localization["Settings_PlayerShortServerName_FrameTip"]), (Header(row)[1], row.Icon is not null, ToolTip.GetTip(row))));

                Click(general);
                Assert.Equal((true, true, on, true),
                    (settings.ShowPlayerShortServerName, new SettingsService(settingsService.FilePath).Current.ShowPlayerShortServerName, Header(general)[1], general.Icon is not null));
                Assert.All(own, row => Assert.Equal((asInGeneral, true), (Header(row)[1], row.Icon is not null)));
                Click(general);
                Assert.All(own, row => Assert.Equal((asInGeneral, false), (Header(row)[1], row.Icon is not null)));

                for (var i = 0; i < own.Length; i++)
                {
                    foreach (var (mode, text, shown) in new[] { (AggroColumnMode.Show, on, true), (AggroColumnMode.Hide, off, false), (AggroColumnMode.Auto, asInGeneral, false) })
                    {
                        Click(own[i]);
                        Assert.Equal((frames[i].Frame, mode, text, shown, shown), (frames[i].Frame, new SettingsService(settingsService.FilePath).Current.ServerNamesByFrame[frames[i].Frame],
                            Header(own[i])[1], own[i].Icon is not null, settings.PlayerNames.ShowsServerNames(frames[i].Frame)));
                        Assert.All(own.Where(row => row != own[i]), row => Assert.Equal((asInGeneral, false), (Header(row)[1], row.Icon is not null)));
                    }
                }
            }
            finally
            {
                window?.Close();
                Dispatcher.UIThread.RunJobs();
                Application.Current.Resources.MergedDictionaries.Remove(icons);
                if (Directory.Exists(folder))
                    Directory.Delete(folder, recursive: true);
            }
        });

        static void Click(MenuItem row)
        {
            row.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Dispatcher.UIThread.RunJobs();
        }
    }

    // Use momentum (build 116), then Smooth position updates (build 115), then Smooth player movement (build 116): one
    // setting each, with a row in General, under its first rows and Direction arrows and distances (build 138), and one in
    // the map's tab after the players' rows and Map frame rate (before its clickable rows), each with its label and hover
    // text. Use momentum is off at first, Smooth position updates on, but faded and taking no clicks (its hover text still
    // showing) while Use momentum is off, and Smooth player movement on and never faded. A click on either row of a
    // setting turns both rows round, kept; Use momentum and Smooth player movement reach the capture
    // (PlayerPositions.Momentum and .SmoothPlayerMovement), each leaving the other alone, and Smooth position updates
    // keeps its own setting while it's faded again. The map is on, so its tab takes clicks.
    [Fact]
    public void Use_Momentum_Smooth_Position_Updates_And_Smooth_Player_Movement_Have_A_Row_Each_In_General_And_In_The_Map_Tab()
    {
        AvaloniaTestHost.Run(() =>
        {
            var (localization, _) = ViewTestServices.Get();
            var icons = new IconGeometries();
            Application.Current!.Resources.MergedDictionaries.Add(icons);
            var folder = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
            SettingsWindow? window = null;
            try
            {
                var settingsService = new SettingsService(Path.Combine(folder, "settings.json"));
                using var uiScale = new UiScaleService(settingsService);
                var settings = new SettingsFlyoutViewModel(localization, new LanguageService(), settingsService, new PlayerNameDisplayService(settingsService, localization), uiScale,
                    new AppUpdateService(), new ProcessForegroundWatcher(), new GlobalHotkeyService()) { MapEnabled = true };
                window = SettingsWindow.Open(settings, SettingsTab.General, uiScale);
                Dispatcher.UIThread.RunJobs();
                var view = window.GetLogicalDescendants().OfType<SettingsFlyoutView>().Single();
                var general = view.FindControl<Menu>("GeneralPositionMenu")!.Items.Cast<MenuItem>().ToArray();
                var map = view.FindControl<Menu>("MapMenu")!.Items.Cast<MenuItem>().ToArray()[^5..^2];
                Assert.Equal(4, general.Length);
                MenuItem[] momentum = [general[1], map[0]], smooth = [general[2], map[1]], players = [general[3], map[2]];
                Assert.True(general[1].IsEffectivelyVisible);
                settings.Tab = SettingsTab.Map;
                Dispatcher.UIThread.RunJobs();
                Assert.True(map[0].IsEffectivelyVisible);
                foreach (var (rows, key) in new[] { (momentum, "Settings_UseMomentum"), (smooth, "Settings_SmoothPositionUpdates"), (players, "Settings_SmoothPlayerMovement") })
                    Assert.All(rows, row => Assert.Equal((localization[key], (object?)localization[key + "Tip"]), (Header(row)[0], ToolTip.GetTip(row))));
                var (on, off) = (localization["Settings_SkillMonitor_On"], localization["Settings_SkillMonitor_Off"]);
                Assert.Equal([off, off, on, on, on, on], momentum.Concat(smooth).Concat(players).Select(static row => Header(row)[1]));
                Assert.Equal((false, true, true), (settings.UseMomentum, settings.SmoothPositionUpdates, settings.SmoothPlayerMovement));
                Assert.Equal((false, true), (PlayerPositions.Momentum, PlayerPositions.SmoothPlayerMovement));
                Assert.All(smooth, static row => Assert.Equal((false, 0.4, true), (row.IsEffectivelyEnabled, row.Opacity, ToolTip.GetShowOnDisabled(row))));
                Assert.All(momentum.Concat(players), static row => Assert.Equal((true, 1d), (row.IsEffectivelyEnabled, row.Opacity)));

                // Use momentum on in the map's tab: both its rows say so, kept, the capture follows (the other players'
                // switch left alone), and Smooth position updates takes clicks.
                momentum[1].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                Assert.Equal((true, true, true, true),
                    (settings.UseMomentum, new SettingsService(settingsService.FilePath).Current.UseMomentum, PlayerPositions.Momentum, PlayerPositions.SmoothPlayerMovement));
                Assert.Equal([on, on], momentum.Select(static row => Header(row)[1]));
                Assert.All(smooth, static row => Assert.Equal((true, 1d), (row.IsEffectivelyEnabled, row.Opacity)));

                // Smooth position updates off in the map's tab, then on again in General.
                foreach (var (row, glides) in new[] { (smooth[1], false), (smooth[0], true) })
                {
                    row.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                    Dispatcher.UIThread.RunJobs();
                    Assert.Equal((glides, glides), (settings.SmoothPositionUpdates, new SettingsService(settingsService.FilePath).Current.SmoothPositionUpdates));
                    Assert.Equal([glides ? on : off, glides ? on : off], smooth.Select(static each => Header(each)[1]));
                }

                // Smooth player movement off in General, then on again in the map's tab: kept, the capture follows, Use
                // momentum stays on, and its rows never fade.
                foreach (var (row, moves) in new[] { (players[0], false), (players[1], true) })
                {
                    row.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                    Dispatcher.UIThread.RunJobs();
                    Assert.Equal((moves, moves, moves, true), (settings.SmoothPlayerMovement, new SettingsService(settingsService.FilePath).Current.SmoothPlayerMovement,
                        PlayerPositions.SmoothPlayerMovement, PlayerPositions.Momentum));
                    Assert.Equal([moves ? on : off, moves ? on : off], players.Select(static each => Header(each)[1]));
                    Assert.All(players, static each => Assert.Equal((true, 1d), (each.IsEffectivelyEnabled, each.Opacity)));
                }

                // Use momentum off again in General: Smooth position updates fades, its setting kept; Smooth player movement
                // stays on, not faded.
                momentum[0].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                Assert.Equal((false, false, false), (settings.UseMomentum, new SettingsService(settingsService.FilePath).Current.UseMomentum, PlayerPositions.Momentum));
                Assert.All(smooth, row => Assert.Equal((false, 0.4, on), (row.IsEffectivelyEnabled, row.Opacity, Header(row)[1])));
                Assert.All(players, row => Assert.Equal((true, 1d, on), (row.IsEffectivelyEnabled, row.Opacity, Header(row)[1])));
                Assert.Equal((true, true, true), (settings.SmoothPositionUpdates, settings.SmoothPlayerMovement, PlayerPositions.SmoothPlayerMovement));
            }
            finally
            {
                PlayerPositions.Momentum = false;
                PlayerPositions.SmoothPlayerMovement = true;
                window?.Close();
                Dispatcher.UIThread.RunJobs();
                Application.Current.Resources.MergedDictionaries.Remove(icons);
                if (Directory.Exists(folder))
                    Directory.Delete(folder, recursive: true);
            }
        });
    }

    // DPS meter: "Add overview sum row" (build 140) right before "Add boss sum row", both off at first, each saying on hover
    // what its row adds up, and taking clicks whatever the party rows below; a click turns each on (kept), the other left
    // alone.
    [Fact]
    public void The_Meter_Tab_Turns_The_Overview_And_Boss_Sum_Rows_On()
    {
        AvaloniaTestHost.Run(() =>
        {
            var (localization, _) = ViewTestServices.Get();
            var icons = new IconGeometries();
            Application.Current!.Resources.MergedDictionaries.Add(icons);
            var folder = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
            SettingsWindow? window = null;
            try
            {
                var settingsService = new SettingsService(Path.Combine(folder, "settings.json"));
                using var uiScale = new UiScaleService(settingsService);
                var settings = new SettingsFlyoutViewModel(localization, new LanguageService(), settingsService, new PlayerNameDisplayService(settingsService, localization), uiScale,
                    new AppUpdateService(), new ProcessForegroundWatcher(), new GlobalHotkeyService());
                window = SettingsWindow.Open(settings, SettingsTab.Meter, uiScale);
                Dispatcher.UIThread.RunJobs();
                var rows = window.GetLogicalDescendants().OfType<SettingsFlyoutView>().Single().FindControl<Menu>("MeterBossSumMenu")!.Items.Cast<MenuItem>().ToArray();
                Assert.Equal(2, rows.Length);
                var (overview, row) = (rows[0], rows[1]);
                Assert.All(rows, static each => Assert.True(each.IsEffectivelyVisible && each.IsEnabled));
                Assert.Equal((false, false), (settings.ShowOverviewSumRow, settings.ShowBossSumRow));
                Assert.Equal(localization["Settings_OverviewSumRow"], Header(overview)[0]);
                Assert.Equal([localization["Settings_OverviewSumRowTip"], localization["Settings_BossSumRowTip"]], rows.Select(static each => ToolTip.GetTip(each) as string));

                row.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                Assert.Equal((false, true), (settings.ShowOverviewSumRow, settings.ShowBossSumRow));
                Assert.True(new SettingsService(settingsService.FilePath).Current.ShowBossSumRow);

                overview.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                Assert.Equal((true, true), (settings.ShowOverviewSumRow, settings.ShowBossSumRow));
                Assert.True(new SettingsService(settingsService.FilePath).Current.ShowOverviewSumRow);
            }
            finally
            {
                window?.Close();
                Dispatcher.UIThread.RunJobs();
                Application.Current.Resources.MergedDictionaries.Remove(icons);
                if (Directory.Exists(folder))
                    Directory.Delete(folder, recursive: true);
            }
        });
    }

    // DPS meter (build 124): under "Add boss sum row" the party rows, Party numbers, Group rows by party and Add party sum
    // rows, all off at first, each saying on hover what it does; each needs the one before, faded and taking no click
    // while that's off (its value kept). Clicks turn them on (kept).
    [Fact]
    public void The_Meter_Tab_Has_The_Party_Rows_Each_Needing_The_One_Before()
    {
        AvaloniaTestHost.Run(() =>
        {
            var (localization, _) = ViewTestServices.Get();
            var icons = new IconGeometries();
            Application.Current!.Resources.MergedDictionaries.Add(icons);
            var folder = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
            SettingsWindow? window = null;
            try
            {
                var settingsService = new SettingsService(Path.Combine(folder, "settings.json"));
                using var uiScale = new UiScaleService(settingsService);
                var settings = new SettingsFlyoutViewModel(localization, new LanguageService(), settingsService, new PlayerNameDisplayService(settingsService, localization), uiScale,
                    new AppUpdateService(), new ProcessForegroundWatcher(), new GlobalHotkeyService());
                window = SettingsWindow.Open(settings, SettingsTab.Meter, uiScale);
                Dispatcher.UIThread.RunJobs();
                var view = window.GetLogicalDescendants().OfType<SettingsFlyoutView>().Single();
                var rows = view.FindControl<Menu>("MeterPartyMenu")!.Items.Cast<MenuItem>().ToArray();
                Assert.Equal(3, rows.Length);
                Assert.All(rows, static row => Assert.True(row.IsEffectivelyVisible));
                Assert.Equal([localization["Settings_MeterPartyNumbersTip"], localization["Settings_MeterGroupByPartyTip"], localization["Settings_PartySumRowsTip"]],
                    rows.Select(static row => ToolTip.GetTip(row) as string));
                Assert.Equal((false, false, false), (settings.MeterShowPartyNumbers, settings.MeterGroupByParty, settings.ShowPartySumRows));
                Assert.Equal([true, false, false], rows.Select(static row => row.IsEnabled));
                Assert.Equal([1d, 0.4, 0.4], rows.Select(static row => row.Opacity));

                Click(rows[0]);
                Assert.Equal([true, true, false], rows.Select(static row => row.IsEnabled));
                Click(rows[1]);
                Assert.Equal([true, true, true], rows.Select(static row => row.IsEnabled));
                Assert.Equal([1d, 1d, 1d], rows.Select(static row => row.Opacity));
                Click(rows[2]);
                Assert.Equal((true, true, true), (settings.MeterShowPartyNumbers, settings.MeterGroupByParty, settings.ShowPartySumRows));
                var saved = new SettingsService(settingsService.FilePath).Current;
                Assert.Equal((true, true, true), (saved.MeterShowPartyNumbers, saved.MeterGroupByParty, saved.ShowPartySumRows));

                Click(rows[0]);
                Assert.Equal([true, false, false], rows.Select(static row => row.IsEnabled));
                Assert.Equal((false, true, true), (settings.MeterShowPartyNumbers, settings.MeterGroupByParty, settings.ShowPartySumRows));
            }
            finally
            {
                window?.Close();
                Dispatcher.UIThread.RunJobs();
                Application.Current.Resources.MergedDictionaries.Remove(icons);
                if (Directory.Exists(folder))
                    Directory.Delete(folder, recursive: true);
            }
        });

        static void Click(MenuItem row)
        {
            row.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Dispatcher.UIThread.RunJobs();
        }
    }

    // DPS meter (build 151): "Pace line" right below "Target status bar", shown at first, says on hover what it is, and a click
    // hides it (kept).
    [Fact]
    public void The_Meter_Tab_Has_The_Pace_Line_Below_The_Target_Status_Bar()
    {
        AvaloniaTestHost.Run(() =>
        {
            var (localization, _) = ViewTestServices.Get();
            var icons = new IconGeometries();
            Application.Current!.Resources.MergedDictionaries.Add(icons);
            var folder = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
            SettingsWindow? window = null;
            try
            {
                var settingsService = new SettingsService(Path.Combine(folder, "settings.json"));
                using var uiScale = new UiScaleService(settingsService);
                var settings = new SettingsFlyoutViewModel(localization, new LanguageService(), settingsService, new PlayerNameDisplayService(settingsService, localization), uiScale,
                    new AppUpdateService(), new ProcessForegroundWatcher(), new GlobalHotkeyService());
                window = SettingsWindow.Open(settings, SettingsTab.Meter, uiScale);
                Dispatcher.UIThread.RunJobs();
                var view = window.GetLogicalDescendants().OfType<SettingsFlyoutView>().Single();
                var row = view.FindControl<Menu>("MeterPaceLineMenu")!.Items.Cast<MenuItem>().Single();
                var rows = view.GetLogicalDescendants().OfType<MenuItem>().ToList();
                Assert.Equal(rows.IndexOf(view.FindControl<MenuItem>("FocusStatusBarMenuItem")!) + 1, rows.IndexOf(row));
                Assert.Equal(rows.IndexOf(row) + 1, rows.IndexOf(view.FindControl<MenuItem>("PlayerNameSettingsMenuItem")!));
                Assert.True(row.IsEffectivelyVisible);
                Assert.Equal([localization["Settings_PaceLine"], localization["Settings_MainMetricVisibility_Show"]], Header(row));
                Assert.Equal(localization["Settings_PaceLineTip"], ToolTip.GetTip(row));

                row.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                Assert.False(settings.ShowPaceLine);
                Assert.False(new SettingsService(settingsService.FilePath).Current.ShowPaceLine);
                Assert.Equal(localization["Settings_MainMetricVisibility_Hide"], Header(row)[1]);
            }
            finally
            {
                window?.Close();
                Dispatcher.UIThread.RunJobs();
                Application.Current.Resources.MergedDictionaries.Remove(icons);
                if (Directory.Exists(folder))
                    Directory.Delete(folder, recursive: true);
            }
        });
    }

    // DPS meter (build 119): "Deaths beside the name" right before "Add boss sum row", shown at first, says on hover what it
    // shows, and a click hides it (kept). The columns' submenu has a Deaths row right after Credited, hidden at first, with
    // its hover text; a click shows the column (kept).
    [Fact]
    public void The_Meter_Tab_Shows_Deaths_Beside_The_Name_And_Has_A_Deaths_Column()
    {
        AvaloniaTestHost.Run(() =>
        {
            var (localization, _) = ViewTestServices.Get();
            var icons = new IconGeometries();
            Application.Current!.Resources.MergedDictionaries.Add(icons);
            var folder = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
            SettingsWindow? window = null;
            try
            {
                var settingsService = new SettingsService(Path.Combine(folder, "settings.json"));
                using var uiScale = new UiScaleService(settingsService);
                var settings = new SettingsFlyoutViewModel(localization, new LanguageService(), settingsService, new PlayerNameDisplayService(settingsService, localization), uiScale,
                    new AppUpdateService(), new ProcessForegroundWatcher(), new GlobalHotkeyService());
                window = SettingsWindow.Open(settings, SettingsTab.Meter, uiScale);
                Dispatcher.UIThread.RunJobs();
                var view = window.GetLogicalDescendants().OfType<SettingsFlyoutView>().Single();
                var menu = view.FindControl<Menu>("MeterDeathsMenu")!;
                var panel = (StackPanel)menu.Parent!;
                Assert.Equal(panel.Children.IndexOf(view.FindControl<Menu>("MeterBossSumMenu")!) - 1, panel.Children.IndexOf(menu));
                var row = menu.Items.Cast<MenuItem>().Single();
                Assert.True(row.IsEffectivelyVisible);
                Assert.True(settings.MeterShowDeaths);
                Assert.Equal([localization["Settings_MeterDeaths"], localization["Settings_MainMetricVisibility_Show"]], Header(row));
                Assert.Equal(localization["Settings_MeterDeathsTip"], ToolTip.GetTip(row));

                row.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                Assert.False(settings.MeterShowDeaths);
                Assert.False(new SettingsService(settingsService.FilePath).Current.MeterShowDeaths);
                Assert.Equal(localization["Settings_MainMetricVisibility_Hide"], Header(row)[1]);

                var columns = view.FindControl<MenuItem>("MainMetricVisibilityMenuItem")!.Items.Cast<MenuItem>().ToArray();
                var credited = Array.FindIndex(columns, item => Equals(ToolTip.GetTip(item), localization["Settings_MainMetricVisibility_CreditedTip"]));
                var deaths = columns[credited + 1];
                Assert.Equal(localization["Settings_MainMetricVisibility_DeathsTip"], ToolTip.GetTip(deaths));
                Assert.Equal([localization["Settings_MainMetricVisibility_Deaths"], localization["Settings_MainMetricVisibility_Hide"]], Header(deaths));
                Assert.False(settings.ShowDeathsColumn);

                deaths.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                Assert.True(settings.ShowDeathsColumn);
                Assert.True(new SettingsService(settingsService.FilePath).Current.ShowDeathsColumn);
                Assert.Equal(localization["Settings_MainMetricVisibility_Show"], Header(deaths)[1]);
            }
            finally
            {
                window?.Close();
                Dispatcher.UIThread.RunJobs();
                Application.Current.Resources.MergedDictionaries.Remove(icons);
                if (Directory.Exists(folder))
                    Directory.Delete(folder, recursive: true);
            }
        });
    }

    // DPS meter (build 142): "Bottom bar" right after the rows of Main window metrics, Column headings and Meter records,
    // before Dungeon overview, says how many of its 21 values the bar shows (none at first); its submenu has a Show/Hide for
    // each column, named by the meter's headings in their first order, with the column's hover text, Taken*, UHS* and Rec.*
    // (build 145) each right after its own with the bar's, and stays open on a click. A click shows the value in the bar
    // (kept) and the row says so, a starred one's too.
    [Fact]
    public void The_Meter_Tab_Picks_Your_Values_For_The_Bottom_Bar()
    {
        AvaloniaTestHost.Run(() =>
        {
            var (localization, _) = ViewTestServices.Get();
            var icons = new IconGeometries();
            Application.Current!.Resources.MergedDictionaries.Add(icons);
            var folder = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
            SettingsWindow? window = null;
            try
            {
                var settingsService = new SettingsService(Path.Combine(folder, "settings.json"));
                using var uiScale = new UiScaleService(settingsService);
                var settings = new SettingsFlyoutViewModel(localization, new LanguageService(), settingsService, new PlayerNameDisplayService(settingsService, localization), uiScale,
                    new AppUpdateService(), new ProcessForegroundWatcher(), new GlobalHotkeyService());
                window = SettingsWindow.Open(settings, SettingsTab.Meter, uiScale);
                Dispatcher.UIThread.RunJobs();
                var view = window.GetLogicalDescendants().OfType<SettingsFlyoutView>().Single();
                var menu = view.FindControl<Menu>("MeterFooterMenu")!;
                var panel = (StackPanel)menu.Parent!;
                var metrics = (Menu)view.FindControl<MenuItem>("MainMetricVisibilityMenuItem")!.Parent!;
                Assert.Equal(panel.Children.IndexOf(metrics) + 1, panel.Children.IndexOf(menu));
                Assert.Equal(panel.Children.IndexOf(view.FindControl<Menu>("MeterOverviewMenu")!) - 1, panel.Children.IndexOf(menu));
                var row = menu.Items.Cast<MenuItem>().Single();
                Assert.True(row.IsEffectivelyVisible);
                Assert.Equal([localization["Settings_FooterColumns"], "0/21"], Header(row));
                Assert.Equal(localization["Settings_FooterColumnsTip"], ToolTip.GetTip(row));

                var items = row.Items.Cast<MenuItem>().ToArray();
                string[] headings = ["Dps", "Damage", "Hps", "Healing", "DamageTaken", "UnhealedHealth", "RecoveryTime", "Aggro", "Stagger", "Kills", "LastHits",
                    "Credited", "Deaths", "TimeAlive", "DpsAlive", "CombatPower", "GearScore", "BossShare"];
                string[] keys = [.. headings.SelectMany(static heading => heading is "DamageTaken" or "UnhealedHealth" or "RecoveryTime"
                    ? [$"ColumnHeader_{heading}", $"Footer_{heading}"]
                    : new[] { $"ColumnHeader_{heading}" })];
                Assert.Equal(keys.Select(key => localization[key]), items.Select(static item => Header(item)[0]));
                Assert.All(items, item => Assert.Equal(localization["Settings_MainMetricVisibility_Hide"], Header(item)[1]));
                Assert.All(items, static item => Assert.True(item.StaysOpenOnClick));
                Assert.Equal(keys.Select(key => localization[$"{key}Tip"]), items.Select(static item => ToolTip.GetTip(item) as string));

                var kills = items[Array.IndexOf(keys, "ColumnHeader_Kills")];
                kills.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                Assert.Equal([CombatantSortMetric.Kills], settings.FooterColumnsShown);
                Assert.Equal(["Kills"], new SettingsService(settingsService.FilePath).Current.MeterFooterColumns);
                Assert.Equal(localization["Settings_MainMetricVisibility_Show"], Header(kills)[1]);
                Assert.Equal("1/21", Header(row)[1]);

                var uhs = items[Array.IndexOf(keys, "Footer_UnhealedHealth")];
                uhs.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                Assert.Equal([CombatantSortMetric.UnhealedHealth], settings.FooterPartyColumnsShown);
                Assert.Equal(["UnhealedHealth"], new SettingsService(settingsService.FilePath).Current.MeterFooterPartyColumns);
                Assert.Equal(localization["Settings_MainMetricVisibility_Show"], Header(uhs)[1]);
                Assert.Equal(localization["Settings_MainMetricVisibility_Hide"], Header(items[Array.IndexOf(keys, "ColumnHeader_UnhealedHealth")])[1]);
                Assert.Equal("2/21", Header(row)[1]);
            }
            finally
            {
                window?.Close();
                Dispatcher.UIThread.RunJobs();
                Application.Current.Resources.MergedDictionaries.Remove(icons);
                if (Directory.Exists(folder))
                    Directory.Delete(folder, recursive: true);
            }
        });
    }

    // DPS meter (build 144): "Solo content DPS meter" right after Dungeon overview and Boss fight list says how many of its 30
    // columns show (the eight of the user's wish at first); its submenu has a Show/Hide for each, named as the details name
    // them, in the tables' order, each with a hover text, and stays open on a click. A click shows the column (kept) and the
    // row says so. "Always show Solo content DPS meter" below it is off at first; a click turns it on (kept).
    [Fact]
    public void The_Meter_Tab_Picks_The_Solo_Content_Columns()
    {
        AvaloniaTestHost.Run(() =>
        {
            var (localization, _) = ViewTestServices.Get();
            var icons = new IconGeometries();
            Application.Current!.Resources.MergedDictionaries.Add(icons);
            var folder = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
            SettingsWindow? window = null;
            try
            {
                var settingsService = new SettingsService(Path.Combine(folder, "settings.json"));
                using var uiScale = new UiScaleService(settingsService);
                var settings = new SettingsFlyoutViewModel(localization, new LanguageService(), settingsService, new PlayerNameDisplayService(settingsService, localization), uiScale,
                    new AppUpdateService(), new ProcessForegroundWatcher(), new GlobalHotkeyService());
                window = SettingsWindow.Open(settings, SettingsTab.Meter, uiScale);
                Dispatcher.UIThread.RunJobs();
                var view = window.GetLogicalDescendants().OfType<SettingsFlyoutView>().Single();
                var menu = view.FindControl<Menu>("MeterSoloMenu")!;
                var panel = (StackPanel)menu.Parent!;
                Assert.Equal(panel.Children.IndexOf(view.FindControl<Menu>("MeterOverviewMenu")!) + 1, panel.Children.IndexOf(menu));
                Assert.Equal(2, menu.Items.Count);
                var (row, always) = ((MenuItem)menu.Items[0]!, (MenuItem)menu.Items[1]!);
                Assert.True(row.IsEffectivelyVisible);
                Assert.Equal([localization["Settings_SoloMeterColumns"], "8/30"], Header(row));
                Assert.Equal(localization["Settings_SoloMeterColumnsTip"], ToolTip.GetTip(row));

                var items = row.Items.Cast<MenuItem>().ToArray();
                string[] headings = ["ColumnHeader_Dps", "ColumnHeader_Damage", "ColumnHeader_Hps", "ColumnHeader_Healing", "Column_Direct", "MetricShort_PeriodicDamage",
                    "Column_Max", "Column_Min", "Column_Average", "Metric_HitCount", "MetricShort_PeriodicHits", "Column_Share", "Column_Stagger", "Stat_Critical", "Stat_Perfect",
                    "Stat_Smite", "Stat_MultiHit", "Stat_Front", "Stat_Back", "Stat_Parry", "Stat_PerfectParry", "Stat_Block", "Stat_PerfectBlock", "Stat_Endurance",
                    "Stat_Regeneration", "Stat_Evade", "Stat_Invincible", "Metric_DirectHealing", "MetricShort_Hot", "MetricShort_DrainHeal"];
                Assert.Equal(headings.Select(heading => localization[heading]), items.Select(static item => Header(item)[0]));
                Assert.All(items, static item => Assert.True(item.StaysOpenOnClick));
                Assert.All(items, static item => Assert.False(string.IsNullOrEmpty(ToolTip.GetTip(item) as string)));
                Assert.Equal(Enum.GetValues<SkillColumn>().Select(column => localization[Array.IndexOf(SettingsFlyoutViewModel.DefaultSoloColumns, column) >= 0
                    ? "Settings_MainMetricVisibility_Show"
                    : "Settings_MainMetricVisibility_Hide"]), items.Select(static item => Header(item)[1]));

                var max = items[(int)SkillColumn.Max];
                max.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                Assert.Contains(SkillColumn.Max, settings.SoloColumnsShown);
                Assert.Contains("Max", new SettingsService(settingsService.FilePath).Current.SoloMeterColumns!);
                Assert.Equal(localization["Settings_MainMetricVisibility_Show"], Header(max)[1]);
                Assert.Equal("9/30", Header(row)[1]);

                Assert.Equal([localization["Settings_SoloMeterAlways"], localization["Settings_SkillMonitor_Off"]], Header(always));
                Assert.Equal(localization["Settings_SoloMeterAlwaysTip"], ToolTip.GetTip(always));
                always.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                Assert.True(settings.AlwaysShowSoloMeter);
                Assert.True(new SettingsService(settingsService.FilePath).Current.AlwaysShowSoloMeter);
                Assert.Equal(localization["Settings_SkillMonitor_On"], Header(always)[1]);
            }
            finally
            {
                window?.Close();
                Dispatcher.UIThread.RunJobs();
                Application.Current.Resources.MergedDictionaries.Remove(icons);
                if (Directory.Exists(folder))
                    Directory.Delete(folder, recursive: true);
            }
        });
    }

    // DPS meter (build 120): the columns' submenu has a Time alive row right after Deaths, then DPS alive (build 130), then
    // CP and GS (build 133), all hidden at first, with their hover texts, counted among the columns (n/19); a click shows
    // the column (kept).
    [Fact]
    public void The_Meter_Tab_Has_A_Time_Alive_Column_Right_After_Deaths()
    {
        AvaloniaTestHost.Run(() =>
        {
            var (localization, _) = ViewTestServices.Get();
            var icons = new IconGeometries();
            Application.Current!.Resources.MergedDictionaries.Add(icons);
            var folder = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
            SettingsWindow? window = null;
            try
            {
                var settingsService = new SettingsService(Path.Combine(folder, "settings.json"));
                using var uiScale = new UiScaleService(settingsService);
                var settings = new SettingsFlyoutViewModel(localization, new LanguageService(), settingsService, new PlayerNameDisplayService(settingsService, localization), uiScale,
                    new AppUpdateService(), new ProcessForegroundWatcher(), new GlobalHotkeyService());
                window = SettingsWindow.Open(settings, SettingsTab.Meter, uiScale);
                Dispatcher.UIThread.RunJobs();
                var view = window.GetLogicalDescendants().OfType<SettingsFlyoutView>().Single();

                var columns = view.FindControl<MenuItem>("MainMetricVisibilityMenuItem")!.Items.Cast<MenuItem>().ToArray();
                var deaths = Array.FindIndex(columns, item => Equals(ToolTip.GetTip(item), localization["Settings_MainMetricVisibility_DeathsTip"]));
                var timeAlive = columns[deaths + 1];
                Assert.Equal(localization["Settings_MainMetricVisibility_TimeAliveTip"], ToolTip.GetTip(timeAlive));
                Assert.Equal([localization["Settings_MainMetricVisibility_TimeAlive"], localization["Settings_MainMetricVisibility_Hide"]], Header(timeAlive));
                Assert.False(settings.ShowTimeAliveColumn);
                Assert.EndsWith("/19", settings.MainMetricVisibilityDisplay);
                var dpsAlive = columns[deaths + 2];
                Assert.Equal(localization["Settings_MainMetricVisibility_DamagePerSecondAliveTip"], ToolTip.GetTip(dpsAlive));
                Assert.Equal([localization["Settings_MainMetricVisibility_DamagePerSecondAlive"], localization["Settings_MainMetricVisibility_Hide"]], Header(dpsAlive));
                Assert.False(settings.ShowDamagePerSecondAliveColumn);
                var (power, gear) = (columns[deaths + 3], columns[deaths + 4]);
                Assert.Equal(localization["Settings_MainMetricVisibility_CombatPowerTip"], ToolTip.GetTip(power));
                Assert.Equal([localization["Settings_MainMetricVisibility_CombatPower"], localization["Settings_MainMetricVisibility_Hide"]], Header(power));
                Assert.Equal(localization["Settings_MainMetricVisibility_GearScoreTip"], ToolTip.GetTip(gear));
                Assert.Equal([localization["Settings_MainMetricVisibility_GearScore"], localization["Settings_MainMetricVisibility_Hide"]], Header(gear));
                Assert.False(settings.ShowCombatPowerColumn || settings.ShowGearScoreColumn);

                timeAlive.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                dpsAlive.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                power.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                gear.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                Assert.True(settings.ShowTimeAliveColumn && settings.ShowDamagePerSecondAliveColumn);
                Assert.True(settings.ShowCombatPowerColumn && settings.ShowGearScoreColumn);
                Assert.True(new SettingsService(settingsService.FilePath).Current.ShowTimeAliveColumn);
                Assert.True(new SettingsService(settingsService.FilePath).Current.ShowDamagePerSecondAliveColumn);
                Assert.True(new SettingsService(settingsService.FilePath).Current is { ShowCombatPowerColumn: true, ShowGearScoreColumn: true });
                Assert.Equal(localization["Settings_MainMetricVisibility_Show"], Header(timeAlive)[1]);
                Assert.Equal(localization["Settings_MainMetricVisibility_Show"], Header(dpsAlive)[1]);
                Assert.Equal(localization["Settings_MainMetricVisibility_Show"], Header(power)[1]);
                Assert.Equal(localization["Settings_MainMetricVisibility_Show"], Header(gear)[1]);
            }
            finally
            {
                window?.Close();
                Dispatcher.UIThread.RunJobs();
                Application.Current.Resources.MergedDictionaries.Remove(icons);
                if (Directory.Exists(folder))
                    Directory.Delete(folder, recursive: true);
            }
        });
    }

    // DPS meter: first of all whether the meter shows (on at first; its hover text says how it comes back): a click hides
    // it, another shows it, and a scene showing it turns the row on as well.
    [Fact]
    public void The_Meter_Tab_Shows_Or_Hides_The_Meter_First()
    {
        AvaloniaTestHost.Run(() =>
        {
            var (localization, _) = ViewTestServices.Get();
            var icons = new IconGeometries();
            Application.Current!.Resources.MergedDictionaries.Add(icons);
            var folder = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
            SettingsWindow? window = null;
            try
            {
                var settingsService = new SettingsService(Path.Combine(folder, "settings.json"));
                using var uiScale = new UiScaleService(settingsService);
                var settings = new SettingsFlyoutViewModel(localization, new LanguageService(), settingsService, new PlayerNameDisplayService(settingsService, localization), uiScale,
                    new AppUpdateService(), new ProcessForegroundWatcher(), new GlobalHotkeyService());
                var shownScene = settings.AddScene("Shown")!;
                window = SettingsWindow.Open(settings, SettingsTab.Meter, uiScale);
                Dispatcher.UIThread.RunJobs();
                var menu = window.GetLogicalDescendants().OfType<SettingsFlyoutView>().Single().FindControl<Menu>("MeterShownMenu")!;
                Assert.Equal(0, ((StackPanel)menu.Parent!).Children.IndexOf(menu));
                var row = menu.Items.Cast<MenuItem>().Single();
                Assert.True(row.IsEffectivelyVisible);
                Assert.Equal([localization["Settings_MeterShown"], localization["Settings_SkillMonitor_On"]], Header(row));
                Assert.Equal(localization["Settings_MeterShownTip"], ToolTip.GetTip(row));

                row.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                Assert.False(settings.MeterShown);
                Assert.Equal(localization["Settings_SkillMonitor_Off"], Header(row)[1]);

                settings.ApplyScene(shownScene);
                Dispatcher.UIThread.RunJobs();
                Assert.True(settings.MeterShown);
                Assert.Equal(localization["Settings_SkillMonitor_On"], Header(row)[1]);
            }
            finally
            {
                window?.Close();
                Dispatcher.UIThread.RunJobs();
                Application.Current.Resources.MergedDictionaries.Remove(icons);
                if (Directory.Exists(folder))
                    Directory.Delete(folder, recursive: true);
            }
        });
    }

    // DPS meter: which way it grows right after Visible rows (downward at first, says on hover what each way does, a click
    // turns it round, kept). While the grip sets how tall the meter may grow, Visible rows takes no clicks (its hover text
    // still shows), shows the grip's word for its count, and a note under it says the grip sets the rows now and how to go
    // back; all come back at 0, at once.
    [Fact]
    public void The_Meter_Tab_Sets_Its_Direction_And_Notes_The_Grip()
    {
        AvaloniaTestHost.Run(() =>
        {
            var (localization, _) = ViewTestServices.Get();
            var icons = new IconGeometries();
            Application.Current!.Resources.MergedDictionaries.Add(icons);
            var folder = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
            SettingsWindow? window = null;
            try
            {
                var settingsService = new SettingsService(Path.Combine(folder, "settings.json"));
                using var uiScale = new UiScaleService(settingsService);
                var settings = new SettingsFlyoutViewModel(localization, new LanguageService(), settingsService, new PlayerNameDisplayService(settingsService, localization), uiScale,
                    new AppUpdateService(), new ProcessForegroundWatcher(), new GlobalHotkeyService());
                window = SettingsWindow.Open(settings, SettingsTab.Meter, uiScale);
                Dispatcher.UIThread.RunJobs();
                var view = window.GetLogicalDescendants().OfType<SettingsFlyoutView>().Single();
                var visibleRows = view.FindControl<MenuItem>("VisibleRowsMenuItem")!;
                var note = view.FindControl<TextBlock>("VisibleRowsGripNote")!;
                var growth = view.FindControl<Menu>("MeterGrowthMenu")!;
                var page = (StackPanel)growth.Parent!;
                var first = page.Children.IndexOf((Control)visibleRows.Parent!);
                Assert.Equal((first + 1, first + 2), (page.Children.IndexOf(note), page.Children.IndexOf(growth)));

                var row = growth.Items.Cast<MenuItem>().Single();
                Assert.Equal([localization["Settings_MeterGrowth"], localization["Settings_MeterGrowth_Down"]], Header(row));
                Assert.Equal(localization["Settings_MeterGrowthTip"], ToolTip.GetTip(row));
                row.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                Assert.True(settings.MeterGrowsUp);
                Assert.Equal(localization["Settings_MeterGrowth_Up"], Header(row)[1]);
                Assert.True(new SettingsService(settingsService.FilePath).Current.MeterGrowsUp);

                Assert.Equal((true, false), (visibleRows.IsEffectivelyEnabled, note.IsEffectivelyVisible));
                Assert.Equal([localization["Settings_VisibleRows"], "5"], Header(visibleRows));
                settings.MeterMaxHeight = 420;
                Dispatcher.UIThread.RunJobs();
                Assert.Equal((false, true, true), (visibleRows.IsEffectivelyEnabled, note.IsEffectivelyVisible, ToolTip.GetShowOnDisabled(visibleRows)));
                Assert.Equal(localization["Settings_VisibleRowsGripNote"], note.Text);
                Assert.Equal(localization["Settings_VisibleRowsTip"], ToolTip.GetTip(visibleRows));
                Assert.Equal([localization["Settings_VisibleRows"], localization["Settings_VisibleRows_Grip"]], Header(visibleRows));
                settings.MeterMaxHeight = 0;
                Dispatcher.UIThread.RunJobs();
                Assert.Equal((true, false), (visibleRows.IsEffectivelyEnabled, note.IsEffectivelyVisible));
                Assert.Equal([localization["Settings_VisibleRows"], "5"], Header(visibleRows));
            }
            finally
            {
                window?.Close();
                Dispatcher.UIThread.RunJobs();
                Application.Current.Resources.MergedDictionaries.Remove(icons);
                if (Directory.Exists(folder))
                    Directory.Delete(folder, recursive: true);
            }
        });
    }

    // Fight graphs: which way the frame grows, last in its tab's Visuals under its size and opacity, in the meter's words
    // with a hover text of its own (downward at first; a click turns it round, kept); not in the Visuals tab, as for the
    // meter.
    [Fact]
    public void The_Fight_Graphs_Tab_Sets_Its_Direction()
    {
        AvaloniaTestHost.Run(() =>
        {
            var (localization, _) = ViewTestServices.Get();
            var icons = new IconGeometries();
            Application.Current!.Resources.MergedDictionaries.Add(icons);
            var folder = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
            SettingsWindow? window = null;
            try
            {
                var settingsService = new SettingsService(Path.Combine(folder, "settings.json"));
                using var uiScale = new UiScaleService(settingsService);
                var settings = new SettingsFlyoutViewModel(localization, new LanguageService(), settingsService, new PlayerNameDisplayService(settingsService, localization), uiScale,
                    new AppUpdateService(), new ProcessForegroundWatcher(), new GlobalHotkeyService());
                // The frame on: its tab's rows take clicks only then.
                settings.FightGraphsEnabled = true;
                window = SettingsWindow.Open(settings, SettingsTab.FightGraphs, uiScale);
                Dispatcher.UIThread.RunJobs();
                var view = window.GetLogicalDescendants().OfType<SettingsFlyoutView>().Single();
                var visuals = view.FindControl<Menu>("FightGraphsVisualsMenu")!.Items;
                Assert.Equal([localization["Settings_Visuals_Scale"], localization["Settings_OverlayOpacity"], localization["Settings_MeterGrowth"]],
                    visuals.Select(static row => Header(row)[0]));

                var row = (MenuItem)visuals[^1]!;
                Assert.Equal([localization["Settings_MeterGrowth"], localization["Settings_MeterGrowth_Down"]], Header(row));
                Assert.Equal(localization["Settings_FightGraphsGrowthTip"], ToolTip.GetTip(row));
                Assert.True(row.IsEffectivelyEnabled);
                row.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                Assert.True(settings.FightGraphsGrowsUp);
                Assert.Equal(localization["Settings_MeterGrowth_Up"], Header(row)[1]);
                Assert.True(new SettingsService(settingsService.FilePath).Current.FightGraphsGrowsUp);

                Assert.DoesNotContain(localization["Settings_MeterGrowth"], view.FindControl<Menu>("VisualsFightGraphsMenu")!.Items.Select(static item => Header(item)[0]));
            }
            finally
            {
                window?.Close();
                Dispatcher.UIThread.RunJobs();
                Application.Current.Resources.MergedDictionaries.Remove(icons);
                if (Directory.Exists(folder))
                    Directory.Delete(folder, recursive: true);
            }
        });
    }

    // Group frame: the buffs' and debuffs' settings together in their own section, "Scroll and food buffs" among them (shown
    // at first, says on hover what it covers; a click hides them, kept), and none of them left in the rows above or in the
    // tab's Visuals.
    [Fact]
    public void The_Group_Frame_Tab_Has_A_Buffs_And_Debuffs_Section()
    {
        AvaloniaTestHost.Run(() =>
        {
            var (localization, _) = ViewTestServices.Get();
            var icons = new IconGeometries();
            Application.Current!.Resources.MergedDictionaries.Add(icons);
            var folder = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
            SettingsWindow? window = null;
            try
            {
                var settingsService = new SettingsService(Path.Combine(folder, "settings.json"));
                using var uiScale = new UiScaleService(settingsService);
                var settings = new SettingsFlyoutViewModel(localization, new LanguageService(), settingsService, new PlayerNameDisplayService(settingsService, localization), uiScale,
                    new AppUpdateService(), new ProcessForegroundWatcher(), new GlobalHotkeyService());
                window = SettingsWindow.Open(settings, SettingsTab.GroupFrame, uiScale);
                Dispatcher.UIThread.RunJobs();
                var view = window.GetLogicalDescendants().OfType<SettingsFlyoutView>().Single();
                List<string> Labels(string menu) =>
                    [.. view.FindControl<Menu>(menu)!.Items.OfType<MenuItem>().Where(static row => row.Header is Grid).Select(static row => ((Grid)row.Header!).Children.OfType<TextBlock>().First().Text!)];

                string[] keys = ["Settings_GroupFrame_AuraSide", "Settings_GroupFrame_MyBuffs", "Settings_GroupFrame_OtherBuffs", "Settings_GroupFrame_PermanentBuffs",
                    "Settings_GroupFrame_ItemBuffs", "Settings_GroupFrame_Debuffs", "Settings_GroupFrame_LearnDebuffs", "Settings_GroupFrame_AuraOpacity"];
                Assert.Equal(keys.Select(key => localization[key]), Labels("GroupFrameAuraMenu"));
                Assert.DoesNotContain(Labels("GroupFrameMenu"), label => keys.Select(key => localization[key]).Contains(label));
                Assert.DoesNotContain(localization["Settings_Visuals_AuraOpacity"], Labels("GroupFrameVisualsMenu"));

                var itemBuffs = view.FindControl<Menu>("GroupFrameAuraMenu")!.Items.Cast<MenuItem>().ElementAt(4);
                Assert.True(settings.GroupFrameShowItemBuffs);
                Assert.Equal(localization["Settings_GroupFrame_ItemBuffsTip"], ToolTip.GetTip(itemBuffs));
                itemBuffs.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                Assert.False(settings.GroupFrameShowItemBuffs);
                Assert.False(new SettingsService(settingsService.FilePath).Current.GroupFrameShowItemBuffs);

                // Learning which debuffs a heal can take off: the same switch on the General tab too (build 162).
                settings.Tab = SettingsTab.General;
                Dispatcher.UIThread.RunJobs();
                Assert.Equal([localization["Settings_GroupFrame_LearnDebuffs"]], Labels("GeneralDebuffsMenu"));
                var learns = Assert.IsType<MenuItem>(Assert.Single(view.FindControl<Menu>("GeneralDebuffsMenu")!.Items));
                Assert.Equal((true, true, (object?)localization["Settings_GroupFrame_LearnDebuffsTip"]), (learns.IsEffectivelyVisible, settings.GroupFrameLearnDebuffs, ToolTip.GetTip(learns)));
                learns.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                Assert.False(settings.GroupFrameLearnDebuffs);
                Assert.False(new SettingsService(settingsService.FilePath).Current.GroupFrameLearnDebuffs);
            }
            finally
            {
                window?.Close();
                Dispatcher.UIThread.RunJobs();
                Application.Current.Resources.MergedDictionaries.Remove(icons);
                if (Directory.Exists(folder))
                    Directory.Delete(folder, recursive: true);
            }
        });
    }

    // Digital twin library: the pause before each call to the official website, 0.7 s at first, says on hover what it costs,
    // with a red warning under it; a new pause is kept, also through the settings' other saves.
    [Fact]
    public void The_Twin_Library_Tab_Sets_The_Pause_Between_Website_Calls()
    {
        AvaloniaTestHost.Run(() =>
        {
            var (localization, _) = ViewTestServices.Get();
            var icons = new IconGeometries();
            Application.Current!.Resources.MergedDictionaries.Add(icons);
            var folder = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
            SettingsWindow? window = null;
            try
            {
                var settingsService = new SettingsService(Path.Combine(folder, "settings.json"));
                using var uiScale = new UiScaleService(settingsService);
                var settings = new SettingsFlyoutViewModel(localization, new LanguageService(), settingsService, new PlayerNameDisplayService(settingsService, localization), uiScale,
                    new AppUpdateService(), new ProcessForegroundWatcher(), new GlobalHotkeyService());
                window = SettingsWindow.Open(settings, SettingsTab.TwinLibrary, uiScale);
                Dispatcher.UIThread.RunJobs();
                var view = window.GetLogicalDescendants().OfType<SettingsFlyoutView>().Single();
                var pause = (MenuItem)view.FindControl<Menu>("TwinLookupMenu")!.Items[^1]!;
                var warning = view.FindControl<TextBlock>("TwinLookupPauseWarning")!;
                Assert.Equal([localization["Settings_TwinLookupPause"], 0.7.ToString("0.0", CultureInfo.CurrentCulture) + " s"], Header(pause));
                Assert.Equal(localization["Settings_TwinLookupPauseTip"], ToolTip.GetTip(pause));
                Assert.Equal((true, localization["Settings_TwinLookupPauseWarning"]), (warning.IsEffectivelyVisible, warning.Text));
                Assert.Equal(Color.Parse("#F07C82"), Assert.IsAssignableFrom<ISolidColorBrush>(warning.Foreground).Color);

                var slider = pause.GetLogicalDescendants().OfType<Slider>().Single();
                slider.Value = 30;
                slider.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyUpEvent, Key = Key.Right });
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(3, settings.TwinLookupPauseSeconds);
                Assert.Equal(3.0.ToString("0.0", CultureInfo.CurrentCulture) + " s", Header(pause)[1]);
                // Each save copies the settings first.
                settingsService.Update(static s => s.TutorialDone = true);
                Assert.Equal(3, new SettingsService(settingsService.FilePath).Current.TwinLookupPauseSeconds);
            }
            finally
            {
                window?.Close();
                Dispatcher.UIThread.RunJobs();
                Application.Current.Resources.MergedDictionaries.Remove(icons);
                if (Directory.Exists(folder))
                    Directory.Delete(folder, recursive: true);
            }
        });
    }

    // Digital twin library: "Use last battle's skill levels" is on at first, says on hover what it does, and a click turns
    // it off (kept).
    [Fact]
    public void The_Twin_Library_Tab_Turns_The_Seen_Skill_Levels_Off()
    {
        AvaloniaTestHost.Run(() =>
        {
            var (localization, _) = ViewTestServices.Get();
            var icons = new IconGeometries();
            Application.Current!.Resources.MergedDictionaries.Add(icons);
            var folder = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
            SettingsWindow? window = null;
            try
            {
                var settingsService = new SettingsService(Path.Combine(folder, "settings.json"));
                using var uiScale = new UiScaleService(settingsService);
                var settings = new SettingsFlyoutViewModel(localization, new LanguageService(), settingsService, new PlayerNameDisplayService(settingsService, localization), uiScale,
                    new AppUpdateService(), new ProcessForegroundWatcher(), new GlobalHotkeyService());
                window = SettingsWindow.Open(settings, SettingsTab.TwinLibrary, uiScale);
                Dispatcher.UIThread.RunJobs();
                var row = window.GetLogicalDescendants().OfType<SettingsFlyoutView>().Single().FindControl<Menu>("TwinLookupMenu")!.Items.Cast<MenuItem>()
                    .Single(item => Header(item)[0] == localization["TwinLibrary_UseSeenLevels"]);
                Assert.True(row.IsEffectivelyVisible);
                Assert.True(settings.UseSeenSkillLevels);
                Assert.Equal(localization["TwinLibrary_UseSeenLevelsTip"], ToolTip.GetTip(row));

                row.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                Assert.False(settings.UseSeenSkillLevels);
                Assert.False(new SettingsService(settingsService.FilePath).Current.UseSeenSkillLevels);
            }
            finally
            {
                window?.Close();
                Dispatcher.UIThread.RunJobs();
                Application.Current.Resources.MergedDictionaries.Remove(icons);
                if (Directory.Exists(folder))
                    Directory.Delete(folder, recursive: true);
            }
        });
    }

    // System: the patch notes of every version, the newest first, the installed one (1.0.75) marked and shown: its short
    // version above its details, a line each, a heading bold, a bullet beside its dot, no build marks. A click on the
    // version shown opens the drop-down, which explains itself on hover; the mouse wheel over it leaves the version (a
    // focused box would take the wheel from the page). Another version picked shows its notes, unmarked. Each tab opens
    // at its top. A line under the heading says the notes are in English, in German but not in English. A local build
    // (1.0.0) marks no version and shows the newest.
    [Fact]
    public void The_System_Tab_Shows_The_Patch_Notes_Of_The_Version_Picked()
    {
        AvaloniaTestHost.Run(() =>
        {
            // The XAML's texts come from the views' shared localization (Traditional Chinese), the rows' from the settings'.
            var (shared, _) = ViewTestServices.Get();
            var icons = new IconGeometries();
            Application.Current!.Resources.MergedDictionaries.Add(icons);
            var folder = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
            // The language service sets this thread's UI culture and the process default: both go back afterwards.
            var culture = (CultureInfo.CurrentUICulture, CultureInfo.DefaultThreadCurrentUICulture);
            var language = new LanguageService();
            language.SetLanguage(LanguageService.English);
            using var localization = new LocalizationService(language);
            SettingsWindow? window = null;
            ComboBox? box = null;
            try
            {
                var settingsService = new SettingsService(Path.Combine(folder, "settings.json"));
                using var uiScale = new UiScaleService(settingsService);
                var settings = new SettingsFlyoutViewModel(localization, language, settingsService, new PlayerNameDisplayService(settingsService, localization), uiScale,
                    new AppUpdateService { CurrentVersion = "1.0.75" }, new ProcessForegroundWatcher(), new GlobalHotkeyService());
                window = SettingsWindow.Open(settings, SettingsTab.System, uiScale);
                Dispatcher.UIThread.RunJobs();
                var view = window.GetLogicalDescendants().OfType<SettingsFlyoutView>().Single();
                box = view.FindControl<ComboBox>("PatchNotesBox")!;
                var (notes, hint) = (view.FindControl<StackPanel>("PatchNotesPanel")!, view.FindControl<TextBlock>("PatchNotesHint")!);

                var versions = box.Items.Cast<PatchNotesOption>().ToArray();
                Assert.Equal(PatchNotes.Sections.Select(static section => section.Label), versions.Select(static version => version.Label));
                Assert.Equal(versions.OrderByDescending(static version => version.Section.ToBuild), versions);
                var installed = Assert.Single(versions, static version => version.IsInstalled);
                Assert.Same(installed, box.SelectedItem);
                Assert.Equal(["1.0.75 · 18 Nov 2026", shared["Settings_PatchNotesInstalled"]],
                    box.GetVisualDescendants().OfType<TextBlock>().Where(static text => text.IsEffectivelyVisible).Select(static text => text.Text));
                Assert.Equal(shared["Settings_PatchNotesTip"], ToolTip.GetTip(box));

                var lines = PatchNotesLines(notes);
                Assert.Equal(installed.Section.Blocks.Select(static block => block.Text), lines);
                var detail = lines.IndexOf("In detail");
                Assert.Equal(("In short", "DPS meter"), (lines[0], lines[detail + 1]));
                Assert.InRange(detail, 4, 8);
                Assert.DoesNotContain(lines, static line => line.EndsWith(']'));
                Assert.True(notes.IsEffectivelyVisible);
                Assert.Equal(FontWeight.Bold, ((SelectableTextBlock)notes.Children[0]).FontWeight);
                var bullet = (DockPanel)notes.Children[detail + 2];
                Assert.Equal("•", ((TextBlock)bullet.Children[0]).Text);
                var text = (SelectableTextBlock)bullet.Children[1];
                Assert.Equal(TextWrapping.Wrap, text.TextWrapping);
                Assert.Equal([FontWeight.Normal, FontWeight.Bold], text.Inlines!.Take(2).Select(static run => run.FontWeight));
                Assert.False(hint.IsEffectivelyVisible);

                // The settings window moves only by its title bar, so a press and release on the version shown open the box.
                Click(window, box.GetVisualDescendants().OfType<TextBlock>().First(static text => text.Text == "1.0.75 · 18 Nov 2026"));
                Assert.True(box.IsDropDownOpen);
                box.IsDropDownOpen = false;
                // The mouse wheel over the box leaves the version, also where a click would have focused the box.
                box.Focus();
                box.RaiseEvent(new PointerWheelEventArgs(box, new Pointer(Pointer.GetNextFreeId(), PointerType.Mouse, true), window, default, 0,
                    new PointerPointProperties(), KeyModifiers.None, new Vector(0, -1)));
                Assert.Same(installed, box.SelectedItem);
                box.SelectedItem = versions.Single(static version => version.Section.Covers(74));
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(["1.0.74 · 17 Nov 2026"], box.GetVisualDescendants().OfType<TextBlock>().Where(static text => text.IsEffectivelyVisible).Select(static text => text.Text));
                Assert.Equal("1.0.74 · 17 Nov 2026", settings.SelectedPatchNotes?.Label);
                Assert.Equal(settings.SelectedPatchNotes!.Section.Blocks.Select(static block => block.Text), PatchNotesLines(notes));
                Assert.Equal("DPS meter", PatchNotesLines(notes)[0]);

                // The tabs share the page's scroll, and each opens at its top.
                var page = view.FindControl<ScrollViewer>("PageScroll")!;
                page.Offset = new Vector(0, 400);
                window.UpdateLayout();
                Assert.Equal(400, page.Offset.Y);
                settings.Tab = SettingsTab.Visuals;
                settings.Tab = SettingsTab.System;
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(0, page.Offset.Y);

                language.SetLanguage(LanguageService.German);
                Dispatcher.UIThread.RunJobs();
                Assert.True(hint.IsEffectivelyVisible);
                Assert.Equal(shared["Settings_PatchNotesEnglish"], hint.Text);
                Assert.Equal("Die Patchnotes gibt es nur auf Englisch.", localization["Settings_PatchNotesEnglish"]);
                Assert.Equal("DPS meter", PatchNotesLines(notes)[0]);

                // A build of a version without notes (a local 1.0.0) marks none and shows the newest.
                var local = new SettingsFlyoutViewModel(localization, language, settingsService, new PlayerNameDisplayService(settingsService, localization), uiScale,
                    new AppUpdateService { CurrentVersion = "1.0.0" }, new ProcessForegroundWatcher(), new GlobalHotkeyService());
                Assert.DoesNotContain(local.PatchNotesVersions, static version => version.IsInstalled);
                Assert.Same(local.PatchNotesVersions[0], local.SelectedPatchNotes);
            }
            finally
            {
                box?.IsDropDownOpen = false;
                window?.Close();
                Dispatcher.UIThread.RunJobs();
                (CultureInfo.CurrentUICulture, CultureInfo.DefaultThreadCurrentUICulture) = culture;
                Application.Current.Resources.MergedDictionaries.Remove(icons);
                if (Directory.Exists(folder))
                    Directory.Delete(folder, recursive: true);
            }
        });
    }

    // The patch notes shown, a line each (a bullet's text beside its dot).
    private static List<string> PatchNotesLines(StackPanel notes) =>
        [.. notes.Children.Select(static line => ((SelectableTextBlock)(line is DockPanel bullet ? bullet.Children[1] : line)).Inlines!.Text ?? "")];

    // A left press and release on the middle of a control, as the mouse sends them.
    private static void Click(Window window, Control target)
    {
        var pointer = new Pointer(Pointer.GetNextFreeId(), PointerType.Mouse, true);
        var at = target.TranslatePoint(new Point(target.Bounds.Width / 2, target.Bounds.Height / 2), window)!.Value;
        target.RaiseEvent(new PointerPressedEventArgs(target, pointer, window, at, 0,
            new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed), KeyModifiers.None));
        target.RaiseEvent(new PointerReleasedEventArgs(target, pointer, window, at, 1,
            new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.LeftButtonReleased), KeyModifiers.None, MouseButton.Left));
    }

    // Every row and button of the settings explains itself on hover, "Compact main numbers" and "Target status bar" (which had
    // none) among them: the rows built in code and those in the XAML, also inside a submenu, a scene's shortcut under Hotkeys,
    // a scene's buttons and its frames' states, a workflow, and the skill monitor tab's buttons. Not the tabs (in either
    // column), nor a submenu's choices (their row says what they choose).
    [Fact]
    public void Every_Setting_And_Button_Has_A_Hover_Text()
    {
        AvaloniaTestHost.Run(() =>
        {
            var (localization, _) = ViewTestServices.Get();
            var icons = new IconGeometries();
            Application.Current!.Resources.MergedDictionaries.Add(icons);
            var folder = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
            SettingsWindow? window = null;
            Window? monitorWindow = null;
            try
            {
                var settingsService = new SettingsService(Path.Combine(folder, "settings.json"));
                using var uiScale = new UiScaleService(settingsService);
                var language = new LanguageService();
                var settings = new SettingsFlyoutViewModel(localization, language, settingsService, new PlayerNameDisplayService(settingsService, localization), uiScale,
                    new AppUpdateService(), new ProcessForegroundWatcher(), new GlobalHotkeyService());
                settings.AddScene("Farming");
                settings.AddWorkflow();
                window = SettingsWindow.Open(settings, SettingsTab.General, uiScale);
                Dispatcher.UIThread.RunJobs();
                var view = window.GetLogicalDescendants().OfType<SettingsFlyoutView>().Single();
                StackPanel[] tabs = [view.FindControl<StackPanel>("SettingsTabsPanel")!, view.FindControl<StackPanel>("FrameTabsPanel")!];

                // Each tab shown once, so the rows made from its lists are there; not the skill monitor's, whose lists take the
                // game data from the app's services (its buttons below).
                foreach (var tab in Enum.GetValues<SettingsTab>().Where(static tab => tab != SettingsTab.SkillMonitor))
                {
                    settings.Tab = tab;
                    Dispatcher.UIThread.RunJobs();
                    window.UpdateLayout();
                }

                var rows = Sweep(view).Where(row => !tabs.Any(column => Within(row, column))).ToArray();
                Assert.Contains(rows, static row => row is ComboBox);
                Assert.Equal(2, rows.Count(static row => row.Classes.Contains("SettingsHotkeyRow") && row.DataContext is SceneViewModel));
                Assert.Contains(rows, static row => row is ToggleButton && row.DataContext is SceneFrameViewModel);
                Assert.Contains(rows, static row => row.Parent is MenuItem { Name: "MainMetricVisibilityMenuItem" });
                Assert.Empty(rows.Where(static row => ToolTip.GetTip(row) is not string { Length: > 0 }).Select(Describe));
                // The meter's deaths (build 119): beside the name, and the column among the columns; Time alive's (build 120);
                // the dungeon overview's (build 135) and the boss fight list's (build 136); the player recap's Force members and
                // Join requests (build 136).
                Assert.All(["Settings_MeterDeathsTip", "Settings_MainMetricVisibility_DeathsTip", "Settings_MainMetricVisibility_TimeAliveTip", "Settings_MeterOverviewTip",
                    "Settings_MeterBossFightListTip", "Settings_PlayerRecapForceTip", "Settings_PlayerRecapJoinRequestsTip"], key =>
                    Assert.Single(rows, row => Equals(ToolTip.GetTip(row), localization[key])));
                Assert.Equal(localization["Settings_MainMetricsCompactTip"], ToolTip.GetTip(view.FindControl<MenuItem>("CompactMainMetricsMenuItem")!));
                Assert.Equal(localization["Settings_FocusStatusBarTip"], ToolTip.GetTip(view.FindControl<MenuItem>("FocusStatusBarMenuItem")!));
                // Saving packets (off until a recording exists) and adding a workflow (off until a scene exists) explain
                // themselves while they're off too.
                Assert.All(["Settings_Debug_SavePacketsTip", "Workflows_AddTip"], key =>
                    Assert.True(ToolTip.GetShowOnDisabled(rows.Single(row => Equals(ToolTip.GetTip(row), localization[key])))));

                // The skill monitor tab's lists: Select all and Clear all for the buffs, the cooldowns and the debuffs.
                using var resources = new GameResourceService(language);
                using var monitor = new SkillMonitorSettingsViewModel(resources, settingsService, localization);
                var monitorView = new SkillMonitorSettingsView { DataContext = monitor };
                monitorWindow = new Window { Width = 500, Height = 600, Content = monitorView };
                monitorWindow.Show();
                Dispatcher.UIThread.RunJobs();
                var (selectAll, clearAll) = (localization["Settings_SkillMonitor_SelectAllTip"], localization["Settings_SkillMonitor_ClearAllTip"]);
                Assert.Equal([selectAll, clearAll, selectAll, clearAll, selectAll, clearAll], Sweep(monitorView).Select(static button => ToolTip.GetTip(button)));
            }
            finally
            {
                monitorWindow?.Close();
                window?.Close();
                Dispatcher.UIThread.RunJobs();
                Application.Current.Resources.MergedDictionaries.Remove(icons);
                if (Directory.Exists(folder))
                    Directory.Delete(folder, recursive: true);
            }
        });
    }

    // What a view shows of its own (not parts of a control's template) to hover: rows and submenu items that aren't choices,
    // buttons (check boxes and toggles too), drop-downs and hotkey rows.
    private static IEnumerable<Control> Sweep(Control view) =>
        view.GetLogicalDescendants().Concat(view.GetVisualDescendants()).OfType<Control>().Distinct()
            .Where(static control => control.TemplatedParent is null &&
                (control is MenuItem { Tag: null } or Button or ComboBox || control.Classes.Contains("SettingsHotkeyRow")));

    private static bool Within(Control control, Control ancestor) =>
        control.GetLogicalAncestors().Contains(ancestor) || control.GetVisualAncestors().Contains(ancestor);

    // A control by its name or its label, for the message when it has no hover text.
    private static string Describe(Control control) =>
        control.Name ?? control.GetLogicalDescendants().OfType<TextBlock>().Select(static text => text.Text).FirstOrDefault(static text => !string.IsNullOrEmpty(text))
        ?? control.GetType().Name;

    // The settings views have no theme of their own: their setters find OverlayTheme's brushes and sizes in the window's.
    [Fact]
    public void The_Settings_Views_Take_Their_Brushes_From_The_Windows_Theme()
    {
        AvaloniaTestHost.Run(() =>
        {
            var (localization, _) = ViewTestServices.Get();
            var icons = new IconGeometries();
            Application.Current!.Resources.MergedDictionaries.Add(icons);
            var folder = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
            SettingsWindow? window = null;
            Window? monitorWindow = null;
            try
            {
                var settingsService = new SettingsService(Path.Combine(folder, "settings.json"));
                using var uiScale = new UiScaleService(settingsService);
                var language = new LanguageService();
                var settings = new SettingsFlyoutViewModel(localization, language, settingsService, new PlayerNameDisplayService(settingsService, localization), uiScale,
                    new AppUpdateService(), new ProcessForegroundWatcher(), new GlobalHotkeyService());
                window = SettingsWindow.Open(settings, SettingsTab.General, uiScale);
                Dispatcher.UIThread.RunJobs();
                var view = window.GetLogicalDescendants().OfType<SettingsFlyoutView>().Single();
                // Both tab columns (build 134), and the frame column's heading as the page's section headings.
                var tabs = view.GetLogicalDescendants().OfType<StackPanel>().Where(static panel => panel.Classes.Contains("SettingsTabs")).ToArray();
                var section = view.GetLogicalDescendants().OfType<TextBlock>().First(static text => text.Classes.Contains("SettingsSection"));
                Assert.Equal(2, tabs.Length);
                Assert.All(tabs, static column => Assert.Equal(Color.Parse("#3205080B"), Assert.IsAssignableFrom<ISolidColorBrush>(column.Background).Color));
                Assert.Equal(Color.Parse("#B0C1D0"), Assert.IsAssignableFrom<ISolidColorBrush>(section.Foreground).Color);
                Assert.Equal(11d, section.FontSize);
                Assert.DoesNotContain(view.Styles, static style => style is Styles);

                // The skill monitor's lists (made for its tab), in a window with the theme: a class group and a skill's name.
                using var resources = new GameResourceService(language);
                using var monitor = new SkillMonitorSettingsViewModel(resources, settingsService, localization);
                var monitorView = new SkillMonitorSettingsView { DataContext = monitor };
                monitorWindow = new Window { Width = 500, Height = 600, Content = monitorView };
                monitorWindow.Styles.Add(new StyleInclude(new Uri("avares://Aion2Heal/")) { Source = new Uri("avares://Aion2Heal/Styles/OverlayTheme.axaml") });
                monitorWindow.Show();
                monitor.Groups[0].IsExpanded = true;
                Dispatcher.UIThread.RunJobs();
                monitorWindow.UpdateLayout();
                var group = monitorView.GetVisualDescendants().OfType<Expander>().First(static expander => expander.Classes.Contains("MonitorClassGroup"));
                var skill = monitorView.GetVisualDescendants().OfType<TextBlock>().First(static text => text.Classes.Contains("MonitorSkillName"));
                Assert.Equal(Color.Parse("#52060A0D"), Assert.IsAssignableFrom<ISolidColorBrush>(group.Background).Color);
                Assert.Equal(Color.Parse("#4A7D9AAE"), Assert.IsAssignableFrom<ISolidColorBrush>(group.BorderBrush).Color);
                Assert.Equal(Color.Parse("#F1F6FB"), Assert.IsAssignableFrom<ISolidColorBrush>(skill.Foreground).Color);
                Assert.DoesNotContain(monitorView.Styles, static style => style is Styles);
            }
            finally
            {
                monitorWindow?.Close();
                window?.Close();
                Dispatcher.UIThread.RunJobs();
                Application.Current.Resources.MergedDictionaries.Remove(icons);
                if (Directory.Exists(folder))
                    Directory.Delete(folder, recursive: true);
            }
        });
    }

    // Hovering a skill row in the skill monitor tab shows what the skill does: from level 1 to max until the player's own
    // digital twin comes in, then at their level of it.
    [Fact]
    public void A_Skill_Monitor_Row_Shows_What_The_Skill_Does_At_The_Players_Level()
    {
        AvaloniaTestHost.Run(() =>
        {
            const int light = 17410000;
            var (localization, _) = ViewTestServices.Get();
            var path = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}.json");
            Window? window = null;
            try
            {
                var settingsService = new SettingsService(path);
                settingsService.Update(static settings => (settings.LocalPlayerServerId, settings.LocalPlayerNickname) = (1301, "Healer A"));
                using var twins = new DigitalTwinService();
                using var resources = new GameResourceService(new LanguageService());
                using var monitor = new SkillMonitorSettingsViewModel(resources, settingsService, localization, twins);
                var view = new SkillMonitorSettingsView { DataContext = monitor };
                window = new Window { Width = 500, Height = 600, Content = view };
                window.Show();
                Dispatcher.UIThread.RunJobs();
                // No class opened: no rows, so no hover texts worked out yet.
                Assert.DoesNotContain(view.GetVisualDescendants(), static control => control.DataContext is SkillMonitorSkillOption);
                monitor.Groups.Single(static group => group.Skills.Any(static skill => skill.SkillId == light)).IsExpanded = true;
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                var row = view.GetVisualDescendants().OfType<Grid>().Single(static grid => grid.DataContext is SkillMonitorSkillOption { SkillId: light } && ToolTip.GetTip(grid) is not null);
                Assert.Contains("by 5.5–17.5%", Assert.IsType<SkillTip>(ToolTip.GetTip(row)).Effect);

                twins.Preload([new DigitalTwin("Healer A", 1301, "Server", "Cleric", 45, 0, 0, DateTimeOffset.UnixEpoch, [], [], [new TwinSkill(light, "Light", 21, "Passive", true)], [], [], [])]);
                Dispatcher.UIThread.RunJobs();
                var tip = Assert.IsType<SkillTip>(ToolTip.GetTip(row));
                Assert.Contains("by 15.5% and", tip.Effect);
                Assert.Contains("Healer A", tip.EffectNote);
            }
            finally
            {
                window?.Close();
                Dispatcher.UIThread.RunJobs();
                File.Delete(path);
            }
        });
    }

    // Visuals and each frame's own tab end their frame's rows with "Clickable without focus" and, below it, "Title line always
    // clickable" (the meter's on, the others' off), each turning that frame's setting round; the General tab lists every
    // frame's "Clickable without focus" only.
    [Fact]
    public void Each_Frame_Has_Clickable_Without_Focus_And_Title_Line_Always_Clickable_In_Visuals_And_Its_Tab()
    {
        AvaloniaTestHost.Run(() =>
        {
            var (localization, _) = ViewTestServices.Get();
            var icons = new IconGeometries();
            Application.Current!.Resources.MergedDictionaries.Add(icons);
            var folder = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
            SettingsWindow? window = null;
            try
            {
                var settingsService = new SettingsService(Path.Combine(folder, "settings.json"));
                using var uiScale = new UiScaleService(settingsService);
                var settings = new SettingsFlyoutViewModel(localization, new LanguageService(), settingsService, new PlayerNameDisplayService(settingsService, localization), uiScale,
                    new AppUpdateService(), new ProcessForegroundWatcher(), new GlobalHotkeyService());
                window = SettingsWindow.Open(settings, SettingsTab.Visuals, uiScale);
                Dispatcher.UIThread.RunJobs();
                var view = window.GetLogicalDescendants().OfType<SettingsFlyoutView>().Single();

                foreach (var (menu, frame) in new[]
                {
                    ("VisualsMeterMenu", SettingsFlyoutViewModel.MeterKey),
                    ("VisualsGroupFrameMenu", SettingsFlyoutViewModel.GroupFrameKey),
                    ("VisualsSkillMonitorMenu", SettingsFlyoutViewModel.SkillMonitorKey),
                    ("VisualsFightGraphsMenu", SettingsFlyoutViewModel.FightGraphsKey),
                    ("VisualsHiddenCubesMenu", SettingsFlyoutViewModel.HiddenCubesKey),
                    ("VisualsPetFarmingMenu", SettingsFlyoutViewModel.PetFarmingKey),
                    ("VisualsMapMenu", SettingsFlyoutViewModel.MapKey),
                    ("VisualsPvpRecapMenu", SettingsFlyoutViewModel.PvpRecapKey),
                    ("VisualsPlayerListMenu", SettingsFlyoutViewModel.PlayerListKey),
                    ("VisualsTwinLibraryMenu", SettingsFlyoutViewModel.TwinLibraryKey),
                    ("VisualsMvpMenu", SettingsFlyoutViewModel.MvpKey),
                    ("VisualsPlayerRecapMenu", SettingsFlyoutViewModel.PlayerRecapKey),
                    ("VisualsPlayerHistoryMenu", SettingsFlyoutViewModel.PlayerHistoryKey),
                    ("VisualsRotationExplorerMenu", SettingsFlyoutViewModel.RotationExplorerKey),
                    ("MeterClickableMenu", SettingsFlyoutViewModel.MeterKey),
                    ("GroupFrameMenu", SettingsFlyoutViewModel.GroupFrameKey),
                    ("SkillMonitorMenu", SettingsFlyoutViewModel.SkillMonitorKey),
                    ("FightGraphsMenu", SettingsFlyoutViewModel.FightGraphsKey),
                    ("HiddenCubesMenu", SettingsFlyoutViewModel.HiddenCubesKey),
                    ("PetFarmingMenu", SettingsFlyoutViewModel.PetFarmingKey),
                    ("MapMenu", SettingsFlyoutViewModel.MapKey),
                    ("PvpRecapMenu", SettingsFlyoutViewModel.PvpRecapKey),
                    ("PlayerListMenu", SettingsFlyoutViewModel.PlayerListKey),
                    ("TwinLibraryMenu", SettingsFlyoutViewModel.TwinLibraryKey),
                    ("MvpMenu", SettingsFlyoutViewModel.MvpKey),
                    ("PlayerHistoryMenu", SettingsFlyoutViewModel.PlayerHistoryKey),
                    ("PlayerRecapMenu", SettingsFlyoutViewModel.PlayerRecapKey),
                    ("RotationExplorerMenu", SettingsFlyoutViewModel.RotationExplorerKey),
                })
                {
                    var items = view.FindControl<Menu>(menu)!.Items;
                    var (clickable, title) = ((MenuItem)items[^2]!, (MenuItem)items[^1]!);
                    Assert.Equal(localization["Settings_ClickableWithoutFocus"], Header(clickable)[0]);
                    Assert.Equal([localization["Settings_TitleClickable"], localization[frame == SettingsFlyoutViewModel.MeterKey ? "Settings_SkillMonitor_On" : "Settings_SkillMonitor_Off"]],
                        Header(title));
                    Assert.Equal(localization["Settings_TitleClickableTip"], ToolTip.GetTip(title));

                    var was = (settings.IsClickableWithoutFocus(frame), settings.IsTitleClickable(frame));
                    clickable.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                    title.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                    Dispatcher.UIThread.RunJobs();
                    Assert.Equal((!was.Item1, !was.Item2), (settings.IsClickableWithoutFocus(frame), settings.IsTitleClickable(frame)));
                    Assert.Equal(localization[was.Item2 ? "Settings_SkillMonitor_Off" : "Settings_SkillMonitor_On"], Header(title)[1]);

                    // Back as it was, for the frame's other row.
                    settings.ToggleClickableWithoutFocus(frame);
                    settings.ToggleTitleClickable(frame);
                    Dispatcher.UIThread.RunJobs();
                    Assert.Equal(localization[was.Item2 ? "Settings_SkillMonitor_On" : "Settings_SkillMonitor_Off"], Header(title)[1]);
                }

                // Above them in the skill monitor's tab: whose buffs and debuffs it shows, off at first, each with its hover text.
                var monitor = view.FindControl<Menu>("SkillMonitorMenu")!.Items;
                Assert.Equal(new[] { "Settings_SkillMonitor_BuffsFromAnyone", "Settings_SkillMonitor_DebuffsFromAnyone" }
                        .Select(key => $"{localization[key]} {localization["Settings_SkillMonitor_Off"]}: {localization[key + "Tip"]}"),
                    monitor.Take(2).Select(row => $"{Header(row)[0]} {Header(row)[1]}: {ToolTip.GetTip((MenuItem)row!)}"));
                ((MenuItem)monitor[1]!).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Assert.True(settings.SkillMonitorDebuffsFromAnyone);

                // And in the rotation explorer's tab what its plane shows: the skip badges' form, then the four kinds of
                // buff and debuff marks, off at first, each with its hover text.
                var explorer = view.FindControl<Menu>("RotationExplorerMenu")!.Items;
                Assert.Equal(new[] { "Settings_RotationExplorer_LeftOutPercent", "Settings_RotationExplorer_BuffStarts", "Settings_RotationExplorer_BuffEnds",
                        "Settings_RotationExplorer_DebuffStarts", "Settings_RotationExplorer_DebuffEnds" }
                        .Select(key => $"{localization[key]} {localization["Settings_SkillMonitor_Off"]}: {localization[key + "Tip"]}"),
                    explorer.Take(5).Select(row => $"{Header(row)[0]} {Header(row)[1]}: {ToolTip.GetTip((MenuItem)row!)}"));
                ((MenuItem)explorer[4]!).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Assert.True(settings.RotationExplorerDebuffEnds);

                Assert.Equal(SettingsFlyoutViewModel.ClickableFrames.Length, view.FindControl<Menu>("ClickableMenu")!.Items.Count);
            }
            finally
            {
                window?.Close();
                Dispatcher.UIThread.RunJobs();
                Application.Current.Resources.MergedDictionaries.Remove(icons);
                if (Directory.Exists(folder))
                    Directory.Delete(folder, recursive: true);
            }
        });
    }

    // The Hidden Cubes' sounds, in the frame's tab and in the Audio tab's Hidden Cubes section alike: a new cube's and a new
    // large one's, each on or off, which, how loud and a try, each row with its label and its hover text; the blip and the
    // triple blip at first.
    [Fact]
    public void Both_Cube_Sounds_Have_Their_Rows_In_The_Frames_Tab_And_The_Audio_Tab()
    {
        AvaloniaTestHost.Run(() =>
        {
            var (localization, _) = ViewTestServices.Get();
            var icons = new IconGeometries();
            Application.Current!.Resources.MergedDictionaries.Add(icons);
            var folder = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
            SettingsWindow? window = null;
            try
            {
                var settingsService = new SettingsService(Path.Combine(folder, "settings.json"));
                using var uiScale = new UiScaleService(settingsService);
                var settings = new SettingsFlyoutViewModel(localization, new LanguageService(), settingsService, new PlayerNameDisplayService(settingsService, localization), uiScale,
                    new AppUpdateService(), new ProcessForegroundWatcher(), new GlobalHotkeyService());
                window = SettingsWindow.Open(settings, SettingsTab.HiddenCubes, uiScale);
                Dispatcher.UIThread.RunJobs();
                var view = window.GetLogicalDescendants().OfType<SettingsFlyoutView>().Single();

                string[] keys = ["Settings_HiddenCubes_Sound", "Settings_HiddenCubes_SoundName", "Settings_HiddenCubes_Volume", "Settings_HiddenCubes_Play",
                    "Settings_HiddenCubes_LargeSound", "Settings_HiddenCubes_LargeSoundName", "Settings_HiddenCubes_LargeVolume", "Settings_HiddenCubes_LargePlay"];
                foreach (var menu in (string[])["HiddenCubesMenu", "AudioHiddenCubesMenu"])
                {
                    var rows = view.FindControl<Menu>(menu)!.Items.Take(keys.Length).ToArray();
                    Assert.Equal(keys.Select(key => $"{localization[key]}: {localization[key + "Tip"]}"),
                        rows.Select(static row => $"{Header(row)[0]}: {ToolTip.GetTip((MenuItem)row!)}"));
                    Assert.Equal([localization["Settings_GroupFrame_AlertBlip"], localization["Settings_GroupFrame_AlertBlipTriple"]], new[] { Header(rows[1])[1], Header(rows[5])[1] });
                }
            }
            finally
            {
                window?.Close();
                Dispatcher.UIThread.RunJobs();
                Application.Current.Resources.MergedDictionaries.Remove(icons);
                if (Directory.Exists(folder))
                    Directory.Delete(folder, recursive: true);
            }
        });
    }

    // Players in sight's tab: how many enemies and allies it lists, your party and force left out, the arrows, the servers
    // behind the names, then the PvP death recap's Damage counted again (with the recap off too), each with its label and
    // hover text; a choice there is the recap's, whose row follows.
    [Fact]
    public void The_Player_List_Tab_Has_Its_Rows_And_The_Recaps_Damage_Counted()
    {
        AvaloniaTestHost.Run(() =>
        {
            var (localization, _) = ViewTestServices.Get();
            var icons = new IconGeometries();
            Application.Current!.Resources.MergedDictionaries.Add(icons);
            var folder = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
            SettingsWindow? window = null;
            try
            {
                var settingsService = new SettingsService(Path.Combine(folder, "settings.json"));
                using var uiScale = new UiScaleService(settingsService);
                var settings = new SettingsFlyoutViewModel(localization, new LanguageService(), settingsService, new PlayerNameDisplayService(settingsService, localization), uiScale,
                    new AppUpdateService(), new ProcessForegroundWatcher(), new GlobalHotkeyService());
                window = SettingsWindow.Open(settings, SettingsTab.PlayerList, uiScale);
                Dispatcher.UIThread.RunJobs();
                var view = window.GetLogicalDescendants().OfType<SettingsFlyoutView>().Single();

                string[] keys = ["Settings_PlayerList_MaxEnemies", "Settings_PlayerList_MaxAllies", "Settings_PlayerList_HideGroup", "Settings_PlayerList_Arrows"];
                var rows = view.FindControl<Menu>("PlayerListMenu")!.Items.Cast<MenuItem>().ToArray();
                Assert.Equal(keys.Select(key => $"{localization[key]}: {localization[key + "Tip"]}"), rows.Take(keys.Length).Select(static row => $"{Header(row)[0]}: {ToolTip.GetTip(row)}"));
                Assert.Equal(["10", "5", localization["Settings_SkillMonitor_On"], localization["Settings_SkillMonitor_Off"]], rows.Take(keys.Length).Select(static row => Header(row)[1]));

                Assert.Equal(localization["Settings_PlayerShortServerName"], Header(rows[keys.Length])[0]);
                var counted = rows[keys.Length + 1];
                Assert.Equal((localization["Settings_PvpRecap_Window"], (object?)localization["Settings_PvpRecap_WindowTip"]), (Header(counted)[0], ToolTip.GetTip(counted)));
                settings.PlayerListEnabled = true;
                Assert.False(settings.PvpRecapEnabled);
                counted.Items.Cast<MenuItem>().Single(static option => option.Tag is 10).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                Assert.Equal((10, 10), (settings.PvpRecapWindowSeconds, settingsService.Current.PvpRecapWindowSeconds));
                var recap = (MenuItem)view.FindControl<Menu>("PvpRecapMenu")!.Items[0]!;
                Assert.Equal([settings.FormatPvpRecapWindow(10), settings.FormatPvpRecapWindow(10)], new[] { Header(counted)[1], Header(recap)[1] });
            }
            finally
            {
                window?.Close();
                Dispatcher.UIThread.RunJobs();
                Application.Current.Resources.MergedDictionaries.Remove(icons);
                if (Directory.Exists(folder))
                    Directory.Delete(folder, recursive: true);
            }
        });
    }

    // Players in sight's sounds, in its tab (after Damage counted) and in the Audio tab's Players in sight section alike: the
    // high-rank alert on or off, from which rank (the choices in a submenu, 3★ Officer and up at first), which sound (the
    // clean sonar), how loud and a try; then the stealth note's (the knock); each row with its label and hover text, and a
    // rank picked is kept. The map tab has the players too, after the pets' creatures, their rings' width (2 px, 1-10 since
    // build 115), the cubes (no Pets tracked or Time in the frame there since build 111: the pet farming tab has them) and
    // Ludra's safe square (build 149):
    // enemies shown, allies hidden, your party and force shown, then Lowest HP on top (Auto) and the Low HP ring (50 %; both
    // build 133), your legion's rings shown, the rings 2 px wide, 50 players shown (build 114), 22 px icons, then the cubes'
    // diamonds and the arrows 12 px each, the ranks on the icons hidden and below, the names' servers as in General (build
    // 168), the map drawn 10 times a second, Use momentum off (build 116), Smooth position updates on (build 115) and Smooth
    // player movement on (build 116), each row with its label and hover text, before its clickable rows. The pets' rings'
    // width, the players' rings' width, the
    // players shown and the map frame rate (10-60 in steps of 5, build 116) follow their sliders as they move and are kept
    // once let go; your party and force and your legion's rings hidden, the ranks shown and a placement picked are kept.
    [Fact]
    public void The_Player_List_Sounds_Are_In_Its_Tab_And_In_Audio()
    {
        AvaloniaTestHost.Run(() =>
        {
            var (localization, _) = ViewTestServices.Get();
            var icons = new IconGeometries();
            Application.Current!.Resources.MergedDictionaries.Add(icons);
            var folder = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
            SettingsWindow? window = null;
            try
            {
                var settingsService = new SettingsService(Path.Combine(folder, "settings.json"));
                using var uiScale = new UiScaleService(settingsService);
                var settings = new SettingsFlyoutViewModel(localization, new LanguageService(), settingsService, new PlayerNameDisplayService(settingsService, localization), uiScale,
                    new AppUpdateService(), new ProcessForegroundWatcher(), new GlobalHotkeyService());
                window = SettingsWindow.Open(settings, SettingsTab.PlayerList, uiScale);
                Dispatcher.UIThread.RunJobs();
                var view = window.GetLogicalDescendants().OfType<SettingsFlyoutView>().Single();

                string[] keys = ["Settings_PlayerList_Alert", "Settings_PlayerList_AlertRank", "Settings_PlayerList_AlertSound", "Settings_PlayerList_AlertVolume",
                    "Settings_PlayerList_AlertPlay", "Settings_PlayerList_StealthNote", "Settings_PlayerList_StealthSound", "Settings_PlayerList_StealthVolume",
                    "Settings_PlayerList_StealthPlay"];
                string[] values = [localization["Settings_SkillMonitor_On"], localization["Settings_PlayerList_AlertRank_7"], localization["Settings_GroupFrame_AlertSonar"], "100%",
                    "", localization["Settings_SkillMonitor_On"], localization["Settings_GroupFrame_AlertKnock"], "100%", ""];
                var sections = new[] { ("PlayerListMenu", 6), ("AudioPlayerListMenu", 0) }
                    .Select(section => view.FindControl<Menu>(section.Item1)!.Items.Cast<MenuItem>().Skip(section.Item2).Take(keys.Length).ToArray()).ToArray();
                foreach (var rows in sections)
                {
                    Assert.Equal(keys.Select(key => $"{localization[key]}: {localization[key + "Tip"]}"), rows.Select(static row => $"{Header(row)[0]}: {ToolTip.GetTip(row)}"));
                    Assert.Equal(values, rows.Select(static row => Header(row)[1]));
                }

                // From which rank: General, 5★, 3★ or 1★ Officer and up, or every enemy; a pick shows in both and is kept.
                var from = sections[0][1];
                Assert.Equal([4, 5, 7, 9, 19], from.Items.Cast<MenuItem>().Select(static option => (int)option.Tag!));
                Assert.Equal(new[] { 4, 5, 7, 9, 19 }.Select(rank => localization[$"Settings_PlayerList_AlertRank_{rank}"]),
                    from.Items.Cast<MenuItem>().Select(static option => (string)option.Header!));
                from.Items.Cast<MenuItem>().Single(static option => option.Tag is 19).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                Assert.Equal((19, 19), (settings.PlayerListAlertRank, new SettingsService(settingsService.FilePath).Current.PlayerListAlertRank));
                Assert.Equal([localization["Settings_PlayerList_AlertRank_19"], localization["Settings_PlayerList_AlertRank_19"]], sections.Select(static rows => Header(rows[1])[1]));

                var map = view.FindControl<Menu>("MapMenu")!.Items.Cast<MenuItem>().ToArray()[..^2];
                Assert.Equal(new[] { "Settings_Map_ShowPets", "Settings_Map_PetRingWidth", "Settings_Map_ShowCubes", "Settings_Map_ShowSafeSquare", "Settings_Map_ShowEnemies",
                    "Settings_Map_ShowAllies", "Settings_Map_ShowGroup", "Settings_Map_PartyByHp", "Settings_Map_LowHp", "Settings_Map_ShowLegion", "Settings_Map_RingWidth", "Settings_Map_MaxPlayers",
                    "Settings_Map_PlayerIconSize", "Settings_Map_CubeIconSize", "Settings_Map_ArrowSize", "Settings_Map_ShowRanks", "Settings_Map_RankPlacement",
                    "Settings_PlayerShortServerName", "Settings_Map_FrameRate", "Settings_UseMomentum", "Settings_SmoothPositionUpdates", "Settings_SmoothPlayerMovement" }
                        .Select(key => $"{localization[key]}: {localization[key + (key == "Settings_PlayerShortServerName" ? "_FrameTip" : "Tip")]}"),
                    map.Select(static row => $"{Header(row)[0]}: {ToolTip.GetTip(row)}"));
                var (show, hide) = (localization["Settings_MainMetricVisibility_Show"], localization["Settings_MainMetricVisibility_Hide"]);
                var (auto, on, off) = (localization["Settings_MainMetricVisibility_Auto"], localization["Settings_SkillMonitor_On"], localization["Settings_SkillMonitor_Off"]);
                Assert.Equal([show, "2 px", show, show, show, hide, show, auto, "50%", show, "2 px", "50", "22 px", "12 px", "12 px", hide, localization["Settings_Map_RankPlacement_Below"],
                    localization["Settings_PlayerShortServerName_General"], "10 fps", off, on, on],
                    map.Select(static row => Header(row)[1]));

                // Lowest HP on top (build 133): Auto at first, unticked while the class isn't known, ticked once your character
                // is a Cleric; a click goes to On, Off and Auto again, each kept. The Low HP ring's share, 0-95 % in steps of 5,
                // reads Off at 0 and is kept once let go.
                var byHp = map[7];
                Assert.Equal((auto, false), (Header(byHp)[1], byHp.Icon is not null));
                settings.LocalPlayerClass = CharacterClass.Cleric;
                Dispatcher.UIThread.RunJobs();
                Assert.Equal((auto, true), (Header(byHp)[1], byHp.Icon is not null));
                settings.LocalPlayerClass = CharacterClass.Templar;
                foreach (var (mode, text, ticked) in new[] { (AggroColumnMode.Show, on, true), (AggroColumnMode.Hide, off, false), (AggroColumnMode.Auto, auto, false) })
                {
                    byHp.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                    Dispatcher.UIThread.RunJobs();
                    Assert.Equal((mode, mode, text, ticked),
                        (settings.MapPartyByHp, new SettingsService(settingsService.FilePath).Current.MapPartyByHp, Header(byHp)[1], byHp.Icon is not null));
                }

                var lowHp = map[8].GetLogicalDescendants().OfType<Slider>().Single();
                Assert.Equal((0d, 95d, 5d), (lowHp.Minimum, lowHp.Maximum, lowHp.TickFrequency));
                lowHp.Value = 0;
                Assert.Equal((0, 50, off), (settings.MapLowHpPercent, new SettingsService(settingsService.FilePath).Current.MapLowHpPercent, Header(map[8])[1]));
                lowHp.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyUpEvent, Key = Key.Left });
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(0, new SettingsService(settingsService.FilePath).Current.MapLowHpPercent);
                lowHp.Value = 35;
                Assert.Equal("35%", Header(map[8])[1]);

                // The pets' rings' width (1-10 px) follows its slider as it moves, kept once let go; so does the players'
                // rings' width.
                var petRing = map[1].GetLogicalDescendants().OfType<Slider>().Single();
                Assert.Equal((1d, 10d, 1d), (petRing.Minimum, petRing.Maximum, petRing.TickFrequency));
                petRing.Value = 6;
                Assert.Equal((6, 2, "6 px"), (settings.MapPetRingWidth, new SettingsService(settingsService.FilePath).Current.MapPetRingWidth, Header(map[1])[1]));
                petRing.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyUpEvent, Key = Key.Right });
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(6, new SettingsService(settingsService.FilePath).Current.MapPetRingWidth);
                var ringWidth = map[10].GetLogicalDescendants().OfType<Slider>().Single();
                ringWidth.Value = 5;
                Assert.Equal((5, 2, "5 px"), (settings.MapRingWidth, new SettingsService(settingsService.FilePath).Current.MapRingWidth, Header(map[10])[1]));
                ringWidth.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyUpEvent, Key = Key.Right });
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(5, new SettingsService(settingsService.FilePath).Current.MapRingWidth);
                var playersShown = map[11].GetLogicalDescendants().OfType<Slider>().Single();
                Assert.Equal((5d, 300d, 5d), (playersShown.Minimum, playersShown.Maximum, playersShown.TickFrequency));
                playersShown.Value = 120;
                Assert.Equal((120, 50, "120"), (settings.MapMaxPlayers, new SettingsService(settingsService.FilePath).Current.MapMaxPlayers, Header(map[11])[1]));
                playersShown.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyUpEvent, Key = Key.Right });
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(120, new SettingsService(settingsService.FilePath).Current.MapMaxPlayers);
                var frameRate = map[18].GetLogicalDescendants().OfType<Slider>().Single();
                Assert.Equal((10d, 60d, 5d), (frameRate.Minimum, frameRate.Maximum, frameRate.TickFrequency));
                frameRate.Value = 45;
                Assert.Equal((45, 10, "45 fps"), (settings.MapFramesPerSecond, new SettingsService(settingsService.FilePath).Current.MapFramesPerSecond, Header(map[18])[1]));
                frameRate.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyUpEvent, Key = Key.Right });
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(45, new SettingsService(settingsService.FilePath).Current.MapFramesPerSecond);

                // Your party and force and your legion's rings hidden with a click each, kept.
                map[6].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                map[9].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                var saved = new SettingsService(settingsService.FilePath).Current;
                Assert.Equal((false, false, false, false, hide, hide),
                    (settings.MapShowGroup, settings.MapShowLegion, saved.MapShowGroup, saved.MapShowLegion, Header(map[6])[1], Header(map[9])[1]));

                // The ranks shown with a click; where they go picked from below, above, left, right and on top: each kept.
                map[15].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                Assert.Equal((true, true, show), (settings.MapShowRanks, new SettingsService(settingsService.FilePath).Current.MapShowRanks, Header(map[15])[1]));
                var placement = map[16];
                Assert.Equal(Enum.GetValues<MapRankPlacement>().Select(where => localization[$"Settings_Map_RankPlacement_{where}"]),
                    placement.Items.Cast<MenuItem>().Select(static option => (string)option.Header!));
                placement.Items.Cast<MenuItem>().Single(static option => option.Tag is MapRankPlacement.OnTop).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                Assert.Equal((MapRankPlacement.OnTop, MapRankPlacement.OnTop, localization["Settings_Map_RankPlacement_OnTop"]),
                    (settings.MapRankPlacement, new SettingsService(settingsService.FilePath).Current.MapRankPlacement, Header(placement)[1]));
            }
            finally
            {
                window?.Close();
                Dispatcher.UIThread.RunJobs();
                Application.Current.Resources.MergedDictionaries.Remove(icons);
                if (Directory.Exists(folder))
                    Directory.Delete(folder, recursive: true);
            }
        });
    }

    // The pet farming frame's "Time in the frame" reads in the language's own unit: "5분" in Korean (5 minutes at first). Only
    // in its tab: the map's has neither it nor Pets tracked since build 111 (the user's wish, 3 Dec 2026). Both stay at hand
    // with the frame off (as it is at first), beside its on/off, as the map rings only those pets' creatures.
    [Fact]
    public void Time_In_The_Pet_Frame_Reads_In_The_Languages_Unit()
    {
        AvaloniaTestHost.Run(() =>
        {
            // The window's own texts come from Ioc (ViewTestServices); the rows' in the language of the test.
            ViewTestServices.Get();
            var icons = new IconGeometries();
            Application.Current!.Resources.MergedDictionaries.Add(icons);
            var language = new LanguageService();
            language.SetLanguage(LanguageService.Korean);
            using var localization = new LocalizationService(language);
            var folder = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
            SettingsWindow? window = null;
            try
            {
                var settingsService = new SettingsService(Path.Combine(folder, "settings.json"));
                using var uiScale = new UiScaleService(settingsService);
                using var watcher = new ProcessForegroundWatcher();
                var settings = new SettingsFlyoutViewModel(localization, language, settingsService, new PlayerNameDisplayService(settingsService, localization), uiScale,
                    new AppUpdateService(), watcher, new GlobalHotkeyService());
                window = SettingsWindow.Open(settings, SettingsTab.PetFarming, uiScale);
                Dispatcher.UIThread.RunJobs();
                var view = window.GetLogicalDescendants().OfType<SettingsFlyoutView>().Single();

                var pets = view.FindControl<Menu>("PetFarmingEnableMenu")!.Items;
                Assert.Equal("5분", Header(pets.Single(row => Header(row)[0] == localization["Settings_PetFarming_ListedMinutes"]))[1]);
                Assert.False(settings.PetFarmingEnabled);
                Assert.All(new[] { "Settings_PetFarming_TrackedPets", "Settings_PetFarming_ListedMinutes" },
                    key => Assert.True(((MenuItem)pets.Single(row => Header(row)[0] == localization[key])!).IsEffectivelyEnabled, key));
                Assert.DoesNotContain(view.FindControl<Menu>("MapMenu")!.Items, row => Header(row)[0] is { } label &&
                    (label == localization["Settings_PetFarming_ListedMinutes"] || label == localization["Settings_PetFarming_TrackedPets"]));
            }
            finally
            {
                window?.Close();
                Dispatcher.UIThread.RunJobs();
                Application.Current.Resources.MergedDictionaries.Remove(icons);
                language.SetLanguage(LanguageService.English);
                if (Directory.Exists(folder))
                    Directory.Delete(folder, recursive: true);
            }
        });
    }

    // The Scenes tab: two headed columns of check boxes beside each frame's states. A scene from before they were kept shows
    // the third state (a dash: it leaves the setting as it is); clicks go round off, on and the dash again, each kept.
    [Fact]
    public void A_Scenes_Frames_Have_Three_State_Check_Boxes_For_Their_Clicks()
    {
        AvaloniaTestHost.Run(() =>
        {
            var (localization, _) = ViewTestServices.Get();
            var icons = new IconGeometries();
            Application.Current!.Resources.MergedDictionaries.Add(icons);
            var folder = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
            SettingsWindow? window = null;
            try
            {
                Directory.CreateDirectory(folder);
                var path = Path.Combine(folder, "settings.json");
                File.WriteAllText(path, """{"NextSceneId":2,"Scenes":[{"Id":1,"Name":"Farming","Frames":{"Meter":{"State":"Open"}}}]}""");
                var settingsService = new SettingsService(path);
                using var uiScale = new UiScaleService(settingsService);
                var settings = new SettingsFlyoutViewModel(localization, new LanguageService(), settingsService, new PlayerNameDisplayService(settingsService, localization), uiScale,
                    new AppUpdateService(), new ProcessForegroundWatcher(), new GlobalHotkeyService());
                window = SettingsWindow.Open(settings, SettingsTab.Scenes, uiScale);
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                var view = window.GetLogicalDescendants().OfType<SettingsFlyoutView>().Single();

                var headers = view.GetVisualDescendants().OfType<TextBlock>().Where(static text => text.Classes.Contains("SceneColumnHeader")).ToArray();
                Assert.Equal([localization["Scenes_ClickableHeader"], localization["Scenes_TitleClickableHeader"]], headers.Select(static header => header.Text));
                Assert.Equal([localization["Settings_ClickableWithoutFocusTip"], localization["Settings_TitleClickableTip"]], headers.Select(static header => ToolTip.GetTip(header)));

                var meter = settings.Scenes.Single().Frames.Single(static frame => frame.Frame == SettingsFlyoutViewModel.MeterKey);
                var boxes = view.GetVisualDescendants().OfType<CheckBox>().Where(box => box.DataContext == meter).ToArray();
                Assert.Equal([2, 3], boxes.Select(static box => Grid.GetColumn(box)));
                Assert.All(boxes, box => Assert.Equal((true, null, localization["Scenes_SettingTip"]), (box.IsThreeState, box.IsChecked, ToolTip.GetTip(box))));

                var title = ControlAutomationPeer.CreatePeerForElement(boxes[1]).GetProvider<IToggleProvider>()!;
                bool? Kept() => new SettingsService(path).Current.Scenes.Single().Frames[SettingsFlyoutViewModel.MeterKey].TitleClickable;
                title.Toggle();
                Assert.Equal((false, false), (meter.TitleClickable, Kept()));
                title.Toggle();
                Assert.Equal((true, true), (meter.TitleClickable, Kept()));
                title.Toggle();
                Assert.Equal((null, null), (meter.TitleClickable, Kept()));
                Assert.Null(meter.ClickableWithoutFocus);
            }
            finally
            {
                window?.Close();
                Dispatcher.UIThread.RunJobs();
                Application.Current.Resources.MergedDictionaries.Remove(icons);
                if (Directory.Exists(folder))
                    Directory.Delete(folder, recursive: true);
            }
        });
    }

    // A scene's row: Apply now, Overwrite, positions, rename and delete, each explaining itself on hover, as Add current
    // scene, the scene's shortcut and its frames' states do. Overwrite asks once ("Overwrite?"), then keeps the frames as they
    // are now in the scene under its name; the second click of a double-click doesn't answer, for positions and Delete as for
    // Overwrite.
    [Fact]
    public void A_Scenes_Overwrite_Asks_Once_And_A_Double_Click_Only_Asks()
    {
        AvaloniaTestHost.Run(() =>
        {
            var (localization, _) = ViewTestServices.Get();
            var icons = new IconGeometries();
            Application.Current!.Resources.MergedDictionaries.Add(icons);
            var folder = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
            SettingsWindow? window = null;
            try
            {
                Directory.CreateDirectory(folder);
                var path = Path.Combine(folder, "settings.json");
                File.WriteAllText(path, """{"NextSceneId":2,"Scenes":[{"Id":1,"Name":"Farming","Frames":{"Meter":{"State":"Open"}}}]}""");
                var settingsService = new SettingsService(path);
                using var uiScale = new UiScaleService(settingsService);
                var settings = new SettingsFlyoutViewModel(localization, new LanguageService(), settingsService, new PlayerNameDisplayService(settingsService, localization), uiScale,
                    new AppUpdateService(), new ProcessForegroundWatcher(), new GlobalHotkeyService());
                window = SettingsWindow.Open(settings, SettingsTab.Scenes, uiScale);
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                var view = window.GetLogicalDescendants().OfType<SettingsFlyoutView>().Single();
                var clock = new SteppedClock();
                view.Clock = clock;
                var doubleClick = view.GetPlatformSettings()!.GetDoubleTapTime(PointerType.Mouse);

                var scene = settings.Scenes.Single();
                var row = view.GetVisualDescendants().OfType<Button>().Where(button => button.DataContext == scene && button.Parent is Grid { ColumnDefinitions.Count: 6 }).OrderBy(Grid.GetColumn).ToArray();
                Assert.Equal([localization["Scenes_ApplyTip"], localization["Scenes_OverwriteTip"], localization["Scenes_PositionsTip"], localization["Scenes_RenameTip"], localization["Scenes_DeleteTip"]], row.Select(static button => ToolTip.GetTip(button)));
                var add = view.GetVisualDescendants().OfType<Button>().Single(button => button.GetVisualDescendants().OfType<TextBlock>().Any(text => text.Text == localization["Scenes_Add"]));
                Assert.Equal(localization["Scenes_AddTip"], ToolTip.GetTip(add));
                var shortcut = view.GetVisualDescendants().OfType<Border>().Single(border => border.Classes.Contains("SettingsHotkeyRow") && border.DataContext == scene && border.IsEffectivelyVisible);
                Assert.Equal(localization["Scenes_ShortcutTip"], ToolTip.GetTip(shortcut));
                var states = view.GetVisualDescendants().OfType<ToggleButton>().Where(static toggle => toggle.Parent is StackPanel panel && panel.Classes.Contains("SceneStates")).ToArray();
                Assert.Equal(3 * SettingsFlyoutViewModel.SceneFrames.Length, states.Length);
                Assert.All(states, toggle => Assert.Equal(localization["Scenes_StateTip"], ToolTip.GetTip(toggle)));

                var (overwrite, positions, delete) = (row[1], row[2], row[4]);
                string? Shown(Button button) => button.GetVisualDescendants().OfType<TextBlock>().Single(static text => text.IsEffectivelyVisible).Text;
                bool? Kept() => new SettingsService(path).Current.Scenes.Single().Frames[SettingsFlyoutViewModel.MeterKey].TitleClickable;
                void Click(Button button)
                {
                    button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Dispatcher.UIThread.RunJobs();
                    window.UpdateLayout();
                }

                // Asked, and the second click of a double-click: still asking, nothing kept.
                Assert.Equal(localization["Scenes_Overwrite"], Shown(overwrite));
                Click(overwrite);
                clock.Advance(doubleClick - TimeSpan.FromTicks(1));
                Click(overwrite);
                Assert.Equal((localization["Scenes_OverwriteAsk"], (bool?)null), (Shown(overwrite), Kept()));

                // Answered after the double-click time: the frames as they are now (the meter's title line is clickable at
                // first), under the scene's name and id.
                clock.Advance(TimeSpan.FromTicks(1));
                Click(overwrite);
                Assert.Equal((localization["Scenes_Overwrite"], (bool?)true), (Shown(overwrite), Kept()));
                Assert.Equal(("Farming", 1), (new SettingsService(path).Current.Scenes.Single().Name, new SettingsService(path).Current.Scenes.Single().Id));

                // Positions (an icon) the same way: a double-click asks only, a later click answers.
                Click(positions);
                Click(positions);
                Assert.Equal((localization["Scenes_PositionsAsk"], true), (Shown(positions), scene.IsPositionsArmed));
                clock.Advance(doubleClick);
                Click(positions);
                Assert.False(scene.IsPositionsArmed);
                Assert.DoesNotContain(positions.GetVisualDescendants().OfType<TextBlock>(), static text => text.IsEffectivelyVisible);

                // Delete the same way: a double-click asks only, a later click deletes.
                Click(delete);
                Click(delete);
                Assert.Equal((true, false, localization["TwinLibrary_Delete"]), (scene.IsDeleteArmed, scene.IsOverwriteArmed, Shown(delete)));
                Assert.Same(scene, settings.Scenes.Single());
                clock.Advance(doubleClick);
                Click(delete);
                Assert.Empty(settings.Scenes);
                Assert.Empty(new SettingsService(path).Current.Scenes);
            }
            finally
            {
                window?.Close();
                Dispatcher.UIThread.RunJobs();
                Application.Current.Resources.MergedDictionaries.Remove(icons);
                if (Directory.Exists(folder))
                    Directory.Delete(folder, recursive: true);
            }
        });
    }

    // A clock that moves only when told to.
    private sealed class SteppedClock : TimeProvider
    {
        private long _ticks;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => _ticks;

        public void Advance(TimeSpan by) => _ticks += by.Ticks;
    }

    // The settings live as long as the app: a closed window lets go of them, its rows go, and closed windows don't pile up.
    [Fact]
    public void A_Closed_Window_Lets_Go_Of_The_Settings()
    {
        AvaloniaTestHost.Run(() =>
        {
            var (localization, _) = ViewTestServices.Get();
            var icons = new IconGeometries();
            Application.Current!.Resources.MergedDictionaries.Add(icons);
            var folder = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
            try
            {
                var settingsService = new SettingsService(Path.Combine(folder, "settings.json"));
                using var uiScale = new UiScaleService(settingsService);
                var settings = new SettingsFlyoutViewModel(localization, new LanguageService(), settingsService, new PlayerNameDisplayService(settingsService, localization), uiScale,
                    new AppUpdateService(), new ProcessForegroundWatcher(), new GlobalHotkeyService());

                WeakReference[] closed = [OpenAndClose(settings, uiScale), OpenAndClose(settings, uiScale), OpenAndClose(settings, uiScale)];
                for (var i = 0; i < 3; i++)
                {
                    Dispatcher.UIThread.RunJobs();
                    GC.Collect();
                    GC.WaitForPendingFinalizers();
                }

                // Avalonia may hold on to the last one closed for a while (here until the next window), not to more.
                Assert.True(closed.Count(static window => window.IsAlive) <= 1);
            }
            finally
            {
                Application.Current.Resources.MergedDictionaries.Remove(icons);
                if (Directory.Exists(folder))
                    Directory.Delete(folder, recursive: true);
            }
        });
    }

    // A hotkey row still waiting for keys when the window closes stops waiting (while one waits, the hotkeys don't work):
    // its focus goes before the window lets go of the settings.
    [Fact]
    public void Closing_The_Window_Ends_A_Hotkey_Capture()
    {
        AvaloniaTestHost.Run(() =>
        {
            var (localization, _) = ViewTestServices.Get();
            var icons = new IconGeometries();
            Application.Current!.Resources.MergedDictionaries.Add(icons);
            var folder = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
            try
            {
                var settingsService = new SettingsService(Path.Combine(folder, "settings.json"));
                using var uiScale = new UiScaleService(settingsService);
                var settings = new SettingsFlyoutViewModel(localization, new LanguageService(), settingsService, new PlayerNameDisplayService(settingsService, localization), uiScale,
                    new AppUpdateService(), new ProcessForegroundWatcher(), new GlobalHotkeyService());
                var window = SettingsWindow.Open(settings, SettingsTab.Shortcuts, uiScale);
                Dispatcher.UIThread.RunJobs();
                var row = window.GetLogicalDescendants().OfType<Border>().Single(static row => row.Tag is GlobalHotkeyAction.MinimizeAllFrames);
                Assert.True(row.Focus());
                settings.BeginCaptureHotkey(GlobalHotkeyAction.MinimizeAllFrames);

                window.Close();
                Dispatcher.UIThread.RunJobs();

                Assert.Null(settings.CapturingHotkeyAction);
            }
            finally
            {
                Application.Current.Resources.MergedDictionaries.Remove(icons);
                if (Directory.Exists(folder))
                    Directory.Delete(folder, recursive: true);
            }
        });
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference OpenAndClose(SettingsFlyoutViewModel settings, UiScaleService uiScale)
    {
        var window = SettingsWindow.Open(settings, SettingsTab.GroupFrame, uiScale);
        Dispatcher.UIThread.RunJobs();
        var view = window.GetLogicalDescendants().OfType<SettingsFlyoutView>().Single();
        var rows = view.FindControl<Menu>("GroupFrameMenu")!;
        Assert.NotEmpty(rows.Items);
        // UiScaleService's Closed handler puts the view back into the window: the view must not get the settings again
        // during the close (it would rebuild its rows and listen again), whichever Closed handler clears them.
        object? regained = null;
        view.DataContextChanged += (_, _) => regained ??= view.DataContext;

        window.Close();
        Dispatcher.UIThread.RunJobs();
        Assert.Null(regained);
        Assert.Null(window.DataContext);
        Assert.Empty(rows.Items);
        return new WeakReference(window);
    }

    // A language change while the window is open: its rows, the language row, the hotkeys' "None" and the grip's word in
    // Visible rows (a grip height set, its tab not shown) in the new language.
    [Fact]
    public void An_Open_Window_Follows_A_Language_Change()
    {
        AvaloniaTestHost.Run(() =>
        {
            ViewTestServices.Get();
            var icons = new IconGeometries();
            Application.Current!.Resources.MergedDictionaries.Add(icons);
            var folder = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
            // The language service sets this thread's UI culture and the process default: both go back afterwards.
            var culture = (CultureInfo.CurrentUICulture, CultureInfo.DefaultThreadCurrentUICulture);
            var language = new LanguageService();
            language.SetLanguage(LanguageService.English);
            using var localization = new LocalizationService(language);
            SettingsWindow? window = null;
            try
            {
                var settingsService = new SettingsService(Path.Combine(folder, "settings.json"));
                using var uiScale = new UiScaleService(settingsService);
                var settings = new SettingsFlyoutViewModel(localization, language, settingsService, new PlayerNameDisplayService(settingsService, localization), uiScale,
                    new AppUpdateService(), new ProcessForegroundWatcher(), new GlobalHotkeyService());
                settings.MeterMaxHeight = 420;
                window = SettingsWindow.Open(settings, SettingsTab.General, uiScale);
                Dispatcher.UIThread.RunJobs();
                var view = window.GetLogicalDescendants().OfType<SettingsFlyoutView>().Single();
                var languages = view.FindControl<MenuItem>("LanguageMenuItem")!;
                // Visible rows is built once the DPS meter tab first shows; back on General the switch comes with it hidden.
                settings.Tab = SettingsTab.Meter;
                Dispatcher.UIThread.RunJobs();
                var visibleRows = view.FindControl<MenuItem>("VisibleRowsMenuItem")!;
                Assert.Equal("Grip", Header(visibleRows)[1]);
                settings.Tab = SettingsTab.General;
                Dispatcher.UIThread.RunJobs();
                var dummies = view.FindControl<Menu>("TrainingDummyMenu")!;
                var minimizeAll = view.GetLogicalDescendants().OfType<Border>().Single(static row => row.Tag is GlobalHotkeyAction.MinimizeAllFrames)
                    .GetLogicalDescendants().OfType<TextBlock>().Single(static text => text.Classes.Contains("SettingsRowValue"));
                var (pull, none) = (Header(dummies.Items[0])[0], minimizeAll.Text);
                var auras = view.FindControl<Menu>("GroupFrameAuraMenu")!;
                Assert.Equal(8, auras.Items.Count);
                var deaths = view.FindControl<Menu>("MeterDeathsMenu")!;
                Assert.Single(deaths.Items);
                var party = view.FindControl<Menu>("MeterPartyMenu")!;
                Assert.Equal(3, party.Items.Count);
                // The solo meter's two rows (build 144), its columns' submenu with all 30.
                var solo = view.FindControl<Menu>("MeterSoloMenu")!;
                Assert.Equal((2, 30), (solo.Items.Count, ((MenuItem)solo.Items[0]!).Items.Count));
                // A feature's switch (build 138): one row, made anew in German.
                var feature = view.FindControl<Menu>("FeatureMenu")!;
                Assert.Single(feature.Items);
                // The player history's and the player recap's rows, in the Visuals tab and in their own tab (build 133): size,
                // opacity and where they take clicks each; the recap's switch on its own; in their tab, above the recap's size,
                // whom it lists (build 136).
                var history = new[] { "VisualsPlayerRecapMenu", "VisualsPlayerHistoryMenu", "PlayerHistoryMenu", "PlayerRecapEnableMenu", "PlayerRecapMenu" }
                    .Select(name => view.FindControl<Menu>(name)!).ToArray();
                Assert.Equal([4, 4, 4, 1, 6], history.Select(static menu => menu.Items.Count));

                languages.Items.Cast<MenuItem>().Single(static option => option.Tag is LanguageService.German).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Dispatcher.UIThread.RunJobs();

                Assert.Equal(LanguageService.German, language.CurrentLanguage);
                // The group frame's "Buffs and debuffs" rows, the meter's "Deaths beside the name" and its party rows are built
                // anew in German, not added a second time.
                Assert.Equal(8, auras.Items.Count);
                Assert.Equal(localization["Settings_GroupFrame_ItemBuffs"], Header(auras.Items[4])[0]);
                Assert.Equal(localization["Settings_GroupFrame_LearnDebuffs"], Header(Assert.Single(view.FindControl<Menu>("GeneralDebuffsMenu")!.Items))[0]);
                Assert.Equal(localization["Settings_MeterDeaths"], Header(Assert.Single(deaths.Items))[0]);
                Assert.Equal(3, party.Items.Count);
                Assert.Equal(localization["Settings_MeterPartyNumbers"], Header(party.Items[0])[0]);
                Assert.Equal((2, 30), (solo.Items.Count, ((MenuItem)solo.Items[0]!).Items.Count));
                Assert.Equal(localization["Settings_SoloMeterColumns"], Header(solo.Items[0])[0]);
                Assert.Single(feature.Items);
                // The history's and the recap's rows too (the Visuals tab's were added a second time until build 133).
                Assert.Equal([4, 4, 4, 1, 6], history.Select(static menu => menu.Items.Count));
                Assert.All(history.Where(static menu => menu.Items.Count >= 4), menu => Assert.Equal(localization["Settings_TitleClickable"], Header(menu.Items[^1])[0]));
                Assert.Equal([localization["Settings_PlayerRecapForce"], localization["Settings_PlayerRecapJoinRequests"]],
                    history[^1].Items.Take(2).Select(static row => Header(row)[0]));
                Assert.NotEqual(pull, Header(dummies.Items[0])[0]);
                Assert.Equal(localization["Settings_DummyPull"], Header(dummies.Items[0])[0]);
                Assert.NotEqual(none, minimizeAll.Text);
                Assert.Equal(localization["Settings_Hotkey_None"], minimizeAll.Text);
                Assert.Equal([localization["Settings_Language"], "Deutsch"], Header(languages));
                Assert.Equal([localization["Settings_VisibleRows"], "Ziehpunkt"], Header(visibleRows));
                Assert.Equal([LanguageService.German], languages.Items.Cast<MenuItem>().Where(static option => option.Icon is not null).Select(static option => option.Tag));
            }
            finally
            {
                window?.Close();
                Dispatcher.UIThread.RunJobs();
                (CultureInfo.CurrentUICulture, CultureInfo.DefaultThreadCurrentUICulture) = culture;
                Application.Current.Resources.MergedDictionaries.Remove(icons);
                if (Directory.Exists(folder))
                    Directory.Delete(folder, recursive: true);
            }
        });
    }

    // A row's label and value.
    private static string?[] Header(object? row) => [.. ((Grid)((MenuItem)row!).Header!).Children.OfType<TextBlock>().Select(static text => text.Text)];

    // The tick of a choice moves with it, and a refresh leaves it where it is (no new one each time).
    [Fact]
    public void A_Choice_Keeps_Its_Tick_Until_It_Changes()
    {
        AvaloniaTestHost.Run(() =>
        {
            var icons = new IconGeometries();
            Application.Current!.Resources.MergedDictionaries.Add(icons);
            try
            {
                var row = new MenuItem();
                SettingsFlyoutView.RebuildTaggedMenuItems(row, [5, 10], static minutes => $"{minutes}", static minutes => minutes, static minutes => minutes == 5, static (_, _) => { });
                var (five, ten) = ((MenuItem)row.Items[0]!, (MenuItem)row.Items[1]!);
                var tick = five.Icon;
                Assert.NotNull(tick);

                SettingsFlyoutView.RefreshTaggedMenuCheckmarks<int>(row, static minutes => minutes == 5);
                Assert.Same(tick, five.Icon);
                Assert.Null(ten.Icon);

                SettingsFlyoutView.RefreshTaggedMenuCheckmarks<int>(row, static minutes => minutes == 10);
                Assert.Null(five.Icon);
                Assert.NotNull(ten.Icon);
            }
            finally
            {
                Application.Current.Resources.MergedDictionaries.Remove(icons);
            }
        });
    }
}
