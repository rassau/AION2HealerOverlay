using System.Buffers.Binary;
using System.Numerics;
using Cloris.Aion2Flow.Protocol.Packets;
using Cloris.Aion2Flow.Protocol.Readers;
using Cloris.Aion2Flow.SceneRuntime.Identity;
using Cloris.Aion2Flow.SceneRuntime.Observation;

namespace Cloris.Aion2Flow.Capture.Streams;

internal static class PacketIdentityHandler
{
    public static bool ParseOwnNicknamePacket(ReadOnlySpan<byte> packet, ref PacketParseContext context)
    {
        if (!Packet3336NicknameParser.TryParse(packet, out var parsed))
        {
            return false;
        }

        // With your combat power (the 0x5636 before it) and gear score, for the meter's CP and GS columns (b133).
        context.Sink.AppendNickname(context.CreateObservationSource(0x3336, packet.Length), parsed.PlayerId, parsed.Nickname, PacketFactionMapper.ToFaction(parsed.FactionCode), isLocalPlayer: true, originServerId: parsed.OriginServerId, legionName: parsed.LegionName,
            combatPower: OwnStats.CombatPower, gearScore: Packet3336NicknameParser.ReadGearScore(packet, parsed.TailOffset));
        context.SetLocalPlayer(parsed.PlayerId);
        // The character's number: whose loot is the player's (PetProgress) and who the player is among a group's rows
        // (GroupLeaves); 0 until the next map change when not found. Its record says where the player is, for whose
        // missing HP counts (StateCodes.OwnPlace), and in a force the player's party number goes to this id (b124): only
        // from a frame as the stream brings it, as a slice the parser tries out would judge the group anew by whatever it
        // holds.
        var character = Packet3336NicknameParser.ReadCharacterNumber(packet, parsed.TailOffset, out var map, out var instance);
        PetProgress.SetOwnCharacter(character);
        GroupLeaves.SetOwnCharacter(character);
        if (character != 0 && PacketStateHandler.IsStreamFrame(context.CurrentStructurePath))
        {
            context.Sink.AppendOwnPlace(context.CreateObservationSource(0x3336, packet.Length), parsed.PlayerId, map, instance);
            GroupLeaves.SetOwnPlace(map, instance);
            GroupLeaves.OwnEntity(parsed.PlayerId, context.Sink, context.CreateObservationSource(0x3336, packet.Length));
        }

        // Where the map change put you: the spot its announcement (0x2136) gave, which this packet repeats at no fixed
        // place. Not the x, y, z before the character number: a saved place, on another map in all 135 recorded.
        if (context.TryGetAnnouncedSpot(packet, out var spot))
            context.FixOwnPosition(0x3336, packet.Length, spot);
        return context.MarkParsed();
    }

    // 0x4a36 comes only about the player's own character, its id first: in 17 recordings every one carried the id of the
    // last own-character packet (0x3336, sent at login and on a map change), or a few seconds before a map's 0x3336 the
    // id it then gave. Up to 50 a minute in fights, so an overlay started after the 0x3336 went by knows the player within
    // seconds: the meter's "you", the group frame and the fight graphs need that. Only a new id goes into the journal.
    public static bool ParseOwnEntity4A36Packet(ReadOnlySpan<byte> packet, ref PacketParseContext context)
    {
        var reader = new PacketSpanReader(packet);
        if (!reader.TryReadVarInt(out _) || !reader.TryAdvance(2) || !reader.TryReadVarInt(out var entityId) || entityId <= 0)
            return false;

        if (entityId != context.LocalPlayerId)
        {
            context.SetLocalPlayer(entityId);
            context.Sink.AppendNickname(context.CreateObservationSource(0x4A36, packet.Length), entityId, string.Empty, isLocalPlayer: true);
        }

        return context.MarkParsed();
    }

    // 0x5636 comes only about the player's own character, their combat power (OwnStats.TryReadCombatPower): at log-in
    // before the 0x3336, which takes it along, and on each change, which goes to the player while their id is known (the
    // user's wish, 16 Dec 2026: the meter's CP column). Only from frames as the stream brings them: 16 bytes turn up in
    // slices of other packets too.
    // ponytail: at a character switch on the same connection the new character's first one (some 5 s before their 0x3336)
    // goes to the old character's id, which has no row on the new map; hold it until the 0x3336 if that ever shows.
    public static bool ParseOwnPower5636Packet(ReadOnlySpan<byte> packet, ref PacketParseContext context)
    {
        if (!OwnStats.TryReadCombatPower(packet, out var combatPower) || !PacketStateHandler.IsStreamFrame(context.CurrentStructurePath))
            return false;

        OwnStats.CombatPower = combatPower;
        if (context.LocalPlayerId > 0)
            context.Sink.AppendNickname(context.CreateObservationSource(0x5636, packet.Length), context.LocalPlayerId, string.Empty, isLocalPlayer: true, combatPower: combatPower);
        return context.MarkParsed();
    }

    // 0x0138 comes only for the player's own skills (three bytes, the skill id), in the batch of the cast (0x0238) it's
    // about, after it: 2,800 of 2,800 in 20 recordings named the player's cast, none anyone else's. Without 0x3336 or
    // 0x4a36 (an overlay started mid-session at a training dummy, which hurts no one) two in a row naming the same caster
    // make them the player. Read only for that, so it still counts as not parsed. Since the Season 2 update (16 Dec 2026)
    // it's 0xb33d in the same layout (7 or 8 bytes): none of 0x0138 that evening, 6,810 of 0xb33d, 97 % of them naming one
    // of the player's casts within 300 ms (0x0138 92 % before); the journal still names it 0x0138.
    public static bool PeekOwnSkill0138Packet(ReadOnlySpan<byte> packet, ref PacketParseContext context)
    {
        var reader = new PacketSpanReader(packet);
        if (context.LocalPlayerId != 0 || !reader.TryReadVarInt(out _) || !reader.TryAdvance(2 + 3) || !reader.TryReadUInt32Le(out var skill))
            return false;

        var entityId = context.MatchOwnSkill(unchecked((uint)skill));
        if (entityId > 0)
        {
            context.SetLocalPlayer(entityId);
            context.Sink.AppendNickname(context.CreateObservationSource(0x0138, packet.Length), entityId, string.Empty, isLocalPlayer: true);
        }

        return false;
    }

    public static bool Parse0994NicknamePacket(ReadOnlySpan<byte> packet, ref PacketParseContext context)
    {
        if (!Packet0994NicknameParser.TryParse(packet, out var parsed))
        {
            return false;
        }

        context.Sink.AppendNickname(context.CreateObservationSource(0x0994, packet.Length), parsed.PlayerId, parsed.Nickname);
        return context.MarkParsed();
    }

    public static bool ParseLegionMetadataPacket(ReadOnlySpan<byte> packet, ref PacketParseContext context)
    {
        if (!Packet2933LegionMetadataParser.TryParse(packet, out var parsed))
        {
            return false;
        }

        context.Sink.AppendNickname(context.CreateObservationSource(0x2933, packet.Length), parsed.EntityId, string.Empty, PacketFactionMapper.ToFaction(parsed.FactionCode), originServerId: parsed.OriginServerId, legionName: parsed.LegionName);
        return context.MarkParsed();
    }

    public static bool ParsePartyProfilePacket(ReadOnlySpan<byte> packet, ref PacketParseContext context)
    {
        var source = context.CreateObservationSource(0x0D92, packet.Length);
        if (PacketPlayerGroupParser.TryParsePartyMember(packet, out var member))
        {
            AppendPlayerGroupMember(context, in source, in member);
            PlayerPositions.LinkCharacter(member.CharacterId, member.EntityId);
            return context.MarkParsed();
        }

        if (!PacketPlayerGroupParser.TryParsePartyProfile(packet, out var profile))
        {
            return false;
        }

        AppendPlayerGroupProfile(context, in source, in profile);
        return context.MarkParsed();
    }

    public static bool ParsePartyStatusPacket(ReadOnlySpan<byte> packet, ref PacketParseContext context)
    {
        if (!PacketPlayerGroupParser.TryParsePartyStatusMember(packet, out var member, out var hp))
        {
            return false;
        }

        var source = context.CreateObservationSource(0x1B92, packet.Length);
        if (context.TryRegisterPartyStatusMember(member.EntityId))
            AppendPlayerGroupMember(context, in source, in member);

        context.Sink.AppendNpcHp(in source, member.EntityId, hp.CurrentHp, hp.MaxHp);
        return context.MarkParsed();
    }

    public static bool ParseForceStatusPacket(ReadOnlySpan<byte> packet, ref PacketParseContext context)
    {
        if (!PacketPlayerGroupParser.TryParseForceStatusMember(packet, out var member, out var hp))
            return false;

        var source = context.CreateObservationSource(0x2B96, packet.Length);
        if (context.TryRegisterForceStatusMember(member.EntityId))
            AppendPlayerGroupMember(context, in source, in member);

        context.Sink.AppendNpcHp(in source, member.EntityId, hp.CurrentHp, hp.MaxHp);
        return context.MarkParsed();
    }

    public static bool ParseForceMemberPacket(ReadOnlySpan<byte> packet, ref PacketParseContext context)
    {
        if (!PacketPlayerGroupParser.TryParseForceMember(packet, out var parsed))
        {
            return false;
        }

        var source = context.CreateObservationSource(0x1D96, packet.Length);
        AppendPlayerGroupMember(context, in source, in parsed);
        return context.MarkParsed();
    }

    public static bool ParseForceProfilePacket(ReadOnlySpan<byte> packet, ref PacketParseContext context)
    {
        if (!PacketPlayerGroupParser.TryParseForceProfile(packet, out var parsed))
        {
            return false;
        }

        var source = context.CreateObservationSource(0x1B96, packet.Length);
        AppendPlayerGroupMember(context, in source, in parsed);
        return context.MarkParsed();
    }

    public static bool ParseForceRosterProfilePacket(ReadOnlySpan<byte> packet, ref PacketParseContext context)
    {
        if (!PacketPlayerGroupParser.TryParseForceRosterProfile(packet, out var profile))
        {
            return false;
        }

        var source = context.CreateObservationSource(0x0A96, packet.Length);
        AppendPlayerGroupProfile(context, in source, in profile);
        return context.MarkParsed();
    }

    public static bool ParseForceRosterSnapshotPacket(ReadOnlySpan<byte> packet, ref PacketParseContext context)
    {
        var members = new PacketPlayerGroupMember[32];
        var profiles = new PacketPlayerGroupProfile[32];
        return AppendRoster(0x0296, packet, PacketPlayerGroupParser.ParseForceRosterSnapshot(packet, members, profiles), members, profiles, ref context);
    }

    // A force roster's rows (0x0296) or its member list's (0x1E96): every row's profile, then the members on your map.
    private static bool AppendRoster(ushort opcode, ReadOnlySpan<byte> packet, PacketPlayerGroupRosterParseResult result, PacketPlayerGroupMember[] members,
        PacketPlayerGroupProfile[] profiles, ref PacketParseContext context)
    {
        if (!result.IsValid)
            return false;

        var source = context.CreateObservationSource(opcode, packet.Length);
        for (var i = 0; i < result.ProfileCount; i++)
            AppendPlayerGroupProfile(context, in source, in profiles[i]);

        for (var i = 0; i < result.MemberCount; i++)
            AppendPlayerGroupMember(context, in source, in members[i]);

        return context.MarkParsed();
    }

    public static bool ParsePartyMemberListPacket(ReadOnlySpan<byte> packet, ref PacketParseContext context)
    {
        var members = new PacketPlayerGroupMember[6];
        var count = PacketPlayerGroupParser.ParsePartyMemberList(packet, members);
        var profiles = new PacketPlayerGroupProfile[6];
        var profileCount = PacketPlayerGroupParser.ParsePartyProfileList(packet, profiles);
        if (count == 0 && profileCount == 0)
        {
            return false;
        }

        // The group's number, whose loot is the player's too (PetProgress).
        PetProgress.ReadGroup(packet);
        var source = context.CreateObservationSource(0x0092, packet.Length);
        for (var i = 0; i < count; i++)
        {
            AppendPlayerGroupMember(context, in source, in members[i]);
            PlayerPositions.LinkCharacter(members[i].CharacterId, members[i].EntityId);
        }

        for (var i = 0; i < profileCount; i++)
        {
            AppendPlayerGroupProfile(context, in source, in profiles[i]);
        }

        return context.MarkParsed();
    }

    // 0x2292, a party member's row as in 0x0D92, sent when the party forms or changes (23 of 27 in 22 recordings, 6-29 Nov
    // 2026), not on each map entry: a member of your party like a join, also one not on your map (entity 0, by server and
    // name); its character id ties their 0x1C92 positions. Until build 113 only that tie was read.
    public static bool ParsePartyMemberDetailPacket(ReadOnlySpan<byte> packet, ref PacketParseContext context)
    {
        var source = context.CreateObservationSource(0x2292, packet.Length);
        if (PacketPlayerGroupParser.TryParsePartyMemberDetail(packet, out var member))
        {
            AppendPlayerGroupMember(context, in source, in member);
            PlayerPositions.LinkCharacter(member.CharacterId, member.EntityId);
            return context.MarkParsed();
        }

        if (!PacketPlayerGroupParser.TryParsePartyMemberDetailProfile(packet, out var profile))
            return false;

        AppendPlayerGroupProfile(context, in source, in profile);
        return context.MarkParsed();
    }

    // 0x1C92, about every 2 s per other party member, wherever they are: character id (8 bytes), four ints, then x, y, z as
    // floats at 24, level and guild name after.
    public static bool ParsePartyMemberPositionPacket(ReadOnlySpan<byte> packet, ref PacketParseContext context)
    {
        var reader = new PacketSpanReader(packet);
        if (!reader.TryReadVarInt(out _) || !reader.TryAdvance(2) || reader.Remaining < 36)
            return false;

        var body = reader.RemainingSpan;
        var position = new Vector3(
            BinaryPrimitives.ReadSingleLittleEndian(body[24..]),
            BinaryPrimitives.ReadSingleLittleEndian(body[28..]),
            BinaryPrimitives.ReadSingleLittleEndian(body[32..]));
        if (!MapPosition.IsOnMap(position))
            return false;

        var characterId = BinaryPrimitives.ReadInt64LittleEndian(body);
        PlayerPositions.UpdateCharacter(characterId, position, context.TimestampMilliseconds);
        context.JournalCharacterPosition(0x1C92, packet.Length, characterId, position);
        return context.MarkParsed();
    }

    // Someone in sight moving (0x..37): entity, a few bytes, then x, y, z as floats; kept for players only. The bytes between
    // depend on the kind of move: 0x1A37 a flags byte and one more; 0x1B37, 0x1C37, 0x1E37, 0x2837 and 0x2937 (flight) a
    // flags byte; both with one more when the flags' lowest bit is set (0x1A37: 224 of about 180,000 in 25 recordings up to
    // 19 Nov 2026, 215 of them more than 100 km off when read without it; 0x2837: players' flags 7, 5, 3 and 1, 95 % within
    // 2 m of their auras, NPCs' 4); 0x2E37 six; 0x3437 (gliding, ~36 m/s) none; 0x1F37, 0x2337, 0x2437, 0x2F37 and 0x3C37
    // (where a blink lands) one. Running and gliding come only as the latter, about once a second on a steady run and
    // every 100-150 ms in fast flight, with their speed in between (PlayerPositions.Moving); each kind agrees with 0x1C92
    // to a metre or three.
    public static bool ParseMovePacket(ReadOnlySpan<byte> packet, ref PacketParseContext context)
    {
        var reader = new PacketSpanReader(packet);
        if (!reader.TryReadVarInt(out _) || reader.Remaining < 2)
            return false;

        var kind = packet[reader.Offset];
        if (!reader.TryAdvance(2) || !reader.TryReadVarInt(out var entityId) || reader.Remaining < 1)
            return false;

        var skip = kind switch
        {
            0x1a => 2 + (reader.RemainingSpan[0] & 1),
            0x1b or 0x1c or 0x1e or 0x28 or 0x29 => 1 + (reader.RemainingSpan[0] & 1),
            0x2e => 6,
            0x34 => 0,
            _ => 1,
        };
        if (!reader.TryAdvance(skip) || reader.Remaining < 12)
            return false;

        var body = reader.RemainingSpan;
        var position = new Vector3(
            BinaryPrimitives.ReadSingleLittleEndian(body),
            BinaryPrimitives.ReadSingleLittleEndian(body[4..]),
            BinaryPrimitives.ReadSingleLittleEndian(body[8..]));
        if (!MapPosition.IsOnMap(position))
            return false;

        // Yours come only now and then (mostly as the server moves you), so they're fixes of your position, never a player
        // in sight: 0x1E37 exact (10 of 10 within 0.1 s of an aura), the other kinds loose (0x1A37: 79 % within 2 m, 98 %
        // within 5 m). Not 0x3C37: where a teleport or blink lands, up to a second ahead (a dungeon device's: 25 m).
        if (entityId == context.LocalPlayerId && entityId > 0)
        {
            if (kind != 0x3c)
                context.FixOwnPosition((ushort)(kind << 8 | 0x37), packet.Length, position, loose: kind != 0x1e);
            return context.MarkParsed();
        }

        PlayerPositions.UpdateMember(entityId, position, context.TimestampMilliseconds);
        // NPCs move on 0x1A37, 0x1B37, 0x1C37, 0x2837 and 0x2937, read right by the skips above (24,664 of 24,664, 1 Dec
        // 2026; 0x2837's flags 4 at +1: 53 of 53 within 3 m of their other moves, 3 Dec 2026).
        NpcSight.Moved(entityId, position, context.TimestampMilliseconds);
        context.JournalPosition((ushort)(kind << 8 | 0x37), packet.Length, entityId, position);
        return context.MarkParsed();
    }

    // Frames that may say where you stand (PacketOwnPositionParser) or that someone's cast begins or is broken off
    // (PacketCastParser), read for that only: like every frame without a case they then go on to the arrival's backup and
    // count as not parsed unless it takes them, so the parser still searches their bodies as before.
    public static bool ParseOwnPositionPacket(ReadOnlySpan<byte> packet, int opcodeOffset, ref PacketParseContext context)
    {
        if (PacketCastParser.TryReadBegun(packet, out var caster, out var skill, out var milliseconds))
            context.TellBossCast(BossCasts.Step.Begins, caster, skill, milliseconds);
        else if (PacketCastParser.TryReadStopped(packet, out caster, out skill))
            context.TellBossCast(BossCasts.Step.Stops, caster, skill);
        if (PacketOwnPositionParser.TryRead(packet, context.LocalPlayerId, out var position, out var loose))
            context.FixOwnPosition((ushort)(packet[opcodeOffset] << 8 | packet[opcodeOffset + 1]), packet.Length, position, loose);
        return PacketStateHandler.ParseMapArrivalByPosition(packet, opcodeOffset, ref context);
    }

    // 0x4736, a player left our sight: entity, then why (1 too far, 2 map change or teleport, 4 released after dying,
    // 10 left the dungeon) and a byte.
    public static bool ParseLeftSightPacket(ReadOnlySpan<byte> packet, ref PacketParseContext context)
    {
        var reader = new PacketSpanReader(packet);
        if (!reader.TryReadVarInt(out _) || !reader.TryAdvance(2) || !reader.TryReadVarInt(out var entityId) || reader.Remaining != 2)
            return false;

        PlayerPositions.LeftSight(entityId);
        return context.MarkParsed();
    }

    public static bool ParseForceMemberListPacket(ReadOnlySpan<byte> packet, ref PacketParseContext context)
    {
        var members = new PacketPlayerGroupMember[32];
        var profiles = new PacketPlayerGroupProfile[32];
        return AppendRoster(0x1E96, packet, PacketPlayerGroupParser.ParseMemberList(packet, members, profiles), members, profiles, ref context);
    }

    public static bool ParseNicknamePacket(ReadOnlySpan<byte> packet, ref PacketParseContext context)
    {
        if (!Packet048DNicknameParser.TryParse(packet, out var parsed))
        {
            return false;
        }

        var source = context.CreateObservationSource(0x048D, packet.Length);
        context.Sink.AppendNickname(in source, parsed.PlayerId, parsed.Nickname, PacketFactionMapper.ToFaction(parsed.FactionCode), originServerId: parsed.OriginServerId, legionName: parsed.LegionName);
        // The game's kill message: read from whole frames only, not from the embedded scan, where a stray match would be a kill.
        if (parsed.KilledEntityId > 0)
        {
            context.Sink.AppendKill(in source, parsed.KilledEntityId, parsed.PlayerId);
            NpcSight.Died(parsed.KilledEntityId);
        }

        return context.MarkParsed();
    }

    private static void AppendPlayerGroupMember(PacketParseContext context, in PacketObservationSource source, in PacketPlayerGroupMember parsed)
    {
        if (parsed.HasIdentityProfile)
        {
            context.Sink.AppendNickname(in source, parsed.EntityId, parsed.Nickname, originServerId: parsed.OriginServerId);
        }

        var membership = parsed.Kind == PacketPlayerGroupKind.Force
            ? PlayerGroupMembership.Force(parsed.GroupId, parsed.SubPartyIndex, parsed.MemberSlotIndex)
            : PlayerGroupMembership.Party(parsed.MemberSlotIndex);
        context.Sink.AppendPlayerGroupMember(in source, parsed.EntityId, in membership);
    }

    private static void AppendPlayerGroupProfile(PacketParseContext context, in PacketObservationSource source, in PacketPlayerGroupProfile profile)
    {
        var membership = profile.Kind == PacketPlayerGroupKind.Force
            ? PlayerGroupMembership.Force(profile.GroupId, profile.SubPartyIndex, profile.MemberSlotIndex)
            : PlayerGroupMembership.Party(profile.MemberSlotIndex);
        context.Sink.AppendPlayerGroupProfile(in source, profile.OriginServerId, profile.Nickname, in membership);
    }
}
