using System.Buffers.Binary;
using System.Text;
using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.Protocol.Packets;

namespace Cloris.Aion2Flow.Tests.Capture;

public sealed class PacketPlayerGroupParserTests
{
    // Made-up characters: the 6-byte number, the server on top (Ijkl of server 2001).
    private const long Abcd = 0x03E9_0000_0000_1001, Efgh = 0x03E9_0000_0000_1002, Ijkl = 0x07D1_0000_0000_1003, Mnop = 0x03E9_0000_0000_1004,
        Qrst = 0x03E9_0000_0000_1005;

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
        Assert.Equal([(77, abcd, (byte)0, 0L), (78, efgh, (byte)0, 0L), (0, ijkl, (byte)0, 0L)], Cores(packet));
        var members = new PacketPlayerGroupMember[6];
        Assert.Equal([(77, 1001), (78, 1001)], members[..PacketPlayerGroupParser.ParsePartyMemberList(packet, members)].Select(static member => (member.EntityId, member.OriginServerId)));

        var join = BuildPartyIdentityRow(rowHeader: 0x03, entityId: 42, memberSlotIndex: 2, originServerId: 1001, legacyServerId: 1001, nickname: "Qrst");
        BinaryPrimitives.WriteInt32LittleEndian(join.AsSpan(47), 0x1005);
        Assert.Equal([(42, 0x03E9_0000_0000_1005L, (byte)0, 0L)], Cores(BuildPacket(0x0D, 0x92, join)));
    }

    // What follows a row's name in all eight row packets (b126): [i32 class][varint HP][varint max HP], read with the row's
    // slot, server and name by ReadMemberRows (GroupLeaves keeps them per character): a party list's row (0x0092), a member's
    // details (0x2292) and a force roster's row (0x0296). A row with zeros after its name has no class and no HP; one whose
    // name runs past the body has no name.
    [Fact]
    public void A_Rows_Slot_Server_Name_Class_And_Hp_Are_Read_In_Every_Row_Packet()
    {
        var listRow = BuildProfileListRow(0x01, entityId: 77, memberSlotIndex: 3, originServerId: 1001, nickname: "Efgh");
        BinaryPrimitives.WriteInt64LittleEndian(listRow.AsSpan(48), Efgh);
        var bare = BuildProfileListRow(0x01, entityId: 76, memberSlotIndex: 1, originServerId: 1001, nickname: "Abcd");
        BinaryPrimitives.WriteInt64LittleEndian(bare.AsSpan(48), Abcd);
        var list = BuildPacket(0x00, 0x92, [.. new byte[25], 2, .. bare, .. new byte[91], .. listRow, .. RowTail(29, 9_000, 10_000), .. new byte[85], 5]);
        var detail = BuildPartyIdentityRow(rowHeader: 0x03, entityId: 78, memberSlotIndex: 2, originServerId: 1001, legacyServerId: 1001, nickname: "Ijkl");
        BinaryPrimitives.WriteInt64LittleEndian(detail.AsSpan(47), Ijkl);
        var roster = BuildPartyIdentityRow(rowHeader: 0x03, entityId: 79, memberSlotIndex: 4, originServerId: 1001, legacyServerId: 1001, nickname: "Mnop");
        BinaryPrimitives.WriteInt64LittleEndian(roster.AsSpan(47), Mnop);
        var tooLong = BuildPartyIdentityRow(rowHeader: 0x03, entityId: 80, memberSlotIndex: 2, originServerId: 1001, legacyServerId: 1001, nickname: "Qrst");
        tooLong[55] = 9;

        Assert.Equal([(1, 1001, "Abcd", 0, 0, 0), (3, 1001, "Efgh", 29, 9_000, 10_000)], Tails(list));
        Assert.Equal([(2, 1001, "Ijkl", 29, 9_000, 10_000)], Tails(BuildPacket(0x22, 0x92, [.. detail, .. RowTail(29, 9_000, 10_000)])));
        Assert.Equal([(4, 1001, "Mnop", 29, 9_000, 10_000)],
            Tails(BuildPacket(0x02, 0x96, [0, .. new byte[16], 0, .. BitConverter.GetBytes(10), 2, 1, 0, 1, .. BitConverter.GetBytes(0x47FE_0000_0000_0001), 1, .. BitConverter.GetBytes(5), 1,
                .. roster, .. RowTail(29, 9_000, 10_000)])));
        Assert.Equal([(2, 1001, "", 0, 0, 0)], Tails(BuildPacket(0x22, 0x92, tooLong)));

        static (int, int, string, int, int, int)[] Tails(byte[] packet) => [.. Rows(packet).Select(static row => ((int)row.Slot, row.Server, row.Name, row.ClassCode, row.Hp, row.MaxHp))];
    }

    // A row's first byte is a mask of what follows its name (b126: 0 for a member without a legion, 3, 7): every reader of a
    // join, a member's details, a profile and a force row takes 0 to 7, none 8. Until build 126 the join and detail rows took
    // only 3, the profile rows 0 and 3, the force rows 0 to 4.
    [Theory]
    [InlineData(0x00, true)]
    [InlineData(0x03, true)]
    [InlineData(0x07, true)]
    [InlineData(0x08, false)]
    public void A_Row_Without_A_Legion_Is_Read_In_Every_Reader(byte mask, bool read)
    {
        var member = BuildPartyIdentityRow(mask, entityId: 42, memberSlotIndex: 2, originServerId: 1001, legacyServerId: 1001, nickname: "Efgh");
        var profile = BuildPartyIdentityRow(mask, entityId: 0, memberSlotIndex: 2, originServerId: 1001, legacyServerId: 1001, nickname: "Efgh");

        bool[] parsed =
        [
            PacketPlayerGroupParser.TryParsePartyMember(BuildPacket(0x0D, 0x92, member), out _),
            PacketPlayerGroupParser.TryParsePartyMemberDetail(BuildPacket(0x22, 0x92, member), out _),
            PacketPlayerGroupParser.TryParsePartyProfile(BuildPacket(0x0D, 0x92, profile), out _),
            PacketPlayerGroupParser.TryParseForceProfile(BuildPacket(0x1B, 0x96, member), out _),
        ];
        Assert.Equal(Enumerable.Repeat(read, 4), parsed);
    }

    // A force roster (0x0296) in party blocks (b124): the block before a party's first row, [u64 party][u8 number][u32
    // size][u8 rows], gives that party's rows its number: #2 holds Abcd and Efgh (not on your map: a profile only), #1
    // Ijkl, Mnop (in state 00, as 2 of 33 roster rows) and Qrst. A profile never carries a number (GroupLeaves carries
    // numbers); the rows read by their uuid (ReadMemberRows, for GroupLeaves) do, Efgh's too, each with its block's party
    // id (b125).
    [Fact]
    public void A_Force_Rosters_Rows_Take_Their_Partys_Number_From_Its_Block()
    {
        const long p1 = 0x47FE_0000_0000_0001, p2 = 0x47FE_0000_0000_0002;
        var packet = BuildPacket(0x02, 0x96, ForceRosterBody(
            (p2, 2, [(0x03, 101, Abcd, "Abcd"), (0x03, 0, Efgh, "Efgh")]),
            (p1, 1, [(0x03, 103, Ijkl, "Ijkl"), (0x00, 104, Mnop, "Mnop"), (0x03, 105, Qrst, "Qrst")])));
        var members = new PacketPlayerGroupMember[32];
        var profiles = new PacketPlayerGroupProfile[32];

        var result = PacketPlayerGroupParser.ParseForceRosterSnapshot(packet, members, profiles);

        Assert.Equal((5, 4), (result.ProfileCount, result.MemberCount));
        Assert.Equal(
            [
                PlayerGroupRow(101, 2, 1, "Abcd"),
                PlayerGroupRow(103, 1, 1, "Ijkl"),
                PlayerGroupRow(104, 1, 2, "Mnop"),
                PlayerGroupRow(105, 1, 3, "Qrst"),
            ],
            members[..result.MemberCount]);
        Assert.All(profiles[..result.ProfileCount], static profile => Assert.Equal((PacketPlayerGroupKind.Force, 0u, (byte)0), (profile.Kind, profile.GroupId, profile.SubPartyIndex)));
        Assert.Equal([(101, Abcd, (byte)2, p2), (0, Efgh, (byte)2, p2), (103, Ijkl, (byte)1, p1), (104, Mnop, (byte)1, p1), (105, Qrst, (byte)1, p1)], Cores(packet));
    }

    // A block's number goes to as many rows as it declares, never further: #2's first row refused by the roster's reader (a
    // state over 7, as a name it rejects or a server outside 1000-2999 would be) leaves #2's other rows no number, not
    // #1's; read by their uuid, #2's rows have their header's, and its party id. After a full #1 a block numbered 5 (no
    // party's) leaves its rows none, nor a party id, by either reader.
    [Fact]
    public void A_Blocks_Number_Goes_To_No_Row_Past_Its_Declared_Rows()
    {
        const long p1 = 0x47FE_0000_0000_0001, p2 = 0x47FE_0000_0000_0002;
        var refused = BuildPacket(0x02, 0x96, ForceRosterBody(
            (p1, 1, [(0x03, 101, Abcd, "Abcd"), (0x03, 102, Efgh, "Efgh")]),
            (p2, 2, [(0x08, 103, Ijkl, "Ijkl"), (0x03, 104, Mnop, "Mnop"), (0x03, 105, Qrst, "Qrst")])));
        var members = new PacketPlayerGroupMember[32];
        var profiles = new PacketPlayerGroupProfile[32];

        var result = PacketPlayerGroupParser.ParseForceRosterSnapshot(refused, members, profiles);

        Assert.Equal((4, 4), (result.ProfileCount, result.MemberCount));
        Assert.Equal([PlayerGroupRow(101, 1, 1, "Abcd"), PlayerGroupRow(102, 1, 2, "Efgh"), PlayerGroupRow(104, 0, 2, "Mnop"), PlayerGroupRow(105, 0, 3, "Qrst")],
            members[..result.MemberCount]);
        Assert.Equal([(101, Abcd, (byte)1, p1), (102, Efgh, (byte)1, p1), (103, Ijkl, (byte)2, p2), (104, Mnop, (byte)2, p2), (105, Qrst, (byte)2, p2)], Cores(refused));

        var unnumbered = BuildPacket(0x02, 0x96, ForceRosterBody(
            (p1, 1, [(0x03, 101, Abcd, "Abcd"), (0x03, 102, Efgh, "Efgh")]),
            (p2, 5, [(0x03, 103, Ijkl, "Ijkl"), (0x03, 104, Mnop, "Mnop")])));
        result = PacketPlayerGroupParser.ParseForceRosterSnapshot(unnumbered, members, profiles);
        Assert.Equal([1, 1, 0, 0], members[..result.MemberCount].Select(static member => (int)member.SubPartyIndex));
        Assert.Equal([(1, p1), (1, p1), (0, 0), (0, 0)], Rows(unnumbered).Select(static row => ((int)row.Party, row.PartyId)));
    }

    // 0x0A96, a member joining a party of your force (b125: a refill, or one moved there): [u64 party id], then their row at
    // 8, which has no block, so neither a number nor a party id of its own. ReadJoinParty reads the id (GroupLeaves numbers
    // it as a block numbered that id); 0 from a shorter body and from any other packet, here a 0x1D96 of the same bytes.
    [Fact]
    public void A_Joins_Party_Id_Is_Its_First_Eight_Bytes()
    {
        const long p2 = 0x47FE_0000_0000_0002;
        var row = BuildPartyIdentityRow(rowHeader: 0x03, entityId: 0, memberSlotIndex: 5, originServerId: 1001, legacyServerId: 1001, nickname: "Qrst");
        BinaryPrimitives.WriteInt64LittleEndian(row.AsSpan(47), Qrst);
        byte[] body = [.. BitConverter.GetBytes(p2), .. row];

        Assert.Equal(p2, PacketPlayerGroupParser.ReadJoinParty(BuildPacket(0x0A, 0x96, body)));
        Assert.Equal([(0, Qrst, (byte)0, 0L)], Cores(BuildPacket(0x0A, 0x96, body)));
        Assert.Equal(0L, PacketPlayerGroupParser.ReadJoinParty(BuildPacket(0x0A, 0x96, body[..7])));
        Assert.Equal(0L, PacketPlayerGroupParser.ReadJoinParty(BuildPacket(0x1D, 0x96, body)));
    }

    // 0x1D96, a party joining your force or a member moved to another party of it: the party's block, then one member's row
    // (here in state 00, of a block declaring 4 rows of 5): a force row with the block's number and group 0 (b124; until then
    // the u32 at 4, the party id's high half, and only 1-2 row blocks in state 03). Not one not on your map (entity 0:
    // GroupLeaves ties them at their spawn), nor after a block numbered outside 1-4 or declaring more rows than its size.
    // Read by its uuid, the row has the block's number and party id (b125: a later 0x0A96 names only that id).
    [Fact]
    public void A_Force_Member_Row_Takes_The_Number_Of_The_Block_Before_It()
    {
        Assert.True(PacketPlayerGroupParser.TryParseForceMember(Joined(number: 3, rows: 4, entity: 77), out var member));
        Assert.Equal(PlayerGroupRow(77, 3, 2, "Efgh"), member);
        Assert.Equal([(77, (byte)3, 0x47FE_0000_0000_0003)], Rows(Joined(number: 3, rows: 4, entity: 77)).Select(static row => (row.EntityId, row.Party, row.PartyId)));
        Assert.False(PacketPlayerGroupParser.TryParseForceMember(Joined(number: 3, rows: 4, entity: 0), out _));
        Assert.False(PacketPlayerGroupParser.TryParseForceMember(Joined(number: 5, rows: 4, entity: 77), out _));
        Assert.False(PacketPlayerGroupParser.TryParseForceMember(Joined(number: 3, rows: 6, entity: 77), out _));

        static byte[] Joined(byte number, byte rows, int entity) =>
            BuildPacket(0x1D, 0x96, [.. BitConverter.GetBytes(0x47FE_0000_0000_0003), number, .. BitConverter.GetBytes(5), rows,
                .. BuildPartyIdentityRow(rowHeader: 0x00, entityId: entity, memberSlotIndex: 2, originServerId: 1001, legacyServerId: 1001, nickname: "Efgh")]);
    }

    // 0x1E96, the force's member list: [u8 count of blocks], then each party's block and rows as in 0x0296. Every row is a
    // force row with its block's number (b124): until then rows after a block's first were read as party rows (another
    // party's members became PartyMember) and the rows of a block of three were lost. Rows are found by their shape, however
    // long what follows each one is; each comes as a profile too, as a roster's, and read by its uuid with its block's party
    // id (b125).
    [Fact]
    public void A_Member_Lists_Rows_Are_Force_Rows_With_Their_Blocks_Number()
    {
        var packet = BuildPacket(0x1E, 0x96,
        [
            2,
            .. PartyBlock(0x47FE_0000_0000_0001, 1, [(0x03, 101, Abcd, "Abcd"), (0x03, 102, Efgh, "Efgh"), (0x03, 103, Ijkl, "Ijkl")]),
            .. PartyBlock(0x47FE_0000_0000_0002, 2, [(0x03, 104, Mnop, "Mnop"), (0x03, 105, Qrst, "Qrst")]),
        ]);
        var members = new PacketPlayerGroupMember[32];

        var result = PacketPlayerGroupParser.ParseMemberList(packet, members, new PacketPlayerGroupProfile[32]);

        Assert.Equal((5, 5), (result.ProfileCount, result.MemberCount));
        Assert.Equal(
            [
                PlayerGroupRow(101, 1, 1, "Abcd"),
                PlayerGroupRow(102, 1, 2, "Efgh"),
                PlayerGroupRow(103, 1, 3, "Ijkl"),
                PlayerGroupRow(104, 2, 1, "Mnop"),
                PlayerGroupRow(105, 2, 2, "Qrst"),
            ],
            members[..result.MemberCount]);
        Assert.Equal([0x47FE_0000_0000_0001, 0x47FE_0000_0000_0001, 0x47FE_0000_0000_0001, 0x47FE_0000_0000_0002, 0x47FE_0000_0000_0002],
            Rows(packet).Select(static row => row.PartyId));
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

    // The party list's head (TryReadPartyListHeader): the party at 1, the count of rows after 25 bytes, 9 more with flags bit 0,
    // 14 more with bit 1 (since 16 Dec 2026, Season 2) and 121 more with bit 3, and why it came in the last byte; nothing from
    // a body of 25 bytes.
    [Theory]
    [InlineData(0x00, 25)]
    [InlineData(0x01, 34)]
    [InlineData(0x09, 155)]
    [InlineData(0x02, 39)]
    [InlineData(0x0b, 169)]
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

    // A force row as these readers give it: group 0, the row's server (1001) and name.
    private static PacketPlayerGroupMember PlayerGroupRow(int entity, byte number, byte slot, string name) =>
        new(PacketPlayerGroupKind.Force, entity, 0, number, slot, 1001, name);

    // Every row of a packet as ReadMemberRows reads it (for GroupLeaves), and their cores: entity, character, party number,
    // the block's party id.
    private static PacketGroupRow[] Rows(byte[] packet)
    {
        var read = new PacketGroupRow[8];
        return read[..PacketPlayerGroupParser.ReadMemberRows(packet, read)];
    }

    private static (int, long, byte, long)[] Cores(byte[] packet) => [.. Rows(packet).Select(static row => (row.EntityId, row.CharacterId, row.Party, row.PartyId))];

    // What follows a member row's name: [i32 class][varint HP][varint max HP].
    internal static byte[] RowTail(int classCode, int hp, int maxHp) => [.. BitConverter.GetBytes(classCode), .. VarInts(hp, maxHp)];

    // Values as varints, as the game writes HP.
    internal static byte[] VarInts(params int[] values)
    {
        List<byte> bytes = [];
        var varint = new byte[5];
        foreach (var value in values)
        {
            Assert.True(PacketTransportCodec.TryWriteVarInt(value, varint, out var length));
            bytes.AddRange(varint[..length]);
        }

        return [.. bytes];
    }

    // A force roster's body (0x0296): [u8 0][u64 force][u64 leader][u8 0][u32 size 10][02 01 00][u8 count of blocks], then
    // each party's block and rows (PartyBlock).
    internal static byte[] ForceRosterBody(params (long Party, byte Number, (byte State, int Entity, long Character, string Name)[] Rows)[] blocks)
    {
        List<byte> body = [0, .. new byte[16], 0, .. BitConverter.GetBytes(10), 2, 1, 0, (byte)blocks.Length];
        foreach (var (party, number, rows) in blocks)
            body.AddRange(PartyBlock(party, number, rows));
        return [.. body];
    }

    // A party's block [u64 party][u8 number][u32 size 5][u8 rows], then its rows: the compact row (state, slot, entity, the
    // row's server 1001, uuid, character, name), each with bytes of its own length after it, as names and what follows them
    // vary in length.
    internal static byte[] PartyBlock(long party, byte number, (byte State, int Entity, long Character, string Name)[] rows)
    {
        List<byte> block = [.. BitConverter.GetBytes(party), number, .. BitConverter.GetBytes(5), (byte)rows.Length];
        byte slot = 0;
        foreach (var (state, entity, character, name) in rows)
        {
            var row = BuildPartyIdentityRow(state, entity, ++slot, 1001, 1001, name);
            BinaryPrimitives.WriteInt64LittleEndian(row.AsSpan(47), character);
            block.AddRange(row);
            block.AddRange(new byte[11 * slot]);
        }

        return [.. block];
    }

    internal static byte[] BuildPartyIdentityRow(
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
