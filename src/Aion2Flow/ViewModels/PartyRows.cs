using Cloris.Aion2Flow.Collections;
using Cloris.Aion2Flow.Controls;
using Cloris.Aion2Flow.SceneRuntime.Identity;
using Cloris.Aion2Flow.SceneRuntime.Stores;

namespace Cloris.Aion2Flow.ViewModels;

// The meter's parties (Settings → DPS meter: Party numbers, Group rows by party, Add party sum rows; b124) for one table,
// the main one (MainViewModel) or a boss fight's (BossFightViewModel): which block a row is in, each block's Sum row (its
// rows added up as a boss fight's Sum row adds up its rows), the blocks' order (their Sum rows compared as the rows are, so
// a party sorts by what its Sum row shows: the user's decision of 10 Dec 2026) and the list shown while Sum rows are on.
// ponytail: a player who changed party within a scene counts wholly in their last one; the healer values keep one moved
// out of your party wholly in yours (MainViewModel.InHealerGroup), so your party's Sum row then adds up less than they do.
internal sealed class PartyRows
{
    public const int YourParty = 5, RestOfForce = 6, Outside = 7;   // 1-4: the force's parties by number

    private readonly UiFrameBatchService _frameBatch;
    private readonly CombatantColumnLayoutViewModel _columns;
    // Each block's Sum row (1-6), made at its first use, id block - 8 (-7 to -2): the comparer's last tie (the lower id)
    // then puts the lower number first, and no player's id or the boss Sum row's 0 is one of them.
    private readonly CombatantRowViewModel?[] _sums = new CombatantRowViewModel?[Outside];
    private readonly int[] _rows = new int[Outside + 1];
    private readonly int[] _rank = new int[Outside + 1];
    private readonly List<CombatantRowViewModel> _order = [];
    private Comparison<CombatantRowViewModel> _compare = static (_, _) => 0;

    public PartyRows(UiFrameBatchService frameBatch, CombatantColumnLayoutViewModel columns)
    {
        (_frameBatch, _columns) = (frameBatch, columns);
        ByParty = (left, right) => _rank[left.PartyGroup] != _rank[right.PartyGroup]
            ? _rank[left.PartyGroup].CompareTo(_rank[right.PartyGroup])
            : _compare(left, right);
    }

    // The players with each block's Sum row after its last row (Show), and whether the table shows that list.
    public KeyedObservableCollection<int, CombatantRowViewModel> List { get; } = new(x => x.Id);

    public bool SumsShown { get; private set; }

    // The rows' order while grouped, after Rank: block by block, inside a block the table's own comparer.
    public Comparison<CombatantRowViewModel> ByParty { get; }

    // A row's block: its party's number (a member moved out of your party keeps their party row, but their own number wins);
    // else a member of your party takes yours (your row's) when known: one who joined it with no number of their own (a
    // party id no block numbered, and entries saved by 1.0.124, which gave a refill none: the user's report of 11 Dec 2026);
    // else, while the table is grouped at all (a row with a number or a relation), you and your party's members without one
    // (a force whose numbers never came, and a plain party, whose rows carry none: the user's decisions of 10 Dec 2026), the
    // rest of your force without one, and everyone else last.
    public static int GroupOf(byte number, bool isYou, PlayerGroupRelation relation, bool grouped, byte yours) =>
        number is >= 1 and <= 4 ? number
        : !grouped ? Outside
        : relation == PlayerGroupRelation.PartyMember && yours is >= 1 and <= 4 ? yours
        : isYou || relation == PlayerGroupRelation.PartyMember ? YourParty
        : relation == PlayerGroupRelation.ForceMember ? RestOfForce : Outside;

    // From two rows on, as the boss Sum; the rest of a force without numbers only while it can be one party (115 of 115
    // blocks had five); none for players outside your group.
    public static bool HasSumRow(int group, int rows) => group is > 0 and < Outside && rows >= 2 && (group != RestOfForce || rows <= 5);

    // Before the rows' sort: each block's Sum row worked out (also while Sum rows are off: the blocks go by them), and the
    // blocks ranked by comparing their Sum rows as the table compares its rows. Its Taken is the column added up, its UHS
    // and recovery time the block's own ("–" while none of its rows' missing HP counted: entries saved by 1.0.123 for the
    // force's other parties), its Time alive the seconds added up (only for the order: the template leaves the cell empty).
    public void Rank(IReadOnlyList<CombatantRowViewModel> players, Comparison<CombatantRowViewModel> compare)
    {
        _compare = compare;
        Array.Clear(_rows);
        for (var i = 0; i < players.Count; i++)
            _rows[players[i].PartyGroup]++;

        _order.Clear();
        for (var block = 1; block < Outside; block++)
        {
            if (_rows[block] == 0)
                continue;

            var sum = _sums[block] ??= new(_frameBatch, _columns, block - 8, null, 0, 0, 0, 0, 0, 0) { PartyGroup = block };
            var (taken, uhs, countedTaken, alive, counted) = BossFightViewModel.AddUp(sum, players, block);
            sum.DamageTaken = taken;
            sum.UnhealedHealthSeconds = counted ? uhs : double.NaN;
            sum.RecoveryTime = counted ? FightGraph.ShownSeconds(FightTimeline.RecoveryTime(uhs, countedTaken)) : double.NaN;
            sum.TimeAlive = alive;
            _order.Add(sum);
        }

        _order.Sort(compare);
        for (var i = 0; i < _order.Count; i++)
            _rank[_order[i].PartyGroup] = i;
        _rank[Outside] = Outside;
    }

    // After the rows' sort: with sums the list holds the players and each block's Sum row after its last row (the
    // collection diffs to moves, a Reset only over 50 changes, on a toggle). Without, the list is left as it is: the view
    // still shows it until the owner's property change lands (frame-batched), and clearing it then would depart every row
    // and empty the selection; the next Show rebuilds it by diff. Whether SumsShown flipped (the owner then queues its
    // property change).
    public bool Show(IReadOnlyList<CombatantRowViewModel> players, bool sums)
    {
        if (sums)
        {
            using var deferral = List.SuspendNotifications();
            List.Clear();
            for (var i = 0; i < players.Count; i++)
            {
                var block = players[i].PartyGroup;
                List.Add(players[i]);
                if ((i + 1 == players.Count || players[i + 1].PartyGroup != block) && HasSumRow(block, _rows[block]))
                    List.Add(_sums[block]!);
            }
        }

        if (SumsShown == sums)
            return false;

        SumsShown = sums;
        return true;
    }

    // The table emptied without a refresh (the live table's reset, the current pull between fights): the list shown empties
    // too, its flag kept (no ItemsSource flip), so the next rows come in with their entrance.
    public void Clear()
    {
        if (List.Count > 0)
            List.Clear();
    }
}
