using Cloris.Aion2Flow.SceneRuntime.Combat;
using Cloris.Aion2Flow.SceneRuntime.Identity;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.SceneRuntime.Projection;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.ViewModels;

namespace Cloris.Aion2Flow.Tests.App;

public sealed class WorkflowTriggerTrackerTests
{
    // A dungeon's map fires once on arrival (not for a teleport within it, nor for a town, a Shugo Festival map or a Legion
    // airship); a boss fight fires when the first pull starts and when the last one that was on is over, also with two
    // bosses at once; a training dummy's pull fires nothing.
    [Fact]
    public void The_Live_Frames_Fire_The_Workflows_Triggers()
    {
        var triggers = new WorkflowTriggerTracker();
        var fired = new List<WorkflowTrigger>();
        void See(uint mapId, params SceneBossFight[] fights) =>
            triggers.Observe(new SceneReadModelFrame { Snapshot = Snapshot(mapId), BossFights = fights }, fired);

        See(0);
        See(1110);
        Assert.Empty(fired);
        See(600073);
        See(600073);
        Assert.Equal([WorkflowTrigger.EnteredDungeon], fired);

        fired.Clear();
        See(600073, Fight(1, BossFightOutcome.Ongoing));
        See(600073, Fight(1, BossFightOutcome.Ongoing), Fight(2, BossFightOutcome.Ongoing));
        See(600073, Fight(1, BossFightOutcome.Killed), Fight(2, BossFightOutcome.Ongoing));
        See(600073, Fight(1, BossFightOutcome.Killed), Fight(2, BossFightOutcome.Reset));
        Assert.Equal([WorkflowTrigger.BossFightStarted, WorkflowTrigger.BossFightEnded], fired);

        fired.Clear();
        See(1110, Fight(1, BossFightOutcome.Ongoing) with { IsTrainingDummy = true });
        See(510026);
        See(901);
        See(910033);
        Assert.Equal([WorkflowTrigger.EnteredDungeon], fired);
        Assert.False(WorkflowTriggerTracker.IsDungeon(200003));

        // Into another dungeon with a pull still on: it ends first, so the dungeon's scene is the one that stays.
        See(910033, Fight(1, BossFightOutcome.Ongoing));
        fired.Clear();
        See(600023);
        Assert.Equal([WorkflowTrigger.BossFightEnded, WorkflowTrigger.EnteredDungeon], fired);
    }

    // A boss fight in a PvP area (the user's wish, 7 Dec 2026): on a map where a player's spawn carried a side, or on the
    // battlefield (map 62). Judged when the fight starts, its end going by that: a side spawn arriving mid-fight leaves that
    // fight outside until the next start. The next map's registry starts without sides.
    [Fact]
    public void Boss_Fights_In_PvP_Areas_Say_So()
    {
        var triggers = new WorkflowTriggerTracker();
        var fired = new List<WorkflowTrigger>();
        void See(uint mapId, RuntimeMetadataRegistry registry, params SceneBossFight[] fights) =>
            triggers.Observe(new SceneReadModelFrame { Snapshot = Snapshot(mapId), MetadataRegistry = registry, BossFights = fights }, fired);

        var abyss = new RuntimeMetadataRegistry();
        abyss.UpsertPcMetadata(7, "Abcd", side: 2);
        See(20, abyss, Fight(1, BossFightOutcome.Ongoing));
        Assert.True(triggers.FightInPvpArea);
        See(20, abyss, Fight(1, BossFightOutcome.Killed));
        Assert.True(triggers.FightInPvpArea);
        Assert.Equal([WorkflowTrigger.BossFightStarted, WorkflowTrigger.BossFightEnded], fired);

        var field = new RuntimeMetadataRegistry();
        See(1110, field, Fight(2, BossFightOutcome.Ongoing));
        Assert.False(triggers.FightInPvpArea);
        field.UpsertPcMetadata(8, "Efgh", side: 1);
        See(1110, field, Fight(2, BossFightOutcome.Reset));
        Assert.False(triggers.FightInPvpArea);
        See(1110, field, Fight(2, BossFightOutcome.Reset), Fight(3, BossFightOutcome.Ongoing));
        Assert.True(triggers.FightInPvpArea);

        See(600073, new RuntimeMetadataRegistry());
        See(600073, new RuntimeMetadataRegistry(), Fight(4, BossFightOutcome.Ongoing));
        Assert.False(triggers.FightInPvpArea);

        See(62, new RuntimeMetadataRegistry());
        See(62, new RuntimeMetadataRegistry(), Fight(5, BossFightOutcome.Ongoing));
        Assert.True(triggers.FightInPvpArea);
        Assert.False(WorkflowTriggerTracker.IsPvpArea(new SceneReadModelFrame { Snapshot = Snapshot(20) }));
    }

    private static SceneCombatSnapshot Snapshot(uint mapId) =>
        new(Guid.Empty, SceneKind.Standard, 0, 0, mapId, 0, 0, 0, 0, [], null, EncounterSummarySnapshot.Empty, [], []);

    private static SceneBossFight Fight(int number, BossFightOutcome outcome) =>
        new(BossId: 100 + number, BossNumber: number, Attempt: 1, outcome, BossHp: 1, BossMaxHp: 1, SceneCombatSnapshot.Empty);
}
