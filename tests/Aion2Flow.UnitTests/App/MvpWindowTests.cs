using System.Net;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Cloris.Aion2Flow.Assets.Icons;
using Cloris.Aion2Flow.Capture;
using Cloris.Aion2Flow.SceneRuntime.Identity;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Hotkeys;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.Tests.SceneRuntime;
using Cloris.Aion2Flow.ViewModels;
using Cloris.Aion2Flow.Views;

namespace Cloris.Aion2Flow.Tests.App;

// The MVP frame's window: before a fight its empty text alone, as wide as with a fight; a fight's four cards two by two, each
// with its first place large (an 80 px picture) and the second and third small (28 px), the card's title saying on hover what
// it counts; folded to its title line, as wide; a player's picture over their class icon once it came. The players and their
// character numbers are made up (Qrst is you, Abcd, Efgh and Mnop of your group).
[Collection(AvaloniaTestCollection.Name)]
public sealed class MvpWindowTests
{
    private const int Qrst = 300, Abcd = 301, Efgh = 302, Mnop = 304;
    private const long AbcdNumber = 0x0901_0000_0001_2345;

    [Fact]
    public void Shows_Four_Cards_First_Large_Two_Small()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new MvpServices();
            var window = services.Open();
            try
            {
                window.UpdateLayout();
                var empty = window.Bounds.Size;

                window.DataContext.Show(Pick());
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();

                Assert.Equal((false, true), (window.EmptyText.IsVisible, window.Cards.IsEffectivelyVisible));
                Assert.Equal(empty.Width, window.Bounds.Width);
                var cards = window.GetVisualDescendants().OfType<Border>().Where(static border => border.Classes.Contains("MvpCard")).ToArray();
                Assert.Equal(4, cards.Length);
                // Two by two: the first two side by side, the next two below them.
                var corners = cards.Select(card => card.TranslatePoint(default, window)!.Value).ToArray();
                Assert.Equal((corners[0].Y, corners[2].Y), (corners[1].Y, corners[3].Y));
                Assert.True(corners[1].X > corners[0].X && corners[2].Y > corners[0].Y);
                Assert.All(cards, static card => Assert.Equal([80d, 28d, 28d],
                    card.GetVisualDescendants().OfType<Border>().Where(static border => border.Classes.Contains("MvpPicture")).Select(static border => border.Bounds.Width)));
                Assert.Equal(["76.3k", "1.25m", "23", "412 m"], cards.Select(static card => card.GetVisualDescendants().OfType<TextBlock>()
                    .Single(static text => text.Classes.Contains("MvpFirstValue")).Text));
                Assert.Equal(["120k", "150k"], cards[0].GetVisualDescendants().OfType<TextBlock>()
                    .Where(static text => text.Classes.Contains("MvpValue")).Select(static text => text.Text));
                var titles = cards.Select(static card => card.GetVisualDescendants().OfType<TextBlock>().First(static text => text.Classes.Contains("MvpCardTitle"))).ToArray();
                Assert.Equal(((string[])["Mvp_LeastTakenTip", "Mvp_MostDamageTip", "Mvp_MostDodgedTip", "Mvp_FarthestTip"]).Select(key => services.Localization[key]),
                    titles.Select(static title => ToolTip.GetTip(title) as string));
            }
            finally
            {
                window.Close();
                Dispatcher.UIThread.RunJobs();
            }
        });
    }

    [Fact]
    public void Says_So_Without_A_Fight_And_Keeps_Its_Width_Folded()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var services = new MvpServices();
            var window = services.Open();
            try
            {
                window.UpdateLayout();
                var empty = window.Bounds.Size;
                Assert.Equal((true, false), (window.EmptyText.IsEffectivelyVisible, window.Cards.IsVisible));
                Assert.Equal(services.Localization["Mvp_Empty"], window.EmptyText.Text);

                services.Settings.ToggleMinimized(SettingsFlyoutViewModel.MvpKey);
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                Assert.False(window.EmptyText.IsEffectivelyVisible);
                Assert.True(window.Bounds.Height < empty.Height, $"{window.Bounds.Height} folded, {empty.Height} open");
                Assert.Equal(empty.Width, window.Bounds.Width);

                window.DataContext.Show(Pick());
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                Assert.Equal(empty.Width, window.Bounds.Width);
                Assert.False(window.Cards.IsEffectivelyVisible);

                services.Settings.ToggleMinimized(SettingsFlyoutViewModel.MvpKey);
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                Assert.True(window.Cards.IsEffectivelyVisible);
                Assert.True(window.Bounds.Height > empty.Height + 200, $"{window.Bounds.Height} with the cards, {empty.Height} without");
            }
            finally
            {
                window.Close();
                Dispatcher.UIThread.RunJobs();
            }
        });
    }

    // Abcd's picture came: it covers their class icon where they place (first for perfect dodges, second for damage
    // taken); the others keep their icons. "Pictures from the official website" off shows the icons again.
    [Fact]
    public void A_Picture_Takes_The_Class_Icons_Place()
    {
        AvaloniaTestHost.Run(() =>
        {
            byte[] png;
            using (var bitmap = new RenderTargetBitmap(new PixelSize(16, 16)))
            {
                using var stream = new MemoryStream();
                bitmap.Save(stream, PngBitmapEncoderOptions.Default);
                png = stream.ToArray();
            }

            using var services = new MvpServices(png);
            services.Pictures.Request(AbcdNumber);
            services.Pictures.Pending.Wait(TestContext.Current.CancellationToken);
            var window = services.Open();
            try
            {
                window.DataContext.Show(Pick());
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();

                var dodged = window.DataContext.Categories[2].First!;
                Assert.Equal("Abcd", dodged.Name);
                Assert.NotNull(dodged.Picture);
                Assert.Null(window.DataContext.Categories[3].First!.Picture);
                Assert.Same(dodged.Picture, window.DataContext.Categories[0].Others[0].Picture);
                var card = window.GetVisualDescendants().OfType<Border>().Where(static border => border.Classes.Contains("MvpCard")).ElementAt(2);
                var images = card.GetVisualDescendants().OfType<Border>().First(static border => border.Classes.Contains("MvpPicture"))
                    .GetVisualDescendants().OfType<Image>().ToArray();
                Assert.Equal([dodged.ClassIcon, dodged.Picture], images.Select(static image => image.Source));

                services.Settings.MvpPictures = false;
                Dispatcher.UIThread.RunJobs();
                Assert.Null(dodged.Picture);
                Assert.Null(images[1].Source);
            }
            finally
            {
                window.Close();
                Dispatcher.UIThread.RunJobs();
            }
        });
    }

    // A boss fight of you and three of your group: damage taken 76.3k, 120k, 150k, 200k; damage dealt; perfect dodges; metres
    // (Mnop's unknown). Only Abcd's character number is known.
    private static MvpPick Pick()
    {
        var registry = new RuntimeMetadataRegistry();
        registry.UpsertPcMetadata(Qrst, "Qrst", characterClass: CharacterClass.Cleric, isLocalPlayer: true);
        registry.UpsertPcMetadata(Abcd, "Abcd", characterClass: CharacterClass.Ranger);
        registry.UpsertPcMetadata(Efgh, "Efgh", characterClass: CharacterClass.Gladiator);
        registry.UpsertPcMetadata(Mnop, "Mnop", characterClass: CharacterClass.Ranger);
        MvpPlayer[] players =
        [
            new(Qrst, CharacterClass.Cleric, Damage: 5_000, Taken: 76_300, PerfectDodges: 3, Meters: 412),
            new(Abcd, CharacterClass.Ranger, Damage: 120_000, Taken: 120_000, Number: AbcdNumber, PerfectDodges: 23, Meters: 300),
            new(Efgh, CharacterClass.Gladiator, Damage: 1_250_000, Taken: 150_000, PerfectDodges: 1, Meters: 12),
            new(Mnop, CharacterClass.Ranger, Damage: 90_000, Taken: 200_000),
        ];
        var snapshot = SceneSnapshotTestFactory.Create(encounterStartTime: 10_000, encounterEndTime: 190_000, encounterTime: 180_000,
            combatants: players.Select(static player => SceneSnapshotTestFactory.Combatant(player.Id, SceneSnapshotTestFactory.VisibleMetrics(player.Class!.Value, player.Damage))));
        return new MvpPick(new SceneBossFight(901, 1, 1, BossFightOutcome.Killed, 0, 2_000_000, snapshot), registry, Qrst, players);
    }

    // The frame's settings in a folder of their own, the website's stand-in answering with the picture given; it opens
    // mid-screen, so Windows doesn't push it back.
    private sealed class MvpServices : IDisposable
    {
        private readonly IconGeometries _icons = new();
        private readonly ProcessForegroundWatcher _watcher = new();
        private readonly LanguageService _language = new();
        private readonly GameResourceService _resources;
        private readonly PlayerNameDisplayService _names;
        private readonly HttpClient _http;

        public MvpServices(byte[]? picture = null)
        {
            (Localization, _) = ViewTestServices.Get();
            Application.Current!.Resources.MergedDictionaries.Add(_icons);
            SettingsService = new SettingsService(Path.Combine(Path.GetTempPath(), $"aion2flow-mvp-{Guid.NewGuid():N}", "settings.json"));
            UiScale = new UiScaleService(SettingsService);
            _names = new PlayerNameDisplayService(SettingsService, Localization);
            Settings = new SettingsFlyoutViewModel(Localization, _language, SettingsService, _names, UiScale, new AppUpdateService(), _watcher, new GlobalHotkeyService())
            {
                MvpEnabled = true
            };
            _resources = new GameResourceService(_language);
            _http = new HttpClient(new Website(picture ?? []));
            Pictures = new ProfilePictures(_http, static () => TimeSpan.Zero);
        }

        public LocalizationService Localization { get; }

        public SettingsService SettingsService { get; }

        public UiScaleService UiScale { get; }

        public SettingsFlyoutViewModel Settings { get; }

        public ProfilePictures Pictures { get; }

        public MvpWindow Open()
        {
            var window = new MvpWindow(UiScale, SettingsService)
            {
                DataContext = new MvpViewModel(new WinDivertCaptureService(new ProcessPortDiscoveryService()), Settings, Localization, _resources, _names, Pictures)
            };
            var screen = window.Screens.Primary!.WorkingArea;
            SettingsService.Update(s => s.MvpPosition ??= new System.Drawing.Point(screen.X + screen.Width / 2 - 250, screen.Y + 100));
            window.Show();
            Dispatcher.UIThread.RunJobs();
            return window;
        }

        public void Dispose()
        {
            _http.Dispose();
            _resources.Dispose();
            _names.Dispose();
            UiScale.Dispose();
            _watcher.Dispose();
            Application.Current!.Resources.MergedDictionaries.Remove(_icons);
            var folder = Path.GetDirectoryName(SettingsService.FilePath)!;
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    // The website's stand-in: the same picture for every character (none: not found).
    private sealed class Website(byte[] picture) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(picture.Length > 0
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(picture) }
                : new HttpResponseMessage(HttpStatusCode.NotFound));
    }
}
