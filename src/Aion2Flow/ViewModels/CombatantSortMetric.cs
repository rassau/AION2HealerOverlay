namespace Cloris.Aion2Flow.ViewModels;

// What the meter's rows go by: a column each (a click on its head picks it).
public enum CombatantSortMetric
{
    DamagePerSecond,
    TotalDamage,
    HealingPerSecond,
    TotalHealing,
    DamageTaken,
    UnhealedHealth,
    RecoveryTime,
    Aggro,
    Stagger,
    Kills,
    LastHits,
    Credited,
    Deaths,
    TimeAlive,
    DamagePerSecondAlive,
    // The player's combat power and gear score (the user's wish, 16 Dec 2026).
    CombatPower,
    GearScore,
    BossShare
}
