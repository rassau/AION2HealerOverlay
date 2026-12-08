using Cloris.Aion2Flow.SceneRuntime;
using Cloris.Aion2Flow.SceneRuntime.Archive;
using Cloris.Aion2Flow.SceneRuntime.Observation;
using Cloris.Aion2Flow.SceneRuntime.Stores;

namespace Cloris.Aion2Flow.Tests.SceneRuntime;

// The details' Time alive: how long a player was dead in a stretch of the scene, from an HP update of 0 to their next one
// above 0, read from the journal live and from a history entry.
public sealed class TimeAliveTests
{
    private static readonly DateTimeOffset Started = new(2026, 12, 7, 20, 0, 0, TimeSpan.Zero);
    private const int Abcd = 300;
    private const int Efgh = 301;
    private const int Ijkl = 302;
    private const int Mnop = 303;
    private const ushort Direct = 0x008D;
    private const ushort PartyStatus = 0x1B92;
    private const ushort ForceStatus = 0x2B96;

    // 0 at 100 s, 5,000 at 160 s: a minute dead of the 200 s.
    [Fact]
    public void Dead_Until_The_Next_Hp_Above_Zero()
    {
        var (scene, sink) = CreateScene();
        Hp(sink, 20, Direct, 9_000);
        Hp(sink, 100, Direct, 0);
        Hp(sink, 120, Direct, 0);
        Hp(sink, 160, Direct, 5_000);

        Assert.Equal(60_000, Dead(scene, 0, 200_000));
    }

    // A wipe, no HP above 0 again: dead to the stretch's end.
    [Fact]
    public void A_Wipe_Counts_Dead_To_The_End()
    {
        var (scene, sink) = CreateScene();
        Hp(sink, 20, Direct, 9_000);
        Hp(sink, 150, Direct, 0);

        Assert.Equal(50_000, Dead(scene, 0, 200_000));
    }

    // Dead when the stretch starts (a boss fight pulled while they lay dead): from its start. A death and revive wholly
    // before it count nothing.
    [Fact]
    public void Dead_Before_The_Stretch_Counts_From_Its_Start()
    {
        var (scene, sink) = CreateScene();
        Hp(sink, 10, Direct, 0);
        Hp(sink, 70, Direct, 4_000);

        Assert.Equal(20_000, Dead(scene, 50_000, 150_000));
        Assert.Equal(0, Dead(scene, 80_000, 150_000));
    }

    // Party status can still show the HP from before a death (8,000 at 100.5 s): within 2 s of a direct update it's passed
    // over, so it's no revive, and neither is its 0 a second later; the direct 9,000 at 150 s is. Unheld it would read 49 s.
    [Fact]
    public void A_Stale_Status_Right_After_A_Death_Is_Passed_Over()
    {
        var (scene, sink) = CreateScene();
        Hp(sink, 100, Direct, 0);
        Hp(sink, 100.5, PartyStatus, 8_000);
        Hp(sink, 101.5, PartyStatus, 0);
        Hp(sink, 150, Direct, 9_000);

        Assert.Equal(50_000, Dead(scene, 0, 200_000));
    }

    // Out of sight only party or force status comes: it tells the death and the revive.
    [Fact]
    public void Status_Alone_Tells_A_Death_Out_Of_Sight()
    {
        var (scene, sink) = CreateScene();
        Hp(sink, 10, ForceStatus, 9_000);
        Hp(sink, 40, ForceStatus, 0);
        Hp(sink, 41, ForceStatus, 0);
        Hp(sink, 70, ForceStatus, 9_000);

        Assert.Equal(30_000, Dead(scene, 0, 100_000));
    }

    // No HP of theirs by the stretch's end is unknown, not alive throughout: someone else's HP and theirs after the end
    // don't count.
    [Fact]
    public void No_Hp_Is_Unknown()
    {
        var (scene, sink) = CreateScene();
        Hp(sink, 10, Direct, 0, Efgh);
        Hp(sink, 120, Direct, 0);

        Assert.Null(Dead(scene, 0, 100_000));
        Assert.Equal(10_000, Dead(scene, 0, 130_000));
    }

    // A death just before the end stays to the end: the revive after it doesn't count, nor a death after it.
    [Fact]
    public void Updates_After_The_End_Do_Not_Count()
    {
        var (scene, sink) = CreateScene();
        Hp(sink, 10, Direct, 9_000);
        Hp(sink, 90, Direct, 0);
        Hp(sink, 105, Direct, 9_000);
        Hp(sink, 106, Direct, 0);
        Hp(sink, 108, Direct, 9_000);

        Assert.Equal(10_000, Dead(scene, 0, 100_000));
    }

    // A history entry's journal, saved and read back, reads as the live one, party status included.
    [Fact]
    public async Task A_History_Entry_Reads_The_Same()
    {
        var (scene, sink) = CreateScene();
        sink.AppendNickname(Source(0, 0x4536), Abcd, "Abcd");
        Hp(sink, 100, Direct, 0);
        Hp(sink, 100.5, PartyStatus, 8_000);
        Hp(sink, 150, Direct, 9_000);
        Hp(sink, 180, PartyStatus, 0);

        using var file = new MemoryStream();
        await SceneArchiveFile.WriteAsync(file, [new ArchivedEncounterRecord { ScenePayload = scene.CreateArchivePayload() }], TestContext.Current.CancellationToken);
        var entry = Assert.Single(await SceneArchiveFile.ReadAsync(new MemoryStream(file.ToArray()), TestContext.Current.CancellationToken));

        Assert.Equal(70_000, Dead(scene, 0, 200_000));
        Assert.Equal(70_000, TimeAlive.DeadMilliseconds(entry.ScenePayload.TimelineSegment, Abcd, 0, 200_000, TestContext.Current.CancellationToken));
    }

    // Live, a read goes on from where the last one stopped and comes to the same as one from the start; a read of another
    // player or one that stopped early isn't gone on from.
    [Fact]
    public void A_Live_Read_Goes_On_From_Where_It_Stopped()
    {
        var (scene, sink) = CreateScene();
        Hp(sink, 10, Direct, 9_000);
        Hp(sink, 100, Direct, 0);
        var first = TimeAlive.Read(scene.Owner.CreateLiveTimelineSegment().CreateBoundedSnapshot(), Abcd, token: TestContext.Current.CancellationToken);
        Hp(sink, 100.5, PartyStatus, 8_000);
        Hp(sink, 150, Direct, 9_000);
        Hp(sink, 170, Direct, 0);
        var segment = scene.Owner.CreateLiveTimelineSegment().CreateBoundedSnapshot();

        var resumed = TimeAlive.Read(segment, Abcd, first, token: TestContext.Current.CancellationToken);

        Assert.Equal(80_000, resumed.DeadMilliseconds(0, 200_000));
        Assert.Equal(TimeAlive.DeadMilliseconds(segment, Abcd, 0, 200_000, TestContext.Current.CancellationToken), resumed.DeadMilliseconds(0, 200_000));
        Assert.Equal(50_000, resumed.DeadMilliseconds(0, 160_000));
        // It went on from the last read's stretches rather than from the start: one only that read had still counts.
        Assert.Equal(90_000, TimeAlive.Read(segment, Abcd, first with { Stretches = [(0, 10_000), .. first.Stretches] }, token: TestContext.Current.CancellationToken)
            .DeadMilliseconds(0, 200_000));
        Assert.Null(TimeAlive.Read(segment, Efgh, first, token: TestContext.Current.CancellationToken).DeadMilliseconds(0, 200_000));
        var stopped = TimeAlive.Read(segment, Abcd, until: 50_000, token: TestContext.Current.CancellationToken);
        Assert.Equal(80_000, TimeAlive.Read(segment, Abcd, stopped, token: TestContext.Current.CancellationToken).DeadMilliseconds(0, 200_000));
    }

    // Everyone's read at once (the meter's Time alive column, build 120) gives each player what a read of them alone gives:
    // Abcd's revive held back by party status, Efgh's stretch still open at the end (a wipe), Ijkl first seen at 0 and then
    // only by force status, Mnop with no HP (null); also gone on from a read made before the last of it.
    [Fact]
    public void Everyones_Read_Gives_Each_Player_Their_Own()
    {
        var token = TestContext.Current.CancellationToken;
        var (scene, sink) = CreateScene();
        Hp(sink, 10, Direct, 9_000, Efgh);
        Hp(sink, 20, Direct, 0, Ijkl);
        Hp(sink, 60, ForceStatus, 5_000, Ijkl);
        Hp(sink, 100, Direct, 0);
        Hp(sink, 100.5, PartyStatus, 8_000);
        Hp(sink, 120, Direct, 0, Efgh);
        var first = TimeAlive.ReadAll(scene.Owner.CreateLiveTimelineSegment().CreateBoundedSnapshot(), token: token);
        Hp(sink, 150, Direct, 9_000);
        Hp(sink, 170, ForceStatus, 0, Ijkl);
        var segment = scene.Owner.CreateLiveTimelineSegment().CreateBoundedSnapshot();

        var all = TimeAlive.ReadAll(segment, token: token);
        var resumed = TimeAlive.ReadAll(segment, first, token: token);

        int[] players = [Abcd, Efgh, Ijkl, Mnop];
        Assert.Equal(new long?[] { 50_000, 80_000, 40_000 + 30_000, null }, players.Select(id => all.DeadMilliseconds(id, 0, 200_000)));
        Assert.Equal(new long?[] { 40_000, 40_000, 0, null }, players.Select(id => all.DeadMilliseconds(id, 110_000, 160_000)));
        foreach (var id in players)
        {
            var own = TimeAlive.Read(segment, id, token: token);
            foreach (var read in (AllDeadStretches[])[all, resumed])
            {
                Assert.Equal(own.DeadMilliseconds(0, 200_000), read.DeadMilliseconds(id, 0, 200_000));
                Assert.Equal(own.DeadMilliseconds(110_000, 160_000), read.DeadMilliseconds(id, 110_000, 160_000));
                var entity = read.Entities.GetValueOrDefault(id);
                Assert.Equal((own.FirstAt, own.DirectAt), (entity?.FirstAt, entity?.DirectAt));
                Assert.Equal(own.Stretches, entity?.Stretches ?? []);
            }
        }

        Assert.Equal(all.NextObservationOrdinal, resumed.NextObservationOrdinal);
    }

    private static (SceneLiveReadModel Scene, IRuntimeObservationSink Sink) CreateScene()
    {
        var scene = new SceneLiveReadModel(Started);
        return (scene, SceneSinkFactory.CreateForLive(scene)());
    }

    private static long? Dead(SceneLiveReadModel scene, long from, long to) =>
        TimeAlive.DeadMilliseconds(scene.Owner.CreateLiveTimelineSegment(), Abcd, from, to, TestContext.Current.CancellationToken);

    private static void Hp(IRuntimeObservationSink sink, double atSeconds, ushort opcode, long hp, int entityId = Abcd) =>
        sink.AppendNpcHp(Source(atSeconds, opcode), entityId, hp, 10_000);

    private static PacketObservationSource Source(double atSeconds, ushort opcode) =>
        new(Started.AddSeconds(atSeconds).ToUnixTimeMilliseconds(), 0, opcode, 0, 0, default);
}
