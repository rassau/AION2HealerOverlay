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

    // UHS ÷ damage taken as it's shown (FightGraph.ShownSeconds); NaN for none ("–").
    public double RecoveryTime
    {
        get;
        set => SetFrameProperty(ref field, value);
    }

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

    public bool HasDeaths => Deaths > 0;

    // Whole seconds alive in what the row counts, as their details' Time alive (MainViewModel.TimeAliveOf); NaN ("–") without
    // HP of theirs, without a time, or while it's worked out. A boss fight's Sum row has none.
    public double TimeAlive
    {
        get;
        set => SetFrameProperty(ref field, value);
    } = double.NaN;

    public ProgressSegment? BarSegment
    {
        get;
        private set => SetFrameProperty(ref field, value);
    }

    public double BossShareRatio
    {
        get;
        private set => SetFrameProperty(ref field, value);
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
