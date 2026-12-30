using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Cloris.Aion2Flow.ViewModels;
using Cloris.Aion2Flow.Views;

namespace Cloris.Aion2Flow.Tests.App;

// A meter row's menu (MainWindow.OfferRowMenu), a boss fight's (OfferReviewMenu) and its column heads dragged (MeterGeometry.AttachColumnDrag), on a row and
// heads laid out as the meter's templates have them (the meter itself isn't built in tests).
[Collection(AvaloniaTestCollection.Name)]
public sealed class MainWindowRowMenuTests
{
    // A column's head dragged sideways onto another's (build 131) moves its column there, onto the last head past the last
    // and onto the first over the names; the head is back in place, not pressed, and nothing sorts. Dropped onto itself
    // nothing moves; a press that moves less than 4 units is still the head's click.
    [Fact]
    public void A_Column_Head_Dragged_Onto_Another_Moves_Its_Column_And_A_Click_Still_Sorts()
    {
        AvaloniaTestHost.Run(() =>
        {
            var clicked = new List<CombatantSortMetric>();
            var heads = new[] { CombatantSortMetric.DamagePerSecond, CombatantSortMetric.TotalDamage, CombatantSortMetric.HealingPerSecond }.Select((column, i) =>
            {
                var head = new Button { Classes = { "OverlayColumnHeader" }, CommandParameter = column, Content = new TextBlock { Text = column.ToString() }, Width = 60 };
                Grid.SetColumn(head, i + 1);
                head.Click += (_, _) => clicked.Add(column);
                return head;
            }).ToArray();
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto,Auto"), Width = 300, Height = 20 };
            row.Children.AddRange(heads);
            var window = new Window
            {
                Content = row,
                SizeToContent = SizeToContent.WidthAndHeight,
                ShowActivated = false,
                ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.Manual,
                Position = new PixelPoint(100, 100),
            };
            var moved = new List<(CombatantSortMetric, CombatantSortMetric)>();
            MeterGeometry.AttachColumnDrag(window, (column, onto) => moved.Add((column, onto)));
            try
            {
                window.Show();
                Dispatcher.UIThread.RunJobs();
                Point At(Control control, double x) => control.TranslatePoint(new Point(x, 10), window)!.Value;
                var (dps, damage, hps) = (heads[0], heads[1], heads[2]);

                Drag(window, (Control)dps.Content!, At(dps, 30), At(damage, 30));
                Drag(window, (Control)dps.Content!, At(dps, 30), At(row, 400));
                Drag(window, (Control)damage.Content!, At(damage, 30), At(row, 10));
                Drag(window, (Control)dps.Content!, At(dps, 30), At(dps, 40));

                Assert.Equal([(CombatantSortMetric.DamagePerSecond, CombatantSortMetric.TotalDamage), (CombatantSortMetric.DamagePerSecond, CombatantSortMetric.HealingPerSecond),
                    (CombatantSortMetric.TotalDamage, CombatantSortMetric.DamagePerSecond)], moved);
                Assert.Empty(clicked);
                Assert.All(heads, static head => Assert.True(head is { IsPressed: false, RenderTransform: null, ZIndex: 0 }));

                // A Button clicks on its release only where hit testing finds it, and that looks at the last frame drawn: CI's
                // software rendering hadn't drawn the window yet.
                MapWindowTests.Rendered(window);
                Drag(window, (Control)hps.Content!, At(hps, 30), At(hps, 32));

                Assert.Equal([CombatantSortMetric.HealingPerSecond], clicked);
                Assert.Equal(3, moved.Count);
                Assert.False(hps.IsPressed);
            }
            finally
            {
                window.Close();
                Dispatcher.UIThread.RunJobs();
            }
        });
    }

    // A left press on target at start, a move to end and the release there (in the window's units), each to the control
    // that has the pointer by then, as the mouse sends them.
    private static void Drag(Window window, Control target, Point start, Point end)
    {
        var pointer = new Pointer(Pointer.GetNextFreeId(), PointerType.Mouse, true);
        target.RaiseEvent(new PointerPressedEventArgs(target, pointer, window, start, 0,
            new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed), KeyModifiers.None));
        var mover = (Interactive)(pointer.Captured ?? target);
        mover.RaiseEvent(new PointerEventArgs(InputElement.PointerMovedEvent, mover, pointer, window, end, 1,
            new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.Other), KeyModifiers.None));
        var releaser = (Interactive)(pointer.Captured ?? target);
        releaser.RaiseEvent(new PointerReleasedEventArgs(releaser, pointer, window, end, 2,
            new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.LeftButtonReleased), KeyModifiers.None, MouseButton.Left));
        Dispatcher.UIThread.RunJobs();
    }

    // A right-click on a row (ContextRequested, raised by Avalonia on the right button's release where it was pressed, and up
    // to the row's card) offers one entry, Open details in own frame; picking it opens that row's frame and leaves the
    // meter's selection and its details as they were.
    [Fact]
    public void Right_Click_On_A_Row_Offers_Open_Details_In_Own_Frame()
    {
        AvaloniaTestHost.Run(() =>
        {
            var (localization, _) = ViewTestServices.Get();
            var fixture = MainViewModelCombatantFilterTests.MainViewModelFixture.Create();
            fixture.AppendSceneEncounter(300, "Abcd", 400, 3_000, 5_000);
            fixture.ViewModel.RefreshCombatStatsForTesting();
            var row = Assert.Single(fixture.ViewModel.Combatants);
            var name = new TextBlock { Text = "Abcd" };
            var card = new Border { DataContext = row, Child = name, Width = 200, Height = 22 };
            MenuFlyout? menu = null;
            card.ContextRequested += (sender, e) => menu = MainWindow.OfferRowMenu(sender, e, localization, picked => fixture.ViewModel.OpenDetailsPopOut(picked));
            var window = new Window
            {
                Content = card,
                SizeToContent = SizeToContent.WidthAndHeight,
                ShowActivated = false,
                ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.Manual,
                Position = new PixelPoint(100, 100),
            };
            try
            {
                window.Show();
                Dispatcher.UIThread.RunJobs();

                var request = new ContextRequestedEventArgs();
                name.RaiseEvent(request);
                Dispatcher.UIThread.RunJobs();

                Assert.True(request.Handled);
                var item = Assert.IsType<MenuItem>(Assert.Single(menu!.Items));
                Assert.Equal(localization["Detail_OpenInFrame"], item.Header);
                Assert.Empty(fixture.ViewModel.DetailsPopOuts);

                item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));

                Assert.Equal(300, Assert.Single(fixture.ViewModel.DetailsPopOuts).CombatantId);
                Assert.Null(fixture.ViewModel.SelectedCombatant);
                Assert.Equal(0, fixture.ViewModel.CombatantDetails.SelectedCombatantId);
            }
            finally
            {
                menu?.Hide();
                window.Close();
                Dispatcher.UIThread.RunJobs();
            }
        });
    }

    // A right-click on a boss fight's title bar offers the review of this pull and that of all of them, by how many there
    // are; each opens its own.
    [Fact]
    public void Right_Click_On_A_Boss_Fights_Title_Bar_Offers_Its_Reviews()
    {
        AvaloniaTestHost.Run(() =>
        {
            var (localization, _) = ViewTestServices.Get();
            var title = new TextBlock { Text = "Boss" };
            var bar = new Button { Content = title, Width = 200, Height = 22 };
            MenuFlyout? menu = null;
            var opened = new List<bool>();
            bar.ContextRequested += (_, e) => menu = MainWindow.OfferReviewMenu(bar, e, localization, 3, opened.Add);
            var window = new Window
            {
                Content = bar,
                SizeToContent = SizeToContent.WidthAndHeight,
                ShowActivated = false,
                ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.Manual,
                Position = new PixelPoint(100, 100),
            };
            try
            {
                window.Show();
                Dispatcher.UIThread.RunJobs();

                var request = new ContextRequestedEventArgs();
                title.RaiseEvent(request);
                Dispatcher.UIThread.RunJobs();

                Assert.True(request.Handled);
                MenuItem[] items = [.. menu!.Items.Cast<MenuItem>()];
                Assert.Equal([localization["BossReview_Pull"], string.Format(localization["BossReview_AllPulls"], 3)], items.Select(static item => item.Header));

                foreach (var item in items)
                    item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Assert.Equal([false, true], opened);
            }
            finally
            {
                menu?.Hide();
                window.Close();
                Dispatcher.UIThread.RunJobs();
            }
        });
    }

    // A party's Sum row (build 124; its id block - 8) has no player: a right-click on it offers no menu and leaves the
    // request to others.
    [Fact]
    public void Right_Click_On_A_Partys_Sum_Row_Offers_Nothing()
    {
        AvaloniaTestHost.Run(() =>
        {
            var (localization, frameBatch) = ViewTestServices.Get();
            var sum = new CombatantRowViewModel(frameBatch, new CombatantColumnLayoutViewModel(frameBatch), -7, null, 1_000, 0, 30_000, 0, 0, 0) { PartyGroup = 1 };
            var label = new TextBlock { Text = "Sum" };
            var card = new Border { DataContext = sum, Child = label, Width = 200, Height = 22 };
            MenuFlyout? menu = null;
            var opened = new List<CombatantRowViewModel>();
            card.ContextRequested += (sender, e) => menu = MainWindow.OfferRowMenu(sender, e, localization, opened.Add);
            var window = new Window
            {
                Content = card,
                SizeToContent = SizeToContent.WidthAndHeight,
                ShowActivated = false,
                ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.Manual,
                Position = new PixelPoint(100, 100),
            };
            try
            {
                window.Show();
                Dispatcher.UIThread.RunJobs();

                var request = new ContextRequestedEventArgs();
                label.RaiseEvent(request);
                Dispatcher.UIThread.RunJobs();

                Assert.False(request.Handled);
                Assert.Null(menu);
                Assert.Empty(opened);
            }
            finally
            {
                menu?.Hide();
                window.Close();
                Dispatcher.UIThread.RunJobs();
            }
        });
    }
}
