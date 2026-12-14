using Cloris.Aion2Flow.SceneRuntime.Observation;
using Cloris.Aion2Flow.SceneRuntime.Projection;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.ViewModels;

namespace Cloris.Aion2Flow.Tests.Services;

// A player's details (CombatantDetailsFlyoutViewModel) with perfect dodges (PerfectDodge, the user's wish, 11 Dec 2026): a
// hit a perfect dodge caught is an attempt, but Invincible keeps only invulnerability skills and immune phases; "Perfect
// dodge" counts each dodge once, in the row of the first hit it caught in the section, so the rows add up to it. Abcd is
// the player, Efgh another; all made up. It opens no window, so it runs with the windowless tests.
public sealed class PerfectDodgeDetailsTests
{
    private const int Abcd = 1001, Efgh = 1002, Boss = 9001, Add = 9002;
    private const int Strike = 99_990_010, Slam = 99_990_020, Sweep = 99_990_030;

    // Incoming: one dodge catches the boss's Slam, its Sweep, the add's Sweep and the boss's Sweep again (one, in the row
    // of its first hit, Slam); a second dodge and a record without a marker catch a Sweep each; a Slam on an
    // invulnerability skill (another effect) is Invincible. Outgoing: Efgh's one dodge catches two of Abcd's Strikes, and a Strike on the boss in an
    // immune phase is Invincible. With only the add picked, the first dodge counts in the Sweep row.
    [Fact]
    public void Perfect_Dodges_Count_Apart_From_Invincible()
    {
        using var scene = new SceneTestHarness();
        var language = new LanguageService();
        using var localization = new LocalizationService(language);
        using var viewModel = new CombatantDetailsFlyoutViewModel(localization, new UiFrameBatchService());
        scene.AppendNickname(Abcd, "Abcd");
        scene.AppendNickname(Efgh, "Efgh");

        Hit(scene.Owner, Abcd, Boss, Strike, 1_000);
        Hit(scene.Owner, Boss, Abcd, Slam, 1_500);
        Immune(scene.Owner, Boss, Abcd, Slam, 2_000, marker: 501);
        Immune(scene.Owner, Boss, Abcd, Sweep, 2_050, marker: 501);
        Immune(scene.Owner, Add, Abcd, Sweep, 2_060, marker: 501);
        Immune(scene.Owner, Boss, Abcd, Sweep, 2_100, marker: 501);
        Immune(scene.Owner, Boss, Abcd, Sweep, 3_000, marker: 502);
        Immune(scene.Owner, Boss, Abcd, Sweep, 3_500, marker: 0);
        Immune(scene.Owner, Boss, Abcd, Slam, 4_000, marker: 503, effect: 100_031);
        Immune(scene.Owner, Abcd, Efgh, Strike, 5_000, marker: 601);
        Immune(scene.Owner, Abcd, Efgh, Strike, 5_050, marker: 601);
        Immune(scene.Owner, Abcd, Boss, Strike, 6_000, marker: 602, effect: 120_004_011);

        var snapshot = scene.CreateSnapshot();
        viewModel.SelectSceneEncounterCombatant(snapshot.EncounterId, Abcd, snapshot, scene.CreateDetailDelta(snapshot, Abcd));

        var incoming = viewModel.IncomingDamage;
        Assert.Equal((3, 1, 8, 1), (incoming.PerfectDodges, incoming.Invincible, incoming.Attempts, incoming.Hits));
        Assert.Equal(1 / 8d, incoming.InvincibleRate, 10);
        // The Slam row (the one with the invulnerability skill's hit) has the first dodge, though most of its hits were
        // Sweeps; the Sweep row has the other two.
        Assert.Equal([(1, 1, 3), (2, 0, 5)], Rows(incoming));
        Assert.Equal(incoming.PerfectDodges, incoming.Rows.Sum(static row => row.PerfectDodges));

        var outgoing = viewModel.OutgoingDamage;
        Assert.Equal((1, 1, 4, 1), (outgoing.PerfectDodges, outgoing.Invincible, outgoing.Attempts, outgoing.Hits));
        Assert.Equal(1 / 4d, outgoing.InvincibleRate, 10);
        Assert.Equal([(1, 1, 4)], Rows(outgoing));

        foreach (var counterpart in viewModel.IncomingDetail.DamageCounterpartFilter.Counterparts)
            counterpart.IsSelected = counterpart.CombatantId == Add;

        Assert.Equal((1, 0, 1), (incoming.PerfectDodges, incoming.Invincible, incoming.Attempts));
        Assert.Equal([(1, 0, 1)], Rows(incoming));

        static (int, int, int)[] Rows(SkillDetailSectionViewModel section) =>
            [.. section.Rows.Select(static row => (row.PerfectDodges, row.Invincible, row.Attempts)).OrderByDescending(static row => row.Item2)];
    }

    // A direct hit for 100, as the combat and mechanic stores keep it.
    private static void Hit(SceneReadModelOwner owner, int source, int target, int skill, long at)
    {
        var observation = new CombatWireObservation { SkillCode = skill, Damage = 100, HitCount = 1, AttemptCount = 1 };
        var resolution = CombatResolutionTrace.FromPacket(CombatPacketRule.DirectValue, default, default);
        var contribution = new CombatContribution(CombatMetricKind.Damage, CombatDeliveryKind.Direct, 100, resolution);
        owner.Combat.ApplyCombat(source, target, in observation, in contribution, at);
        var mechanic = new CombatMechanicOccurrence(DamageModifiers.None, 1, 1, 0, 0, 0, 0, resolution);
        owner.Mechanics.Apply(source, target, in observation, in mechanic, at, Math.Max(owner.Combat.Revision, owner.Mechanics.Revision) + 1, default);
    }

    // A hit on a target the game showed immune, as PacketCombatHandler builds a 0x0538 link record: with the dodge aura's
    // effect and its instance as the marker a perfect dodge, with another effect an invulnerability skill or immune phase.
    private static void Immune(SceneReadModelOwner owner, int source, int target, int skill, long at, int marker, uint effect = PerfectDodge.EffectRawId)
    {
        var observation = new CombatWireObservation
        {
            SkillCode = skill, BodyResourceEffectRef = ResourceEffectRef.FromRaw(effect), AttemptCount = 1, Marker = marker, Type = 48,
            Modifiers = DamageModifiers.Invincible, OutcomeKind = CombatWireOutcomeKind.PeriodicLinkInvincible
        };
        var mechanic = new CombatMechanicOccurrence(DamageModifiers.Invincible, 0, 1, 0, 1, 0, 0,
            CombatResolutionTrace.FromPacket(CombatPacketRule.PeriodicLinkInvincible, default, default));
        owner.Mechanics.Apply(source, target, in observation, in mechanic, at, Math.Max(owner.Combat.Revision, owner.Mechanics.Revision) + 1, default);
    }
}
