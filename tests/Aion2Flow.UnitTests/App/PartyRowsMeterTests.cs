using System.Text.Json.Nodes;
using Cloris.Aion2Flow.Collections;
using Cloris.Aion2Flow.SceneRuntime.Archive;
using Cloris.Aion2Flow.SceneRuntime.Identity;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.ViewModels;
using Fixture = Cloris.Aion2Flow.Tests.App.MainViewModelCombatantFilterTests.MainViewModelFixture;

namespace Cloris.Aion2Flow.Tests.App;

// The meter's parties (Settings → DPS meter: Party numbers, Group rows by party, Add party sum rows; build 124) on the meter's
// view model: each row's block, the rows' order and the parties' Sum rows in the lists shown, in the table and the boss
// fights, live and in history entries. You (Abcd, 100) and Efgh (200) of party 1 of your force, Ijkl (300) and Mnop (400)
// of its party 2, Qrst (500) of no group, each hitting the boss once (1,000, 100, 900, 800 and 2,000); every player listed
// (scope All) and the table sorted by Σ DMG, which no time changes.
public sealed class PartyRowsMeterTests
{
    private static readonly (int Id, int Damage)[] Players = [(100, 1_000), (200, 100), (300, 900), (400, 800), (500, 2_000)];

    // Each setting counts only with the one before on. Grouping and sums alone leave the table as it was; numbers give each
    // row its block (Qrst outside your group) and the boxes their room, the order as before; grouped, party 2's 1,700 comes
    // before party 1's 1,100 though Abcd outdid Ijkl (ascending party 1 first, each party's players ascending too), Qrst
    // last either way; with sums each party's Sum row follows its last player, in the table and the current pull, none
    // after Qrst. Sorted by kills (none anywhere) the parties go by their damage. Numbers off again: as before.
    [Fact]
    public void The_Rows_Go_By_Party_Each_Setting_Needing_The_One_Before()
    {
        var fixture = Meter(Force(yours: 1, others: 2));
        var (meter, settings) = (fixture.ViewModel, fixture.Settings);

        (settings.MeterGroupByParty, settings.ShowPartySumRows) = (true, true);
        meter.RefreshCombatStatsForTesting();
        Assert.Equal([500, 100, 300, 400, 200], Ids(meter.Combatants));
        Assert.Same(meter.Combatants, meter.MeterRows);
        Assert.All(meter.Combatants, static row => Assert.Equal(0, row.PartyGroup));
        Assert.False(meter.CombatantColumns.ShowPartyNumbers);

        (settings.MeterGroupByParty, settings.ShowPartySumRows, settings.MeterShowPartyNumbers) = (false, false, true);
        meter.RefreshCombatStatsForTesting();
        Assert.Equal([(500, PartyRows.Outside), (100, 1), (300, 2), (400, 2), (200, 1)], Blocks(meter.Combatants));
        Assert.True(meter.CombatantColumns.ShowPartyNumbers);
        Assert.Same(meter.Combatants, meter.MeterRows);

        settings.MeterGroupByParty = true;
        meter.RefreshCombatStatsForTesting();
        Assert.Equal([300, 400, 100, 200, 500], Ids(meter.Combatants));
        settings.CombatantSortAscending = true;
        meter.RefreshCombatStatsForTesting();
        Assert.Equal([200, 100, 400, 300, 500], Ids(meter.Combatants));
        settings.CombatantSortAscending = false;

        settings.ShowPartySumRows = true;
        meter.RefreshCombatStatsForTesting();
        Assert.Equal([300, 400, -6, 100, 200, -7, 500], Ids(meter.MeterRows));
        Assert.Equal([300, 400, -6, 100, 200, -7, 500], Ids(meter.CurrentBossFight.ShownRows));
        var sums = Sums(meter.MeterRows);
        Assert.Equal((1_700d, 2, true), (sums[-6].Damage, sums[-6].PartyGroup, sums[-6].HasPartyNumber));
        Assert.Equal((1_100d, 1, true), (sums[-7].Damage, sums[-7].PartyGroup, sums[-7].HasPartyNumber));
        Assert.Equal((5, 5), (meter.Combatants.Count, meter.CurrentBossFight.Rows.Count));

        settings.CombatantSortMetric = CombatantSortMetric.Kills;
        meter.RefreshCombatStatsForTesting();
        Assert.Equal([300, 400, -6, 100, 200, -7, 500], Ids(meter.MeterRows));

        settings.CombatantSortMetric = CombatantSortMetric.TotalDamage;
        settings.MeterShowPartyNumbers = false;
        meter.RefreshCombatStatsForTesting();
        Assert.Same(meter.Combatants, meter.MeterRows);
        Assert.Same(meter.CurrentBossFight.Rows, meter.CurrentBossFight.ShownRows);
        Assert.Equal([500, 100, 300, 400, 200], Ids(meter.Combatants));
        Assert.All(meter.Combatants, static row => Assert.Equal(0, row.PartyGroup));
        Assert.False(meter.CombatantColumns.ShowPartyNumbers);
    }

    // A reset (as a new map) empties the table before its first row comes: the boxes keep their room meanwhile, so the
    // meter's width doesn't jump at every map; a table again without numbers (Qrst alone) drops it.
    [Fact]
    public void An_Emptied_Table_Keeps_The_Boxes_Room_Until_Rows_Without_Numbers_Come()
    {
        var fixture = Meter(Force(yours: 1, others: 2));
        var meter = fixture.ViewModel;
        fixture.Settings.MeterShowPartyNumbers = true;
        meter.RefreshCombatStatsForTesting();
        Assert.True(meter.CombatantColumns.ShowPartyNumbers);

        meter.ResetLiveModelsForTesting();
        meter.RefreshCombatStatsForTesting();
        Assert.Empty(meter.Combatants);
        Assert.True(meter.CombatantColumns.ShowPartyNumbers);

        fixture.AppendSceneDamage(500, 900_002, 11000010, 100, 4_000, 6);
        meter.RefreshCombatStatsForTesting();
        Assert.Equal([500], Ids(meter.Combatants));
        Assert.False(meter.CombatantColumns.ShowPartyNumbers);
    }

    // A force without numbers (the overlay started after it formed): your party (you and Efgh) one block, the rest of the
    // force (Ijkl and Mnop) another, neither with a digit, each with its Sum row; Qrst last.
    [Fact]
    public void A_Force_Without_Numbers_Groups_Your_Party_And_The_Rest_Of_It()
    {
        var fixture = Meter(Force(yours: 0, others: 0));
        PartiesOn(fixture);
        fixture.ViewModel.RefreshCombatStatsForTesting();

        Assert.Equal([(300, PartyRows.RestOfForce), (400, PartyRows.RestOfForce), (100, PartyRows.YourParty), (200, PartyRows.YourParty), (500, PartyRows.Outside)],
            Blocks(fixture.ViewModel.Combatants));
        Assert.Equal([300, 400, -2, 100, 200, -3, 500], Ids(fixture.ViewModel.MeterRows));
        Assert.False(fixture.ViewModel.CombatantColumns.ShowPartyNumbers);
        Assert.DoesNotContain(fixture.ViewModel.MeterRows, static row => row.HasPartyNumber);
    }

    // A member of your party without a number of their own (a refill into a party no block numbered, or one in an entry
    // saved by 1.0.124: build 125, the user's report of 11 Dec 2026) takes your row's: Qrst with only a party row is in your
    // party 1, first by their damage, its Sum row after Efgh, no block of their own apart from it.
    [Fact]
    public void A_Party_Member_Without_A_Number_Goes_Into_Your_Party()
    {
        var fixture = Meter(static before =>
        {
            Force(yours: 1, others: 2)(before);
            before.AppendScenePlayerGroupMember(500, PlayerGroupMembership.Party(3));
        });
        PartiesOn(fixture);
        fixture.ViewModel.RefreshCombatStatsForTesting();

        Assert.Equal([(500, 1), (100, 1), (200, 1), (300, 2), (400, 2)], Blocks(fixture.ViewModel.Combatants));
        Assert.Equal([500, 100, 200, -7, 300, 400, -6], Ids(fixture.ViewModel.MeterRows));
    }

    // A plain party (no force, so no number) groups as your party, without a digit; the one party of the table and of the
    // boss fight, it gets no Sum row in either (the user's decision of 19 Dec 2026: with Add boss sum row on too, the fight
    // showed two Sum rows alike), so the fight's own Sum row is its only one. You alone with a stranger group nothing: the
    // table as before.
    [Fact]
    public void A_Plain_Party_Groups_As_Yours_And_No_Group_Leaves_The_Table_As_It_Was()
    {
        var party = Meter(static fixture =>
        {
            fixture.AppendScenePlayerGroupMember(100, PlayerGroupMembership.Party(1));
            fixture.AppendScenePlayerGroupMember(200, PlayerGroupMembership.Party(2));
        }, (100, 1_000), (200, 100), (500, 2_000));
        PartiesOn(party);
        party.Settings.ShowBossSumRow = true;
        party.ViewModel.RefreshCombatStatsForTesting();
        Assert.Equal([(100, PartyRows.YourParty), (200, PartyRows.YourParty), (500, PartyRows.Outside)], Blocks(party.ViewModel.MeterRows));
        var fight = party.ViewModel.CurrentBossFight;
        Assert.Equal([100, 200, 500], Ids(fight.ShownRows));
        Assert.Equal((true, true), (fight.ShowSum, fight.HasSum));
        Assert.False(party.ViewModel.CombatantColumns.ShowPartyNumbers);

        var alone = Meter(static _ => { }, (100, 1_000), (500, 2_000));
        PartiesOn(alone);
        alone.ViewModel.RefreshCombatStatsForTesting();
        Assert.Equal([500, 100], Ids(alone.ViewModel.MeterRows));
        Assert.All(alone.ViewModel.Combatants, static row => Assert.Equal(PartyRows.Outside, row.PartyGroup));
    }

    // Sorted by recovery time the parties go by their own ratio: party 1's members miss 400 of their HP for 2 s (UHS 800 each
    // over the 400 they took, 2 s), party 2's for 1 s (400 each, 1 s), so party 1 comes first though party 2 outdid it. Its
    // Sum row: Taken the column added up, UHS added up, the ratio of the two parts (not the rows' 2 s added up).
    [Fact]
    public void By_Recovery_Time_The_Parties_Go_By_Their_Own_Ratio()
    {
        var fixture = Wounded();
        PartiesOn(fixture);
        fixture.Settings.CombatantSortMetric = CombatantSortMetric.RecoveryTime;
        fixture.ViewModel.RefreshCombatStatsForTesting();

        Assert.Equal([100, 200, -7, 300, 400, -6, 500], Ids(fixture.ViewModel.MeterRows));
        var sums = Sums(fixture.ViewModel.MeterRows);
        Assert.Equal((800d, 1_600d, 2d), (sums[-7].DamageTaken, sums[-7].UnhealedHealthSeconds, sums[-7].RecoveryTime));
        Assert.Equal((800d, 800d, 1d), (sums[-6].DamageTaken, sums[-6].UnhealedHealthSeconds, sums[-6].RecoveryTime));
    }

    // Sorted by kills (none anywhere) two parties of the same damage (Efgh's 700 here) go by their number.
    [Fact]
    public void Parties_Tied_On_Their_Column_And_Their_Damage_Go_By_Their_Number()
    {
        var fixture = Meter(Force(yours: 1, others: 2), (100, 1_000), (200, 700), (300, 900), (400, 800), (500, 2_000));
        PartiesOn(fixture);
        fixture.Settings.CombatantSortMetric = CombatantSortMetric.Kills;
        fixture.ViewModel.RefreshCombatStatsForTesting();

        Assert.Equal([100, 200, -7, 300, 400, -6, 500], Ids(fixture.ViewModel.MeterRows));
    }

    // A history entry keeps the numbers. One saved before build 124 ("Party" left out) groups by the relations alone: your
    // party and the rest of the force, no digits. One saved by 1.0.123 counted no missing HP of the force's other parties:
    // their Sum row's UHS and recovery time "–", and sorted by UHS that party goes last, ascending too (counted, it comes
    // first ascending: 800 against 1,600).
    [Fact]
    public async Task A_History_Entry_Keeps_The_Numbers_And_An_Older_One_Groups_By_What_It_Knows()
    {
        var older = Wounded();
        older.ViewModel.RefreshCombatStatsForTesting();
        older.ViewModel.ArchiveCurrentEncounterCommand.Execute(null);
        var record = Assert.Single(older.ViewModel.EncounterHistory).Record;

        var kept = await Shown(record, static _ => { });
        Assert.Equal([(300, 2), (400, 2), (100, 1), (200, 1), (500, PartyRows.Outside)], Blocks(kept.ViewModel.Combatants));
        Assert.Equal([300, 400, -6, 100, 200, -7, 500], Ids(kept.ViewModel.MeterRows));
        Assert.True(kept.ViewModel.CombatantColumns.ShowPartyNumbers);

        var numberless = await Shown(record, static saved =>
        {
            var removed = 0;
            foreach (var player in saved["PcMetadata"]!.AsArray())
                removed += player!["Metadata"]?.AsObject().Remove("Party") == true ? 1 : 0;
            Assert.Equal(4, removed);
        });
        Assert.Equal([300, 400, -2, 100, 200, -3, 500], Ids(numberless.ViewModel.MeterRows));
        Assert.False(numberless.ViewModel.CombatantColumns.ShowPartyNumbers);

        var counted = await Shown(record, static _ => { }, CombatantSortMetric.UnhealedHealth, ascending: true);
        Assert.Equal([300, 400, -6, 100, 200, -7, 500], Ids(counted.ViewModel.MeterRows));

        foreach (var ascending in (bool[])[true, false])
        {
            var uncounted = await Shown(record, static saved =>
            {
                var uhsCounted = saved["UhsCounted"]!.AsObject();
                Assert.True(uhsCounted.Remove("300") && uhsCounted.Remove("400"));
            }, CombatantSortMetric.UnhealedHealth, ascending);
            Assert.Equal([100, 200, -7, 300, 400, -6, 500], Ids(uncounted.ViewModel.MeterRows));
            var sums = Sums(uncounted.ViewModel.MeterRows);
            Assert.Equal(1_600d, sums[-7].UnhealedHealthSeconds);
            Assert.True(double.IsNaN(sums[-6].UnhealedHealthSeconds));
            Assert.True(double.IsNaN(sums[-6].RecoveryTime));
        }
    }

    // An earlier pull of the list is filled again whenever the parties change what it shows (MainViewModel.BossFightFill),
    // one step per setting or change, each changing only it: the wipe's players keep their order with numbers alone (their
    // blocks set), take the party order with Group rows by party (GroupsByParty), gain the parties' Sum rows with Add party
    // sum rows (PartySums), follow Mnop into party 1 when a force row moves them there (PartyVersion: party 2 is Ijkl alone
    // then, one row and no Sum row), and are back as before with numbers off.
    [Fact]
    public void Earlier_Pulls_Follow_The_Party_Settings()
    {
        var fixture = Meter(Force(yours: 1, others: 2));
        fixture.AppendSceneHp(900_002, 45_200, 3_500, 6);
        fixture.AppendSceneHp(900_002, 50_000, 9_000, 7);
        fixture.AppendSceneDamage(100, 900_002, 11000010, 500, 12_000, 8);
        var (meter, settings) = (fixture.ViewModel, fixture.Settings);
        meter.RefreshCombatStatsForTesting();
        var wipe = Assert.Single(meter.BossFights);
        Assert.Equal([500, 100, 300, 400, 200], Ids(wipe.Rows));
        Assert.Same(wipe.Rows, wipe.ShownRows);

        settings.MeterShowPartyNumbers = true;
        meter.RefreshCombatStatsForTesting();
        Assert.Equal([(500, PartyRows.Outside), (100, 1), (300, 2), (400, 2), (200, 1)], Blocks(wipe.Rows));

        settings.MeterGroupByParty = true;
        meter.RefreshCombatStatsForTesting();
        Assert.Equal([300, 400, 100, 200, 500], Ids(wipe.Rows));

        settings.ShowPartySumRows = true;
        meter.RefreshCombatStatsForTesting();
        Assert.Equal([300, 400, -6, 100, 200, -7, 500], Ids(wipe.ShownRows));

        fixture.AppendScenePlayerGroupMember(400, PlayerGroupMembership.Force(0, 1, 2));
        meter.RefreshCombatStatsForTesting();
        Assert.Equal([100, 400, 200, -7, 300, 500], Ids(wipe.ShownRows));

        settings.MeterShowPartyNumbers = false;
        meter.RefreshCombatStatsForTesting();
        Assert.Equal([500, 100, 300, 400, 200], Ids(wipe.Rows));
        Assert.Same(wipe.Rows, wipe.ShownRows);
    }

    // The meter with the given players (Abcd, 100, is you), what comes before the pull (their group rows), and the pull:
    // the boss up at 2.5 s, each player's hit from 3 s on.
    internal static Fixture Meter(Action<Fixture> before, params (int Id, int Damage)[] players)
    {
        if (players.Length == 0)
            players = Players;
        string[] names = ["Abcd", "Efgh", "Ijkl", "Mnop", "Qrst"];
        var fixture = Fixture.Create();
        fixture.Settings.CombatantStatisticsScope = CombatantStatisticsScope.All;
        fixture.Settings.CombatantSortMetric = CombatantSortMetric.TotalDamage;
        foreach (var (id, _) in players)
            fixture.AppendSceneIdentity(id, names[id / 100 - 1], isLocalPlayer: id == 100);
        before(fixture);
        fixture.AppendSceneBossFocus(900_002, "Scene Boss", 50_000, 50_000, 2_500);
        for (var i = 0; i < players.Length; i++)
            fixture.AppendSceneDamage(players[i].Id, 900_002, 11000010, players[i].Damage, 3_000 + 100 * i, i + 1);
        return fixture;
    }

    // The force's rows, as your list, your 0x3336 and the roster give them: you and Efgh party rows and force rows with
    // your party's number (yours), Ijkl and Mnop force rows with theirs (others); 0 for a force without numbers.
    internal static Action<Fixture> Force(byte yours, byte others) => fixture =>
    {
        fixture.AppendScenePlayerGroupMember(100, PlayerGroupMembership.Party(1));
        fixture.AppendScenePlayerGroupMember(100, PlayerGroupMembership.Force(0, yours, 1));
        fixture.AppendScenePlayerGroupMember(200, PlayerGroupMembership.Party(2));
        fixture.AppendScenePlayerGroupMember(200, PlayerGroupMembership.Force(0, yours, 2));
        fixture.AppendScenePlayerGroupMember(300, PlayerGroupMembership.Force(0, others, 1));
        fixture.AppendScenePlayerGroupMember(400, PlayerGroupMembership.Force(0, others, 2));
    };

    internal static void PartiesOn(Fixture fixture) =>
        (fixture.Settings.MeterShowPartyNumbers, fixture.Settings.MeterGroupByParty, fixture.Settings.ShowPartySumRows) = (true, true, true);

    // The numbered force, its four players at full HP (1,000) from 1 s, and the boss taking 400 of each at 3.5 s: party 2's
    // back at 4.5 s, party 1's at 5.5 s; Qrst hits once more at 6 s.
    internal static Fixture Wounded()
    {
        int[] wounded = [100, 200, 300, 400];
        var fixture = Meter(before =>
        {
            Force(yours: 1, others: 2)(before);
            foreach (var id in wounded)
                Hp(before, id, 1_000, 1_000);
        });
        var flush = Players.Length;
        foreach (var id in wounded)
        {
            fixture.AppendSceneDamage(900_002, id, 1802520, 400, 3_500, ++flush);
            Hp(fixture, id, 600, 3_500);
        }

        Hp(fixture, 300, 1_000, 4_500);
        Hp(fixture, 400, 1_000, 4_500);
        Hp(fixture, 100, 1_000, 5_500);
        Hp(fixture, 200, 1_000, 5_500);
        fixture.AppendSceneDamage(500, 900_002, 11000010, 100, 6_000, ++flush);
        return fixture;
    }

    // A direct HP update with the max HP (0x008D), as the game sends for anyone in sight.
    private static void Hp(Fixture fixture, int id, long hp, long at) =>
        fixture.CreateLiveSink().AppendNpcHp(SyntheticObservationExtensions.Source(fixture.SceneStartedMilliseconds + at, 0x008D), id, hp, 1_000);

    // The record as saved, edited and read back, shown in a meter with every player listed, sorted as given and the parties
    // on (an import shows the entry at once).
    private static async Task<Fixture> Shown(ArchivedEncounterRecord record, Action<JsonObject> edit,
        CombatantSortMetric sort = CombatantSortMetric.TotalDamage, bool ascending = false)
    {
        var entry = await MainViewModelCombatantFilterTests.Resaved(record, edit);
        var fixture = Fixture.Create();
        fixture.Settings.CombatantStatisticsScope = CombatantStatisticsScope.All;
        (fixture.Settings.CombatantSortMetric, fixture.Settings.CombatantSortAscending) = (sort, ascending);
        PartiesOn(fixture);
        fixture.ViewModel.ImportEncounterHistory([entry]);
        Assert.True(fixture.ViewModel.IsViewingArchivedEncounter);
        return fixture;
    }

    private static IEnumerable<int> Ids(IEnumerable<CombatantRowViewModel> rows) => rows.Select(static row => row.Id);

    private static IEnumerable<(int, int)> Blocks(IEnumerable<CombatantRowViewModel> rows) => rows.Select(static row => (row.Id, row.PartyGroup));

    private static Dictionary<int, CombatantRowViewModel> Sums(KeyedObservableCollection<int, CombatantRowViewModel> rows) =>
        rows.Where(static row => row.IsPartySum).ToDictionary(static row => row.Id);
}
