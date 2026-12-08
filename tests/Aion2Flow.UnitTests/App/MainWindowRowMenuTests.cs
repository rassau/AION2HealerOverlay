using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Cloris.Aion2Flow.Views;

namespace Cloris.Aion2Flow.Tests.App;

// A meter row's menu (MainWindow.OfferRowMenu), on a row laid out as the meter's template has it (the meter itself isn't
// built in tests).
[Collection(AvaloniaTestCollection.Name)]
public sealed class MainWindowRowMenuTests
{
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
}
