using System.Diagnostics;
using System.Text.Json.Nodes;
using Avalonia.Media;
using Avalonia.Threading;
using Cloris.Aion2Flow.Capture;
using Cloris.Aion2Flow.Controls;
using Cloris.Aion2Flow.SceneRuntime;
using Cloris.Aion2Flow.SceneRuntime.Archive;
using Cloris.Aion2Flow.SceneRuntime.Identity;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.SceneRuntime.Observation;
using Cloris.Aion2Flow.SceneRuntime.Stores;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Hotkeys;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.ViewModels;

namespace Cloris.Aion2Flow.Tests.App;

// Picking another pull in the fight graphs: the graphs keep the pull they show until the picked one is worked out, then
// show it with its best pull's dotted line; picking the shown one again drops the work on the other.
[Collection(AvaloniaTestCollection.Name)]
public sealed class FightGraphsPullTests
{
    private const int Server = 2304;
    private const string Name = "Healer";
    private const int FirstBoss = 2_300_261;
    private const int SecondBoss = 2_300_262;
    private static readonly DateTimeOffset Started = new(2026, 11, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task A_Pull_Switch_Keeps_The_Shown_Pull_Until_The_Picked_One_Is_Worked_Out()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"aion2flow-pulls-{Guid.NewGuid():N}");
        try
        {
            // The user's bests of both bosses, 9 s and 12 s long.
            var store = new BestRunStore(directory);
            await store.ConsiderAsync(Best(FirstBoss, 9), Entry, TestContext.Current.CancellationToken);
            await store.ConsiderAsync(Best(SecondBoss, 12), Entry, TestContext.Current.CancellationToken);
            AvaloniaTestHost.Run(() =>
            {
                using var graphs = Graphs(store, directory);

                // The newest pull first (the second boss, 4 s), with its best's line once worked out.
                graphs.Refresh();
                WaitFor(() => Damage(graphs) is { } model && You(model)?.Values.Length == 4);
                Assert.Equal(12, Dotted(Damage(graphs)!)?.Values.Length);

                // The first boss's pull (2 s) picked: the graphs stay as they were until it's worked out.
                var shown = graphs.Graphs.Select(static graph => graph.Model).Append(graphs.OverviewModel).ToList();
                graphs.SelectedFightIndex = 0;
                Assert.Equal(shown, graphs.Graphs.Select(static graph => graph.Model).Append(graphs.OverviewModel), ReferenceEqualityComparer.Instance);
                WaitFor(() => You(Damage(graphs)!)?.Values.Length == 2);
                Assert.Equal(9, Dotted(Damage(graphs)!)?.Values.Length);
            });
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    // Back to the shown pull before the other was worked out: the graphs keep it, and a legend click redraws it at once.
    [Fact]
    public void Picking_The_Shown_Pull_Again_Drops_The_Work_On_The_Other()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"aion2flow-pulls-{Guid.NewGuid():N}");
        try
        {
            AvaloniaTestHost.Run(() =>
            {
                using var graphs = Graphs(new BestRunStore(directory), directory);
                graphs.Refresh();
                WaitFor(() => Damage(graphs) is { } model && You(model)?.Values.Length == 4);

                graphs.SelectedFightIndex = 0;
                graphs.SelectedFightIndex = 1;
                var until = Stopwatch.StartNew();
                while (until.ElapsedMilliseconds < 500)
                {
                    Dispatcher.UIThread.RunJobs();
                    Thread.Sleep(10);
                }

                Assert.Equal(4, You(Damage(graphs)!)?.Values.Length);
                graphs.Legend.Single(static item => item.Key == FightGraphsViewModel.PartyKey).IsShown = false;
                Assert.Equal([FightGraphStyle.Area], Damage(graphs)!.Series.Select(static series => series.Style));
            });
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    // A cleric's overview (Auto): UHS*, Taken* and Rec.* are the party's lines, with their notes; Taken* the damage taken
    // added up (the tank's 2,000, missed for half a second; the cleric took none). Someone outside the group in the same
    // fight (build 122) or of the force's other party (build 123; counted in their own row again from build 124) adds
    // nothing to any of them, though their max HP is known. A switch on Own shows the user's own line instead, one on Group
    // the group's with the switch's note.
    [Fact]
    public void The_Overview_Shows_The_Groups_Values_Where_The_Switches_Say()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"aion2flow-pulls-{Guid.NewGuid():N}");
        try
        {
            AvaloniaTestHost.Run(() =>
            {
                using var graphs = Graphs(new BestRunStore(directory), directory, stranger: true, force: true);
                graphs.Refresh();
                WaitFor(() => graphs.OverviewModel?.Seconds == 4);
                var localization = graphs.Settings.Localization;
                var (taken, uhs, rec) = (localization["ColumnHeader_DamageTaken"], localization["ColumnHeader_UnhealedHealth"], localization["ColumnHeader_RecoveryTime"]);
                Assert.Equal([2_000d, 0, 0, 0], Overview(graphs, taken + "*"));
                Assert.Equal([1_000d, 0, 0, 0], Overview(graphs, uhs + "*"));
                Assert.Equal([0.5, 0.5, 0.5, 0.5], Overview(graphs, rec + "*"));
                Assert.Equal((taken + "*", localization["FightGraphs_GroupTakenNote"]), (Legend(graphs, FightMetric.DamageTaken).Label, Legend(graphs, FightMetric.DamageTaken).Note));
                Assert.Equal(localization["FightGraphs_ClericUhsOverviewNote"], Legend(graphs, FightMetric.UnhealedHealth).Note);

                (graphs.Settings.FightGraphsTaken, graphs.Settings.FightGraphsUhs) = (GroupValueMode.Own, GroupValueMode.Group);
                Assert.Equal([0d, 0, 0, 0], Overview(graphs, taken));
                Assert.Equal((taken, null), (Legend(graphs, FightMetric.DamageTaken).Label, Legend(graphs, FightMetric.DamageTaken).Note));
                Assert.Equal([1_000d, 0, 0, 0], Overview(graphs, uhs + "*"));
                Assert.Equal(localization["FightGraphs_GroupNote"], Legend(graphs, FightMetric.UnhealedHealth).Note);

                (graphs.Settings.FightGraphsUhs, graphs.Settings.FightGraphsRec) = (GroupValueMode.Own, GroupValueMode.Own);
                Assert.Equal([0d, 0, 0, 0], Overview(graphs, uhs));
                Assert.All(Overview(graphs, rec), static value => Assert.True(double.IsNaN(value)));
                Assert.Null(Legend(graphs, FightMetric.RecoveryTime).Note);
            });
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }

    // Taken* and the damage taken graph's Party line are the damage taken while it counted, which Rec.* divides by: the tank
    // leaves the party 1.2 s into the second pull and takes 1,000 more at 1.5 s, which neither adds up. Nor do the user's
    // 300, as their HP isn't known (no UHS): like the bottom bar's Taken* and the Sum row, they add up only those who
    // missed HP.
    [Fact]
    public void The_Groups_Damage_Taken_Is_What_Was_Taken_While_It_Counted()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"aion2flow-pulls-{Guid.NewGuid():N}");
        try
        {
            AvaloniaTestHost.Run(() =>
            {
                using var graphs = Graphs(new BestRunStore(directory), directory, leaves: true, hitYou: true);
                graphs.Refresh();
                WaitFor(() => graphs.OverviewModel?.Seconds == 4);
                var localization = graphs.Settings.Localization;
                Assert.Equal([2_000d, 0, 0, 0], Overview(graphs, localization["ColumnHeader_DamageTaken"] + "*"));
                Assert.Equal([0.5, 0.5, 0.5, 0.5], Overview(graphs, localization["ColumnHeader_RecoveryTime"] + "*"));
                Assert.Equal([2_000d, 0, 0, 0], graphs.Graphs.Single(static graph => graph.Metric == FightMetric.DamageTaken).Model!.Series
                    .Single(series => series.Label == localization["FightGraphs_Party"]).Values);
            });
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }

    // The sum line of damage, healing, aggro and stagger adds up whom the meter's Statistics scope takes in, named after it
    // in the legend and the hover (the user's wish, 10 Dec 2026): in the second pull All has the tank's, Ijkl's (of no
    // group: 1,000) and Mnop's (of the force's other party: 2,000) damage in its first second, Force the tank's and Mnop's,
    // Party the tank's alone; Self none, as it would be the user's area again. The UHS graph's line is you and your
    // party's whatever the scope, named Party.
    [Fact]
    public void The_Sum_Line_Adds_Up_Whom_The_Statistics_Scope_Takes_In()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"aion2flow-pulls-{Guid.NewGuid():N}");
        try
        {
            AvaloniaTestHost.Run(() =>
            {
                using var graphs = Graphs(new BestRunStore(directory), directory, stranger: true, force: true);
                graphs.Refresh();
                WaitFor(() => Damage(graphs) is { } model && You(model)?.Values.Length == 4);
                var localization = graphs.Settings.Localization;
                var legend = graphs.Legend.Single(static item => item.Key == FightGraphsViewModel.PartyKey);
                foreach (var (scope, name, damage) in ((CombatantStatisticsScope, string, double[]?)[])
                [
                    (CombatantStatisticsScope.All, "Settings_CombatantStatisticsScope_All", [5_003_000, 0, 0, 4_600_000]),
                    (CombatantStatisticsScope.Force, "Settings_CombatantStatisticsScope_Force", [5_002_000, 0, 0, 4_600_000]),
                    (CombatantStatisticsScope.Party, "FightGraphs_Party", [5_000_000, 0, 0, 4_600_000]),
                    (CombatantStatisticsScope.Self, "FightGraphs_Party", null),
                ])
                {
                    graphs.Settings.CombatantStatisticsScope = scope;
                    Assert.Equal(localization[name], legend.Label);
                    var line = Line(Damage(graphs)!);
                    Assert.Equal(damage, line?.Values);
                    Assert.Equal(damage is null ? null : localization[name], line?.Label);
                    var uhs = Line(graphs.Graphs.Single(static graph => graph.Metric == FightMetric.UnhealedHealth).Model!)!;
                    Assert.Equal(localization["FightGraphs_Party"], uhs.Label);
                    Assert.Equal([1_000d, 0, 0, 0], uhs.Values);
                }
            });
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }

    // A best pull kept before build 122 (UhsRule 0) counted players outside the group too in the group's UHS and recovery
    // time, one kept by 1.0.122 (UhsRule 1) the force's other parties: its dotted line leaves those two out and keeps the
    // rest, its damage here. A best of the newest rule has them, but not beside a history entry saved before build 122,
    // which knows no one who counted: its Party line is your party's, a best of then everyone's. There Ijkl (of no group)
    // misses 500 all through the pull, and UHS* leaves them out all the same (MainViewModel.InHealerGroup).
    [Theory]
    [InlineData(0, false, false)]
    [InlineData(1, false, false)]
    [InlineData(2, true, false)]
    [InlineData(0, false, true)]
    [InlineData(2, false, true)]
    public async Task A_Best_Pulls_Group_Uhs_And_Recovery_Time_Show_Only_From_The_Newest_Rule_Beside_A_Pull_That_Knows_Who_Counted(int uhsRule, bool drawn,
        bool savedBefore122)
    {
        var directory = Path.Combine(Path.GetTempPath(), $"aion2flow-pulls-{Guid.NewGuid():N}");
        try
        {
            var best = Best(SecondBoss, 4);
            best.UhsRule = uhsRule;
            (best.Curves[BestRunKeys.GroupUnhealedHealth], best.Curves[BestRunKeys.GroupRecoveryTime]) = (new double[4], new double[4]);
            var store = new BestRunStore(directory);
            await store.ConsiderAsync(best, Entry, TestContext.Current.CancellationToken);
            AvaloniaTestHost.Run(() =>
            {
                using var graphs = Graphs(store, directory, stranger: savedBefore122, saved: savedBefore122 ? static entry => entry.Remove("UhsCounted") : null);
                graphs.Refresh();
                WaitFor(() => Damage(graphs) is { } model && You(model)?.Values.Length == 4);
                Assert.NotNull(Dotted(Damage(graphs)!));
                foreach (var metric in (FightMetric[])[FightMetric.UnhealedHealth, FightMetric.RecoveryTime])
                    Assert.Equal(drawn, Dotted(graphs.Graphs.Single(graph => graph.Metric == metric).Model!) is not null);
                Assert.Equal([1_000d, 0, 0, 0], Overview(graphs, graphs.Settings.Localization["ColumnHeader_UnhealedHealth"] + "*"));
            });
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    // A history entry saved by 1.0.122 counted the force's other parties too, as the scene does again from build 124: Mnop
    // (of its second party) misses 500 all through the second pull, as their own curve shows. The overview's UHS*, Taken*
    // and Rec.* and the UHS graph's Party line leave them out all the same (MainViewModel.InHealerGroup), and a run stored
    // from it its group's values: the tank's alone.
    [Fact]
    public void An_Entry_Saved_By_1_0_122_Leaves_The_Forces_Other_Party_Out_Of_The_Groups_Values()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"aion2flow-pulls-{Guid.NewGuid():N}");
        try
        {
            var store = new BestRunStore(directory);
            AvaloniaTestHost.Run(() =>
            {
                using var graphs = Graphs(store, directory, stranger: true, force: true,
                    saved: static entry => entry["UhsCounted"]!["103"] = new JsonObject { ["AtStart"] = true, ["Toggles"] = new JsonArray() });
                graphs.Refresh();
                WaitFor(() => graphs.OverviewModel?.Seconds == 4);
                var localization = graphs.Settings.Localization;
                Assert.Equal([1_000d, 0, 0, 0], Overview(graphs, localization["ColumnHeader_UnhealedHealth"] + "*"));
                Assert.Equal([2_000d, 0, 0, 0], Overview(graphs, localization["ColumnHeader_DamageTaken"] + "*"));
                Assert.Equal([0.5, 0.5, 0.5, 0.5], Overview(graphs, localization["ColumnHeader_RecoveryTime"] + "*"));
                Assert.Equal([1_000d, 0, 0, 0], Line(graphs.Graphs.Single(static graph => graph.Metric == FightMetric.UnhealedHealth).Model!)!.Values);
                graphs.Settings.FightGraphsShowMembers = true;
                Assert.Contains(graphs.Graphs.Single(static graph => graph.Metric == FightMetric.UnhealedHealth).Model!.Series,
                    static series => series.Values.SequenceEqual((double[])[500, 500, 500, 500]));

                graphs.StoreRunCommand.Execute(null);
                WaitFor(() => graphs.IsPullStored);
                Assert.Equal([1_000d, 0, 0, 0], Assert.Single(store.Runs).Curves[BestRunKeys.GroupUnhealedHealth]);
            });
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }

    // The overview in thousands: the amounts (DPS, HPS, and a cleric's Taken* and UHS*) on one scale on the left; Rec.*, aggro
    // and stagger each on its own peak, on the right. Off it's as it was, every curve on its own peak; the setting is kept.
    [Fact]
    public void The_Overview_In_Thousands_Puts_The_Amounts_On_One_Scale()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"aion2flow-pulls-{Guid.NewGuid():N}");
        try
        {
            AvaloniaTestHost.Run(() =>
            {
                using var graphs = Graphs(new BestRunStore(directory), directory);
                graphs.Refresh();
                WaitFor(() => graphs.OverviewModel?.Seconds == 4);
                Assert.True(graphs.OverviewModel!.Normalized);
                Assert.All(graphs.OverviewModel.Series, static series => Assert.False(series.RightAxis || series.OwnPeak));

                graphs.Settings.FightGraphsOverviewThousands = true;
                var model = graphs.OverviewModel!;
                var localization = graphs.Settings.Localization;
                Assert.False(model.Normalized);
                Assert.Equal(
                    [(localization["ColumnHeader_Dps"], false), (localization["ColumnHeader_Hps"], false), (localization["ColumnHeader_DamageTaken"] + "*", false),
                        (localization["ColumnHeader_UnhealedHealth"] + "*", false), (localization["ColumnHeader_RecoveryTime"] + "*", true),
                        (localization["ColumnHeader_Aggro"], true), (localization["ColumnHeader_Stagger"], true)],
                    model.Series.Select(static series => (series.Label, series.OwnPeak)));
                Assert.All(model.Series, static series => Assert.Equal(series.OwnPeak, series.RightAxis));
                Assert.True(new SettingsService(Path.Combine(directory, "settings.json")).Current.FightGraphsOverviewThousands);

                // With no amount shown it's as with the setting off (no empty left axis).
                foreach (var item in graphs.OverviewLegend.Where(static item => item.Key is nameof(FightMetric.Damage) or nameof(FightMetric.Healing) or nameof(FightMetric.DamageTaken) or nameof(FightMetric.UnhealedHealth)))
                    item.IsShown = false;
                Assert.True(graphs.OverviewModel!.Normalized);
                Assert.Equal(3, graphs.OverviewModel.Series.Count);
                Assert.All(graphs.OverviewModel.Series, static series => Assert.False(series.RightAxis || series.OwnPeak));
                foreach (var item in graphs.OverviewLegend)
                    item.IsShown = true;

                graphs.Settings.FightGraphsOverviewThousands = false;
                Assert.True(graphs.OverviewModel!.Normalized);
                Assert.All(graphs.OverviewModel.Series, static series => Assert.False(series.RightAxis || series.OwnPeak));
            });
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }

    // The overview marks the other members' deaths only with its own setting, grey-blue, the user's staying white and drawn
    // on top (last, though the user died first); the metric graphs' setting doesn't put them there. The hover names the same
    // ones in both; the setting is kept.
    [Fact]
    public void The_Overview_Marks_The_Others_Deaths_With_Its_Own_Setting()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"aion2flow-pulls-{Guid.NewGuid():N}");
        try
        {
            AvaloniaTestHost.Run(() =>
            {
                using var graphs = Graphs(new BestRunStore(directory), directory, deaths: true);
                graphs.Refresh();
                WaitFor(() => graphs.OverviewModel?.Seconds == 4);
                Color white = Color.Parse("#F0EFEC"), greyBlue = Color.Parse("#8FA3B8");
                Assert.Equal([(1.5, white)], Marks(graphs.OverviewModel!));
                Assert.Single(Damage(graphs)!.Marks);

                graphs.Settings.FightGraphsOverviewOtherDeaths = true;
                Assert.Equal([(2d, greyBlue), (1.5, white)], Marks(graphs.OverviewModel!));
                Assert.Single(Damage(graphs)!.Marks);
                Assert.True(new SettingsService(Path.Combine(directory, "settings.json")).Current.FightGraphsOverviewOtherDeaths);

                graphs.Settings.FightGraphsShowOtherDeaths = true;
                Assert.Equal(graphs.OverviewModel!.Marks.Select(static mark => mark.Label).Order(), Damage(graphs)!.Marks.Select(static mark => mark.Label).Order());
                Assert.NotEqual(graphs.OverviewModel.Marks[0].Label, graphs.OverviewModel.Marks[1].Label);

                graphs.Settings.FightGraphsOverviewOtherDeaths = false;
                Assert.Equal([(1.5, white)], Marks(graphs.OverviewModel!));
                Assert.Equal(2, Damage(graphs)!.Marks.Count);
            });
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }

    // The curves' legend and the members' options show only while a metric's graph is open: with every one folded they'd
    // stand alone under the overview. Each fold tells the window.
    [Fact]
    public void The_Legend_Shows_Only_While_A_Graph_Is_Open()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"aion2flow-pulls-{Guid.NewGuid():N}");
        try
        {
            AvaloniaTestHost.Run(() =>
            {
                using var graphs = Graphs(new BestRunStore(directory), directory);
                Assert.True(graphs.HasOpenGraph);
                var changes = 0;
                graphs.PropertyChanged += (_, e) => changes += e.PropertyName == nameof(FightGraphsViewModel.HasOpenGraph) ? 1 : 0;
                foreach (var graph in graphs.Graphs)
                    graph.IsFolded = true;
                Assert.False(graphs.HasOpenGraph);

                graphs.Graphs[^1].IsFolded = false;
                Assert.True(graphs.HasOpenGraph);
                Assert.Equal(graphs.Graphs.Count + 1, changes);
            });
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }

    // The fight graphs over a history entry with two kills by the user (101, a cleric) and a tank of their party: the first
    // boss's in 2 s, the second boss's in 4 s. Each boss hits the tank for 2,000 half a second in, healed back to full half a
    // second later. With deaths, the user dies 1.5 s into the second pull and the tank at 2 s, each raised before the other
    // falls. With a stranger, Ijkl (102, of no group) hits each boss too and takes 500 from it, missing that from then on
    // (their max HP known, as in PvP areas). With a leave, the tank leaves the party 1.2 s into the second pull and takes
    // another 1,000 from its boss at 1.5 s (no HP of theirs after it). With a force, the user and the tank are its first
    // party and Mnop (103) of its second: Mnop hits each boss for 2,000 and takes 500 from it, missing that from then on.
    // With hitYou, each boss hits the user for 300 at 1.5 s, their HP not known. With saved, the entry goes through its
    // file once, edited as an older build saved it.
    private static FightGraphsViewModel Graphs(BestRunStore store, string directory, bool deaths = false, bool stranger = false, bool leaves = false, bool force = false,
        bool hitYou = false, Action<JsonObject>? saved = null)
    {
        var language = new LanguageService();
        var localization = new LocalizationService(language);
        var resources = new GameResourceService(language);
        var settingsService = new SettingsService(Path.Combine(directory, "settings.json"));
        var names = new PlayerNameDisplayService(settingsService, localization);
        var settings = new SettingsFlyoutViewModel(localization, language, settingsService, names, new UiScaleService(settingsService), new AppUpdateService(),
            new ProcessForegroundWatcher(), new GlobalHotkeyService());
        var ports = new ProcessPortDiscoveryService();
        var capture = new WinDivertCaptureService(ports);
        capture.Scene.Reset(DateTimeOffset.Now);
        var frameBatch = new UiFrameBatchService();
        var main = new MainViewModel(capture, ports, language, resources, new EncounterArchiveService(), new CombatantDetailsFlyoutViewModel(localization, frameBatch),
            localization, settings, frameBatch);

        var scene = new SceneLiveReadModel(Started, new FixedTimeProvider(Started));
        var sink = SceneSinkFactory.CreateForLive(scene)();
        sink.AppendNickname(Source(10), 100, "Tank", characterClass: CharacterClass.Gladiator, originServerId: Server);
        sink.AppendNickname(Source(10), 101, Name, characterClass: CharacterClass.Cleric, isLocalPlayer: true, originServerId: Server);
        sink.AppendPlayerGroupMember(Source(10), 100, PlayerGroupMembership.Party(1));
        if (stranger)
            sink.AppendNickname(Source(10), 102, "Ijkl", characterClass: CharacterClass.Gladiator, originServerId: Server);
        if (force)
        {
            sink.AppendNickname(Source(10), 103, "Mnop", characterClass: CharacterClass.Gladiator, originServerId: Server);
            sink.AppendPlayerGroupMember(Source(10), 101, PlayerGroupMembership.Party(1));
            sink.AppendPlayerGroupMember(Source(10), 101, PlayerGroupMembership.Force(0, 1, 1));
            sink.AppendPlayerGroupMember(Source(10), 103, PlayerGroupMembership.Force(0, 2, 1));
        }

        foreach (var (boss, npcCode, at, seconds) in ((int, int, long, int)[])[(300, FirstBoss, 0, 2), (301, SecondBoss, 10_000, 4)])
        {
            sink.AppendNpcCode(Source(at + 20), boss, npcCode);
            sink.AppendNpcKind(Source(at + 20), boss, NpcKind.Boss);
            sink.SetNpcBattle(Source(at + 25), boss, true);
            sink.AppendNpcHp(Source(at + 30), boss, 10_000_000, 10_000_000);
            sink.AppendNpcHp(Source(at + 500), 100, 10_000, 10_000);
            Hit(sink, 100, boss, 5_000_000, 11_000_010, at + 1_000);
            if (stranger)
            {
                Hit(sink, 102, boss, 1_000, 11_000_010, at + 1_200);
                Hit(sink, boss, 102, 500, 1_802_520, at + 1_500);
                sink.AppendNpcHp(Source(at + 1_500), 102, 9_500, 10_000);
            }

            if (force)
            {
                Hit(sink, 103, boss, 2_000, 11_000_010, at + 1_300);
                Hit(sink, boss, 103, 500, 1_802_520, at + 1_500);
                sink.AppendNpcHp(Source(at + 1_500), 103, 9_500, 10_000);
            }

            Hit(sink, boss, 100, 2_000, 1_802_520, at + 1_500);
            sink.AppendNpcHp(Source(at + 1_500), 100, 8_000, 10_000);
            if (hitYou)
                Hit(sink, boss, 101, 300, 1_802_520, at + 1_500);
            Hit(sink, 101, 100, 1_500, 17_010_000, at + 2_000);
            sink.AppendNpcHp(Source(at + 2_000), 100, 10_000, 10_000);
            if (leaves && boss == 301)
            {
                sink.AppendPlayerGroupLeft(Source(at + 2_200), 100, string.Empty);
                Hit(sink, boss, 100, 1_000, 1_802_520, at + 2_500);
            }

            if (deaths && boss == 301)
            {
                sink.AppendNpcHp(Source(at + 500), 101, 10_000, 10_000);
                sink.AppendNpcHp(Source(at + 2_500), 101, 0, 10_000);
                sink.AppendNpcHp(Source(at + 2_800), 101, 10_000, 10_000);
                sink.AppendNpcHp(Source(at + 3_000), 100, 0, 10_000);
                sink.AppendNpcHp(Source(at + 3_500), 100, 10_000, 10_000);
            }

            Hit(sink, 100, boss, 4_600_000, 11_000_010, at + 1_000 + seconds * 1_000);
            sink.AppendNpcHp(Source(at + 1_100 + seconds * 1_000), boss, 0, 10_000_000);
        }

        var payload = scene.CreateArchivePayload();
        Assert.Equal(2, payload.BossFights.Count);
        var record = new ArchivedEncounterRecord { ScenePayload = payload };
        // On the pool, the UI thread waiting: the file's reads and writes need nothing of it.
        if (saved is not null)
            record = Task.Run(() => MainViewModelCombatantFilterTests.Resaved(record, saved)).GetAwaiter().GetResult();
        main.ShowHistoryEntry(record);
        return new FightGraphsViewModel(main, settings, names, settingsService, new BestRunRecorder(store, capture.Scene, resources), resources);
    }

    private static FightGraphModel? Damage(FightGraphsViewModel graphs) => graphs.Graphs.Single(static graph => graph.Metric == FightMetric.Damage).Model;

    private static (double, Color)[] Marks(FightGraphModel model) => [.. model.Marks.Select(static mark => (mark.AtSeconds, mark.Color))];

    private static double[] Overview(FightGraphsViewModel graphs, string label) => graphs.OverviewModel!.Series.Single(series => series.Label == label).Values;

    private static FightGraphLegendItem Legend(FightGraphsViewModel graphs, FightMetric metric) => graphs.OverviewLegend.Single(item => item.Key == metric.ToString());

    private static FightGraphSeries? You(FightGraphModel model) => model.Series.SingleOrDefault(static series => series.Style == FightGraphStyle.Area);

    private static FightGraphSeries? Dotted(FightGraphModel model) => model.Series.SingleOrDefault(static series => series.Style == FightGraphStyle.Dotted);

    private static FightGraphSeries? Line(FightGraphModel model) => model.Series.SingleOrDefault(static series => series.Style == FightGraphStyle.Line);

    // The pull is worked out off the UI thread and lands through the dispatcher.
    private static void WaitFor(Func<bool> condition)
    {
        var until = Stopwatch.StartNew();
        while (!condition())
        {
            Assert.True(until.Elapsed < TimeSpan.FromSeconds(10), "the pull wasn't worked out");
            Dispatcher.UIThread.RunJobs();
            Thread.Sleep(5);
        }
    }

    // A best of the user's against a boss, from another encounter, with its damage second by second.
    private static BestRun Best(int npcCode, int seconds) => new()
    {
        ServerId = Server,
        Character = Name,
        Class = CharacterClass.Cleric,
        NpcCode = npcCode,
        MapId = 1,
        At = Started.AddDays(-1),
        Milliseconds = seconds * 1_000,
        EncounterId = Guid.NewGuid(),
        Values = new() { ["Damage"] = 100 },
        Curves = new() { ["Damage"] = new double[seconds] },
    };

    private static ArchivedEncounterRecord Entry() => new() { ScenePayload = new SceneLiveReadModel(Started, new FixedTimeProvider(Started)).CreateArchivePayload() };

    private static void Hit(IRuntimeObservationSink sink, int sourceId, int targetId, int amount, int skillCode, long offsetMilliseconds)
    {
        var observation = skillCode == 17_010_000
            ? new CombatWireObservation { SkillCode = skillCode, Damage = amount, ResourceKind = CombatResourceKind.Health }
            : new CombatWireObservation { SkillCode = skillCode, Damage = amount, HitCount = 1, AttemptCount = 1 };
        sink.AppendCombatWireObservation(Source(offsetMilliseconds), sourceId, targetId, in observation);
    }

    private static PacketObservationSource Source(long offsetMilliseconds) =>
        new(Started.ToUnixTimeMilliseconds() + offsetMilliseconds, 0, 0, 0, offsetMilliseconds, default);

    private sealed class FixedTimeProvider(DateTimeOffset now) : TestTimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
