using System.Numerics;
using Cloris.Aion2Flow.Protocol.Combat;
using Cloris.Aion2Flow.Protocol.Packets;
using Cloris.Aion2Flow.Protocol.Readers;
using Cloris.Aion2Flow.SceneRuntime.Combat;
using Cloris.Aion2Flow.SceneRuntime.Observation;

namespace Cloris.Aion2Flow.Capture.Streams;

internal static class PacketCombatHandler
{
    public static bool Parse0438ValuePacket(ReadOnlySpan<byte> packet, ref PacketParseContext context)
    {
        FixBySquare(packet, ref context);
        if (Packet0438DamageParser.TryParse(packet, out var parsed))
        {
            var observation = new CombatWireObservation
            {
                SkillCode = parsed.BodySkillVariantRaw,
                BodySkillVariantRaw = parsed.BodySkillVariantRaw,
                LayoutTag = parsed.LayoutTag,
                Flag = parsed.Flag,
                Marker = parsed.Marker,
                Type = parsed.Type,
                Modifiers = parsed.Modifiers,
                Damage = parsed.Damage,
                HitCount = 1,
                AttemptCount = 1,
                Loop = parsed.Loop,
                MultiHitCount = parsed.MultiHitCount,
                DrainHealAmount = parsed.DrainHealAmount,
                RegenerationAmount = parsed.RegenerationAmount,
                DetailRaw = parsed.DetailRaw,
                DetailResourceEffectRef = parsed.DetailResourceEffectRef,
                ChainId = parsed.Unknown
            };

            context.Sink.AppendCombatWireObservation(context.CreateObservationSource(0x0438, packet.Length), parsed.SourceId, parsed.TargetId, in observation);
            if (parsed.TargetId == context.LocalPlayerId && parsed.Damage > 0)
                context.TellBossCast(BossCasts.Step.HitsYou, parsed.SourceId, parsed.BodySkillVariantRaw, parsed.Damage);

            return context.MarkParsed();
        }

        if (Packet0438ImplicitDetailSidecarParser.TryParse(packet, out var implicitDetailSidecar))
        {
            context.Sink.RegisterCompactValue0438(context.CreateObservationSource(0x0438, packet.Length), implicitDetailSidecar.TargetId, implicitDetailSidecar.SourceId, implicitDetailSidecar.BodySkillVariantRaw, implicitDetailSidecar.Marker, implicitDetailSidecar.LayoutTag, implicitDetailSidecar.Type);
            return context.MarkParsed();
        }

        if (Packet0438CompactValueParser.TryParse(packet, out var compact))
        {
            context.Sink.RegisterCompactValue0438(context.CreateObservationSource(0x0438, packet.Length), compact.TargetId, compact.SourceId, compact.BodySkillVariantRaw, compact.Marker, compact.LayoutTag, compact.Type, compact.Value);
            return context.MarkParsed();
        }

        if (!Packet0438CompactSignalParser.TryParse(packet, out var compactSignal))
        {
            return false;
        }

        context.Sink.RegisterCompactValue0438(context.CreateObservationSource(0x0438, packet.Length), compactSignal.TargetId, compactSignal.SourceId, compactSignal.BodySkillVariantRaw, compactSignal.Marker, compactSignal.LayoutTag, compactSignal.Type);
        return context.MarkParsed();
    }

    // A square of Ludra's Trial that strikes you says you stand on it (NpcSight.StruckYou), which your auras often don't
    // while you run there. In it already (3 m from its middle each way) you stay where you are, as of now; else it's the
    // spot in it nearest to your last one, a metre in from its sides, at your height. While a dash of yours shows where it
    // lands, still ahead (PlayerPositions.Dashed), the square you leave says nothing.
    private static void FixBySquare(ReadOnlySpan<byte> packet, ref PacketParseContext context)
    {
        // Every layout of a 0x0438 begins alike: who's struck, two fields, who strikes.
        var reader = new PacketSpanReader(packet);
        if (!reader.TryReadVarInt(out _) || !reader.TryAdvance(2) || !reader.TryReadVarInt(out var struck) || struck != context.LocalPlayerId || struck <= 0 ||
            !reader.TryReadVarInt(out _) || !reader.TryReadVarInt(out _) || !reader.TryReadVarInt(out var by) ||
            !PacketStateHandler.IsStreamFrame(context.CurrentStructurePath) || NpcSight.StruckYou(by, context.TimestampMilliseconds) is not { } middle)
            return;

        if (!PlayerPositions.TryGet(struck, out var last))
            last = new(middle, 0);
        if (last.AtMilliseconds > context.TimestampMilliseconds)
            return;

        var (off, reach) = (Vector3.Abs(last.Position - middle), new Vector3(200, 200, float.PositiveInfinity));
        context.FixOwnPosition(0x0438, packet.Length, off.X < 300 && off.Y < 300 ? last.Position : Vector3.Clamp(last.Position, middle - reach, middle + reach));
    }

    public static bool ParsePeriodicValuePacket(ReadOnlySpan<byte> packet, ref PacketParseContext context)
    {
        if (!Packet0538PeriodicValueParser.TryParse(packet, out var parsed))
        {
            return false;
        }

        if (parsed.IsLinkRecord)
        {
            if (parsed.LinkId > 0 && parsed.TargetId > 0 && parsed.LinkId != parsed.TargetId)
            {
                context.Sink.RememberNpcObservationSource(parsed.TargetId);
                var invincibleObservation = new CombatWireObservation
                {
                    SkillCode = parsed.TailSkillCodeRaw,
                    BodyResourceEffectRef = parsed.BodyResourceEffectRef,
                    Damage = 0,
                    HitCount = 0,
                    AttemptCount = 1,
                    DetailRaw = parsed.LinkId,
                    Marker = parsed.Unknown,
                    Type = 48,
                    PeriodicTailSkillCodeRaw = parsed.TailSkillCodeRaw,
                    PeriodicTailPrefixValue = parsed.TailPrefixValue,
                    PeriodicTailLength = parsed.TailLength,
                    Modifiers = DamageModifiers.Invincible,
                    OutcomeKind = CombatWireOutcomeKind.PeriodicLinkInvincible
                };
                context.Sink.AppendCombatWireObservation(context.CreateObservationSource(0x0538, packet.Length), parsed.LinkId, parsed.TargetId, in invincibleObservation);
            }

            return context.MarkParsed();
        }

        if (IsActiveSkillInvincible(parsed.Mode, parsed.TargetId, parsed.SourceId, parsed.Damage))
        {
            var invincibleObservation = new CombatWireObservation
            {
                SkillCode = parsed.TailSkillCodeRaw,
                BodyResourceEffectRef = parsed.BodyResourceEffectRef,
                Damage = 0,
                HitCount = 0,
                AttemptCount = 1,
                DetailRaw = parsed.Damage,
                Marker = parsed.Unknown,
                Type = parsed.Mode,
                PeriodicTailSkillCodeRaw = parsed.TailSkillCodeRaw,
                PeriodicTailPrefixValue = parsed.TailPrefixValue,
                PeriodicTailLength = parsed.TailLength,
                Modifiers = DamageModifiers.Invincible,
                OutcomeKind = CombatWireOutcomeKind.ActiveSkillInvincible
            };
            context.Sink.AppendCombatWireObservation(context.CreateObservationSource(0x0538, packet.Length), parsed.SourceId, parsed.TargetId, in invincibleObservation);
            return context.MarkParsed();
        }

        // The Abyss Outland's poison on you.
        if (parsed.TailSkillCodeRaw is >= 5_009_000 and <= 5_009_008 && parsed.TargetId == context.LocalPlayerId)
            Outland.Poisoned(parsed.Damage, context.ServerNowMilliseconds);

        var observation = new CombatWireObservation
        {
            SkillCode = parsed.TailSkillCodeRaw,
            BodyResourceEffectRef = parsed.BodyResourceEffectRef,
            ChainId = parsed.Unknown,
            Damage = parsed.Damage,
            HitCount = 1,
            AttemptCount = 1,
            PeriodicRelation = parsed.TargetId == parsed.SourceId ? PeriodicEffectRelation.Self : PeriodicEffectRelation.Target,
            PeriodicMode = parsed.Mode,
            PeriodicTailSkillCodeRaw = parsed.TailSkillCodeRaw,
            PeriodicTailPrefixValue = parsed.TailPrefixValue,
            PeriodicTailLength = parsed.TailLength
        };

        context.Sink.AppendCombatWireObservation(context.CreateObservationSource(0x0538, packet.Length), parsed.SourceId, parsed.TargetId, in observation);
        return context.MarkParsed();
    }

    public static bool ParseCompactControl0238Packet(ReadOnlySpan<byte> packet, ref PacketParseContext context)
    {
        if (!Packet0238CompactControlParser.TryParse(packet, out var parsed))
        {
            return false;
        }

        context.RememberCast(parsed.SourceId, parsed.BodyCodeRaw);
        context.TellBossCast(BossCasts.Step.GoesOff, parsed.SourceId, unchecked((int)parsed.BodyCodeRaw));
        context.Sink.RegisterCompactControl0238(
            context.CreateObservationSource(0x0238, packet.Length),
            parsed.SourceId,
            parsed.Mode,
            parsed.BodyCodeRaw,
            parsed.Marker,
            parsed.Flag,
            parsed.EchoSourceId,
            parsed.AvailableCountAfterControl,
            parsed.CooldownMilliseconds);
        // An aimed skill (flag 2): its echo is the target, whom a player in sight is on (PlayerPositions.Aimed). Aimed at
        // you by someone else it holds where you stand, loosely (84 % within 2 m, 96 % within 5 m), but for three NPC skills
        // that aim 3-5 m beside you (53 of 1,467 at you; their 0x0938 holds you).
        // ponytail: those three by their code; another skill aiming beside you is only a loose fix, never above a fresh
        // exact one. Add its code if one shows.
        if (parsed.Flag == 2)
        {
            PlayerPositions.Aimed(parsed.SourceId, parsed.EchoSourceId, context.TimestampMilliseconds);
            if (parsed.TargetPosition is { } spot && parsed.EchoSourceId == context.LocalPlayerId && parsed.SourceId != parsed.EchoSourceId &&
                parsed.BodyCodeRaw is not (1_227_340 or 1_802_800 or 1_216_100))
                context.FixOwnPosition(0x0238, packet.Length, spot, loose: true);
            // Your dash, cast at yourself: there the x, y, z is where it goes, a unit vector (x 100, cm) on the map plane in
            // 2,523 of 2,523 (PlayerPositions.Dashed).
            if (parsed.TargetPosition is { } way && parsed.SourceId == context.LocalPlayerId && parsed.EchoSourceId == parsed.SourceId &&
                DashMeters(parsed.BodyCodeRaw) is { } meters && Math.Abs(way.Z) < 10 &&
                new Vector2(way.X, way.Y).Length() is >= 90f and <= 110f && PacketStateHandler.IsStreamFrame(context.CurrentStructurePath))
                PlayerPositions.Dashed(context.LocalPlayerId, Vector2.Normalize(new Vector2(way.X, way.Y)), meters, context.TimestampMilliseconds);
        }

        return context.MarkParsed();
    }

    // How far your dashes go, fitted on where your next position put you after 2,523 of them (adjust as measured).
    // ponytail: only your Cleric's two dashes are known; another class's dash (a cast at itself whose x, y, z is such a
    // vector) shows as a jump at its next position until a recording of it adds its code here.
    private static double? DashMeters(uint skill) => skill switch
    {
        17_000_100 => 7.0,
        17_000_101 => 8.8,
        _ => null,
    };

    public static bool ParseCompactControl0638Packet(ReadOnlySpan<byte> packet, ref PacketParseContext context)
    {
        if (!Packet0638CompactControlParser.TryParse(packet, out var parsed))
        {
            return false;
        }

        context.Sink.RegisterCompactControl0638(context.CreateObservationSource(0x0638, packet.Length), parsed.SourceId, parsed.BodyResourceEffectRef, parsed.Marker, parsed.Flag);
        return context.MarkParsed();
    }

    public static bool TryParseCompactControl0238At(ReadOnlySpan<byte> packet, int opcodeOffset, ref PacketParseContext context, out int consumed)
    {
        consumed = 0;
        var payload = packet[opcodeOffset..];
        if (payload.Length < 2 || payload[0] != 0x02 || payload[1] != 0x38)
            return false;

        var reader = new PacketSpanReader(payload);
        if (!reader.TryAdvance(2)) return false;
        if (!reader.TryReadVarInt(out var sourceId)) return false;
        if (!reader.TryReadVarInt(out var mode)) return false;
        if (!reader.TryReadUInt32Le(out var bodyResourceEffectRefRaw)) return false;
        if (!reader.TryReadByte(out var marker)) return false;
        if (!reader.TryReadByte(out var flag)) return false;
        if (!reader.TryReadVarInt(out var echoSourceId)) return false;
        if (sourceId <= 0 || bodyResourceEffectRefRaw == 0) return false;

        consumed = ResolveEmbedded0238Length(ref reader);
        var previous = context.EnterStructure(PacketStructureKind.EmbeddedFrame, opcodeOffset, consumed, 2, Math.Max(0, consumed - 2), 0);
        try
        {
            context.Sink.RegisterCompactControl0238(context.CreateObservationSource(0x0238, consumed), sourceId, mode, unchecked((uint)bodyResourceEffectRefRaw), marker, flag, echoSourceId);
            if (flag == 2)
                PlayerPositions.Aimed(sourceId, echoSourceId, context.TimestampMilliseconds);
            return context.MarkParsed();
        }
        finally
        {
            context.RestoreStructure(previous);
        }
    }

    private static int ResolveEmbedded0238Length(ref PacketSpanReader reader)
    {
        var consumed = reader.Offset;
        var tailLength = Packet0238CompactControlParser.ResolveZeroPrefixedTailLength(reader.RemainingSpan);
        if (tailLength > 0)
            return consumed + tailLength;

        return consumed;
    }

    public static bool TryParseCompactControl0638At(ReadOnlySpan<byte> packet, int opcodeOffset, ref PacketParseContext context, out int consumed)
    {
        consumed = 0;
        var payload = packet[opcodeOffset..];
        if (payload.Length < 2 || payload[0] != 0x06 || payload[1] != 0x38)
            return false;

        var reader = new PacketSpanReader(payload);
        if (!reader.TryAdvance(2)) return false;
        if (!reader.TryReadVarInt(out var sourceId)) return false;
        if (!reader.TryReadUInt32Le(out var bodyResourceEffectRefRaw)) return false;
        if (!reader.TryReadByte(out var marker)) return false;
        if (!reader.TryReadByte(out var flag)) return false;
        if (sourceId <= 0 || bodyResourceEffectRefRaw == 0) return false;

        consumed = reader.Offset;
        var previous = context.EnterStructure(PacketStructureKind.EmbeddedFrame, opcodeOffset, consumed, 2, Math.Max(0, consumed - 2), 0);
        try
        {
            context.Sink.RegisterCompactControl0638(context.CreateObservationSource(0x0638, consumed), sourceId, ResourceEffectRef.FromRaw(bodyResourceEffectRefRaw), marker, flag);
            return context.MarkParsed();
        }
        finally
        {
            context.RestoreStructure(previous);
        }
    }

    public static bool Parse3538SidecarPacket(ReadOnlySpan<byte> packet, ref PacketParseContext context)
    {
        if (!Packet3538SidecarParser.TryParse(packet, out _))
        {
            return false;
        }

        return context.MarkParsed();
    }

    public static bool TryParseDamageAt(ReadOnlySpan<byte> packet, int opcodeOffset, ref PacketParseContext context, out int consumed)
    {
        var payload = packet[opcodeOffset..];
        if (!Packet0438DamageParser.TryParsePayload(payload, out var parsed, out consumed))
        {
            return false;
        }

        if (!IsCurrentEmbedded0438DamageShape(parsed.LayoutTag, parsed.Flag, parsed.Type)) return false;
        if (parsed.Damage <= 0) return false;

        if (!context.Sink.IsKnownEntity(parsed.SourceId) && !context.Sink.IsKnownEntity(parsed.TargetId))
        {
            return false;
        }

        var previous = context.EnterStructure(PacketStructureKind.EmbeddedFrame, opcodeOffset, consumed, 2, Math.Max(0, consumed - 2), 0);
        try
        {
            var observation = new CombatWireObservation
            {
                SkillCode = parsed.BodySkillVariantRaw,
                BodySkillVariantRaw = parsed.BodySkillVariantRaw,
                LayoutTag = parsed.LayoutTag,
                Flag = parsed.Flag,
                Marker = parsed.Marker,
                Type = parsed.Type,
                Modifiers = parsed.Modifiers,
                ChainId = parsed.Unknown,
                Damage = parsed.Damage,
                HitCount = 1,
                AttemptCount = 1,
                Loop = parsed.Loop,
                MultiHitCount = parsed.MultiHitCount,
                DrainHealAmount = parsed.DrainHealAmount,
                RegenerationAmount = parsed.RegenerationAmount,
                DetailRaw = parsed.DetailRaw,
                DetailResourceEffectRef = parsed.DetailResourceEffectRef
            };

            context.Sink.AppendCombatWireObservation(context.CreateObservationSource(0x0438, consumed), parsed.SourceId, parsed.TargetId, in observation);

            return context.MarkParsed();
        }
        finally
        {
            context.RestoreStructure(previous);
        }
    }

    public static bool TryParsePeriodicValuePacketAt(ReadOnlySpan<byte> packet, int opcodeOffset, ref PacketParseContext context, out int consumed)
    {
        consumed = 0;

        var payload = packet[opcodeOffset..];
        if (payload.Length < 2 || payload[0] != 0x05 || payload[1] != 0x38)
        {
            return false;
        }

        var reader = new PacketSpanReader(payload);
        if (!reader.TryAdvance(2)) return false;
        if (!reader.TryReadVarInt(out var targetId)) return false;
        if (reader.Remaining < 1) return false;
        var mode = payload[reader.Offset];
        if (!reader.TryAdvance(1)) return false;
        if (!IsCurrentEmbedded0538ValueShape(mode)) return false;
        if (!reader.TryReadVarInt(out var sourceId)) return false;
        if (sourceId == 0 || targetId == 0) return false;
        if (!reader.TryReadVarInt(out var unknownInfo)) return false;
        if (!reader.TryReadUInt32Le(out var bodyResourceEffectRefRaw)) return false;
        var bodyResourceEffectRef = ResourceEffectRef.FromRaw(bodyResourceEffectRefRaw);

        if (!reader.TryReadVarInt(out var damage)) return false;
        if (damage <= 0) return false;

        if (sourceId == targetId && !IsActiveSkillInvincible(mode, targetId, sourceId, damage))
        {
            return false;
        }

        if (!context.Sink.IsKnownEntity(sourceId) && !context.Sink.IsKnownEntity(targetId))
        {
            return false;
        }

        consumed = reader.Offset;
        var previous = context.EnterStructure(PacketStructureKind.EmbeddedFrame, opcodeOffset, consumed, 2, Math.Max(0, consumed - 2), 0);
        try
        {
            if (IsActiveSkillInvincible(mode, targetId, sourceId, damage))
            {
                var invincibleObservation = new CombatWireObservation
                {
                    ChainId = unknownInfo,
                    Damage = 0,
                    HitCount = 0,
                    AttemptCount = 1,
                    DetailRaw = damage,
                    Type = mode,
                    BodyResourceEffectRef = bodyResourceEffectRef,
                    Modifiers = DamageModifiers.Invincible,
                    OutcomeKind = CombatWireOutcomeKind.ActiveSkillInvincible
                };
                context.Sink.AppendCombatWireObservation(context.CreateObservationSource(0x0538, consumed), sourceId, targetId, in invincibleObservation);
                return context.MarkParsed();
            }

            var observation = new CombatWireObservation
            {
                ChainId = unknownInfo,
                BodyResourceEffectRef = bodyResourceEffectRef,
                Damage = damage,
                HitCount = 1,
                AttemptCount = 1,
                PeriodicRelation = PeriodicEffectRelation.Target,
                PeriodicMode = mode
            };

            context.Sink.AppendCombatWireObservation(context.CreateObservationSource(0x0538, consumed), sourceId, targetId, in observation);
            return context.MarkParsed();
        }
        finally
        {
            context.RestoreStructure(previous);
        }
    }

    internal static bool IsCurrentEmbedded0438DamageShape(int layoutTag, int flag, int type) =>
        layoutTag is >= 4 and <= 126 &&
        (layoutTag & 1) == 0 &&
        (layoutTag & 0x04) != 0 &&
        flag is 0 or 4 or 16 or 20 &&
        type is 0 or 1 or 2 or 3 or 8 or 9;

    internal static bool IsCurrentEmbedded0438CombatValue(int damage, int drainHealAmount, int regenerationAmount, DamageModifiers modifiers) =>
        damage > 0 ||
        drainHealAmount > 0 ||
        regenerationAmount > 0 ||
        (modifiers & (DamageModifiers.Evade | DamageModifiers.Invincible)) != 0;

    internal static bool IsCurrentEmbedded0538ValueShape(int mode) =>
        mode is 0 or 1 or 2 or 8 or 9 or 10 or 11 or 12 or 14 or 15 or 48 or 56 or 74;

    private static bool IsActiveSkillInvincible(int mode, int targetId, int sourceId, int packetValue) => mode == 56 && targetId > 0 && targetId == sourceId && packetValue > 0;
}
