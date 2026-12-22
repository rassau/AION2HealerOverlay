using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Cloris.Aion2Flow.Controls;
using Cloris.Aion2Flow.ViewModels;
using Cloris.Aion2Flow.Views;

namespace Cloris.Aion2Flow.Tests.App;

// The parties' Sum rows in the meter's lists (build 124). The meter itself isn't built in tests, so its two lists are set up
// here as MainWindow.axaml sets them up (as in BossFightRowsTests): the current pull's rows 22 high and 2 apart, bound to its
// ShownRows and taking no selection; the table's 36 high and 3 apart, bound to MeterRows, its selection two-way to
// SelectedCombatant and each row's root handing a press on a Sum row to MainWindow.IgnoreSumRowPress; both as many rows as
// MainViewModel.VisibleRows (10 here). The force of PartyRowsMeterTests, every party setting on; the overview's Sum row
// too (build 140).
[Collection(AvaloniaTestCollection.Name)]
public sealed class MeterPartyRowsWindowTests
{
    // (a) Each list holds the five players and the two parties' Sum rows, and the rows that fit count them: seven of each
    // take 436 (166 + 270), so in 435 each list shows 6 (the five players alone, 310, would fit). (b) A left press on a Sum
    // row selects nothing: the list's selection, the meter's and every row's stay; one on a player's row selects them.
    // (c) Sum rows off: once the change has gone out (the frame's flush) the table lists the players alone, each in the row
    // it had.
    [Fact]
    public void The_Parties_Sum_Rows_Are_Rows_Of_The_Lists_That_Select_Nothing()
    {
        AvaloniaTestHost.Run(() =>
        {
            var fixture = PartyRowsMeterTests.Meter(PartyRowsMeterTests.Force(yours: 1, others: 2));
            PartyRowsMeterTests.PartiesOn(fixture);
            var main = fixture.ViewModel;
            main.SettingsFlyout.MaxVisibleCombatantRows = 10;
            main.RefreshCombatStatsForTesting();
            fixture.FlushFrame();

            var fight = Rows($"{nameof(MainViewModel.CurrentBossFight)}.{nameof(BossFightViewModel.ShownRows)}", 22, 2, static () => new Border());
            fight.IsSelectionEnabled = false;
            var table = Rows(nameof(MainViewModel.MeterRows), 36, 3, static () =>
            {
                var root = new Border { Name = "RowRoot" };
                root.PointerPressed += MainWindow.IgnoreSumRowPress;
                return root;
            });
            table.Bind(AnimatedItemsView.SelectedItemProperty, new ReflectionBinding(nameof(MainViewModel.SelectedCombatant)) { Mode = BindingMode.TwoWay });
            var window = new Window
            {
                Width = 334,
                SizeToContent = SizeToContent.Height,
                DataContext = main,
                Content = new StackPanel { Children = { fight, table } }
            };
            try
            {
                window.Show();
                Dispatcher.UIThread.RunJobs();

                Assert.Equal((7, 7), (fight.ItemCount, table.ItemCount));
                Assert.Equal(6, MeterGeometry.FitRows((Panel)window.Content!, 0, 435, 10));
                Assert.Null(MeterGeometry.FitRows((Panel)window.Content!, 0, 436, 10));

                var players = main.Combatants.ToDictionary(static row => row.Id);
                main.SelectedCombatant = players[100];
                Dispatcher.UIThread.RunJobs();
                Assert.Equal([100], Selected(table));

                Assert.True(Press(window, Root(table, main.MeterRows.Single(static row => row.Id == -6))));
                Dispatcher.UIThread.RunJobs();
                Assert.Same(players[100], table.SelectedItem);
                Assert.Same(players[100], main.SelectedCombatant);
                Assert.Equal([100], Selected(table));

                Press(window, Root(table, players[300]));
                Dispatcher.UIThread.RunJobs();
                Assert.Same(players[300], table.SelectedItem);
                Assert.Same(players[300], main.SelectedCombatant);
                Assert.Equal([300], Selected(table));

                var containers = main.Combatants.ToDictionary(static row => row, row => Container(table, row));
                main.SettingsFlyout.ShowPartySumRows = false;
                Dispatcher.UIThread.RunJobs();
                fixture.FlushFrame();
                Dispatcher.UIThread.RunJobs();
                Assert.Same(main.Combatants, table.ItemsSource);
                Assert.Equal(5, table.ItemCount);
                Assert.All(main.Combatants, row => Assert.Same(containers[row], Container(table, row)));
                Assert.Same(players[300], main.SelectedCombatant);
            }
            finally
            {
                window.Close();
                Dispatcher.UIThread.RunJobs();
            }
        });
    }

    // The overview's Sum row (Add overview sum row, build 140) in the table alone: the last row, after the two parties' Sum
    // rows, and a row for Visible rows as they are: eight take 309 (8 × 36 + 7 × 3), so in 308 the table shows 7. A left
    // press on it selects nothing: the list's selection, the meter's and every row's stay.
    [Fact]
    public void The_Overview_Sum_Row_Is_The_Tables_Last_Row_And_Selects_Nothing()
    {
        AvaloniaTestHost.Run(() =>
        {
            var fixture = PartyRowsMeterTests.Meter(PartyRowsMeterTests.Force(yours: 1, others: 2));
            PartyRowsMeterTests.PartiesOn(fixture);
            var main = fixture.ViewModel;
            (main.SettingsFlyout.MaxVisibleCombatantRows, main.SettingsFlyout.ShowOverviewSumRow) = (10, true);
            main.RefreshCombatStatsForTesting();
            fixture.FlushFrame();

            var table = Rows(nameof(MainViewModel.MeterRows), 36, 3, static () =>
            {
                var root = new Border { Name = "RowRoot" };
                root.PointerPressed += MainWindow.IgnoreSumRowPress;
                return root;
            });
            table.Bind(AnimatedItemsView.SelectedItemProperty, new ReflectionBinding(nameof(MainViewModel.SelectedCombatant)) { Mode = BindingMode.TwoWay });
            var window = new Window
            {
                Width = 334,
                SizeToContent = SizeToContent.Height,
                DataContext = main,
                Content = new StackPanel { Children = { table } }
            };
            try
            {
                window.Show();
                Dispatcher.UIThread.RunJobs();

                Assert.Equal([300, 400, -6, 100, 200, -7, 500, PartyRows.OverviewSum], main.MeterRows.Select(static row => row.Id));
                Assert.Equal(8, table.ItemCount);
                Assert.Equal(7, MeterGeometry.FitRows((Panel)window.Content!, 0, 308, 10));
                Assert.Null(MeterGeometry.FitRows((Panel)window.Content!, 0, 309, 10));

                var players = main.Combatants.ToDictionary(static row => row.Id);
                main.SelectedCombatant = players[100];
                Dispatcher.UIThread.RunJobs();
                Assert.True(Press(window, Root(table, main.MeterRows[^1])));
                Dispatcher.UIThread.RunJobs();
                Assert.Same(players[100], table.SelectedItem);
                Assert.Same(players[100], main.SelectedCombatant);
                Assert.Equal([100], Selected(table));
            }
            finally
            {
                window.Close();
                Dispatcher.UIThread.RunJobs();
            }
        });
    }

    // A list bound as the meter binds it: its rows (a path from the meter's view model), as many shown as VisibleRows.
    private static AnimatedItemsView Rows(string rows, double height, double spacing, Func<Control> root)
    {
        var view = new AnimatedItemsView
        {
            ItemHeight = height,
            ItemSpacing = spacing,
            ItemTemplate = new FuncDataTemplate<CombatantRowViewModel>((_, _) => root())
        };
        view.Bind(AnimatedItemsView.ItemsSourceProperty, new ReflectionBinding(rows));
        view.Bind(AnimatedItemsView.MaxVisibleItemsProperty, new ReflectionBinding(nameof(MainViewModel.VisibleRows)));
        return view;
    }

    private static AnimatedItemsViewItem Container(AnimatedItemsView list, CombatantRowViewModel row) =>
        Assert.Single(list.Children.OfType<AnimatedItemsViewItem>(), container => ReferenceEquals(container.Content, row));

    private static Border Root(AnimatedItemsView list, CombatantRowViewModel row) =>
        Assert.Single(Container(list, row).GetVisualDescendants().OfType<Border>(), static border => border.Name == "RowRoot");

    // The ids of the rows the list shows selected.
    private static IEnumerable<int> Selected(AnimatedItemsView list) =>
        list.Children.OfType<AnimatedItemsViewItem>().Where(static container => container.IsSelected).Select(static container => ((CombatantRowViewModel)container.Content!).Id);

    // A left press in the middle of the target, as the mouse sends it (FrameClickThroughTests): whether it was handled.
    private static bool Press(Window window, Control target)
    {
        var pointer = new Pointer(Pointer.GetNextFreeId(), PointerType.Mouse, true);
        var at = target.TranslatePoint(new Point(target.Bounds.Width / 2, target.Bounds.Height / 2), window)!.Value;
        var press = new PointerPressedEventArgs(target, pointer, window, at, 0,
            new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed), KeyModifiers.None);
        target.RaiseEvent(press);
        return press.Handled;
    }
}
