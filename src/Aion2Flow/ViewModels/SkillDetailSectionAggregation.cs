using System.Runtime.InteropServices;
using Cloris.Aion2Flow.SceneRuntime.Combat;
using Cloris.Aion2Flow.SceneRuntime.Projection;

namespace Cloris.Aion2Flow.ViewModels;

internal sealed class SkillDetailSectionAggregation
{
    public readonly Dictionary<CombatEventKey, SkillMetrics> SkillMetrics = [];
    public readonly Dictionary<CombatEventKey, int> EventCounts = [];
    public readonly Dictionary<CombatEventKey, DamageSampleStatistics> DamageSamples = [];
    public readonly Dictionary<CombatEventKey, double> Stagger = [];
    private readonly HashSet<CombatDetailOccurrenceKey> _occurrences = [];
    private readonly HashSet<(int Target, int Marker)> _perfectDodges = [];

    public bool HasSubsetFilter;
    public long FirstObserved;
    public long LastObserved;

    public void Reset(bool hasSubsetFilter)
    {
        SkillMetrics.Clear();
        EventCounts.Clear();
        DamageSamples.Clear();
        Stagger.Clear();
        _occurrences.Clear();
        _perfectDodges.Clear();
        HasSubsetFilter = hasSubsetFilter;
        FirstObserved = long.MaxValue;
        LastObserved = long.MinValue;
    }

    // True for a perfect dodge's first record in the section (PerfectDodge).
    public bool IsNewPerfectDodge(int targetId, int marker) => PerfectDodge.IsNew(_perfectDodges, targetId, marker);

    // The fact's fields it needs, not the 576-byte fact by value.
    public void CountOccurrence(CombatEventKey eventKey, int sourceId, int targetId, long observedAtMilliseconds, long sourceObservationOrdinal, long revision)
    {
        var occurrenceOrdinal = sourceObservationOrdinal >= 0
            ? sourceObservationOrdinal
            : revision;
        if (!_occurrences.Add(new CombatDetailOccurrenceKey(
                eventKey,
                sourceId,
                targetId,
                observedAtMilliseconds,
                occurrenceOrdinal)))
        {
            return;
        }

        ref var eventCount = ref System.Runtime.InteropServices.CollectionsMarshal.GetValueRefOrAddDefault(
            EventCounts,
            eventKey,
            out _);
        eventCount++;
    }

    public void AddStagger(CombatEventKey eventKey, double points)
    {
        if (points > 0)
            CollectionsMarshal.GetValueRefOrAddDefault(Stagger, eventKey, out _) += points;
    }

    public void AddDamageSample(CombatEventKey eventKey, long amount)
    {
        if (amount <= 0)
            return;

        ref var samples = ref CollectionsMarshal.GetValueRefOrAddDefault(DamageSamples, eventKey, out _);
        samples.Add(amount);
    }
}

internal struct DamageSampleStatistics
{
    public long Total { get; private set; }
    public long Minimum { get; private set; }
    public long Maximum { get; private set; }
    public int Count { get; private set; }

    public void Add(long amount)
    {
        if (Count == 0)
        {
            Minimum = amount;
            Maximum = amount;
        }
        else
        {
            Minimum = Math.Min(Minimum, amount);
            Maximum = Math.Max(Maximum, amount);
        }

        Total += amount;
        Count++;
    }
}

internal readonly record struct CombatDetailOccurrenceKey(
    CombatEventKey EventKey,
    int SourceId,
    int TargetId,
    long ObservedAtMilliseconds,
    long ObservationOrdinal);
