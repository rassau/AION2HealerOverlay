using Cloris.Aion2Flow.Protocol.Combat;
using Cloris.Aion2Flow.Resources.Catalog;
using Cloris.Aion2Flow.SceneRuntime.Observation;

namespace Cloris.Aion2Flow.SceneRuntime.Combat;

public static class CombatContributionResolver
{
    public static bool TryResolve(
        int sourceId,
        int targetId,
        in CombatWireObservation observation,
        in CombatOccurrenceResolution occurrence,
        out CombatContribution contribution)
    {
        var packet = CombatPacketEvidenceResolver.Evaluate(sourceId, targetId, in observation, in occurrence);
        if (packet.Strength == CombatPacketEvidenceStrength.Proven)
        {
            if (!packet.HasCandidate ||
                !CombatContributionAdmission.IsCandidateAdmissible(sourceId, targetId, packet.Candidate!.Value) ||
                packet.Rule == CombatPacketRule.CompactRecovery && IsNonHealthEffect(CombatSemanticEvidenceResolver.Evaluate(in observation)))
            {
                contribution = default;
                return false;
            }

            return CreateContribution(
                packet.Candidate.Value,
                in packet,
                default,
                CombatResolutionAuthority.Packet,
                occurrence.Materialization,
                occurrence.Association,
                out contribution);
        }

        if (occurrence.Suppression == CombatSuppressionReason.PeriodicPoolSemanticCandidate)
        {
            var poolSemantic = CombatSemanticEvidenceResolver.Evaluate(in observation);
            if (CombatSemanticEvidenceResolver.IsAuthoritativePeriodicShield(in poolSemantic))
            {
                return CreateContribution(
                    poolSemantic.Candidate!.Value,
                    in packet,
                    in poolSemantic,
                    CombatResolutionAuthority.SkillSemantic,
                    occurrence.Materialization,
                    occurrence.Association,
                    out contribution);
            }

            contribution = default;
            return false;
        }

        var semantic = CombatSemanticEvidenceResolver.Evaluate(in observation);
        if (semantic.HasCandidate &&
            semantic.Match != CombatSemanticMatchKind.None &&
            CombatContributionAdmission.IsCandidateAdmissible(sourceId, targetId, semantic.Candidate!.Value))
        {
            return CreateContribution(
                semantic.Candidate.Value,
                in packet,
                in semantic,
                CombatResolutionAuthority.SkillSemantic,
                occurrence.Materialization,
                occurrence.Association,
                out contribution);
        }

        if (packet.Strength == CombatPacketEvidenceStrength.Default &&
            packet.HasCandidate &&
            CombatContributionAdmission.IsCandidateAdmissible(sourceId, targetId, packet.Candidate!.Value) &&
            (!IsNonHealthEffect(in semantic) ||
             packet.Rule != CombatPacketRule.CompactDirectValue && packet.Candidate.Value.Metric == CombatMetricKind.Damage && DealsDirectDamage(in semantic)))
        {
            return CreateContribution(
                packet.Candidate.Value,
                in packet,
                default,
                CombatResolutionAuthority.PacketDefault,
                occurrence.Materialization,
                occurrence.Association,
                out contribution);
        }

        contribution = default;
        return false;
    }

    public static bool TryResolvePacketOnly(
        int sourceId,
        int targetId,
        in CombatWireObservation observation,
        in CombatOccurrenceResolution occurrence,
        out CombatContribution contribution)
    {
        var packet = CombatPacketEvidenceResolver.Evaluate(sourceId, targetId, in observation, in occurrence);
        return TryResolvePacketOnly(sourceId, targetId, in observation, in occurrence, in packet, out contribution);
    }

    public static bool TryResolvePacketOnly(
        int sourceId,
        int targetId,
        in CombatWireObservation observation,
        in CombatOccurrenceResolution occurrence,
        in CombatPacketEvidence packet,
        out CombatContribution contribution)
    {
        if (CombatContributionAdmission.IsSuppressedBeforeResolution(in occurrence) ||
            packet.Strength == CombatPacketEvidenceStrength.None ||
            !packet.HasCandidate ||
            !CombatContributionAdmission.IsCandidateAdmissible(sourceId, targetId, packet.Candidate!.Value))
        {
            contribution = default;
            return false;
        }

        var hasContribution = CreateContribution(
            packet.Candidate.Value,
            in packet,
            default,
            packet.Strength == CombatPacketEvidenceStrength.Proven
                ? CombatResolutionAuthority.Packet
                : CombatResolutionAuthority.PacketDefault,
            occurrence.Materialization,
            occurrence.Association,
            out contribution);
        if (CombatContributionAdmission.IsOccurrenceAdmissible(in occurrence, hasContribution, in contribution))
            return hasContribution;

        contribution = default;
        return false;
    }

    public static bool TryResolveSemanticOnly(
        int sourceId,
        int targetId,
        in CombatWireObservation observation,
        in CombatOccurrenceResolution occurrence,
        out CombatContribution contribution)
    {
        var semantic = CombatSemanticEvidenceResolver.Evaluate(in observation);
        return TryResolveSemanticOnly(sourceId, targetId, in observation, in occurrence, in semantic, out contribution);
    }

    public static bool TryResolveSemanticOnly(
        int sourceId,
        int targetId,
        in CombatWireObservation observation,
        in CombatOccurrenceResolution occurrence,
        in CombatSemanticEvidence semantic,
        out CombatContribution contribution)
    {
        if (CombatContributionAdmission.IsSuppressedBeforeResolution(in occurrence) ||
            !semantic.HasCandidate ||
            semantic.Match == CombatSemanticMatchKind.None ||
            !CombatContributionAdmission.IsCandidateAdmissible(sourceId, targetId, semantic.Candidate!.Value))
        {
            contribution = default;
            return false;
        }

        var packet = new CombatPacketEvidence(
            CombatPacketEvidenceStrength.None,
            ResolveTracePacketRule(in observation, in occurrence),
            null);
        var hasContribution = CreateContribution(
            semantic.Candidate.Value,
            in packet,
            in semantic,
            CombatResolutionAuthority.SkillSemantic,
            occurrence.Materialization,
            occurrence.Association,
            out contribution);
        if (CombatContributionAdmission.IsOccurrenceAdmissible(in occurrence, hasContribution, in contribution))
            return hasContribution;

        contribution = default;
        return false;
    }

    // The game data knows the effect, and it neither damages, heals nor shields, nor applies a buff or debuff (it restores
    // stamina or mana, cuts a cooldown...), so its value isn't HP. Benevolence's 200 stamina every 5 s comes as 20,000 to
    // each party member, and defensive skills "heal" their caster for a flat 15,000-100,000.
    private static bool IsNonHealthEffect(in CombatSemanticEvidence semantic) =>
        semantic.Match == CombatSemanticMatchKind.ExactNode &&
        semantic.Resource.Semantics == SkillSemanticValue.KnownNonQuantified;

    // ponytail: the game data classes a DoT detonation (likely Explode_Dot or Multiply_Dot) that way too, but its skill slot
    // deals direct damage and its value is HP: Elemental Fusion, Hellfire - Max and Triniel's Dagger lost 6 M of a 62.7 M
    // boss (18 Dec 2026), and their hits match the boss's HP and the game's numbers. Those came as ordinary values, so a
    // compact one stays refused (TryResolve), the shape of the non-HP values known (Benevolence's stamina in its test).
    // Ceiling: a non-HP rider sent as an ordinary value in a damaging slot would count as damage, such as the "MP damage"
    // of Siphon or the Assault skills if the game sends one (never seen); check such hits against the target's HP, and
    // class the effect types in the packs if one shows.
    private static bool DealsDirectDamage(in CombatSemanticEvidence semantic) =>
        semantic.Resource.Slot is { } slot && (slot.DirectSemantics.QuantifiedFacets & SkillQuantifiedFacet.DirectDamage) != 0;

    private static CombatPacketRule ResolveTracePacketRule(
        in CombatWireObservation observation,
        in CombatOccurrenceResolution occurrence)
    {
        if (occurrence.PacketRule != CombatPacketRule.None)
            return occurrence.PacketRule;

        return observation.PeriodicRelation == PeriodicEffectRelation.None
            ? CombatPacketRule.DirectValue
            : CombatPacketRule.PeriodicValue;
    }

    private static bool CreateContribution(
        in CombatContributionCandidate candidate,
        in CombatPacketEvidence packet,
        in CombatSemanticEvidence semantic,
        CombatResolutionAuthority authority,
        CombatMaterializationKind materialization,
        CombatAssociationKind association,
        out CombatContribution contribution)
    {
        var resolution = new CombatResolutionTrace(
            packet.Rule,
            semantic.Match,
            authority,
            materialization,
            association,
            semantic.Resource.DirectSemantics,
            semantic.Resource.Semantics,
            semantic.Resource.RawId == 0 ? default : ResourceEffectRef.FromRaw(semantic.Resource.RawId),
            semantic.Resource.NodeKind,
            semantic.Resource.NodeId,
            semantic.Resource.Slot?.SkillId ?? 0,
            semantic.Resource.Slot?.Slot ?? -1,
            semantic.Resource.CandidateSlotCount);
        contribution = new CombatContribution(candidate.Metric, candidate.Delivery, Math.Max(0, candidate.Amount), resolution);
        return candidate.Amount > 0;
    }
}
