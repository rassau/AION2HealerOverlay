using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Cloris.Aion2Flow.Assets.Icons;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Hotkeys;
using Cloris.Aion2Flow.Services.Overlay;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.Tests.Support;
using Cloris.Aion2Flow.ViewModels;
using Cloris.Aion2Flow.Views;
using CommunityToolkit.Mvvm.DependencyInjection;

namespace Cloris.Aion2Flow.Tests.App;

// The bosses' attacks on the settings page of the frame "Next mechanic" (build 156, BossAttacksView), in the settings window,
// with the store the app's services have. BossAttacksTests has what's in the list.
[Collection(AvaloniaTestCollection.Name)]
public sealed class BossAttacksWindowTests
{
    private const string Ludra = "Eternal Ludra", Dungeon = "Abyssal Forge: Ludra";
    private const int LudraCode = 2_300_290, Stomp = 1_803_140, HelpersStomp = 1_803_310;

    // Below the frame's other settings, closed at first: a dungeon opened shows its bosses, a boss opened his attacks, each
    // fully inside the page and with a hover text. A tick counts at once; the pencil opens a card to type a name on, kept
    // with Enter, dropped with Esc, and left alone by an attack that's new meanwhile. A file asks whether its ticks come in
    // too, on a card as wide as its answers, says afterwards that it's in and can be taken back then, and says when it's no file
    // for this. Closed, the page follows the store no more; the frame off, the list is greyed as its other settings.
    [Fact]
    public void The_Bosses_Attacks_Stand_Below_The_Frames_Settings()
    {
        AvaloniaTestHost.Run(() =>
        {
            var (localization, _) = ViewTestServices.Get();
            var icons = new IconGeometries();
            Application.Current!.Resources.MergedDictionaries.Add(icons);
            var folder = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
            SettingsWindow? window = null;
            List<Button> buttons = [];
            List<TextBox> boxes = [];
            List<string?> texts = [];
            var mechanics = Ioc.Default.GetRequiredService<BossMechanics>();
            var restore = mechanics.Import(new BossAttacksFile(), ticks: false);
            try
            {
                // Without the scroll bars' own.
                using var loadedButtons = Control.LoadedEvent.AddClassHandler<Button>((button, _) => { if (button is not RepeatButton) buttons.Add(button); });
                using var loadedBoxes = Control.LoadedEvent.AddClassHandler<TextBox>((box, _) => boxes.Add(box));
                using var loadedTexts = Control.LoadedEvent.AddClassHandler<TextBlock>((text, _) => texts.Add(text.Text));
                var settingsService = new SettingsService(Path.Combine(folder, "settings.json"));
                using var uiScale = new UiScaleService(settingsService);
                var settings = new SettingsFlyoutViewModel(localization, new LanguageService(), settingsService, new PlayerNameDisplayService(settingsService, localization), uiScale,
                    new AppUpdateService(), new ProcessForegroundWatcher(), new GlobalHotkeyService()) { NextMechanicEnabled = true };
                window = SettingsWindow.Open(settings, SettingsTab.General, uiScale);
                Settle();
                var page = window.GetLogicalDescendants().OfType<SettingsFlyoutView>().Single();
                Assert.Null(page.FindControl<ContentControl>("BossAttacksHost")!.Content);
                settings.Tab = SettingsTab.NextMechanic;
                Settle();
                var view = Assert.IsType<BossAttacksView>(page.FindControl<ContentControl>("BossAttacksHost")!.Content);
                var list = Assert.IsType<BossAttacksViewModel>(view.DataContext);
                Assert.True(Top(view) >= Top(page.FindControl<Menu>("NextMechanicVisualsMenu")!), "above the frame's Visuals");
                Assert.DoesNotContain(view.GetVisualDescendants().OfType<CheckBox>(), static box => box.IsEffectivelyVisible);

                var place = list.Kinds.SelectMany(static kind => kind.Places).Single(static place => place.Name == Dungeon);
                var boss = place.Bosses.Single(static boss => boss.Name == Ludra);
                Head(Dungeon).IsChecked = true;
                Settle();
                Assert.True(place.IsExpanded);
                Head(Ludra).IsChecked = true;
                Settle();
                Assert.True(boss.IsExpanded);
                var rows = view.GetVisualDescendants().OfType<CheckBox>().Where(static box => box.IsEffectivelyVisible).ToArray();
                Assert.Equal(boss.Rows, rows.Select(static box => (BossAttackRow)box.DataContext!));
                var scroll = page.FindControl<ScrollViewer>("PageScroll")!;
                foreach (var control in view.GetVisualDescendants().OfType<Control>().Where(static control => control.TemplatedParent is null && control is Button && control.IsEffectivelyVisible))
                {
                    Assert.True(ToolTip.GetTip(control) is string { Length: > 0 }, $"{control.Name ?? control.GetType().Name} has no hover text");
                    Assert.True(control.TranslatePoint(new Point(control.Bounds.Width, 0), scroll)!.Value.X <= scroll.Viewport.Width + 0.5, $"{control.GetType().Name} {control.DataContext} is cut off");
                }

                var stomp = boss.Rows.Single(static row => row.Keys[0] == Stomp);
                var box = rows.Single(box => box.DataContext == stomp);
                Assert.True(box.IsChecked);
                box.IsChecked = false;
                Assert.False(mechanics.IsShown(Stomp));
                mechanics.Show(stomp.Keys, null);
                Assert.True(box.IsChecked);

                var first = stomp.Name;
                Type("Hop!", Key.Enter);
                Assert.Equal(("Hop!", "Hop!"), (mechanics.Name(Stomp), box.GetVisualDescendants().OfType<TextBlock>().First().Text));
                Type("Skip!", Key.Escape);
                Assert.Equal("Hop!", mechanics.Name(Stomp));
                Type("", Key.Enter);
                Assert.Equal(first, mechanics.Name(Stomp));

                var file = new BossAttacksFile { Bosses = [new BossAttacksFile.Boss { Code = LudraCode, Attacks = [new BossAttacksFile.Attack { Id = Stomp, Name = "Jump", Show = false }] }] };
                Import(file, "RotationExplorer_Cancel");
                Assert.Equal((first, true), (mechanics.Name(Stomp), mechanics.IsShown(Stomp)));
                Import(file, "BossAttacks_ImportNames", "BossAttacks_ImportUndo");
                Assert.Equal((first, true), (mechanics.Name(Stomp), mechanics.IsShown(Stomp)));
                Import(file, "BossAttacks_ImportNames", "Action_Close");
                Assert.Equal(("Jump", "Jump", true), (mechanics.Name(Stomp), mechanics.Name(HelpersStomp), mechanics.IsShown(Stomp)));
                Import(file, "BossAttacks_ImportAll", "Action_Close");
                Assert.Equal((false, false), (mechanics.IsShown(Stomp), mechanics.IsShown(HelpersStomp)));
                Assert.True(view.ImportFile(null).IsCompletedSuccessfully);
                Settle();
                Assert.Contains(localization["BossAttacks_ImportRefused"], texts);

                buttons.Clear();
                var wide = new string('W', 15);
                var asked = CardFlyout.Ask(view.FindControl<Button>("ImportButton")!, "?", wide, wide, wide);
                Settle();
                var card = buttons[0].FindAncestorOfType<Border>()!;
                Assert.All(buttons, button => Assert.True(button.TranslatePoint(new Point(button.Bounds.Width, 0), card)!.Value.X <= card.Bounds.Width - card.Padding.Right + 0.5, "an answer is cut off"));
                buttons[2].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.Equal(2, asked.Result);

                boxes.Clear();
                Pencil().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Settle();
                var typing = Assert.Single(boxes);
                typing.Text = "Half";
                mechanics.Meet(LudraCode, map: 0, 1_991_001, castTime: 0);
                Settle();
                Assert.Equal((true, "Half", "Jump"), (typing.IsEffectivelyVisible && typing.IsAttachedToVisualTree(), typing.Text, mechanics.Name(Stomp)));
                typing.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });
                Settle();
                Assert.Equal("Half", mechanics.Name(Stomp));
                var rowsNow = list.Kinds.SelectMany(static kind => kind.Places).SelectMany(static place => place.Bosses).Single(static boss => boss.Name == Ludra).Rows;
                Assert.Equal(boss.Rows.Count + 1, rowsNow.Count);
                stomp = rowsNow.Single(static row => row.Keys[0] == Stomp);

                settings.NextMechanicEnabled = false;
                Settle();
                Assert.False(view.IsEffectivelyEnabled);
                window.Close();
                Settle();
                List<string?> told = [];
                stomp.PropertyChanged += (_, e) => told.Add(e.PropertyName);
                mechanics.Show(stomp.Keys, null);
                Assert.Empty(told);

                ToggleButton Head(string name) => view.GetVisualDescendants().OfType<Expander>().Where(static expander => expander.IsEffectivelyVisible)
                    .Single(expander => expander.DataContext is BossAttacksPlace place && place.Name == name || expander.DataContext is BossAttacksBoss boss && boss.Name == name)
                    .GetVisualDescendants().OfType<ToggleButton>().First();

                Button Pencil() => view.GetVisualDescendants().OfType<Button>().Single(button => button.DataContext == stomp && button is not CheckBox);

                double Top(Control control) => control.TranslatePoint(default, page)!.Value.Y;

                void Type(string name, Key key)
                {
                    boxes.Clear();
                    Pencil().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Settle();
                    var typed = Assert.Single(boxes);
                    Assert.Equal((stomp.Name, BossMechanics.MaxNameLength), (typed.Text, typed.MaxLength));
                    typed.Text = name;
                    typed.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = key });
                    Settle();
                }

                void Import(BossAttacksFile file, string answer, string? then = null)
                {
                    buttons.Clear();
                    texts.Clear();
                    var import = view.ImportFile(file);
                    Settle();
                    Assert.Contains(string.Format(localization["BossAttacks_ImportAsk"], Ludra), texts);
                    Press(answer);
                    if (then is not null)
                    {
                        Wait(() => texts.Contains(localization["BossAttacks_Imported"]));
                        Press(then);
                    }

                    Wait(() => import.IsCompleted);
                    Assert.True(import.IsCompletedSuccessfully, import.Exception?.ToString());
                }

                void Press(string text) => buttons.Last(button => Equals(button.Content, localization[text])).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

                void Wait(Func<bool> done)
                {
                    for (var i = 0; i < 100 && !done(); i++)
                    {
                        Thread.Sleep(10);
                        Settle();
                    }
                }
            }
            finally
            {
                restore();
                window?.Close();
                Settle();
                Application.Current.Resources.MergedDictionaries.Remove(icons);
                if (Directory.Exists(folder))
                    Directory.Delete(folder, recursive: true);
            }

            void Settle()
            {
                Dispatcher.UIThread.RunJobs();
                window?.UpdateLayout();
                Dispatcher.UIThread.RunJobs();
            }
        });
    }
}
