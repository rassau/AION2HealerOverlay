using System.Buffers.Binary;
using System.Text;
using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.Protocol.Packets;

namespace Cloris.Aion2Flow.Tests.Capture;

public sealed class PacketPlayerGroupParserTests
{
    [Fact]
    public void PartyProfile_UsesPostUuidRepeatedServerWhenLegacyPrefixDiffers()
    {
        var packet = BuildPacket(
            0x0D,
            0x92,
            BuildPartyIdentityRow(
                rowHeader: 0x00,
                entityId: 0,
                memberSlotIndex: 2,
                originServerId: 1001,
                legacyServerId: 2002,
                nickname: "Profile"));

        Assert.True(PacketPlayerGroupParser.TryParsePartyProfile(packet, out var profile));
        Assert.Equal("Profile", profile.Nickname);
        Assert.Equal(1001, profile.OriginServerId);
    }

    [Fact]
    public void PartyMember_UsesPostUuidRepeatedServerWhenLegacyPrefixDiffers()
    {
        var packet = BuildPacket(
            0x0D,
            0x92,
            BuildPartyIdentityRow(
                rowHeader: 0x03,
                entityId: 42,
                memberSlotIndex: 2,
                originServerId: 1001,
                legacyServerId: 2002,
                nickname: "Member"));

        Assert.True(PacketPlayerGroupParser.TryParsePartyMember(packet, out var member));
        Assert.Equal(42, member.EntityId);
        Assert.Equal("Member", member.Nickname);
        Assert.Equal(1001, member.OriginServerId);
    }

    [Fact]
    public void PartyMemberDetail_CarriesTheCharacterIdAfterTheUuid()
    {
        var row = BuildPartyIdentityRow(rowHeader: 0x03, entityId: 11018, memberSlotIndex: 3, originServerId: 1001, legacyServerId: 1001, nickname: "Rip");
        BinaryPrimitives.WriteInt32LittleEndian(row.AsSpan(47), 227_488);

        Assert.True(PacketPlayerGroupParser.TryParsePartyMemberDetail(BuildPacket(0x22, 0x92, row), out var member));
        Assert.Equal(11018, member.EntityId);
        Assert.Equal(227_488 | (1001L << 48), member.CharacterId);
    }

    [Fact]
    public void PartyMemberList_SkipsMalformedRowAndAcceptsHeaderFive()
    {
        const int validRowOffset = 90;
        var body = new byte[validRowOffset + 56 + 1 + 5];
        body[25] = 0x05;

        var validRow = BuildProfileListRow(0x05, entityId: 77, memberSlotIndex: 3, originServerId: 1001, nickname: "Later");
        validRow.CopyTo(body.AsSpan(validRowOffset));
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(validRowOffset + 48), 123_456);
        var packet = BuildPacket(0x00, 0x92, body);
        var members = new PacketPlayerGroupMember[6];

        var count = PacketPlayerGroupParser.ParsePartyMemberList(packet, members);

        Assert.Equal(1, count);
        Assert.Equal(77, members[0].EntityId);
        Assert.Equal(3, members[0].MemberSlotIndex);
        Assert.Equal("Later", members[0].Nickname);
        // The character id (what 0x1C92 positions come under) is the number with the server in its top 16 bits.
        Assert.Equal(123_456 | (1001L << 48), members[0].CharacterId);
    }

    // Every row read by its uuid (ReadMemberRows, for GroupLeaves), the entity and the character id around it: one of your
    // server (77), one from another server whose row names yours (78, its id of server 2001) and one not on your map (entity
    // 0); the list reader above takes the two on your map, the one from another server too (build 113), with the row's
    // server. And a join row (0x0D92), the same core. Made-up names and ids.
    [Fact]
    public void MemberRows_Are_Read_By_Their_Uuid_From_Every_Server_And_Off_The_Map()
    {
        const long abcd = 0x03E9_0000_0000_1001, efgh = 0x07D1_0000_0000_1002, ijkl = 0x03E9_0000_0000_1003;
        (int Entity, long Character, string Name)[] rows = [(77, abcd, "Abcd"), (78, efgh, "Efgh"), (0, ijkl, "Ijkl")];
        List<byte> body = [.. new byte[25], (byte)rows.Length];
        for (var i = 0; i < rows.Length; i++)
        {
            var row = BuildProfileListRow(0x01, rows[i].Entity, (byte)(i + 1), 1001, rows[i].Name);
            BinaryPrimitives.WriteInt64LittleEndian(row.AsSpan(48), rows[i].Character);
            body.AddRange(row);
            body.AddRange(new byte[91]);
        }

        body.Add(3);
        var packet = BuildPacket(0x00, 0x92, [.. body]);
        var read = new (int EntityId, long CharacterId)[8];
        Assert.Equal([(77, abcd), (78, efgh), (0, ijkl)], read[..PacketPlayerGroupParser.ReadMemberRows(packet, read)]);
        var members = new PacketPlayerGroupMember[6];
        Assert.Equal([(77, 1001), (78, 1001)], members[..PacketPlayerGroupParser.ParsePartyMemberList(packet, members)].Select(static member => (member.EntityId, member.OriginServerId)));

        var join = BuildPartyIdentityRow(rowHeader: 0x03, entityId: 42, memberSlotIndex: 2, originServerId: 1001, legacyServerId: 1001, nickname: "Qrst");
        BinaryPrimitives.WriteInt32LittleEndian(join.AsSpan(47), 0x1005);
        Assert.Equal([(42, 0x03E9_0000_0000_1005L)], read[..PacketPlayerGroupParser.ReadMemberRows(BuildPacket(0x0D, 0x92, join), read)]);
    }

    // A member from another server: their row says your server (1001), the id inside it their own (2001). Every row reader
    // takes them since build 113 (21 such rows in 22 recordings, 6-29 Nov 2026, were skipped), each with the row's server:
    // the party list's row, the join's member and profile rows (0x0D92), the member's details as either (0x2292), the
    // force's compact row (0x1B96) and its roster row (0x0A96). An id of no server (999) is still refused by each.
    [Theory]
    [InlineData(2001, true)]
    [InlineData(999, false)]
    public void Rows_Of_A_Member_From_Another_Server_Are_Read_By_Every_Reader(int idServer, bool read)
    {
        var listRow = BuildProfileListRow(0x01, entityId: 77, memberSlotIndex: 1, originServerId: 1001, nickname: "Efgh");
        BinaryPrimitives.WriteInt64LittleEndian(listRow.AsSpan(48), (long)idServer << 48 | 0x1002);
        var members = new PacketPlayerGroupMember[6];
        var listed = PacketPlayerGroupParser.ParsePartyMemberList(BuildPacket(0x00, 0x92, [.. new byte[25], 1, .. listRow, .. new byte[91], 5]), members);

        var member = IdOf(BuildPartyIdentityRow(rowHeader: 0x03, entityId: 42, memberSlotIndex: 2, originServerId: 1001, legacyServerId: 1001, nickname: "Efgh"), idServer);
        var profile = IdOf(BuildPartyIdentityRow(rowHeader: 0x00, entityId: 0, memberSlotIndex: 2, originServerId: 1001, legacyServerId: 1001, nickname: "Efgh"), idServer);
        var compact = IdOf(BuildPartyIdentityRow(rowHeader: 0x01, entityId: 42, memberSlotIndex: 2, originServerId: 1001, legacyServerId: 1001, nickname: "Efgh"), idServer);
        int?[] servers =
        [
            listed == 1 ? members[0].OriginServerId : null,
            PacketPlayerGroupParser.TryParsePartyMember(BuildPacket(0x0D, 0x92, member), out var join) ? join.OriginServerId : null,
            PacketPlayerGroupParser.TryParsePartyProfile(BuildPacket(0x0D, 0x92, profile), out var joinProfile) ? joinProfile.OriginServerId : null,
            PacketPlayerGroupParser.TryParsePartyMemberDetail(BuildPacket(0x22, 0x92, member), out var detail) ? detail.OriginServerId : null,
            PacketPlayerGroupParser.TryParsePartyMemberDetailProfile(BuildPacket(0x22, 0x92, profile), out var detailProfile) ? detailProfile.OriginServerId : null,
            PacketPlayerGroupParser.TryParseForceProfile(BuildPacket(0x1B, 0x96, compact), out var force) ? force.OriginServerId : null,
            PacketPlayerGroupParser.TryParseForceRosterProfile(BuildPacket(0x0A, 0x96, BuildForceRosterRow(1001, idServer, "Efgh")), out var roster) ? roster.OriginServerId : null,
        ];
        Assert.Equal(Enumerable.Repeat<int?>(read ? 1001 : null, 7), servers);
        Assert.Equal(read ? 1 : 0, listed);

        // A member row whose uuid isn't uuid text, wherever the id's from.
        member[11] = (byte)'x';
        Assert.False(PacketPlayerGroupParser.TryParsePartyMember(BuildPacket(0x0D, 0x92, member), out _));

        // The id's server after the uuid and 6 bytes of its number (the row's 53).
        static byte[] IdOf(byte[] row, int server)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(row.AsSpan(53), (ushort)server);
            return row;
        }
    }

    // A force roster snapshot (0x0296) can come in parts: one declaring 10 rows (i32 at 18) with 4 compact rows from 22, 2 of
    // them on your map, gives those 4 profiles and 2 members (until build 113, nothing).
    [Fact]
    public void A_Force_Roster_Snapshot_In_Parts_Is_Read_Row_By_Row()
    {
        List<byte> body = [.. new byte[18], .. BitConverter.GetBytes(10)];
        string[] names = ["Abcd", "Efgh", "Ijkl", "Mnop"];
        for (var i = 0; i < names.Length; i++)
            body.AddRange(BuildPartyIdentityRow(rowHeader: 0x01, entityId: i < 2 ? 101 + i : 0, memberSlotIndex: (byte)(i + 1), originServerId: 1001, legacyServerId: 1001, nickname: names[i]));

        var result = PacketPlayerGroupParser.ParseForceRosterSnapshot(BuildPacket(0x02, 0x96, [.. body]), new PacketPlayerGroupMember[32], new PacketPlayerGroupProfile[32]);

        Assert.Equal((4, 2, true), (result.ProfileCount, result.MemberCount, result.IsValid));
    }

    // The party list's head (TryReadPartyListHeader): the party at 1, the count of rows after 25 bytes, 9 more with flags bit 0
    // and 121 more with bit 3, and why it came in the last byte; nothing from a body of 25 bytes.
    [Theory]
    [InlineData(0x00, 25)]
    [InlineData(0x01, 34)]
    [InlineData(0x09, 155)]
    public void PartyListHeader_Reads_The_Party_The_Count_And_Why(int flags, int countAt)
    {
        var body = new byte[countAt + 10];
        body[0] = (byte)flags;
        BinaryPrimitives.WriteInt64LittleEndian(body.AsSpan(1), 0x47FE_0000_0000_0001);
        body[countAt] = 4;
        body[^1] = 3;

        Assert.True(PacketPlayerGroupParser.TryReadPartyListHeader(BuildPacket(0x00, 0x92, body), out var party, out var count, out var reason));
        Assert.Equal((0x47FE_0000_0000_0001L, 4, (byte)3), (party, count, reason));
        Assert.False(PacketPlayerGroupParser.TryReadPartyListHeader(BuildPacket(0x00, 0x92, body[..25]), out _, out _, out _));
    }

    private static byte[] BuildPartyIdentityRow(
        byte rowHeader,
        int entityId,
        byte memberSlotIndex,
        ushort originServerId,
        ushort legacyServerId,
        string nickname)
    {
        var nameBytes = Encoding.UTF8.GetBytes(nickname);
        var uuid = Encoding.ASCII.GetBytes("01234567-89ab-cdef-0123-456789abcdef");
        var nameLengthOffset = 11 + uuid.Length + 6 + sizeof(ushort);
        var body = new byte[nameLengthOffset + 1 + nameBytes.Length];
        body[0] = rowHeader;
        body[1] = memberSlotIndex;
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(2), entityId);
        BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(6), originServerId);
        BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(8), legacyServerId);
        body[10] = (byte)uuid.Length;
        uuid.CopyTo(body.AsSpan(11));
        BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(11 + uuid.Length + 6), originServerId);
        body[nameLengthOffset] = (byte)nameBytes.Length;
        nameBytes.CopyTo(body.AsSpan(nameLengthOffset + 1));
        return body;
    }

    // A force roster row (0x0A96): [9 bytes][slot][i32 entity 0][u16 server][its copy]['$'][uuid][6 bytes of the number]
    // [u16 the id's server][name][u32 class code 20].
    private static byte[] BuildForceRosterRow(ushort originServerId, int idServer, string nickname)
    {
        var nameBytes = Encoding.UTF8.GetBytes(nickname);
        var body = new byte[63 + 1 + nameBytes.Length + sizeof(int)];
        body[9] = 1;
        BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(14), originServerId);
        BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(16), originServerId);
        body[18] = (byte)'$';
        Encoding.ASCII.GetBytes("01234567-89ab-cdef-0123-456789abcdef").CopyTo(body.AsSpan(19));
        BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(61), (ushort)idServer);
        body[63] = (byte)nameBytes.Length;
        nameBytes.CopyTo(body.AsSpan(64));
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(64 + nameBytes.Length), 20);
        return body;
    }

    internal static byte[] BuildProfileListRow(byte rowHeader, int entityId, byte memberSlotIndex, ushort originServerId, string nickname)
    {
        var nameBytes = Encoding.UTF8.GetBytes(nickname);
        var uuid = Encoding.ASCII.GetBytes("01234567-89ab-cdef-0123-456789abcdef");
        var body = new byte[56 + 1 + nameBytes.Length];
        body[0] = rowHeader;
        body[1] = 0;
        body[2] = memberSlotIndex;
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(3), entityId);
        BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(7), originServerId);
        body[11] = (byte)uuid.Length;
        uuid.CopyTo(body.AsSpan(12));
        BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(54), originServerId);
        body[56] = (byte)nameBytes.Length;
        nameBytes.CopyTo(body.AsSpan(57));
        return body;
    }

    private static byte[] BuildPacket(byte opcode0, byte opcode1, ReadOnlySpan<byte> body)
    {
        Span<byte> prefix = stackalloc byte[5];
        Assert.True(PacketTransportCodec.TryWriteVarInt(body.Length + 6, prefix, out var prefixLength));
        var packet = new byte[prefixLength + sizeof(ushort) + body.Length];
        prefix[..prefixLength].CopyTo(packet);
        packet[prefixLength] = opcode0;
        packet[prefixLength + 1] = opcode1;
        body.CopyTo(packet.AsSpan(prefixLength + sizeof(ushort)));
        return packet;
    }
}
