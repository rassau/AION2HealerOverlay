using Cloris.Aion2Flow.Collections;
using Cloris.Aion2Flow.Controls;
using Cloris.Aion2Flow.SceneRuntime.Combat;
using Cloris.Aion2Flow.SceneRuntime.Stores;
using CommunityToolkit.Mvvm.Input;

namespace Cloris.Aion2Flow.ViewModels;

// One boss fight (pull): the current one under the boss bar, or an earlier one in the list below the table. Its rows
// are the main table's, counted over the fight.
public sealed partial class BossFightViewModel(UiFrameBatchService frameBatchService, CombatantColumnLayoutViewModel columns, int key, bool isExpanded, Action<bool>? expandedChanged = null) : FrameBatchedObservableObject(frameBatchService)
{
    // The fight's index in its scene.
    public int Key { get; } = key;

    public KeyedObservableCollection<int, CombatantRowViewModel> Rows { get; } = new(x => x.Id);

    // The Sum row under the rows (RefreshSum): no player, so no bar, no class and no details.
    public CombatantRowViewModel Sum { get; } = new(frameBatchService, columns, 0, null, 0, 0, 0, 0, 0, 0);

    // From two rows on: one row is its own sum.
    public bool HasSum
    {
        get;
        private set
        {
            if (SetFrameProperty(ref field, value))
                QueueFramePropertyChanged(nameof(IsSumVisible));
        }
    }

    // The meter's "Add boss sum row" (SettingsFlyoutViewModel.ShowBossSumRow): the row is worked out anyway, so it shows at
    // once when that's turned on.
    public bool ShowSum
    {
        get;
        set
        {
            if (SetFrameProperty(ref field, value))
                QueueFramePropertyChanged(nameof(IsSumVisible));
        }
    }

    public bool IsSumVisible => ShowSum && HasSum && IsExpanded && !ShowsSkills;

    // Your skills in place of the players (the solo meter, MainViewModel.RefreshSkills): the players' heads and rows show
    // while the fight is open and doesn't show them; the skills' heads and rows are there only while it does, so a fight
    // that doesn't builds none (MainWindow.axaml).
    public SkillTable Skills { get; } = new(frameBatchService, columns);

    public bool ShowsSkills
    {
        get;
        set
        {
            if (SetFrameProperty(ref field, value))
                QueueListsShown();
        }
    }

    public bool IsPlayerListVisible => IsExpanded && !ShowsSkills;

    public CombatantColumnLayoutViewModel? SkillHeads => IsExpanded && ShowsSkills ? Skills.Columns : null;

    public KeyedObservableCollection<SkillBaseKey, SkillMeterRowViewModel>? SkillRows => IsExpanded && ShowsSkills ? Skills.Rows : null;

    private void QueueListsShown()
    {
        QueueFramePropertyChanged(nameof(IsSumVisible));
        QueueFramePropertyChanged(nameof(IsPlayerListVisible));
        QueueFramePropertyChanged(nameof(SkillHeads));
        QueueFramePropertyChanged(nameof(SkillRows));
    }

    // What the main view model last filled a fight of the list from (MainViewModel.RefreshBossFights).
    internal MainViewModel.BossFightFill? FilledFrom { get; set; }

    public bool IsVisible
    {
        get;
        set => SetFrameProperty(ref field, value);
    }

    public bool IsExpanded
    {
        get;
        set
        {
            if (SetFrameProperty(ref field, value))
            {
                QueueFramePropertyChanged(nameof(IsDpsCheckVisible));
                QueueListsShown();
            }
        }
    } = isExpanded;

    // "Boss #1" or "Boss #1 failed attempt 2".
    public string Title
    {
        get;
        set => SetFrameProperty(ref field, value);
    } = string.Empty;

    // "32% HP left · staggered 2x": HP left for a fight the boss survived, then how often it was staggered.
    public string DetailText
    {
        get;
        set => SetFrameProperty(ref field, value);
    } = string.Empty;

    // The fight's first to last blow.
    public TimeSpan Duration
    {
        get;
        set => SetFrameProperty(ref field, value);
    }

    // The group's damage on the boss per second.
    public double DamagePerSecond
    {
        get;
        set => SetFrameProperty(ref field, value);
    }

    public bool HasDpsCheck
    {
        get;
        set
        {
            if (SetFrameProperty(ref field, value))
                QueueFramePropertyChanged(nameof(IsDpsCheckVisible));
        }
    }

    // The section under the bar keeps its DPS check when folded; a folded fight in the list stays one line.
    public bool IsDpsCheckVisible => HasDpsCheck && (Key < 0 || IsExpanded);

    // "416.7k/s required", or that the time limit has passed.
    public string DpsCheckText
    {
        get;
        set => SetFrameProperty(ref field, value);
    } = string.Empty;

    // "(316.6k/s missing)" or "(+1.4k/s)".
    public string DpsGapText
    {
        get;
        set => SetFrameProperty(ref field, value);
    } = string.Empty;

    // The bottom bar's short form beside the group's DPS: "(−317k)", "(+1.4k)", "(−∞)" once the time is up.
    public string DpsGapShortText
    {
        get;
        set => SetFrameProperty(ref field, value);
    } = string.Empty;

    public bool IsBehind
    {
        get;
        set => SetFrameProperty(ref field, value);
    }

    // The meter's parties in this fight (Settings → DPS meter: Party numbers, Group rows by party, Add party sum rows): the
    // rows' blocks, each block's Sum row and the list shown while those are on.
    internal PartyRows Party { get; } = new(frameBatchService, columns);

    // What the fight's list shows: its players, with each party's Sum row after its last player while Add party sum rows is
    // on (PartyRows.Show).
    public KeyedObservableCollection<int, CombatantRowViewModel> ShownRows => Party.SumsShown ? Party.List : Rows;

    // After the rows' order (MainViewModel.FillBossFight): the parties' Sum rows among them, or the rows alone.
    internal void ShowPartyRows(bool sums)
    {
        if (Party.Show(Rows, sums))
            QueueFramePropertyChanged(nameof(ShownRows));
    }

    // The rows added up, once they're filled (MainViewModel.FillBossFight); the shares become the group's. UHS, the damage
    // taken and the recovery time are you and your party's whatever the Statistics scope (the user's wish, 10 Dec 2026), as
    // the bottom bar's UHS*, Taken* and Rec.* (MainViewModel.PartyHealerTotals): their UHS, the damage they took while it
    // counted (not the column above added up), and the one over the other.
    internal void RefreshSum((double Unhealed, double Taken) party)
    {
        HasSum = Rows.Count >= 2;
        AddUp(Sum, Rows);
        Sum.DamageTaken = party.Taken;
        Sum.UnhealedHealthSeconds = party.Unhealed;
        Sum.RecoveryTime = FightGraph.ShownSeconds(FightTimeline.RecoveryTime(party.Unhealed, party.Taken));
    }

    // The rows of a block added up into sum (block 0: every row, the boss Sum row): every column but Taken, UHS, Rec. and Time
    // alive, which the caller sets (RefreshSum: you and your party's, the user's wish of 10 Dec 2026; PartyRows.Rank: the
    // block's own). Returns what they need: the Taken column added up, the UHS, the damage taken while it counted of the rows
    // with UHS (as PartyHealerTotals), the seconds alive (NaN: none known) and whether any row's missing HP counted.
    internal static (double Taken, double Uhs, double CountedTaken, double Alive, bool Counted) AddUp(CombatantRowViewModel sum,
        IReadOnlyList<CombatantRowViewModel> rows, int block = 0)
    {
        double dps = 0, damage = 0, hps = 0, healing = 0, aggro = 0, stagger = 0, kills = 0, lastHits = 0, credited = 0, deaths = 0, boss = 0;
        double taken = 0, uhs = 0, countedTaken = 0, alive = double.NaN, dpsAlive = double.NaN;
        var counted = false;
        for (var i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            if (block != 0 && row.PartyGroup != block)
                continue;

            dps += row.DamagePerSecond;
            damage += row.Damage;
            hps += row.HealingPerSecond;
            healing += row.Healing;
            aggro += row.AggroShare;
            stagger += row.StaggerShare;
            kills += row.Kills;
            lastHits += row.LastHits;
            credited += row.Credited;
            deaths += row.Deaths;
            boss += row.BossShareRatio;
            taken += row.DamageTaken;
            uhs += row.UnhealedHealthSeconds;
            if (row.UnhealedHealthSeconds > 0)
                countedTaken += row.CountedDamageTaken;
            if (!double.IsNaN(row.TimeAlive))
                alive = double.IsNaN(alive) ? row.TimeAlive : alive + row.TimeAlive;
            if (!double.IsNaN(row.DamagePerSecondAlive))
                dpsAlive = double.IsNaN(dpsAlive) ? row.DamagePerSecondAlive : dpsAlive + row.DamagePerSecondAlive;
            counted |= row.Counted;
        }

        sum.DamagePerSecond = dps;
        sum.Damage = damage;
        sum.HealingPerSecond = hps;
        sum.Healing = healing;
        sum.AggroShare = aggro;
        sum.StaggerShare = stagger;
        sum.Kills = kills;
        sum.LastHits = lastHits;
        sum.Credited = credited;
        sum.Deaths = deaths;
        sum.DamagePerSecondAlive = dpsAlive;
        sum.UpdateBossShare(boss);
        return (taken, uhs, countedTaken, alive, counted);
    }

    [RelayCommand]
    private void ToggleExpanded()
    {
        IsExpanded = !IsExpanded;
        expandedChanged?.Invoke(IsExpanded);
    }
}
