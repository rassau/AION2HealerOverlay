using System.Globalization;
using Cloris.Aion2Flow.SceneRuntime.Twins;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Tests.SceneRuntime;
using Cloris.Aion2Flow.ViewModels;
using Cloris.Aion2Flow.Views;

namespace Cloris.Aion2Flow.Tests.App;

[Collection(AvaloniaTestCollection.Name)]
public sealed class DigitalTwinLibraryWindowTests
{
    // Adding manually: the region's servers by name with their side, the player's own server chosen to start with; the
    // lookup goes to the twin service, which puts the twin in the library when done. Another region lists its own servers.
    [Fact]
    public void Add_Manually_Looks_Up_A_Character_On_The_Chosen_Server()
    {
        AvaloniaTestHost.Run(() =>
        {
            var folder = Path.Combine(Path.GetTempPath(), $"aion2heal-twins-{Guid.NewGuid():N}");
            using var localization = new LocalizationService(new LanguageService());
            using var twins = new DigitalTwinService(new HttpClient(new SilentWebsite()), TimeSpan.Zero);
            var servers = new Dictionary<int, string> { [2304] = "Lumiel", [1301] = "Siel", [2301] = "Israphel", [1101] = "Siel", [1007] = "Test" };
            using var viewModel = new DigitalTwinLibraryViewModel(new DigitalTwinLibrary(folder), twins, localization, servers, homeServerId: 2304);

            Assert.Equal(("eu", 2304), (viewModel.SelectedRegion!.Code, viewModel.SelectedServer!.Id));
            Assert.Equal([2301, 2304, 1301], viewModel.Servers.Select(static server => server.Id));
            Assert.Equal($"Lumiel · {localization["TwinLibrary_Asmodian"]}", viewModel.SelectedServer.ToString());
            Assert.False(viewModel.AddCommand.CanExecute(null));

            viewModel.LookUpName = " Healy ";
            Assert.True(viewModel.AddCommand.CanExecute(null));
            viewModel.AddCommand.Execute(null);

            Assert.Contains(twins.Get(2304, "Healy").State, (DigitalTwinState[])[DigitalTwinState.Queued, DigitalTwinState.Loading]);
            Assert.Equal(string.Format(CultureInfo.CurrentCulture, localization["TwinLibrary_Looking"], "Healy", "Lumiel", twins.EstimatedMinutes), viewModel.AddStatus);

            viewModel.SelectedRegion = viewModel.Regions.Single(static region => region.Code == "nae");
            Assert.Equal([1101], viewModel.Servers.Select(static server => server.Id));
            Assert.Null(viewModel.SelectedServer);
            Assert.False(viewModel.AddCommand.CanExecute(null));
        });
    }

    // Update myself: the player's own character looked up again, said in the line under the buttons as for a manual add;
    // before the overlay knows who they play, the line says so and nothing is asked.
    [Fact]
    public void Update_Myself_Looks_Up_Your_Own_Character()
    {
        AvaloniaTestHost.Run(() =>
        {
            var folder = Path.Combine(Path.GetTempPath(), $"aion2heal-twins-{Guid.NewGuid():N}");
            using var localization = new LocalizationService(new LanguageService());
            using var twins = new DigitalTwinService(new HttpClient(new SilentWebsite()), TimeSpan.Zero);
            (int ServerId, string Name)? me = null;
            using var viewModel = new DigitalTwinLibraryViewModel(new DigitalTwinLibrary(folder), twins, localization,
                new Dictionary<int, string> { [2304] = "Lumiel" }, homeServerId: null, () => me);

            viewModel.UpdateMyselfCommand.Execute(null);
            Assert.Equal(localization["OwnTwin_Unknown"], viewModel.AddStatus);
            Assert.Empty(twins.Fetches());

            me = (2304, "Healy");
            viewModel.UpdateMyselfCommand.Execute(null);
            Assert.Contains(twins.Get(2304, "Healy").State, (DigitalTwinState[])[DigitalTwinState.Queued, DigitalTwinState.Loading]);
            Assert.Contains("Healy", viewModel.AddStatus);
            Assert.Contains("Lumiel", viewModel.AddStatus);
        });
    }

    // A lookup shows above the snapshots while it waits or runs: name and server right away, the class once the profile is
    // in, and how far along it is; it gives way to its snapshot only once that's listed, so the list doesn't jump.
    [Fact]
    public void A_Lookup_Shows_Above_The_List_Until_Its_Snapshot_Is_In()
    {
        AvaloniaTestHost.Run(() =>
        {
            var folder = Path.Combine(Path.GetTempPath(), $"aion2heal-twins-{Guid.NewGuid():N}");
            try
            {
                using var localization = new LocalizationService(new LanguageService());
                var (search, gear) = (new TaskCompletionSource(), new TaskCompletionSource());
                var library = new DigitalTwinLibrary(folder);
                using var twins = new DigitalTwinService(new HttpClient(new GatedWebsite(search.Task, gear.Task)), TimeSpan.Zero, library);
                using var viewModel = new DigitalTwinLibraryViewModel(library, twins, localization, new Dictionary<int, string> { [2304] = "Lumiel" }, homeServerId: 2304);
                var load = viewModel.LoadAsync();
                RunUntil(() => load.IsCompleted);
                var listedWhenGone = new List<int>();
                viewModel.Lookups.CollectionChanged += (_, change) =>
                {
                    if (change.Action == System.Collections.Specialized.NotifyCollectionChangedAction.Remove)
                        listedWhenGone.Add(viewModel.Twins.Count);
                };

                viewModel.LookUpName = "Healy";
                viewModel.AddCommand.Execute(null);
                RunUntil(() => viewModel.Lookups.Count == 1);
                var row = viewModel.Lookups[0];
                Assert.Equal(("Healy", "Lumiel", (string?)null, 0d), (row.Name, row.Server, row.ClassName, row.Progress));
                Assert.Null(viewModel.EmptyText);

                search.SetResult();
                RunUntil(() => row.ClassName == "Cleric");
                Assert.Equal(2d / 34, row.Progress, 3);

                gear.SetResult();
                RunUntil(() => viewModel.Lookups.Count == 0);
                Assert.Equal([1], listedWhenGone);
                Assert.Equal("Healy", Assert.Single(viewModel.Twins).Name);
            }
            finally
            {
                if (Directory.Exists(folder))
                    Directory.Delete(folder, recursive: true);
            }
        });
    }

    // A snapshot's note (its pencil): one line, kept beside the snapshots for the next time the library opens; an empty one
    // goes, and so does a deleted snapshot's.
    [Fact]
    public void Notes_Are_Kept_Per_Snapshot()
    {
        AvaloniaTestHost.Run(() =>
        {
            var folder = Path.Combine(Path.GetTempPath(), $"aion2heal-twins-{Guid.NewGuid():N}");
            try
            {
                using var localization = new LocalizationService(new LanguageService());
                using var twins = new DigitalTwinService(new HttpClient(new SilentWebsite()), TimeSpan.Zero);
                var library = new DigitalTwinLibrary(folder);
                var twin = DigitalTwinBuilderTests.Build();
                library.Add(twin);
                library.Add(twin with { FetchedAt = twin.FetchedAt.AddHours(1) });
                using var viewModel = new DigitalTwinLibraryViewModel(library, twins, localization, new Dictionary<int, string>(), homeServerId: null);
                var load = viewModel.LoadAsync();
                RunUntil(() => load.IsCompleted);
                var (newest, oldest) = (viewModel.Twins[0], viewModel.Twins[1]);

                viewModel.SetNote(newest, " Main healer\tbefore the\r\nweapon swap ");
                viewModel.SetNote(oldest, "Alt gear");
                Assert.Equal(("Main healer before the weapon swap", "Alt gear"), (newest.Note, oldest.Note));

                using (var again = new DigitalTwinLibraryViewModel(library, twins, localization, new Dictionary<int, string>(), homeServerId: null))
                {
                    var reload = again.LoadAsync();
                    RunUntil(() => reload.IsCompleted);
                    Assert.Equal(["Main healer before the weapon swap", "Alt gear"], again.Twins.Select(static row => row.Note));
                }

                viewModel.SetNote(oldest, "  ");
                Assert.Null(oldest.Note);
                newest.DeleteCommand.Execute(null);
                newest.DeleteCommand.Execute(null);
                Assert.Empty(library.LoadNotes());
            }
            finally
            {
                if (Directory.Exists(folder))
                    Directory.Delete(folder, recursive: true);
            }
        });
    }

    // A snapshot's trash button asks first ("Delete?"), the second click deletes its file; another row's click asks anew.
    [Fact]
    public void Delete_Asks_Once_Then_Deletes_The_Snapshot()
    {
        AvaloniaTestHost.Run(() =>
        {
            var folder = Path.Combine(Path.GetTempPath(), $"aion2heal-twins-{Guid.NewGuid():N}");
            try
            {
                using var localization = new LocalizationService(new LanguageService());
                using var twins = new DigitalTwinService(new HttpClient(new SilentWebsite()), TimeSpan.Zero);
                var library = new DigitalTwinLibrary(folder);
                var twin = Cloris.Aion2Flow.Tests.SceneRuntime.DigitalTwinBuilderTests.Build();
                library.Add(twin);
                library.Add(twin with { FetchedAt = twin.FetchedAt.AddHours(1) });
                using var viewModel = new DigitalTwinLibraryViewModel(library, twins, localization, new Dictionary<int, string>(), homeServerId: null);
                var load = viewModel.LoadAsync();
                RunUntil(() => load.IsCompleted);

                var (newest, oldest) = (viewModel.Twins[0], viewModel.Twins[1]);
                newest.DeleteCommand.Execute(null);
                Assert.True(newest.IsDeleteArmed);
                oldest.DeleteCommand.Execute(null);
                Assert.Equal((false, true), (newest.IsDeleteArmed, oldest.IsDeleteArmed));
                Assert.Equal(2, library.Load().Count);

                oldest.DeleteCommand.Execute(null);
                Assert.Equal([newest], viewModel.Twins);
                Assert.Equal(twin.FetchedAt.AddHours(1), Assert.Single(library.Load()).Twin.FetchedAt);
            }
            finally
            {
                if (Directory.Exists(folder))
                    Directory.Delete(folder, recursive: true);
            }
        });
    }

    // A click on a snapshot opens its cards on a tab of its own. Snapshots stay ticked, in the order ticked, when the list
    // reloads; "Compare" takes two to five and puts them side by side on the comparison tab, the first ticked as the
    // reference. Clicking the open tab's button keeps it open.
    [Fact]
    public void Snapshots_Open_On_Their_Own_Tab_And_Two_To_Five_Are_Compared()
    {
        AvaloniaTestHost.Run(() =>
        {
            var folder = Path.Combine(Path.GetTempPath(), $"aion2heal-twins-{Guid.NewGuid():N}");
            try
            {
                using var localization = new LocalizationService(new LanguageService());
                using var twins = new DigitalTwinService(new HttpClient(new SilentWebsite()), TimeSpan.Zero);
                var library = new DigitalTwinLibrary(folder);
                var twin = DigitalTwinBuilderTests.Build();
                for (var i = 0; i < 6; i++)
                    library.Add(twin with { Name = $"Healer{i}", FetchedAt = twin.FetchedAt.AddHours(i) });
                using var viewModel = new DigitalTwinLibraryViewModel(library, twins, localization, new Dictionary<int, string>(), homeServerId: null);
                var load = viewModel.LoadAsync();
                RunUntil(() => load.IsCompleted);
                var rows = viewModel.Twins.ToList();
                Assert.Equal(["Healer5", "Healer4", "Healer3", "Healer2", "Healer1", "Healer0"], rows.Select(static row => row.Name));
                Assert.True(viewModel.IsListTab);

                rows[2].OpenCommand.Execute(null);
                Assert.True(viewModel.IsTwinTab);
                Assert.Equal("Healer3", viewModel.OpenedName);
                Assert.Contains("Healer3", viewModel.OpenedTwin!.Header);
                Assert.Equal(twin.Totals.Length, viewModel.OpenedTwin.Stats.Length);

                rows[3].IsPicked = true;
                Assert.False(viewModel.CompareCommand.CanExecute(null));
                foreach (var row in rows.Take(3))
                    row.IsPicked = true;
                Assert.True(viewModel.CompareCommand.CanExecute(null));
                rows[5].IsPicked = true;
                rows[4].IsPicked = true;
                Assert.Contains("6", viewModel.CompareText);
                Assert.False(viewModel.CompareCommand.CanExecute(null));
                rows[4].IsPicked = false;
                Assert.Contains("5", viewModel.CompareText);

                library.Add(twin with { Name = "Newcomer" });
                RunUntil(() => viewModel.Twins.Count == 7);
                Assert.Equal(["Healer5", "Healer4", "Healer3", "Healer2", "Healer0"], viewModel.Twins.Where(static row => row.IsPicked).Select(static row => row.Name));

                viewModel.CompareCommand.Execute(null);
                Assert.True(viewModel.IsCompareTab);
                Assert.Equal(["Healer2", "Healer5", "Healer4", "Healer3", "Healer0"], viewModel.Comparison!.Columns.Select(static column => column.Name));
                viewModel.IsCompareTab = false;
                Assert.True(viewModel.IsCompareTab);
                viewModel.IsListTab = true;
                Assert.Equal((true, false), (viewModel.IsListTab, viewModel.IsCompareTab));
            }
            finally
            {
                if (Directory.Exists(folder))
                    Directory.Delete(folder, recursive: true);
            }
        });
    }

    // A snapshot's heart marks it as a favourite (filled) or not; the favourites tab lists the favourites (unticking the
    // others, so nothing unseen is compared or deleted), and its hearts take them off. The marks are kept beside the
    // snapshots, so a new window (or start) has them again.
    [Fact]
    public void Favourites_Are_Marked_Listed_And_Kept()
    {
        AvaloniaTestHost.Run(() =>
        {
            var folder = Path.Combine(Path.GetTempPath(), $"aion2heal-twins-{Guid.NewGuid():N}");
            try
            {
                using var localization = new LocalizationService(new LanguageService());
                using var twins = new DigitalTwinService(new HttpClient(new SilentWebsite()), TimeSpan.Zero);
                var library = new DigitalTwinLibrary(folder);
                var twin = DigitalTwinBuilderTests.Build();
                for (var i = 0; i < 3; i++)
                    library.Add(twin with { Name = $"Healer{i}", FetchedAt = twin.FetchedAt.AddHours(i) });
                using var viewModel = new DigitalTwinLibraryViewModel(library, twins, localization, new Dictionary<int, string>(), homeServerId: null);
                var load = viewModel.LoadAsync();
                RunUntil(() => load.IsCompleted);
                Assert.Equal(3, viewModel.ShownTwins.Count);
                Assert.All(viewModel.Twins, static row => Assert.False(row.IsFavourite));

                viewModel.Twins[1].ToggleFavouriteCommand.Execute(null);
                Assert.True(viewModel.Twins[1].IsFavourite);
                Assert.Same(viewModel.Twins, viewModel.ShownTwins);
                viewModel.Twins[0].IsPicked = true;
                viewModel.Twins[1].IsPicked = true;
                viewModel.IsFavouritesTab = true;
                Assert.True(viewModel.IsListShown);
                Assert.Equal(["Healer1"], viewModel.ShownTwins.Select(static row => row.Name));
                Assert.Null(viewModel.EmptyText);
                Assert.Equal(["Healer1"], viewModel.Twins.Where(static row => row.IsPicked).Select(static row => row.Name));
                Assert.Contains("1", viewModel.CompareText);

                using (var again = new DigitalTwinLibraryViewModel(library, twins, localization, new Dictionary<int, string>(), homeServerId: null))
                {
                    var reload = again.LoadAsync();
                    RunUntil(() => reload.IsCompleted);
                    Assert.Equal(["Healer1"], again.Twins.Where(static row => row.IsFavourite).Select(static row => row.Name));
                }

                viewModel.ShownTwins[0].ToggleFavouriteCommand.Execute(null);
                Assert.Empty(viewModel.ShownTwins);
                Assert.NotNull(viewModel.EmptyText);
                Assert.Empty(library.LoadFavourites());
            }
            finally
            {
                if (Directory.Exists(folder))
                    Directory.Delete(folder, recursive: true);
            }
        });
    }

    // The trash beside "Compare" asks first ("Delete 2 entries?"), the second click deletes every ticked snapshot, with its
    // favourite mark; ticking another one asks anew.
    [Fact]
    public void The_Ticked_Snapshots_Are_Deleted_Together_After_Asking()
    {
        AvaloniaTestHost.Run(() =>
        {
            var folder = Path.Combine(Path.GetTempPath(), $"aion2heal-twins-{Guid.NewGuid():N}");
            try
            {
                using var localization = new LocalizationService(new LanguageService());
                using var twins = new DigitalTwinService(new HttpClient(new SilentWebsite()), TimeSpan.Zero);
                var library = new DigitalTwinLibrary(folder);
                var twin = DigitalTwinBuilderTests.Build();
                for (var i = 0; i < 4; i++)
                    library.Add(twin with { Name = $"Healer{i}", FetchedAt = twin.FetchedAt.AddHours(i) });
                using var viewModel = new DigitalTwinLibraryViewModel(library, twins, localization, new Dictionary<int, string>(), homeServerId: null);
                var load = viewModel.LoadAsync();
                RunUntil(() => load.IsCompleted);
                Assert.False(viewModel.DeleteTickedCommand.CanExecute(null));

                var rows = viewModel.Twins.ToList();
                rows[0].ToggleFavouriteCommand.Execute(null);
                rows[0].IsPicked = true;
                rows[2].IsPicked = true;
                viewModel.DeleteTickedCommand.Execute(null);
                Assert.Contains("2", viewModel.DeleteTickedText);
                Assert.Equal(4, library.Load().Count);
                rows[3].IsPicked = true;
                Assert.Null(viewModel.DeleteTickedText);
                rows[3].IsPicked = false;

                viewModel.DeleteTickedCommand.Execute(null);
                viewModel.DeleteTickedCommand.Execute(null);
                Assert.Equal(["Healer2", "Healer0"], viewModel.Twins.Select(static row => row.Name));
                Assert.Equal(["Healer2", "Healer0"], library.Load().Select(static entry => entry.Twin.Name));
                Assert.Empty(library.LoadFavourites());
                Assert.Null(viewModel.DeleteTickedText);
                Assert.False(viewModel.DeleteTickedCommand.CanExecute(null));
            }
            finally
            {
                if (Directory.Exists(folder))
                    Directory.Delete(folder, recursive: true);
            }
        });
    }

    // Deleting the ticked snapshots changes the library once per file, but the list reloads once, after the last.
    [Fact]
    public void Deleting_Ticked_Snapshots_Reloads_The_List_Once()
    {
        AvaloniaTestHost.Run(() =>
        {
            var folder = Path.Combine(Path.GetTempPath(), $"aion2heal-twins-{Guid.NewGuid():N}");
            try
            {
                using var localization = new LocalizationService(new LanguageService());
                using var twins = new DigitalTwinService(new HttpClient(new SilentWebsite()), TimeSpan.Zero);
                var library = new DigitalTwinLibrary(folder);
                var twin = DigitalTwinBuilderTests.Build();
                for (var i = 0; i < 5; i++)
                    library.Add(twin with { Name = $"Healer{i}", FetchedAt = twin.FetchedAt.AddHours(i) });
                using var viewModel = new DigitalTwinLibraryViewModel(library, twins, localization, new Dictionary<int, string>(), homeServerId: null);
                var load = viewModel.LoadAsync();
                RunUntil(() => load.IsCompleted);
                var reloads = 0;
                viewModel.Twins.CollectionChanged += (_, change) =>
                {
                    if (change.Action == System.Collections.Specialized.NotifyCollectionChangedAction.Reset)
                        reloads++;
                };

                foreach (var row in viewModel.Twins.Take(3).ToList())
                    row.IsPicked = true;
                viewModel.DeleteTickedCommand.Execute(null);
                viewModel.DeleteTickedCommand.Execute(null);
                RunUntil(() => reloads > 0);
                // Time for any further reload to come in.
                var until = DateTime.UtcNow.AddMilliseconds(300);
                while (DateTime.UtcNow < until)
                {
                    Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                    Thread.Sleep(10);
                }

                Assert.Equal(1, reloads);
                Assert.Equal(["Healer1", "Healer0"], viewModel.Twins.Select(static row => row.Name));
            }
            finally
            {
                if (Directory.Exists(folder))
                    Directory.Delete(folder, recursive: true);
            }
        });
    }

    // Skill levels are compared among the snapshots of the reference's class (the others show a dash, and a section none
    // but the reference has is left out); the Daevanion boards by name, with the nodes open on each.
    [Fact]
    public void The_Comparison_Has_Skill_Levels_Of_One_Class_And_Daevanion_Boards()
    {
        AvaloniaTestHost.Run(() =>
        {
            var culture = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            try
            {
                using var localization = new LocalizationService(new LanguageService());
                var cleric = DigitalTwinBuilderTests.Build();
                var stronger = cleric with
                {
                    Name = "Stronger",
                    Skills = [.. cleric.Skills.Select(static skill => skill with { Level = skill.Level + 3 })],
                    Boards = [.. cleric.Boards.Select(static board => board with { Id = board.Id + 100, OpenNodes = board.OpenNodes + 5 })],
                };
                var gladiator = cleric with { Name = "Gladiator", ClassName = "Gladiator", Skills = [new TwinSkill(11020000, "Keen Strike", 17, "Active", true)] };
                var comparison = new TwinComparisonViewModel([cleric, stronger, gladiator], localization) { ShowDifference = true };

                Assert.Equal(["12", "+3", "–"], Texts(comparison, "Earth's Retribution"));
                Assert.Equal(["10", "+3", "–"], Texts(comparison, "Radiant Recovery"));
                Assert.DoesNotContain(comparison.Rows, static row => row.Label == "Keen Strike");
                // "Nezekan (of 88)" in English; the tests share the UI language, so by the board's name.
                var nezekan = comparison.Rows.Single(static row => !row.IsSection && row.Label.StartsWith("Nezekan", StringComparison.Ordinal));
                Assert.Contains("88", nezekan.Label);
                Assert.Equal(["62", "+5", "±0"], nezekan.Cells.Select(static cell => cell.Text));
                Assert.Equal([localization["Twin_ActiveSkills"], "Earth's Retribution", "Radiant Recovery"], SectionRows(comparison, 3));
                Assert.Equal(5, comparison.Rows.Count(static row => row.IsSection));

                // A skill has its icon; hovering its name shows what it does from level 1 to max, hovering a snapshot's level
                // of it the numbers at that level; the gladiator has a dash and nothing to hover.
                var retribution = comparison.Rows.Single(static row => row.Label == "Earth's Retribution");
                Assert.Equal("ICON_CL_SKILL_001.webp", retribution.IconAssetName);
                Assert.Same(retribution.Tip, retribution.Hover);
                Assert.False(string.IsNullOrEmpty(retribution.Tip!.Effect));
                Assert.DoesNotContain("Healy", retribution.Tip.EffectNote);
                Assert.Equal((true, true), (retribution.Cells[0].Tip!.EffectNote!.Contains("12", StringComparison.Ordinal), retribution.Cells[0].Tip!.EffectNote!.Contains("Healy", StringComparison.Ordinal)));
                Assert.Equal((true, true), (retribution.Cells[1].Tip!.EffectNote!.Contains("15", StringComparison.Ordinal), retribution.Cells[1].Tip!.EffectNote!.Contains("Stronger", StringComparison.Ordinal)));
                Assert.NotEqual(retribution.Cells[0].Tip!.Effect, retribution.Cells[1].Tip!.Effect);
                Assert.Same(retribution.Cells[1].Tip, retribution.Cells[1].Hover);
                Assert.Null(retribution.Cells[2].Hover);
                var level = comparison.Rows.First(static row => !row.IsSection);
                Assert.Equal((null, null), (level.IconAssetName, level.Tip));
                Assert.Equal(level.Label, level.Hover);

                // The gladiator as the reference: no other gladiator, no skills.
                comparison.Reference = comparison.Twins[2];
                Assert.Equal(4, comparison.Rows.Count(static row => row.IsSection));
                Assert.DoesNotContain(comparison.Rows, static row => row.Label == "Keen Strike");
            }
            finally
            {
                CultureInfo.CurrentCulture = culture;
            }
        });
    }

    // Less is better for a cooldown and an MP cost: -6% against the reference's -2% reads -4% in green, -1% +1% in red;
    // "Cooldown Reduction" stays better the more there is.
    [Fact]
    public void A_Lower_Cooldown_Or_MP_Cost_Reads_As_Better()
    {
        AvaloniaTestHost.Run(() =>
        {
            var culture = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            try
            {
                using var localization = new LocalizationService(new LanguageService());
                var comparison = new TwinComparisonViewModel(
                    [WithTotals("Reference", ("Cooldown%", -2), ("MP Cost%", -3), ("Cooldown Reduction%", 4)),
                        WithTotals("Faster", ("Cooldown%", -6), ("MP Cost%", -1), ("Cooldown Reduction%", 6))], localization)
                {
                    ShowDifference = true
                };

                Assert.Equal(["-2%", "-4%"], Texts(comparison, "Cooldown %"));
                Assert.True(Cells(comparison, "Cooldown %")[1].IsBetter);
                Assert.Equal(["-3%", "+2%"], Texts(comparison, "MP Cost %"));
                Assert.True(Cells(comparison, "MP Cost %")[1].IsWorse);
                Assert.True(Cells(comparison, "Cooldown Reduction %")[1].IsBetter);
            }
            finally
            {
                CultureInfo.CurrentCulture = culture;
            }
        });
    }

    // Raw, each snapshot's own values; with the difference on, the others as more or less than the reference: 2,054 Attack
    // against 2,000 reads +54 (green), 1,800 -200 (red), 10% against 9.9% +0.1%; the reference's own stay as they are, and
    // a stat a snapshot doesn't list counts as 0. Hovering shows what isn't shown and the change in percent. Another
    // reference goes first and is what the others are measured against.
    [Fact]
    public void The_Comparison_Shows_The_Others_As_Differences_To_The_Reference()
    {
        AvaloniaTestHost.Run(() =>
        {
            var culture = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            try
            {
                using var localization = new LocalizationService(new LanguageService());
                var comparison = new TwinComparisonViewModel(
                    [WithTotals("Reference", ("Attack", 2_000), ("Attack%", 9.9)), WithTotals("More", ("Attack", 2_054), ("Attack%", 10), ("Healing Boost", 5)),
                        WithTotals("Less", ("Attack", 1_800), ("Attack%", 9.9), ("Healing Boost", 7))], localization);

                Assert.Equal(["Reference", "More", "Less"], comparison.Columns.Select(static column => column.Name));
                Assert.Equal(["2,000", "2,054", "1,800"], Texts(comparison, "Attack"));
                Assert.Equal(["–", "5", "7"], Texts(comparison, "Healing Boost"));
                Assert.Equal("+54 (+2.7%)", Cells(comparison, "Attack")[1].Hint);
                Assert.Equal(5, comparison.Rows.Count(static row => row.IsSection));

                comparison.ShowDifference = true;
                Assert.Equal(["2,000", "+54", "-200"], Texts(comparison, "Attack"));
                Assert.Equal([(false, false), (true, false), (false, true)], Cells(comparison, "Attack").Select(static cell => (cell.IsBetter, cell.IsWorse)));
                Assert.Equal("2,054 (+2.7%)", Cells(comparison, "Attack")[1].Hint);
                Assert.Equal(["9.9%", "+0.1%", "±0%"], Texts(comparison, "Attack %"));
                Assert.Equal(["–", "+5", "+7"], Texts(comparison, "Healing Boost"));

                comparison.Reference = comparison.Twins[2];
                Assert.Equal(["Less", "Reference", "More"], comparison.Columns.Select(static column => column.Name));
                Assert.Equal(["1,800", "+200", "+254"], Texts(comparison, "Attack"));
                Assert.Equal(["7", "-7", "-2"], Texts(comparison, "Healing Boost"));
            }
            finally
            {
                CultureInfo.CurrentCulture = culture;
            }
        });
    }

    // Biggest differences first, in each section: by the change in percent averaged over the others (120, 140 and 80
    // against 100: (20% + 40% - 20%) / 3), a drop as much as a gain, a stat only the others have as +100% from each; equal
    // ones keep their order, and the shown values don't change.
    [Fact]
    public void The_Biggest_Differences_Go_First()
    {
        AvaloniaTestHost.Run(() =>
        {
            var culture = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            try
            {
                using var localization = new LocalizationService(new LanguageService());
                var comparison = new TwinComparisonViewModel(
                [
                    WithTotals("Reference", ("Attack", 100), ("Defense", 100), ("Evasion", 100), ("Block", 10), ("Accuracy", 100)),
                    WithTotals("First", ("Attack", 120), ("Defense", 100), ("Evasion", 50), ("Block", 12), ("Accuracy", 100), ("Healing Boost", 5)),
                    WithTotals("Second", ("Attack", 140), ("Defense", 100), ("Evasion", 50), ("Block", 12), ("Accuracy", 100)),
                    WithTotals("Third", ("Attack", 80), ("Defense", 100), ("Evasion", 50), ("Block", 12), ("Accuracy", 100), ("Healing Boost", 7)),
                ], localization)
                {
                    ShowDifference = true,
                };
                string[] Stats() => [.. SectionRows(comparison, 2)];

                Assert.Equal(["Attack", "Defense", "Evasion", "Block", "Accuracy", "Healing Boost"], Stats());
                Assert.Equal("120 (+20%)", Cells(comparison, "Attack")[1].Hint);

                comparison.SortByDifference = true;
                // Healing Boost 66.7%, Evasion -50%, Block 20%, Attack 13.3%, Defense and Accuracy 0.
                Assert.Equal(["Healing Boost", "Evasion", "Block", "Attack", "Defense", "Accuracy"], Stats());
                Assert.Equal(["100", "+20", "+40", "-20"], Texts(comparison, "Attack"));
                Assert.Equal(5, comparison.Rows.Count(static row => row.IsSection));

                comparison.SortByDifference = false;
                Assert.Equal(["Attack", "Defense", "Evasion", "Block", "Accuracy", "Healing Boost"], Stats());
            }
            finally
            {
                CultureInfo.CurrentCulture = culture;
            }
        });
    }

    // A click on a sum unfolds where it comes from: a line per source any of the snapshots has it from (the titles, each gear
    // slot, the magic stones, ...), the biggest difference first (always), each snapshot's part, shown like the sum: the
    // reference's own, with the difference on the others' as more or less than the reference's part. It stays unfolded
    // when the rows are made anew; lines without sources don't unfold.
    [Fact]
    public void A_Sum_Unfolds_To_Where_It_Comes_From()
    {
        AvaloniaTestHost.Run(() =>
        {
            var culture = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            try
            {
                using var localization = new LocalizationService(new LanguageService());
                static TwinItem Item(int slot, string name, double attack, double stone = 0) =>
                    new(slot, name, name, "Epic", 0, 0, [new TwinStatValue("Attack", attack, false)], [], stone > 0 ? [new TwinStatValue("Attack", stone, false)] : [], [], []);
                var reference = WithTotals("Reference", ("Attack", 580)) with
                {
                    Gear = [Item(1, "MainHand", 500), Item(7, "Ring1", 20, stone: 40)],
                    Titles = [new TwinTitle("Attack", "Golden Glow", ["Attack +20"])],
                    PrimaryStats = [],
                    Boards = [],
                };
                var other = WithTotals("Other", ("Attack", 480)) with { Gear = [Item(1, "MainHand", 450), Item(5, "Earring1", 30)], Titles = [], PrimaryStats = [], Boards = [] };
                var comparison = new TwinComparisonViewModel([reference, other], localization);
                TwinComparisonRow Attack() => comparison.Rows.Single(static row => !row.IsSection && row.Label == "Attack");
                string[][] Sources() => [.. Attack().Sources.Select(static source => (string[])[source.Label, .. source.Cells.Select(static cell => cell.Text)])];

                Assert.True(Attack().CanUnfold);
                Assert.False(comparison.Rows.First(static row => !row.IsSection).CanUnfold);
                Assert.Equal(("▸", false), (Attack().Fold, Attack().IsUnfolded));
                // All or nothing (±100%) before MainHand's -10%.
                Assert.Equal(
                    [["Titles", "20", "–"], ["Ring1", "20", "–"], ["Magic stones", "40", "–"], ["Earring1", "–", "30"], ["MainHand", "500", "450"]],
                    Sources());

                Attack().ToggleCommand.Execute(null);
                Assert.Equal(("▾", true), (Attack().Fold, Attack().IsUnfolded));
                comparison.ShowDifference = true;
                Assert.True(Attack().IsUnfolded);
                Assert.Equal(
                    [["Titles", "20", "-20"], ["Ring1", "20", "-20"], ["Magic stones", "40", "-40"], ["Earring1", "–", "+30"], ["MainHand", "500", "-50"]],
                    Sources());
                Assert.True(Attack().Sources[3].Cells[1].IsBetter);

                Attack().ToggleCommand.Execute(null);
                comparison.ShowDifference = false;
                Assert.False(Attack().IsUnfolded);
            }
            finally
            {
                CultureInfo.CurrentCulture = culture;
            }
        });
    }

    // A skill's level unfolds too: the levels put in with skill points (the level less the others), each gear slot and arcana
    // card kind adding to it (a card by the first word of its name, so Chalice lines up whatever the card), and Daevanion;
    // the biggest difference first.
    [Fact]
    public void A_Skill_Level_Unfolds_To_Points_Gear_Arcana_And_Daevanion()
    {
        AvaloniaTestHost.Run(() =>
        {
            var culture = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            try
            {
                using var localization = new LocalizationService(new LanguageService());
                static TwinItem Item(int slot, string slotName, string name, int levels) =>
                    new(slot, slotName, name, "Unique", 0, 0, [], [], [], [new TwinSkillBonus(17090000, "Light of Regeneration", levels)], []);
                var cleric = DigitalTwinBuilderTests.Build();
                var reference = cleric with
                {
                    Name = "Reference",
                    Skills = [new TwinSkill(17090000, "Light of Regeneration", 17, "Active", true, GearLevels: 4, DaevanionLevels: 4)],
                    Gear = [Item(13, "Ring1", "Enraged Kromede Ring", 1), Item(41, "Arcana1", "Chalice of Vigor", 3)],
                };
                var other = cleric with
                {
                    Name = "Other",
                    Skills = [new TwinSkill(17090000, "Light of Regeneration", 13, "Active", true, GearLevels: 2, DaevanionLevels: 3)],
                    Gear = [Item(13, "Ring1", "Enraged Kromede Ring", 1), Item(41, "Arcana1", "Chalice of Magic", 1)],
                };
                var comparison = new TwinComparisonViewModel([reference, other], localization) { ShowDifference = true };
                var row = comparison.Rows.Single(static row => !row.IsSection && row.Label == "Light of Regeneration");

                Assert.True(row.CanUnfold);
                // Chalice -66.7%, Daevanion -25%, points -11.1% (9 against 8), Ring1 the same.
                Assert.Equal(["arcana Chalice", "daevanion", "points", "slot 13"], row.Sources.Select(static source => source.Key));
                Assert.Equal([["3", "-2"], ["4", "-1"], ["9", "-1"], ["1", "±0"]], row.Sources.Select(static source => source.Cells.Select(static cell => cell.Text).ToArray()));
                Assert.Equal("Arcana: Chalice", row.Sources[0].Label);
                Assert.Equal(17, row.Sources.Sum(static source => double.Parse(source.Cells[0].Text, CultureInfo.InvariantCulture)));
            }
            finally
            {
                CultureInfo.CurrentCulture = culture;
            }
        });
    }

    // A snapshot's skills go in groups by kind, each under its title: actives, passives, stigmas (the website's "Dp"), then
    // any other kind, whatever order the website lists them in; each group keeps their order, and a kind the snapshot
    // doesn't have isn't shown.
    [Fact]
    public void A_Snapshot_s_Skills_Go_In_Groups_By_Kind()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var localization = new LocalizationService(new LanguageService());
            static string[][] Groups(DigitalTwinSheet sheet) => [.. sheet.Skills.Select(static group => (string[])[group.Title, .. group.Rows.Select(static row => row.Label)])];

            Assert.Equal(
                [[localization["Twin_ActiveSkills"], "Earth's Retribution", "Healing Light"], [localization["Twin_PassiveSkills"], "Warm Benediction"],
                    [localization["Twin_Stigmas"], "Benevolence", "Absolution"], [localization["Twin_OtherSkills"], "Odd One"]],
                Groups(DigitalTwinSheet.From(WithSkills("Mixed", MixedSkills), localization)));
            Assert.Equal([[localization["Twin_ActiveSkills"], "Earth's Retribution", "Radiant Recovery"]], Groups(DigitalTwinSheet.From(DigitalTwinBuilderTests.Build(), localization)));
        });
    }

    // With the kind in the group's title, a skill's second line only says that an active or a stigma isn't equipped; the
    // website marks no passive equipped (they can't be), so a passive never says so. Nothing to say, no second line.
    [Fact]
    public void A_Skill_s_Second_Line_Only_Says_It_Isn_t_Equipped()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var localization = new LocalizationService(new LanguageService());
            var twin = DigitalTwinBuilderTests.Build() with
            {
                Skills =
                [
                    new TwinSkill(17010000, "Earth's Retribution", 12, "Active", true), new TwinSkill(17100000, "Healing Light", 20, "Active", false),
                    new TwinSkill(17710000, "Warm Benediction", 15, "Passive", false), new TwinSkill(17160000, "Benevolence", 15, "Dp", true),
                    new TwinSkill(17290000, "Absolution", 18, "Dp", false),
                ],
            };

            var rows = DigitalTwinSheet.From(twin, localization).Skills.SelectMany(static group => group.Rows).ToArray();
            var notEquipped = localization["Twin_NotEquipped"];
            Assert.Equal([null, notEquipped, null, null, notEquipped], rows.Select(static row => row.Detail));
            Assert.Equal([false, true, false, false, true], rows.Select(static row => row.HasDetail));
        });
    }

    // The comparison's skills go in the same groups, each under a title of its own (no cells); a skill only another snapshot
    // has goes by that one's kind. Sorted by the biggest difference, each group is sorted within itself and the groups keep
    // their order: the skill only the other has (+100%) stays last.
    [Fact]
    public void The_Comparison_Groups_Skills_By_Kind()
    {
        AvaloniaTestHost.Run(() =>
        {
            var culture = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            try
            {
                using var localization = new LocalizationService(new LanguageService());
                var (active, passive, stigmas, other) = (localization["Twin_ActiveSkills"], localization["Twin_PassiveSkills"], localization["Twin_Stigmas"], localization["Twin_OtherSkills"]);
                var stronger = WithSkills("Stronger", [.. MixedSkills.Select(static skill => skill.Name is "Healing Light" or "Absolution" ? skill with { Level = skill.Level + 5 } : skill)]);
                var comparison = new TwinComparisonViewModel([WithSkills("Reference", MixedSkills[..^1]), stronger], localization) { ShowDifference = true };

                Assert.Equal([active, "Earth's Retribution", "Healing Light", passive, "Warm Benediction", stigmas, "Benevolence", "Absolution", other, "Odd One"], SectionRows(comparison, 3));
                var title = comparison.Rows.Single(row => row.Label == passive);
                Assert.Equal((true, false, false), (title.IsGroup, title.IsSection, title.IsLine));
                Assert.Empty(title.Cells);
                Assert.Equal(["20", "+5"], Texts(comparison, "Healing Light"));
                Assert.Equal(["–", "+1"], Texts(comparison, "Odd One"));

                comparison.SortByDifference = true;
                Assert.Equal([active, "Healing Light", "Earth's Retribution", passive, "Warm Benediction", stigmas, "Absolution", "Benevolence", other, "Odd One"], SectionRows(comparison, 3));
            }
            finally
            {
                CultureInfo.CurrentCulture = culture;
            }
        });
    }

    // A skill the game sent a level for in a fight is at that level, seen (in italics): the website's text where it's the
    // same, else the number with "Website: 10 (2 from gear)" under the name, before "not equipped"; its hover text has the
    // numbers at it and names the fight, then the website's level. A stigma the website gives as 0 shows its level too;
    // one seen at 1 is as before, and so is every skill without seen levels. The summary says which fight. A skill seen
    // at the website's level that the website lists as not equipped reads "Website: not equipped": it was in use.
    [Fact]
    public void A_Snapshot_s_Skills_Show_The_Levels_Seen_In_A_Fight()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var localization = new LocalizationService(new LanguageService());
            var culture = CultureInfo.CurrentCulture;
            var twin = DigitalTwinBuilderTests.Build() with
            {
                Skills =
                [
                    new TwinSkill(17010000, "Earth's Retribution", 12, "Active", true, DaevanionLevels: 1), new TwinSkill(17120000, "Radiant Recovery", 10, "Active", false, GearLevels: 2),
                    new TwinSkill(17100000, "Healing Light", 20, "Active", true), new TwinSkill(17290000, "Absolution", 0, "Dp", true),
                    new TwinSkill(17160000, "Benevolence", 15, "Dp", false),
                ],
            };
            var at = new DateTimeOffset(2026, 11, 18, 20, 40, 0, TimeSpan.Zero);
            var seen = new SeenSkillLevels(at, new Dictionary<int, int> { [17010000] = 12, [17120000] = 12, [17100000] = 1, [17290000] = 20, [17160000] = 15 });
            string Website(string level) => string.Format(culture, localization["Twin_WebsiteLevel"], level);
            string Note(int level, string website) => string.Format(culture, localization["Twin_SeenLevelTip"], level, "Healy", at.ToLocalTime()) + Environment.NewLine + Website(website);

            var plain = DigitalTwinSheet.From(twin, localization);
            var before = plain.Skills.SelectMany(static group => group.Rows).ToArray();
            var sheet = DigitalTwinSheet.From(twin, localization, seen);
            var rows = sheet.Skills.SelectMany(static group => group.Rows).ToArray();

            Assert.Equal((before[0].Value, null, true, Note(12, before[0].Value)), (rows[0].Value, rows[0].Detail, rows[0].IsSeen, rows[0].Tip!.EffectNote));
            Assert.Equal(("12", Website(before[1].Value) + " · " + localization["Twin_NotEquipped"], true, Note(12, before[1].Value)),
                (rows[1].Value, rows[1].Detail, rows[1].IsSeen, rows[1].Tip!.EffectNote));
            Assert.Equal(SkillEffects.Get(17120000)!.At(12), rows[1].Tip!.Effect);
            Assert.Equal(before[2], rows[2]);
            Assert.False(rows[2].IsSeen);
            Assert.Equal(("20", Website("0"), true), (rows[3].Value, rows[3].Detail, rows[3].IsSeen));
            Assert.Equal((before[4].Value, Website(localization["Twin_NotEquipped"]), true), (rows[4].Value, rows[4].Detail, rows[4].IsSeen));
            Assert.Equal(plain.Summary + " · " + string.Format(culture, localization["Twin_SeenSummary"], at.ToLocalTime()), sheet.Summary);
            Assert.All(before, static row => Assert.False(row.IsSeen));

            var none = DigitalTwinSheet.From(twin, localization, new SeenSkillLevels(at, new Dictionary<int, int>()));
            Assert.Equal(before, none.Skills.SelectMany(static group => group.Rows));
            Assert.Equal(plain.Summary, none.Summary);
        });
    }

    // A stigma the fight only gave a range for is in italics too. The website's 17 inside 15–19 stays, "Fight: 15–19"
    // under the name (then "Website: not equipped" where it says so), and the hover text has the numbers at 17; the
    // website's 12 outside it reads "15–19" with "Website: 12" under the name (then "not equipped"), the numbers from level
    // 1 to max; an open range reads "20+". The hover text names the fight and the range. A level the fight sent wins over
    // a range. Ranges alone name the fight in the summary too; without the fight's levels (the setting off), the
    // website's as before.
    [Fact]
    public void A_Snapshot_s_Stigmas_Show_The_Fight_s_Level_Ranges()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var localization = new LocalizationService(new LanguageService());
            var culture = CultureInfo.CurrentCulture;
            var twin = DigitalTwinBuilderTests.Build() with
            {
                Skills =
                [
                    new TwinSkill(17410000, "Inside", 17, "Dp", true), new TwinSkill(17160000, "Outside", 12, "Dp", false), new TwinSkill(17290000, "Open inside", 20, "Dp", true),
                    new TwinSkill(17430000, "Open outside", 12, "Dp", true), new TwinSkill(17440000, "Level sent", 10, "Dp", true),
                    new TwinSkill(17420000, "Inside not equipped", 16, "Dp", false),
                ],
            };
            var at = new DateTimeOffset(2026, 11, 18, 20, 40, 0, TimeSpan.Zero);
            var seen = new SeenSkillLevels(at, new Dictionary<int, int> { [17440000] = 14 })
            {
                Ranges = new Dictionary<int, SeenLevelRange>
                {
                    [17410000] = new(15, 19), [17160000] = new(15, 19), [17290000] = new(20, null), [17430000] = new(20, null), [17440000] = new(15, 19), [17420000] = new(15, 19),
                },
            };
            string Website(string level) => string.Format(culture, localization["Twin_WebsiteLevel"], level);
            string Fight(string range) => string.Format(culture, localization["Twin_SeenRange"], range);
            string RangeNote(string range) => string.Format(culture, localization["Twin_SeenRangeTip"], range, at.ToLocalTime());

            var plain = DigitalTwinSheet.From(twin, localization);
            var sheet = DigitalTwinSheet.From(twin, localization, seen);
            var rows = sheet.Skills.SelectMany(static group => group.Rows).ToArray();

            Assert.Equal(("17", Fight("15–19"), true), (rows[0].Value, rows[0].Detail, rows[0].IsSeen));
            Assert.Equal(string.Format(culture, localization["GroupFrame_EffectLevel"], 17, "Healy") + Environment.NewLine + RangeNote("15–19"), rows[0].Tip!.EffectNote);
            Assert.Equal(SkillEffects.Get(17410000)!.At(17), rows[0].Tip!.Effect);
            Assert.Equal(("15–19", Website("12") + " · " + localization["Twin_NotEquipped"], true), (rows[1].Value, rows[1].Detail, rows[1].IsSeen));
            Assert.Equal(string.Format(culture, localization["GroupFrame_EffectLevels"], SkillEffects.Get(17160000)!.MaxLevel) + Environment.NewLine + RangeNote("15–19") +
                Environment.NewLine + Website("12"), rows[1].Tip!.EffectNote);
            Assert.Equal(SkillEffects.Get(17160000)!.Text, rows[1].Tip!.Effect);
            Assert.Equal(("20", Fight("20+"), true), (rows[2].Value, rows[2].Detail, rows[2].IsSeen));
            Assert.Equal(("20+", Website("12"), true), (rows[3].Value, rows[3].Detail, rows[3].IsSeen));
            Assert.Equal(("14", Website("10"), true), (rows[4].Value, rows[4].Detail, rows[4].IsSeen));
            Assert.StartsWith(string.Format(culture, localization["Twin_SeenLevelTip"], 14, "Healy", at.ToLocalTime()), rows[4].Tip!.EffectNote);
            Assert.Equal(("16", Fight("15–19") + " · " + Website(localization["Twin_NotEquipped"])), (rows[5].Value, rows[5].Detail));
            Assert.Equal(plain.Summary + " · " + string.Format(culture, localization["Twin_SeenSummary"], at.ToLocalTime()), sheet.Summary);

            Assert.Equal(sheet.Summary, DigitalTwinSheet.From(twin, localization, new SeenSkillLevels(at, new Dictionary<int, int>()) { Ranges = seen.Ranges }).Summary);
            Assert.Equal(["17", "12", "20", "12", "10", "16"], plain.Skills.SelectMany(static group => group.Rows).Select(static row => row.Value));
            Assert.All(plain.Skills.SelectMany(static group => group.Rows), static row => Assert.False(row.IsSeen));
        });
    }

    // With the levels the game sent for each snapshot's player in their last fight, the comparison's skills go by them
    // where there's one (in italics; on hover the numbers at it, the fight and the website's level), and so do the
    // difference and the sorting: seen 21 against the reference's seen 19 reads +2. Set later, the rows are made anew;
    // taken away, the website's levels are back.
    [Fact]
    public void The_Comparison_Goes_By_The_Levels_Seen_In_A_Fight()
    {
        AvaloniaTestHost.Run(() =>
        {
            var culture = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            try
            {
                using var localization = new LocalizationService(new LanguageService());
                var (active, passive) = (localization["Twin_ActiveSkills"], localization["Twin_PassiveSkills"]);
                var at = new DateTimeOffset(2026, 11, 18, 20, 40, 0, TimeSpan.Zero);
                var comparison = new TwinComparisonViewModel([WithSkills("Reference", MixedSkills), WithSkills("Other", MixedSkills)], localization)
                {
                    ShowDifference = true,
                    SortByDifference = true,
                };
                Assert.Equal(["20", "±0"], Texts(comparison, "Healing Light"));
                Assert.Equal([active, "Earth's Retribution", "Healing Light", passive], SectionRows(comparison, 3)[..4]);
                var rows = comparison.Rows;

                comparison.SeenOf = twin => new SeenSkillLevels(at, twin.Name == "Other"
                    ? new Dictionary<int, int> { [17100000] = 21, [17010000] = 12 }
                    : new Dictionary<int, int> { [17100000] = 19 });

                Assert.NotSame(rows, comparison.Rows);
                Assert.Equal(["19", "+2"], Texts(comparison, "Healing Light"));
                Assert.Equal([true, true], Cells(comparison, "Healing Light").Select(static cell => cell.IsSeen));
                Assert.Equal(["12", "±0"], Texts(comparison, "Earth's Retribution"));
                Assert.Equal([false, true], Cells(comparison, "Earth's Retribution").Select(static cell => cell.IsSeen));
                Assert.Equal([active, "Healing Light", "Earth's Retribution", passive], SectionRows(comparison, 3)[..4]);
                var tip = Cells(comparison, "Healing Light")[1].Tip!;
                Assert.Same(tip, Cells(comparison, "Healing Light")[1].Hover);
                Assert.Equal(string.Format(localization["Twin_SeenLevelTip"], 21, "Other", at.ToLocalTime()) + Environment.NewLine + string.Format(localization["Twin_WebsiteLevel"], "20"),
                    tip.EffectNote);
                Assert.Equal(SkillEffects.Get(17100000)!.At(21), tip.Effect);

                comparison.SeenOf = null;
                Assert.Equal(["20", "±0"], Texts(comparison, "Healing Light"));
                Assert.All(comparison.Rows.SelectMany(static row => row.Cells), static cell => Assert.False(cell.IsSeen));
            }
            finally
            {
                CultureInfo.CurrentCulture = culture;
            }
        });
    }

    // A stigma the fight gave a range for compares as the website's level taken into the range: the other's Absolution
    // (website 18) at 20+ counts as 20, its Benevolence (website 15) at 10–14 as 14, so Absolution's difference is the
    // biggest. Each shows as on the twin's tab, the range where the website's level is outside it, with the same hover
    // text; a range has no single difference, so its cell shows it and, where the reference shows one, the others show
    // their values, neither better nor worse. Inside the range the website's level is shown and compared as before.
    [Fact]
    public void The_Comparison_Shows_A_Stigma_s_Range_And_Sorts_By_It()
    {
        AvaloniaTestHost.Run(() =>
        {
            var culture = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            try
            {
                using var localization = new LocalizationService(new LanguageService());
                var (active, passive, stigmas, other) = (localization["Twin_ActiveSkills"], localization["Twin_PassiveSkills"], localization["Twin_Stigmas"], localization["Twin_OtherSkills"]);
                var at = new DateTimeOffset(2026, 11, 18, 20, 40, 0, TimeSpan.Zero);
                var comparison = new TwinComparisonViewModel([WithSkills("Reference", MixedSkills), WithSkills("Other", MixedSkills)], localization)
                {
                    ShowDifference = true,
                    SortByDifference = true,
                    SeenOf = twin => twin.Name == "Other"
                        ? new SeenSkillLevels(at, new Dictionary<int, int>()) { Ranges = new Dictionary<int, SeenLevelRange> { [17290000] = new(20, null), [17160000] = new(10, 14) } }
                        : null,
                };

                Assert.Equal([active, "Earth's Retribution", "Healing Light", passive, "Warm Benediction", stigmas, "Absolution", "Benevolence", other, "Odd One"],
                    SectionRows(comparison, 3));
                Assert.Equal(["18", "20+"], Texts(comparison, "Absolution"));
                Assert.Equal(["15", "10–14"], Texts(comparison, "Benevolence"));
                Assert.All(Cells(comparison, "Absolution").Concat(Cells(comparison, "Benevolence")), static cell => Assert.Equal(0, cell.Change));
                Assert.Equal([false, true], Cells(comparison, "Absolution").Select(static cell => cell.IsSeen));
                var sheetRow = DigitalTwinSheet.SkillRow(comparison.Twins[1].Twin.Skills.Single(static skill => skill.Id == 17290000), comparison.Twins[1].Twin,
                    comparison.SeenOf!(comparison.Twins[1].Twin), localization);
                Assert.Equal(sheetRow.Tip, Cells(comparison, "Absolution")[1].Tip);
                Assert.Equal(["20", "±0"], Texts(comparison, "Healing Light"));

                // Against a reference shown as a range, the others show their values.
                comparison.Reference = comparison.Twins[1];
                Assert.Equal(["20+", "18"], Texts(comparison, "Absolution"));
                Assert.Equal(0, Cells(comparison, "Absolution")[1].Change);

                // Inside the range: the website's level, a difference as before.
                comparison.Reference = comparison.Twins[0];
                comparison.SeenOf = twin => twin.Name == "Other"
                    ? new SeenSkillLevels(at, new Dictionary<int, int>()) { Ranges = new Dictionary<int, SeenLevelRange> { [17290000] = new(15, 19) } }
                    : null;
                Assert.Equal(["18", "±0"], Texts(comparison, "Absolution"));
                Assert.Equal([false, true], Cells(comparison, "Absolution").Select(static cell => cell.IsSeen));
                Assert.Equal([stigmas, "Benevolence", "Absolution"], SectionRows(comparison, 3)[5..8]);
            }
            finally
            {
                CultureInfo.CurrentCulture = culture;
            }
        });
    }

    // Two of a player's own snapshots go by the website, whatever their last fight sent: 18, then 21, reads +3. The other
    // player beside them keeps the level seen (21 over the website's 20).
    [Fact]
    public void A_Player_s_Own_Snapshots_Compare_By_The_Website()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var localization = new LocalizationService(new LanguageService());
            var older = WithSkills("Healy", (17100000, "Healing Light", "Active", 18));
            var comparison = new TwinComparisonViewModel([older, WithSkills("Healy", (17100000, "Healing Light", "Active", 21)) with { FetchedAt = older.FetchedAt.AddDays(30) },
                WithSkills("Other", (17100000, "Healing Light", "Active", 20))], localization)
            {
                ShowDifference = true,
                SeenOf = static _ => new SeenSkillLevels(DateTimeOffset.Now, new Dictionary<int, int> { [17100000] = 21 }),
            };

            Assert.Equal(["18", "+3", "+3"], Texts(comparison, "Healing Light"));
            Assert.Equal([false, false, true], Cells(comparison, "Healing Light").Select(static cell => cell.IsSeen));
        });
    }

    // The website lists one of a player's three skill setups. A fight that shows stigmas the website's setup doesn't use
    // (Prayer of Amplification and Earth Punishment, equipped at 0 there) was fought with another: each stigma the
    // website's setup uses that the fight didn't show (Absolution, Benevolence, Yustiel's Power) is at 0, in italics, with
    // the website's level under the name and on hover the numbers from level 1 to max, why, and the website's level. Light
    // of Protection, shown by the fight too, keeps its level, Salvation (not equipped, not shown) stays as it is, and
    // Healing Light goes by the fight as before. The comparison takes them as 0, 20 below the website's 20 beside them,
    // with the same hover text.
    [Fact]
    public void A_Fight_With_Another_Setup_Puts_The_Website_s_Other_Stigmas_At_0()
    {
        AvaloniaTestHost.Run(() =>
        {
            var culture = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            try
            {
                using var localization = new LocalizationService(new LanguageService());
                var at = new DateTimeOffset(2026, 11, 18, 20, 40, 0, TimeSpan.Zero);
                var seen = new SeenSkillLevels(at, new Dictionary<int, int> { [17430000] = 20, [17400000] = 20, [17410000] = 15, [17100000] = 21 });
                string Website(string level) => string.Format(localization["Twin_WebsiteLevel"], level);

                var sheet = DigitalTwinSheet.From(WithWebsiteSetup("Abcd"), localization, seen);

                Assert.Equal(
                [
                    ("Absolution", "0", Website("20"), true), ("Benevolence", "0", Website("20"), true), ("Light of Protection", "15", null, true),
                    ("Yustiel's Power", "0", Website("10"), true), ("Prayer of Amplification", "20", Website("0"), true), ("Earth Punishment", "20", Website("0"), true),
                    ("Salvation", "15", localization["Twin_NotEquipped"], false),
                ], Stigmas(sheet, localization));
                var rows = sheet.Skills.SelectMany(static group => group.Rows).ToArray();
                Assert.Equal(("21", true), (rows[0].Value, rows[0].IsSeen));
                var tip = rows.Single(static row => row.Label == "Absolution").Tip!;
                Assert.Equal(string.Format(localization["GroupFrame_EffectLevels"], SkillEffects.Get(17290000)!.MaxLevel) + Environment.NewLine +
                    string.Format(localization["Twin_OtherSetupTip"], at.ToLocalTime()) + Environment.NewLine + Website("20"), tip.EffectNote);
                Assert.Equal(SkillEffects.Get(17290000)!.Text, tip.Effect);

                var comparison = new TwinComparisonViewModel([WithWebsiteSetup("Efgh"), WithWebsiteSetup("Abcd")], localization)
                {
                    ShowDifference = true,
                    SeenOf = twin => twin.Name == "Abcd" ? seen : null,
                };
                Assert.Equal(["20", "-20"], Texts(comparison, "Absolution"));
                Assert.Equal(["10", "-10"], Texts(comparison, "Yustiel's Power"));
                Assert.Equal(["0", "+20"], Texts(comparison, "Prayer of Amplification"));
                Assert.Equal(["15", "±0"], Texts(comparison, "Light of Protection"));
                Assert.Equal([false, true], Cells(comparison, "Absolution").Select(static cell => cell.IsSeen));
                Assert.Equal(tip, Cells(comparison, "Absolution")[1].Tip);
            }
            finally
            {
                CultureInfo.CurrentCulture = culture;
            }
        });
    }

    // A fight that shows only stigmas of the website's setup (Light of Protection at 15, or Absolution by a range its 20
    // is inside), or no stigma, may have been fought with that setup: none is at 0. Without the fight's levels (the
    // setting off) all are the website's, and so are a player's own snapshots compared, whatever the fight showed.
    [Fact]
    public void A_Fight_Showing_Only_The_Website_s_Stigmas_Puts_None_At_0()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var localization = new LocalizationService(new LanguageService());
            var at = new DateTimeOffset(2026, 11, 18, 20, 40, 0, TimeSpan.Zero);
            var twin = WithWebsiteSetup("Abcd");
            string[] Values(SeenSkillLevels? seen) => [.. Stigmas(DigitalTwinSheet.From(twin, localization, seen), localization).Select(static row => row.Value)];
            string[] website = ["20", "20", "15", "10", "0", "0", "15"];

            Assert.Equal(website, Values(null));
            Assert.Equal(website, Values(new SeenSkillLevels(at, new Dictionary<int, int> { [17410000] = 15, [17100000] = 21 })));
            Assert.Equal(website, Values(new SeenSkillLevels(at, new Dictionary<int, int>()) { Ranges = new Dictionary<int, SeenLevelRange> { [17290000] = new(20, null) } }));
            Assert.Equal(website, Values(new SeenSkillLevels(at, new Dictionary<int, int> { [17100000] = 21 })));

            var otherSetup = new SeenSkillLevels(at, new Dictionary<int, int> { [17430000] = 20 });
            var own = new TwinComparisonViewModel([twin, twin with { FetchedAt = twin.FetchedAt.AddDays(30) }], localization) { SeenOf = _ => otherSetup };
            Assert.Equal(["20", "20"], Texts(own, "Absolution"));
            var setOff = new TwinComparisonViewModel([WithWebsiteSetup("Efgh"), twin], localization);
            Assert.Equal(["20", "20"], Texts(setOff, "Absolution"));
        });
    }

    // A range shows a stigma as a level does: Prayer of Amplification at 15–19 (0 on the website) puts the four stigmas of
    // the website's setup at 0. So does Salvation seen at 15, which the website doesn't equip; it reads "Website: not
    // equipped" as before.
    [Fact]
    public void A_Range_Or_A_Stigma_The_Website_Doesn_t_Equip_Shows_Another_Setup_Too()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var localization = new LocalizationService(new LanguageService());
            var at = new DateTimeOffset(2026, 11, 18, 20, 40, 0, TimeSpan.Zero);
            var twin = WithWebsiteSetup("Abcd");
            (string, bool)[] Values(SeenSkillLevels seen) => [.. Stigmas(DigitalTwinSheet.From(twin, localization, seen), localization).Select(static row => (row.Value, row.IsSeen))];

            Assert.Equal([("0", true), ("0", true), ("0", true), ("0", true), ("15–19", true), ("0", false), ("15", false)],
                Values(new SeenSkillLevels(at, new Dictionary<int, int>()) { Ranges = new Dictionary<int, SeenLevelRange> { [17430000] = new(15, 19) } }));

            var sheet = DigitalTwinSheet.From(twin, localization, new SeenSkillLevels(at, new Dictionary<int, int> { [17270000] = 15 }));
            Assert.Equal(
            [
                ("Absolution", "0", true), ("Benevolence", "0", true), ("Light of Protection", "0", true), ("Yustiel's Power", "0", true),
                ("Prayer of Amplification", "0", false), ("Earth Punishment", "0", false), ("Salvation", "15", true),
            ], Stigmas(sheet, localization).Select(static row => (row.Label, row.Value, row.IsSeen)));
            Assert.Equal(string.Format(localization["Twin_WebsiteLevel"], localization["Twin_NotEquipped"]), Stigmas(sheet, localization).Last().Detail);
        });
    }

    // With "Use last battle's skill levels" (on at first), the library's twin and comparison tabs take a skill's level from
    // the last boss fight seen with the snapshot's player (seen-levels.txt): Healy's Healing Light at 22 over the
    // website's 20, in italics. Off, the website's levels are back, the comparison's reference and difference as they
    // were; on again, the seen ones.
    [Fact]
    public void The_Twin_And_Comparison_Tabs_Show_The_Levels_Seen_In_The_Last_Fight()
    {
        AvaloniaTestHost.Run(() =>
        {
            var folder = Path.Combine(Path.GetTempPath(), $"aion2heal-twins-{Guid.NewGuid():N}");
            var culture = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            try
            {
                var (localization, _) = ViewTestServices.Get();
                using var twins = new DigitalTwinService(new HttpClient(new SilentWebsite()), TimeSpan.Zero);
                var settingsService = new Cloris.Aion2Flow.Services.Settings.SettingsService(Path.Combine(folder, "settings.json"));
                using var uiScale = new UiScaleService(settingsService);
                var settings = new SettingsFlyoutViewModel(localization, new LanguageService(), settingsService, new PlayerNameDisplayService(settingsService, localization), uiScale,
                    new AppUpdateService(), new ProcessForegroundWatcher(), new Cloris.Aion2Flow.Services.Hotkeys.GlobalHotkeyService());
                var library = new DigitalTwinLibrary(Path.Combine(folder, "twins"));
                var healy = WithSkills("Healy", MixedSkills);
                library.Add(healy);
                library.Add(WithSkills("Other", MixedSkills) with { FetchedAt = healy.FetchedAt.AddHours(1) });
                library.RememberSeenLevels([(healy.ServerId, "HEALY", new Dictionary<int, int> { [17100000] = 22 }, new Dictionary<int, SeenLevelRange>())], DateTimeOffset.Now);
                using var viewModel = new DigitalTwinLibraryViewModel(library, twins, localization, new Dictionary<int, string>(), homeServerId: null, settings: settings);
                var load = viewModel.LoadAsync();
                RunUntil(() => load.IsCompleted);
                var (healyRow, otherRow) = (viewModel.Twins.Single(static row => row.Name == "Healy"), viewModel.Twins.Single(static row => row.Name == "Other"));
                (string, bool) Light()
                {
                    var row = viewModel.OpenedTwin!.Skills.SelectMany(static group => group.Rows).Single(static row => row.Label == "Healing Light");
                    return (row.Value, row.IsSeen);
                }

                healyRow.OpenCommand.Execute(null);
                Assert.Equal(("22", true), Light());
                otherRow.IsPicked = true;
                healyRow.IsPicked = true;
                viewModel.CompareCommand.Execute(null);
                var comparison = viewModel.Comparison!;
                comparison.ShowDifference = true;
                Assert.Equal(["20", "+2"], Texts(comparison, "Healing Light"));
                Assert.Equal([false, true], Cells(comparison, "Healing Light").Select(static cell => cell.IsSeen));

                settings.UseSeenSkillLevels = false;
                Assert.Equal(("20", false), Light());
                Assert.Same(comparison, viewModel.Comparison);
                Assert.Equal(("Other", true), (comparison.Reference!.Name, comparison.ShowDifference));
                Assert.Equal(["20", "±0"], Texts(comparison, "Healing Light"));

                settings.UseSeenSkillLevels = true;
                Assert.Equal(("22", true), Light());
                Assert.Equal(["20", "+2"], Texts(comparison, "Healing Light"));
            }
            finally
            {
                CultureInfo.CurrentCulture = culture;
                if (Directory.Exists(folder))
                    Directory.Delete(folder, recursive: true);
            }
        });
    }

    // The tutorial's made-up twin opens as it is (no fight is ever seen with her); compared with the player's own, theirs
    // goes by their last fight.
    [Fact]
    public void The_Tutorial_Twin_Opens_As_It_Is_Beside_Your_Seen_Levels()
    {
        AvaloniaTestHost.Run(() =>
        {
            var folder = Path.Combine(Path.GetTempPath(), $"aion2heal-twins-{Guid.NewGuid():N}");
            try
            {
                using var localization = new LocalizationService(new LanguageService());
                using var twins = new DigitalTwinService(new HttpClient(new SilentWebsite()), TimeSpan.Zero);
                var library = new DigitalTwinLibrary(folder);
                var (cat, own) = (TutorialTwin.Create(DateTimeOffset.Now), WithSkills("Healy", MixedSkills));
                library.RememberSeenLevels([(own.ServerId, own.Name, new Dictionary<int, int> { [17100000] = 22 }, new Dictionary<int, SeenLevelRange>())], DateTimeOffset.Now);
                using var viewModel = new DigitalTwinLibraryViewModel(library, twins, localization, new Dictionary<int, string>(), homeServerId: null);

                viewModel.ShowTutorial(cat, own);

                Assert.Equal(DigitalTwinSheet.From(cat, localization).Skills.SelectMany(static group => group.Rows), viewModel.OpenedTwin!.Skills.SelectMany(static group => group.Rows));
                viewModel.Comparison!.ShowDifference = false;
                var light = Cells(viewModel.Comparison, "Healing Light")[1];
                Assert.Equal(("22", true), (light.Text, light.IsSeen));
            }
            finally
            {
                if (Directory.Exists(folder))
                    Directory.Delete(folder, recursive: true);
            }
        });
    }

    // A cleric's skills as the website might list them, the kinds mixed: actives, a passive, stigmas ("Dp") and one
    // without a category.
    private static readonly (int Id, string Name, string Category, int Level)[] MixedSkills =
    [
        (17160000, "Benevolence", "Dp", 15), (17010000, "Earth's Retribution", "Active", 12), (17710000, "Warm Benediction", "Passive", 15),
        (17100000, "Healing Light", "Active", 20), (17290000, "Absolution", "Dp", 18), (17990000, "Odd One", "", 1),
    ];

    // A cleric with just these skills, all equipped.
    private static DigitalTwin WithSkills(string name, params (int Id, string Name, string Category, int Level)[] skills) =>
        DigitalTwinBuilderTests.Build() with { Name = name, Skills = [.. skills.Select(static skill => new TwinSkill(skill.Id, skill.Name, skill.Level, skill.Category, true))] };

    // A cleric whose setup on the website uses Absolution, Benevolence, Light of Protection and Yustiel's Power; it marks
    // Prayer of Amplification and Earth Punishment equipped at 0, and Salvation not equipped. Healing Light: an active.
    private static DigitalTwin WithWebsiteSetup(string name) =>
        DigitalTwinBuilderTests.Build() with
        {
            Name = name,
            Skills =
            [
                new TwinSkill(17100000, "Healing Light", 20, "Active", true), new TwinSkill(17290000, "Absolution", 20, "Dp", true),
                new TwinSkill(17160000, "Benevolence", 20, "Dp", true), new TwinSkill(17410000, "Light of Protection", 15, "Dp", true),
                new TwinSkill(17420000, "Yustiel's Power", 10, "Dp", true), new TwinSkill(17430000, "Prayer of Amplification", 0, "Dp", true),
                new TwinSkill(17400000, "Earth Punishment", 0, "Dp", true), new TwinSkill(17270000, "Salvation", 15, "Dp", false),
            ],
        };

    // A snapshot's stigmas as their lines read: name, value, the line under the name, in italics or not.
    private static (string Label, string Value, string? Detail, bool IsSeen)[] Stigmas(DigitalTwinSheet sheet, LocalizationService localization) =>
        [.. sheet.Skills.Single(group => group.Title == localization["Twin_Stigmas"]).Rows.Select(static row => (row.Label, row.Value, row.Detail, row.IsSeen))];

    // A snapshot with just these sums ("Attack%": Attack as a percentage).
    private static DigitalTwin WithTotals(string name, params (string Stat, double Value)[] totals) =>
        DigitalTwinBuilderTests.Build() with
        {
            Name = name,
            Totals = [.. totals.Select(static total => new TwinStatTotal(total.Stat.TrimEnd('%'), total.Value, total.Stat.EndsWith('%'), []))],
        };

    // The labels of a section's rows, its groups' titles among them (0: overview, 1: base stats, 2: the sums, then skills or
    // boards).
    private static List<string> SectionRows(TwinComparisonViewModel comparison, int section)
    {
        var labels = new List<string>();
        var current = -1;
        foreach (var row in comparison.Rows)
        {
            if (row.IsSection)
                current++;
            else if (current == section)
                labels.Add(row.Label);
        }

        return labels;
    }

    private static TwinComparisonCell[] Cells(TwinComparisonViewModel comparison, string stat) =>
        comparison.Rows.Single(row => !row.IsSection && row.Label == stat).Cells;

    private static string[] Texts(TwinComparisonViewModel comparison, string stat) => [.. Cells(comparison, stat).Select(static cell => cell.Text)];

    private static void RunUntil(Func<bool> done)
    {
        var until = DateTime.UtcNow.AddSeconds(10);
        while (!done() && DateTime.UtcNow < until)
        {
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            Thread.Sleep(10);
        }

        Assert.True(done());
    }

    // Open (minimized too) or not, for the meter's navigation button, which is gold while it is: told on opening and on
    // closing. Its "Update myself on overlay start" is the setting, off at first, both ways, and so is its "Use last
    // battle's skill levels", on at first. Its gear opens the settings at the library's tab, named on hover; minimized, the
    // gear goes with the body and the hand stays. Every button but the tabs explains itself on hover (Add manually and its
    // line's button among them).
    [Fact]
    public void The_Library_Says_When_It_Opens_And_Closes()
    {
        AvaloniaTestHost.Run(() =>
        {
            var folder = Path.Combine(Path.GetTempPath(), $"aion2heal-twins-{Guid.NewGuid():N}");
            var (localization, _) = ViewTestServices.Get();
            var icons = new Cloris.Aion2Flow.Assets.Icons.IconGeometries();
            Avalonia.Application.Current!.Resources.MergedDictionaries.Add(icons);
            var changes = 0;
            void Count() => changes++;
            DigitalTwinLibraryWindow.OpenChanged += Count;
            try
            {
                using var twins = new DigitalTwinService(new HttpClient(new SilentWebsite()), TimeSpan.Zero);
                var settingsService = new Cloris.Aion2Flow.Services.Settings.SettingsService(Path.Combine(folder, "settings.json"));
                using var uiScale = new UiScaleService(settingsService);
                var settings = new SettingsFlyoutViewModel(localization, new LanguageService(), settingsService, new PlayerNameDisplayService(settingsService, localization), uiScale,
                    new AppUpdateService(), new ProcessForegroundWatcher(), new Cloris.Aion2Flow.Services.Hotkeys.GlobalHotkeyService());

                DigitalTwinLibraryWindow.Open(new DigitalTwinLibrary(Path.Combine(folder, "twins")), twins, localization, new Dictionary<int, string>(), null, settings, uiScale, owner: null);
                Assert.Equal((true, 1), (DigitalTwinLibraryWindow.IsOpen, changes));

                var window = (DigitalTwinLibraryWindow)typeof(DigitalTwinLibraryWindow).GetField("_open", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetValue(null)!;
                // Its gear and hand only while the overlay has focus: the window's "interactive" class (FocusClickThrough,
                // which has no services here).
                Assert.Equal((0d, false, 0d, false), (window.GearButton.Opacity, window.GearButton.IsHitTestVisible, window.HandButton.Opacity, window.HandButton.IsHitTestVisible));
                window.Classes.Set("interactive", true);
                Assert.Equal((1d, true, 1d, true), (window.GearButton.Opacity, window.GearButton.IsHitTestVisible, window.HandButton.Opacity, window.HandButton.IsHitTestVisible));

                Assert.Equal(localization["TwinLibrary_Title"], Avalonia.Controls.ToolTip.GetTip(window.GearButton));
                var buttons = Avalonia.LogicalTree.LogicalExtensions.GetLogicalDescendants(window).OfType<Avalonia.Controls.Button>()
                    .Where(static button => button.TemplatedParent is null && !button.Classes.Contains("DetailDirectionTab")).ToArray();
                Assert.Contains(buttons, button => Equals(Avalonia.Controls.ToolTip.GetTip(button), localization["TwinLibrary_AddManuallyTip"]));
                Assert.DoesNotContain(buttons, static button => Avalonia.Controls.ToolTip.GetTip(button) is not string { Length: > 0 });
                Assert.Equal(SettingsTab.General, settings.Tab);
                window.GearButton.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Avalonia.Controls.Button.ClickEvent));
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                Assert.Equal(SettingsTab.TwinLibrary, settings.Tab);
                Assert.NotNull(typeof(SettingsWindow).GetField("_open", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetValue(null));

                settings.ToggleMinimized(SettingsFlyoutViewModel.TwinLibraryKey);
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                Assert.Equal((false, true), (window.GearButton.IsEffectivelyVisible, window.HandButton.IsEffectivelyVisible));

                Assert.False(window.UpdateMyselfOnStartBox.IsChecked);
                settings.UpdateMyselfOnStart = true;
                Assert.True(window.UpdateMyselfOnStartBox.IsChecked);
                window.UpdateMyselfOnStartBox.IsChecked = false;
                Assert.False(settings.UpdateMyselfOnStart);

                // "Use last battle's skill levels" likewise, on at first, there on the twin and comparison tabs only.
                var seenLevels = (Avalonia.Controls.Control)window.UseSeenLevelsBox.Parent!;
                Assert.Equal((true, false), (window.UseSeenLevelsBox.IsChecked, seenLevels.IsVisible));
                ((DigitalTwinLibraryViewModel)window.DataContext!).IsCompareTab = true;
                Assert.True(seenLevels.IsVisible);
                settings.UseSeenSkillLevels = false;
                Assert.False(window.UseSeenLevelsBox.IsChecked);
                window.UseSeenLevelsBox.IsChecked = true;
                Assert.True(settings.UseSeenSkillLevels);
                window.Close();
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                Assert.Equal((false, 2), (DigitalTwinLibraryWindow.IsOpen, changes));
            }
            finally
            {
                // The gear's settings window is one for the whole app: left open, a later test would get it.
                SettingsWindow.CloseOpen();
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                DigitalTwinLibraryWindow.OpenChanged -= Count;
                Avalonia.Application.Current.Resources.MergedDictionaries.Remove(icons);
                if (Directory.Exists(folder))
                    Directory.Delete(folder, recursive: true);
            }
        });
    }

    // The website never answers, so the lookup stays under way.
    // The tutorial's HappyCat: listed first while the tour runs but never written (the folder isn't even made), not looked up
    // on the website (her server is outside the global regions), and gone again afterwards.
    [Fact]
    public void The_Tutorial_Twin_Stays_In_Memory_And_Off_The_Website()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"aion2flow-tutorial-{Guid.NewGuid():N}");
        var library = new DigitalTwinLibrary(folder);
        var cat = TutorialTwin.Create(DateTimeOffset.Now);
        Assert.Equal(("HappyCat", "Cleric"), (cat.Name, cat.ClassName));

        library.AddTemporary(cat);
        Assert.Same(cat, library.Load()[0].Twin);
        library.SaveFavourites(["tutorial.twin.gz"]);
        Assert.Empty(library.LoadFavourites());

        using var twins = new DigitalTwinService(new HttpClient(new SilentWebsite()), TimeSpan.Zero);
        twins.Request(TutorialTwin.ServerId, TutorialTwin.Name, again: true);
        Assert.Equal(DigitalTwinState.Unsupported, twins.Get(TutorialTwin.ServerId, TutorialTwin.Name).State);
        Assert.Null(DigitalTwinService.RegionOf(TutorialTwin.ServerId));

        Assert.Same(cat, library.RemoveTemporary());
        Assert.Empty(library.Load());
        Assert.False(File.Exists(Path.Combine(folder, "tutorial.twin.gz")));
        if (Directory.Exists(folder))
            Directory.Delete(folder, recursive: true);
    }

    private sealed class SilentWebsite : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            throw new OperationCanceledException(cancellationToken);
        }
    }

    // Answers like the website: the search once `search` is done, the gear list once `gear` is.
    private sealed class GatedWebsite(Task search, Task gear) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var url = request.RequestUri!.AbsoluteUri;
            var (isSearch, isGear) = (url.Contains("/search/", StringComparison.Ordinal), url.Contains("/equipment?", StringComparison.Ordinal));
            await (isSearch ? search : isGear ? gear : Task.CompletedTask).WaitAsync(cancellationToken);
            var json = isSearch ? """{"list":[{"characterId":"abc","name":"Healy","serverId":2304}]}"""
                : isGear ? DigitalTwinBuilderTests.Equipment
                : url.Contains("/info?", StringComparison.Ordinal) ? DigitalTwinBuilderTests.Info
                : url.Contains("slotPos=41", StringComparison.Ordinal) ? DigitalTwinBuilderTests.Arcana
                : url.Contains("/equipment/item?", StringComparison.Ordinal) ? DigitalTwinBuilderTests.Weapon
                : DigitalTwinBuilderTests.Board;
            return new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new StringContent(json) };
        }
    }
}
