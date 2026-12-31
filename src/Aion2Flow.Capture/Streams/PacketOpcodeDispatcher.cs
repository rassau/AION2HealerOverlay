using Cloris.Aion2Flow.Protocol.Readers;
using Cloris.Aion2Flow.SceneRuntime.Runtime;

namespace Cloris.Aion2Flow.Capture.Streams;

internal static class PacketOpcodeDispatcher
{
    public static bool ParseFramePayload(ReadOnlySpan<byte> payload, ref PacketParseContext context)
        => TryParseExactFrame(payload, ref context);

    public static bool TryParseExactFrame(ReadOnlySpan<byte> packet, ref PacketParseContext context)
    {
        if (!PacketTransportCodec.TryReadTransportLength(packet, 0, out var frameLength) || frameLength != packet.Length)
            return false;

        var reader = new PacketSpanReader(packet);
        if (!reader.TryReadVarInt(out _)) return false;
        if (reader.Remaining < 2) return false;

        var opcode0 = packet[reader.Offset];
        var opcode1 = packet[reader.Offset + 1];
        // The odyle energy, the own stat table, who is or was of your party or force, a dungeon cleared, join requests, the world
        // bosses' and hourly events' times, that the game's map window is open and a match in the Abyss Outland, read on the way (see
        // OdyleEnergy, OwnStats, GroupLeaves and DungeonCleared, which journal what the scene must know of them, JoinRequests,
        // WorldBossTimes, Outland);
        // the frame goes on as before. All but the first two only as the stream brings them: a slice the parser tries out could
        // look like a leave, a clear, a request, a time or a kill.
        OdyleEnergy.Observe(opcode0, opcode1, packet);
        OwnStats.Observe(opcode0, opcode1, packet);
        if (opcode1 is (0x92 or 0x93 or 0x96) && PacketStateHandler.IsStreamFrame(context.CurrentStructurePath))
            GroupLeaves.Observe(opcode0, opcode1, packet, context.Sink, context.CreateObservationSource((ushort)(opcode0 << 8 | opcode1), packet.Length));
        if (opcode1 == 0x44 && PacketStateHandler.IsStreamFrame(context.CurrentStructurePath) && DungeonCleared.Observe(opcode0, opcode1, packet[(reader.Offset + 2)..]))
            context.Sink.AppendDungeonCleared(context.CreateObservationSource((ushort)(opcode0 << 8 | opcode1), packet.Length));
        if (opcode1 == 0x97 && PacketStateHandler.IsStreamFrame(context.CurrentStructurePath))
            JoinRequests.Live.Observe(opcode0, opcode1, packet[(reader.Offset + 2)..], Environment.TickCount64);
        if ((opcode0, opcode1) is (0x01 or 0x0c, 0x91) or (0x05 or 0x07, 0xe3) or (0x00 or 0x01, 0x60) && PacketStateHandler.IsStreamFrame(context.CurrentStructurePath))
            WorldBossTimes.Observe(opcode0, opcode1, packet[(reader.Offset + 2)..], context.ServerNowMilliseconds, context.TimestampMilliseconds);
        if ((opcode0, opcode1) is (<= 0x04, 0x65) or (0x00, 0x61) or (0x02, 0x40) or (0x08 or 0x91, 0x8d) or (0x1c, 0x56) && PacketStateHandler.IsStreamFrame(context.CurrentStructurePath))
        {
            var isNew = Outland.Match is null;
            Outland.Observe(opcode0, opcode1, packet[(reader.Offset + 2)..]);
            // An overlay started in the middle of a match: the scene learns the map from it too, not only at the next 0x0240, up to 5
            // minutes later. Until then players of your own side would be allies.
            if (isNew && Outland.Match is not null && context.Writer.ApplyCurrentMapFromCompositeSceneState(
                    context.CreateObservationSource((ushort)(opcode0 << 8 | opcode1), packet.Length), SceneMapIdClassifier.AbyssOutland, out var started) && started)
                context.ResetPlayerGroupStatus();
        }

        return (opcode0, opcode1) switch
        {
            (0x03, 0x36) => PacketTelemetryHandler.ParseRoundTripEcho0336Packet(packet, ref context),
            (0x02, 0x38) => PacketCombatHandler.ParseCompactControl0238Packet(packet, ref context),
            (0x04, 0x38) => PacketCombatHandler.Parse0438ValuePacket(packet, ref context),
            (0x05, 0x38) => PacketCombatHandler.ParsePeriodicValuePacket(packet, ref context),
            (0x06, 0x38) => PacketCombatHandler.ParseCompactControl0638Packet(packet, ref context),
            (0x22, 0x38) => PacketCooldownHandler.Parse2238Packet(packet, ref context),
            (0x47, 0x38) => PacketCooldownHandler.Parse4738Packet(packet, ref context),
            (0x00, 0x61) => PacketStateHandler.ParseMapScopeSignalPacket(packet, ref context, 0x0061),
            (0x01, 0x61) => PacketStateHandler.ParseMapScopeSignalPacket(packet, ref context, 0x0161),
            (0x21, 0x36) => PacketStateHandler.ParseState2136Packet(packet, ref context),
            (0x23, 0x36) => PacketStateHandler.ParseMapArrival2336Packet(packet, ref context),
            // The map arrival since the game update of 11 Nov 2026 (see Packet2336ArrivalParser).
            (0x51, 0x96) => PacketStateHandler.ParseMapArrival2336Packet(packet, ref context),
            // And since the ones of 18 and 25 Nov and 2 Dec 2026, the one first seen on 10 Dec 2026, Season 2's (16 Dec 2026) and
            // the ones of 23 and 30 Dec 2026.
            (0xf8, 0x4e) or (0x9e, 0xd7) or (0xc8, 0x36) or (0x6f, 0xbf) or (0x16, 0x78) or (0xbc, 0x30) or (0x63, 0xb9) =>
                PacketStateHandler.ParseMapArrival2336Packet(packet, ref context),
            (0x2e, 0x92) => PacketStateHandler.ParseMap2E92Packet(packet, ref context),
            (0x2f, 0x92) => PacketStateHandler.ParseMap2F92Packet(packet, ref context),
            (0x01, 0x40) => PacketStateHandler.ParseState0140Packet(packet, ref context),
            (0x02, 0x40) => PacketStateHandler.ParseState0240Packet(packet, ref context),
            (0x2a, 0x38) => PacketStateHandler.ParseAux2A38Packet(packet, ref context),
            (0x2b, 0x38) => PacketStateHandler.ParseAux2B38Packet(packet, ref context),
            (0x2c, 0x38) => PacketStateHandler.ParseAux2C38Packet(packet, ref context),
            (0x29, 0x33) => PacketIdentityHandler.ParseLegionMetadataPacket(packet, ref context),
            (0x35, 0x38) => PacketCombatHandler.Parse3538SidecarPacket(packet, ref context),
            (0x00, 0x92) => PacketIdentityHandler.ParsePartyMemberListPacket(packet, ref context),
            (0x02, 0x96) => PacketIdentityHandler.ParseForceRosterSnapshotPacket(packet, ref context),
            (0x0a, 0x96) => PacketIdentityHandler.ParseForceRosterProfilePacket(packet, ref context),
            (0x0d, 0x92) => PacketIdentityHandler.ParsePartyProfilePacket(packet, ref context),
            (0x1b, 0x92) => PacketIdentityHandler.ParsePartyStatusPacket(packet, ref context),
            (0x1c, 0x92) => PacketIdentityHandler.ParsePartyMemberPositionPacket(packet, ref context),
            (0x1a or 0x1b or 0x1c or 0x1e or 0x1f or 0x23 or 0x24 or 0x28 or 0x29 or 0x2e or 0x2f or 0x34 or 0x3c, 0x37) => PacketIdentityHandler.ParseMovePacket(packet, ref context),
            (0x47, 0x36) => PacketIdentityHandler.ParseLeftSightPacket(packet, ref context),
            (0x20, 0x92) => PacketStateHandler.ParseBossTarget2092Packet(packet, ref context),
            (0x32, 0x38) => PacketStateHandler.ParseTarget3238Packet(packet, ref context),
            (0x22, 0x92) => PacketIdentityHandler.ParsePartyMemberDetailPacket(packet, ref context),
            (0x1b, 0x96) => PacketIdentityHandler.ParseForceProfilePacket(packet, ref context),
            (0x1d, 0x96) => PacketIdentityHandler.ParseForceMemberPacket(packet, ref context),
            (0x1e, 0x96) => PacketIdentityHandler.ParseForceMemberListPacket(packet, ref context),
            (0x2b, 0x96) => PacketIdentityHandler.ParseForceStatusPacket(packet, ref context),
            (0x1d or 0x2a, 0x37) => PacketStateHandler.ParseState1D37Packet(packet, ref context),
            (0x33, 0x36) => PacketIdentityHandler.ParseOwnNicknamePacket(packet, ref context),
            (0x4a, 0x36) => PacketIdentityHandler.ParseOwnEntity4A36Packet(packet, ref context),
            (0x56, 0x36) => PacketIdentityHandler.ParseOwnPower5636Packet(packet, ref context),
            // The own-skill packet, 0xb33d since Season 2's update (16 Dec 2026).
            (0x01, 0x38) or (0xb3, 0x3d) => PacketIdentityHandler.PeekOwnSkill0138Packet(packet, ref context),
            (0x09, 0x94) => PacketIdentityHandler.Parse0994NicknamePacket(packet, ref context),
            (0x0b, 0x94) => PacketIdentityHandler.Parse0994NicknamePacket(packet, ref context),
            (0x49, 0x36) => PacketStateHandler.ParseState4936Packet(packet, ref context),
            (0x84, 0x56) => PacketStateHandler.ParseWrapped8456Packet(packet, ref context),
            (0x40, 0x36) => PacketStateHandler.ParseSummonPacket(packet, ref context),
            (0x41, 0x36) => PacketStateHandler.ParseState4136Packet(packet, ref context),
            (0x45, 0x36) => PacketStateHandler.ParseState4536Packet(packet, ref context),
            (0x46, 0x36) => PacketStateHandler.ParseState4636Packet(packet, ref context),
            // Placed objects, for the cube finder; they still count as not parsed.
            (0x34, 0x36) => PacketObjectHandler.ParseSpawn3436Packet(packet, ref context),
            (0x35, 0x36) => PacketObjectHandler.ParseState3536Packet(packet, ref context),
            (0x05, 0x8d) => PacketObjectHandler.ParseRemoved058DPacket(packet, ref context),
            // The pets' levels and points and the loot they come from (PetProgress), read once each: parsed, a mirrored copy
            // is dropped. NPCs leaving sight (NpcSight) still count as not parsed.
            (0x00, 0x90) => PetProgress.ReadList(packet) && context.MarkParsed(),
            (0x0d, 0x90) => PetProgress.ReadProgress(packet, context.TimestampMilliseconds) && context.MarkParsed(),
            (0x14, 0x90) => PetProgress.ReadStageUp(packet) && context.MarkParsed(),
            (0x1e, 0x56) => PetProgress.ReadDrop(packet) && context.MarkParsed(),
            (0x1f, 0x56) => PetProgress.ReadPickup(packet, context.TimestampMilliseconds) && context.MarkParsed(),
            (0x42, 0x36) => PacketStateHandler.ParseLeftSight4236Packet(packet, ref context),
            (0x04, 0x8d) => PacketIdentityHandler.ParseNicknamePacket(packet, ref context),
            (0x00, 0x8d) => PacketStateHandler.ParseRemainHpPacket(packet, ref context),
            (0x21, 0x8d) => PacketStateHandler.ParseBattleTogglePacket(packet, ref context),
            (0x05, 0xe0) => PacketStateHandler.ParseStaggerGauge05E0Packet(packet, ref context),
            // Frames that may say where you stand or that a cast begins or is broken off, read for that
            // (ParseOwnPositionPacket); they go on to the arrival's backup.
            (0x03 or 0x09 or 0x0c or 0x0e or 0x16 or 0x1c, 0x38) or (0x3e or 0x3f, 0x37) => PacketIdentityHandler.ParseOwnPositionPacket(packet, reader.Offset, ref context),
            // A force member's position: only GroupLeaves reads it, on the way above (whose it is); it can hold where a member
            // lands, so it's kept from the arrival's backup below.
            (0x2c, 0x96) => false,
            // While a map change waits for its arrival, an unread frame may be the arrival under a new name.
            _ => PacketStateHandler.ParseMapArrivalByPosition(packet, reader.Offset, ref context)
        };
    }
}
