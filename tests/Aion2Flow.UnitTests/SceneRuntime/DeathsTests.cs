using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using Cloris.Aion2Flow.SceneRuntime;
using Cloris.Aion2Flow.SceneRuntime.Archive;
using Cloris.Aion2Flow.SceneRuntime.Combat;
using Cloris.Aion2Flow.SceneRuntime.Identity;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.SceneRuntime.Observation;
using Cloris.Aion2Flow.SceneRuntime.Stores;

namespace Cloris.Aion2Flow.Tests.SceneRuntime;

// The meter's deaths (build 119): a player's HP down to 0 after it was seen above 0, party and force status as Time alive
// reads it; counted in the scene and in each boss fight on at the time, as the kills are, and kept in the history.
public sealed class DeathsTests
{
    private const int Abcd = 100, Efgh = 101, Ijkl = 102, Mnop = 103, Spirit = 500, Stranger = 600, Boss = 300, BossAgain = 310, Mob = 400, Dummy = 401;
    private const int Tempest = 14_340_000; // a Ranger skill
    private const ushort Direct = 0x008D, PartyStatus = 0x1B92, ForceStatus = 0x2B96;
    private static readonly DateTimeOffset Started = new(2026, 12, 7, 20, 0, 0, TimeSpan.Zero);

    // Dead at 100 s. Party status can still show the HP from before (8,000 at 100.5 s): within 2 s of a direct update it's
    // passed over, so neither it nor its 0 a second later counts again (without the hold: two deaths). Revived at 150 s and
    // dead again at 170 s: two.
    [Fact]
    public void A_Death_Counts_Once_And_A_Revive_Makes_The_Next_0_Count()
    {
        var (scene, sink, _) = CreateScene();
        Hp(sink, 20, Direct, Abcd, 9_000);
        Hp(sink, 100, Direct, Abcd, 0);
        Assert.Equal(1, Deaths(scene, Abcd));

        Hp(sink, 100.5, PartyStatus, Abcd, 8_000);
        Hp(sink, 101.5, PartyStatus, Abcd, 0);
        Assert.Equal(1, Deaths(scene, Abcd));

        Hp(sink, 150, Direct, Abcd, 9_000);
        Hp(sink, 170, Direct, Abcd, 0);
        Assert.Equal(2, Deaths(scene, Abcd));
    }

    // Out of sight only party or force status comes: it tells the death and the revive.
    [Fact]
    public void Status_Alone_Tells_A_Death_Out_Of_Sight()
    {
        var (scene, sink, _) = CreateScene();
        Hp(sink, 10, ForceStatus, Efgh, 9_000);
        Hp(sink, 40, ForceStatus, Efgh, 0);
        Hp(sink, 41, ForceStatus, Efgh, 0);
        Hp(sink, 70, ForceStatus, Efgh, 9_000);
        Hp(sink, 90, ForceStatus, Efgh, 0);

        Assert.Equal(2, Deaths(scene, Efgh));
    }

    // Someone first seen at 0 (dead already when they came into sight or the meter started) isn't counted: no one saw them
    // die. Their next death after a revive is.
    [Fact]
    public void First_Seen_At_0_Is_No_Death()
    {
        var (scene, sink, _) = CreateScene();
        Hp(sink, 10, Direct, Abcd, 0);
        Hp(sink, 12, Direct, Abcd, 0);
        Assert.Equal(0, Deaths(scene, Abcd));

        Hp(sink, 30, Direct, Abcd, 5_000);
        Hp(sink, 40, Direct, Abcd, 0);
        Assert.Equal(1, Deaths(scene, Abcd));
    }

    // Everyone's HP is followed: a player seen alive before the overlay knew them as one (their spawn sent again later, as
    // after an overlay started mid-fight) dies like any other.
    [Fact]
    public void A_Player_Seen_Alive_Before_They_Were_Known_Dies_Like_Any_Other()
    {
        var (scene, sink, _) = CreateScene();
        Hp(sink, 10, Direct, Ijkl, 9_000);
        sink.AppendNickname(Source(20_000), Ijkl, "Ijkl");
        Hp(sink, 30, Direct, Ijkl, 0);

        Assert.Equal(1, Deaths(scene, Ijkl));
    }

    // Only players die in the meter: an NPC, a boss, a training dummy and a player's summon down to 0 count for no one (the
    // summon not for its owner either); a party member known by their membership alone does, out of sight by status.
    [Fact]
    public void Only_Players_Deaths_Count()
    {
        var (scene, sink, _) = CreateScene();
        sink.AppendNpcKind(Source(20), Boss, NpcKind.Boss);
        sink.AppendNpcKind(Source(20), Dummy, NpcKind.TrainingDummy);
        sink.AppendPlayerGroupMember(Source(20), Ijkl, PlayerGroupMembership.Party(2));
        foreach (var id in (int[])[Mob, Boss, Dummy, Spirit, Ijkl])
        {
            Hp(sink, 30, id == Ijkl ? PartyStatus : Direct, id, 1_000);
            Hp(sink, 40, id == Ijkl ? PartyStatus : Direct, id, 0);
        }

        scene.Owner.Refresh();

        Assert.Equal([(Ijkl, 1)], scene.Owner.Combat.Kills.Where(static pair => pair.Value.Deaths > 0).Select(static pair => (pair.Key, pair.Value.Deaths)));
    }

    // A death while a boss fight is on counts in it and in the scene, one after it in the scene only, and so does one in a
    // training dummy pull (dummy pulls count none). The boss went down at 5 s: Efgh died at 3 s inside the fight, Abcd at 20 s
    // after it and again at 32 s in their dummy pull.
    [Fact]
    public void A_Death_Counts_In_The_Boss_Fight_On_Then_And_Always_In_The_Scene()
    {
        var (scene, sink, clock) = CreateScene();
        sink.AppendNpcKind(Source(20), Boss, NpcKind.Boss);
        sink.AppendNpcKind(Source(20), Dummy, NpcKind.TrainingDummy);
        sink.AppendNpcHp(Source(30), Boss, 10_000, 10_000);
        Hp(sink, 0.5, Direct, Abcd, 9_000);
        Hp(sink, 0.5, Direct, Efgh, 9_000);
        Hit(sink, Abcd, Boss, 4_000, 1);
        Hit(sink, Efgh, Boss, 1_000, 2);
        Hp(sink, 3, Direct, Efgh, 0);
        Hit(sink, Abcd, Boss, 5_000, 5);
        Hp(sink, 5, Direct, Boss, 0);
        Hp(sink, 15, Direct, Efgh, 9_000);
        Hp(sink, 20, Direct, Abcd, 0);
        Hp(sink, 25, Direct, Abcd, 9_000);
        Hit(sink, Abcd, Dummy, 1_000, 30);
        Hit(sink, Abcd, Dummy, 1_000, 31);
        Hp(sink, 32, Direct, Abcd, 0);
        clock.Now = Started.AddSeconds(60);

        var frame = scene.CreateFrame();

        Assert.Equal((2, 1), (frame.Snapshot.Combatants[Abcd].Deaths, frame.Snapshot.Combatants[Efgh].Deaths));
        Assert.Equal([(BossFightOutcome.Killed, false), (BossFightOutcome.Stopped, true)], frame.BossFights.Select(static fight => (fight.Outcome, fight.IsTrainingDummy)));
        var fight = frame.BossFights[0].Snapshot;
        Assert.Equal((0, 1), (fight.Combatants[Abcd].Deaths, fight.Combatants[Efgh].Deaths));
        Assert.Equal(0, frame.BossFights[1].Snapshot.Combatants[Abcd].Deaths);
    }

    // A left boss's pull ends at its last action (5 min later): a death before that stays in it, one while it waited to be
    // seen as left leaves it again; the scene keeps both.
    [Fact]
    public void A_Left_Pull_Keeps_Only_The_Deaths_Up_To_Its_End()
    {
        var (scene, sink, _) = CreateScene();
        sink.AppendNpcKind(Source(20), Boss, NpcKind.Boss);
        sink.AppendNpcHp(Source(30), Boss, 10_000_000, 10_000_000);
        Hp(sink, 0.5, Direct, Abcd, 9_000);
        Hp(sink, 0.5, Direct, Efgh, 9_000);
        Hit(sink, Abcd, Boss, 5_000, 1);
        Hit(sink, Efgh, Boss, 5_000, 1.2);
        Hp(sink, 1.5, Direct, Efgh, 0);
        Hit(sink, Abcd, Boss, 5_000, 2);
        Hp(sink, 60, Direct, Abcd, 0);
        Assert.Equal((1, 1), Counts(Assert.Single(scene.CreateFrame().BossFights).Snapshot));

        Hit(sink, Efgh, Mob, 1_000, 400);
        var frame = scene.CreateFrame();

        var fight = Assert.Single(frame.BossFights);
        Assert.Equal(BossFightOutcome.Reset, fight.Outcome);
        Assert.Equal((0, 1), Counts(fight.Snapshot));
        Assert.Equal((1, 1), Counts(frame.Snapshot));

        static (int, int) Counts(SceneCombatSnapshot snapshot) => (snapshot.Combatants[Abcd].Deaths, snapshot.Combatants[Efgh].Deaths);
    }

    // A boss the game sends anew after a wipe (Eternal Ludra) ends the pull at his last action (his hit on Efgh at 2 s), but
    // the wipe's deaths up to his return stay in it: Efgh's 0 came 300 ms after that hit. The group frame counted it too.
    [Fact]
    public void A_Pull_Whose_Boss_Is_Sent_Anew_Keeps_The_Wipes_Deaths()
    {
        var (scene, sink, clock) = CreateScene();
        sink.AppendPlayerGroupMember(Source(1_000, 0x0092), Abcd, PlayerGroupMembership.Party(0));
        sink.AppendPlayerGroupMember(Source(1_000, 0x0092), Efgh, PlayerGroupMembership.Party(1));
        sink.AppendNpcCode(Source(20), Boss, 2_301_038);
        sink.AppendNpcKind(Source(20), Boss, NpcKind.Boss);
        sink.AppendNpcHp(Source(30), Boss, 10_000_000, 10_000_000);
        Hp(sink, 0.5, Direct, Efgh, 9_000);
        Hit(sink, Abcd, Boss, 5_000, 1);
        Hit(sink, Efgh, Boss, 5_000, 1.2);
        Hit(sink, Boss, Efgh, 9_000, 2);
        Hp(sink, 2.3, Direct, Efgh, 0);
        clock.Now = Started.AddSeconds(3);
        var members = new List<GroupFrameMember>();
        scene.CopyGroupFrameTo(members, []);
        Assert.Equal(1, members.Single(static member => member.EntityId == Efgh).Deaths);

        sink.AppendNpcCode(Source(4_800), BossAgain, 2_301_038);
        sink.AppendNpcKind(Source(4_800), BossAgain, NpcKind.Boss);
        var frame = scene.CreateFrame();

        var wipe = Assert.Single(frame.BossFights);
        Assert.Equal((BossFightOutcome.Reset, 2_000L), (wipe.Outcome, wipe.Snapshot.EncounterEndTime));
        Assert.Equal(1, wipe.Snapshot.Combatants[Efgh].Deaths);
        Assert.Equal(1, frame.Snapshot.Combatants[Efgh].Deaths);
    }

    // An unnamed Ranger is taken for the summon of the only Ranger around (LinkUnnamedSummon), and their legion packet (no
    // name, a server) makes them a player but keeps the link: the meter has them in Ijkl's row. Their death counts for no one,
    // not as Ijkl's.
    [Fact]
    public void A_Player_Taken_For_A_Summon_Dies_In_No_Ones_Row()
    {
        CombatResourceRegistry.EnsureCombatResources();
        var (scene, sink, _) = CreateScene();
        sink.AppendNickname(Source(10), Ijkl, "Ijkl", characterClass: CharacterClass.Ranger);
        Hit(sink, Stranger, Mob, 1_000, 1, Tempest);
        sink.AppendNickname(Source(2_000), Stranger, string.Empty, originServerId: 1);
        Hp(sink, 3, Direct, Stranger, 9_000);
        Hp(sink, 4, Direct, Stranger, 0);

        Assert.Equal(0, Deaths(scene, Stranger));
        Assert.True(scene.Owner.Entities.TryGet(Stranger, out var stranger));
        Assert.Equal(((int?)Ijkl, true), (stranger.OwnerEntityId, stranger.IsPlayer));
        var ijkl = scene.CreateFrame().Snapshot.Combatants[Ijkl];
        Assert.Equal((1_000L, 0), (ijkl.DamageAmount, ijkl.Deaths));
    }

    // The group frame's deaths per boss fight and the fight graphs' death marks go by the meter's rule: party status still
    // showing the HP from before (8,000 half a second after Efgh's 0) doesn't make the next 0 a second death in any of them
    // (until build 119 the frame and the graphs counted two).
    [Fact]
    public void The_Group_Frame_And_The_Fight_Graphs_Count_Deaths_By_The_Meters_Rule()
    {
        var (scene, sink, clock) = CreateScene();
        sink.AppendPlayerGroupMember(Source(1_000, 0x0092), Abcd, PlayerGroupMembership.Party(0));
        sink.AppendPlayerGroupMember(Source(1_000, 0x0092), Efgh, PlayerGroupMembership.Party(1));
        sink.AppendNpcKind(Source(20), Boss, NpcKind.Boss);
        sink.AppendNpcHp(Source(30), Boss, 10_000_000, 10_000_000);
        Hp(sink, 2, Direct, Efgh, 9_000);
        Hit(sink, Abcd, Boss, 1_000, 5);
        Hit(sink, Efgh, Boss, 1_000, 6);
        Hp(sink, 10, Direct, Efgh, 0);
        Hp(sink, 10.5, PartyStatus, Efgh, 8_000);
        Hp(sink, 11, Direct, Efgh, 0);
        Hit(sink, Abcd, Boss, 1_000, 12);
        clock.Now = Started.AddSeconds(13);

        var members = new List<GroupFrameMember>();
        scene.CopyGroupFrameTo(members, []);
        var segment = scene.Owner.CreateLiveTimelineSegment(out _, out _, out var counted);
        var timeline = FightTimeline.Build(5_000, 12_000, Boss, [Abcd, Efgh], static _ => [], segment, counted,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(1, members.Single(static member => member.EntityId == Efgh).Deaths);
        Assert.Equal(1, Assert.Single(scene.CreateFrame().BossFights).Snapshot.Combatants[Efgh].Deaths);
        Assert.Equal([(Efgh, 5d)], timeline.Deaths);
    }

    // With Boss battles only a pull's scene starts with every player's last HP as last seen (build 120): Efgh, alive before
    // the pull and killed by the first hit they take in it, counts (until then their 0 was the first HP the scene saw);
    // Ijkl, dead since before the pull, doesn't, and is dead from the scene's first moment for Time alive. All fights, which
    // saw Ijkl alive at 2 s, counts both, as before. Players only: not a monster, not Efgh's spirit, and not Mnop's id once
    // another spawn on it made it a new creature. A pull paused (its boss left alone 10 s) journals on, so Efgh's revive
    // while it was paused is in it when its boss is hit again.
    [Theory]
    [InlineData(SceneKind.Boss)]
    [InlineData(SceneKind.Standard)]
    public void A_Boss_Battles_Only_Pull_Starts_With_Every_Players_Last_Hp(SceneKind kind)
    {
        var (scene, sink, clock) = CreateScene(kind);
        sink.AppendNickname(Source(10), Ijkl, "Ijkl");
        sink.AppendNickname(Source(10), Mnop, "Mnop");
        sink.AppendNpcCode(Source(20), Boss, 2_100_002);
        sink.AppendNpcKind(Source(20), Boss, NpcKind.Boss);
        sink.AppendNpcHp(Source(30), Boss, 99_000, 100_000);
        Hp(sink, 1, Direct, Efgh, 9_000);
        Hp(sink, 2, Direct, Ijkl, 9_000);
        Hp(sink, 3, Direct, Ijkl, 0);
        foreach (var other in (int[])[Mob, Spirit, Mnop])
            Hp(sink, 4, Direct, other, 5_000);
        sink.ObserveSpawn(Mnop, 1, null);
        sink.ObserveSpawn(Mnop, 2, null);
        Hit(sink, Abcd, Boss, 1_000, 10);
        Hp(sink, 12, Direct, Efgh, 0);
        Hit(sink, Abcd, Boss, 1_000, 14);

        Assert.Equal((1, kind == SceneKind.Boss ? 0 : 1), (Deaths(scene, Efgh), Deaths(scene, Ijkl)));
        if (kind != SceneKind.Boss)
            return;

        // The pull's scene started at 10 s.
        var token = TestContext.Current.CancellationToken;
        var segment = scene.Owner.CreateLiveTimelineSegment();
        Assert.Equal((3_000L, 5_000L), (TimeAlive.DeadMilliseconds(segment, Efgh, 0, 5_000, token)!.Value, TimeAlive.DeadMilliseconds(segment, Ijkl, 0, 5_000, token)!.Value));
        var seeded = TimeAlive.ReadAll(segment, token: token).Entities;
        Assert.All((int[])[Mob, Spirit, Mnop, sink.ResolveLifecycleId(Mnop)], id => Assert.DoesNotContain(id, seeded.Keys));

        clock.Now = Started.AddSeconds(25);
        _ = scene.CreateFrame();
        Assert.Equal(BossSceneState.Frozen, scene.BossState);
        var frozen = scene.SessionId;
        Hp(sink, 26, Direct, Efgh, 9_000);
        Hit(sink, Abcd, Boss, 1_000, 27);

        Assert.Equal((BossSceneState.Recording, frozen), (scene.BossState, scene.SessionId));
        Assert.Equal(14_000, TimeAlive.DeadMilliseconds(scene.Owner.CreateLiveTimelineSegment(), Efgh, 0, 20_000, token));
    }

    // A pull's seed is the HP update the death rule took last: party status still showing the HP from before (within 2 s of
    // a direct update) is passed over, as in All fights. Efgh died at 8.8 s and status still showed 8,000 at 9.5 s: they
    // start the pull dead, and status' 0 at 10.5 s is no new death (All fights counted theirs at 8.8 s, before the pull).
    // Ijkl came back at 8.8 s and status still showed 0 at 9.5 s: they start it alive, and the first hit they take kills them.
    [Theory]
    [InlineData(SceneKind.Boss)]
    [InlineData(SceneKind.Standard)]
    public void A_Pulls_Seed_Passes_Over_Status_Still_Showing_The_Hp_From_Before(SceneKind kind)
    {
        var (scene, sink, _) = CreateScene(kind);
        sink.AppendNickname(Source(10), Ijkl, "Ijkl");
        sink.AppendNpcCode(Source(20), Boss, 2_100_002);
        sink.AppendNpcKind(Source(20), Boss, NpcKind.Boss);
        sink.AppendNpcHp(Source(30), Boss, 99_000, 100_000);
        Hp(sink, 1, Direct, Efgh, 9_000);
        Hp(sink, 1, Direct, Ijkl, 0);
        Hp(sink, 8.8, Direct, Efgh, 0);
        Hp(sink, 8.8, Direct, Ijkl, 9_000);
        Hp(sink, 9.5, PartyStatus, Efgh, 8_000);
        Hp(sink, 9.5, PartyStatus, Ijkl, 0);
        Hit(sink, Abcd, Boss, 1_000, 10);
        Hp(sink, 10.2, Direct, Ijkl, 0);
        Hp(sink, 10.5, PartyStatus, Efgh, 0);

        Assert.Equal((kind == SceneKind.Boss ? 0 : 1, 1), (Deaths(scene, Efgh), Deaths(scene, Ijkl)));
    }

    // A history entry keeps the deaths, the scene's and the boss fight's. One saved before build 119 has none in its file:
    // it reads 0, its other numbers as they were.
    [Fact]
    public async Task Deaths_Go_Into_The_History_And_Older_Entries_Read_None()
    {
        var (scene, sink, _) = CreateScene();
        sink.AppendNpcKind(Source(20), Boss, NpcKind.Boss);
        sink.AppendNpcHp(Source(30), Boss, 10_000, 10_000);
        Hp(sink, 0.5, Direct, Efgh, 9_000);
        Hit(sink, Efgh, Boss, 4_000, 1);
        Hp(sink, 2, Direct, Efgh, 0);
        Hit(sink, Abcd, Boss, 6_000, 3);
        Hp(sink, 3, Direct, Boss, 0);
        var token = TestContext.Current.CancellationToken;

        using var file = new MemoryStream();
        await SceneArchiveFile.WriteAsync(file, [new ArchivedEncounterRecord { ScenePayload = scene.CreateArchivePayload() }], token);
        var imported = Assert.Single(await SceneArchiveFile.ReadAsync(new MemoryStream(file.ToArray()), token)).ScenePayload;
        Assert.Equal((1, 1), (imported.Snapshot.Combatants[Efgh].Deaths, imported.BossFights[0].Snapshot.Combatants[Efgh].Deaths));

        var json = Gunzip(file.ToArray());
        var older = Regex.Replace(json, ",\"Deaths\":\\d+", string.Empty);
        Assert.NotEqual(json, older);
        Assert.DoesNotContain("\"Deaths\"", older, StringComparison.Ordinal);
        var old = Assert.Single(await SceneArchiveFile.ReadAsync(new MemoryStream(Gzip(older)), token)).ScenePayload;
        Assert.Equal((0, 4_000L), (old.Snapshot.Combatants[Efgh].Deaths, old.Snapshot.Combatants[Efgh].DamageAmount));
        Assert.Equal(0, old.BossFights[0].Snapshot.Combatants[Efgh].Deaths);
        // The boss review finds it in the entry's journal all the same (no hit was seen before it).
        var review = BossReview.Of(old.BossFights[0], [Abcd, Efgh], (from, to) => new FightEvents(id => old.CreateMetricEventsWithin(id, from, to)),
            new DeathReader().Read(old.TimelineSegment), old.SamePlayers);
        Assert.Equal(new Dictionary<AttackKey, AttackSum> { [new(Efgh, 0, BossReview.NoHitSeen)] = new(0, 0, 0, 1) }, review);
    }

    private static string Gunzip(byte[] bytes)
    {
        using var gzip = new GZipStream(new MemoryStream(bytes), CompressionMode.Decompress);
        using var reader = new StreamReader(gzip, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    private static byte[] Gzip(string text)
    {
        using var file = new MemoryStream();
        using (var gzip = new GZipStream(file, CompressionLevel.Fastest, leaveOpen: true))
            gzip.Write(Encoding.UTF8.GetBytes(text));
        return file.ToArray();
    }

    private static int Deaths(SceneLiveReadModel scene, int entityId)
    {
        scene.Owner.Refresh();
        return scene.Owner.Combat.Kills.GetValueOrDefault(entityId).Deaths;
    }

    // Abcd (the user) and Efgh, players in sight, Efgh's spirit; All fights, or the kind asked for.
    private static (SceneLiveReadModel Scene, IRuntimeObservationSink Sink, ManualTimeProvider Clock) CreateScene(SceneKind kind = SceneKind.Standard)
    {
        var clock = new ManualTimeProvider(Started);
        var scene = new SceneLiveReadModel(Started, clock);
        if (kind != SceneKind.Standard)
            scene.ChangeKind(kind, Started, archiveCurrent: false);
        var sink = SceneSinkFactory.CreateForLive(scene)();
        sink.AppendNickname(Source(10), Abcd, "Abcd", characterClass: CharacterClass.Cleric, isLocalPlayer: true);
        sink.AppendNickname(Source(10), Efgh, "Efgh", characterClass: CharacterClass.Elementalist);
        sink.AppendSummon(Source(10), Efgh, Spirit);
        return (scene, sink, clock);
    }

    private static void Hp(IRuntimeObservationSink sink, double atSeconds, ushort opcode, int entityId, long hp) =>
        sink.AppendNpcHp(Source((long)(atSeconds * 1000), opcode), entityId, hp, 10_000);

    private static void Hit(IRuntimeObservationSink sink, int sourceId, int targetId, long damage, double atSeconds, int skillCode = 11_000_010)
    {
        var observation = new CombatWireObservation { SkillCode = skillCode, Damage = damage, HitCount = 1, AttemptCount = 1 };
        sink.AppendCombatWireObservation(Source((long)(atSeconds * 1000)), sourceId, targetId, in observation);
    }

    private static PacketObservationSource Source(long offsetMilliseconds, ushort opcode = 0) =>
        new(Started.ToUnixTimeMilliseconds() + offsetMilliseconds, 0, opcode, 0, offsetMilliseconds, default);

    private sealed class ManualTimeProvider(DateTimeOffset now) : TestTimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
