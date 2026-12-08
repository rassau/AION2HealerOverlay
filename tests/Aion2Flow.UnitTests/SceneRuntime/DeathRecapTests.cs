using Cloris.Aion2Flow.Protocol.Combat;
using Cloris.Aion2Flow.SceneRuntime;
using Cloris.Aion2Flow.SceneRuntime.Combat;
using Cloris.Aion2Flow.SceneRuntime.Identity;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.SceneRuntime.Observation;
using Cloris.Aion2Flow.SceneRuntime.Projection;
using Cloris.Aion2Flow.SceneRuntime.Stores;

namespace Cloris.Aion2Flow.Tests.SceneRuntime;

// The PvP death recap (DeathRecapTracker): who took the player's HP since it was last full, at most the last minute, or in
// the last seconds asked for, never from before they last came back. The tracker's own tests feed it entries in journal
// order (ordinal, ms from the scene's start); the scene's go through the journal and DomainEventApplier, Abcd the player.
// Skill codes here are base skills, so the game data's grouping (loaded or not) leaves them as they are.
public sealed class DeathRecapTests
{
    private const int Abcd = 100, Efgh = 101, Ijkl = 102, Mnop = 103, Spirit = 500, Ward = 501, Wisp = 502, Mob = 400, Stranger = 600;
    private const int Tempest = 14_340_000, GaleArrow = 14_100_000, IceChain = 15_090_000, Attack = 1_220_000;
    private static readonly DateTimeOffset Started = new(2026, 12, 1, 23, 0, 0, TimeSpan.Zero);
    private static readonly long StartedMs = Started.ToUnixTimeMilliseconds();

    // The killing batch's hits come before its 0 HP update: the first takes what HP was left, the second nothing (no
    // player of 0 damage is listed), and the hit after the death doesn't count.
    [Fact]
    public void The_Killing_Blow_Counts_Only_The_Hp_Left_And_Nothing_Counts_After_The_Death()
    {
        var tracker = new DeathRecapTracker();
        tracker.ObserveHp(1_000, 1_000, 1, 0);
        tracker.ObserveHit(Efgh, Tempest, 600, 2, 1_000);
        tracker.ObserveHp(400, 1_000, 3, 1_000);
        tracker.ObserveHit(Efgh, GaleArrow, 900, 4, 2_000);
        tracker.ObserveHit(Ijkl, IceChain, 300, 5, 2_000);
        tracker.ObserveHp(0, 1_000, 6, 2_000);
        tracker.ObserveHit(Ijkl, IceChain, 500, 7, 2_050);
        tracker.Resolve();

        var recap = Read(tracker)!;

        Assert.Equal((1_000L, 1_000L), (recap.TotalDamage, recap.MaxHp));
        var efgh = Assert.Single(recap.Players);
        Assert.Equal(Efgh, efgh.EntityId);
        Assert.Equal([new DeathRecapSkill(Tempest, 600, 1, 1_000), new DeathRecapSkill(GaleArrow, 400, 1, 2_000)], efgh.Skills);
    }

    // Healed back to full, what came before doesn't count: the window starts at the last full HP update.
    [Fact]
    public void The_Window_Starts_At_The_Last_Full_Hp()
    {
        var tracker = new DeathRecapTracker();
        tracker.ObserveHp(1_000, 1_000, 1, 0);
        tracker.ObserveHit(Efgh, Tempest, 300, 2, 1_000);
        tracker.ObserveHp(700, 1_000, 3, 1_000);
        tracker.ObserveHp(1_000, 1_000, 4, 2_000);
        tracker.ObserveHit(Ijkl, IceChain, 400, 5, 3_000);
        tracker.ObserveHp(600, 1_000, 6, 3_000);
        tracker.ObserveHit(Ijkl, IceChain, 600, 7, 4_000);
        tracker.ObserveHp(0, 1_000, 8, 4_000);
        tracker.Resolve();

        var recap = Read(tracker)!;

        Assert.Equal((2_000L, 1_000L), (recap.WindowStartMilliseconds, recap.TotalDamage));
        Assert.Equal(Ijkl, Assert.Single(recap.Players).EntityId);
    }

    // Never full again for longer: the window reaches a minute back from the death.
    [Fact]
    public void The_Window_Reaches_A_Minute_Back_At_Most()
    {
        var tracker = new DeathRecapTracker();
        tracker.ObserveHp(1_000, 1_000, 1, 0);
        tracker.ObserveHit(Efgh, Tempest, 100, 2, 10_000);
        tracker.ObserveHp(900, 1_000, 3, 10_000);
        tracker.ObserveHit(Ijkl, IceChain, 900, 4, 75_000);
        tracker.ObserveHp(0, 1_000, 5, 75_000);
        tracker.Resolve();

        var recap = Read(tracker)!;

        Assert.Equal((15_000L, 900L), (recap.WindowStartMilliseconds, recap.TotalDamage));
        Assert.Equal(Ijkl, Assert.Single(recap.Players).EntityId);
    }

    // A debuff counts when it was on the player at some time in the window: one put on before a heal to full that was still
    // on (by its duration, or no result yet) does, one whose result came before the heal doesn't, nor one from before the
    // last respawn (the death ended it), and one put on in the window always does.
    [Fact]
    public void A_Debuff_Counts_When_It_Was_On_The_Player_In_The_Window()
    {
        var tracker = new DeathRecapTracker();
        tracker.ObserveHp(1_000, 1_000, 1, 0);
        tracker.ObserveHit(Efgh, Tempest, 1_000, 2, 1_000);
        tracker.ObserveHp(0, 1_000, 3, 1_000);
        tracker.ObserveDebuff(Efgh, IceChain, 150_900_001, 1, 60_000, 4, 1_000, instance: 7);
        tracker.ObserveHp(1_000, 1_000, 5, 5_000);
        tracker.ObserveDebuff(Efgh, Tempest, 143_400_001, 1, 6_000, 6, 10_000, instance: 8);
        tracker.ObserveDebuff(Efgh, GaleArrow, 141_000_001, 2, 6_000, 7, 11_000, instance: 9);
        tracker.ObserveDebuffEnd(9, 8, 12_000);
        tracker.ObserveHit(Ijkl, IceChain, 500, 9, 12_500);
        tracker.ObserveHp(500, 1_000, 10, 12_500);
        tracker.ObserveHp(1_000, 1_000, 11, 13_000);
        tracker.ObserveDebuff(Ijkl, IceChain, 150_900_002, 3, 0, 12, 14_000, instance: 10);
        tracker.ObserveHit(Efgh, Tempest, 600, 13, 14_500);
        tracker.ObserveHit(Ijkl, IceChain, 400, 14, 15_000);
        tracker.ObserveHp(0, 1_000, 15, 15_000);
        tracker.Resolve();

        var recap = Read(tracker)!;

        Assert.Equal(13_000L, recap.WindowStartMilliseconds);
        var efgh = recap.Players.Single(player => player.EntityId == Efgh);
        Assert.Equal([new DeathRecapDebuff(Tempest, 143_400_001, 1, 6_000, 10_000, 1)], efgh.Debuffs);
        var ijkl = recap.Players.Single(player => player.EntityId == Ijkl);
        Assert.Equal([new DeathRecapDebuff(IceChain, 150_900_002, 3, 0, 14_000, 1)], ijkl.Debuffs);
    }

    // At 0 when first seen with nothing before it is no death (build 120): a boss pull started while the player lay dead
    // begins with their 0 (SceneLiveReadModel.SeedPlayersHp), which mustn't replace the recap shown by an empty one. The
    // next 0 after a revive is the death, and so is a first 0 after hits: a burst whose one HP update is the 0 (a new
    // scene's first of the player's, after a reset or a map change).
    [Fact]
    public void First_Seen_At_0_Is_No_Death()
    {
        var tracker = new DeathRecapTracker();
        tracker.ObserveHp(0, 1_000, 1, 0);
        tracker.ObserveHp(0, 1_000, 2, 500);
        tracker.Resolve();
        Assert.Null(Read(tracker));

        tracker.ObserveHp(1_000, 1_000, 3, 5_000);
        tracker.ObserveHit(Efgh, Tempest, 1_000, 4, 6_000);
        tracker.ObserveHp(0, 1_000, 5, 6_000);
        tracker.Resolve();
        var recap = Read(tracker)!;

        Assert.Equal((1L, 6_000L, 1_000L), (recap.Sequence, recap.DiedAtMilliseconds, recap.TotalDamage));

        var burst = new DeathRecapTracker();
        burst.ObserveHit(Efgh, Tempest, 700, 1, 1_000);
        burst.ObserveHit(Ijkl, IceChain, 500, 2, 1_000);
        burst.ObserveHp(0, 1_000, 3, 1_000);
        burst.Resolve();
        var first = Read(burst)!;

        Assert.Equal((1L, 1_000L, 1_200L), (first.Sequence, first.DiedAtMilliseconds, first.TotalDamage));
        Assert.Equal([Efgh, Ijkl], first.Players.Select(static player => player.EntityId));
    }

    // Back from a death at less than full HP: the next death's window starts there, the first death gets its respawn, and
    // each death its number. No max HP known: the most HP seen stands in for it.
    [Fact]
    public void After_A_Respawn_The_Next_Death_Counts_From_It()
    {
        var tracker = new DeathRecapTracker();
        tracker.ObserveHp(1_000, null, 1, 0);
        tracker.ObserveHit(Efgh, Tempest, 1_000, 2, 10_000);
        tracker.ObserveHp(0, null, 3, 10_000);
        tracker.Resolve();
        var first = Read(tracker)!;
        tracker.ObserveHp(400, null, 4, 14_000);
        tracker.Resolve();

        Assert.Equal((1L, 10_000L, (long?)14_000), (first.Sequence, first.DiedAtMilliseconds, Read(tracker)!.RespawnedAtMilliseconds));

        tracker.ObserveHit(Ijkl, IceChain, 400, 5, 20_000);
        tracker.ObserveHp(0, null, 6, 20_000);
        tracker.Resolve();
        var second = Read(tracker)!;

        Assert.Equal((2L, 14_000L, (long?)null, 1_000L), (second.Sequence, second.WindowStartMilliseconds, second.RespawnedAtMilliseconds, second.MaxHp));
        Assert.Equal(Ijkl, Assert.Single(second.Players).EntityId);
    }

    // The same death read for another damage counted: since the HP was last full (at 52 s), or the last seconds before the
    // death (at 60 s), which reach back past that full HP but never past the respawn before it (at 5 s); a debuff goes with
    // the window too. The recap is kept for the window read, built anew for another (the respawn in it either way).
    [Fact]
    public void The_Damage_Counted_Follows_The_Window_Read()
    {
        var tracker = new DeathRecapTracker();
        tracker.ObserveHp(1_000, 1_000, 1, 0);
        tracker.ObserveHit(Mnop, Attack, 1_000, 2, 1_000);
        tracker.ObserveHp(0, 1_000, 3, 1_000);
        tracker.ObserveHp(1_000, 1_000, 4, 5_000);
        tracker.ObserveHit(Efgh, Tempest, 300, 5, 20_000);
        tracker.ObserveHp(700, 1_000, 6, 20_000);
        tracker.ObserveDebuff(Efgh, IceChain, 150_900_001, 1, 6_000, 7, 30_000);
        tracker.ObserveHit(Efgh, GaleArrow, 200, 8, 51_000);
        tracker.ObserveHp(500, 1_000, 9, 51_000);
        tracker.ObserveHp(1_000, 1_000, 10, 52_000);
        tracker.ObserveHit(Ijkl, IceChain, 400, 11, 58_000);
        tracker.ObserveHp(600, 1_000, 12, 58_000);
        tracker.ObserveHit(Ijkl, IceChain, 600, 13, 60_000);
        tracker.ObserveHp(0, 1_000, 14, 60_000);
        tracker.Resolve();

        var sinceFull = Read(tracker)!;
        Assert.Same(sinceFull, Read(tracker));
        var lastTen = Read(tracker, 10)!;
        Assert.Same(lastTen, Read(tracker, 10));
        var lastMinute = Read(tracker, 60)!;

        static IEnumerable<(int, long)> Damage(DeathRecap recap) => recap.Players.Select(static player => (player.EntityId, player.Damage));
        Assert.Equal((52_000L, 1_000L), (sinceFull.WindowStartMilliseconds, sinceFull.TotalDamage));
        Assert.Equal([(Ijkl, 1_000L)], Damage(sinceFull));
        Assert.Equal((50_000L, 1_200L), (lastTen.WindowStartMilliseconds, lastTen.TotalDamage));
        Assert.Equal([(Ijkl, 1_000L), (Efgh, 200L)], Damage(lastTen));
        Assert.Equal((5_000L, 1_500L), (lastMinute.WindowStartMilliseconds, lastMinute.TotalDamage));
        Assert.Equal([(Ijkl, 1_000L), (Efgh, 500L)], Damage(lastMinute));
        Assert.Empty(lastTen.Players[1].Debuffs);
        Assert.Equal([new DeathRecapDebuff(IceChain, 150_900_001, 1, 6_000, 30_000, 1)], lastMinute.Players[1].Debuffs);
        Assert.Equal((2L, 60_000L), (lastMinute.Sequence, lastMinute.DiedAtMilliseconds));

        tracker.ObserveHp(500, 1_000, 15, 64_000);
        tracker.Resolve();

        Assert.Equal((long?)64_000, Read(tracker, 60)!.RespawnedAtMilliseconds);
        Assert.Equal((40_000L, (long?)64_000), (Read(tracker, 20)!.WindowStartMilliseconds, Read(tracker, 20)!.RespawnedAtMilliseconds));
    }

    // The live read (the Players in sight frame's damage): while the player is alive, each player's damage on them in the
    // window ending now (an NPC's in the total only), since the HP was last full but at most a minute back, or the last
    // seconds asked for; nothing once healed to full; false and nothing while dead; after the respawn only what came since.
    [Fact]
    public void The_Live_Read_Gives_Each_Players_Damage_In_The_Window_While_Alive()
    {
        var tracker = new DeathRecapTracker();
        var damage = new Dictionary<int, long>();
        tracker.ObserveHp(10_000, 10_000, 1, 0);
        tracker.ObserveHit(Efgh, Tempest, 3_000, 2, 1_000);
        tracker.ObserveHp(7_000, 10_000, 3, 1_000);
        tracker.ObserveHit(Mob, Attack, 500, 4, 1_100);
        tracker.ObserveHp(6_500, 10_000, 5, 1_100);
        tracker.ObserveHit(Ijkl, IceChain, 1_500, 6, 1_200);
        tracker.ObserveHp(5_000, 10_000, 7, 1_200);
        tracker.Resolve();

        Assert.Equal((true, 5_000L), Live(1_500, 0));
        Assert.Equal(new Dictionary<int, long> { [Efgh] = 3_000, [Ijkl] = 1_500 }, damage);
        Assert.Equal((true, 1_500L), Live(2_150, 1));
        Assert.Equal(new Dictionary<int, long> { [Ijkl] = 1_500 }, damage);
        Assert.Equal((true, 1_500L), Live(61_150, 0));

        tracker.ObserveHp(10_000, 10_000, 8, 3_000);
        tracker.Resolve();
        Assert.Equal((true, 0L), Live(3_100, 0));
        Assert.Empty(damage);

        tracker.ObserveHit(Ijkl, IceChain, 2_000, 9, 4_000);
        tracker.ObserveHp(0, 10_000, 10, 4_000);
        tracker.Resolve();
        Assert.Equal((false, 0L), Live(4_100, 0));
        Assert.Empty(damage);

        tracker.ObserveHp(10_000, 10_000, 11, 9_000);
        tracker.ObserveHit(Efgh, Tempest, 200, 12, 9_100);
        tracker.ObserveHp(9_800, 10_000, 13, 9_100);
        tracker.Resolve();
        Assert.Equal((true, 200L), Live(9_200, 0));
        Assert.Equal(new Dictionary<int, long> { [Efgh] = 200 }, damage);

        (bool, long) Live(long now, int windowSeconds) => (tracker.ReadLive(now, windowSeconds, static id => id == Mob ? 0 : id, damage, out var total), total);
    }

    // Through the scene: each id in sight with name, class, server, side, rank, combat power and its damage on the player
    // since their HP was last full (a summon's under its owner, the NPC's in the total only); the player and an id of no
    // player unknown. Abcd (server 2304) has Efgh of server 2303 on side 1 in sight, Ijkl of 2304 on side 2 and the party
    // member Mnop on side 2, so the player's side is 2. Dead, no damage.
    [Fact]
    public void The_Scene_Copies_The_Players_In_Sight_With_Their_Side_Rank_And_Damage()
    {
        var (scene, sink) = CreateScene(nowMilliseconds: 3_000);
        sink.AppendNickname(Source(10), Abcd, "Abcd", isLocalPlayer: true, originServerId: 2_304);
        sink.AppendNickname(Source(10), Efgh, "Efgh", characterClass: CharacterClass.Ranger, originServerId: 2_303, side: 1, rank: 4, combatPower: 250_000);
        sink.AppendNickname(Source(10), Ijkl, "Ijkl", characterClass: CharacterClass.Sorcerer, originServerId: 2_304, side: 2);
        sink.AppendNickname(Source(10), Mnop, "Mnop", characterClass: CharacterClass.Templar, side: 2);
        sink.AppendPlayerGroupMember(Source(10), Mnop, PlayerGroupMembership.Party(1));
        sink.AppendSummon(Source(20), Efgh, Spirit);
        sink.AppendNpcCode(Source(20), Mob, 2_600_076);
        sink.AppendNpcHp(Source(1_000, 0x008D), Abcd, 10_000, 10_000);
        Hit(sink, Efgh, Tempest, 2_000, 2_000);
        sink.AppendNpcHp(Source(2_000, 0x008D), Abcd, 8_000, 10_000);
        Hit(sink, Spirit, GaleArrow, 1_000, 2_100);
        sink.AppendNpcHp(Source(2_100, 0x008D), Abcd, 7_000, 10_000);
        Hit(sink, Mob, Attack, 1_000, 2_200);
        sink.AppendNpcHp(Source(2_200, 0x008D), Abcd, 6_000, 10_000);
        sink.CompleteFlush(1);
        var players = new List<SightPlayer>();

        Assert.True(scene.CopySightPlayersTo([Efgh, Ijkl, Mnop, 9_999, Abcd], 0, players, out var total));

        Assert.Equal(4_000, total);
        Assert.Equal(
        [
            new SightPlayer(Efgh, true, "Efgh", CharacterClass.Ranger, 2_303, IsEnemy: true, Rank: 4, CombatPower: 250_000, Damage: 3_000),
            new SightPlayer(Ijkl, true, "Ijkl", CharacterClass.Sorcerer, 2_304),
            new SightPlayer(Mnop, true, "Mnop", CharacterClass.Templar, InYourGroup: true),
            new SightPlayer(9_999),
            new SightPlayer(Abcd),
        ], players);

        sink.AppendNpcHp(Source(2_500, 0x008D), Abcd, 0, 10_000);
        sink.CompleteFlush(1);

        Assert.False(scene.CopySightPlayersTo([Efgh, Ijkl], 0, players, out total));
        Assert.Equal((0L, 0L, 0L), (total, players[0].Damage, players[1].Damage));
    }

    // The map's green ring (the user's wish, 3 Dec 2026): a player in sight is of your legion when both legions are known and
    // alike, and of your server where both servers are known (servers can have legions of the same name). Abcd, the player,
    // of server 2304; in sight Efgh of 2304 and Mnop of no known server in the legion Qrst, Ijkl in a Qrst of server 2303, a
    // party member of no known legion and one of the legion qrst (made-up, nameless). None of them while the player's own
    // legion isn't known; once it is (Qrst), Efgh and Mnop: not Ijkl, not the party member, not qrst (named alike in another
    // case), and not the player (unknown in the copy).
    [Fact]
    public void The_Scene_Marks_The_Players_Of_Your_Legion_On_Your_Server()
    {
        const int Member = 104, Other = 105;
        var (scene, sink) = CreateScene();
        sink.AppendNickname(Source(10), Abcd, "Abcd", isLocalPlayer: true, originServerId: 2_304);
        sink.AppendNickname(Source(10), Efgh, "Efgh", characterClass: CharacterClass.Ranger, originServerId: 2_304, legionName: "Qrst");
        sink.AppendNickname(Source(10), Ijkl, "Ijkl", characterClass: CharacterClass.Sorcerer, originServerId: 2_303, legionName: "Qrst");
        sink.AppendNickname(Source(10), Mnop, "Mnop", characterClass: CharacterClass.Templar, legionName: "Qrst");
        sink.AppendNickname(Source(10), Member, "", characterClass: CharacterClass.Cleric, originServerId: 2_304);
        sink.AppendPlayerGroupMember(Source(10), Member, PlayerGroupMembership.Party(1));
        sink.AppendNickname(Source(10), Other, "", characterClass: CharacterClass.Chanter, originServerId: 2_304, legionName: "qrst");
        sink.CompleteFlush(1);
        var players = new List<SightPlayer>();
        int[] inSight = [Efgh, Ijkl, Mnop, Member, Other, Abcd];

        scene.CopySightPlayersTo(inSight, 0, players, out _);
        Assert.Equal(6, players.Count);
        Assert.All(players, static player => Assert.False(player.InYourLegion));

        // The player's legion named (as a 0x2933 or 0x048D naming their id may).
        sink.AppendNickname(Source(20), Abcd, "Abcd", isLocalPlayer: true, originServerId: 2_304, legionName: "Qrst");
        sink.CompleteFlush(1);

        scene.CopySightPlayersTo(inSight, 0, players, out _);
        Assert.Equal([(Efgh, true), (Ijkl, false), (Mnop, true), (Member, false), (Other, false), (Abcd, false)],
            players.Select(static player => (player.EntityId, player.InYourLegion)));
        Assert.Equal((true, true, false), (players[3].InYourGroup, players[4].Known, players[5].Known));
    }

    // The B1 death of the PvP recordings (1 Dec 2026, local player 5980): the entries the app fed (its canonical hits, its
    // own HP updates, the enemies' aura opens), pinned to what a Python walk of the raw recording under the same rules gave.
    // The killing batch: Snare Shot 1,440 counted 1,103, Hunter's Soul 1,226 nothing; the 5 hits after the 0 HP update
    // (Drill Dart 1,855, Gale Arrow 1,487...) none. The window starts at the first HP update, which was full.
    [Fact]
    public void A_Recorded_Death_Recap_Stays_As_The_Recording_Gave_It()
    {
        CombatResourceRegistry.EnsureCombatResources();
        var tracker = new DeathRecapTracker();
        foreach (var (ordinal, at, source, skill, amount) in B1Hits)
            tracker.ObserveHit(source, skill, amount, ordinal, at);
        foreach (var (ordinal, at, hp, maxHp) in B1Hp)
            tracker.ObserveHp(hp, maxHp, ordinal, at);
        foreach (var (ordinal, at, caster, skill, effect, level, duration) in B1Debuffs)
            tracker.ObserveDebuff(caster, skill, effect, level, duration, ordinal, at);
        tracker.Resolve();

        var recap = tracker.Read(B1Started, 0, static id => id is 3066 or 14401 or 2753 ? id : 0, static _ => (string.Empty, null, 0))!;

        Assert.Equal((1L, At(33_853), At(25_648), (long?)At(38_149), 27_122L, 39_372L),
            (recap.Sequence, recap.DiedAtMilliseconds, recap.WindowStartMilliseconds, recap.RespawnedAtMilliseconds, recap.MaxHp, recap.TotalDamage));
        Assert.Equal([(3066, 21_487L), (14401, 16_735L), (2753, 1_150L)], recap.Players.Select(static player => (player.EntityId, player.Damage)));
        Assert.Equal(
        [
            new DeathRecapSkill(14_340_000, 10_379, 14, At(30_598)), new DeathRecapSkill(14_050_000, 6_670, 2, At(29_797)),
            new DeathRecapSkill(14_130_000, 1_103, 1, At(33_853)), new DeathRecapSkill(14_800_000, 1_009, 1, At(32_797)),
            new DeathRecapSkill(14_020_000, 817, 1, At(32_498)), new DeathRecapSkill(14_040_000, 781, 1, At(33_447)),
            new DeathRecapSkill(14_030_000, 697, 3, At(32_899)), new DeathRecapSkill(14_780_000, 30, 2, At(32_297)),
            new DeathRecapSkill(14_720_000, 1, 1, At(32_647)),
        ], recap.Players[0].Skills);
        Assert.Equal([new DeathRecapDebuff(14_050_057, 140_500_001, 17, 6_000, At(29_797), 1)], recap.Players[0].Debuffs);
        Assert.Equal(
        [
            new DeathRecapSkill(14_010_000, 4_545, 2, At(33_497)), new DeathRecapSkill(14_340_000, 3_910, 8, At(31_547)),
            new DeathRecapSkill(14_050_000, 2_887, 1, At(32_198)), new DeathRecapSkill(14_380_000, 1_579, 3, At(31_848)),
            new DeathRecapSkill(14_800_000, 1_306, 1, At(31_599)), new DeathRecapSkill(14_040_000, 1_084, 1, At(32_797)),
            new DeathRecapSkill(14_030_000, 819, 3, At(31_950)), new DeathRecapSkill(14_020_000, 602, 1, At(31_547)),
            new DeathRecapSkill(14_780_000, 2, 2, At(32_198)), new DeathRecapSkill(14_720_000, 1, 1, At(32_347)),
        ], recap.Players[1].Skills);
        Assert.Equal([new DeathRecapDebuff(14_050_340, 140_500_002, 14, 6_000, At(32_198), 1)], recap.Players[1].Debuffs);
        Assert.Equal([new DeathRecapSkill(17_050_000, 1_150, 1, At(29_397))], recap.Players[2].Skills);
        Assert.Empty(recap.Players[2].Debuffs);

        static long At(long milliseconds) => B1Started + milliseconds;
    }

    // Through the journal: the player's own HP updates and the hits on them make the death; a summon's hits are its owner's,
    // an NPC's count in the total only; an enemy's aura open on the player is a debuff (a renewal adds none, the player's
    // own aura isn't one); names, classes and servers from the players' spawns; times in Unix ms. The respawn comes with the
    // next HP update above 0.
    [Fact]
    public void The_Scene_Recaps_The_Players_Death_With_Names_Skills_And_Debuffs()
    {
        var (scene, sink) = CreateScene();
        Assert.Null(scene.ReadLatestDeathRecap(0, out var noHp));
        Assert.Null(noHp);

        sink.AppendNickname(Source(10), Efgh, "Efgh", characterClass: CharacterClass.Ranger, originServerId: 2_002);
        sink.AppendNickname(Source(10), Ijkl, "Ijkl", characterClass: CharacterClass.Sorcerer, originServerId: 2_003);
        sink.AppendSummon(Source(20), Efgh, Spirit);
        sink.AppendNpcCode(Source(20), Mob, 2_600_076);
        sink.AppendNpcHp(Source(1_000, 0x008D), Abcd, 10_000, 10_000);
        Hit(sink, Efgh, Tempest, 3_000, 2_000);
        sink.AppendNpcHp(Source(2_000, 0x008D), Abcd, 7_000, 10_000);
        Hit(sink, Spirit, GaleArrow, 1_000, 2_100);
        sink.AppendNpcHp(Source(2_100, 0x008D), Abcd, 6_000, 10_000);
        Hit(sink, Mob, Attack, 500, 2_200);
        sink.AppendNpcHp(Source(2_200, 0x008D), Abcd, 5_500, 10_000);
        OpenAura(sink, Ijkl, 15_090_230, 150_900_001, 7, 2_300);
        Hit(sink, Ijkl, IceChain, 2_000, 2_300);
        sink.AppendNpcHp(Source(2_300, 0x008D), Abcd, 3_500, 10_000);
        sink.RegisterObservation2B38(Source(2_400, 0x2B38), Abcd, 162, 19, 2_300, ResourceEffectRef.FromRaw(100_000_201), 0, 0, 0, 0);
        OpenAura(sink, Abcd, 17_090_450, 170_904_501, 17, 2_500);
        Hit(sink, Efgh, Tempest, 4_000, 2_600);
        sink.AppendNpcHp(Source(2_600, 0x008D), Abcd, 0, 10_000);
        sink.CompleteFlush(1);

        var recap = scene.ReadLatestDeathRecap(0, out var hp)!;

        Assert.Equal((0L, StartedMs + 2_600, StartedMs + 1_000, (long?)null, 10_000L), (hp!.Value, recap.DiedAtMilliseconds, recap.WindowStartMilliseconds, recap.RespawnedAtMilliseconds, recap.MaxHp));
        Assert.Equal(3_000 + 1_000 + 500 + 2_000 + 3_500, recap.TotalDamage);
        Assert.Equal([(Efgh, "Efgh", (CharacterClass?)CharacterClass.Ranger, 2_002, 7_500L), (Ijkl, "Ijkl", CharacterClass.Sorcerer, 2_003, 2_000L)],
            recap.Players.Select(static player => (player.EntityId, player.Nickname, player.Class, player.OriginServerId, player.Damage)));
        Assert.Equal([new DeathRecapSkill(Tempest, 6_500, 2, StartedMs + 2_000), new DeathRecapSkill(GaleArrow, 1_000, 1, StartedMs + 2_100)], recap.Players[0].Skills);
        Assert.Empty(recap.Players[0].Debuffs);
        Assert.Equal([new DeathRecapDebuff(15_090_230, 150_900_001, 7, 5_000, StartedMs + 2_300, 1)], recap.Players[1].Debuffs);

        sink.AppendNpcHp(Source(6_000, 0x008D), Abcd, 10_000, 10_000);
        sink.CompleteFlush(1);

        var back = scene.ReadLatestDeathRecap(0, out hp)!;
        Assert.Equal((10_000L, 1L, (long?)(StartedMs + 6_000)), (hp!.Value, back.Sequence, back.RespawnedAtMilliseconds));
        Assert.Same(recap.Players, back.Players);
    }

    // A summon of the player or of their party keeps its hits on the player as its own (LinkUnnamedSummon can take an unnamed
    // enemy for one: An_Enemy_Known_Only_By_Their_Class_Is_Listed); one that shows no class is no player, so in the total only.
    [Fact]
    public void Hits_Never_Count_For_The_Player_Or_Their_Party()
    {
        var (scene, sink) = CreateScene();
        sink.AppendNickname(Source(10), Efgh, "Efgh", characterClass: CharacterClass.Ranger);
        sink.AppendNickname(Source(10), Mnop, "Mnop", characterClass: CharacterClass.Templar);
        sink.AppendPlayerGroupMember(Source(10), Abcd, PlayerGroupMembership.Party(0));
        sink.AppendPlayerGroupMember(Source(10), Mnop, PlayerGroupMembership.Party(1));
        sink.AppendSummon(Source(20), Abcd, Ward);
        sink.AppendSummon(Source(20), Mnop, Wisp);
        sink.AppendNpcHp(Source(1_000, 0x008D), Abcd, 10_000, 10_000);
        Hit(sink, Ward, IceChain, 1_000, 2_000);
        Hit(sink, Wisp, IceChain, 2_000, 2_100);
        Hit(sink, Efgh, Tempest, 7_000, 2_200);
        sink.AppendNpcHp(Source(2_200, 0x008D), Abcd, 0, 10_000);
        sink.CompleteFlush(1);

        var recap = scene.ReadLatestDeathRecap(0, out _)!;

        Assert.Equal(10_000, recap.TotalDamage);
        Assert.Equal([(Efgh, 7_000L)], recap.Players.Select(static player => (player.EntityId, player.Damage)));
    }

    // An enemy the overlay knows only by the class their skills show (their spawn went by unseen): of the player's own class,
    // LinkUnnamedSummon takes them for the player's summon, so their hits stay theirs. They're listed by that class (the
    // frame names them "Ranger 1"), neither dropped nor counted for the player.
    [Fact]
    public void An_Enemy_Known_Only_By_Their_Class_Is_Listed()
    {
        CombatResourceRegistry.EnsureCombatResources();
        var (scene, sink) = CreateScene(CharacterClass.Ranger);
        sink.AppendNickname(Source(10), Efgh, "Efgh", characterClass: CharacterClass.Sorcerer);
        sink.AppendNpcHp(Source(1_000, 0x008D), Abcd, 10_000, 10_000);
        Hit(sink, Stranger, Tempest, 3_000, 2_000);
        sink.AppendNpcHp(Source(2_000, 0x008D), Abcd, 7_000, 10_000);
        Hit(sink, Efgh, IceChain, 1_000, 2_100);
        sink.AppendNpcHp(Source(2_100, 0x008D), Abcd, 6_000, 10_000);
        Hit(sink, Stranger, Tempest, 6_000, 2_200);
        sink.AppendNpcHp(Source(2_200, 0x008D), Abcd, 0, 10_000);
        sink.CompleteFlush(1);

        var recap = scene.ReadLatestDeathRecap(0, out _)!;

        Assert.True(scene.Owner.Entities.TryGet(Stranger, out var stranger));
        Assert.Equal(((int?)Abcd, false), (stranger.OwnerEntityId, stranger.IsPlayer));
        Assert.Equal(10_000, recap.TotalDamage);
        Assert.Equal([(Stranger, "", (CharacterClass?)CharacterClass.Ranger, 9_000L), (Efgh, "Efgh", CharacterClass.Sorcerer, 1_000L)],
            recap.Players.Select(static player => (player.EntityId, player.Nickname, player.Class, player.Damage)));
    }

    private static DeathRecap? Read(DeathRecapTracker tracker, int windowSeconds = 0) =>
        tracker.Read(0, windowSeconds, static id => id, static _ => (string.Empty, null, 0));

    // nowMilliseconds: the clock's time from Started, for the live read.
    private static (SceneLiveReadModel Scene, IRuntimeObservationSink Sink) CreateScene(CharacterClass playerClass = CharacterClass.Cleric, long nowMilliseconds = 0)
    {
        var scene = new SceneLiveReadModel(Started, new ManualTimeProvider(Started.AddMilliseconds(nowMilliseconds)));
        var sink = SceneSinkFactory.CreateForLive(scene)();
        sink.AppendNickname(Source(10), Abcd, "Abcd", characterClass: playerClass, isLocalPlayer: true);
        return (scene, sink);
    }

    private static void Hit(IRuntimeObservationSink sink, int sourceId, int skillCode, int damage, long at)
    {
        var observation = new CombatWireObservation { SkillCode = skillCode, Damage = damage, HitCount = 1, AttemptCount = 1 };
        sink.AppendCombatWireObservation(Source(at, 0x0438), sourceId, Abcd, in observation);
    }

    // An aura on the player (mode 1, group 19) for 5 s; the instance is its time.
    private static void OpenAura(IRuntimeObservationSink sink, int casterId, int skillCode, uint effect, int level, long at) =>
        sink.RegisterObservation2A38(Source(at, 0x2A38), Abcd, 1, 19, (int)at, effect, 5_000, 0, 0, 0, casterId, level, ResourceEffectRef.FromRaw((uint)skillCode), 0, 0, 0);

    private static PacketObservationSource Source(long offsetMilliseconds, ushort opcode = 0) =>
        new(StartedMs + offsetMilliseconds, 1, opcode, 0, offsetMilliseconds, default);

    private sealed class ManualTimeProvider(DateTimeOffset now) : TestTimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    // The B1 death's scene start (Unix ms) and its entries, from the app's dumps of the recording: ids, codes and amounts
    // only. The last HP update is the respawn's (the next scene's first, after a map change), timed from this start.
    private const long B1Started = 1_796_164_735_777;

    // (ordinal, ms from the scene start, source, skill, amount)
    private static readonly (long Ordinal, long At, int Source, int Skill, long Amount)[] B1Hits =
    [
        (1077, 29397, 2753, 17050250, 1150), (1147, 29797, 3066, 14050057, 6596), (1280, 30598, 3066, 14343450, 1011),
        (1320, 30749, 3066, 14343450, 534), (1332, 30799, 3066, 14050057, 74), (1359, 31002, 3066, 14343450, 546),
        (1418, 31149, 3066, 14343450, 963), (1473, 31399, 3066, 14343450, 572), (1501, 31547, 14401, 14023450, 602),
        (1503, 31547, 3066, 14343450, 586), (1505, 31547, 14401, 14342350, 570), (1514, 31599, 14401, 14800007, 1306),
        (1558, 31701, 14401, 14342350, 389), (1584, 31848, 14401, 14380047, 429), (1593, 31950, 14401, 14033450, 274),
        (1619, 32049, 14401, 14033450, 277), (1620, 32049, 14401, 14033450, 268), (1627, 32098, 3066, 14343450, 510),
        (1655, 32198, 14401, 14780008, 1), (1656, 32198, 14401, 14050340, 2887), (1665, 32252, 3066, 14343450, 608),
        (1666, 32252, 14401, 14342350, 649), (1684, 32297, 3066, 14780008, 1), (1692, 32347, 14401, 14720007, 1),
        (1698, 32399, 14401, 14342350, 377), (1703, 32448, 14401, 14380047, 756), (1710, 32498, 3066, 14020240, 817),
        (1711, 32498, 3066, 14343450, 492), (1751, 32647, 3066, 14720007, 1), (1754, 32647, 3066, 14343450, 892),
        (1758, 32700, 14401, 14342350, 392), (1768, 32797, 3066, 14800007, 1009), (1770, 32797, 14401, 14043450, 1084),
        (1777, 32847, 14401, 14342350, 391), (1788, 32899, 3066, 14030240, 202), (1789, 32899, 3066, 14343450, 900),
        (1801, 32999, 3066, 14030240, 311), (1802, 32999, 3066, 14030240, 184), (1806, 33049, 3066, 14343450, 919),
        (1811, 33100, 14401, 14380047, 394), (1830, 33297, 3066, 14343450, 902), (1836, 33348, 3066, 14780008, 29),
        (1847, 33447, 3066, 14040240, 781), (1848, 33447, 3066, 14343450, 944), (1856, 33497, 14401, 14010252, 3082),
        (1862, 33547, 14401, 14010059, 1463), (1881, 33647, 14401, 14342350, 432), (1890, 33697, 14401, 14780008, 1),
        (1907, 33797, 14401, 14342350, 710), (1914, 33853, 3066, 14130340, 1440), (1916, 33853, 14401, 14800007, 1226),
        (1921, 33899, 3066, 14050350, 1855), (1977, 34097, 14401, 14380047, 430), (1986, 34148, 14401, 14342350, 375),
        (1995, 34198, 14401, 14103450, 1487), (2001, 34304, 3066, 14140340, 1957),
    ];

    // (ordinal, ms from the scene start, HP, max HP)
    private static readonly (long Ordinal, long At, long Hp, long MaxHp)[] B1Hp =
    [
        (591, 25648, 25276, 25276), (592, 25999, 23491, 25276), (685, 26997, 23551, 25276), (894, 27999, 23611, 25276),
        (1033, 28957, 23811, 25276), (1082, 29397, 22661, 25276), (1152, 29797, 16065, 25276), (1216, 30198, 16552, 25276),
        (1281, 30598, 15541, 25276), (1328, 30749, 15007, 25276), (1333, 30799, 14933, 25276), (1370, 31002, 14496, 27122),
        (1403, 31097, 16586, 27122), (1422, 31149, 15623, 27122), (1497, 31499, 16108, 27122), (1531, 31599, 15184, 27122),
        (1567, 31701, 14795, 27122), (1588, 31848, 14366, 27122), (1595, 31950, 14092, 27122), (1604, 31997, 14429, 27122),
        (1625, 32049, 13884, 27122), (1632, 32098, 13374, 27122), (1664, 32198, 10486, 27122), (1680, 32252, 9229, 27122),
        (1686, 32297, 9228, 27122), (1696, 32347, 10265, 27122), (1699, 32399, 9888, 27122), (1706, 32448, 9132, 27122),
        (1714, 32498, 7823, 27122), (1729, 32599, 10067, 27122), (1772, 32797, 9023, 27122), (1781, 32847, 8632, 27122),
        (1790, 32899, 7530, 27122), (1797, 32948, 10595, 27122), (1803, 32999, 10100, 27122), (1807, 33049, 9181, 27122),
        (1813, 33100, 8787, 27122), (1831, 33297, 7885, 27122), (1841, 33348, 7856, 27122), (1843, 33397, 8031, 27122),
        (1850, 33447, 6791, 27122), (1860, 33497, 3709, 27122), (1864, 33547, 2246, 27122), (1885, 33647, 1814, 27122),
        (1897, 33697, 1813, 27122), (1910, 33797, 1103, 27122), (1918, 33853, 0, 27122), (1939, 33899, 0, 25276),
        (2489, 38149, 25276, 25276),
    ];

    // (ordinal, ms from the scene start, caster, skill, effect, level, duration ms)
    private static readonly (long Ordinal, long At, int Caster, int Skill, int Effect, int Level, long Duration)[] B1Debuffs =
    [
        (1151, 29797, 3066, 14050057, 140500001, 17, 6000),
        (1663, 32198, 14401, 14050340, 140500002, 14, 6000),
    ];
}
