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

    // A boss fight in a PvP area (the user's wish, 7 Dec 2026): on a PvP area's map (the Abyss, an arena or a battlefield,
    // also before any spawn there carried a side), or on a map where a player's spawn carried a side. Judged when the fight
    // starts, its end going by that: a side spawn arriving mid-fight leaves that fight outside until the next start. The
    // next map's registry starts without sides.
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
        Assert.Equal([WorkflowTrigger.EnteredPvpArea, WorkflowTrigger.BossFightStarted, WorkflowTrigger.BossFightEnded], fired);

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
        See(61, new RuntimeMetadataRegistry(), Fight(5, BossFightOutcome.Reset));
        See(61, new RuntimeMetadataRegistry(), Fight(6, BossFightOutcome.Ongoing));
        Assert.True(triggers.FightInPvpArea);
        Assert.True(WorkflowTriggerTracker.IsPvpArea(new SceneReadModelFrame { Snapshot = Snapshot(20) }));
        Assert.False(WorkflowTriggerTracker.IsPvpArea(new SceneReadModelFrame { Snapshot = Snapshot(0) }));
    }

    // Entering and leaving a PvP area (the user's wish for build 123) fire at a change of the map, as a dungeon's arrival
    // does: not from one PvP area into another (Lower to Middle Reshanta, the Abyss to a battlefield), nor for a teleport
    // within one. Departures come before arrivals, so that the arrival's scene is the one that stays.
    [Fact]
    public void PvP_Areas_Fire_On_Entering_And_Leaving()
    {
        var triggers = new WorkflowTriggerTracker();
        var fired = new List<WorkflowTrigger>();
        void See(uint mapId, params SceneBossFight[] fights) =>
            triggers.Observe(new SceneReadModelFrame { Snapshot = Snapshot(mapId), BossFights = fights }, fired);

        See(1110);
        Assert.Empty(fired);
        See(20);
        See(20);
        Assert.Equal([WorkflowTrigger.EnteredPvpArea], fired);

        fired.Clear();
        See(22);
        See(0);
        See(62);
        Assert.Empty(fired);
        See(1110);
        Assert.Equal([WorkflowTrigger.LeftPvpArea], fired);

        fired.Clear();
        See(60);
        See(600073);
        Assert.Equal([WorkflowTrigger.EnteredPvpArea, WorkflowTrigger.LeftPvpArea, WorkflowTrigger.EnteredDungeon], fired);

        // Into the Abyss with a pull still on: it ends first.
        See(600073, Fight(1, BossFightOutcome.Ongoing));
        fired.Clear();
        See(20);
        Assert.Equal([WorkflowTrigger.BossFightEnded, WorkflowTrigger.EnteredPvpArea], fired);
    }

    // The battle royale map (the Abyss Outland, 190; the user's wish, 31 Dec 2026) is a PvP area too: its own triggers come
    // after the PvP areas', so that its scene is the one that stays, and a boss fight there is one in a PvP area. Back from it
    // in the Abyss the PvP area is entered again, after the battle royale is left. An overlay started there enters both.
    [Fact]
    public void The_Battle_Royale_Map_Fires_On_Entering_And_Leaving()
    {
        var triggers = new WorkflowTriggerTracker();
        var fired = new List<WorkflowTrigger>();
        void See(uint mapId, params SceneBossFight[] fights) =>
            triggers.Observe(new SceneReadModelFrame { Snapshot = Snapshot(mapId), BossFights = fights }, fired);

        See(1110);
        See(190);
        See(0);
        See(190, Fight(1, BossFightOutcome.Ongoing));
        Assert.True(triggers.FightInPvpArea);
        Assert.Equal([WorkflowTrigger.EnteredPvpArea, WorkflowTrigger.EnteredBattleRoyale, WorkflowTrigger.BossFightStarted], fired);

        fired.Clear();
        See(600073);
        Assert.True(triggers.FightInPvpArea);
        Assert.Equal([WorkflowTrigger.BossFightEnded, WorkflowTrigger.LeftPvpArea, WorkflowTrigger.LeftBattleRoyale, WorkflowTrigger.EnteredDungeon], fired);

        See(20);
        fired.Clear();
        See(190);
        See(20);
        See(1110);
        Assert.Equal([WorkflowTrigger.EnteredBattleRoyale, WorkflowTrigger.LeftBattleRoyale, WorkflowTrigger.EnteredPvpArea, WorkflowTrigger.LeftPvpArea], fired);

        fired.Clear();
        triggers = new WorkflowTriggerTracker();
        See(190);
        Assert.Equal([WorkflowTrigger.EnteredPvpArea, WorkflowTrigger.EnteredBattleRoyale], fired);
    }

    // An overlay started inside a PvP area enters it with the first map it learns, or in the Abyss already with the first
    // spawn that carried a side while no map was known yet (the map then leaves it as usual). A known map no longer goes by
    // the sides, and no sides, no entering.
    [Fact]
    public void An_Overlay_Started_In_A_PvP_Area_Enters_It()
    {
        var fired = new List<WorkflowTrigger>();
        var sided = new RuntimeMetadataRegistry();
        sided.UpsertPcMetadata(7, "Abcd", side: 2);
        static SceneReadModelFrame Frame(uint mapId, RuntimeMetadataRegistry? registry = null) =>
            new() { Snapshot = Snapshot(mapId), MetadataRegistry = registry };

        new WorkflowTriggerTracker().Observe(Frame(62), fired);
        Assert.Equal([WorkflowTrigger.EnteredPvpArea], fired);

        fired.Clear();
        var abyss = new WorkflowTriggerTracker();
        abyss.Observe(Frame(0, new RuntimeMetadataRegistry()), fired);
        Assert.Empty(fired);
        abyss.Observe(Frame(0, sided), fired);
        abyss.Observe(Frame(0, sided), fired);
        abyss.Observe(Frame(20, sided), fired);
        Assert.Equal([WorkflowTrigger.EnteredPvpArea], fired);
        abyss.Observe(Frame(1110), fired);
        abyss.Observe(Frame(0, sided), fired);
        Assert.Equal([WorkflowTrigger.EnteredPvpArea, WorkflowTrigger.LeftPvpArea], fired);

        // Entered by the sides, then the first map known isn't a PvP area: left at once.
        fired.Clear();
        var town = new WorkflowTriggerTracker();
        town.Observe(Frame(0, sided), fired);
        town.Observe(Frame(1110), fired);
        Assert.Equal([WorkflowTrigger.EnteredPvpArea, WorkflowTrigger.LeftPvpArea], fired);
    }

    // The PvP areas' maps: the Abyss (20-23, again as 130-133), the arenas (60, 61) and the battlefields (62-64); not the
    // Pantheon (50), the Abyss Rift Zone (160), the Abyss Corridor (504001) or a map not known yet.
    [Theory]
    [InlineData(20u, true)]
    [InlineData(23u, true)]
    [InlineData(60u, true)]
    [InlineData(64u, true)]
    [InlineData(130u, true)]
    [InlineData(133u, true)]
    [InlineData(190u, true)]
    [InlineData(0u, false)]
    [InlineData(19u, false)]
    [InlineData(24u, false)]
    [InlineData(50u, false)]
    [InlineData(59u, false)]
    [InlineData(65u, false)]
    [InlineData(129u, false)]
    [InlineData(134u, false)]
    [InlineData(160u, false)]
    [InlineData(189u, false)]
    [InlineData(191u, false)]
    [InlineData(504001u, false)]
    public void Which_Maps_Are_PvP_Areas(uint mapId, bool pvp) => Assert.Equal(pvp, WorkflowTriggerTracker.IsPvpMap(mapId));

    // The dungeons' maps: 600000-699999, the tiered instances (910000-919999) and the Abyss Corridor (503001-503010,
    // 504001-504014), a solo dungeon (the user, 10 Dec 2026); not the Shugo Festival's maps around it, a town, a Legion
    // airship or the Abyss.
    [Theory]
    [InlineData(600000u, true)]
    [InlineData(699999u, true)]
    [InlineData(910033u, true)]
    [InlineData(503001u, true)]
    [InlineData(503010u, true)]
    [InlineData(504001u, true)]
    [InlineData(504014u, true)]
    [InlineData(502001u, false)]
    [InlineData(503000u, false)]
    [InlineData(503011u, false)]
    [InlineData(504000u, false)]
    [InlineData(504015u, false)]
    [InlineData(510001u, false)]
    [InlineData(1110u, false)]
    [InlineData(901u, false)]
    [InlineData(20u, false)]
    public void Which_Maps_Are_Dungeons(uint mapId, bool dungeon) => Assert.Equal(dungeon, WorkflowTriggerTracker.IsDungeon(mapId));

    // Into the Abyss Corridor from the Abyss: the PvP area is left, then the dungeon entered; back in the Abyss the PvP area
    // is entered again.
    [Fact]
    public void The_Abyss_Corridor_Is_A_Dungeon_Between_Two_Visits_To_The_Abyss()
    {
        var triggers = new WorkflowTriggerTracker();
        var fired = new List<WorkflowTrigger>();
        void See(uint mapId) => triggers.Observe(new SceneReadModelFrame { Snapshot = Snapshot(mapId) }, fired);

        See(20);
        fired.Clear();
        See(504001);
        Assert.Equal([WorkflowTrigger.LeftPvpArea, WorkflowTrigger.EnteredDungeon], fired);

        fired.Clear();
        See(20);
        Assert.Equal([WorkflowTrigger.EnteredPvpArea], fired);
    }

    private static SceneCombatSnapshot Snapshot(uint mapId) =>
        new(Guid.Empty, SceneKind.Standard, 0, 0, mapId, 0, 0, 0, 0, [], null, EncounterSummarySnapshot.Empty, [], []);

    private static SceneBossFight Fight(int number, BossFightOutcome outcome) =>
        new(BossId: 100 + number, BossNumber: number, Attempt: 1, outcome, BossHp: 1, BossMaxHp: 1, SceneCombatSnapshot.Empty);
}
