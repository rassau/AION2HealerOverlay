using Cloris.Aion2Flow.Controls;
using Cloris.Aion2Flow.Presentation;

namespace Cloris.Aion2Flow.ViewModels;

public sealed class BossFocusViewModel : FrameBatchedObservableObject
{
    public BossFocusViewModel(UiFrameBatchService frameBatchService, long displayKey, int instanceId, int npcCode, int instanceCount, long hp, long maxHp, bool hasHp, bool hasMaxHp)
        : base(frameBatchService)
    {
        DisplayKey = displayKey;
        InstanceId = instanceId;
        NpcCode = npcCode;
        InstanceCount = instanceCount;
        Apply(hp, maxHp, hasHp, hasMaxHp);
    }

    public long DisplayKey { get; }

    public int InstanceId
    {
        get;
        set => SetFrameProperty(ref field, value);
    }

    public int NpcCode
    {
        get;
        set => SetFrameProperty(ref field, value);
    }

    public int InstanceCount
    {
        get;
        set
        {
            if (SetFrameProperty(ref field, Math.Max(1, value)))
            {
                QueueFramePropertyChanged(nameof(HasMultipleInstances));
                QueueFramePropertyChanged(nameof(InstanceCountText));
            }
        }
    } = 1;

    public bool HasMultipleInstances => InstanceCount > 1;

    public string InstanceCountText => $"x{InstanceCount}";

    public double Hp
    {
        get;
        set => SetFrameProperty(ref field, value);
    }

    public double MaxHp
    {
        get;
        set => SetFrameProperty(ref field, value);
    } = 1d;

    public bool HasHp
    {
        get;
        set
        {
            if (SetFrameProperty(ref field, value))
            {
                QueueFramePropertyChanged(nameof(IsHpVisible));
                QueueFramePropertyChanged(nameof(IsMaxHpVisible));
                QueueFramePropertyChanged(nameof(IsMaxHpUnknown));
                QueueFramePropertyChanged(nameof(IsHpUnknown));
            }
        }
    }

    public bool HasMaxHp
    {
        get;
        set
        {
            if (SetFrameProperty(ref field, value))
            {
                QueueFramePropertyChanged(nameof(IsMaxHpVisible));
                QueueFramePropertyChanged(nameof(IsMaxHpUnknown));
                QueueFramePropertyChanged(nameof(IsHpUnknown));
            }
        }
    }

    public double HpRatio
    {
        get;
        set => SetFrameProperty(ref field, value);
    }

    public bool IsHpVisible => HasHp;

    public bool IsMaxHpVisible => HasHp && HasMaxHp;

    public bool IsMaxHpUnknown => HasHp && !HasMaxHp;

    public bool IsHpUnknown => !HasHp;

    public ProgressSegment? BarSegment
    {
        get;
        private set => SetFrameProperty(ref field, value);
    }

    public void Update(int instanceId, int npcCode, int instanceCount, long hp, long maxHp, bool hasHp, bool hasMaxHp)
    {
        InstanceId = instanceId;
        NpcCode = npcCode;
        InstanceCount = instanceCount;
        Apply(hp, maxHp, hasHp, hasMaxHp);
    }

    public void UpdateSegment(ProgressSegment? segment) => BarSegment = segment;

    // The stagger gauge left until the boss is staggered; empty text when the boss has none.
    public ProgressSegment? StaggerSegment
    {
        get;
        private set => SetFrameProperty(ref field, value);
    }

    public string StaggerText
    {
        get;
        private set
        {
            if (SetFrameProperty(ref field, value))
                QueueFramePropertyChanged(nameof(HasStagger));
        }
    } = string.Empty;

    public bool HasStagger => StaggerText.Length > 0;

    public void UpdateStagger(ProgressSegment? segment, string text)
    {
        StaggerSegment = segment;
        StaggerText = text;
    }

    // The pace line (the user's wish, 25 Dec 2026): the part of its HP the boss would have left now if the damage on it went
    // in evenly and killed it just as its time limit runs out. HP below it is fast enough. 0: no line, as the boss has no
    // time limit or it ran out.
    public double PaceRatio
    {
        get;
        private set => SetFrameProperty(ref field, value);
    }

    public string? PaceTip
    {
        get;
        private set => SetFrameProperty(ref field, value);
    }

    // What the pace so far leads to: how long until the boss dies or, too slow for its time limit, how long it will be enraged,
    // from the limit to its death. Empty without a fight going on.
    public string PaceText
    {
        get;
        private set
        {
            if (SetFrameProperty(ref field, value))
                QueueFramePropertyChanged(nameof(HasPaceText));
        }
    } = string.Empty;

    public bool HasPaceText => PaceText.Length > 0;

    public bool IsTooSlow
    {
        get;
        private set => SetFrameProperty(ref field, value);
    }

    private (long StartedAt, double HpThen, long Limit) _pull;
    private (string DiesIn, string Enrage) _paceFormats = ("{0}", "{0}");
    private long _paceSecond;

    // The boss's fight going on: since when (Unix ms; 0: none), the part of its HP it had then, and its time limit (ms; 0: none).
    public void SetPull(long startedAtUnixMilliseconds, double hpThen, long limitMilliseconds, string tipFormat, string diesInFormat, string enrageFormat)
    {
        if (_pull != (startedAtUnixMilliseconds, hpThen, limitMilliseconds))
            (_pull, _paceSecond) = ((startedAtUnixMilliseconds, hpThen, limitMilliseconds), 0);
        _paceFormats = (diesInFormat, enrageFormat);
        PaceTip = limitMilliseconds > 0 ? string.Format(tipFormat, FightGraph.Time((int)(limitMilliseconds / 1_000))) : null;
    }

    // Line and text at this moment, the text once a second.
    public void RefreshPace(long nowUnixMilliseconds)
    {
        var (startedAt, hpThen, limit) = _pull;
        var elapsed = nowUnixMilliseconds - startedAt;
        // To a thousandth, so the line is drawn again only as it moves.
        PaceRatio = limit > 0 && HasMaxHp ? Math.Round(hpThen * Math.Clamp(1 - elapsed / (double)limit, 0, 1), 3) : 0;
        if (_paceSecond == nowUnixMilliseconds / 1_000)
            return;

        _paceSecond = nowUnixMilliseconds / 1_000;
        // From 10 seconds in: the first blows say little about the pace. It's the average since the pull, as the last 10 to 60
        // seconds alone told the end of 56 recorded kills no better overall and jumped about more (a minute before the end the
        // average was off by 8 s, the median).
        var lost = startedAt > 0 && elapsed >= 10_000 && HpRatio > 0 ? hpThen - HpRatio : 0;
        var left = lost > 0 ? elapsed * HpRatio / lost : 0;
        var enraged = elapsed + left - limit;
        IsTooSlow = lost > 0 && limit > 0 && enraged >= 1_000;
        PaceText = lost <= 0 ? string.Empty : IsTooSlow ? string.Format(_paceFormats.Enrage, Short(enraged)) : string.Format(_paceFormats.DiesIn, Short(left));
    }

    // "45s", "1m 30s"; from an hour on "60m+".
    private static string Short(double milliseconds) => (int)Math.Clamp(Math.Round(milliseconds / 1_000), 1, 3_600) switch
    {
        < 60 and var seconds => $"{seconds}s",
        3_600 => "60m+",
        var seconds => $"{seconds / 60}m {seconds % 60:00}s",
    };

    private void Apply(long hp, long maxHp, bool hasHp, bool hasMaxHp)
    {
        var resolvedMaxHp = Math.Max(1, maxHp);
        if (hasHp && hasMaxHp)
        {
            var resolvedHp = Math.Max(0, hp);
            var resolvedHpRatio = Math.Clamp(resolvedHp / (double)resolvedMaxHp, 0d, 1d);
            ApplyValues(resolvedHp, resolvedMaxHp, hasHp: true, hasMaxHp: true, resolvedHpRatio);
        }
        else if (hasHp)
        {
            ApplyValues(Math.Max(0, hp), 1, hasHp: true, hasMaxHp: false, 0);
        }
        else
        {
            ApplyValues(0, 1, hasHp: false, hasMaxHp: false, 0);
        }
    }

    private void ApplyValues(double hp, double maxHp, bool hasHp, bool hasMaxHp, double hpRatio)
    {
        Hp = hp;
        MaxHp = maxHp;
        HasHp = hasHp;
        HasMaxHp = hasMaxHp;
        HpRatio = hpRatio;
    }
}
