using System.Buffers.Binary;
using System.Text;
using Cloris.Aion2Flow.Capture;
using Cloris.Aion2Flow.Capture.Diagnostics;
using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.SceneRuntime;
using Cloris.Aion2Flow.SceneRuntime.Identity;
using Cloris.Aion2Flow.SceneRuntime.Journal;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.SceneRuntime.Observation;
using Cloris.Aion2Flow.Tests.Support;

using static Cloris.Aion2Flow.Tests.Capture.TransportTestData;

namespace Cloris.Aion2Flow.Tests.Capture;

// Who left your party or force, for the map's blue ring (GroupLeaves), from made-up group frames through the frame parser:
// characters with their server on top (Ijkl of server 2001, whose list row says 1001; Abcd is you), three parties and a
// force (none shaped like a character), and entities no other test uses. The map reads it as GroupLeaves.Mark sets it. Since
// build 113 it also tells the scene, through the journal: who is a member at their spawn or heartbeat, and who left; since
// build 122 where they are (their heartbeats' map and copy, in sight or not), as the 0x3336 tells where you are; since
// build 124 each one's party number in your force with their ties, yours with your 0x3336; since build 125 a joiner's by
// their party's id (0x0A96), and a new one at once for one tied here whom the row names; since build 126 the members the
// rows before a teleport name, at its arrival, a status row's tie with the member's name, and what the rows, status rows
// and heartbeats say of each member for the group frame (MemberOf).
[Collection(CaptureStoresCollection.Name)]
public sealed class GroupLeavesTests
{
    private const long Abcd = 0x03E9_0000_0000_1001, Efgh = 0x03E9_0000_0000_1002, Ijkl = 0x07D1_0000_0000_1003, Mnop = 0x03E9_0000_0000_1004,
        Qrst = 0x03E9_0000_0000_1005;
    private const long P1 = 0x47FE_0000_0000_0001, P2 = 0x47FE_0000_0000_0002, F = 0x2420_0000_0000_0003, P3 = 0x47FE_0000_0000_0004;
    private const long At = 1_796_000_000_000;
    private static readonly byte[] Uuid = Encoding.ASCII.GetBytes("01234567-89ab-cdef-0123-456789abcdef");

    // 0x2296 [character][party][3]: a member left the force, from your party or its other party, and loses the ring in that
    // ms; tied to them by their spawn, which holds their id (here also through a real 0x4536). One that doesn't fit marks no
    // one: 16 or 18 bytes, another last byte, an id that isn't a character's (server 999, bytes 4-5 not 0). Each still
    // counts as not parsed, as before.
    [Fact]
    public void A_Force_Member_Who_Leaves_Loses_The_Ring_At_Once()
    {
        Reset();
        try
        {
            using var parser = Parser();
            GroupLeaves.SetOwnCharacter(Abcd);
            Assert.False(Parse(parser, Position(0x2c, 0x96, Efgh)));
            Assert.False(Parse(parser, Position(0x2c, 0x96, Ijkl)));
            GroupLeaves.Spawned(7301, SpawnBytes(Efgh));
            GroupLeaves.Spawned(7302, SpawnBytes(Ijkl));

            const long server999 = 0x03E7_0000_0000_1006, notZero = 0x03E9_0001_0000_1007;
            var leave = LeaveBody(Efgh, P1, 3);
            foreach (var unfit in (byte[][])[leave[..16], [.. leave, 0], LeaveBody(Efgh, P1, 4), LeaveBody(server999, P1, 3), LeaveBody(notZero, P1, 3)])
            {
                Assert.False(Parse(parser, BuildFrame(0x22, 0x96, unfit)));
                Assert.Equal([false], LeftGroup(7301));
            }

            // Not taken for anyone who left: a spawn holding those ids later isn't marked either.
            GroupLeaves.Spawned(7304, SpawnBytes(server999));
            GroupLeaves.Spawned(7305, SpawnBytes(notZero));
            Assert.Equal([false, false], LeftGroup(7304, 7305));

            Assert.False(Parse(parser, BuildFrame(0x22, 0x96, leave)));
            Assert.Equal([true, false], LeftGroup(7301, 7302));

            // SpawnPassiveLevelTests' made-up spawn elsewhere as 7303 (varint 87 39), Mnop's id in its tail.
            Assert.False(Parse(parser, Position(0x2c, 0x96, Mnop)));
            byte[] tail = [.. BitConverter.GetBytes(Mnop), .. new byte[32], .. Convert.FromHexString("21F4CB1F94040000050000007AEF02000000000001")];
            Assert.True(Parse(parser, BuildFrame(0x45, 0x36, [0x87, 0x39, 0x03, 0xa0, 0xa0, 0x01, 0x07, 0x04, .. "Mnop"u8, 0x14, 0x00, 0x00, 0x00, 0x02,
                .. Convert.FromHexString("0280D2CFBAFB47E514C8C700E2A246FCDD9543"), .. tail])));
            Assert.Equal([false], LeftGroup(7303));
            Assert.False(Parse(parser, BuildFrame(0x22, 0x96, LeaveBody(Mnop, P1, 3))));
            Assert.Equal([true], LeftGroup(7303));
        }
        finally
        {
            Reset();
        }
    }

    // 0x0092 sent again ending in 3: its rows are those who stay, so whoever of your party is missing left. Rows count by
    // their uuid: a member from another server (Ijkl) and one not on your map (entity 0, tied by their spawn) are there. No
    // one is dropped by a list whose count says a row wasn't read, one without your row (not your party) or one for another
    // reason; still, each list of yours whose rows were all read is your party from then on.
    [Fact]
    public void A_List_Ending_In_3_Names_Who_Left()
    {
        Reset();
        try
        {
            using var parser = Parser();
            GroupLeaves.SetOwnCharacter(Abcd);
            (int, long, string) you = (7310, Abcd, "Abcd"), efgh = (7311, Efgh, "Efgh"), ijkl = (7312, Ijkl, "Ijkl"), mnop = (0, Mnop, "Mnop");
            Parse(parser, List(P1, 5, [you, efgh, ijkl, mnop]));
            GroupLeaves.Spawned(7313, SpawnBytes(Mnop));
            Assert.Equal([false, false, false], LeftGroup(7311, 7312, 7313));

            Parse(parser, List(P1, 3, [you, ijkl, mnop]));
            Assert.Equal([true, false, false], LeftGroup(7311, 7312, 7313));

            Parse(parser, List(P1, 3, [you, mnop], extraCount: 1));
            Parse(parser, List(P1, 3, [mnop]));
            Parse(parser, List(P1, 1, [you, mnop]));
            Assert.Equal([true, false, false], LeftGroup(7311, 7312, 7313));

            // Ijkl was no longer in your party when you left it.
            Assert.False(Parse(parser, BuildFrame(0x1f, 0x93, EndBody(P1, 3))));
            Assert.Equal([true, false, true], LeftGroup(7311, 7312, 7313));
        }
        finally
        {
            Reset();
        }
    }

    // Since 16 Dec 2026 (Season 2) a list can have 14 more bytes before its count, with flags bit 1 (0x0a, 0x03 and 0x0b at
    // the 4 leaves recorded that evening): its count is read after them, so whoever is missing left (until b135 it was read
    // 14 bytes early, and no one was marked).
    [Theory]
    [InlineData(0x0a)]
    [InlineData(0x03)]
    [InlineData(0x0b)]
    public void A_List_With_Flags_Bit_1_Names_Who_Left_Too(int flags)
    {
        Reset();
        try
        {
            using var parser = Parser();
            GroupLeaves.SetOwnCharacter(Abcd);
            (int, long, string) you = (7315, Abcd, "Abcd"), efgh = (7316, Efgh, "Efgh"), ijkl = (7317, Ijkl, "Ijkl");
            Parse(parser, List(P1, 5, [you, efgh, ijkl], flags: (byte)flags));
            Assert.Equal([false, false], LeftGroup(7316, 7317));

            Parse(parser, List(P1, 3, [you, ijkl], flags: (byte)flags));
            Assert.Equal([true, false], LeftGroup(7316, 7317));
        }
        finally
        {
            Reset();
        }
    }

    // 0x1F93 [party][why]: you left your party (3) or were moved to another (0x0a). Its members left, but for one still in
    // your force (Mnop), whose force's own messages tell. Not for another reason, another party than your list's or another
    // length. The new party's list and its join row, in one packet, bring back whoever is in it; the old party's 0x1F93
    // then marks no one.
    [Fact]
    public void You_Leaving_Your_Party_Leaves_Those_Not_In_Your_Force()
    {
        Reset();
        try
        {
            using var parser = Parser();
            GroupLeaves.SetOwnCharacter(Abcd);
            Parse(parser, List(P1, 5, [(7320, Abcd, "Abcd"), (7321, Efgh, "Efgh"), (7322, Ijkl, "Ijkl"), (7323, Mnop, "Mnop")]));
            Parse(parser, Position(0x2c, 0x96, Mnop));
            foreach (var unfit in (byte[][])[EndBody(P1, 5), EndBody(P2, 3), [.. EndBody(P1, 3), 0]])
                Assert.False(Parse(parser, BuildFrame(0x1f, 0x93, unfit)));
            Assert.Equal([false, false, false], LeftGroup(7321, 7322, 7323));

            Assert.False(Parse(parser, BuildFrame(0x1f, 0x93, EndBody(P1, 0x0a))));
            Assert.Equal([true, true, false], LeftGroup(7321, 7322, 7323));

            Parse(parser, Concat(List(P2, 1, [(7320, Abcd, "Abcd"), (7321, Efgh, "Efgh")]), Join(7324, Qrst, "Qrst")));
            Assert.Equal([false, true, false], LeftGroup(7321, 7322, 7324));

            Assert.False(Parse(parser, BuildFrame(0x1f, 0x93, EndBody(P1, 3))));
            Assert.Equal([false, true, false], LeftGroup(7321, 7322, 7324));
        }
        finally
        {
            Reset();
        }
    }

    // 0x2E96 [force][8]: your force is over. Its members left, but for those of your party (Efgh, named by 0x1C92); not for
    // another last byte or another length, nor while your party isn't known yet (0x2C96 names it too).
    [Fact]
    public void The_Force_Ending_Leaves_Those_Outside_Your_Party()
    {
        Reset();
        try
        {
            using var parser = Parser();
            foreach (var character in (long[])[Efgh, Ijkl, Mnop])
                Parse(parser, Position(0x2c, 0x96, character));
            GroupLeaves.Spawned(7331, SpawnBytes(Efgh));
            GroupLeaves.Spawned(7332, SpawnBytes(Ijkl));
            GroupLeaves.Spawned(7333, SpawnBytes(Mnop));
            Assert.False(Parse(parser, BuildFrame(0x2e, 0x96, EndBody(F, 8))));
            Assert.Equal([false, false, false], LeftGroup(7331, 7332, 7333));

            Parse(parser, Position(0x1c, 0x92, Efgh));
            foreach (var character in (long[])[Efgh, Ijkl, Mnop])
                Parse(parser, Position(0x2c, 0x96, character));
            Assert.False(Parse(parser, BuildFrame(0x2e, 0x96, EndBody(F, 7))));
            Assert.False(Parse(parser, BuildFrame(0x2e, 0x96, [.. EndBody(F, 8), 0])));
            Assert.Equal([false, false, false], LeftGroup(7331, 7332, 7333));

            Assert.False(Parse(parser, BuildFrame(0x2e, 0x96, EndBody(F, 8))));
            Assert.Equal([false, true, true], LeftGroup(7331, 7332, 7333));
        }
        finally
        {
            Reset();
        }
    }

    // Kept over map changes: one who left, met again under a new entity, has no ring, also while positions name them (never
    // a rejoin); only a group packet naming them a member gives it back: their status (every row, not only a map's first as
    // for the scene) or a roster row. Their old entity spawned by someone else isn't them.
    [Fact]
    public void A_Leaver_Met_Again_Has_No_Ring_Until_They_Join_Again()
    {
        Reset();
        try
        {
            using var parser = Parser();
            var leave = BuildFrame(0x22, 0x96, LeaveBody(Efgh, P1, 3));
            Parse(parser, Position(0x2c, 0x96, Efgh));
            GroupLeaves.Spawned(7341, SpawnBytes(Efgh));
            Parse(parser, leave);
            Assert.Equal([true], LeftGroup(7341));

            GroupLeaves.Spawned(7342, SpawnBytes(Efgh));
            Assert.Equal([true], LeftGroup(7342));
            Parse(parser, Position(0x2c, 0x96, Efgh));
            Parse(parser, Position(0x1c, 0x92, Efgh));
            Assert.Equal([true], LeftGroup(7342));

            Assert.True(Parse(parser, Status(0x2b, 0x96, 7342)));
            Assert.Equal([false], LeftGroup(7342));
            Parse(parser, leave);
            Assert.Equal([true], LeftGroup(7342));
            Assert.True(Parse(parser, Status(0x2b, 0x96, 7342)));
            Assert.Equal([false], LeftGroup(7342));

            Parse(parser, leave);
            Assert.Equal([true], LeftGroup(7342));
            Parse(parser, Roster(Efgh));
            Assert.Equal([false], LeftGroup(7342));

            Parse(parser, leave);
            GroupLeaves.Spawned(7341, SpawnBytes(Qrst));
            Assert.Equal([false, true], LeftGroup(7341, 7342));
        }
        finally
        {
            Reset();
        }
    }

    // Your character (0x3336: OwnCharacterNumberTests' frame) is never one who left, also when rows read before it named you
    // (7350). Your character switch, 0x3336 naming another one, forgets who left, as the scene forgets your group; the same
    // character again or none found in it (0) changes nothing.
    [Fact]
    public void Your_Character_Switch_Starts_Over()
    {
        Reset();
        try
        {
            using var parser = Parser();
            Parse(parser, List(P1, 5, [(7350, Abcd, "Abcd"), (7351, Efgh, "Efgh")]));
            Assert.True(Parse(parser, OwnCharacterNumberTests.Frame(Abcd)));
            Assert.False(Parse(parser, BuildFrame(0x1f, 0x93, EndBody(P1, 3))));
            Assert.Equal([false, true], LeftGroup(7350, 7351));

            Assert.True(Parse(parser, OwnCharacterNumberTests.Frame(Abcd)));
            Assert.True(Parse(parser, OwnCharacterNumberTests.Frame(Abcd, records: 0)));
            Assert.Equal([false, true], LeftGroup(7350, 7351));

            Assert.True(Parse(parser, OwnCharacterNumberTests.Frame(Qrst)));
            Assert.Equal([false, false], LeftGroup(7350, 7351));
        }
        finally
        {
            Reset();
        }
    }

    // Only frames as the stream brings them count, as for the arrival's backup (MapArrivalTests): not a leave inside another
    // frame's body nor one in a packet that isn't whole frames (slices the parser tries out); one in an LZ4 container does.
    [Fact]
    public void Only_Frames_As_The_Stream_Brings_Them_Count()
    {
        Reset();
        try
        {
            using var parser = Parser();
            Parse(parser, Position(0x2c, 0x96, Efgh));
            GroupLeaves.Spawned(7361, SpawnBytes(Efgh));
            var leave = BuildFrame(0x22, 0x96, LeaveBody(Efgh, P1, 3));

            Parse(parser, BuildFrame(0x2a, 0x38, leave));
            Parse(parser, [0x00, .. leave, .. PacketTransportCodec.Pattern]);
            Assert.Equal([false], LeftGroup(7361));

            Parse(parser, BuildCompressedFrame(leave));
            Assert.Equal([true], LeftGroup(7361));
        }
        finally
        {
            Reset();
        }
    }

    // A spawn holding an id the heartbeats named makes that player a member at once (build 113): of your party by 0x1C92, of
    // your force by 0x2C96 alone (Efgh's 0x2C96 too: your party's over your force's); one holding no group's id (Qrst),
    // nothing. The membership is journaled with the spawn, right before their name, once per entity and map; 0x2C96 still
    // counts as not parsed.
    [Fact]
    public void A_Spawn_Holding_A_Groups_Id_Is_A_Member_Before_Their_Name_Comes()
    {
        Reset();
        try
        {
            var scene = Scene();
            using var parser = Parser(scene);
            Parse(parser, Position(0x1c, 0x92, Efgh));
            Assert.False(Parse(parser, Position(0x2c, 0x96, Efgh)));
            Assert.False(Parse(parser, Position(0x2c, 0x96, Ijkl)));
            Assert.True(Parse(parser, Spawn(7501, "Efgh", Efgh)));
            Assert.True(Parse(parser, Spawn(7502, "Ijkl", Ijkl)));
            Assert.True(Parse(parser, Spawn(7503, "Qrst", Qrst)));
            Assert.Equal([PlayerGroupRelation.PartyMember, PlayerGroupRelation.ForceMember, PlayerGroupRelation.Unknown], Relations(scene, 7501, 7502, 7503));

            var states = States(scene);
            var efgh = states.FindIndex(static state => state is { Code: StateCodes.PlayerIdentity, Entity: 7501 });
            Assert.Equal(new State(0x4536, StateCodes.PlayerGroupMembership, 7501, PlayerGroupKind.Party, 0, ""), states[efgh - 1]);
            Assert.Equal(0x4536, states[efgh].Opcode);
            var ijkl = states.FindIndex(static state => state is { Code: StateCodes.PlayerIdentity, Entity: 7502 });
            Assert.Equal(new State(0x4536, StateCodes.PlayerGroupMembership, 7502, PlayerGroupKind.Force, 0, ""), states[ijkl - 1]);

            Assert.True(Parse(parser, Spawn(7501, "Efgh", Efgh)));
            Assert.Single(States(scene), static state => state is { Code: StateCodes.PlayerGroupMembership, Entity: 7501 });
        }
        finally
        {
            Reset();
        }
    }

    // One whose spawn came before any heartbeat named them is a member at their first one (journaled with it); one of your
    // force named by 0x1C92 later is of your party from then. A spawn of the map before (an arrival between) is no one's
    // here, and you are never anyone's member: not by your own id in a heartbeat or a spawn.
    [Fact]
    public void A_Heartbeat_After_The_Spawn_Makes_That_Entity_A_Member()
    {
        Reset();
        try
        {
            var scene = Scene();
            using var parser = Parser(scene);
            Parse(parser, Spawn(7511, "Mnop", Mnop));
            Assert.Equal([PlayerGroupRelation.Unknown], Relations(scene, 7511));
            Parse(parser, Position(0x1c, 0x92, Mnop));
            Assert.Equal([PlayerGroupRelation.PartyMember], Relations(scene, 7511));
            Assert.Equal(0x1C92, States(scene).Single(static state => state is { Code: StateCodes.PlayerGroupMembership, Entity: 7511 }).Opcode);

            Parse(parser, Position(0x2c, 0x96, Qrst));
            Parse(parser, Spawn(7512, "Qrst", Qrst));
            Assert.Equal([PlayerGroupRelation.ForceMember], Relations(scene, 7512));
            Parse(parser, Position(0x1c, 0x92, Qrst));
            Assert.Equal([PlayerGroupRelation.PartyMember], Relations(scene, 7512));
            Assert.Contains(new State(0x1C92, StateCodes.PlayerGroupMembership, 7512, PlayerGroupKind.Party, 0, ""), States(scene));

            Parse(parser, Spawn(7513, "Ijkl", Ijkl));
            Assert.True(Parse(parser, MapArrivalTests.Announcement()));
            Assert.True(Parse(parser, MapArrivalTests.Arrival()));
            Parse(parser, Position(0x1c, 0x92, Ijkl));
            Assert.DoesNotContain(States(scene), static state => state is { Code: StateCodes.PlayerGroupMembership, Entity: 7513 });
            Assert.Equal([PlayerGroupRelation.Unknown], Relations(scene, 7513));

            Assert.True(Parse(parser, OwnCharacterNumberTests.Frame(Abcd)));
            Parse(parser, Position(0x1c, 0x92, Abcd));
            Parse(parser, Spawn(7514, "Abcd", Abcd));
            Assert.DoesNotContain(States(scene), static state => state is { Code: StateCodes.PlayerGroupMembership, Entity: 7514 });
            Assert.Equal([PlayerGroupRelation.Unknown], Relations(scene, 7514));
        }
        finally
        {
            Reset();
        }
    }

    // Each leave is journaled (StateCodes.PlayerGroupLeft), with the leaver's entity on this map and the name their spawn
    // gave, once: a force member's 0x2296; a list ending in 3 without a member from another server who never spawned (their
    // row is read since build 113, their status row ties their entity), with the name their row gave (b126), before that
    // list's own rows. The scene keeps them as members of this map (the meter), but carries their server and name to no
    // later one.
    [Fact]
    public void Each_Leave_Is_Journaled_With_The_Leavers_Entity_And_Name()
    {
        Reset();
        try
        {
            var scene = Scene();
            using var parser = Parser(scene);
            GroupLeaves.SetOwnCharacter(Abcd);
            Parse(parser, Position(0x2c, 0x96, Efgh));
            Parse(parser, Spawn(7521, "Efgh", Efgh));
            Assert.Equal([PlayerGroupRelation.ForceMember], Relations(scene, 7521));
            var leave = BuildFrame(0x22, 0x96, LeaveBody(Efgh, P1, 3));
            Parse(parser, leave);
            Assert.Equal([new State(0x2296, StateCodes.PlayerGroupLeft, 7521, PlayerGroupKind.None, 0, "Efgh")], Lefts(scene));
            Assert.Equal([PlayerGroupRelation.ForceMember], Relations(scene, 7521));
            Parse(parser, leave);
            Assert.Single(Lefts(scene));

            (int, long, string) you = (7520, Abcd, "Abcd"), ijkl = (7522, Ijkl, "Ijkl"), mnop = (0, Mnop, "Mnop");
            Parse(parser, List(P1, 5, [you, ijkl, mnop]));
            Assert.True(Parse(parser, Status(0x1b, 0x92, 7522)));
            Assert.Contains((1001, "Ijkl"), Carried(scene));
            Parse(parser, List(P1, 3, [you, mnop]));
            var states = States(scene);
            var status = states.FindIndex(static state => state is { Opcode: 0x1B92, Code: StateCodes.PlayerGroupMembership });
            Assert.Equal(new State(0x0092, StateCodes.PlayerGroupLeft, 7522, PlayerGroupKind.None, 0, "Ijkl"), states[status + 1]);
            Assert.Contains(states[(status + 2)..], static state => state is { Opcode: 0x0092, Code: StateCodes.PlayerGroupMembership });
            Assert.DoesNotContain(Carried(scene), static key => key.Nickname == "Ijkl");
            Assert.Equal([PlayerGroupRelation.PartyMember], Relations(scene, 7522));
        }
        finally
        {
            Reset();
        }
    }

    // Your force's end (0x2E96, your party known) journals those outside your party; your leaving your party (0x1F93) those
    // not in your force: as GroupLeaves marks them, each with their entity and name.
    [Fact]
    public void The_Ends_Of_Your_Force_And_Party_Journal_Only_Those_Who_Left_Your_Group()
    {
        Reset();
        try
        {
            var scene = Scene();
            using var parser = Parser(scene);
            foreach (var character in (long[])[Efgh, Ijkl, Mnop])
                Parse(parser, Position(0x2c, 0x96, character));
            Parse(parser, Position(0x1c, 0x92, Efgh));
            Parse(parser, Spawn(7541, "Efgh", Efgh));
            Parse(parser, Spawn(7542, "Ijkl", Ijkl));
            Parse(parser, Spawn(7543, "Mnop", Mnop));
            Parse(parser, BuildFrame(0x2e, 0x96, EndBody(F, 8)));
            Assert.Equal(
                [new State(0x2E96, StateCodes.PlayerGroupLeft, 7542, PlayerGroupKind.None, 0, "Ijkl"), new State(0x2E96, StateCodes.PlayerGroupLeft, 7543, PlayerGroupKind.None, 0, "Mnop")],
                Lefts(scene).OrderBy(static state => state.Entity));

            Parse(parser, Position(0x1c, 0x92, Qrst));
            Parse(parser, Spawn(7544, "Qrst", Qrst));
            Parse(parser, Position(0x2c, 0x96, Efgh));
            Parse(parser, BuildFrame(0x1f, 0x93, EndBody(P1, 3)));
            Assert.Equal([new State(0x1F93, StateCodes.PlayerGroupLeft, 7544, PlayerGroupKind.None, 0, "Qrst")], Lefts(scene).Where(static state => state.Opcode == 0x1F93));
        }
        finally
        {
            Reset();
        }
    }

    // A leaver not on this map (spawned on the map before) is journaled by name alone (entity 0); one the scene never met
    // (named only by 0x2C96, never spawned) not at all.
    [Fact]
    public void A_Leaver_Off_This_Map_Is_Journaled_By_Name_And_One_Never_Met_Not_At_All()
    {
        Reset();
        try
        {
            var scene = Scene();
            using var parser = Parser(scene);
            Parse(parser, Position(0x1c, 0x92, Qrst));
            Parse(parser, Spawn(7523, "Qrst", Qrst));
            Assert.True(Parse(parser, MapArrivalTests.Announcement()));
            Assert.True(Parse(parser, MapArrivalTests.Arrival()));
            Parse(parser, BuildFrame(0x22, 0x96, LeaveBody(Qrst, P1, 3)));
            Assert.Equal([new State(0x2296, StateCodes.PlayerGroupLeft, 0, PlayerGroupKind.None, 0, "Qrst")], Lefts(scene));

            Parse(parser, Position(0x2c, 0x96, Mnop));
            Parse(parser, BuildFrame(0x22, 0x96, LeaveBody(Mnop, P1, 3)));
            Assert.Single(Lefts(scene));
        }
        finally
        {
            Reset();
        }
    }

    // An arrival keeping the scene's map (a respawn, a teleport, a boss room: the same registry) keeps the ties, so a leave
    // right after it is journaled with the leaver's entity and the group frame drops them at once; only an arrival of a map
    // the scene began since the last one wipes them (above).
    [Fact]
    public void An_Arrival_Keeping_The_Map_Keeps_The_Leavers_Entity()
    {
        Reset();
        try
        {
            var scene = Scene();
            using var parser = Parser(scene);
            Assert.True(Parse(parser, MapArrivalTests.Announcement(1_010)));
            Assert.True(Parse(parser, MapArrivalTests.Arrival()));
            GroupLeaves.SetOwnCharacter(Abcd);
            Parse(parser, List(P1, 5, [(7550, Abcd, "Abcd"), (7551, Efgh, "Efgh")]));
            Parse(parser, Spawn(7551, "Efgh", Efgh));
            scene.Owner.Refresh();
            var map = scene.MetadataRegistry;

            Assert.True(Parse(parser, MapArrivalTests.Announcement(1_010)));
            Assert.True(Parse(parser, MapArrivalTests.Arrival()));
            Parse(parser, List(P1, 3, [(7550, Abcd, "Abcd")]));

            scene.Owner.Refresh();
            Assert.Same(map, scene.MetadataRegistry);
            Assert.Equal([new State(0x0092, StateCodes.PlayerGroupLeft, 7551, PlayerGroupKind.None, 0, "Efgh")], Lefts(scene));
            Assert.Equal([true], LeftGroup(7551));
        }
        finally
        {
            Reset();
        }
    }

    // A replay line without a connection attempt (the older log format) is parsed twice: by the replay's probe pass into a
    // journal it throws away, then into the scene. Only the second counts here, so the scene learns the tie the connection's
    // first payload brings, as with an attempt.
    [Theory]
    [InlineData("")]
    [InlineData("attempt=1|")]
    public void A_Replays_First_Payload_Journals_Its_Tie(string attempt)
    {
        Reset();
        var log = CaptureLog.Sink;
        CaptureLog.Sink = static (_, _) => { };
        try
        {
            var payload = Concat(Position(0x1c, 0x92, Efgh), Spawn(7561, "Efgh", Efgh));
            var line = $"{DateTimeOffset.UtcNow:O}|dir=inbound|33554442:21060->16777226:49628|seq=100|{attempt}len={payload.Length}|data={Convert.ToHexString(payload)}";
            var replay = PacketLogReplayService.Replay(new StringReader(line), "first-payload-tie.stream.log");

            Assert.True(replay.SceneOwner.MetadataRegistry.TryGetPcMetadata(7561, out var efgh));
            Assert.Equal(PlayerGroupRelation.PartyMember, efgh.GroupRelation);
        }
        finally
        {
            CaptureLog.Sink = log;
            Reset();
            PlayerPositions.Clear();
        }
    }

    // Moved to another party in one payload (0x1F93 0x0a, then the new party's list naming them again): their leave is
    // journaled before the new list's row, so they end a member, carried on as before.
    [Fact]
    public void A_Move_In_One_Payload_Journals_The_Leave_Before_The_New_Membership()
    {
        Reset();
        try
        {
            var scene = Scene();
            using var parser = Parser(scene);
            GroupLeaves.SetOwnCharacter(Abcd);
            (int, long, string) you = (7525, Abcd, "Abcd"), mnop = (7524, Mnop, "Mnop");
            Parse(parser, List(P1, 5, [you, mnop]));
            Parse(parser, Position(0x1c, 0x92, Mnop));
            Parse(parser, Spawn(7524, "Mnop", Mnop));
            Parse(parser, Concat(BuildFrame(0x1f, 0x93, EndBody(P1, 0x0a)), List(P2, 1, [you, mnop])));

            var states = States(scene);
            var left = states.FindIndex(static state => state is { Code: StateCodes.PlayerGroupLeft });
            Assert.Equal(new State(0x1F93, StateCodes.PlayerGroupLeft, 7524, PlayerGroupKind.None, 0, "Mnop"), states[left]);
            Assert.Contains(states[(left + 1)..], static state => state is { Opcode: 0x0092, Code: StateCodes.PlayerGroupMembership, Entity: 7524 });
            Assert.Equal([PlayerGroupRelation.PartyMember], Relations(scene, 7524));
            Assert.Contains((1001, "Mnop"), Carried(scene));
            Assert.Equal([false], LeftGroup(7524));
        }
        finally
        {
            Reset();
        }
    }

    // One who left stays a member of the map they left (the meter's Party scope), but their server and name ride to no later
    // map; met again there, their spawn is journaled as one who left, before their name, and makes them no member, until a
    // group packet names them one again (the map's first status row of theirs, the scene's own entry).
    [Fact]
    public void A_Leaver_Is_Carried_To_No_Later_Map_And_Met_Again_Is_No_Member()
    {
        Reset();
        try
        {
            var scene = Scene();
            using var parser = Parser(scene);
            Assert.True(Parse(parser, MapArrivalTests.Announcement(1_010)));
            Assert.True(Parse(parser, MapArrivalTests.Arrival()));
            GroupLeaves.SetOwnCharacter(Abcd);
            Parse(parser, List(P1, 5, [(7530, Abcd, "Abcd"), (7531, Efgh, "Efgh")]));
            Parse(parser, Position(0x1c, 0x92, Efgh));
            Parse(parser, Spawn(7531, "Efgh", Efgh));
            Assert.Equal([PlayerGroupRelation.PartyMember], Relations(scene, 7531));
            Assert.Contains((1001, "Efgh"), Carried(scene));

            Parse(parser, BuildFrame(0x22, 0x96, LeaveBody(Efgh, P1, 3)));
            Assert.Equal([new State(0x2296, StateCodes.PlayerGroupLeft, 7531, PlayerGroupKind.None, 0, "Efgh")], Lefts(scene));
            Assert.Equal([PlayerGroupRelation.PartyMember], Relations(scene, 7531));
            Assert.DoesNotContain((1001, "Efgh"), Carried(scene));

            var mapA = scene.MetadataRegistry;
            Assert.True(Parse(parser, MapArrivalTests.Announcement(1_011)));
            Assert.True(Parse(parser, MapArrivalTests.Arrival()));
            Assert.NotSame(mapA, scene.MetadataRegistry);
            Parse(parser, Spawn(7532, "Efgh", Efgh));
            var states = States(scene);
            var named = states.FindIndex(static state => state is { Code: StateCodes.PlayerIdentity, Entity: 7532 });
            Assert.Equal(new State(0x4536, StateCodes.PlayerGroupLeft, 7532, PlayerGroupKind.None, 0, "Efgh"), states[named - 1]);
            Assert.Equal([PlayerGroupRelation.Unknown], Relations(scene, 7532));
            Assert.Equal([true], LeftGroup(7532));

            Assert.True(Parse(parser, Status(0x2b, 0x96, 7532)));
            Assert.Contains(new State(0x2B96, StateCodes.PlayerGroupMembership, 7532, PlayerGroupKind.Force, 0, ""), States(scene));
            Assert.Equal([PlayerGroupRelation.ForceMember], Relations(scene, 7532));
            Assert.Equal([false], LeftGroup(7532));
        }
        finally
        {
            Reset();
        }
    }

    // The MVP frame's pictures (build 118): your character, then your party's and your force's as their heartbeats name
    // them, and whose character a player on this map is (tied by their spawn); 0 for a player not tied, and for you until the
    // game named you.
    [Fact]
    public void Copies_Your_And_Your_Groups_Characters_And_Ties()
    {
        Reset();
        try
        {
            using var parser = Parser();
            List<long> characters = [];
            GroupLeaves.CopyCharacters(characters);
            Assert.Equal((0, 0L), (characters.Count, GroupLeaves.OwnCharacter));

            GroupLeaves.SetOwnCharacter(Abcd);
            Parse(parser, Position(0x1c, 0x92, Efgh));
            Parse(parser, Position(0x2c, 0x96, Ijkl));
            GroupLeaves.Spawned(7571, SpawnBytes(Efgh));

            GroupLeaves.CopyCharacters(characters);
            Assert.Equal([Abcd, Efgh, Ijkl], characters);
            Assert.Equal(Abcd, GroupLeaves.OwnCharacter);
            Assert.Equal([Efgh, 0], ((int[])[7571, 7572]).Select(GroupLeaves.CharacterNumberOf));
        }
        finally
        {
            Reset();
        }
    }

    // Where a member is (build 122), for their entity here, from their heartbeats' map @12 and copy @16 and whether they're in
    // your sight: journaled when it changed, whichever heartbeat said it (0x1C92 and 0x2C96 alike), so not before their tie
    // nor for a character tied to no one here (Mnop). A new map's first heartbeat tells anew, also the same place for the
    // same entity.
    [Fact]
    public void A_Members_Place_Is_Journaled_Only_When_It_Changes()
    {
        Reset();
        try
        {
            var scene = Scene();
            using var parser = Parser(scene);
            Parse(parser, Position(0x1c, 0x92, Ijkl, 1_110, 4_188));
            Parse(parser, Spawn(7591, "Ijkl", Ijkl));
            Parse(parser, Position(0x1c, 0x92, Ijkl, 1_110, 4_188));
            Parse(parser, Position(0x2c, 0x96, Ijkl, 1_110, 4_188));
            Parse(parser, Position(0x1c, 0x92, Ijkl, 1_110, 4_188));
            Assert.True(Parse(parser, LeftSight(7591)));
            Parse(parser, Position(0x1c, 0x92, Ijkl, 1_110, 4_188));
            Parse(parser, Position(0x2c, 0x96, Ijkl, 1_110, 4_190));
            Parse(parser, Spawn(7591, "Ijkl", Ijkl));
            Parse(parser, Position(0x1c, 0x92, Ijkl, 1_110, 4_190));
            Parse(parser, Position(0x1c, 0x92, Mnop, 1_110, 4_188));
            Assert.True(Parse(parser, MapArrivalTests.Announcement(1_011)));
            Assert.True(Parse(parser, MapArrivalTests.Arrival()));
            Parse(parser, Spawn(7591, "Ijkl", Ijkl));
            Parse(parser, Position(0x1c, 0x92, Ijkl, 1_110, 4_190));

            Assert.Equal(
                [
                    new Place(0x1C92, StateCodes.MemberPlace, 7591, 1_110, 4_188, true),
                    new Place(0x1C92, StateCodes.MemberPlace, 7591, 1_110, 4_188, false),
                    new Place(0x2C96, StateCodes.MemberPlace, 7591, 1_110, 4_190, false),
                    new Place(0x1C92, StateCodes.MemberPlace, 7591, 1_110, 4_190, true),
                    new Place(0x1C92, StateCodes.MemberPlace, 7591, 1_110, 4_190, true)
                ],
                Places(scene));
        }
        finally
        {
            Reset();
        }
    }

    // A tie moving a character to another entity here leaves the old one gone (map 0, as one between maps), journaled with
    // what moved it: a status row naming their entity on the map they went to (tied by a list row), a spawn under another
    // entity (before that one's membership and name). The new entity's place comes with the next heartbeat.
    [Fact]
    public void A_Tie_Moving_To_Another_Entity_Journals_The_Old_One_Gone()
    {
        Reset();
        try
        {
            var scene = Scene();
            using var parser = Parser(scene);
            GroupLeaves.SetOwnCharacter(Abcd);
            Parse(parser, Position(0x1c, 0x92, Efgh, 1_110, 4_188));
            Parse(parser, Spawn(7581, "Efgh", Efgh));
            Parse(parser, Position(0x1c, 0x92, Efgh, 1_110, 4_188));
            Parse(parser, List(P1, 5, [(7580, Abcd, "Abcd"), (7582, Efgh, "Efgh")]));
            Assert.True(Parse(parser, Status(0x1b, 0x92, 7582)));
            Parse(parser, Position(0x1c, 0x92, Efgh, 1_010, 77));
            Parse(parser, Spawn(7583, "Efgh", Efgh));
            Parse(parser, Position(0x1c, 0x92, Efgh, 1_110, 4_188));

            Assert.Equal(
                [
                    new Place(0x1C92, StateCodes.MemberPlace, 7581, 1_110, 4_188, true),
                    new Place(0x1B92, StateCodes.MemberPlace, 7581, 0, 0, false),
                    new Place(0x1C92, StateCodes.MemberPlace, 7582, 1_010, 77, false),
                    new Place(0x4536, StateCodes.MemberPlace, 7582, 0, 0, false),
                    new Place(0x1C92, StateCodes.MemberPlace, 7583, 1_110, 4_188, true)
                ],
                Places(scene));
            var states = States(scene);
            var named = states.FindIndex(static state => state is { Code: StateCodes.PlayerIdentity, Entity: 7583 });
            Assert.Equal(new State(0x4536, StateCodes.MemberPlace, 7582, PlayerGroupKind.None, 0, ""), states[named - 2]);
            Assert.Equal(new State(0x4536, StateCodes.PlayerGroupMembership, 7583, PlayerGroupKind.Party, 0, ""), states[named - 1]);
        }
        finally
        {
            Reset();
        }
    }

    // A replay's probe pass (GroupLeaves.Probing) places no one and moves no tie: the scene's pass tells the place then.
    [Fact]
    public void Nothing_Is_Placed_While_A_Replay_Probes()
    {
        Reset();
        try
        {
            var scene = Scene();
            using var parser = Parser(scene);
            Parse(parser, Position(0x1c, 0x92, Qrst, 1_110, 4_188));
            Parse(parser, Spawn(7585, "Qrst", Qrst));
            GroupLeaves.Probing = true;
            try
            {
                Parse(parser, Position(0x1c, 0x92, Qrst, 1_110, 4_188));
                Parse(parser, Spawn(7586, "Qrst", Qrst));
                Parse(parser, Position(0x1c, 0x92, Qrst, 1_010, 77));
            }
            finally
            {
                GroupLeaves.Probing = false;
            }

            Assert.Empty(Places(scene));
            Parse(parser, Position(0x1c, 0x92, Qrst, 1_110, 4_188));
            Assert.Equal([new Place(0x1C92, StateCodes.MemberPlace, 7585, 1_110, 4_188, true)], Places(scene));
        }
        finally
        {
            Reset();
        }
    }

    // Where you are (the 0x3336's record: map 1110, copy 4188; you are entity 42) is journaled from a frame as the stream
    // brings it, also in an LZ4 container, never from a slice the parser tries out (the body of a frame no case reads),
    // which still names you and your character.
    [Fact]
    public void Your_Place_Comes_Only_From_A_Frame_As_The_Stream_Brings_It()
    {
        Reset();
        try
        {
            var scene = Scene();
            using var parser = Parser(scene);
            var own = OwnCharacterNumberTests.Frame(Abcd);
            Parse(parser, BuildFrame(0x7c, 0xa5, own));
            Assert.Contains(States(scene), static state => state is { Opcode: 0x3336, Code: StateCodes.PlayerIdentity, Entity: 42 });
            Assert.Equal(Abcd, GroupLeaves.OwnCharacter);
            Assert.Empty(Places(scene));

            Assert.True(Parse(parser, own));
            Assert.True(Parse(parser, BuildCompressedFrame(own)));
            Assert.Equal([new Place(0x3336, StateCodes.OwnPlace, 42, 1_110, 4_188, false), new Place(0x3336, StateCodes.OwnPlace, 42, 1_110, 4_188, false)], Places(scene));
        }
        finally
        {
            Reset();
        }
    }

    // A member in your sight is in your copy of the map, so one on your map (your 0x3336's) in another copy means yours
    // changed without a 0x3336 (a channel switch?): the log (app.log) says so, once a map. Not before your place is known,
    // nor for a member out of sight.
    [Fact]
    public void A_Member_In_Sight_In_Another_Copy_Of_Your_Map_Is_Logged_Once()
    {
        Reset();
        List<string> logged = [];
        var log = CaptureLog.Sink;
        CaptureLog.Sink = (level, message) =>
        {
            if (message.Contains("channel switch", StringComparison.Ordinal))
                logged.Add($"{level}: {message}");
        };
        try
        {
            var scene = Scene();
            using var parser = Parser(scene);
            Parse(parser, Position(0x2c, 0x96, Mnop, 1_110, 4_190));
            Parse(parser, Spawn(7599, "Mnop", Mnop));
            Parse(parser, Position(0x2c, 0x96, Mnop, 1_110, 4_190));
            Assert.True(Parse(parser, OwnCharacterNumberTests.Frame(Abcd)));
            Parse(parser, Position(0x2c, 0x96, Mnop, 1_110, 4_188));
            Assert.True(Parse(parser, LeftSight(7599)));
            Parse(parser, Position(0x2c, 0x96, Mnop, 1_110, 4_190));
            Assert.Empty(logged);

            Parse(parser, Spawn(7599, "Mnop", Mnop));
            Parse(parser, Position(0x2c, 0x96, Mnop, 1_110, 4_190));
            Parse(parser, Position(0x1c, 0x92, Mnop, 1_110, 4_191));
            Assert.Equal(["Warning: A group member in sight is in instance 4190 of map 1110, the last 0x3336 said 4188: a channel switch without a 0x3336?"], logged);
        }
        finally
        {
            CaptureLog.Sink = log;
            Reset();
        }
    }

    // A force's party numbers (b124) come with its roster and go to each tie on the next map: Ijkl, of its party #2, gets a
    // force row with theirs at their spawn; Efgh, of your party (#1, as you), a party row and a force row with theirs; you
    // (entity 42) a party row and a force row with yours at your 0x3336. The scene's registry keeps each number apart from
    // the relation. The rows came 2 s before the next map's announcement: of the map before, not that map's (b126).
    [Fact]
    public void Party_Numbers_Come_With_Each_Tie_On_The_Next_Map()
    {
        Reset();
        try
        {
            var scene = Scene();
            using var parser = Parser(scene);
            NextMap(parser, 1_010);
            GroupLeaves.SetOwnCharacter(Abcd);
            Parse(parser, List(P1, 5, [(0, Abcd, "Abcd"), (7601, Efgh, "Efgh")]), -2);
            Parse(parser, Roster((P1, 1, [(3, 0, Abcd, "Abcd"), (3, 7601, Efgh, "Efgh")]), (P2, 2, [(3, 7602, Ijkl, "Ijkl")])), -2);
            NextMap(parser, 1_011);
            Parse(parser, Spawn(7612, "Ijkl", Ijkl));
            Parse(parser, Spawn(7611, "Efgh", Efgh));
            Assert.True(Parse(parser, OwnCharacterNumberTests.Frame(Abcd)));

            Assert.Equal([(0x4536, PlayerGroupMembership.Force(0, 2, 0))], Memberships(scene, 7612));
            Assert.Equal([(0x4536, PlayerGroupMembership.Party(0)), (0x4536, PlayerGroupMembership.Force(0, 1, 0))], Memberships(scene, 7611));
            Assert.Equal([(0x3336, PlayerGroupMembership.Party(0)), (0x3336, PlayerGroupMembership.Force(0, 1, 0))], Memberships(scene, 42));
            Assert.Equal([(byte)2, (byte)1, (byte)1], Numbers(scene, 7612, 7611, 42));
            Assert.Equal([PlayerGroupRelation.ForceMember, PlayerGroupRelation.PartyMember], Relations(scene, 7612, 7611));
        }
        finally
        {
            Reset();
        }
    }

    // A number ends with its player's leave (0x2296: their next spawn is one who left, no member, no number; named a member
    // again by a status row, still none), with the force (0x2E96: no tie brings one, your 0x3336 neither) and, yours, when
    // you leave your party (0x1F93), until a block names them again (a new force's roster). The rows and the leave came 2 s
    // before the next map's announcement: of the map before, not that map's (b126); the leave of Ijkl, whom no spawn met,
    // names them by the roster row's name (b126).
    [Fact]
    public void A_Number_Ends_With_A_Leave_The_Forces_End_And_Yours_With_Your_Party()
    {
        Reset();
        try
        {
            var scene = Scene();
            using var parser = Parser(scene);
            NextMap(parser, 1_010);
            GroupLeaves.SetOwnCharacter(Abcd);
            Parse(parser, List(P1, 5, [(0, Abcd, "Abcd"), (7621, Efgh, "Efgh")]), -2);
            Parse(parser, Roster((P1, 1, [(3, 0, Abcd, "Abcd"), (3, 7621, Efgh, "Efgh")]), (P2, 2, [(3, 7622, Ijkl, "Ijkl"), (3, 7623, Mnop, "Mnop")])), -2);
            Parse(parser, BuildFrame(0x22, 0x96, LeaveBody(Ijkl, P2, 3)), -2);
            NextMap(parser, 1_011);
            Parse(parser, Spawn(7632, "Ijkl", Ijkl));
            Assert.Equal(
                [new State(0x2296, StateCodes.PlayerGroupLeft, 0, PlayerGroupKind.None, 0, "Ijkl"), new State(0x4536, StateCodes.PlayerGroupLeft, 7632, PlayerGroupKind.None, 0, "Ijkl")],
                Lefts(scene));
            Assert.Empty(Memberships(scene, 7632));
            // Named of your force again by their status row, they're a member at their next spawn, without a number.
            Assert.True(Parse(parser, Status(0x2b, 0x96, 7632)));
            NextMap(parser, 1_010);
            Parse(parser, Spawn(7642, "Ijkl", Ijkl));
            Assert.Equal([(0x4536, PlayerGroupMembership.Force(0, 0, 0))], Memberships(scene, 7642));

            Parse(parser, BuildFrame(0x2e, 0x96, EndBody(F, 8)));
            NextMap(parser, 1_011);
            Parse(parser, Spawn(7631, "Efgh", Efgh));
            Parse(parser, Spawn(7633, "Mnop", Mnop));
            Assert.True(Parse(parser, OwnCharacterNumberTests.Frame(Abcd)));
            Assert.Equal([(0x4536, PlayerGroupMembership.Party(0))], Memberships(scene, 7631));
            Assert.Empty(Memberships(scene, 7633));
            Assert.Empty(Memberships(scene, 42));

            Parse(parser, Roster((P1, 1, [(3, 0, Abcd, "Abcd"), (3, 7631, Efgh, "Efgh")])));
            Assert.True(Parse(parser, OwnCharacterNumberTests.Frame(Abcd)));
            Parse(parser, BuildFrame(0x1f, 0x93, EndBody(P1, 3)));
            Assert.True(Parse(parser, OwnCharacterNumberTests.Frame(Abcd)));
            Assert.Equal([(0x3336, PlayerGroupMembership.Party(0)), (0x3336, PlayerGroupMembership.Force(0, 1, 0))], Memberships(scene, 42));
        }
        finally
        {
            Reset();
        }
    }

    // A member moved to another party of the force (0x1D96: the new party's block and their row) has its number from then:
    // their next tie journals it. On the map of the move the scene takes it from their rows, the roster's (#2), then the
    // move's (#3). The rows came 2 s before the next map's announcement: of the map before, not that map's (b126).
    [Fact]
    public void A_Moved_Members_Next_Tie_Journals_Their_New_Number()
    {
        Reset();
        try
        {
            var scene = Scene();
            using var parser = Parser(scene);
            NextMap(parser, 1_010);
            GroupLeaves.SetOwnCharacter(Abcd);
            Parse(parser, Roster((P1, 1, [(3, 0, Abcd, "Abcd")]), (P2, 2, [(3, 7642, Mnop, "Mnop")])), -2);
            Assert.Equal([(byte)2], Numbers(scene, 7642));
            Parse(parser, BuildFrame(0x1d, 0x96, PacketPlayerGroupParserTests.PartyBlock(P3, 3, [(3, 7642, Mnop, "Mnop")])), -2);
            Assert.Equal([(byte)3], Numbers(scene, 7642));

            NextMap(parser, 1_011);
            Parse(parser, Spawn(7652, "Mnop", Mnop));
            Assert.Equal([(0x4536, PlayerGroupMembership.Force(0, 3, 0))], Memberships(scene, 7652));
            Assert.Equal([(byte)3], Numbers(scene, 7652));
        }
        finally
        {
            Reset();
        }
    }

    // A replay's probe pass (GroupLeaves.Probing) keeps no number (Mnop, of your force by their heartbeat, gets none at their
    // spawn after it) and journals none for you; the scene's pass journals yours.
    [Fact]
    public void A_Replays_Probe_Pass_Keeps_No_Number()
    {
        Reset();
        try
        {
            var scene = Scene();
            using var parser = Parser(scene);
            GroupLeaves.SetOwnCharacter(Abcd);
            Parse(parser, Position(0x2c, 0x96, Mnop));
            Parse(parser, Roster((P1, 1, [(3, 0, Abcd, "Abcd")])));
            GroupLeaves.Probing = true;
            try
            {
                Parse(parser, Roster((P2, 2, [(3, 0, Mnop, "Mnop")])));
                Assert.True(Parse(parser, OwnCharacterNumberTests.Frame(Abcd)));
            }
            finally
            {
                GroupLeaves.Probing = false;
            }

            Assert.Empty(Memberships(scene, 42));
            Parse(parser, Spawn(7662, "Mnop", Mnop));
            Assert.Equal([(0x4536, PlayerGroupMembership.Force(0, 0, 0))], Memberships(scene, 7662));
            Assert.True(Parse(parser, OwnCharacterNumberTests.Frame(Abcd)));
            Assert.Equal([(0x3336, PlayerGroupMembership.Party(0)), (0x3336, PlayerGroupMembership.Force(0, 1, 0))], Memberships(scene, 42));
        }
        finally
        {
            Reset();
        }
    }

    // A force's entry: its roster names everyone's next-map entity before that map begins, so Ijkl's status row (0x2B96)
    // can tie them there before their spawn, which then journals nothing: the status row brings their number (one force row
    // with it, before the row's own), once; their spawn and their next status row none (1 of 36 member entries, rec#27).
    // Here the roster came 2 s before the announcement, too early for the arrival to tie them (b126), so the status row
    // does, and names them by the roster row (b126), before the row's own membership.
    [Fact]
    public void A_Status_Row_Tying_A_Member_Before_Their_Spawn_Brings_Their_Number()
    {
        Reset();
        try
        {
            var scene = Scene();
            using var parser = Parser(scene);
            NextMap(parser, 1_010);
            GroupLeaves.SetOwnCharacter(Abcd);
            Parse(parser, Roster((P1, 1, [(3, 0, Abcd, "Abcd")]), (P2, 2, [(3, 7672, Ijkl, "Ijkl")])), -2);
            NextMap(parser, 1_011);
            Assert.True(Parse(parser, Status(0x2b, 0x96, 7672)));
            Parse(parser, Spawn(7672, "Ijkl", Ijkl));
            Assert.True(Parse(parser, Status(0x2b, 0x96, 7672)));

            Assert.Equal(
                [(0x0296, PlayerGroupMembership.Force(0, 2, 1)), (0x2B96, PlayerGroupMembership.Force(0, 2, 0)), (0x2B96, PlayerGroupMembership.Force(0, 0, 0))],
                Memberships(scene, 7672));
            Assert.Equal([(byte)2], Numbers(scene, 7672));
            var states = States(scene);
            var named = states.FindIndex(static state => state is { Opcode: 0x2B96, Code: StateCodes.PlayerIdentity, Entity: 7672 });
            Assert.Equal("Ijkl", states[named].Text);
            Assert.Equal(new State(0x2B96, StateCodes.PlayerGroupMembership, 7672, PlayerGroupKind.Force, 0, ""), states[named + 1]);
            Assert.Single(states, static state => state is { Opcode: 0x2B96, Code: StateCodes.PlayerIdentity });
        }
        finally
        {
            Reset();
        }
    }

    // Mnop, #1 of the roster but not on your map then (entity 0), is tied here by their spawn as one of your force (a force
    // row with their number), then named by a 0x1C92, new to your party: the heartbeat's claim journals a party row and a
    // force row with their number, as a spawn of your party's member does.
    [Fact]
    public void A_Heartbeats_Claim_Journals_The_Members_Number()
    {
        Reset();
        try
        {
            var scene = Scene();
            using var parser = Parser(scene);
            NextMap(parser, 1_010);
            GroupLeaves.SetOwnCharacter(Abcd);
            Parse(parser, Roster((P1, 1, [(3, 0, Abcd, "Abcd"), (3, 0, Mnop, "Mnop")])));
            Parse(parser, Spawn(7682, "Mnop", Mnop));
            Parse(parser, Position(0x1c, 0x92, Mnop));

            Assert.Equal(
                [(0x4536, PlayerGroupMembership.Force(0, 1, 0)), (0x1C92, PlayerGroupMembership.Party(0)), (0x1C92, PlayerGroupMembership.Force(0, 1, 0))],
                Memberships(scene, 7682));
            Assert.Equal([PlayerGroupRelation.PartyMember], Relations(scene, 7682));
            Assert.Equal([(byte)1], Numbers(scene, 7682));
        }
        finally
        {
            Reset();
        }
    }

    // After the force formed (its roster: your party P1 #1, the other P2 #2), a refill or a member moved comes as a 0x0A96
    // naming only their party's id (b125: until then they got no number, 11 Dec 2026): Ijkl, into P2 off your map, gets #2
    // at their spawn, as a roster row would give it. A party id no block named (P3: Mnop) gives none, nor does P2's after
    // the force's end (0x2E96: Qrst).
    [Fact]
    public void A_Join_Takes_The_Number_A_Block_Gave_Its_Party()
    {
        Reset();
        try
        {
            var scene = Scene();
            using var parser = Parser(scene);
            NextMap(parser, 1_010);
            GroupLeaves.SetOwnCharacter(Abcd);
            Parse(parser, Roster((P1, 1, [(3, 0, Abcd, "Abcd")]), (P2, 2, [(3, 0, Efgh, "Efgh")])));
            Parse(parser, Roster(Ijkl, P2));
            Parse(parser, Roster(Mnop, P3));
            Parse(parser, Spawn(7702, "Ijkl", Ijkl));
            Parse(parser, Spawn(7703, "Mnop", Mnop));
            Parse(parser, BuildFrame(0x2e, 0x96, EndBody(F, 8)));
            Parse(parser, Roster(Qrst, P2));
            Parse(parser, Spawn(7704, "Qrst", Qrst));

            Assert.Equal([(0x4536, PlayerGroupMembership.Force(0, 2, 0))], Memberships(scene, 7702));
            Assert.Equal([(0x4536, PlayerGroupMembership.Force(0, 0, 0))], Memberships(scene, 7703));
            Assert.Equal([(0x4536, PlayerGroupMembership.Force(0, 0, 0))], Memberships(scene, 7704));
            Assert.Equal([(byte)2, (byte)0, (byte)0], Numbers(scene, 7702, 7703, 7704));
        }
        finally
        {
            Reset();
        }
    }

    // A refill into your party: their join (0x0D92) and its 0x0A96 naming your party's id give them your #1 (b125: until then
    // they had none and sat apart from your numbered party in the meter, 11 Dec 2026); the status row that ties their entity
    // here brings it, as a force row before the row's own.
    [Fact]
    public void A_Refill_Into_Your_Party_Gets_Your_Number_At_The_Status_Row_That_Ties_Them()
    {
        Reset();
        try
        {
            var scene = Scene();
            using var parser = Parser(scene);
            NextMap(parser, 1_010);
            GroupLeaves.SetOwnCharacter(Abcd);
            Parse(parser, Roster((P1, 1, [(3, 0, Abcd, "Abcd")]), (P2, 2, [(3, 0, Efgh, "Efgh")])));
            Parse(parser, Concat(Join(7712, Qrst, "Qrst"), Roster(Qrst, P1)));
            Assert.True(Parse(parser, Status(0x1b, 0x92, 7712)));

            Assert.Equal(
                [(0x0D92, PlayerGroupMembership.Party(1)), (0x1B92, PlayerGroupMembership.Force(0, 1, 0)), (0x1B92, PlayerGroupMembership.Party(0))],
                Memberships(scene, 7712));
            Assert.Equal([PlayerGroupRelation.PartyMember], Relations(scene, 7712));
            Assert.Equal([(byte)1], Numbers(scene, 7712));
        }
        finally
        {
            Reset();
        }
    }

    // A new number for a member tied here goes to the scene at once, as a force row with what brought it (b125), when the
    // row names an entity of theirs (on your map): Ijkl, of your P1 #1 and tied by their spawn, leaves the force (0x2296)
    // and comes back into P2 (a 0x0A96 naming its id and their entity): #2 for their entity here at the 0x0A96 (11 Dec 2026:
    // such a mover kept their old party's number in the meter). A roster re-sent with the same numbers journals nothing more
    // (its row for them, slot 2, is the scene's own reader's); one moving them back to #1 does. A 0x0A96 naming no entity
    // (off your map, as the user's mover was) leaves the entity they left here its #1, their fights here having been in it;
    // their spawn back brings #2.
    [Fact]
    public void A_New_Number_For_A_Member_Tied_Here_Is_Journaled_At_Once()
    {
        Reset();
        try
        {
            var scene = Scene();
            using var parser = Parser(scene);
            NextMap(parser, 1_010);
            GroupLeaves.SetOwnCharacter(Abcd);
            Parse(parser, Roster((P1, 1, [(3, 0, Abcd, "Abcd"), (3, 0, Ijkl, "Ijkl")]), (P2, 2, [(3, 0, Efgh, "Efgh")])));
            Parse(parser, Spawn(7722, "Ijkl", Ijkl));
            Parse(parser, BuildFrame(0x22, 0x96, LeaveBody(Ijkl, P1, 3)));
            Parse(parser, Roster(Ijkl, P2, 7722));
            Assert.Equal([(0x4536, PlayerGroupMembership.Force(0, 1, 0)), (0x0A96, PlayerGroupMembership.Force(0, 2, 0))], Memberships(scene, 7722));
            Assert.Equal([(byte)2], Numbers(scene, 7722));

            Parse(parser, Roster((P1, 1, [(3, 0, Abcd, "Abcd")]), (P2, 2, [(3, 0, Efgh, "Efgh"), (3, 7722, Ijkl, "Ijkl")])));
            Parse(parser, Roster((P1, 1, [(3, 0, Abcd, "Abcd"), (3, 7722, Ijkl, "Ijkl")]), (P2, 2, [(3, 0, Efgh, "Efgh")])));
            Assert.Equal(
                [
                    (0x4536, PlayerGroupMembership.Force(0, 1, 0)), (0x0A96, PlayerGroupMembership.Force(0, 2, 0)), (0x0296, PlayerGroupMembership.Force(0, 2, 2)),
                    (0x0296, PlayerGroupMembership.Force(0, 1, 0)), (0x0296, PlayerGroupMembership.Force(0, 1, 2))
                ],
                Memberships(scene, 7722));
            Assert.Equal([(byte)1], Numbers(scene, 7722));

            Parse(parser, BuildFrame(0x22, 0x96, LeaveBody(Ijkl, P1, 3)));
            Parse(parser, Roster(Ijkl, P2));
            Assert.Equal(5, Memberships(scene, 7722).Count);
            Parse(parser, Spawn(7723, "Ijkl", Ijkl));
            Assert.Equal([(0x4536, PlayerGroupMembership.Force(0, 2, 0))], Memberships(scene, 7723));
            Assert.Equal([(byte)1, (byte)2], Numbers(scene, 7722, 7723));
        }
        finally
        {
            Reset();
        }
    }

    // The rows the game sends before a teleport name each member's entity on the map it sends you to (b126: 45 of 45 from a
    // second before the announcement on, 0 of 54 older), so its arrival ties each member there, your party's with the row's
    // slot, named by what the rows said (the user, 11 Dec 2026: "?" or no row until each came into sight). On 1_010 (its
    // announcement began the scene's map), you known: at -1.5 s a 0x2292 for Mnop, at -0.15 s the list (reason 5) naming
    // you, Efgh on the next map and Mnop off it, at +0.2 s a 0x2292 for Ijkl with their class (29) and HP; the announcement
    // of 1_011 at 0, its arrival at +3.5 s (the new map's start). Under the arrival: Efgh's and Ijkl's memberships and
    // names, nothing for Mnop (their row with an entity came too early) or you; the new map's registry has them as members
    // by name, and the group frame their HP as the row gave it (MemberOf).
    [Fact]
    public void The_Rows_Before_A_Teleport_Tie_And_Name_The_Members_At_The_Arrival()
    {
        Reset();
        try
        {
            var scene = Scene();
            using var parser = Parser(scene);
            Assert.True(Parse(parser, MapArrivalTests.Announcement(1_010), -10));
            GroupLeaves.SetOwnCharacter(Abcd);
            Parse(parser, Join(7803, Mnop, "Mnop", opcode0: 0x22), -1.5);
            Parse(parser, List(P1, 5, [(7800, Abcd, "Abcd"), (7801, Efgh, "Efgh"), (0, Mnop, "Mnop")]), -0.15);
            Assert.True(Parse(parser, MapArrivalTests.Announcement(1_011), 0));
            Parse(parser, Join(7802, Ijkl, "Ijkl", opcode0: 0x22, classCode: 29, hp: 9_000, maxHp: 10_000), 0.2);
            scene.Owner.Refresh();
            var before = scene.MetadataRegistry;
            Assert.True(Parse(parser, MapArrivalTests.Arrival(), 3.5));

            Assert.Equal(
                [
                    (7801, StateCodes.PlayerGroupMembership, PlayerGroupMembership.Party(2), "", null, null),
                    (7801, StateCodes.PlayerIdentity, default, "Efgh", null, 1001),
                    (7802, StateCodes.PlayerGroupMembership, PlayerGroupMembership.Party(1), "", null, null),
                    (7802, StateCodes.PlayerIdentity, default, "Ijkl", CharacterClass.Cleric, 2001)
                ],
                Entered(scene));
            Assert.Equal([PlayerGroupRelation.PartyMember, PlayerGroupRelation.PartyMember], Relations(scene, 7801, 7802));
            Assert.NotSame(before, scene.MetadataRegistry);
            Assert.Equal(["Efgh", "Ijkl"], Named(scene, 7801, 7802));
            Assert.Equal((9_000L, 10_000L, 0, 0), GroupLeaves.MemberOf(7802));
        }
        finally
        {
            Reset();
        }
    }

    // An arrival keeping the scene's map (a respawn, a teleport, a boss room: the same scene) replays no rows: the scene took
    // them as they came. They go with it, so a new map announced within the second after them replays none either.
    [Fact]
    public void Rows_Before_An_Arrival_Keeping_The_Map_Are_Not_Replayed()
    {
        Reset();
        try
        {
            var scene = Scene();
            using var parser = Parser(scene);
            NextMap(parser, 1_010);
            GroupLeaves.SetOwnCharacter(Abcd);
            Parse(parser, List(P1, 5, [(7810, Abcd, "Abcd"), (7811, Efgh, "Efgh")]));
            Parse(parser, Join(7812, Ijkl, "Ijkl", opcode0: 0x22));
            Assert.True(Parse(parser, MapArrivalTests.Announcement(1_010), 0.3));
            Assert.True(Parse(parser, MapArrivalTests.Arrival(), 0.5));
            Assert.Empty(Entered(scene));

            Assert.True(Parse(parser, MapArrivalTests.Announcement(1_011), 0.8));
            Assert.True(Parse(parser, MapArrivalTests.Arrival(), 4));
            Assert.Empty(Entered(scene));
        }
        finally
        {
            Reset();
        }
    }

    // The first map change after the overlay starts begins its scope at the announcement, as no scope was known yet or one
    // was taken for a hit first (then a new scene begins there): rows from a second before it on still name the members at
    // its arrival, in the scene the arrival ends in; Ijkl's row came after the announcement, so the scene's own reader took
    // it there too (the same again).
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_First_Map_After_A_Start_Gets_Its_Rows_At_The_Arrival(bool hitFirst)
    {
        Reset();
        try
        {
            var scene = Scene();
            using var parser = Parser(scene);
            if (hitFirst)
                SceneSinkFactory.CreateForLive(scene)().AppendCombatWireObservation(new PacketObservationSource(At - 5_000, 0, 0x0438, 0, 0, default), 9_001, 9_002,
                    new CombatWireObservation { SkillCode = 11_000_010, Damage = 1_000, HitCount = 1, AttemptCount = 1 });
            GroupLeaves.SetOwnCharacter(Abcd);
            Parse(parser, List(P1, 5, [(0, Abcd, "Abcd"), (7821, Efgh, "Efgh")]), -0.15);
            Assert.True(Parse(parser, MapArrivalTests.Announcement(1_010), 0));
            Parse(parser, Join(7822, Ijkl, "Ijkl", opcode0: 0x22), 0.2);
            Assert.True(Parse(parser, MapArrivalTests.Arrival(), 3.5));

            Assert.Equal([(7821, PlayerGroupMembership.Party(2)), (7822, PlayerGroupMembership.Party(1))],
                Entered(scene).Where(static entry => entry.Code == StateCodes.PlayerGroupMembership).Select(static entry => (entry.Entity, entry.Membership)));
            Assert.Equal([PlayerGroupRelation.PartyMember, PlayerGroupRelation.PartyMember], Relations(scene, 7821, 7822));
            Assert.Equal(["Efgh", "Ijkl"], Named(scene, 7821, 7822));
        }
        finally
        {
            Reset();
        }
    }

    // A replay's probe pass (GroupLeaves.Probing) keeps no rows and no announcement: the arrival after it replays nothing.
    // The same rows parsed by the scene's pass are replayed at the next new map's arrival.
    [Fact]
    public void A_Replays_Probe_Pass_Keeps_No_Rows_For_The_Arrival()
    {
        Reset();
        try
        {
            var scene = Scene();
            using var parser = Parser(scene);
            Assert.True(Parse(parser, MapArrivalTests.Announcement(1_010), -10));
            GroupLeaves.SetOwnCharacter(Abcd);
            var list = List(P1, 5, [(0, Abcd, "Abcd"), (7831, Efgh, "Efgh")]);
            GroupLeaves.Probing = true;
            try
            {
                Parse(parser, list, -0.15);
                Assert.True(Parse(parser, MapArrivalTests.Announcement(1_011), 0));
            }
            finally
            {
                GroupLeaves.Probing = false;
            }

            Assert.True(Parse(parser, MapArrivalTests.Arrival(), 3.5));
            Assert.Empty(Entered(scene));

            Parse(parser, list, 9.85);
            Assert.True(Parse(parser, MapArrivalTests.Announcement(1_010), 10));
            Assert.True(Parse(parser, MapArrivalTests.Arrival(), 13.5));
            Assert.Equal([(7831, PlayerGroupMembership.Party(2))],
                Entered(scene).Where(static entry => entry.Code == StateCodes.PlayerGroupMembership).Select(static entry => (entry.Entity, entry.Membership)));
        }
        finally
        {
            Reset();
        }
    }

    // A status row tying a member here before their spawn names them by what an earlier group row said of them (b126): Qrst,
    // a Chanter (33) by a 0x2292 of the map before (too early to be replayed at the arrival), before the row's own
    // membership; until build 126 "?" in the group frame and digits in the meter until their spawn. Once: their next status
    // row names no one. Each status row's HP is the group frame's last known HP of them (MemberOf).
    [Fact]
    public void A_Status_Row_Tie_Names_The_Member_And_Keeps_Their_Hp()
    {
        Reset();
        try
        {
            var scene = Scene();
            using var parser = Parser(scene);
            Assert.True(Parse(parser, MapArrivalTests.Announcement(1_010), -20));
            GroupLeaves.SetOwnCharacter(Abcd);
            Parse(parser, Join(7891, Qrst, "Qrst", opcode0: 0x22, classCode: 33), -5);
            Assert.True(Parse(parser, MapArrivalTests.Announcement(1_011), 0));
            Assert.True(Parse(parser, MapArrivalTests.Arrival(), 1));
            Assert.True(Parse(parser, Status(0x1b, 0x92, 7891, 50, 100), 2));
            Assert.Equal((50L, 100L, 0, 0), GroupLeaves.MemberOf(7891));
            Assert.True(Parse(parser, Status(0x1b, 0x92, 7891, 60, 100), 3));

            Assert.Empty(Entered(scene));
            Assert.Equal(
                [(StateCodes.PlayerIdentity, "Qrst", CharacterClass.Chanter, default), (StateCodes.PlayerGroupMembership, "", null, PlayerGroupMembership.Party(0))],
                Journaled(scene).Where(static entry => entry is { Opcode: 0x1B92, State.EntityId: 7891, State.StateCode: StateCodes.PlayerIdentity or StateCodes.PlayerGroupMembership })
                    .Select(static entry => (entry.State.StateCode, entry.State.Text ?? "", entry.State.CharacterClass, entry.State.GroupMembership)));
            Assert.Equal((60L, 100L, 0, 0), GroupLeaves.MemberOf(7891));
        }
        finally
        {
            Reset();
        }
    }

    // A member's combat power and gear score come with each of their heartbeats as the game ends them (b126), wherever they
    // are, so the group frame has them the moment it has the member: Efgh's 0x1C92 (with its extra byte) before any tie here,
    // then their spawn; a 0x2C96 (without it) with new ones replaces them; a beat of 36 bytes changes nothing. An entity
    // tied to no one has none.
    [Fact]
    public void A_Members_Power_And_Gear_Come_With_Every_Heartbeat()
    {
        Reset();
        try
        {
            var scene = Scene();
            using var parser = Parser(scene);
            Parse(parser, Position(0x1c, 0x92, Efgh, 1_110, 4_188, gear: 3_000, power: 182_318));
            Parse(parser, Spawn(7895, "Efgh", Efgh));
            Assert.Equal((0L, 0L, 182_318, 3_000), GroupLeaves.MemberOf(7895));

            Parse(parser, Position(0x2c, 0x96, Efgh, 1_110, 4_188, gear: 3_010, power: 190_000));
            Assert.Equal((0L, 0L, 190_000, 3_010), GroupLeaves.MemberOf(7895));
            Parse(parser, Position(0x1c, 0x92, Efgh, 1_110, 4_188));
            Assert.Equal((0L, 0L, 190_000, 3_010), GroupLeaves.MemberOf(7895));
            Assert.Equal((0L, 0L, 0, 0), GroupLeaves.MemberOf(7896));
        }
        finally
        {
            Reset();
        }
    }

    // The meter takes a member's heartbeat combat power and gear score only while they're of your party or force (b133,
    // MemberPowerOf): Efgh's after their spawn, none once they left (0x2296; their spawn's apply then), though the group
    // frame's last known stay (MemberOf), and their next heartbeat's once a join names them a member again.
    [Fact]
    public void The_Meter_Takes_Heartbeat_Power_Only_While_They_Are_A_Member()
    {
        Reset();
        try
        {
            using var parser = Parser();
            Parse(parser, Position(0x1c, 0x92, Efgh, 1_110, 4_188, gear: 3_000, power: 182_318));
            Parse(parser, Spawn(7894, "Efgh", Efgh));
            Assert.Equal((182_318, 3_000), GroupLeaves.MemberPowerOf(7894));

            Parse(parser, BuildFrame(0x22, 0x96, LeaveBody(Efgh, P1, 3)));
            Assert.Equal((0, 0), GroupLeaves.MemberPowerOf(7894));
            Assert.Equal((0L, 0L, 182_318, 3_000), GroupLeaves.MemberOf(7894));

            Parse(parser, Join(7894, Efgh, "Efgh"));
            Parse(parser, Position(0x1c, 0x92, Efgh, 1_110, 4_188, gear: 3_010, power: 190_000));
            Assert.Equal((190_000, 3_010), GroupLeaves.MemberPowerOf(7894));
        }
        finally
        {
            Reset();
        }
    }

    // A player invited while in sight (b126; never recorded: the one time, their heartbeat came before the rows): their spawn
    // came while they were in no group of yours (waiting for a heartbeat), the join naming their entity made them a member
    // but tied no one here, and their first heartbeat claims that spawn as one new to the group's would, so their place
    // counts (the group frame keeps them, UHS counts them). A member on another map claims nothing, also one whose spawn
    // this map saw before they joined (Qrst: they left it since, and the game may have given that id on).
    [Fact]
    public void A_Player_Invited_While_In_Sight_Is_Tied_By_Their_Heartbeat()
    {
        Reset();
        try
        {
            var scene = Scene();
            using var parser = Parser(scene);
            Assert.True(Parse(parser, OwnCharacterNumberTests.Frame(Abcd)));
            Parse(parser, Spawn(7897, "Mnop", Mnop));
            Parse(parser, Spawn(7898, "Qrst", Qrst));
            Parse(parser, Join(7897, Mnop, "Mnop"));
            Parse(parser, Join(0, Qrst, "Qrst"));
            Parse(parser, Position(0x1c, 0x92, Mnop, 1_110, 4_188));
            Parse(parser, Position(0x1c, 0x92, Qrst, 1_010, 77));

            Assert.Equal([(0x0D92, PlayerGroupMembership.Party(1)), (0x1C92, PlayerGroupMembership.Party(0))], Memberships(scene, 7897));
            Assert.Equal([new Place(0x3336, StateCodes.OwnPlace, 42, 1_110, 4_188, false), new Place(0x1C92, StateCodes.MemberPlace, 7897, 1_110, 4_188, true)], Places(scene));
            Assert.DoesNotContain(States(scene), static state => state is { Opcode: 0x1C92, Code: StateCodes.PlayerGroupMembership, Entity: not 7897 });
        }
        finally
        {
            Reset();
        }
    }

    // A player of no group of yours spawning on an entity a member was tied to here (the game gave it on: the member left
    // your copy, a channel switch) leaves that entity gone (map 0), as a tie moving off it does: Efgh's next beat places it
    // no more, or Qrst in your sight would be placed as Efgh (UHS, the group frame's keep, b126).
    [Fact]
    public void A_Strangers_Spawn_On_A_Members_Entity_Leaves_It_Gone()
    {
        Reset();
        try
        {
            var scene = Scene();
            using var parser = Parser(scene);
            Parse(parser, Position(0x1c, 0x92, Efgh, 1_110, 4_188));
            Parse(parser, Spawn(7701, "Efgh", Efgh));
            Parse(parser, Position(0x1c, 0x92, Efgh, 1_110, 4_188));
            Parse(parser, Spawn(7701, "Qrst", Qrst));
            Parse(parser, Position(0x1c, 0x92, Efgh, 1_110, 4_190));

            Assert.Equal([new Place(0x1C92, StateCodes.MemberPlace, 7701, 1_110, 4_188, true), new Place(0x4536, StateCodes.MemberPlace, 7701, 0, 0, false)], Places(scene));
        }
        finally
        {
            Reset();
        }
    }

    // The 0x0092s and 0x3336s parsed here feed PetProgress too, the spawns who is in sight (PlayerPositions).
    private static void Reset()
    {
        GroupLeaves.Clear();
        PetProgress.Clear();
        PlayerPositions.Clear();
    }

    private static PacketFrameParser Parser() => Parser(new SceneLiveReadModel());

    private static PacketFrameParser Parser(SceneLiveReadModel scene) => new(SceneSinkFactory.CreateForLive(scene)(), null, null, new PacketPlayerGroupState());

    // A scene whose journal holds everything (a map change would trim it otherwise), to read back what was journaled.
    private static SceneLiveReadModel Scene() => new() { KeepsWholeJournal = true };

    // A journal state entry as these tests look at it: the raw opcode, the code, the entity, the membership's kind and group,
    // the text (a name).
    private readonly record struct State(ushort Opcode, int Code, int Entity, PlayerGroupKind Kind, uint GroupId, string Text);

    // A place entry (StateCodes.OwnPlace, MemberPlace) as these tests look at it: the raw opcode, the code, the entity, the
    // map, the instance, in sight.
    private readonly record struct Place(ushort Opcode, int Code, int Entity, uint Map, uint Instance, bool InSight);

    // The scene's state entries so far, in order.
    private static List<State> States(SceneLiveReadModel scene) =>
        [.. Journaled(scene).Select(static entry => new State(entry.Opcode, entry.State.StateCode, entry.State.EntityId, entry.State.GroupMembership.Kind, entry.State.GroupMembership.GroupId, entry.State.Text ?? ""))];

    // Where the scene was told you and your group's members are so far, in order.
    private static List<Place> Places(SceneLiveReadModel scene) =>
        [.. Journaled(scene).Where(static entry => entry.State.StateCode is StateCodes.OwnPlace or StateCodes.MemberPlace)
            .Select(static entry => new Place(entry.Opcode, entry.State.StateCode, entry.State.EntityId, (uint)entry.State.Value0, (uint)entry.State.Value1, entry.State.DetailRaw == 1))];

    // The scene's state entries so far, in order, each with the raw opcode it came in.
    private static List<(ushort Opcode, StateObservation State)> Journaled(SceneLiveReadModel scene)
    {
        List<(ushort Opcode, StateObservation State)> states = [];
        var journal = scene.Journal;
        var cursor = journal.CreateCursor(journal.FirstObservationOrdinal);
        while (cursor.NextObservationOrdinal < journal.NextObservationOrdinal)
        {
            var result = journal.ReadEntries(cursor, ObservedEventJournal.SegmentCapacity, entries =>
            {
                for (var i = 0; i < entries.Count; i++)
                {
                    var entry = entries[i];
                    if (entry.Domain == ObservedEventDomain.State)
                        states.Add((entry.Opcode, entry.State));
                }
            });
            cursor = result.Cursor;
        }

        return states;
    }

    private static List<State> Lefts(SceneLiveReadModel scene) => [.. States(scene).Where(static state => state.Code == StateCodes.PlayerGroupLeft)];

    // What the scene was told under an arrival (0x2336, b126: the rows before its teleport), in order: memberships and
    // identities, with their class and server.
    private static List<(int Entity, int Code, PlayerGroupMembership Membership, string Text, CharacterClass? Class, int? Server)> Entered(SceneLiveReadModel scene) =>
        [.. Journaled(scene).Where(static entry => entry is { Opcode: 0x2336, State.StateCode: StateCodes.PlayerGroupMembership or StateCodes.PlayerIdentity })
            .Select(static entry => (entry.State.EntityId, entry.State.StateCode, entry.State.GroupMembership, entry.State.Text ?? "", entry.State.CharacterClass, entry.State.OriginServerId))];

    // The names the scene's registry has for these entities now ("" for none).
    private static string[] Named(SceneLiveReadModel scene, params int[] entities)
    {
        scene.Owner.Refresh();
        return [.. entities.Select(entity => scene.MetadataRegistry.TryGetPcMetadata(entity, out var player) ? player.Nickname ?? "" : "")];
    }

    // The memberships journaled for an entity so far, in order, each with the raw opcode it came in.
    private static List<(int Opcode, PlayerGroupMembership Membership)> Memberships(SceneLiveReadModel scene, int entity) =>
        [.. Journaled(scene).Where(entry => entry.State.StateCode == StateCodes.PlayerGroupMembership && entry.State.EntityId == entity)
            .Select(static entry => ((int)entry.Opcode, entry.State.GroupMembership))];

    // The scene's group relation of these entities, as its registry has them now.
    private static PlayerGroupRelation[] Relations(SceneLiveReadModel scene, params int[] entities)
    {
        scene.Owner.Refresh();
        return [.. entities.Select(entity => scene.MetadataRegistry.TryGetPcMetadata(entity, out var player) ? player.GroupRelation : PlayerGroupRelation.Unknown)];
    }

    // The scene's party number of these entities (PcMetadata.Party), as its registry has them now.
    private static byte[] Numbers(SceneLiveReadModel scene, params int[] entities)
    {
        scene.Owner.Refresh();
        return [.. entities.Select(entity => scene.MetadataRegistry.TryGetPcMetadata(entity, out var player) ? player.Party : (byte)0)];
    }

    // A map change: MapArrivalTests' announcement of the map, then the arrival (a new map wipes the ties).
    private static void NextMap(PacketFrameParser parser, uint map)
    {
        Assert.True(Parse(parser, MapArrivalTests.Announcement(map)));
        Assert.True(Parse(parser, MapArrivalTests.Arrival()));
    }

    // The servers and names the scene would carry to the next map as your group's.
    private static (int OriginServerId, string Nickname)[] Carried(SceneLiveReadModel scene)
    {
        scene.Owner.Refresh();
        return [.. scene.MetadataRegistry.CreateContinuity().GroupProfiles.ToArray().Select(static profile => (profile.Identity.OriginServerId, profile.Identity.Nickname))];
    }

    private static bool Parse(PacketFrameParser parser, byte[] packet) =>
        parser.ParsePacketEntry(packet, new TcpConnection(1, 2, 3, 4), new PacketProcessingTimestamp(At, 0), 1);

    // At a time atSeconds from At (the scene clamps earlier stamps to its start; GroupLeaves sees the raw time).
    private static bool Parse(PacketFrameParser parser, byte[] packet, double atSeconds) =>
        parser.ParsePacketEntry(packet, new TcpConnection(1, 2, 3, 4), new PacketProcessingTimestamp(At + (long)(atSeconds * 1_000), 0), 1);

    // The map's flags for these players in sight, as GroupLeaves.Mark sets them.
    private static bool[] LeftGroup(params int[] entities)
    {
        List<PlayerPositions.Seen> seen = [.. entities.Select(static entity => new PlayerPositions.Seen(entity, default, 0))];
        GroupLeaves.Mark(seen);
        return [.. seen.Select(static player => player.LeftGroup)];
    }

    // 0x0092: [flags][u64 party][u64 leader][8 bytes][the flags' blocks: 9, 14 and 121 zero bytes for bits 0, 1 and 3][count]
    // [rows][why], each row as the game lays it out (the row's server 1001, the character id after the uuid, some 90 bytes
    // after the name); extraCount: a count that says more.
    private static byte[] List(long party, byte reason, (int Entity, long Character, string Name)[] rows, int extraCount = 0, byte flags = 0)
    {
        var blocks = ((flags & 1) != 0 ? 9 : 0) + ((flags & 2) != 0 ? 14 : 0) + ((flags & 8) != 0 ? 121 : 0);
        List<byte> body = [flags, .. BitConverter.GetBytes(party), .. new byte[16 + blocks], (byte)(rows.Length + extraCount)];
        byte slot = 0;
        foreach (var (entity, character, name) in rows)
        {
            var row = PacketPlayerGroupParserTests.BuildProfileListRow(0x01, entity, ++slot, 1001, name);
            BinaryPrimitives.WriteInt64LittleEndian(row.AsSpan(48), character);
            body.AddRange(row);
            body.AddRange(new byte[91]);
        }

        body.Add(reason);
        return BuildFrame(0x00, 0x92, [.. body]);
    }

    // 0x0D92, a join (0x2292, a member's details, with opcode0 0x22): [03][slot][i32 entity][u16 server][u16 server][36][uuid]
    // [u64 character][name], with a class code: [i32 class][varint HP][varint max HP] after it (b126).
    internal static byte[] Join(int entity, long character, string name, byte opcode0 = 0x0d, int classCode = 0, int hp = 0, int maxHp = 0)
    {
        var server = BitConverter.GetBytes((ushort)(character >> 48));
        return BuildFrame(opcode0, 0x92, [0x03, 1, .. BitConverter.GetBytes(entity), .. server, .. server, 36, .. Uuid, .. BitConverter.GetBytes(character),
            (byte)name.Length, .. Encoding.ASCII.GetBytes(name), .. classCode != 0 ? PacketPlayerGroupParserTests.RowTail(classCode, hp, maxHp) : []]);
    }

    // 0x0A96, a member joining a party of your force: [u64 party id] (0: none a block numbered), their row's entity at 10 (0:
    // off your map), [36][uuid][u64 character] at 18.
    private static byte[] Roster(long character, long party = 0, int entity = 0) =>
        BuildFrame(0x0a, 0x96, [.. BitConverter.GetBytes(party), 0, 0, .. BitConverter.GetBytes(entity), .. new byte[4], 36, .. Uuid, .. BitConverter.GetBytes(character)]);

    // 0x0296, the force's roster: each party's block with its number and its rows (PacketPlayerGroupParserTests').
    private static byte[] Roster(params (long Party, byte Number, (byte State, int Entity, long Character, string Name)[] Rows)[] blocks) =>
        BuildFrame(0x02, 0x96, PacketPlayerGroupParserTests.ForceRosterBody(blocks));

    // 0x2296's body: [u64 character][u64 party][u8 why].
    private static byte[] LeaveBody(long character, long party, byte last) => [.. BitConverter.GetBytes(character), .. BitConverter.GetBytes(party), last];

    // 0x1F93's and 0x2E96's: [u64 party or force][u8 why].
    private static byte[] EndBody(long group, byte last) => [.. BitConverter.GetBytes(group), last];

    // 0x1C92 or 0x2C96, a member's heartbeat: [u64 character][u32][u32 map][u32 instance], then 16 bytes (x, y, z at 24:
    // here 0, 0, 0); with a gear score or combat power as the game ends it (b126): [level 0][0][gear][legion: n 0][faction
    // 0][0x1C92 only: 1][power][0][1].
    internal static byte[] Position(byte opcode0, byte opcode1, long character, uint map = 0, uint instance = 0, int gear = 0, int power = 0) =>
        BuildFrame(opcode0, opcode1, [.. BitConverter.GetBytes(character), 0, 0, 0, 0, .. BitConverter.GetBytes(map), .. BitConverter.GetBytes(instance), .. new byte[16],
            .. gear == 0 && power == 0 ? [] : (byte[])[.. new byte[8], .. BitConverter.GetBytes(gear), 0, 0, 0, 0, 0, .. opcode1 == 0x92 ? [1] : (byte[])[],
                .. BitConverter.GetBytes(power), 0, 0, 0, 0, 1]]);

    // 0x4736, a player left our sight: [varint entity][why: 1, too far][a byte].
    private static byte[] LeftSight(int entity)
    {
        var varint = new byte[5];
        Assert.True(PacketTransportCodec.TryWriteVarInt(entity, varint, out var length));
        return BuildFrame(0x47, 0x36, [.. varint[..length], 1, 0]);
    }

    // 0x1B92 or 0x2B96, a member's status: [varint entity][varint HP][varint max HP][25 bytes].
    internal static byte[] Status(byte opcode0, byte opcode1, int entity, int hp = 100, int maxHp = 100)
    {
        var varint = new byte[5];
        Assert.True(PacketTransportCodec.TryWriteVarInt(entity, varint, out var length));
        return BuildFrame(opcode0, opcode1, [.. varint[..length], .. PacketPlayerGroupParserTests.VarInts(hp, maxHp), .. new byte[25]]);
    }

    // A spawn's bytes holding a character's id, as a player's 0x4536 holds theirs.
    private static byte[] SpawnBytes(long character) => [.. new byte[40], .. BitConverter.GetBytes(character), .. new byte[8]];

    // A player's spawn (0x4536) as test 1's: entity, a 4-letter name, class, faction, kind, flags, position and heading, 40
    // bytes whose first 8 hold their character id, then the rank tail.
    private static byte[] Spawn(int entity, string name, long character)
    {
        var varint = new byte[5];
        Assert.True(PacketTransportCodec.TryWriteVarInt(entity, varint, out var length));
        byte[] tail = [.. BitConverter.GetBytes(character), .. new byte[32], .. Convert.FromHexString("21F4CB1F94040000050000007AEF02000000000001")];
        return BuildFrame(0x45, 0x36, [.. varint[..length], 0x03, 0xa0, 0xa0, 0x01, 0x07, (byte)name.Length, .. Encoding.ASCII.GetBytes(name), 0x14, 0x00, 0x00, 0x00, 0x02,
            .. Convert.FromHexString("0280D2CFBAFB47E514C8C700E2A246FCDD9543"), .. tail]);
    }
}
