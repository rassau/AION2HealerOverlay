using Cloris.Aion2Flow.Protocol.Combat;
using Cloris.Aion2Flow.SceneRuntime;
using Cloris.Aion2Flow.SceneRuntime.Combat;
using Cloris.Aion2Flow.SceneRuntime.Identity;
using Cloris.Aion2Flow.SceneRuntime.Journal;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.SceneRuntime.Observation;
using Cloris.Aion2Flow.SceneRuntime.Stores;

namespace Cloris.Aion2Flow.Tests.SceneRuntime;

// The boss review's numbers (BossReview, build 157): a pull's damage taken by attacker and skill, as the meter's Taken column
// has it, and its deaths, as many as the meter counts, each for the attack that hit last before it.
public sealed class BossReviewTests
{
    private const int Abcd = 100, Efgh = 101, Boss = 300, BossAgain = 310, Helper = 320;
    private const int Swing = 1_990_001, Stomp = 1_990_002, Beam = 1_990_003, LifePotion = 2_011_101;
    private static readonly DateTimeOffset Started = new(2026, 12, 29, 20, 0, 0, TimeSpan.Zero);

    // Abcd takes two swings and is down 5 s after the last one: no hit seen, as neither the beam they evaded just before nor
    // the potion they took did it. Efgh has a tick of a stomp (it names only its effect), goes down to the next one, which
    // lands with a swing (the harder of the two, though the swing came last), and again to the helper's beam, which tells no
    // damage. The deaths read in two goes are those read in one.
    [Fact]
    public void Damage_Counts_By_Attack_And_A_Death_For_What_Hit_Last()
    {
        var (scene, sink) = CreateScene();
        Hit(sink, 1, Abcd, Boss, 1_000, 11_000_010);
        Hit(sink, 2, Boss, Abcd, 1_000, Swing);
        Hit(sink, 3, Boss, Abcd, 1_500, Swing);
        var tick = new CombatWireObservation
        {
            BodyResourceEffectRef = ResourceEffectRef.FromRaw(Stomp * 100 + 51), Damage = 300, HitCount = 1, AttemptCount = 1, PeriodicRelation = PeriodicEffectRelation.Target, PeriodicMode = 2,
        };
        sink.AppendCombatWireObservation(Source(3.5, 0x0538), Boss, Efgh, in tick);
        Hit(sink, 4, Boss, Efgh, 8_500, Stomp);
        Hit(sink, 4.05, Boss, Efgh, 500, Swing);
        Hp(sink, 4.05, Efgh, 0);
        var reader = new DeathReader();
        Assert.Equal([(Efgh, 4_050L)], reader.Read(Journal(scene)).Select(static death => (death.EntityId, death.At)));
        SameTimeAlive(scene, reader);

        Hp(sink, 6, Efgh, 9_000);
        Hit(sink, 7, Helper, Efgh, 0, Beam);
        Hp(sink, 7.2, Efgh, 0);
        sink.RegisterCompactValue0438(Source(7.8, 0x0438), Abcd, Helper, Beam, 3, 0, 1);
        sink.RegisterCompactValue0438(Source(7.9, 0x0438), Abcd, Abcd, LifePotion, 4, 0, 2);
        Hp(sink, 8, Abcd, 0);
        Hit(sink, 9, Efgh, Boss, 1_000, 11_000_010);

        var fight = Assert.Single(scene.CreateFrame().BossFights);
        var review = Review(scene, fight, reader);
        Assert.Equal(new Dictionary<AttackKey, AttackSum>
        {
            [new(Abcd, Boss, Swing)] = new(2_500, 2, 1_500, 0),
            [new(Abcd, 0, BossReview.NoHitSeen)] = new(0, 0, 0, 1),
            [new(Efgh, Boss, Stomp)] = new(8_800, 2, 8_500, 1),
            [new(Efgh, Boss, Swing)] = new(500, 1, 500, 0),
            [new(Efgh, Helper, Beam)] = new(0, 0, 0, 1),
        }, review);
        Assert.Equal(review, Review(scene, fight, new DeathReader()));
        SameTimeAlive(scene, reader);
        Assert.Equal((0L, 3_750L), (reader.DeadMilliseconds([Abcd], 1_000, 8_000), reader.DeadMilliseconds([Efgh], 1_000, 9_000)));
        foreach (var player in (int[])[Abcd, Efgh])
        {
            var row = fight.Snapshot.Combatants[player];
            Assert.Equal((row.DamageTakenAmount, (long)row.Deaths),
                (review.Where(sum => sum.Key.PlayerId == player).Sum(static sum => sum.Value.Damage), review.Where(sum => sum.Key.PlayerId == player).Sum(static sum => sum.Value.Deaths)));
        }
    }

    // A wipe's last deaths can come after the pull's end, his last action: Efgh's 0, 3 s after it, counts for the stomp that
    // hit them just before (the meter counts it until the boss is sent anew); Abcd's fall on the way back doesn't.
    [Fact]
    public void A_Wipes_Late_Death_Counts_And_One_On_The_Way_Back_Does_Not()
    {
        var (scene, sink) = CreateScene();
        sink.AppendNpcCode(Source(0.02), Boss, 2_301_038);
        Hit(sink, 1, Abcd, Boss, 1_000, 11_000_010);
        Hit(sink, 2, Boss, Efgh, 4_000, Swing);
        Hit(sink, 4.9, Helper, Efgh, 5_000, Stomp);
        Hp(sink, 5, Efgh, 0);
        sink.AppendNpcCode(Source(8), BossAgain, 2_301_038);
        sink.AppendNpcKind(Source(8), BossAgain, NpcKind.Boss);
        Hp(sink, 12, Abcd, 0);

        var fight = Assert.Single(scene.CreateFrame().BossFights);
        Assert.Equal((BossFightOutcome.Reset, 2_000L), (fight.Outcome, fight.Snapshot.EncounterEndTime));
        Assert.Equal(new Dictionary<AttackKey, AttackSum> { [new(Efgh, Boss, Swing)] = new(4_000, 1, 4_000, 0), [new(Efgh, Helper, Stomp)] = new(0, 0, 0, 1) },
            Review(scene, fight, new DeathReader()));
    }

    // What the review's reader counts as dead is what the meter's columns go by, for one id and for a character of both.
    private static void SameTimeAlive(SceneLiveReadModel scene, DeathReader reader)
    {
        var meter = TimeAlive.ReadAll(Journal(scene));
        foreach (var (from, to) in ((long, long)[])[(0, 400), (1_000, 4_500), (1_000, 9_000), (6_500, 7_100), (7_500, 20_000)])
        {
            Assert.Equal(meter.DeadMilliseconds(Abcd, from, to), reader.DeadMilliseconds([Abcd], from, to));
            Assert.Equal(meter.DeadMilliseconds(Efgh, from, to), reader.DeadMilliseconds([Efgh], from, to));
            Assert.Equal(TimeAlive.DeadMilliseconds([meter.Entities[Abcd], meter.Entities[Efgh]], from, to), reader.DeadMilliseconds([Abcd, Efgh, Helper], from, to));
        }
    }

    private static Dictionary<AttackKey, AttackSum> Review(SceneLiveReadModel scene, SceneBossFight fight, DeathReader reader) =>
        BossReview.Of(fight, [Abcd, Efgh], (from, to) => scene.CreateFightEvents(scene.CreateFrame().Snapshot, [Abcd, Efgh], from, to, null), reader.Read(Journal(scene)),
            new Dictionary<int, int>());

    private static SceneJournalSegment Journal(SceneLiveReadModel scene) => scene.Owner.CreateLiveTimelineSegment().CreateBoundedSnapshot();

    // Two players at 9,000 HP and a boss at full HP.
    private static (SceneLiveReadModel Scene, IRuntimeObservationSink Sink) CreateScene()
    {
        var scene = new SceneLiveReadModel(Started);
        var sink = SceneSinkFactory.CreateForLive(scene)();
        sink.AppendNickname(Source(0.01), Abcd, "Abcd", characterClass: CharacterClass.Cleric, isLocalPlayer: true);
        sink.AppendNickname(Source(0.01), Efgh, "Efgh", characterClass: CharacterClass.Elementalist);
        sink.AppendNpcKind(Source(0.02), Boss, NpcKind.Boss);
        sink.AppendNpcHp(Source(0.03), Boss, 10_000_000, 10_000_000);
        Hp(sink, 0.5, Abcd, 9_000);
        Hp(sink, 0.5, Efgh, 9_000);
        return (scene, sink);
    }

    private static void Hp(IRuntimeObservationSink sink, double atSeconds, int entityId, long hp) => sink.AppendNpcHp(Source(atSeconds, 0x008D), entityId, hp, 10_000);

    private static void Hit(IRuntimeObservationSink sink, double atSeconds, int sourceId, int targetId, long damage, int skillCode)
    {
        var observation = new CombatWireObservation { SkillCode = skillCode, Damage = damage, HitCount = 1, AttemptCount = 1 };
        sink.AppendCombatWireObservation(Source(atSeconds, 0x0438), sourceId, targetId, in observation);
    }

    private static PacketObservationSource Source(double atSeconds, ushort opcode = 0) =>
        new(Started.ToUnixTimeMilliseconds() + (long)(atSeconds * 1_000), 0, opcode, 0, (long)(atSeconds * 1_000), default);
}
