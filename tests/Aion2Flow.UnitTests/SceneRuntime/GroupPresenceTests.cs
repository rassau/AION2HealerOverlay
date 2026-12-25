using System.IO.Compression;
using System.Text;
using Cloris.Aion2Flow.SceneRuntime;
using Cloris.Aion2Flow.SceneRuntime.Archive;
using Cloris.Aion2Flow.SceneRuntime.Identity;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.SceneRuntime.Observation;
using Cloris.Aion2Flow.SceneRuntime.Projection;
using Cloris.Aion2Flow.SceneRuntime.Stores;

namespace Cloris.Aion2Flow.Tests.SceneRuntime;

// Whose missing HP counts (build 122, GroupPresence): yours, and your party's and force's members' (every party of a force
// again from build 124; build 123 counted only your own party of it) while they're members and on your map, in your copy
// of it; anyone else's never. The damage taken the
// recovery time goes by counts alike. Each player below misses 4,000 of their 10,000 HP and hits a mob at 1 s (a row
// needs a doing); the window runs from the first hit to the last.
public sealed class GroupPresenceTests
{
    private const int Server = 2304, OtherServer = 1001;
    private const int Abcd = 100, Efgh = 101, Ijkl = 102, Mnop = 103, Qrst = 104, AbcdAgain = 105, AbcdNextMap = 106, MnopOtherServer = 107, Boss = 300, BossAgain = 310, Mob = 400;
    private const uint Map = 1_110, OtherMap = 1_120, Copy = 4_188, OtherCopy = 4_189;
    private static readonly DateTimeOffset Started = new(2026, 12, 9, 21, 0, 0, TimeSpan.Zero);

    // Yours counts without any membership; Qrst's doesn't, though the game sends their max HP (0x008D stat 7, as for
    // everyone in sight in PvP areas): no UHS, and none of what they took counts for a recovery time.
    [Fact]
    public void A_Strangers_Missing_Hp_Counts_For_No_One_Yours_Always()
    {
        var (scene, sink, _) = CreateScene();
        Hp(sink, 0.5, Abcd, 6_000);
        Hp(sink, 0.5, Qrst, 6_000);
        Hit(sink, Mob, Abcd, 1_000, 1);
        Hit(sink, Mob, Qrst, 2_000, 1);
        Hit(sink, Qrst, Mob, 100, 1);
        Hit(sink, Abcd, Mob, 500, 11);

        var frame = scene.CreateFrame();
        Assert.Equal((40_000L, 1_000L, 1_000L), Counted(frame.Snapshot, Abcd));
        Assert.Equal((0L, 2_000L, 0L), Counted(frame.Snapshot, Qrst));
        Assert.Equal([Abcd], frame.UhsCounted.Keys);
    }

    // A member counts from their membership until they leave, and again from a rejoin: Efgh leaves at 3 s and is named a
    // member again at 7 s; Ijkl's leave names no entity, only their name (the capture didn't know them on this map); Mnop
    // leaves at 2 s and comes back by a profile row (server and name) at 8 s. Of the hits they took (1 s, 5 s, 9 s) only
    // those while they counted count. Qrst leaves and rejoins in the same moment: no flip at all.
    [Fact]
    public void A_Member_Counts_Until_They_Leave_And_From_A_Rejoin()
    {
        var (scene, sink, _) = CreateScene();
        foreach (var id in (int[])[Efgh, Ijkl, Mnop, Qrst])
            Member(sink, 0, id);
        foreach (var id in (int[])[Efgh, Ijkl, Mnop])
        {
            Hp(sink, 0.5, id, 6_000);
            Hit(sink, id, Mob, 100, 1);
            Hit(sink, Mob, id, 100, 1);
        }

        Leave(sink, 2, Mnop, "Mnop");
        Leave(sink, 3, Efgh, "Efgh");
        Leave(sink, 4, 0, "Ijkl");
        foreach (var id in (int[])[Efgh, Ijkl, Mnop])
            Hit(sink, Mob, id, 200, 5);
        Leave(sink, 6, Qrst, "Qrst");
        Member(sink, 6, Qrst);
        Member(sink, 7, Efgh);
        sink.AppendPlayerGroupProfile(Source(8_000), Server, "Mnop", PlayerGroupMembership.Party(3));
        foreach (var id in (int[])[Efgh, Ijkl, Mnop])
            Hit(sink, Mob, id, 400, 9);
        Hit(sink, Abcd, Mob, 500, 11);

        var frame = scene.CreateFrame();
        Assert.Equal((24_000L, 700L, 500L), Counted(frame.Snapshot, Efgh));
        Assert.Equal((12_000L, 700L, 100L), Counted(frame.Snapshot, Ijkl));
        Assert.Equal((16_000L, 700L, 500L), Counted(frame.Snapshot, Mnop));
        Assert.Equal(new UhsCount(false, [0, 3_000, 7_000]), frame.UhsCounted[Efgh]);
        Assert.Equal(new UhsCount(false, [0]), frame.UhsCounted[Qrst]);
    }

    // In a force every party counts in its own rows (the user's wish, 10 Dec 2026: UHS per party, build 124, as 1.0.122
    // counted them; build 123 counted only your own party of it): you and Efgh are in party 1 of the force, Ijkl in its
    // party 2, Mnop named only of your force (a status row: no number). Each counts from their row at 0.3 s alike, and a
    // party row naming Mnop at 5 s changes nothing of it; the healer values still add up only you and your party
    // (MainViewModel.InHealerGroup).
    [Fact]
    public void In_A_Force_Every_Party_Counts()
    {
        var (scene, sink, _) = CreateScene();
        sink.AppendPlayerGroupMember(Source(200), Abcd, PlayerGroupMembership.Party(1));
        sink.AppendPlayerGroupMember(Source(200), Abcd, PlayerGroupMembership.Force(0, 1, 1));
        sink.AppendPlayerGroupMember(Source(300), Efgh, PlayerGroupMembership.Party(2));
        sink.AppendPlayerGroupMember(Source(300), Efgh, PlayerGroupMembership.Force(0, 1, 2));
        sink.AppendPlayerGroupMember(Source(300), Ijkl, PlayerGroupMembership.Force(0, 2, 1));
        sink.AppendPlayerGroupMember(Source(300), Mnop, PlayerGroupMembership.Force(0, 0, 0));
        int[] players = [Efgh, Ijkl, Mnop];
        foreach (var id in players)
        {
            Hp(sink, 0.5, id, 6_000);
            Hit(sink, id, Mob, 100, 1);
            Hit(sink, Mob, id, 1_000, 2);
        }

        var before = scene.CreateFrame();
        Assert.Equal([PlayerGroupRelation.PartyMember, PlayerGroupRelation.ForceMember, PlayerGroupRelation.ForceMember], players.Select(id => Player(before, id).Item2));
        Assert.Equal([(4_000L, 1_000L, 1_000L), (4_000L, 1_000L, 1_000L), (4_000L, 1_000L, 1_000L)], players.Select(id => Counted(before.Snapshot, id)));
        Assert.Equal([Abcd, Efgh, Ijkl, Mnop], before.UhsCounted.Keys.Order());

        sink.AppendPlayerGroupMember(Source(5_000), Mnop, PlayerGroupMembership.Party(3));
        Hit(sink, Mob, Mnop, 1_000, 6);
        Hit(sink, Abcd, Mob, 500, 11);

        var frame = scene.CreateFrame();
        Assert.Equal([(40_000L, 1_000L, 1_000L), (40_000L, 1_000L, 1_000L), (40_000L, 2_000L, 2_000L)], players.Select(id => Counted(frame.Snapshot, id)));
        Assert.Equal(new UhsCount(false, [300]), frame.UhsCounted[Ijkl]);
        Assert.Equal(new UhsCount(false, [300]), frame.UhsCounted[Mnop]);
    }

    // On another map, or in another copy of yours out of your sight, a member doesn't count; back, they do again. The
    // scene's map is 1110 and you're in its copy 4188. Efgh is on another map from 3 s to 6 s; Ijkl in another copy from
    // 3 s, but in your sight from 6 s (so in yours: the copy you were last told of is out of date); Mnop's place goes to 0
    // at 3 s (between maps, or their tie moved to another entity) and never comes back.
    [Fact]
    public void A_Member_On_Another_Map_Or_Copy_Counts_Again_Once_Back()
    {
        var (scene, sink, _) = CreateScene();
        sink.SetCurrentMap(Source(100), Map);
        PlaceYou(sink, 0.2, Map, Copy);
        foreach (var id in (int[])[Efgh, Ijkl, Mnop])
        {
            Member(sink, 0.3, id);
            Place(sink, 0.4, id, Map, Copy);
            Hp(sink, 0.5, id, 6_000);
            Hit(sink, id, Mob, 100, 1);
        }

        Place(sink, 3, Efgh, OtherMap, 1);
        Place(sink, 3, Ijkl, Map, OtherCopy);
        Place(sink, 3, Mnop, 0, 0);
        Place(sink, 6, Efgh, Map, Copy);
        Place(sink, 6, Ijkl, Map, OtherCopy, inSight: true);
        Hit(sink, Abcd, Mob, 500, 11);

        Assert.Equal([28_000L, 28_000L, 8_000L], Uhs(scene.CreateFrame().Snapshot, Efgh, Ijkl, Mnop));
    }

    // A dungeon reset gives you a new copy of the same map within one scene: everyone placed is judged anew at your place.
    // Efgh's first beat from the new copy came at 4 s, a second before yours: away for that second only. Ijkl, left behind
    // in the old copy, is away from 5 s, though no beat of theirs changed.
    [Fact]
    public void Your_New_Copy_Judges_Every_Member_Anew()
    {
        var (scene, sink, _) = CreateScene();
        sink.SetCurrentMap(Source(100), Map);
        PlaceYou(sink, 0.2, Map, Copy);
        foreach (var id in (int[])[Efgh, Ijkl])
        {
            Member(sink, 0.3, id);
            Place(sink, 0.4, id, Map, Copy);
            Hp(sink, 0.5, id, 6_000);
            Hit(sink, id, Mob, 100, 1);
        }

        Place(sink, 4, Efgh, Map, OtherCopy);
        PlaceYou(sink, 5, Map, OtherCopy);
        Hit(sink, Abcd, Mob, 500, 11);

        Assert.Equal([36_000L, 16_000L], Uhs(scene.CreateFrame().Snapshot, Efgh, Ijkl));
    }

    // While the scene's map isn't known (an overlay started mid-map) no place makes anyone away: Efgh, between maps from 3 s
    // and on another map from 4 s, counts all through a scene that never learns its map. Once it comes, everyone placed is
    // judged anew: Ijkl, placed on another map before it, is away from then on; Mnop, on it, isn't.
    [Fact]
    public void Until_The_Scenes_Map_Is_Known_No_One_Is_Away()
    {
        var (unknown, sink, _) = CreateScene();
        Member(sink, 0.3, Efgh);
        Hp(sink, 0.5, Efgh, 6_000);
        Hit(sink, Efgh, Mob, 100, 1);
        Place(sink, 3, Efgh, 0, 0);
        Place(sink, 4, Efgh, OtherMap, 1);
        Hit(sink, Abcd, Mob, 500, 11);
        Assert.Equal([40_000L], Uhs(unknown.CreateFrame().Snapshot, Efgh));

        var (known, later, _) = CreateScene();
        foreach (var id in (int[])[Ijkl, Mnop])
        {
            Member(later, 0.3, id);
            Hp(later, 0.5, id, 6_000);
        }

        Place(later, 0.4, Ijkl, OtherMap, 1);
        Place(later, 0.4, Mnop, Map, Copy);
        later.SetCurrentMap(Source(700), Map);
        foreach (var id in (int[])[Ijkl, Mnop])
            Hit(later, id, Mob, 100, 1);
        Hit(later, Abcd, Mob, 500, 11);

        Assert.Equal([0L, 40_000L], Uhs(known.CreateFrame().Snapshot, Ijkl, Mnop));
    }

    // With Boss battles only each pull is a scene of its own, its time from 0 again: whoever counts at its start counts from
    // it, whatever the time before said. Efgh left 90 s into the first pull, longer than the second lasts, and doesn't count
    // in it; Mnop was on another map from 20 s to 40 s of the first and counts all through the second (its 20 s to 30 s
    // too); Ijkl stays. The second pull starts with everyone's last HP (SceneLiveReadModel.SeedPlayersHp) and lasts 30 s.
    [Fact]
    public void A_Boss_Pull_Starts_With_Who_Counts_At_Its_Start()
    {
        var (scene, sink, clock) = CreateScene(SceneKind.Boss);
        AppendBoss(sink, Boss, 2_100_002);
        AppendBoss(sink, BossAgain, 2_100_003);
        sink.SetCurrentMap(Source(100), Map);
        foreach (var id in (int[])[Efgh, Ijkl, Mnop])
        {
            Member(sink, 0.3, id);
            Hp(sink, 0.5, id, 6_000);
        }

        Hit(sink, Abcd, Boss, 1_000, 10);
        clock.Now = Started.AddSeconds(25);
        _ = scene.CreateFrame();
        Assert.Equal(BossSceneState.Frozen, scene.BossState);
        Place(sink, 30, Mnop, OtherMap, 1);
        Place(sink, 50, Mnop, Map, Copy);
        Leave(sink, 100, Efgh, "Efgh");

        Hit(sink, Abcd, BossAgain, 1_000, 200);
        foreach (var id in (int[])[Efgh, Ijkl, Mnop])
            Hit(sink, id, BossAgain, 100, 205);
        Hit(sink, Abcd, BossAgain, 1_000, 230);
        clock.Now = Started.AddSeconds(231);

        Assert.Equal(BossSceneState.Recording, scene.BossState);
        Assert.Equal([0L, 120_000L, 120_000L], Uhs(scene.CreateFrame().Snapshot, Efgh, Ijkl, Mnop));
    }

    // With Boss battles only a pull nobody fought its boss in for 10 s is paused, not over (the user's wish, 10 Dec 2026): it
    // journals on, so taken up again its UHS and damage taken have the pause in them, as All fights has. Efgh misses 4,000 HP
    // from the pull's start at 10 s; at 21.5 s, in the pause, a mob hits them for 2,000, and they're healed to full half a
    // second later; the boss is hit again at 30 s. UHS 4,000 x 11.5 s + 6,000 x 0.5 s.
    [Theory]
    [InlineData(SceneKind.Boss)]
    [InlineData(SceneKind.Standard)]
    public void A_Paused_Pull_Taken_Up_Again_Has_The_Pause_In_It(SceneKind kind)
    {
        var (scene, sink, clock) = CreateScene(kind);
        AppendBoss(sink, Boss, 2_100_002);
        Member(sink, 0.3, Efgh);
        Hp(sink, 0.5, Efgh, 6_000);
        Hit(sink, Efgh, Boss, 100, 10);
        clock.Now = Started.AddSeconds(21);
        _ = scene.CreateFrame();
        Assert.Equal(kind == SceneKind.Boss ? BossSceneState.Frozen : BossSceneState.Waiting, scene.BossState);
        Hit(sink, Mob, Efgh, 2_000, 21.5);
        Hp(sink, 21.5, Efgh, 4_000);
        Hp(sink, 22, Efgh, 10_000);
        Hit(sink, Efgh, Boss, 100, 30);
        clock.Now = Started.AddSeconds(31);

        var snapshot = scene.CreateFrame().Snapshot;

        Assert.Equal(kind == SceneKind.Boss ? BossSceneState.Recording : BossSceneState.Waiting, scene.BossState);
        Assert.Equal((49_000L, 2_000L, 2_000L), Counted(snapshot, Efgh));
    }

    // The meter's reset starts the time over too (a history entry takes the scene so far): Efgh, who left 100 s in, doesn't
    // count after it; Mnop, away from 20 s to 40 s before it, counts all through the 30 s after; Ijkl stays.
    [Fact]
    public void A_Reset_Of_The_Meter_Starts_With_Who_Counts_Then()
    {
        var (scene, sink, _) = CreateScene();
        sink.SetCurrentMap(Source(100), Map);
        foreach (var id in (int[])[Efgh, Ijkl, Mnop])
            Member(sink, 0.3, id);
        Place(sink, 20, Mnop, OtherMap, 1);
        Place(sink, 40, Mnop, Map, Copy);
        Leave(sink, 100, Efgh, "Efgh");

        scene.ArchiveAndReset(() => Started.AddSeconds(200));
        foreach (var id in (int[])[Efgh, Ijkl, Mnop])
        {
            Hp(sink, 201, id, 6_000);
            Hit(sink, id, Mob, 100, 202);
        }

        Hit(sink, Abcd, Mob, 500, 232);

        Assert.Equal([0L, 120_000L, 120_000L], Uhs(scene.CreateFrame().Snapshot, Efgh, Ijkl, Mnop));
    }

    // You, back on the same map with a new id after a re-log: the meter counts both ids as your row (build 121), and the
    // first one's missing HP is yours, though the game names it you no more: 4,000 HP for the 60 s up to the new id's first
    // doing.
    [Fact]
    public void Your_Earlier_Id_In_Your_Row_Counts_As_You()
    {
        var (scene, sink, _) = CreateScene();
        Hp(sink, 0.5, Abcd, 6_000);
        Hit(sink, Abcd, Mob, 1_000, 1);
        sink.AppendNickname(Source(60_000), AbcdAgain, "Abcd", characterClass: CharacterClass.Cleric, isLocalPlayer: true, originServerId: Server);
        Hp(sink, 60.5, AbcdAgain, 10_000);
        Hit(sink, AbcdAgain, Mob, 1_000, 61);
        Hit(sink, AbcdAgain, Mob, 1_000, 200);

        var frame = scene.CreateFrame();
        Assert.False(frame.Snapshot.Combatants.ContainsKey(Abcd));
        Assert.Equal([240_000L], Uhs(frame.Snapshot, AbcdAgain));
        Assert.Equal((UhsCount.Always, UhsCount.Always), (frame.UhsCounted[Abcd], frame.UhsCounted[AbcdAgain]));
    }

    // Your id stays yours to the map's end though the registry takes another for you: a group list row (0x0092) naming
    // your character on the next map's id shortly before the map change (two battlefield recordings) makes that id you,
    // and your real one, Abcd, keeps its UHS and counted damage taken in the meter's last seconds and in the history entry
    // the map change makes: 4,000 HP missing from the first hit to the last (1 s to 11 s), 1,000 taken at 2 s.
    [Fact]
    public void Your_Id_Stays_Yours_When_A_Group_Row_Names_You_On_The_Next_Maps_Id()
    {
        var (scene, sink, _) = CreateScene();
        sink.SetCurrentMap(Source(100), Map);
        Hp(sink, 0.5, Abcd, 6_000);
        Hit(sink, Abcd, Mob, 1_000, 1);
        Hit(sink, Mob, Abcd, 1_000, 2);
        Hit(sink, Abcd, Mob, 1_000, 11);
        sink.AppendNickname(Source(11_500, 0x0092), AbcdNextMap, "Abcd", originServerId: Server);

        var frame = scene.CreateFrame();
        Assert.Equal(AbcdNextMap, frame.MetadataRegistry!.LocalPlayerEntityId);
        Assert.Equal((40_000L, 1_000L, 1_000L), Counted(frame.Snapshot, Abcd));
        Assert.Equal((UhsCount.Always, UhsCount.Always), (frame.UhsCounted[Abcd], frame.UhsCounted[AbcdNextMap]));

        sink.SetCurrentMap(Source(12_000), OtherMap);
        Assert.True(scene.TryDequeueMapTransition(out var mapStart));
        Assert.Null(mapStart);
        Assert.True(scene.TryDequeueMapTransition(out var archive));
        Assert.Equal((40_000L, 1_000L, 1_000L), Counted(archive!.Snapshot, Abcd));
        Assert.Equal((UhsCount.Always, UhsCount.Always), (archive.UhsCounted![Abcd], archive.UhsCounted[AbcdNextMap]));
    }

    // After a re-log on the same map your earlier id is yours while the new one has done nothing yet (the meter merges an
    // id into your row only once it did something): Abcd, no longer named you from 20 s, keeps its 4,000 missing HP from
    // 1 s to 11 s and the 1,000 it took.
    [Fact]
    public void Your_Earlier_Id_Counts_As_You_Before_Your_New_One_Does_Anything()
    {
        var (scene, sink, _) = CreateScene();
        Hp(sink, 0.5, Abcd, 6_000);
        Hit(sink, Abcd, Mob, 1_000, 1);
        Hit(sink, Mob, Abcd, 1_000, 2);
        Hit(sink, Abcd, Mob, 1_000, 11);
        sink.AppendNickname(Source(20_000), AbcdAgain, "Abcd", characterClass: CharacterClass.Cleric, isLocalPlayer: true, originServerId: Server);

        var frame = scene.CreateFrame();
        Assert.Equal((40_000L, 1_000L, 1_000L), Counted(frame.Snapshot, Abcd));
        Assert.Equal((UhsCount.Always, UhsCount.Always), (frame.UhsCounted[Abcd], frame.UhsCounted[AbcdAgain]));
    }

    // Your id from the map before, carried to the next one (no claim for that map's id came before the change), is not
    // yours on that map once a packet names someone else on it: another player's spawn syncs it in, then Qrst spawns on
    // it, after the map's 0x3336 named you on a new id or before it (the registry then has no one as you until the 0x3336,
    // and the id isn't yours from Qrst's name on); their missing HP and what they take count for no one.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void An_Id_Carried_From_The_Map_Before_Stops_Being_Yours_Once_Another_Player_Has_It(bool namedBeforeThe3336)
    {
        var (scene, sink, _) = CreateScene();
        sink.SetCurrentMap(Source(100), Map);
        Hit(sink, Abcd, Mob, 1_000, 0.5);
        sink.SetCurrentMap(Source(1_000), OtherMap);
        sink.AppendNickname(Source(1_100), Efgh, "Efgh", characterClass: CharacterClass.Gladiator, originServerId: Server);
        if (!namedBeforeThe3336)
            sink.AppendNickname(Source(1_200, 0x3336), AbcdNextMap, "Abcd", isLocalPlayer: true, originServerId: Server);
        sink.AppendNickname(Source(1_300), Abcd, "Qrst", characterClass: CharacterClass.Gladiator, originServerId: Server);
        if (namedBeforeThe3336)
        {
            var between = scene.CreateFrame();
            Assert.Equal((0, false), (between.MetadataRegistry!.LocalPlayerEntityId, between.UhsCounted.ContainsKey(Abcd)));
            sink.AppendNickname(Source(1_400, 0x3336), AbcdNextMap, "Abcd", isLocalPlayer: true, originServerId: Server);
        }

        Hp(sink, 1.5, Abcd, 6_000);
        Hit(sink, Abcd, Mob, 100, 2);
        Hit(sink, Mob, Abcd, 1_000, 3);
        Hit(sink, Abcd, Mob, 100, 12);

        var frame = scene.CreateFrame();
        Assert.Equal(OtherMap, frame.Snapshot.MapId);
        Assert.Equal(AbcdNextMap, frame.MetadataRegistry!.LocalPlayerEntityId);
        Assert.Equal((0L, 1_000L, 0L), Counted(frame.Snapshot, Abcd));
        Assert.False(frame.UhsCounted.ContainsKey(Abcd));
    }

    // In your party the id from the map before, carried over, has your own list row's membership, and the map's 0x3336
    // naming you on a new id makes it a member's (your earlier id, as after a re-log). Qrst, named on it next, takes none
    // of it over: what they miss and take counts for no one, they're of no group of yours, and on the next map they're no
    // member either (no server and name of theirs went on as a member's). Whether another player's spawn came first or the
    // 0x3336 was the map's first identity entry. The id counted as your party's from the 0x3336 to Qrst's name (0.2 s to
    // 0.3 s of the map), when no HP of theirs had come.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_Player_On_Your_Id_From_The_Map_Before_Is_No_Member_Of_Your_Party(bool spawnBeforeThe3336)
    {
        var (scene, sink, _) = CreateScene();
        sink.SetCurrentMap(Source(100), Map);
        Member(sink, 0.2, Abcd);
        Hit(sink, Abcd, Mob, 1_000, 0.5);
        sink.SetCurrentMap(Source(1_000), OtherMap);
        if (spawnBeforeThe3336)
            sink.AppendNickname(Source(1_100), Efgh, "Efgh", characterClass: CharacterClass.Gladiator, originServerId: Server);
        sink.AppendNickname(Source(1_200, 0x3336), AbcdNextMap, "Abcd", isLocalPlayer: true, originServerId: Server);
        sink.AppendNickname(Source(1_300), Abcd, "Qrst", characterClass: CharacterClass.Gladiator, originServerId: Server);
        Hp(sink, 1.5, Abcd, 6_000);
        Hit(sink, Abcd, Mob, 100, 2);
        Hit(sink, Mob, Abcd, 1_000, 3);
        Hit(sink, Abcd, Mob, 100, 12);

        var frame = scene.CreateFrame();
        Assert.Equal(OtherMap, frame.Snapshot.MapId);
        Assert.Equal((0L, 1_000L, 0L), Counted(frame.Snapshot, Abcd));
        Assert.Equal(new UhsCount(false, [200, 300]), frame.UhsCounted[Abcd]);
        Assert.Equal(("Qrst", PlayerGroupRelation.Unknown), Player(frame, Abcd));

        sink.SetCurrentMap(Source(13_000), Map);
        sink.AppendNickname(Source(13_100), Qrst, "Qrst", characterClass: CharacterClass.Gladiator, originServerId: Server);
        frame = scene.CreateFrame();
        Assert.Equal(Map, frame.Snapshot.MapId);
        Assert.Equal(("Qrst", PlayerGroupRelation.Unknown), Player(frame, Qrst));
        Assert.False(frame.UhsCounted.ContainsKey(Qrst));
    }

    // A switch to another character on the same map (no new scene: the map stays) keeps the earlier one's id yours to the
    // map's end, also when it was known by its id alone at first (an overlay started mid-map) and named later (their kill
    // message, 0x048D): Abcd keeps the 4,000 HP they missed from 1 s to 11 s and the 1,000 they took at 2 s, though the
    // 0x3336 names Mnop of another server as you from 20 s.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_Switch_To_Another_Character_On_One_Map_Keeps_The_Earlier_Ones_Id_Yours(bool knownByIdFirst)
    {
        var scene = new SceneLiveReadModel(Started, new ManualTimeProvider(Started));
        var sink = SceneSinkFactory.CreateForLive(scene)();
        if (knownByIdFirst)
            sink.AppendNickname(Source(5, 0x4A36), Abcd, string.Empty, isLocalPlayer: true);
        sink.AppendNickname(Source(10, knownByIdFirst ? (ushort)0x048D : (ushort)0x3336), Abcd, "Abcd", characterClass: CharacterClass.Cleric,
            isLocalPlayer: !knownByIdFirst, originServerId: Server);
        Hp(sink, 0.5, Abcd, 6_000);
        Hit(sink, Abcd, Mob, 1_000, 1);
        Hit(sink, Mob, Abcd, 1_000, 2);
        Hit(sink, Abcd, Mob, 1_000, 11);
        sink.AppendNickname(Source(20_000, 0x3336), MnopOtherServer, "Mnop", isLocalPlayer: true, originServerId: OtherServer);

        var frame = scene.CreateFrame();
        Assert.Equal(MnopOtherServer, frame.MetadataRegistry!.LocalPlayerEntityId);
        Assert.Equal((40_000L, 1_000L, 1_000L), Counted(frame.Snapshot, Abcd));
        Assert.Equal(UhsCount.Always, frame.UhsCounted[Abcd]);
    }

    // The recovery time's damage taken is what one took while their missing HP counted: Ijkl joins at 5 s and brings none of
    // the 1,000 they took at 1 s; Efgh leaves at 5 s and stays in sight, and the 2,000 they take at 8 s adds none.
    [Fact]
    public void The_Recovery_Time_Takes_Only_The_Damage_Taken_While_They_Count()
    {
        var (scene, sink, _) = CreateScene();
        Member(sink, 0.3, Efgh);
        foreach (var id in (int[])[Efgh, Ijkl])
        {
            Hp(sink, 0.5, id, 6_000);
            Hit(sink, id, Mob, 100, 1);
            Hit(sink, Mob, id, 1_000, 1);
        }

        Member(sink, 5, Ijkl);
        Leave(sink, 5, Efgh, "Efgh");
        Hit(sink, Mob, Ijkl, 2_000, 6);
        Hit(sink, Mob, Efgh, 2_000, 8);
        Hit(sink, Abcd, Mob, 500, 11);

        var frame = scene.CreateFrame();
        Assert.Equal((24_000L, 3_000L, 2_000L), Counted(frame.Snapshot, Ijkl));
        Assert.Equal((16_000L, 3_000L, 1_000L), Counted(frame.Snapshot, Efgh));
    }

    // The damage taken while counted is kept from one build of the meter to the next and read on from where the last one
    // stood, all of it again when who counts changes, the same as counted at once: Efgh, a member to 3 s and again from
    // 5 s, takes 1,000 at 2 s and 2,000 at 4 s before the first build, 4,000 at 6 s before the second; Ijkl, who took 1,000
    // at 2 s outside your group, joins at 7 s and takes 2,000 at 8 s before the third.
    [Fact]
    public void The_Damage_Taken_While_Counted_Is_Read_On_From_Build_To_Build()
    {
        var (scene, sink, _) = CreateScene();
        Member(sink, 0.3, Efgh);
        foreach (var id in (int[])[Efgh, Ijkl])
        {
            Hit(sink, id, Mob, 100, 1);
            Hit(sink, Mob, id, 1_000, 2);
        }

        Leave(sink, 3, Efgh, "Efgh");
        Hit(sink, Mob, Efgh, 2_000, 4);
        Member(sink, 5, Efgh);
        Assert.Equal((0L, 3_000L, 1_000L), Counted(scene.CreateFrame().Snapshot, Efgh));

        Hit(sink, Mob, Efgh, 4_000, 6);
        Assert.Equal((0L, 7_000L, 5_000L), Counted(scene.CreateFrame().Snapshot, Efgh));

        Member(sink, 7, Ijkl);
        Hit(sink, Mob, Ijkl, 2_000, 8);
        var frame = scene.CreateFrame();
        Assert.Equal((0L, 7_000L, 5_000L), Counted(frame.Snapshot, Efgh));
        Assert.Equal((0L, 3_000L, 2_000L), Counted(frame.Snapshot, Ijkl));
    }

    // Where you and your group's members are is kept while a boss scene waits for a pull, and the pull starts with it:
    // Efgh, in another copy than yours since 3 s, doesn't count in it; Ijkl, in yours, does, for its 10 s.
    [Fact]
    public void Places_Told_While_A_Boss_Scene_Waits_Count_In_The_Next_Pull()
    {
        var (scene, sink, clock) = CreateScene(SceneKind.Boss);
        AppendBoss(sink, Boss, 2_100_002);
        sink.SetCurrentMap(Source(100), Map);
        PlaceYou(sink, 0.2, Map, Copy);
        foreach (var id in (int[])[Efgh, Ijkl])
        {
            Member(sink, 0.3, id);
            Hp(sink, 0.5, id, 6_000);
        }

        Place(sink, 3, Efgh, Map, OtherCopy);
        Place(sink, 3, Ijkl, Map, Copy);
        Hit(sink, Abcd, Boss, 1_000, 10);
        foreach (var id in (int[])[Efgh, Ijkl])
            Hit(sink, id, Boss, 100, 12);
        Hit(sink, Abcd, Boss, 1_000, 20);
        clock.Now = Started.AddSeconds(21);

        Assert.Equal([0L, 40_000L], Uhs(scene.CreateFrame().Snapshot, Efgh, Ijkl));
    }

    // A boss fight's rows count as the scene's (All fights): you and Efgh, of your party, miss 4,000 HP through the pull
    // (1 s to 11 s) and took 1,000 each at 2 s; Qrst, whose max HP the game sends (0x008D) though they're of no group of
    // yours, has neither. Ijkl's membership, from a row of 0.3 s that reaches the journal only after the kill, makes the
    // pull that's over count them too: it's worked out anew.
    [Fact]
    public void A_Boss_Fights_Rows_Count_As_The_Scene_Also_Once_It_Is_Over()
    {
        var (scene, sink, _) = CreateScene();
        AppendBoss(sink, Boss, 2_100_002);
        Member(sink, 0.3, Efgh);
        foreach (var id in (int[])[Abcd, Efgh, Ijkl, Qrst])
        {
            Hp(sink, 0.5, id, 6_000);
            Hit(sink, id, Boss, 100, 1);
            Hit(sink, Boss, id, 1_000, 2);
        }

        Hit(sink, Abcd, Boss, 100, 11);
        sink.AppendNpcHp(Source(12_000), Boss, 0, 100_000);

        var fight = Assert.Single(scene.CreateFrame().BossFights);
        Assert.Equal(BossFightOutcome.Killed, fight.Outcome);
        Assert.Equal([(40_000L, 1_000L, 1_000L), (40_000L, 1_000L, 1_000L), (0L, 1_000L, 0L), (0L, 1_000L, 0L)],
            ((int[])[Abcd, Efgh, Ijkl, Qrst]).Select(id => Counted(fight.Snapshot, id)));

        Member(sink, 0.3, Ijkl);
        Assert.Equal((40_000L, 1_000L, 1_000L), Counted(Assert.Single(scene.CreateFrame().BossFights).Snapshot, Ijkl));
    }

    // A history entry keeps who counted when, and its file gives it back in the same order, with the damage taken while it
    // counted beside the meter's other columns: Efgh counted from their membership at 0.3 s to their leave at 3 s, so of
    // what they took (1,000 at 2 s, 2,000 at 4 s) only the first hit. One where no one counted (no one named you yet, a
    // stranger alone) keeps {} and gets it back empty. A file saved before build 122 has none: its fight graphs count
    // everyone's missing HP and all they took, as its meter did (Qrst's 4,000 missing for the 10 s, over 1,000 taken).
    [Fact]
    public async Task A_History_File_Keeps_Who_Counted_When()
    {
        var token = TestContext.Current.CancellationToken;
        var (scene, sink, _) = CreateScene();
        Member(sink, 0.3, Efgh);
        foreach (var id in (int[])[Efgh, Qrst])
        {
            Hp(sink, 0.5, id, 6_000);
            Hit(sink, id, Mob, 100, 1);
            Hit(sink, Mob, id, 1_000, 2);
        }

        Leave(sink, 3, Efgh, "Efgh");
        Hit(sink, Mob, Efgh, 2_000, 4);
        Hit(sink, Abcd, Mob, 500, 11);

        var saved = await Read(await Write(scene.CreateArchivePayload(), token), token);
        Assert.Equal([(Efgh, new UhsCount(false, [300, 3_000])), (Abcd, UhsCount.Always)], saved.UhsCounted!.Select(static pair => (pair.Key, pair.Value)));
        Assert.Equal((false, 3_000L, 1_000L), (saved.SavedBeforeUhsRule, saved.Snapshot.Combatants[Efgh].DamageTakenAmount, saved.Snapshot.Combatants[Efgh].CountedDamageTakenAmount));

        var nobody = new SceneLiveReadModel(Started, new ManualTimeProvider(Started));
        var stranger = SceneSinkFactory.CreateForLive(nobody)();
        Hp(stranger, 0.5, Qrst, 6_000);
        Hit(stranger, Qrst, Mob, 100, 1);
        Hit(stranger, Mob, Qrst, 1_000, 2);
        Hit(stranger, Qrst, Mob, 100, 11);
        var json = Gunzip(await Write(nobody.CreateArchivePayload(), token));
        Assert.Contains(",\"UhsCounted\":{},", json, StringComparison.Ordinal);
        var empty = await Read(Gzip(json), token);
        Assert.Equal((false, 0), (empty.SavedBeforeUhsRule, empty.UhsCounted!.Count));
        var older = await Read(Gzip(json.Replace(",\"UhsCounted\":{}", string.Empty, StringComparison.Ordinal)), token);
        Assert.True(older.SavedBeforeUhsRule);
        Assert.Null(older.UhsCounted);

        Assert.Equal((0d, double.NaN), Graphs(empty));
        Assert.Equal((40_000d, 40d), Graphs(older));

        // Qrst's UHS in the 10 s from the first hit to the last, and their recovery time at the end, as the graphs have them.
        static (double Uhs, double RecoveryTime) Graphs(SceneArchivePayload payload)
        {
            var timeline = FightTimeline.Build(1_000, 11_000, 0, [Qrst], id => payload.CreateMetricEventsWithin(id, 1_000, 11_000), payload.TimelineSegment,
                payload.UhsCounted, cancellationToken: TestContext.Current.CancellationToken);
            return (timeline.Values[Qrst][(int)FightMetric.UnhealedHealth].Sum(), timeline.Values[Qrst][(int)FightMetric.RecoveryTime][^1]);
        }
    }

    // Where a count counts within a range, by its flips (each from its moment on).
    [Fact]
    public void The_Stretches_Of_A_Count_Follow_Its_Flips()
    {
        var count = new UhsCount(false, [1_000, 3_000, 5_000]);

        Assert.Equal([(1_000L, 3_000L), (5_000L, 8_000L)], count.Stretches(0, 8_000));
        Assert.Equal([(2_000L, 3_000L)], count.Stretches(2_000, 4_000));
        Assert.Empty(count.Stretches(3_000, 5_000));
        Assert.Empty(count.Stretches(4_000, 4_000));
        Assert.Equal((false, true, false, true), (count.Counts(999), count.Counts(1_000), count.Counts(4_999), count.Counts(5_000)));
        Assert.Equal([(0L, 8_000L)], UhsCount.Always.Stretches(0, 8_000));
        Assert.Empty(UhsCount.Never.Stretches(0, 8_000));
        Assert.Equal(new UhsCount(false, [1_000, 3_000, 5_000]), count);
    }

    private static long[] Uhs(SceneCombatSnapshot snapshot, params int[] ids) =>
        [.. ids.Select(id => snapshot.Combatants[id].UnhealedHealthSeconds)];

    private static (long Uhs, long Taken, long Counted) Counted(SceneCombatSnapshot snapshot, int id)
    {
        var metrics = snapshot.Combatants[id];
        return (metrics.UnhealedHealthSeconds, metrics.DamageTakenAmount, metrics.CountedDamageTakenAmount);
    }

    // The name and group relation the scene's registry has for an id.
    private static (string, PlayerGroupRelation) Player(SceneReadModelFrame frame, int id) =>
        frame.MetadataRegistry!.TryGetPcMetadata(id, out var player) ? (player.Nickname, player.GroupRelation) : default;

    // You (Abcd) and four other players of your server, none of your group yet; All fights, or the kind asked for.
    private static (SceneLiveReadModel Scene, IRuntimeObservationSink Sink, ManualTimeProvider Clock) CreateScene(SceneKind kind = SceneKind.Standard)
    {
        // The real game data: with the made-up ones of a test before, the mob's attack is a Gladiator's and the mob a player.
        CombatResourceRegistry.LoadSkillMap("en-US");
        var clock = new ManualTimeProvider(Started);
        var scene = new SceneLiveReadModel(Started, clock);
        if (kind != SceneKind.Standard)
            scene.ChangeKind(kind, Started, archiveCurrent: false);
        var sink = SceneSinkFactory.CreateForLive(scene)();
        sink.AppendNickname(Source(10), Abcd, "Abcd", characterClass: CharacterClass.Cleric, isLocalPlayer: true, originServerId: Server);
        foreach (var (id, name) in new[] { (Efgh, "Efgh"), (Ijkl, "Ijkl"), (Mnop, "Mnop"), (Qrst, "Qrst") })
            sink.AppendNickname(Source(10), id, name, characterClass: CharacterClass.Gladiator, originServerId: Server);
        return (scene, sink, clock);
    }

    private static void AppendBoss(IRuntimeObservationSink sink, int id, int npcCode)
    {
        sink.AppendNpcCode(Source(20), id, npcCode);
        sink.AppendNpcKind(Source(20), id, NpcKind.Boss);
        sink.AppendNpcHp(Source(30), id, 99_000, 100_000);
    }

    private static void Member(IRuntimeObservationSink sink, double atSeconds, int id) =>
        sink.AppendPlayerGroupMember(Source(Milliseconds(atSeconds)), id, PlayerGroupMembership.Party((byte)(id - Abcd)));

    private static void Leave(IRuntimeObservationSink sink, double atSeconds, int id, string name) =>
        sink.AppendPlayerGroupLeft(Source(Milliseconds(atSeconds)), id, name);

    private static void Place(IRuntimeObservationSink sink, double atSeconds, int id, uint map, uint copy, bool inSight = false) =>
        sink.AppendMemberPlace(Source(Milliseconds(atSeconds)), id, map, copy, inSight);

    private static void PlaceYou(IRuntimeObservationSink sink, double atSeconds, uint map, uint copy) =>
        sink.AppendOwnPlace(Source(Milliseconds(atSeconds)), Abcd, map, copy);

    // A direct HP update (0x008D) with the max HP, as the game sends for anyone in sight.
    private static void Hp(IRuntimeObservationSink sink, double atSeconds, int id, long hp) =>
        sink.AppendNpcHp(Source(Milliseconds(atSeconds), 0x008D), id, hp, 10_000);

    private static void Hit(IRuntimeObservationSink sink, int sourceId, int targetId, long damage, double atSeconds)
    {
        var observation = new CombatWireObservation { SkillCode = 11_000_010, Damage = damage, HitCount = 1, AttemptCount = 1 };
        sink.AppendCombatWireObservation(Source(Milliseconds(atSeconds)), sourceId, targetId, in observation);
    }

    private static long Milliseconds(double seconds) => (long)Math.Round(seconds * 1000);

    private static async Task<byte[]> Write(SceneArchivePayload payload, CancellationToken token)
    {
        using var file = new MemoryStream();
        await SceneArchiveFile.WriteAsync(file, [new ArchivedEncounterRecord { ScenePayload = payload }], token);
        return file.ToArray();
    }

    private static async Task<SceneArchivePayload> Read(byte[] file, CancellationToken token) =>
        Assert.Single(await SceneArchiveFile.ReadAsync(new MemoryStream(file), token)).ScenePayload;

    private static string Gunzip(byte[] file)
    {
        using var reader = new StreamReader(new GZipStream(new MemoryStream(file), CompressionMode.Decompress), Encoding.UTF8);
        return reader.ReadToEnd();
    }

    private static byte[] Gzip(string json)
    {
        using var file = new MemoryStream();
        using (var gzip = new GZipStream(file, CompressionLevel.Fastest, leaveOpen: true))
            gzip.Write(Encoding.UTF8.GetBytes(json));
        return file.ToArray();
    }

    private static PacketObservationSource Source(long offsetMilliseconds, ushort opcode = 0) =>
        new(Started.ToUnixTimeMilliseconds() + offsetMilliseconds, 0, opcode, 0, offsetMilliseconds, default);

    private sealed class ManualTimeProvider(DateTimeOffset now) : TestTimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
