using Cloris.Aion2Flow.SceneRuntime;
using Cloris.Aion2Flow.SceneRuntime.Archive;
using Cloris.Aion2Flow.SceneRuntime.Identity;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.SceneRuntime.Observation;
using Cloris.Aion2Flow.SceneRuntime.Projection;
using Cloris.Aion2Flow.SceneRuntime.Stores;

namespace Cloris.Aion2Flow.Tests.SceneRuntime;

// One character on more than one id (build 121): the game gives one who comes back to a map a new id, and the meter counts
// all of theirs as one, by server and name, under the one that came last (SameCharacterIds).
public sealed class SamePlayerTests
{
    private const int Server = 2304, OtherServer = 2303;
    private const int Abcd = 100, AbcdAgain = 105, Efgh = 101, AbcdElsewhere = 102, Mnop = 106, MnopAgain = 107, Mob = 400, Boss = 300, BossAgain = 310;
    private static readonly DateTimeOffset Started = new(2026, 12, 9, 20, 0, 0, TimeSpan.Zero);

    // Abcd hits and is hit on their first id, leaves and comes back on a new one: one row under the new id with all of it,
    // and their details (the scene's and a history entry's) have the hits on both ids as theirs. Efgh, the Abcd of another
    // server and Mnop, whose server isn't known, stay apart.
    [Fact]
    public async Task One_Characters_Ids_Count_As_One_Row()
    {
        var (scene, sink) = CreateScene();
        Name(sink, 0, Abcd, "Abcd", Server);
        Name(sink, 0, Efgh, "Efgh", Server);
        Name(sink, 0, AbcdElsewhere, "Abcd", OtherServer);
        Name(sink, 0, Mnop, "Mnop", null);
        Hit(sink, Abcd, Mob, 1_000, 1);
        Hit(sink, Mob, Abcd, 300, 2);
        Hit(sink, Efgh, Mob, 500, 3);
        Hit(sink, AbcdElsewhere, Mob, 700, 4);
        Hit(sink, Mnop, Mob, 50, 5);
        Name(sink, 60, AbcdAgain, "Abcd", Server);
        Name(sink, 60, MnopAgain, "Mnop", null);
        Hit(sink, AbcdAgain, Mob, 2_000, 61);
        Hit(sink, Mob, AbcdAgain, 200, 62);
        Hit(sink, MnopAgain, Mob, 60, 63);

        var frame = scene.CreateFrame();
        var combatants = frame.Snapshot.Combatants;
        Assert.False(combatants.ContainsKey(Abcd));
        Assert.Equal((3_000L, 500L), (combatants[AbcdAgain].DamageAmount, combatants[AbcdAgain].DamageTakenAmount));
        Assert.Equal((500L, 700L, 50L, 60L), (combatants[Efgh].DamageAmount, combatants[AbcdElsewhere].DamageAmount, combatants[Mnop].DamageAmount, combatants[MnopAgain].DamageAmount));
        Assert.Equal([(Abcd, AbcdAgain)], frame.SamePlayers.Select(static pair => (pair.Key, pair.Value)));
        Assert.Equal([300L, 200L], Incoming(scene.Owner.CreateDetailDeltaWithin(frame.Snapshot, AbcdAgain, long.MinValue, long.MaxValue)));

        var token = TestContext.Current.CancellationToken;
        using var file = new MemoryStream();
        await SceneArchiveFile.WriteAsync(file, [new ArchivedEncounterRecord { ScenePayload = scene.CreateArchivePayload() }], token);
        var imported = Assert.Single(await SceneArchiveFile.ReadAsync(new MemoryStream(file.ToArray()), token)).ScenePayload;
        Assert.Equal((false, 3_000L), (imported.Snapshot.Combatants.ContainsKey(Abcd), imported.Snapshot.Combatants[AbcdAgain].DamageAmount));
        Assert.Equal([(Abcd, AbcdAgain)], imported.SamePlayers.Select(static pair => (pair.Key, pair.Value)));
        Assert.Equal([300L, 200L], Incoming(imported.CreateDetailDelta(AbcdAgain)));

        static long[] Incoming(CombatDetailDelta detail) => [.. detail.MetricEvents.Where(static e => e.TargetId == AbcdAgain).Select(static e => e.Amount)];
    }

    // The row goes by when each id did something, not when the game named it: named first, the new id is the row once it's
    // the last to have done something (the test above has them named in the other order).
    [Fact]
    public void The_Row_Is_The_Id_That_Came_Last()
    {
        var (scene, sink) = CreateScene();
        Name(sink, 0, AbcdAgain, "Abcd", Server);
        Name(sink, 0.5, Abcd, "Abcd", Server);
        Hit(sink, Abcd, Mob, 1_000, 1);
        Hit(sink, AbcdAgain, Mob, 2_000, 61);

        var combatants = scene.CreateFrame().Snapshot.Combatants;
        Assert.Equal((false, 3_000L), (combatants.ContainsKey(Abcd), combatants[AbcdAgain].DamageAmount));
    }

    // Abcd fights a boss on their first id, leaves, comes back and fights the next one on the new id: each boss fight counts
    // them under the table's row, so they're in both fights' rows (the meter lists the table's players there), also the one
    // made before they came back.
    [Fact]
    public void Every_Boss_Fight_Counts_Them_Under_The_Tables_Row()
    {
        var (scene, sink) = CreateScene();
        sink.AppendNpcKind(Source(0), Boss, NpcKind.Boss);
        sink.AppendNpcKind(Source(0), BossAgain, NpcKind.Boss);
        sink.AppendNpcHp(Source(0), Boss, 10_000, 10_000);
        sink.AppendNpcHp(Source(0), BossAgain, 10_000, 10_000);
        Name(sink, 0, Abcd, "Abcd", Server);
        Hit(sink, Abcd, Boss, 4_000, 1);
        sink.AppendNpcHp(Source(2_000), Boss, 0, 10_000);
        Assert.True(scene.CreateFrame().BossFights[0].Snapshot.Combatants.ContainsKey(Abcd));

        Name(sink, 60, AbcdAgain, "Abcd", Server);
        Hit(sink, AbcdAgain, BossAgain, 5_000, 61);
        sink.AppendNpcHp(Source(62_000), BossAgain, 0, 10_000);

        var frame = scene.CreateFrame();
        Assert.Equal([AbcdAgain], frame.Snapshot.Combatants.AsSpan().ToArray().Where(static c => c.Id is Abcd or AbcdAgain).Select(static c => c.Id));
        Assert.Equal([4_000L, 5_000L], frame.BossFights.Select(static fight => fight.Snapshot.Combatants[AbcdAgain].DamageAmount));
    }

    // The game gives Abcd's first id to Ijkl later: only ids that still go by Abcd's server and name are theirs, so the new
    // one counts on its own and none of it goes to Ijkl's row.
    [Fact]
    public void An_Id_The_Game_Gave_Someone_Else_Is_Theirs()
    {
        var (scene, sink) = CreateScene();
        Name(sink, 0, Abcd, "Abcd", Server);
        Hit(sink, Abcd, Mob, 1_000, 1);
        Name(sink, 60, AbcdAgain, "Abcd", Server);
        Hit(sink, AbcdAgain, Mob, 2_000, 61);
        Name(sink, 90, Abcd, "Ijkl", Server);
        Hit(sink, Abcd, Mob, 400, 91);

        var combatants = scene.CreateFrame().Snapshot.Combatants;
        Assert.Equal((1_400L, 2_000L), (combatants[Abcd].DamageAmount, combatants[AbcdAgain].DamageAmount));
    }

    // Two of one server and name doing something at the same time are two players (until build 168 a spawn could give a party
    // member another server than before): one after the other they're one row, then the first doing something again parts them.
    [Fact]
    public void Two_Of_A_Name_Active_At_Once_Stay_Apart()
    {
        var (scene, sink) = CreateScene();
        Name(sink, 0, Abcd, "Abcd", Server);
        Name(sink, 0, AbcdAgain, "Abcd", Server);
        Hit(sink, Abcd, Mob, 1_000, 1);
        Hit(sink, AbcdAgain, Mob, 2_000, 10);
        Assert.Equal(3_000L, scene.CreateFrame().Snapshot.Combatants[AbcdAgain].DamageAmount);

        Hit(sink, Abcd, Mob, 1_000, 30);

        var frame = scene.CreateFrame();
        Assert.Equal((2_000L, 2_000L), (frame.Snapshot.Combatants[Abcd].DamageAmount, frame.Snapshot.Combatants[AbcdAgain].DamageAmount));
        Assert.Empty(frame.SamePlayers);
    }

    // The latest id, which the row is kept under, shows no class (only hit, named without one), the one before does: the row
    // takes it, as the meter leaves out a row without a class.
    [Fact]
    public void The_Row_Takes_The_Class_Any_Of_The_Ids_Shows()
    {
        var (scene, sink) = CreateScene();
        Name(sink, 0, Abcd, "Abcd", Server);
        Hit(sink, Abcd, Mob, 2_000, 1);
        Name(sink, 60, AbcdAgain, "Abcd", Server, characterClass: null);
        Hit(sink, Mob, AbcdAgain, 300, 62);

        var combatants = scene.CreateFrame().Snapshot.Combatants;
        Assert.False(combatants.ContainsKey(Abcd));
        Assert.Equal((2_000L, 300L), (combatants[AbcdAgain].DamageAmount, combatants[AbcdAgain].DamageTakenAmount));
        Assert.NotNull(combatants[AbcdAgain].CharacterClass);
    }

    // UHS over one character's ids: each up to the next one's first doing. Abcd, of your party (only your group's HP counts;
    // their server and name make the next id a member too), left on their first id missing 4,000 HP and came back full at
    // 61 s: 4,000 HP for the 60 s from the first hit to then, not for the 199 s to the scene's last hit.
    [Fact]
    public void Unhealed_Health_Ends_At_The_Next_Id()
    {
        var (scene, sink) = CreateScene();
        Name(sink, 0, Abcd, "Abcd", Server);
        sink.AppendPlayerGroupMember(Source(0), Abcd, PlayerGroupMembership.Party(1));
        sink.AppendNpcHp(Source(500), Abcd, 6_000, 10_000);
        Hit(sink, Abcd, Mob, 1_000, 1);
        Name(sink, 60, AbcdAgain, "Abcd", Server);
        sink.AppendNpcHp(Source(60_500), AbcdAgain, 10_000, 10_000);
        Hit(sink, AbcdAgain, Mob, 1_000, 61);
        Hit(sink, AbcdAgain, Mob, 1_000, 200);

        Assert.Equal(240_000L, scene.CreateFrame().Snapshot.Combatants[AbcdAgain].UnhealedHealthSeconds);
    }

    // You, back on the same map after logging out: your ids count under your current one, which the meter knows as you.
    [Fact]
    public void Your_Own_Ids_Count_Under_Your_Current_One()
    {
        var (scene, sink) = CreateScene();
        Name(sink, 0, Abcd, "Abcd", Server, isLocalPlayer: true);
        Hit(sink, Abcd, Mob, 1_000, 1);
        Name(sink, 60, AbcdAgain, "Abcd", Server, isLocalPlayer: true);
        Hit(sink, AbcdAgain, Mob, 2_000, 61);

        var combatants = scene.CreateFrame().Snapshot.Combatants;
        Assert.Equal((false, 3_000L), (combatants.ContainsKey(Abcd), combatants[AbcdAgain].DamageAmount));
    }

    // Time alive over one character's ids: dead on the first from 50 s, still dead there when the game showed them on the
    // next at 100 s, alive since: 50 s dead in 200 s, not 150 s; with no HP update on either, none.
    [Fact]
    public void One_Characters_Time_Dead_Ends_When_They_Come_Back()
    {
        var first = new DeadStretches(null, 0, Abcd, 0, FirstAt: 0, DirectAt: 0, [(50_000, null)]);
        var next = new DeadStretches(null, 0, AbcdAgain, 0, FirstAt: 100_000, DirectAt: 100_000, []);

        Assert.Equal(150_000L, first.DeadMilliseconds(0, 200_000));
        Assert.Equal(50_000L, TimeAlive.DeadMilliseconds([next, first], 0, 200_000));
        Assert.Null(TimeAlive.DeadMilliseconds([first with { FirstAt = null }, next with { FirstAt = null }], 0, 200_000));
    }

    private static (SceneLiveReadModel Scene, IRuntimeObservationSink Sink) CreateScene()
    {
        var scene = new SceneLiveReadModel(Started, new ManualTimeProvider(Started.AddMinutes(5)));
        return (scene, SceneSinkFactory.CreateForLive(scene)());
    }

    private static void Name(IRuntimeObservationSink sink, double atSeconds, int id, string name, int? server, bool isLocalPlayer = false,
        CharacterClass? characterClass = CharacterClass.Cleric) =>
        sink.AppendNickname(Source((long)(atSeconds * 1000)), id, name, characterClass: characterClass, isLocalPlayer: isLocalPlayer, originServerId: server);

    private static void Hit(IRuntimeObservationSink sink, int sourceId, int targetId, long damage, double atSeconds)
    {
        var observation = new CombatWireObservation { SkillCode = 11_000_010, Damage = damage, HitCount = 1, AttemptCount = 1 };
        sink.AppendCombatWireObservation(Source((long)(atSeconds * 1000)), sourceId, targetId, in observation);
    }

    private static PacketObservationSource Source(long offsetMilliseconds) =>
        new(Started.ToUnixTimeMilliseconds() + offsetMilliseconds, 0, 0, 0, offsetMilliseconds, default);

    private sealed class ManualTimeProvider(DateTimeOffset now) : TestTimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
