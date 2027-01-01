using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Cloris.Aion2Flow.Assets.Icons;
using Cloris.Aion2Flow.Controls;
using Cloris.Aion2Flow.Localization;
using Cloris.Aion2Flow.Presentation;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Hotkeys;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.ViewModels;
using Cloris.Aion2Flow.Views;

namespace Cloris.Aion2Flow.Tests.App;

// The overlay's font and its size (build 166). Verdana is on every Windows, and wider than Segoe UI.
[Collection(AvaloniaTestCollection.Name)]
public sealed class AppFontTests
{
    private const string Wide = "Verdana";

    // As in the app, where it comes before any window: a text made before AppFont's first use wouldn't follow.
    public AppFontTests() => AvaloniaTestHost.Run(static () => AppFont.Choose(null, 100));

    [Fact]
    public void A_Chosen_Font_Is_That_Of_Every_Text_In_An_Open_Window_Until_It_Goes_Again()
    {
        AvaloniaTestHost.Run(() =>
        {
            var own = new TextBlock { Text = "Own 1234567890", FontFamily = new FontFamily("Segoe UI"), FontSize = 20, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left };
            var inherited = new TextBlock { Text = "Inherited" };
            var button = new Button { Content = "Button", FontSize = 15 };
            var number = new NumericBlock { Value = 1234567, FontSize = 13 };
            // A pop-up goes with its window, also one that's open already (the ping and FPS graphs).
            var inPopup = new TextBlock { Text = "In a pop-up", FontSize = 14 };
            var popup = new Popup { Child = inPopup };
            var panel = new StackPanel { Children = { own, inherited, button, number, popup } };
            TextElement.SetFontSize(panel, 10);
            var window = new Window { Width = 300, Height = 200, ShowActivated = false, Content = panel };
            window.Styles.Add(AppFont.CreateTopLevelStyle());
            try
            {
                window.Show();
                popup.IsOpen = true;
                Dispatcher.UIThread.RunJobs();
                var label = button.GetVisualDescendants().OfType<TextBlock>().Single();
                (string, double)[] Texts() =>
                [
                    (own.FontFamily.Name, own.FontSize), (inherited.FontFamily.Name, inherited.FontSize), (label.FontFamily.Name, label.FontSize), (number.FontFamily.Name, number.FontSize),
                    (inPopup.FontFamily.Name, inPopup.FontSize)
                ];
                var before = Texts();
                var width = own.DesiredSize.Width;
                Assert.Equal(("Segoe UI", 20d), before[0]);
                Assert.Equal([20d, 10d, 15d, 13d, 14d], before.Select(static text => text.Item2));

                AppFont.Choose(Wide, 100);
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                var factor = AppFont.Current!.Size;
                Assert.InRange(factor, 0.7, 0.95);
                // Each size once, whether it's the text's own or comes from further up.
                Assert.All(before.Zip(Texts()), pair => Assert.Equal((Wide, pair.First.Item2 * factor), (pair.Second.Item1, pair.Second.Item2)));
                // No text needs more room.
                Assert.InRange(own.DesiredSize.Width, width * 0.8, width + 1);
                var later = new TextBlock { Text = "Later", FontSize = 20 };
                panel.Children.Add(later);
                Assert.Equal((Wide, 20 * factor), (later.FontFamily.Name, later.FontSize));

                // One that isn't installed, and one without letters, are the overlay's own.
                foreach (var name in (string?[])["No such font", "Wingdings", "fonts:x#y", "", null])
                {
                    AppFont.Choose(Wide, 100);
                    AppFont.Choose(name, 100);
                    Dispatcher.UIThread.RunJobs();
                    Assert.Null(AppFont.Current);
                    Assert.Equal(before, Texts());
                }
            }
            finally
            {
                AppFont.Choose(null, 100);
                window.Close();
                Dispatcher.UIThread.RunJobs();
            }
        });
    }

    [Fact]
    public void The_Font_Size_Shrinks_The_Texts_And_The_Boxes_Made_For_Them()
    {
        AvaloniaTestHost.Run(() =>
        {
            // A row of a frame: a picture, a name, two columns of numbers; and a box with a picture 20 wide in it.
            var name = new TextBlock { Text = "Name", FontSize = 15 };
            var row = new Grid { MinHeight = 30, Children = { new Border { Width = 18, Height = 18 }, name } };
            AppFont.SetFits(row, 0);
            AppFont.SetColumns(row, "20!,*,70,2*,Auto");
            var box = new Border { Width = 120, MaxHeight = 40 };
            AppFont.SetFits(box, 20);
            // Rows and icons of the lists.
            var list = new AnimatedItemsView { ItemHeight = 36 };
            AppFont.SetFits(list, 0);
            var icon = new PcDisplay { IconSize = 20 };
            AppFont.SetFits(icon, 0);
            var plain = new Border { Width = 120, Height = 30 };
            // A time keeps its widest width within a fight, but not that of another text size; 40 px of the meter's width are gaps.
            var time = new DurationBlock { Duration = TimeSpan.FromSeconds(83), HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left };
            var (meter, timeWidth) = (new CombatantColumnLayoutViewModel(new UiFrameBatchService()), 0d);
            var window = new Window { Width = 400, Height = 200, ShowActivated = false, Content = new StackPanel { Children = { row, box, plain, list, icon, time } } };
            window.Styles.Add(AppFont.CreateTopLevelStyle());
            try
            {
                window.Show();
                Dispatcher.UIThread.RunJobs();
                string Columns() => string.Join(',', row.ColumnDefinitions.Select(static column => column.Width));
                void Check(double size, string columns)
                {
                    Dispatcher.UIThread.RunJobs();
                    window.UpdateLayout();
                    Assert.Equal(15 * size, name.FontSize, 6);
                    Assert.Equal((30 * size, 20 + 100 * size, 20 + 20 * size), (row.MinHeight, box.Width, box.MaxHeight));
                    Assert.Equal((Math.Ceiling(36 * size), 20 * size), (list.ItemHeight, icon.IconSize));
                    Assert.Equal((120, 30), (plain.Width, plain.Height));
                    Assert.Equal(columns, Columns());
                    meter.GripWidth = 0;
                    Assert.Equal(40 + 294 * size, meter.OverlayWidth, 6);
                    if (size == 1)
                        timeWidth = time.DesiredSize.Width;
                    Assert.InRange(time.DesiredSize.Width, timeWidth * size - 2, timeWidth * size + 2);
                }

                Check(1, "20,1*,70,2*,Auto");
                AppFont.Choose(null, 80);
                Check(0.8, "20,1*,56,2*,Auto");
                // For code and the grips: there and back, and 0 stays 0 (automatic).
                Assert.Equal((84d, 100d, 20d, 0d), (AppFont.Fitted(100, 20), AppFont.Unfitted(84, 20), AppFont.Fitted(20, 20), AppFont.Fitted(0)));
                // Never lower than what's in it: the picture.
                AppFont.Choose(null, 50);
                Check(0.5, "20,1*,35,2*,Auto");
                Assert.Equal(18, row.Bounds.Height, 1d);
                // A size set meanwhile follows too.
                box.Width = 220;
                Assert.Equal(120, box.Width);
                box.Width = 120;
                AppFont.Choose(null, 100);
                Check(1, "20,1*,70,2*,Auto");
                Assert.Null(AppFont.Current);
            }
            finally
            {
                AppFont.Choose(null, 100);
                window.Close();
                Dispatcher.UIThread.RunJobs();
            }
        });
    }

    [Fact]
    public void Texts_The_Controls_Draw_Themselves_Have_It_Too()
    {
        AvaloniaTestHost.Run(() =>
        {
            try
            {
                var width = AppFont.Text("1234567890", 20, null).Width;
                AppFont.Choose(Wide, 100);
                Assert.InRange(AppFont.Text("1234567890", 20, null).Width, width * 0.95, width + 0.1);
                Assert.True(new FormattedText("1234567890", System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(Wide), 20, null).Width > width * 1.1);
            }
            finally
            {
                AppFont.Choose(null, 100);
            }
        });
    }

    [Fact]
    public void The_Search_Finds_A_Font_By_Any_Part_Of_Its_Name()
    {
        string[] fonts = ["Segoe UI", "Arial", "Comic Sans MS", "Lucida Console", "Lucida Sans", "MS Gothic", "Yu Gothic UI"];
        string[] Find(string? typed) => SettingsFlyoutViewModel.FindFonts(fonts, typed);
        Assert.Equal(fonts, Find(null));
        Assert.Equal(fonts, Find("  "));
        Assert.Equal(["Lucida Console", "Lucida Sans"], Find(" luc "));
        // Parts of several words, each after the one before ("Lucida" itself has a c); a name without its spaces; and those that start with it first.
        Assert.Equal(["Lucida Console"], Find("luc con"));
        Assert.Equal(["Lucida Console"], Find("Lucida c"));
        Assert.Equal(["Yu Gothic UI"], Find("yugothicui"));
        Assert.Equal(["MS Gothic", "Comic Sans MS"], Find("ms"));
        Assert.Empty(Find("zzz"));
    }

    [Fact]
    public void A_Fonts_Name_Is_Drawn_In_That_Font_Whatever_The_Chosen_One()
    {
        AvaloniaTestHost.Run(() =>
        {
            static double Width(string family) =>
                new FormattedText(Wide, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(family), 15, null).Width;
            Assert.True(Width(Wide) > Width("Segoe UI") + 4);
            Assert.Equal(Width(Wide), AppFont.Outline(Wide, 15)!.Bounds.Right, 1.5d);
            // A name the font has no letters for, as a font that isn't there: the list shows it as a plain text.
            Assert.Null(AppFont.Outline("\uE123\uE124", 15));
        });
    }

    [Fact]
    public void The_Visuals_Tab_Finds_The_Installed_Fonts_And_Keeps_The_One_Picked()
    {
        AvaloniaTestHost.Run(() =>
        {
            var (localization, _) = ViewTestServices.Get();
            var icons = new IconGeometries();
            Application.Current!.Resources.MergedDictionaries.Add(icons);
            var folder = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
            var file = Path.Combine(folder, "settings.json");
            SettingsWindow? window = null;
            try
            {
                var settingsService = new SettingsService(file);
                using var uiScale = new UiScaleService(settingsService);
                SettingsFlyoutViewModel Settings(SettingsService service) => new(localization, new LanguageService(), service, new PlayerNameDisplayService(service, localization), uiScale,
                    new AppUpdateService(), new ProcessForegroundWatcher(), new GlobalHotkeyService());
                var settings = Settings(settingsService);
                SmoothScrollBehavior.Initialize();
                window = SettingsWindow.Open(settings, SettingsTab.Visuals, uiScale);
                window.Styles.Add(AppFont.CreateTopLevelStyle());
                Dispatcher.UIThread.RunJobs();
                var view = window.GetLogicalDescendants().OfType<SettingsFlyoutView>().Single();
                var (now, box, popup) = (view.FindControl<TextBlock>("FontNowText")!, view.FindControl<TextBox>("FontSearchBox")!, view.FindControl<Popup>("FontPopup")!);
                var (list, none) = (view.FindControl<ListBox>("FontList")!, view.FindControl<TextBlock>("NoFontText")!);
                var time = 10_000ul;
                string[] Listed() => [.. list.Items.Cast<string>()];
                ListBoxItem Row(string font)
                {
                    Dispatcher.UIThread.RunJobs();
                    return list.GetVisualDescendants().OfType<ListBoxItem>().Single(row => row.Content as string == font);
                }

                void Tap(Control target)
                {
                    target.RaiseEvent(new TappedEventArgs(InputElement.TappedEvent, new PointerEventArgs(InputElement.PointerMovedEvent, target,
                        new Pointer(Pointer.GetNextFreeId(), PointerType.Mouse, true), window, default, time, new PointerPointProperties(), KeyModifiers.None)));
                    Dispatcher.UIThread.RunJobs();
                }

                void Press(Key key)
                {
                    box.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = key });
                    Dispatcher.UIThread.RunJobs();
                }

                // What's found is there at once, for Enter right behind a letter.
                void Type(string text) => box.Text = text;

                // The row picked out.
                bool InSight() => list.ContainerFromIndex(list.SelectedIndex)?.TranslatePoint(default, list) is { Y: var y } && y > -1 && y < list.Bounds.Height - 20;

                Assert.True(box.IsEffectivelyVisible);
                Assert.Equal(localization["Settings_FontTip"], ToolTip.GetTip(box));
                Assert.Equal(("Segoe UI", false), (now.Text, popup.IsOpen));

                // A click into the box lists all of them, the one in use picked out.
                Tap(box);
                var fonts = Listed();
                Assert.True(popup.IsOpen);
                Assert.Equal(("Segoe UI", "Segoe UI", false), (fonts[0], list.SelectedItem, none.IsVisible));
                Assert.Contains("Arial", fonts);
                Assert.Equal(fonts.Length, fonts.Distinct().Count());
                Assert.DoesNotContain("Wingdings", fonts);
                // Only the rows in sight are made, each drawing its name.
                var rows = list.GetVisualDescendants().OfType<FontName>().ToArray();
                Assert.InRange(rows.Length, 1, 20);
                Assert.Equal(fonts[0], rows[0].Font);

                // What's typed, and Enter for the first it finds: kept, and the list stays open.
                Type("verd");
                Assert.Equal((Wide, Wide), (Listed()[0], list.SelectedItem));
                Assert.Null(settings.Font);
                Press(Key.Enter);
                Assert.Equal((Wide, Wide, true), (settings.Font, now.Text, popup.IsOpen));
                Assert.Equal((Wide, Wide), (view.FontFamily.Name, now.FontFamily.Name));
                Assert.Equal(Wide, new SettingsService(file).Current.Font);

                // Closed it's empty again, and the arrow opens it at the font in use; the arrows go through the list and change nothing yet.
                Press(Key.Escape);
                Assert.Equal((false, true), (popup.IsOpen, string.IsNullOrEmpty(box.Text)));
                Press(Key.Down);
                Assert.Equal((true, Wide), (popup.IsOpen, list.SelectedItem));
                Press(Key.Up);
                Assert.Equal((fonts[Array.IndexOf(fonts, Wide) - 1], Wide), (list.SelectedItem, settings.Font));

                // Nothing found: said so, and the keys take nothing.
                Type("no such font");
                Press(Key.Down);
                Press(Key.Enter);
                Assert.Equal((0, true, Wide), (list.ItemCount, none.IsVisible, settings.Font));

                // A click on a row takes it: here the overlay's own font back. Not one on the list beside the rows.
                Type("segoe ui");
                Tap(list);
                Assert.Equal(Wide, settings.Font);
                Tap(Row("Segoe UI"));
                Assert.Equal((null, "Segoe UI", true), (settings.Font, now.Text, popup.IsOpen));
                Assert.Null(AppFont.Current);
                Assert.Null(new SettingsService(file).Current.Font);
                // The second click of a double-click is on another row, as the list moves with the font: it takes none, and the font's own row stays picked out.
                list.SelectedIndex = list.ItemCount - 1;
                Tap(Row(Listed()[^1]));
                Assert.Equal((null, "Segoe UI"), (settings.Font, list.SelectedItem));
                Type("console");
                time += 5_000;
                Tap(Row("Lucida Console"));
                Assert.Equal("Lucida Console", settings.Font);
                // The list stays below its box, also where a column beside them gets another width: here by hand, as no font does that in Chinese. Enter takes the
                // same font again, which only places the list.
                view.FindControl<StackPanel>("SettingsTabsPanel")!.MinWidth = 200;
                Press(Key.Enter);
                Assert.InRange(list.PointToScreen(default).X - box.PointToScreen(default).X, 0, 3);
                // The wheel leaves the page behind them where it is.
                var page = box.FindAncestorOfType<ScrollViewer>()!;
                foreach (var target in (Control[])[box, list])
                {
                    target.RaiseEvent(new PointerWheelEventArgs(target, new Pointer(Pointer.GetNextFreeId(), PointerType.Mouse, true), window, default, 0,
                        new PointerPointProperties(), KeyModifiers.None, new Vector(0, -1)));
                    SmoothScrollBehavior.AdvanceAnimation(page, TimeSpan.Zero);
                    SmoothScrollBehavior.AdvanceAnimation(page, TimeSpan.FromMilliseconds(75));
                }

                Assert.Equal(0, page.Offset.Y);
                // The row picked out is in sight however often the list opens, and once one types after scrolling by hand.
                for (var n = 0; n < 3; n++)
                {
                    Press(Key.Escape);
                    Press(Key.Down);
                    Assert.Equal(("Lucida Console", true), (list.SelectedItem, InSight()));
                }

                settings.SelectedFont = "Segoe UI";
                Press(Key.Escape);
                Press(Key.Down);
                list.GetVisualDescendants().OfType<ScrollViewer>().First().Offset = new Vector(0, 1_000);
                Type("e");
                Assert.True(InSight());
                Press(Key.Escape);

                // The size: saved, and in the open window.
                Assert.Equal(100, settings.FontSizePercent);
                var size = view.FontSize;
                settings.FontSizePercent = 80;
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(size * 0.8, view.FontSize, 6);
                Assert.Equal(80, new SettingsService(file).Current.FontSizePercent);
                settingsService.Update(static s => s.FontSizePercent = 20);
                Assert.Equal(50, settingsService.Current.FontSizePercent);

                // One that's gone from Windows shows as the overlay's own, and stays in the settings for when it's back.
                settingsService.Update(static s => s.Font = "No such font");
                var gone = Settings(new SettingsService(file));
                Assert.Equal(("Segoe UI", "No such font"), (gone.SelectedFont, gone.Font));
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
}
