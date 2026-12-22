using System.Globalization;
using Cloris.Aion2Flow.Collections;
using Cloris.Aion2Flow.Controls;
using Cloris.Aion2Flow.SceneRuntime.Identity;
using Cloris.Aion2Flow.SceneRuntime.Stores;
using Cloris.Aion2Flow.ViewModels;

namespace Cloris.Aion2Flow.Tests.Services;

// The meter's parties (Settings → DPS meter: Party numbers, Group rows by party, Add party sum rows; build 124) on rows built
// by hand: each row's block, which blocks get a Sum row, what a block's Sum row adds up, the blocks' order and the list
// shown with the Sum rows, the overview's too (Add overview sum row, build 140). No meter, no window.
public sealed class PartyRowsTests
{
    private readonly UiFrameBatchService _frameBatch = new();

    // A number is the block, also for a member moved out of your party, whose party row stays. Without one, while the table
    // is grouped at all and your number isn't known: you and your party's members one block, the rest of your force
    // another, anyone else last. Not grouped (no row with a number or a relation) everyone is last, as the table was.
    [Fact]
    public void A_Rows_Number_Is_Its_Block_And_Without_One_Its_Relation_Decides()
    {
        Assert.Equal(2, PartyRows.GroupOf(2, isYou: false, PlayerGroupRelation.ForceMember, grouped: true, yours: 0));
        Assert.Equal(3, PartyRows.GroupOf(3, isYou: false, PlayerGroupRelation.PartyMember, grouped: true, yours: 0));
        Assert.Equal(1, PartyRows.GroupOf(1, isYou: true, PlayerGroupRelation.Unknown, grouped: true, yours: 1));
        Assert.Equal(PartyRows.YourParty, PartyRows.GroupOf(0, isYou: true, PlayerGroupRelation.Unknown, grouped: true, yours: 0));
        Assert.Equal(PartyRows.YourParty, PartyRows.GroupOf(0, isYou: false, PlayerGroupRelation.PartyMember, grouped: true, yours: 0));
        Assert.Equal(PartyRows.RestOfForce, PartyRows.GroupOf(0, isYou: false, PlayerGroupRelation.ForceMember, grouped: true, yours: 0));
        Assert.Equal(PartyRows.Outside, PartyRows.GroupOf(0, isYou: false, PlayerGroupRelation.Unknown, grouped: true, yours: 0));
        Assert.Equal(PartyRows.Outside, PartyRows.GroupOf(0, isYou: true, PlayerGroupRelation.Unknown, grouped: false, yours: 0));
    }

    // Your number known (your row's #2): a member of your party without a number of their own takes it (b125: a refill into
    // your party no block numbered, as in entries saved by 1.0.124, sat apart from your party, 11 Dec 2026); their own
    // number still wins, and the rest of your force without one, and anyone else, stay where they were.
    [Fact]
    public void A_Party_Member_Without_A_Number_Takes_Yours()
    {
        Assert.Equal(2, PartyRows.GroupOf(0, isYou: false, PlayerGroupRelation.PartyMember, grouped: true, yours: 2));
        Assert.Equal(3, PartyRows.GroupOf(3, isYou: false, PlayerGroupRelation.PartyMember, grouped: true, yours: 2));
        Assert.Equal(PartyRows.RestOfForce, PartyRows.GroupOf(0, isYou: false, PlayerGroupRelation.ForceMember, grouped: true, yours: 2));
        Assert.Equal(PartyRows.Outside, PartyRows.GroupOf(0, isYou: false, PlayerGroupRelation.Unknown, grouped: true, yours: 2));
    }

    // From two rows on, as the boss Sum row; the rest of a force without numbers only while it can be one party (five at
    // most); players outside your group never.
    [Fact]
    public void A_Block_Gets_A_Sum_Row_From_Two_Rows_On()
    {
        Assert.False(PartyRows.HasSumRow(1, 1));
        Assert.True(PartyRows.HasSumRow(1, 2));
        Assert.True(PartyRows.HasSumRow(4, 6));
        Assert.True(PartyRows.HasSumRow(PartyRows.YourParty, 2));
        Assert.True(PartyRows.HasSumRow(PartyRows.RestOfForce, 5));
        Assert.False(PartyRows.HasSumRow(PartyRows.RestOfForce, 6));
        Assert.False(PartyRows.HasSumRow(PartyRows.Outside, 2));
    }

    // Party 1's three rows added up as a boss fight's Sum row adds up its rows, but Taken is the column added up (1,200),
    // UHS the rows' (800) and the recovery time the block's UHS over the damage its rows with UHS took while it counted
    // (300 + 100: 2 s), not the rows' recovery times added up (4 s); Time alive the seconds added up, the row without any
    // skipped. Party 2 took damage and has UHS in its rows, but none of its ids counted (an entry saved by 1.0.123): UHS and
    // recovery time "–", and no seconds alive known. No grave cross on a Sum row.
    [Fact]
    public void A_Blocks_Sum_Row_Adds_Up_Its_Rows_With_Its_Own_Uhs_And_Recovery_Time()
    {
        var rows = Rows(
            Row(300, 1, counted: true, dps: 1_000, damage: 40_000, taken: 400, uhs: 600, countedTaken: 300, aggro: 0.6, stagger: 0.5, boss: 0.3, kills: 3,
                lastHits: 2, deaths: 1, alive: 50),
            Row(301, 1, counted: true, dps: 500, damage: 15_000, taken: 700, countedTaken: 700, aggro: 0.3, stagger: 0.25, boss: 0.15, kills: 1, credited: 5),
            Row(302, 1, counted: false, dps: 100, damage: 3_000, hps: 2_000, healing: 60_000, taken: 100, uhs: 200, countedTaken: 100, aggro: 0.1, boss: 0.03,
                lastHits: 1, deaths: 2, alive: 40),
            Row(400, 2, counted: false, damage: 35_000, taken: 500, uhs: 300, countedTaken: 500),
            Row(401, 2, counted: false, damage: 25_000, taken: 300));
        var party = new PartyRows(_frameBatch, new CombatantColumnLayoutViewModel(_frameBatch));

        party.Rank(rows, ByDamage);
        party.Show(rows, sums: true);

        var first = party.List.Single(static row => row.Id == -7);
        Assert.Equal((1, true, true), (first.PartyGroup, first.HasPartyNumber, first.IsPartySum));
        Assert.Equal((1_600d, 58_000d, 2_000d, 60_000d, 1_200d, 800d, 2d),
            (first.DamagePerSecond, first.Damage, first.HealingPerSecond, first.Healing, first.DamageTaken, first.UnhealedHealthSeconds, first.RecoveryTime));
        Assert.Equal(1, first.AggroShare, 6);
        Assert.Equal(0.75, first.StaggerShare, 6);
        Assert.Equal(0.48, first.BossShareRatio, 6);
        Assert.Equal((4d, 3d, 5d, 3d, 90d), (first.Kills, first.LastHits, first.Credited, first.Deaths, first.TimeAlive));
        Assert.False(first.HasDeaths);

        var second = party.List.Single(static row => row.Id == -6);
        Assert.Equal((60_000d, 800d), (second.Damage, second.DamageTaken));
        Assert.True(double.IsNaN(second.UnhealedHealthSeconds));
        Assert.True(double.IsNaN(second.RecoveryTime));
        Assert.True(double.IsNaN(second.TimeAlive));
    }

    // The blocks follow each other as their Sum rows compare (here by damage, the most first): party 2's 60,000 before
    // party 1's 58,000, though party 1 holds the top row, and the players outside your group last, though one of them
    // outdid everyone. Inside a block the table's own order. With sums each party's Sum row comes after its last player,
    // none after the players outside your group; ascending, party 1 first.
    [Fact]
    public void The_Blocks_Follow_Their_Sum_Rows_And_Each_Sum_Row_Its_Last_Player()
    {
        var rows = Rows(
            Row(300, 1, damage: 40_000), Row(301, 1, damage: 15_000), Row(302, 1, damage: 3_000),
            Row(400, 2, damage: 35_000), Row(401, 2, damage: 25_000),
            Row(500, PartyRows.Outside, damage: 100_000), Row(501, PartyRows.Outside, damage: 1_000));
        var party = new PartyRows(_frameBatch, new CombatantColumnLayoutViewModel(_frameBatch));

        party.Rank(rows, ByDamage);
        rows.Sort(party.ByParty);
        Assert.Equal([400, 401, 300, 301, 302, 500, 501], rows.Select(static row => row.Id));

        Assert.True(party.Show(rows, sums: true));
        Assert.True(party.SumsShown);
        Assert.Equal([400, 401, -6, 300, 301, 302, -7, 500, 501], party.List.Select(static row => row.Id));

        Comparison<CombatantRowViewModel> ascending = static (left, right) => -ByDamage(left, right);
        party.Rank(rows, ascending);
        rows.Sort(party.ByParty);
        Assert.False(party.Show(rows, sums: true));
        Assert.Equal([302, 301, 300, -7, 401, 400, -6, 501, 500], party.List.Select(static row => row.Id));
    }

    // The parties' Sum rows show only while the table has two parties or more (the user's decision of 19 Dec 2026: a boss
    // fight of one party showed two Sum rows alike, its own and the party's). One party, with players outside it or alone,
    // gets none; a second party, even of one player (no Sum row of its own), brings the first one's, and from two players
    // on its own too. The rest of your force without numbers is a party there, also of six players (no Sum row of its own).
    [Fact]
    public void Only_A_Table_Of_Two_Parties_Or_More_Shows_Their_Sum_Rows()
    {
        var party = new PartyRows(_frameBatch, new CombatantColumnLayoutViewModel(_frameBatch));

        Assert.Equal([300, 301, 500], Shown(Row(300, 1, damage: 40_000), Row(301, 1, damage: 15_000), Row(500, PartyRows.Outside, damage: 100_000)));
        Assert.Equal([300, 301], Shown(Row(300, PartyRows.YourParty, damage: 40_000), Row(301, PartyRows.YourParty, damage: 15_000)));
        Assert.Equal([300, 301, -7, 400, 500],
            Shown(Row(300, 1, damage: 40_000), Row(301, 1, damage: 15_000), Row(400, 2, damage: 35_000), Row(500, PartyRows.Outside, damage: 100_000)));
        Assert.Equal([400, 401, -6, 300, 301, -7, 500],
            Shown(Row(300, 1, damage: 40_000), Row(301, 1, damage: 15_000), Row(400, 2, damage: 35_000), Row(401, 2, damage: 25_000),
                Row(500, PartyRows.Outside, damage: 100_000)));
        Assert.Equal([300, 301, -3, 600, 601, 602, 603, 604, 605],
            Shown([Row(300, PartyRows.YourParty, damage: 40_000), Row(301, PartyRows.YourParty, damage: 15_000),
                .. Enumerable.Range(0, 6).Select(i => Row(600 + i, PartyRows.RestOfForce, damage: 6_000 - 1_000 * i))]));

        // The rows ranked, sorted and shown with the Sum rows on, as the meter does: the ids listed.
        IEnumerable<int> Shown(params CombatantRowViewModel[] players)
        {
            var rows = Rows(players);
            party.Rank(rows, ByDamage);
            rows.Sort(party.ByParty);
            party.Show(rows, sums: true);
            return party.List.Select(static row => row.Id).ToArray();
        }
    }

    // The overview's Sum row (Add overview sum row, the user's wish of 19 Dec 2026) comes last, after every player and every
    // party's Sum row, and adds up every row, both parties' and the player's outside them: Taken the column added up (1,800),
    // UHS the rows' (1,000) and the recovery time that UHS over the damage the rows with UHS took while it counted (300 +
    // 100: 2.5 s, not the rows' 2 s and 4 s). It looks and acts as a party's Sum row, without a number or a grave cross.
    // With party sums off, or no Rank at all (a table not grouped), the players and it alone; none for one row; UHS and
    // recovery time "–" while none of the rows counted.
    [Fact]
    public void The_Overview_Sum_Row_Comes_Last_And_Adds_Up_Every_Row()
    {
        var rows = Rows(
            Row(300, 1, counted: true, dps: 1_000, damage: 40_000, taken: 400, uhs: 600, countedTaken: 300, aggro: 0.5, stagger: 0.5, boss: 0.3, kills: 3,
                deaths: 1),
            Row(301, 1, counted: true, dps: 500, damage: 15_000, taken: 700, countedTaken: 700, aggro: 0.2, boss: 0.1, kills: 1),
            Row(400, 2, counted: true, dps: 800, damage: 35_000, hps: 2_000, healing: 60_000, taken: 500, uhs: 400, countedTaken: 100, aggro: 0.1,
                stagger: 0.25, boss: 0.2, deaths: 2),
            Row(500, PartyRows.Outside, dps: 2_000, damage: 100_000, taken: 200, aggro: 0.2, stagger: 0.25, boss: 0.4, lastHits: 1, credited: 2));
        var party = new PartyRows(_frameBatch, new CombatantColumnLayoutViewModel(_frameBatch));
        party.Rank(rows, ByDamage);
        rows.Sort(party.ByParty);

        Assert.True(party.Show(rows, sums: true, total: true));
        Assert.Equal([300, 301, -7, 400, 500, PartyRows.OverviewSum], party.List.Select(static row => row.Id));
        var total = party.List[^1];
        Assert.Equal((true, true, false, false), (total.IsOverviewSum, total.IsPartySum, total.HasPartyNumber, total.HasDeaths));
        Assert.False(party.List[2].IsOverviewSum);
        Assert.Equal((4_300d, 190_000d, 2_000d, 60_000d, 1_800d, 1_000d, 2.5),
            (total.DamagePerSecond, total.Damage, total.HealingPerSecond, total.Healing, total.DamageTaken, total.UnhealedHealthSeconds, total.RecoveryTime));
        Assert.Equal(1, total.AggroShare, 6);
        Assert.Equal(1, total.StaggerShare, 6);
        Assert.Equal(1, total.BossShareRatio, 6);
        Assert.Equal((4d, 1d, 2d, 3d), (total.Kills, total.LastHits, total.Credited, total.Deaths));

        Assert.False(party.Show(rows, sums: false, total: true));
        Assert.Equal([300, 301, 400, 500, PartyRows.OverviewSum], party.List.Select(static row => row.Id));
        var ungrouped = new PartyRows(_frameBatch, new CombatantColumnLayoutViewModel(_frameBatch));
        Assert.True(ungrouped.Show(rows, sums: false, total: true));
        Assert.Equal((PartyRows.OverviewSum, 190_000d), (ungrouped.List[^1].Id, ungrouped.List[^1].Damage));

        var alone = Rows(Row(300, 1, counted: true, damage: 2_000));
        Assert.False(party.Show(alone, sums: false, total: true));
        Assert.Equal([300], party.List.Select(static row => row.Id));
        Assert.True(party.Show(alone, sums: false, total: false));
        Assert.False(party.SumsShown);

        ungrouped.Show(Rows(Row(600, 0, damage: 2_000, taken: 300, uhs: 50, countedTaken: 300), Row(601, 0, damage: 1_000)), sums: false, total: true);
        var none = ungrouped.List[^1];
        Assert.Equal((3_000d, 300d), (none.Damage, none.DamageTaken));
        Assert.True(double.IsNaN(none.UnhealedHealthSeconds) && double.IsNaN(none.RecoveryTime));
    }

    // Sums off: the list is left as it is (the view shows it until its property change lands), the flag flips once; Clear
    // empties it and keeps the flag. Party 2's one player makes it two parties, so party 1 has its Sum row.
    [Fact]
    public void Sums_Off_Leave_The_List_And_Clear_Empties_It()
    {
        var rows = Rows(Row(300, 1, damage: 2_000), Row(301, 1, damage: 1_000), Row(400, 2, damage: 500));
        var party = new PartyRows(_frameBatch, new CombatantColumnLayoutViewModel(_frameBatch));
        party.Rank(rows, ByDamage);
        party.Show(rows, sums: true);

        Assert.True(party.Show(rows, sums: false));
        Assert.False(party.Show(rows, sums: false));
        Assert.Equal([300, 301, -7, 400], party.List.Select(static row => row.Id));

        party.Show(rows, sums: true);
        party.Clear();
        Assert.Empty(party.List);
        Assert.True(party.SumsShown);
    }

    // Time alive and DPS alive from a row's dead milliseconds (build 130): 120 s dead of 200 s gives 80 s with " (40%)" after
    // it and the damage over those 80 s; one who never died has the DPS column's; no HP known, no time, or dead throughout:
    // "–" without "/s". A party's Sum row (party 2's one player makes it two parties) adds the DPS alive up, a row without
    // one skipped; none: "–".
    [Fact]
    public void Time_Alive_And_Dps_Alive_Come_From_The_Dead_Time_And_Add_Up()
    {
        var rows = Rows(Row(300, 1, damage: 40_000), Row(301, 1, dps: 150, damage: 30_000), Row(302, 1, damage: 3_000), Row(400, 2, damage: 1_000));
        var (died, never, unknown) = (rows[0], rows[1], rows[2]);
        died.ShowAlive(120_000, 200_000);
        never.ShowAlive(0, 200_000);
        unknown.ShowAlive(null, 200_000);
        Assert.Equal((80d, " (40%)", 500d, "/s"), (died.TimeAlive, died.TimeAliveShare, died.DamagePerSecondAlive, died.DamagePerSecondAliveSuffix));
        Assert.Equal((200d, " (100%)", never.DamagePerSecond), (never.TimeAlive, never.TimeAliveShare, never.DamagePerSecondAlive));
        Assert.True(double.IsNaN(unknown.TimeAlive) && double.IsNaN(unknown.DamagePerSecondAlive));
        Assert.Equal(((string?)null, (string?)null), (unknown.TimeAliveShare, unknown.DamagePerSecondAliveSuffix));

        var party = new PartyRows(_frameBatch, new CombatantColumnLayoutViewModel(_frameBatch));
        party.Rank(rows, ByDamage);
        party.Show(rows, sums: true);
        var sum = party.List.Single(static row => row.Id == -7);
        Assert.Equal(650d, sum.DamagePerSecondAlive);

        died.ShowAlive(200_000, 200_000);
        never.ShowAlive(0, 0);
        Assert.Equal((0d, " (0%)"), (died.TimeAlive, died.TimeAliveShare));
        Assert.True(double.IsNaN(died.DamagePerSecondAlive) && double.IsNaN(never.DamagePerSecondAlive) && double.IsNaN(never.TimeAlive));
        party.Rank(rows, ByDamage);
        Assert.True(double.IsNaN(sum.DamagePerSecondAlive));
    }

    // A row's combat power and gear score (the user's wish, 16 Dec 2026): the combat power written as the Players in sight
    // list writes it, "–" while not known; the hover text the group frame's, "–" for a part not known, none while neither
    // is; whether a value changed (a new text alone, another language say, is written anew but changes none). A party's
    // Sum row (party 2's one player makes it two parties) has neither.
    [Fact]
    public void A_Rows_Combat_Power_And_Gear_Score_Show_With_Their_Hover_Text()
    {
        const string format = "Combat power {0:N0} · gear score {1}";
        var rows = Rows(Row(300, 1, damage: 2_000), Row(301, 1, damage: 1_000), Row(400, 2, damage: 500));
        var (row, other) = (rows[0], rows[1]);
        Assert.Equal(("–", (string?)null), (row.CombatPowerText, row.PowerTip));
        Assert.True(double.IsNaN(row.CombatPower) && double.IsNaN(row.GearScore));

        Assert.True(row.ShowPower(192_378, 2_860, format));
        Assert.Equal((192_378d, 2_860d, "192k"), (row.CombatPower, row.GearScore, row.CombatPowerText));
        Assert.Equal(string.Format(CultureInfo.CurrentCulture, format, 192_378, 2_860), row.PowerTip);
        Assert.False(row.ShowPower(192_378, 2_860, format));
        Assert.False(row.ShowPower(192_378, 2_860, "CP {0:N0}, GS {1}"));
        Assert.Equal(string.Format(CultureInfo.CurrentCulture, "CP {0:N0}, GS {1}", 192_378, 2_860), row.PowerTip);

        Assert.True(other.ShowPower(1_234_567, 0, format));
        Assert.Equal("1.2M", other.CombatPowerText);
        Assert.True(double.IsNaN(other.GearScore));
        Assert.Equal(string.Format(CultureInfo.CurrentCulture, format, 1_234_567, "–"), other.PowerTip);
        Assert.True(other.ShowPower(0, 2_860, format));
        Assert.Equal(("–", string.Format(CultureInfo.CurrentCulture, format, "–", 2_860)), (other.CombatPowerText, other.PowerTip));
        Assert.True(other.ShowPower(0, 0, format));
        Assert.Null(other.PowerTip);

        var party = new PartyRows(_frameBatch, new CombatantColumnLayoutViewModel(_frameBatch));
        party.Rank(rows, ByDamage);
        party.Show(rows, sums: true);
        var sum = party.List.Single(static each => each.Id == -7);
        Assert.True(double.IsNaN(sum.CombatPower) && double.IsNaN(sum.GearScore));
        Assert.Null(sum.PowerTip);
    }

    // The most damage first, then by id, as the meter's order sorted by Σ DMG.
    private static int ByDamage(CombatantRowViewModel left, CombatantRowViewModel right) =>
        right.Damage.CompareTo(left.Damage) is var cmp and not 0 ? cmp : left.Id.CompareTo(right.Id);

    private static KeyedObservableCollection<int, CombatantRowViewModel> Rows(params CombatantRowViewModel[] rows) => new(static row => row.Id, rows);

    // A table row in block, its recovery time as the meter works it out (UHS over the damage taken while it counted).
    private CombatantRowViewModel Row(int id, int block, bool counted = false, double dps = 0, double damage = 0, double hps = 0, double healing = 0,
        double taken = 0, double uhs = 0, double countedTaken = 0, double aggro = 0, double stagger = 0, double boss = 0, double kills = 0,
        double lastHits = 0, double credited = 0, double deaths = 0, double alive = double.NaN)
    {
        var row = new CombatantRowViewModel(_frameBatch, new CombatantColumnLayoutViewModel(_frameBatch), id, null, dps, hps, damage, healing, taken, uhs)
        {
            PartyGroup = block,
            Counted = counted,
            CountedDamageTaken = countedTaken,
            RecoveryTime = FightGraph.ShownSeconds(FightTimeline.RecoveryTime(uhs, countedTaken)),
            AggroShare = aggro,
            StaggerShare = stagger,
            Kills = kills,
            LastHits = lastHits,
            Credited = credited,
            Deaths = deaths,
            TimeAlive = alive,
        };
        row.UpdateBossShare(boss);
        return row;
    }
}
