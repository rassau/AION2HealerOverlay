using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Threading;
using Cloris.Aion2Flow.Controls;
using Cloris.Aion2Flow.ViewModels;
using Cloris.Aion2Flow.Views;

namespace Cloris.Aion2Flow.Tests.App;

[Collection(AvaloniaTestCollection.Name)]
public sealed class OverlayLayoutTests
{
    [Fact]
    public void DurationBlock_UsesTheBottomBarMetricStyle()
    {
        AvaloniaTestHost.Run(() =>
        {
            var style = new StyleInclude(new Uri("avares://Aion2Heal/"))
            {
                Source = new Uri("avares://Aion2Heal/Styles/OverlayTheme.axaml")
            };
            Application.Current!.Styles.Add(style);
            var timer = new DurationBlock();
            timer.Classes.Add("BottomBarMetric");
            var window = new Window { Content = timer };

            try
            {
                window.Show();
                Dispatcher.UIThread.RunJobs();

                Assert.Equal(
                    FontWeight.SemiBold,
                    timer.DecimalSecondsBlockForDiagnostics.FontWeight);
                Assert.NotNull(
                    timer.DecimalSecondsBlockForDiagnostics.Foreground);
                Assert.Equal(
                    FontWeight.SemiBold,
                    timer.MinutesBlockForDiagnostics.FontWeight);
                Assert.Equal(
                    FontWeight.SemiBold,
                    timer.SecondsBlockForDiagnostics.FontWeight);
            }
            finally
            {
                window.Close();
                Dispatcher.UIThread.RunJobs();
                Application.Current.Styles.Remove(style);
            }
        });
    }

    // The bottom bar's own values (build 142). The meter itself isn't built in tests, so its bar is set up here as
    // MainWindow.axaml sets it up, with blocks of fixed widths: a row of cells whose column comes from the meter's column
    // order (MainWindow.ColumnOf), each shown while the bar has its value (MainWindow.InFooter), the row hidden while it has
    // none (ShowsFooterColumns, no gap; nothing starred here, the UHS and Rec. columns hidden). The picked ones show in the
    // columns' order, also after a column moved, the rest stay hidden; each adds its room to what the bar needs
    // (MainWindow.FooterNeeds), and once that's more than the meter's width, the meter takes it (as MainWindow.MeasureFooter
    // does).
    [Fact]
    public void The_Bottom_Bar_Shows_Your_Values_In_The_Columns_Order_And_Widens_The_Meter()
    {
        AvaloniaTestHost.Run(() =>
        {
            var fixture = MainViewModelCombatantFilterTests.MainViewModelFixture.Create();
            var main = fixture.ViewModel;
            main.SettingsFlyout.RecoveryTimeColumn = AggroColumnMode.Hide;
            fixture.FlushFrame();

            Control Cell(CombatantSortMetric column)
            {
                var cell = new Border { Width = 30, Height = 10, Margin = new Thickness(3, 0, 5, 0), Tag = column };
                cell.Bind(Grid.ColumnProperty, new ReflectionBinding("CombatantColumns.Order") { Converter = MainWindow.ColumnOf, ConverterParameter = column });
                cell.Bind(Visual.IsVisibleProperty, new ReflectionBinding("CombatantColumns.FooterColumns") { Converter = MainWindow.InFooter, ConverterParameter = column });
                return cell;
            }

            var cells = new Grid { ColumnDefinitions = new ColumnDefinitions(string.Join(',', Enumerable.Repeat("Auto", 19))) };
            cells.Children.AddRange(Enum.GetValues<CombatantSortMetric>().Select(Cell));
            cells.Bind(Visual.IsVisibleProperty, new ReflectionBinding("CombatantColumns.ShowsFooterColumns"));
            var (dots, ping, total, grip) = (new Border { Width = 32, Height = 8 }, new Border { Width = 60, Height = 10 },
                new Border { Width = 50, Height = 10, Margin = new Thickness(0, 0, 5, 0) }, new Border { Width = 14, Height = 14 });
            var left = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6, 0, 0, 0), Spacing = 6, Children = { dots, ping } };
            var right = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 3, Children = { cells, total, grip } };
            Grid.SetColumn(right, 1);
            var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 6, Margin = new Thickness(2, 0), Children = { left, right } };
            var bar = new Border { Child = grid };
            var window = new Window { Width = 800, SizeToContent = SizeToContent.Height, DataContext = main, Content = bar };
            double Needs() => MainWindow.FooterNeeds(bar, grid, left, dots, ping, right, grip);
            void Pick(params CombatantSortMetric[] columns)
            {
                foreach (var column in columns)
                    main.SettingsFlyout.ToggleFooterColumn(column);
                fixture.FlushFrame();
                Dispatcher.UIThread.RunJobs();
            }

            try
            {
                window.Show();
                Dispatcher.UIThread.RunJobs();
                // 4 + 6 for the bar's margins and gap, 6 + 32 + 6 + 60 on the left, 55 + 3 + 14 on the right.
                Assert.False(cells.IsVisible);
                Assert.Equal(186d, Needs());

                Pick(CombatantSortMetric.Kills, CombatantSortMetric.DamagePerSecond);
                Assert.Equal([CombatantSortMetric.DamagePerSecond, CombatantSortMetric.Kills], Shown(cells));
                Assert.Equal(186d + 2 * 38 + 3, Needs());

                main.SettingsFlyout.MoveMeterColumn(CombatantSortMetric.Kills, CombatantSortMetric.DamagePerSecond);
                fixture.FlushFrame();
                Dispatcher.UIThread.RunJobs();
                Assert.Equal([CombatantSortMetric.Kills, CombatantSortMetric.DamagePerSecond], Shown(cells));

                var columns = main.CombatantColumns;
                columns.FooterWidth = MainWindow.FooterWidthAfter(columns.FooterWidth, Needs(), anew: false);
                Assert.Equal(334d, columns.OverlayWidth);
                Pick(CombatantSortMetric.TotalDamage, CombatantSortMetric.Deaths, CombatantSortMetric.LastHits, CombatantSortMetric.Credited,
                    CombatantSortMetric.GearScore, CombatantSortMetric.Stagger);
                Assert.Equal(8, Shown(cells).Length);
                columns.FooterWidth = MainWindow.FooterWidthAfter(columns.FooterWidth, Needs(), anew: false);
                Assert.Equal((186d + 8 * 38 + 3, 186d + 8 * 38 + 3), (columns.FooterWidth, columns.OverlayWidth));
            }
            finally
            {
                window.Close();
                Dispatcher.UIThread.RunJobs();
            }
        });

        // The cells shown, left to right.
        static CombatantSortMetric[] Shown(Grid cells) =>
            [.. cells.Children.Where(static cell => cell.IsVisible).OrderBy(static cell => cell.Bounds.X).Select(static cell => (CombatantSortMetric)cell.Tag!)];
    }
}
