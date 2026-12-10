using System.Buffers.Binary;
using System.Text;
using Cloris.Aion2Flow.Capture;
using Cloris.Aion2Flow.Capture.Diagnostics;
using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.SceneRuntime;
using Cloris.Aion2Flow.SceneRuntime.Identity;
using Cloris.Aion2Flow.SceneRuntime.Journal;
using Cloris.Aion2Flow.SceneRuntime.Observation;
using Cloris.Aion2Flow.Tests.Support;

using static Cloris.Aion2Flow.Tests.Capture.TransportTestData;

namespace Cloris.Aion2Flow.Tests.Capture;

// Who left your party or force, for the map's blue ring (GroupLeaves), from made-up group frames through the frame parser:
// characters with their server on top (Ijkl of server 2001, whose list row says 1001; Abcd is you), two parties and a force
// (none shaped like a character), and entities no other test uses. The map reads it as GroupLeaves.Mark sets it. Since
// build 113 it also tells the scene, through the journal: who is a member at their spawn or heartbeat, and who left; since
// build 122 where they are (their heartbeats' map and copy, in sight or not), as the 0x3336 tells where you are.
[Collection(CaptureStoresCollection.Name)]
public sealed class GroupLeavesTests
{
    private const long Abcd = 0x03E9_0000_0000_1001, Efgh = 0x03E9_0000_0000_1002, Ijkl = 0x07D1_0000_0000_1003, Mnop = 0x03E9_0000_0000_1004,
        Qrst = 0x03E9_0000_0000_1005;
    private const long P1 = 0x47FE_0000_0000_0001, P2 = 0x47FE_0000_0000_0002, F = 0x2420_0000_0000_0003;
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
    // row is read since build 113, their status row ties their entity, the name comes from what the row gave the scene),
    // before that list's own rows. The scene keeps them as members of this map (the meter), but carries their server and
    // name to no later one.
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
            Assert.Equal(new State(0x0092, StateCodes.PlayerGroupLeft, 7522, PlayerGroupKind.None, 0, ""), states[status + 1]);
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

    // The scene's group relation of these entities, as its registry has them now.
    private static PlayerGroupRelation[] Relations(SceneLiveReadModel scene, params int[] entities)
    {
        scene.Owner.Refresh();
        return [.. entities.Select(entity => scene.MetadataRegistry.TryGetPcMetadata(entity, out var player) ? player.GroupRelation : PlayerGroupRelation.Unknown)];
    }

    // The servers and names the scene would carry to the next map as your group's.
    private static (int OriginServerId, string Nickname)[] Carried(SceneLiveReadModel scene)
    {
        scene.Owner.Refresh();
        return [.. scene.MetadataRegistry.CreateContinuity().GroupProfiles.ToArray().Select(static profile => (profile.Identity.OriginServerId, profile.Identity.Nickname))];
    }

    private static bool Parse(PacketFrameParser parser, byte[] packet) =>
        parser.ParsePacketEntry(packet, new TcpConnection(1, 2, 3, 4), new PacketProcessingTimestamp(At, 0), 1);

    // The map's flags for these players in sight, as GroupLeaves.Mark sets them.
    private static bool[] LeftGroup(params int[] entities)
    {
        List<PlayerPositions.Seen> seen = [.. entities.Select(static entity => new PlayerPositions.Seen(entity, default, 0))];
        GroupLeaves.Mark(seen);
        return [.. seen.Select(static player => player.LeftGroup)];
    }

    // 0x0092: [flags 0][u64 party][u64 leader][8 bytes][count][rows][why], each row as the game lays it out (the row's server
    // 1001, the character id after the uuid, some 90 bytes after the name); extraCount: a count that says more.
    private static byte[] List(long party, byte reason, (int Entity, long Character, string Name)[] rows, int extraCount = 0)
    {
        List<byte> body = [0, .. BitConverter.GetBytes(party), .. new byte[16], (byte)(rows.Length + extraCount)];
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

    // 0x0D92, a join: [03][slot][i32 entity][u16 server][u16 server][36][uuid][u64 character][name].
    private static byte[] Join(int entity, long character, string name)
    {
        var server = BitConverter.GetBytes((ushort)(character >> 48));
        return BuildFrame(0x0d, 0x92, [0x03, 1, .. BitConverter.GetBytes(entity), .. server, .. server, 36, .. Uuid, .. BitConverter.GetBytes(character),
            (byte)name.Length, .. Encoding.ASCII.GetBytes(name)]);
    }

    // 0x0A96, a force roster row: its entity (0) at 10, [36][uuid][u64 character] at 18.
    private static byte[] Roster(long character) => BuildFrame(0x0a, 0x96, [.. new byte[18], 36, .. Uuid, .. BitConverter.GetBytes(character)]);

    // 0x2296's body: [u64 character][u64 party][u8 why].
    private static byte[] LeaveBody(long character, long party, byte last) => [.. BitConverter.GetBytes(character), .. BitConverter.GetBytes(party), last];

    // 0x1F93's and 0x2E96's: [u64 party or force][u8 why].
    private static byte[] EndBody(long group, byte last) => [.. BitConverter.GetBytes(group), last];

    // 0x1C92 or 0x2C96, a member's heartbeat: [u64 character][u32][u32 map][u32 instance], then 16 bytes (x, y, z at 24:
    // here 0, 0, 0).
    private static byte[] Position(byte opcode0, byte opcode1, long character, uint map = 0, uint instance = 0) =>
        BuildFrame(opcode0, opcode1, [.. BitConverter.GetBytes(character), 0, 0, 0, 0, .. BitConverter.GetBytes(map), .. BitConverter.GetBytes(instance), .. new byte[16]]);

    // 0x4736, a player left our sight: [varint entity][why: 1, too far][a byte].
    private static byte[] LeftSight(int entity)
    {
        var varint = new byte[5];
        Assert.True(PacketTransportCodec.TryWriteVarInt(entity, varint, out var length));
        return BuildFrame(0x47, 0x36, [.. varint[..length], 1, 0]);
    }

    // 0x1B92 or 0x2B96, a member's status: [varint entity][varint HP][varint max HP][25 bytes].
    private static byte[] Status(byte opcode0, byte opcode1, int entity)
    {
        var varint = new byte[5];
        Assert.True(PacketTransportCodec.TryWriteVarInt(entity, varint, out var length));
        return BuildFrame(opcode0, opcode1, [.. varint[..length], 100, 100, .. new byte[25]]);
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
