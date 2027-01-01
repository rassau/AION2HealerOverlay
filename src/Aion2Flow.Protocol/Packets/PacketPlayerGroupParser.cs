using System.Buffers.Binary;
using Cloris.Aion2Flow.Protocol.Readers;

namespace Cloris.Aion2Flow.Protocol.Packets;

internal enum PacketPlayerGroupKind : byte
{
    Party = 1,
    Force = 2
}

// CharacterId: 6-byte character number + 2-byte server, as 0x1C92 (party member positions) names members.
internal readonly record struct PacketPlayerGroupMember(PacketPlayerGroupKind Kind, int EntityId, uint GroupId, byte SubPartyIndex, byte MemberSlotIndex, int OriginServerId = 0, string Nickname = "", long CharacterId = 0)
{
    public bool HasIdentityProfile => OriginServerId > 0 && !string.IsNullOrEmpty(Nickname);
}

// A member row of any group packet as ReadMemberRows reads it: its core (entity 0 when not on your map; the character id;
// in a force packet its party's number and block's party id, else 0) and, since build 126, its slot (place in its party)
// and server, the name, and what follows the name in all eight row packets: the class code (0 when no valid one follows)
// and HP and max HP (the map's the row came on: at a map change the old one's; 0 and 0 off your map).
internal readonly record struct PacketGroupRow(int EntityId, long CharacterId, byte Party, long PartyId, byte Slot, int Server, string Name, int ClassCode, int Hp,
    int MaxHp);

internal readonly record struct PacketPlayerGroupProfile(PacketPlayerGroupKind Kind, int OriginServerId, string Nickname, uint GroupId, byte SubPartyIndex, byte MemberSlotIndex);

internal readonly record struct PacketPlayerGroupRosterParseResult(int MemberCount, int ProfileCount)
{
    public bool IsValid => ProfileCount > 0;
}

internal static class PacketPlayerGroupParser
{
    private const int PartyRowFixedNamePrefixLength = 110;
    private const int ExpectedUuidLength = 36;
    internal const int MaxForceMemberRows = 32;
    private const int MaxPartyMemberRows = 6;
    private const int ProfileListOffset = 25;
    private const int ProfileListMinimumRowStride = 112;
    private const int ProfileListNameLengthOffset = 56;
    private const int CompactProfileNameLengthOffset = 55;
    private const int ForceRosterSnapshotCountOffset = 18;
    private const int ForceRosterSnapshotRowsOffset = ForceRosterSnapshotCountOffset + sizeof(int);
    private const int GroupStatusFixedTailLength = 25;
    private const int ForceRosterServerOffset = 14;
    private const int ForceRosterUuidMarkerOffset = 18;
    private const int ForceRosterRepeatedServerOffset = ForceRosterUuidMarkerOffset + 1 + ExpectedUuidLength + 6;
    private const int ForceRosterNameLengthOffset = ForceRosterRepeatedServerOffset + sizeof(ushort);

    public static bool TryParsePartyMember(ReadOnlySpan<byte> packet, out PacketPlayerGroupMember member)
    {
        member = default;
        if (!TryReadPayload(packet, 0x0D, 0x92, out var body))
            return false;

        return TryReadDirectPartyMemberRow(body, 0, out member, out _);
    }

    // 0x2292, a party member's row as in 0x0D92, sent when the party forms or changes (23 of 27 in 22 recordings, 6-29 Nov
    // 2026), not on each map entry.
    public static bool TryParsePartyMemberDetail(ReadOnlySpan<byte> packet, out PacketPlayerGroupMember member)
    {
        member = default;
        return TryReadPayload(packet, 0x22, 0x92, out var body) && TryReadDirectPartyMemberRow(body, 0, out member, out _);
    }

    // 0x2292 of a member not on your map (entity 0): their server and name, as 0x0D92's profile row.
    public static bool TryParsePartyMemberDetailProfile(ReadOnlySpan<byte> packet, out PacketPlayerGroupProfile profile)
    {
        profile = default;
        return TryReadPayload(packet, 0x22, 0x92, out var body) && TryReadPartyProfileRow(body, 0, out profile, out _);
    }

    public static bool TryParsePartyStatusMember(ReadOnlySpan<byte> packet, out PacketPlayerGroupMember member, out PacketNpcHpPair hp)
        => TryParseGroupStatusMember(packet, 0x1B, 0x92, PacketPlayerGroupKind.Party, out member, out hp);

    public static bool TryParseForceStatusMember(ReadOnlySpan<byte> packet, out PacketPlayerGroupMember member, out PacketNpcHpPair hp)
        => TryParseGroupStatusMember(packet, 0x2B, 0x96, PacketPlayerGroupKind.Force, out member, out hp);

    // Carries the member's current and max HP, as the party/force frames show them.
    private static bool TryParseGroupStatusMember(ReadOnlySpan<byte> packet, byte opcode0, byte opcode1, PacketPlayerGroupKind kind, out PacketPlayerGroupMember member, out PacketNpcHpPair hp)
    {
        member = default;
        hp = default;
        if (!TryReadPayload(packet, opcode0, opcode1, out var body))
            return false;

        var reader = new PacketSpanReader(body);
        if (!reader.TryReadVarInt(out var entityId) || entityId <= 0 ||
            !reader.TryReadVarInt(out var currentHp) ||
            !reader.TryReadVarInt(out var maxHp) ||
            currentHp < 0 || maxHp <= 0 || currentHp > maxHp ||
            reader.Remaining != GroupStatusFixedTailLength ||
            reader.RemainingSpan[^1] > 1)
        {
            return false;
        }

        member = new PacketPlayerGroupMember(kind, entityId, 0, 0, 0);
        hp = new PacketNpcHpPair(currentHp, maxHp);
        return true;
    }

    public static bool TryParsePartyProfile(ReadOnlySpan<byte> packet, out PacketPlayerGroupProfile profile)
    {
        profile = default;
        if (!TryReadPayload(packet, 0x0D, 0x92, out var body))
            return false;

        return TryReadPartyProfileRow(body, 0, out profile, out _);
    }

    // 0x1D96, a party joining your force or a member moved to another party of it: that party's block, then one of its
    // members' row at 14, read as a roster's (a block of 1-5 rows, state 00 or 03), with their party's number (b124). One
    // not on your map (entity 0) stays unread: GroupLeaves ties them at their spawn, with their number. Until build 124 the
    // row's GroupId was the u32 at 4, the party id's high half: one value for every party and force of a source, which left
    // the member Unknown until your own row of that list came; and only blocks of 1-2 rows in state 03 were read.
    public static bool TryParseForceMember(ReadOnlySpan<byte> packet, out PacketPlayerGroupMember member)
    {
        member = default;
        if (!TryReadPayload(packet, 0x1D, 0x96, out var body) || !TryReadCompactForceProfileRow(body, 14, out var row, out _))
            return false;

        var number = PartyNumber(body, 14, default).Number;
        if (number == 0)
            return false;

        member = row with { SubPartyIndex = number };
        return true;
    }

    public static bool TryParseForceProfile(ReadOnlySpan<byte> packet, out PacketPlayerGroupMember member)
    {
        member = default;
        if (!TryReadPayload(packet, 0x1B, 0x96, out var body))
            return false;

        return TryReadCompactForceProfileRow(body, 0, out member, out _);
    }

    // 0x0A96, a member joining a party of your force (a refill, or one moved there): [u64 party id], then their row at 8. The
    // profile of one not on your map (entity 0); GroupLeaves reads every row by its uuid (ReadMemberRows) and the party id
    // (ReadJoinParty).
    public static bool TryParseForceRosterProfile(ReadOnlySpan<byte> packet, out PacketPlayerGroupProfile profile)
    {
        profile = default;
        if (!TryReadPayload(packet, 0x0A, 0x96, out var body))
            return false;

        return TryReadForceRosterProfileRow(body, 0, out profile, out _);
    }

    // 0x0A96's party id, else 0. No number comes with it: GroupLeaves takes the one a block gave that id (a party id never
    // changed its number: 0 of 51 blocks, b124; rec#28's 0x0A96s named its blocks' ids).
    public static long ReadJoinParty(ReadOnlySpan<byte> packet) =>
        TryReadPayload(packet, 0x0A, 0x96, out var body) && body.Length >= sizeof(long) ? BinaryPrimitives.ReadInt64LittleEndian(body) : 0;

    public static PacketPlayerGroupRosterParseResult ParseForceRosterSnapshot(
        ReadOnlySpan<byte> packet,
        Span<PacketPlayerGroupMember> members,
        Span<PacketPlayerGroupProfile> profiles)
    {
        if (members.Length == 0 || profiles.Length == 0 || !TryReadPayload(packet, 0x02, 0x96, out var body) || body.Length < ForceRosterSnapshotRowsOffset)
            return default;

        var declaredProfileCount = BinaryPrimitives.ReadInt32LittleEndian(body[ForceRosterSnapshotCountOffset..]);
        if (declaredProfileCount is <= 0 or > MaxForceMemberRows || profiles.Length < declaredProfileCount)
            return default;

        // A snapshot can come with fewer rows than it declares (2 of 4 snapshot frames in 22 recordings, 6-29 Nov 2026): the
        // rows it has count.
        return ReadRosterRows(body, ForceRosterSnapshotRowsOffset, declaredProfileCount, members, profiles);
    }

    // The rows of a force roster (0x0296) or member list (0x1E96), found by their shape from offset on, at most maxRows: a
    // profile for every row (never with a number: GroupLeaves carries numbers), a member for every row on your map (entity
    // > 0) with its party's number (PartyNumber: the block's for as many rows as it declares).
    private static PacketPlayerGroupRosterParseResult ReadRosterRows(ReadOnlySpan<byte> body, int offset, int maxRows, Span<PacketPlayerGroupMember> members,
        Span<PacketPlayerGroupProfile> profiles)
    {
        var memberCount = 0;
        var profileCount = 0;
        (byte Number, int Left, long Id) block = default;
        while (profileCount < maxRows && offset <= body.Length - CompactProfileNameLengthOffset - 1)
        {
            if (!TryReadCompactForceRosterRow(body, offset, out var row, out var rowTailOffset))
            {
                offset++;
                continue;
            }

            block = PartyNumber(body, offset, block);
            profiles[profileCount++] = new PacketPlayerGroupProfile(
                PacketPlayerGroupKind.Force,
                row.OriginServerId,
                row.Nickname,
                0,
                0,
                row.MemberSlotIndex);

            if (row.EntityId > 0)
            {
                if (memberCount >= members.Length)
                    return default;

                members[memberCount++] = row with { SubPartyIndex = block.Number };
            }

            offset = Math.Max(rowTailOffset, offset + 1);
        }

        return profileCount > 0 ? new PacketPlayerGroupRosterParseResult(memberCount, profileCount) : default;
    }

    // The party (1-4) of the force a row is in, from the block right before its party's first row: [u64 party][u8 number]
    // [u32 size][u8 rows] (0x0296 after its head, 0x1D96 at 0, 0x1E96 after its count), and the block's rows left after
    // this one. A row without one keeps the last block's number while that block has rows left, else 0: a refused row or
    // header never lends the block before it its number. 115 blocks in 8 recordings and 37 fixtures: size 5, rows as
    // declared, one number per party id, yours = your 0x0092 party's 45 of 45 (b124). The force's number of the party, not
    // MemberSlotIndex (the row's place in its party). With it the block's party id (b125: a 0x0A96 names only that).
    private static (byte Number, int Left, long Id) PartyNumber(ReadOnlySpan<byte> body, int row, (byte Number, int Left, long Id) last)
    {
        var at = row - 14;
        return at >= 0 && body[at + 8] is >= 1 and <= 4 && BinaryPrimitives.ReadUInt32LittleEndian(body[(at + 9)..]) is >= 1 and <= 8 &&
               body[at + 13] >= 1 && body[at + 13] <= body[at + 9] ? (body[at + 8], body[at + 13] - 1, BinaryPrimitives.ReadInt64LittleEndian(body[at..]))
            : last.Left > 0 ? (last.Number, last.Left - 1, last.Id) : default;
    }

    // 0x0092's rows, found by their shape from its count on (CountOffset, the header's rule; until b135 from 34 with flags 1,
    // else from 25).
    public static int ParsePartyMemberList(ReadOnlySpan<byte> packet, Span<PacketPlayerGroupMember> destination)
    {
        if (destination.Length == 0 || !TryReadPayload(packet, 0x00, 0x92, out var body) || body.Length <= ProfileListOffset)
            return 0;

        var offset = CountOffset(body);
        var count = 0;
        while (count < destination.Length &&
               count < MaxPartyMemberRows &&
               offset <= body.Length - ProfileListNameLengthOffset - 1)
        {
            if (!TryReadProfileListMemberRow(body, offset, out var member, out var rowTailOffset))
            {
                offset++;
                continue;
            }

            destination[count++] = member;
            if (!TryFindNextProfileListMemberRow(body, Math.Max(rowTailOffset + 32, offset + ProfileListMinimumRowStride), out offset))
                break;
        }

        return count;
    }

    public static int ParsePartyProfileList(ReadOnlySpan<byte> packet, Span<PacketPlayerGroupProfile> destination)
    {
        if (destination.Length == 0 || !TryReadPayload(packet, 0x00, 0x92, out var body))
            return 0;

        var count = 0;
        var offset = 0;
        while (count < destination.Length && count < MaxPartyMemberRows && offset <= body.Length - CompactProfileNameLengthOffset - 1)
        {
            if (TryReadPartyProfileRow(body, offset, out var profile, out var rowTailOffset))
            {
                destination[count++] = profile;
                offset = Math.Max(rowTailOffset, offset + 1);
                continue;
            }

            offset++;
        }

        return count;
    }

    // 0x1E96, the force's member list (fixtures only, none in the user's recordings): [u8 count of blocks], then each party's
    // block and rows as in 0x0296. Every row is a force row with its block's number (b124): until then rows after a block's
    // first were read as party rows, so another party's members became PartyMember, and rows of 3-5 row blocks or in state
    // 00 were lost (3 of 5 in fixture 20261007155148). Rows are found by their shape, as 0x0296's (84 of 84 read), and take
    // their block by position: the same as walking the declared counts.
    // ponytail: no check that a block's rows are all there (0 of 115 short, b124); drop the frame's numbers if one is.
    public static PacketPlayerGroupRosterParseResult ParseMemberList(ReadOnlySpan<byte> packet, Span<PacketPlayerGroupMember> members, Span<PacketPlayerGroupProfile> profiles)
    {
        if (members.Length == 0 || profiles.Length == 0 || !TryReadPayload(packet, 0x1E, 0x96, out var body))
            return default;

        return ReadRosterRows(body, 1, Math.Min(profiles.Length, MaxForceMemberRows), members, profiles);
    }

    // Every member row of a group packet by its core, [i32 entity][u16 server][u16][u8 36][uuid text][u64 character id]: the
    // same in 0x0092, 0x0D92, 0x2292, 0x0296, 0x0A96, 0x1B96, 0x1D96 and 0x1E96, also for a member whose id names another
    // server than the row (see TryReadDirectPartyMemberRow), whom the readers above skipped until build 113 (14 of 132 list rows,
    // 6-29 Nov 2026), or not on your map (entity 0). As many
    // as fit. In a force packet a row starts 10 bytes before its uuid's length, so each row's party number and its block's
    // party id come with it (PartyNumber, b124; 0 for a row without a block); party packets' rows start elsewhere, so theirs
    // mean nothing. Since build 126 also each row's slot, server, name, class and HP (ReadRowTail).
    public static int ReadMemberRows(ReadOnlySpan<byte> packet, Span<PacketGroupRow> into)
    {
        var reader = new PacketSpanReader(packet);
        if (!reader.TryReadVarInt(out _) || !reader.TryAdvance(2))
            return 0;

        var body = reader.RemainingSpan;
        var count = 0;
        (byte Number, int Left, long Id) block = default;
        for (var at = 8; at + 1 + ExpectedUuidLength + sizeof(long) <= body.Length && count < into.Length; at++)
        {
            if (body[at] != ExpectedUuidLength || !IsUuidText(body.Slice(at + 1, ExpectedUuidLength)))
                continue;

            block = PartyNumber(body, at - 10, block);
            var server = BinaryPrimitives.ReadUInt16LittleEndian(body[(at - 4)..]);
            var (name, classCode, hp, maxHp) = ReadRowTail(body, at + 1 + ExpectedUuidLength + sizeof(long));
            into[count++] = new PacketGroupRow(BinaryPrimitives.ReadInt32LittleEndian(body[(at - 8)..]), BinaryPrimitives.ReadInt64LittleEndian(body[(at + 1 + ExpectedUuidLength)..]),
                block.Number, block.Id, at >= 9 ? body[at - 9] : (byte)0, IsKnownServerId(server) ? server : 0, name, classCode, hp, maxHp);
            at += ExpectedUuidLength + sizeof(long);
        }

        return count;
    }

    // A row's name ([u8 n][text], 45 bytes after its uuid's length) and what follows it in all eight row packets: [i32 class]
    // [varint HP][varint max HP] (b126: 242 of 242 rows of 17 recordings; the class their spawn's 188 of 188). Empty and zeros
    // where the name or the class isn't one.
    private static (string Name, int ClassCode, int Hp, int MaxHp) ReadRowTail(ReadOnlySpan<byte> body, int nameAt)
    {
        if (!NicknameParserUtil.TryReadLengthPrefixedIdentityText(body, nameAt, out var name, out _, out var tail))
            return (string.Empty, 0, 0, 0);
        if (NicknameParserUtil.TryReadClassCode(body, tail) is not int classCode)
            return (name, 0, 0, 0);

        var reader = new PacketSpanReader(body[(tail + sizeof(int))..]);
        return reader.TryReadVarInt(out var hp) && reader.TryReadVarInt(out var maxHp) && hp >= 0 && maxHp >= hp ? (name, classCode, hp, maxHp) : (name, classCode, 0, 0);
    }

    // 0x0092: [u8 flags][u64 party][u64 leader][8 bytes], then the count of rows (CountOffset); the last byte says why it
    // came (3: someone left, the rows are those who stay). 42 of 42 lists, 6-29 Nov 2026.
    public static bool TryReadPartyListHeader(ReadOnlySpan<byte> packet, out long party, out int count, out byte reason)
    {
        (party, count, reason) = (0, 0, 0);
        if (!TryReadPayload(packet, 0x00, 0x92, out var body) || body.Length <= ProfileListOffset)
            return false;

        var at = CountOffset(body);
        if (at >= body.Length)
            return false;

        (party, count, reason) = (BinaryPrimitives.ReadInt64LittleEndian(body[1..]), body[at], body[^1]);
        return true;
    }

    // Where 0x0092's count of rows is, its rows after it: 25, 9 more with flags bit 0, 14 more with bit 1 and 121 more with
    // bit 3. Bit 1 since 16 Dec 2026 (Season 2: 15 of 15 lists that evening matched their rows with it, flags 0x0a, 0x03 and
    // 0x0b at the 4 leaves, which were missed until b135; the block holds no character id, 3 of 4 all zeros); no list
    // recorded before had it.
    private static int CountOffset(ReadOnlySpan<byte> body) =>
        ProfileListOffset + ((body[0] & 1) != 0 ? 9 : 0) + ((body[0] & 2) != 0 ? 14 : 0) + ((body[0] & 8) != 0 ? 121 : 0);

    private static bool TryReadPayload(ReadOnlySpan<byte> packet, byte opcode0, byte opcode1, out ReadOnlySpan<byte> body)
    {
        body = default;
        var reader = new PacketSpanReader(packet);
        if (!reader.TryReadVarInt(out _) || reader.Remaining < 2)
            return false;

        if (packet[reader.Offset] != opcode0 || packet[reader.Offset + 1] != opcode1)
            return false;

        body = packet[(reader.Offset + 2)..];
        return true;
    }

    private static bool TryFindNextProfileListMemberRow(ReadOnlySpan<byte> body, int searchOffset, out int rowOffset)
    {
        for (var offset = Math.Max(0, searchOffset); offset <= body.Length - ProfileListNameLengthOffset - 1; offset++)
        {
            if (TryReadProfileListMemberRow(body, offset, out _, out _))
            {
                rowOffset = offset;
                return true;
            }
        }

        rowOffset = 0;
        return false;
    }

    private static bool TryReadDirectPartyMemberRow(ReadOnlySpan<byte> body, int rowOffset, out PacketPlayerGroupMember member, out int rowLength)
    {
        member = default;
        rowLength = 0;
        if (rowOffset < 0 || rowOffset + 11 > body.Length)
            return false;

        // The row's first byte says which optional parts follow its name (bit 0 a legion's name, bit 1 the u32 after it, bit 2 a
        // part before the combat power): 3 in 225 of 242 rows, 0 (no legion) in 13, 7 in 4 (b126). Until build 126 only 3 was
        // read here, so a member without a legion lost their join and detail rows (1 seen); the profile and compact rows below
        // start with the same mask.
        var memberSlotIndex = body[rowOffset + 1];
        if (body[rowOffset] > 0x07 || memberSlotIndex is < 1 or > 5)
            return false;

        var entityId = BinaryPrimitives.ReadInt32LittleEndian(body[(rowOffset + 2)..]);
        var originServerId = BinaryPrimitives.ReadUInt16LittleEndian(body[(rowOffset + 6)..]);
        if (entityId <= 0 || !IsKnownServerId(originServerId))
            return false;

        // The row's server is the one the member is on, as their spawns and kill messages name it too (55 of 55 members, 1 Jan
        // 2027). The one inside the character id can be another (21 rows in 22 recordings, 6-29 Nov 2026, skipped until build
        // 113; one player in five): where the character was made, it seems. The same in every row reader below.
        var uuidLength = body[rowOffset + 10];
        var repeatedServerOffset = rowOffset + 11 + uuidLength + 6;
        var nameLengthOffset = repeatedServerOffset + sizeof(ushort);
        if (uuidLength != ExpectedUuidLength ||
            nameLengthOffset >= body.Length ||
            !IsUuidText(body.Slice(rowOffset + 11, uuidLength)) ||
            !IsKnownServerId(BinaryPrimitives.ReadUInt16LittleEndian(body[repeatedServerOffset..])))
            return false;

        var nameLength = body[nameLengthOffset];
        if (nameLength == 0 || nameLengthOffset + 1 + nameLength > body.Length)
            return false;

        TryReadIdentityName(body, nameLengthOffset, requireValidText: false, out var nickname, out _);
        rowLength = Math.Min(PartyRowFixedNamePrefixLength + uuidLength + nameLength, body.Length - rowOffset);

        // The 8-byte character id (number, then the server again) sits right after the uuid.
        var characterId = BinaryPrimitives.ReadInt64LittleEndian(body[(rowOffset + 11 + uuidLength)..]);
        member = new PacketPlayerGroupMember(PacketPlayerGroupKind.Party, entityId, 0, 0, memberSlotIndex, originServerId, nickname, characterId);
        return true;
    }

    private static bool TryReadPartyProfileRow(ReadOnlySpan<byte> body, int rowOffset, out PacketPlayerGroupProfile profile, out int rowTailOffset)
    {
        profile = default;
        rowTailOffset = 0;
        if (rowOffset < 0 || rowOffset + CompactProfileNameLengthOffset + 1 > body.Length)
            return false;

        var memberSlotIndex = body[rowOffset + 1];
        if (body[rowOffset] > 0x07 ||
            memberSlotIndex is < 1 or > 6 ||
            BinaryPrimitives.ReadInt32LittleEndian(body[(rowOffset + 2)..]) != 0)
        {
            return false;
        }

        var originServerId = BinaryPrimitives.ReadUInt16LittleEndian(body[(rowOffset + 6)..]);
        if (!IsKnownServerId(originServerId))
            return false;

        var uuidLength = body[rowOffset + 10];
        var repeatedServerOffset = rowOffset + 11 + uuidLength + 6;
        var nameLengthOffset = repeatedServerOffset + 2;
        if (uuidLength != ExpectedUuidLength ||
            !IsUuidText(body.Slice(rowOffset + 11, uuidLength)) ||
            nameLengthOffset >= body.Length ||
            !IsKnownServerId(BinaryPrimitives.ReadUInt16LittleEndian(body[repeatedServerOffset..])))
        {
            return false;
        }

        if (!TryReadIdentityName(body, nameLengthOffset, requireValidText: true, out var nickname, out rowTailOffset))
            return false;

        profile = new PacketPlayerGroupProfile(PacketPlayerGroupKind.Party, originServerId, nickname, 0, 0, memberSlotIndex);
        return true;
    }

    private static bool TryReadForceRosterProfileRow(ReadOnlySpan<byte> body, int rowOffset, out PacketPlayerGroupProfile profile, out int rowTailOffset)
    {
        profile = default;
        rowTailOffset = 0;
        if (rowOffset < 0 || rowOffset + ForceRosterNameLengthOffset + 1 > body.Length)
            return false;

        var memberSlotIndex = body[rowOffset + 9];
        if (memberSlotIndex is < 1 or > 6 ||
            BinaryPrimitives.ReadInt32LittleEndian(body[(rowOffset + 10)..]) != 0)
        {
            return false;
        }

        var originServerId = BinaryPrimitives.ReadUInt16LittleEndian(body[(rowOffset + ForceRosterServerOffset)..]);
        var originServerIdCopy = BinaryPrimitives.ReadUInt16LittleEndian(body[(rowOffset + ForceRosterServerOffset + sizeof(ushort))..]);
        if (!IsKnownServerId(originServerId) || originServerId != originServerIdCopy)
            return false;

        var uuidTextOffset = rowOffset + ForceRosterUuidMarkerOffset + 1;
        var repeatedServerOffset = rowOffset + ForceRosterRepeatedServerOffset;
        var nameLengthOffset = rowOffset + ForceRosterNameLengthOffset;
        if (body[rowOffset + ForceRosterUuidMarkerOffset] != (byte)'$' ||
            !IsUuidText(body.Slice(uuidTextOffset, ExpectedUuidLength)) ||
            !IsKnownServerId(BinaryPrimitives.ReadUInt16LittleEndian(body[repeatedServerOffset..])))
        {
            return false;
        }

        if (!TryReadIdentityName(body, nameLengthOffset, requireValidText: true, out var nickname, out rowTailOffset) ||
            NicknameParserUtil.TryReadClassCode(body, rowTailOffset) is null)
        {
            return false;
        }

        profile = new PacketPlayerGroupProfile(PacketPlayerGroupKind.Force, originServerId, nickname, 0, 0, memberSlotIndex);
        return true;
    }

    private static bool TryReadProfileListMemberRow(ReadOnlySpan<byte> body, int rowOffset, out PacketPlayerGroupMember member, out int rowTailOffset)
    {
        member = default;
        rowTailOffset = 0;
        if (rowOffset < 0 || rowOffset + ProfileListNameLengthOffset + 1 > body.Length)
            return false;

        var memberSlotIndex = body[rowOffset + 2];
        if (body[rowOffset] > 0x05 ||
            body[rowOffset + 1] > 0x07 ||
            memberSlotIndex is < 1 or > 6)
        {
            return false;
        }

        var entityId = BinaryPrimitives.ReadInt32LittleEndian(body[(rowOffset + 3)..]);
        var originServerId = BinaryPrimitives.ReadUInt16LittleEndian(body[(rowOffset + 7)..]);
        if (entityId <= 0 ||
            !IsKnownServerId(originServerId) ||
            body[rowOffset + 11] != ExpectedUuidLength ||
            !IsUuidText(body.Slice(rowOffset + 12, ExpectedUuidLength)) ||
            !IsKnownServerId(BinaryPrimitives.ReadUInt16LittleEndian(body[(rowOffset + 54)..])))
        {
            return false;
        }

        if (!TryReadIdentityName(body, rowOffset + ProfileListNameLengthOffset, requireValidText: true, out var nickname, out rowTailOffset))
            return false;

        var characterId = BinaryPrimitives.ReadInt64LittleEndian(body[(rowOffset + 48)..]);
        member = new PacketPlayerGroupMember(PacketPlayerGroupKind.Party, entityId, 0, 0, memberSlotIndex, originServerId, nickname, characterId);
        return true;
    }

    private static bool TryReadCompactForceProfileRow(ReadOnlySpan<byte> body, int rowOffset, out PacketPlayerGroupMember member, out int rowTailOffset)
    {
        if (!TryReadCompactForceRosterRow(body, rowOffset, out member, out rowTailOffset) || member.EntityId <= 0)
        {
            member = default;
            rowTailOffset = 0;
            return false;
        }

        return true;
    }

    private static bool TryReadCompactForceRosterRow(ReadOnlySpan<byte> body, int rowOffset, out PacketPlayerGroupMember member, out int rowTailOffset)
    {
        member = default;
        rowTailOffset = 0;
        if (rowOffset < 0 || rowOffset + CompactProfileNameLengthOffset + 1 > body.Length)
            return false;

        var memberSlotIndex = body[rowOffset + 1];
        if (body[rowOffset] > 0x07 || memberSlotIndex is < 1 or > 6)
            return false;

        var entityId = BinaryPrimitives.ReadInt32LittleEndian(body[(rowOffset + 2)..]);
        var originServerId = BinaryPrimitives.ReadUInt16LittleEndian(body[(rowOffset + 6)..]);
        if (entityId < 0 ||
            !IsKnownServerId(originServerId) ||
            body[rowOffset + 10] != ExpectedUuidLength ||
            !IsUuidText(body.Slice(rowOffset + 11, ExpectedUuidLength)) ||
            !IsKnownServerId(BinaryPrimitives.ReadUInt16LittleEndian(body[(rowOffset + 53)..])))
        {
            return false;
        }

        if (!TryReadIdentityName(body, rowOffset + CompactProfileNameLengthOffset, requireValidText: true, out var nickname, out rowTailOffset))
            return false;

        member = new PacketPlayerGroupMember(PacketPlayerGroupKind.Force, entityId, 0, 0, memberSlotIndex, originServerId, nickname);
        return true;
    }

    private static bool TryReadIdentityName(ReadOnlySpan<byte> body, int nameLengthOffset, bool requireValidText, out string nickname, out int tailOffset)
    {
        nickname = string.Empty;
        tailOffset = 0;
        if ((uint)nameLengthOffset >= (uint)body.Length)
            return false;

        var nameLength = body[nameLengthOffset];
        var textOffset = nameLengthOffset + 1;
        if (nameLength is < 1 or > NicknameParserUtil.MaxNicknameLength || textOffset + nameLength > body.Length)
            return false;

        if (NicknameParserUtil.TryReadLengthPrefixedIdentityText(body, nameLengthOffset, out nickname, out _, out tailOffset))
            return true;

        tailOffset = textOffset + nameLength;
        return !requireValidText;
    }

    private static bool IsUuidText(ReadOnlySpan<byte> value)
    {
        if (value.Length != ExpectedUuidLength)
            return false;

        for (var i = 0; i < value.Length; i++)
        {
            var b = value[i];
            if (i is 8 or 13 or 18 or 23)
            {
                if (b != (byte)'-')
                    return false;
                continue;
            }

            if (b is not (>= (byte)'0' and <= (byte)'9') &&
                b is not (>= (byte)'A' and <= (byte)'F') &&
                b is not (>= (byte)'a' and <= (byte)'f'))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsKnownServerId(int serverId) => serverId is >= 1000 and <= 2999;
}
