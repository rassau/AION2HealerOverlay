using Avalonia.Media;
using Cloris.Aion2Flow.Collections;
using Cloris.Aion2Flow.Presentation;
using Cloris.Aion2Flow.SceneRuntime.Combat;
using Cloris.Aion2Flow.SceneRuntime.Projection;
using Cloris.Aion2Flow.Services;

namespace Cloris.Aion2Flow.ViewModels;

// The solo meter's columns (Settings → DPS meter → Solo content DPS meter, the user's wish of 21 Dec 2026), left to right
// as its tables show them: the meter's DPS, Σ DMG, HPS and Σ Heal, then the details' damage table's values (the hit kinds
// as rates of the skill's hits), then its healing table's. Saved by name (AppSettings.SoloMeterColumns): add new ones,
// never rename one.
public enum SkillColumn
{
    DamagePerSecond, TotalDamage, HealingPerSecond, TotalHealing,
    Direct, PeriodicDamage, Max, Min, Average, Hits, PeriodicHits, Share, Stagger,
    Critical, Perfect, Smite, MultiHit, Front, Back, Parry, PerfectParry, Block, PerfectBlock, Endurance, Regeneration, Evade, Invincible,
    DirectHealing, PeriodicHealing, DrainHealing,
}

// One of your skills in the solo meter: its row of your details' damage table, the healing of its row there beside it, and
// its DPS and HPS over the table's time.
public sealed class SkillMeterRowViewModel(UiFrameBatchService frameBatchService, CombatantColumnLayoutViewModel columns) : SkillDetailRowViewModel(frameBatchService)
{
    // The columns shown and compact numbers or not, as the players' rows have them.
    public CombatantColumnLayoutViewModel Columns { get; } = columns;

    public double DamagePerSecond { get; private set => SetFrameProperty(ref field, value); }
    public double HealingPerSecond { get; private set => SetFrameProperty(ref field, value); }
    public long Healing { get; private set => SetFrameProperty(ref field, value); }
    public long DirectHealing { get; private set => SetFrameProperty(ref field, value); }
    public long PeriodicHealing { get; private set => SetFrameProperty(ref field, value); }
    public long DrainHealing { get; private set => SetFrameProperty(ref field, value); }
    public ProgressSegment? BarSegment { get; private set => SetFrameProperty(ref field, value); }

    internal void ApplyHealing(in SkillDetailRowData healing) =>
        (Healing, DirectHealing, PeriodicHealing, DrainHealing) = (healing.TotalAmount, healing.DirectAmount, healing.PeriodicAmount, healing.DrainAmount);

    // Per second of the table's time in milliseconds, as the players' rows (SceneCombatSnapshotAdapter).
    internal void ApplyTime(long milliseconds) =>
        (DamagePerSecond, HealingPerSecond) = milliseconds > 0 ? (TotalAmount * 1000d / milliseconds, Healing * 1000d / milliseconds) : (0d, 0d);

    // As CombatantRowViewModel.UpdateBar.
    internal void UpdateBar(double ratio, IBrush brush)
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
}

// A table's skills in the solo meter (the overview's, a boss fight's), counted by MainViewModel.FillSkills.
public sealed class SkillTable(UiFrameBatchService frameBatchService, CombatantColumnLayoutViewModel columns)
{
    private readonly HashSet<SkillBaseKey> _kept = [];

    public KeyedObservableCollection<SkillBaseKey, SkillMeterRowViewModel> Rows { get; } = new(static row => row.BaseKey);

    internal CombatantColumnLayoutViewModel Columns => columns;

    // What the rows were counted from and when (MainViewModel.FillSkills); null: not counted.
    internal MainViewModel.SkillsFill? From { get; set; }
    internal long BuiltAt { get; set; }

    internal void Clear()
    {
        Rows.Clear();
        From = null;
    }

    // Gone skills out, new ones in, the rest updated. A row is keyed by its skill when it's added, so that's set first.
    internal void Fill(List<(SkillDetailRowData Damage, SkillDetailRowData Healing)> skills, Func<int, SkillTip?> describe)
    {
        using var deferral = Rows.SuspendNotifications();
        _kept.Clear();
        foreach (var (damage, _) in skills)
            _kept.Add(damage.BaseKey);
        for (var i = Rows.Count - 1; i >= 0; i--)
        {
            if (!_kept.Contains(Rows[i].BaseKey))
                Rows.RemoveAt(i);
        }

        foreach (var (damage, healing) in skills)
        {
            if (!Rows.TryGetValue(damage.BaseKey, out var row))
                Rows.Add(row = new SkillMeterRowViewModel(frameBatchService, columns) { BaseKey = damage.BaseKey, Describe = describe });
            row.ApplyFrom(in damage);
            row.ApplyHealing(in healing);
        }
    }

    // Each skill's DPS and HPS over the table's time (milliseconds), the highest DPS first (ties: the most healing, then the
    // skill), each with a bar against the highest DPS; none while the table holds no damage.
    internal void Show(long milliseconds, IBrush brush)
    {
        var most = 0d;
        foreach (var row in Rows)
        {
            row.ApplyTime(milliseconds);
            most = Math.Max(most, row.DamagePerSecond);
        }

        Rows.Sort(ByDamagePerSecond);
        foreach (var row in Rows)
            row.UpdateBar(most > 0 ? row.DamagePerSecond / most : 0, brush);
    }

    private static int ByDamagePerSecond(SkillMeterRowViewModel left, SkillMeterRowViewModel right)
    {
        var order = right.DamagePerSecond.CompareTo(left.DamagePerSecond);
        if (order == 0)
            order = right.Healing.CompareTo(left.Healing);
        return order != 0 ? order : left.BaseKey.CompareTo(right.BaseKey);
    }
}

// Counts your skills for the solo meter as your details count them (CombatantDetailsFlyoutViewModel: its outgoing damage
// and healing tables, overhealing as the meter shows it), straight from the events: live the scene writes them in
// (SceneLiveReadModel.WriteDetailEventsWithin), a history entry's come from its saved events (Add). One for every table.
internal sealed class SkillCounter : ICombatDetailEventWriter
{
    private readonly SkillDetailSectionAggregation _damage = new(), _healing = new();
    private readonly HashSet<int> _boss = [];
    private HashSet<int>? _targets;
    private readonly List<SkillDetailRowData> _damageRows = [], _healingRows = [];
    private readonly Dictionary<SkillBaseKey, int> _indexes = [];
    private int _you;
    private bool _includeOverhealing;

    // After Build: your skills, each its damage row with its healing row (one that only healed has an empty damage row).
    internal List<(SkillDetailRowData Damage, SkillDetailRowData Healing)> Skills { get; } = [];

    // A count of yours (you) anew: a boss fight's damage on its boss only (bossId; 0, the overview: on anyone), as the
    // fight's rows count it (BossFightTracker.CountBossDamageOnly); healing on anyone.
    internal void Start(int you, int bossId, bool includeOverhealing)
    {
        (_you, _includeOverhealing) = (you, includeOverhealing);
        _boss.Clear();
        if (bossId != 0)
            _boss.Add(bossId);
        _targets = bossId != 0 ? _boss : null;
        _damage.Reset(hasSubsetFilter: _targets is not null);
        _healing.Reset(hasSubsetFilter: false);
    }

    // Only the details' live feed clears its writer; this one is never given to it.
    void ICombatDetailEventWriter.Clear()
    {
    }

    public void AddMetric(in CombatMetricDetailEvent detailEvent)
    {
        var shown = CombatantDetailsFlyoutViewModel.ToDisplayed(in detailEvent, _includeOverhealing);
        CombatantDetailsFlyoutViewModel.AccumulateMetricSection(_damage, in shown, DetailSectionKind.OutgoingDamage, _you, _targets);
        CombatantDetailsFlyoutViewModel.AccumulateMetricSection(_healing, in shown, DetailSectionKind.OutgoingHealing, _you, null);
    }

    public void AddMechanic(in CombatMechanicDetailEvent detailEvent) =>
        CombatantDetailsFlyoutViewModel.AccumulateMechanicSection(_damage, in detailEvent, DetailSectionKind.OutgoingDamage, _you, _targets);

    public void AddResource(in CombatResourceDetailEvent detailEvent)
    {
    }

    // A history entry's events of yours from one moment to another, both included (as CombatDetailDelta.Within).
    internal void Add(CombatDetailDelta yours, long fromMilliseconds, long toMilliseconds)
    {
        foreach (var detailEvent in yours.MetricEvents)
        {
            if (detailEvent.ObservedAt >= fromMilliseconds && detailEvent.ObservedAt <= toMilliseconds)
                AddMetric(in detailEvent);
        }

        foreach (var detailEvent in yours.MechanicEvents)
        {
            if (detailEvent.ObservedAt >= fromMilliseconds && detailEvent.ObservedAt <= toMilliseconds)
                AddMechanic(in detailEvent);
        }
    }

    // The details' rows of what was counted (SkillDetailRowBuilder), the damage rows in their order, then the skills that
    // only healed.
    internal void Build(SceneDisplayContext? context, LocalizationService localization)
    {
        _damageRows.Clear();
        _healingRows.Clear();
        _indexes.Clear();
        Skills.Clear();
        SkillDetailRowBuilder.BuildDamageRows(_damage.SkillMetrics, _damage.EventCounts, _damage.DamageSamples, _damage.Stagger, context, localization, _damageRows, _indexes);
        _indexes.Clear();
        SkillDetailRowBuilder.BuildHealingRows(_healing.SkillMetrics, _healing.EventCounts, context, localization, _healingRows, _indexes);

        // The builders sort their rows after indexing them: indexed anew.
        _indexes.Clear();
        foreach (var damage in _damageRows)
        {
            _indexes[damage.BaseKey] = Skills.Count;
            Skills.Add((damage, default));
        }

        foreach (var healing in _healingRows)
        {
            if (_indexes.TryGetValue(healing.BaseKey, out var index))
                Skills[index] = (Skills[index].Damage, healing);
            else
                Skills.Add((new SkillDetailRowData { BaseKey = healing.BaseKey, SkillCode = healing.SkillCode, DisplayName = healing.DisplayName }, healing));
        }
    }
}
