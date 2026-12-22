using System.Globalization;
using Avalonia.Media;
using Cloris.Aion2Flow.Presentation;
using Cloris.Aion2Flow.SceneRuntime.Model;

namespace Cloris.Aion2Flow.ViewModels;

public sealed class CombatantRowViewModel(UiFrameBatchService frameBatchService, CombatantColumnLayoutViewModel columns, int id, CharacterClass? characterClass, double damagePerSecond, double healingPerSecond, double damage, double healing, double damageTaken, double unhealedHealthSeconds) : FrameBatchedObservableObject(frameBatchService)
{
    public CombatantColumnLayoutViewModel Columns { get; } = columns;

    public int Id { get; set; } = id;

    public CharacterClass? CharacterClass
    {
        get;
        set => SetFrameProperty(ref field, value);
    } = characterClass;

    public double DamagePerSecond
    {
        get;
        set => SetFrameProperty(ref field, value);
    } = damagePerSecond;

    public double HealingPerSecond
    {
        get;
        set => SetFrameProperty(ref field, value);
    } = healingPerSecond;

    public double Damage
    {
        get;
        set => SetFrameProperty(ref field, value);
    } = damage;

    public double Healing
    {
        get;
        set => SetFrameProperty(ref field, value);
    } = healing;

    public double DamageTaken
    {
        get;
        set => SetFrameProperty(ref field, value);
    } = damageTaken;

    public double UnhealedHealthSeconds
    {
        get;
        set => SetFrameProperty(ref field, value);
    } = unhealedHealthSeconds;

    // UHS ÷ counted damage taken as it's shown (FightGraph.ShownSeconds); NaN for none ("–").
    public double RecoveryTime
    {
        get;
        set => SetFrameProperty(ref field, value);
    }

    // The damage taken while their missing HP counted (SceneCombatantMetrics.CountedDamageTakenAmount; all of it in history
    // entries saved before build 122), for the recovery time here. Not shown.
    public double CountedDamageTaken { get; set; }

    public double AggroShare
    {
        get;
        set => SetFrameProperty(ref field, value);
    }

    public double StaggerShare
    {
        get;
        set => SetFrameProperty(ref field, value);
    }

    public double Kills
    {
        get;
        set => SetFrameProperty(ref field, value);
    }

    public double LastHits
    {
        get;
        set => SetFrameProperty(ref field, value);
    }

    public double Credited
    {
        get;
        set => SetFrameProperty(ref field, value);
    }

    // How often they died in what the row counts: the Deaths column, and beside the name while there are any
    // (Columns.ShowDeathsBesideName).
    public double Deaths
    {
        get;
        set
        {
            if (SetFrameProperty(ref field, value))
                QueueFramePropertyChanged(nameof(HasDeaths));
        }
    }

    // No grave cross on a party's Sum row.
    public bool HasDeaths => Deaths > 0 && !IsPartySum;

    // The row's block of the meter's parties (PartyRows.GroupOf: 1-4 the force's parties by number, then your party and the
    // rest of your force without one, players outside your group last); 0 while Settings → DPS meter → Party numbers is
    // off. A party's Sum row has its own block.
    public int PartyGroup
    {
        get;
        set
        {
            if (SetFrameProperty(ref field, value))
                QueueFramePropertyChanged(nameof(HasPartyNumber));
        }
    }

    // The box before the class icon shows the block as its digit, a party's Sum row its party's too; a block without a
    // number shows none.
    public bool HasPartyNumber => PartyGroup is >= 1 and <= 4;

    // Whether the missing HP of any of the row's ids counted (GroupPresence; everyone's in an entry saved before build 122),
    // for its party's Sum row: one none of whose ids counted shows "–" there, which UHS 0 can't tell. Not shown.
    public bool Counted { get; set; }

    // A party's Sum row (PartyRows): ids block - 8, below every player's and the boss Sum row's 0. The overview's Sum row
    // (Add overview sum row) looks and acts as one, with its own hover text.
    public bool IsPartySum => Id < 0;

    public bool IsOverviewSum => Id == PartyRows.OverviewSum;

    // While this player is on more than one row (a history entry saved before build 121 has a row per id of one who came
    // back), this row's place among them by id, beside the name; 0 on one row (MainViewModel.NumberSamePlayerRows).
    public int Repeat
    {
        get;
        set
        {
            if (SetFrameProperty(ref field, value))
                QueueFramePropertyChanged(nameof(IsRepeated));
        }
    }

    public bool IsRepeated => Repeat > 0;

    // Whole seconds alive in what the row counts, as their details' Time alive (ShowAlive); NaN ("–") without HP of theirs,
    // without a time, or while it's worked out. A boss fight's Sum row has none; a party's has its rows' added up, which only
    // orders the parties (its cell stays empty).
    public double TimeAlive
    {
        get;
        set => SetFrameProperty(ref field, value);
    } = double.NaN;

    // After the seconds, their share of what the row counts as the details write it, " (40%)" (the user's wish, 13 Dec 2026);
    // none after "–".
    public string? TimeAliveShare
    {
        get;
        set => SetFrameProperty(ref field, value);
    }

    // The damage over the time alive instead of the row's whole time (the user's wish, 13 Dec 2026): the DPS column's for one
    // who never died; NaN ("–") as Time alive, and for no time alive. A Sum row has its rows' added up, as the DPS column.
    public double DamagePerSecondAlive
    {
        get;
        set
        {
            if (SetFrameProperty(ref field, value))
                QueueFramePropertyChanged(nameof(DamagePerSecondAliveSuffix));
        }
    } = double.NaN;

    // "/s" as the DPS column has it, none after "–".
    public string? DamagePerSecondAliveSuffix => double.IsNaN(DamagePerSecondAlive) ? null : "/s";

    // Time alive, its share and the DPS alive from the row's dead milliseconds of its time (MainViewModel.DeadMillisecondsOf;
    // null: not known), once Damage is set.
    public void ShowAlive(long? deadMilliseconds, long totalMilliseconds)
    {
        if (deadMilliseconds is not { } dead || totalMilliseconds <= 0)
        {
            (TimeAlive, TimeAliveShare, DamagePerSecondAlive) = (double.NaN, null, double.NaN);
            return;
        }

        var alive = totalMilliseconds - Math.Clamp(dead, 0, totalMilliseconds);
        TimeAlive = CombatantDetailsFlyoutViewModel.AliveSeconds(dead, totalMilliseconds);
        TimeAliveShare = string.Create(System.Globalization.CultureInfo.InvariantCulture, $" ({(double)alive / totalMilliseconds:0%})");
        DamagePerSecondAlive = alive > 0 ? Damage * 1000 / alive : double.NaN;
    }

    // Their combat power and gear score (the user's wish, 16 Dec 2026; ShowPower, MainViewModel.PowerOf); NaN ("–") while
    // not known. Sum rows have none (their cells stay empty). A boss fight's rows show their table row's.
    public double CombatPower
    {
        get;
        set
        {
            if (SetFrameProperty(ref field, value))
                QueueFramePropertyChanged(nameof(CombatPowerText));
        }
    } = double.NaN;

    // "192k", "1.2M" as the Players in sight list writes it; "–" while not known.
    public string CombatPowerText => double.IsNaN(CombatPower) ? "–" : PlayerListViewModel.Power((int)CombatPower);

    public double GearScore
    {
        get;
        set => SetFrameProperty(ref field, value);
    } = double.NaN;

    // The hover text on the name and class: GroupFrame_PowerTip, "–" for a part not known; none while neither is.
    public string? PowerTip
    {
        get;
        set => SetFrameProperty(ref field, value);
    }

    private string? _powerFormat;

    // Shows a combat power and gear score (0: not known), the hover text in `format` (GroupFrame_PowerTip), written anew only
    // when they or the format change; whether either value changed.
    public bool ShowPower(int combatPower, int gearScore, string format)
    {
        var (power, gear) = (combatPower > 0 ? combatPower : double.NaN, gearScore > 0 ? gearScore : double.NaN);
        var changed = !power.Equals(CombatPower) || !gear.Equals(GearScore);
        if (!changed && format == _powerFormat)
            return false;

        (CombatPower, GearScore, _powerFormat) = (power, gear, format);
        PowerTip = combatPower <= 0 && gearScore <= 0
            ? null
            : string.Format(CultureInfo.CurrentCulture, format, combatPower > 0 ? combatPower : (object)"–", gearScore > 0 ? gearScore : (object)"–");
        return changed;
    }

    public ProgressSegment? BarSegment
    {
        get;
        private set => SetFrameProperty(ref field, value);
    }

    public double BossShareRatio
    {
        get;
        set => SetFrameProperty(ref field, value);
    }

    public void UpdateBar(double ratio, IBrush brush)
    {
        var resolvedRatio = Math.Clamp(ratio, 0d, 1d);
        if (resolvedRatio <= 0)
        {
            if (BarSegment.HasValue)
                BarSegment = null;
            return;
        }

        var segment = BarSegment;
        if (segment.HasValue && Math.Abs(segment.Value.Ratio - resolvedRatio) <= 0.000_001 && ReferenceEquals(segment.Value.Brush, brush))
            return;

        BarSegment = new ProgressSegment(resolvedRatio, brush);
    }

    public void UpdateBossShare(double ratio)
    {
        var resolvedRatio = Math.Max(0d, ratio);
        if (Math.Abs(BossShareRatio - resolvedRatio) > 0.000_001)
            BossShareRatio = resolvedRatio;
    }
}
