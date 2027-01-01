using Cloris.Aion2Flow.SceneRuntime.Identity;
using Cloris.Aion2Flow.SceneRuntime.Journal;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.SceneRuntime.Observation;
using Cloris.Aion2Flow.SceneRuntime.Stores;
using Cloris.Aion2Flow.Services;

namespace Cloris.Aion2Flow.Tests.SceneRuntime;

public sealed class SceneIdentityTests
{
    [Fact]
    public void SceneIdentityScope_StoresSortedFrozenMappings()
    {
        var builder = new SceneIdentityScopeBuilder();
        builder.Reset(2);
        builder.AddPcMetadata(new PcMetadata(300, "Player B", Faction.Light, LegionName: "Aether"));
        builder.AddPcMetadata(new PcMetadata(100, "Player A"));
        builder.AddNpcCode(9002, 2_100_351);
        builder.AddNpcCode(9001, 2_100_350);
        builder.AddMapCode(515552, 200003);

        var scope = builder.ToScope();

        Assert.Equal([100, 300], scope.PcMetadataAsSpan().ToArray().Select(static entry => entry.EntityId));
        Assert.True(scope.TryGetPcMetadata(300, out var pc));
        Assert.Equal("Player B", pc.Nickname);
        Assert.Equal(Faction.Light, pc.Faction);
        Assert.Equal("Aether", pc.LegionName);
        Assert.True(scope.TryGetNpcCode(9001, out var npcCode));
        Assert.Equal(2_100_350, npcCode);
        Assert.True(scope.TryGetMapCode(515552, out var mapCode));
        Assert.Equal(200003u, mapCode);
    }

    [Fact]
    public void SceneIdentityResolver_UsesSceneScopeBeforeGlobalRegistry()
    {
        const int entityId = 9002;
        var registry = new RuntimeMetadataRegistry();
        registry.UpsertPcMetadata(100, "Global Player", Faction.Dark);
        registry.UpsertNpcCode(entityId, 2_100_350);

        var builder = new SceneIdentityScopeBuilder();
        builder.AddPcMetadata(new PcMetadata(100, "Scoped Player", Faction.Light));
        builder.AddNpcCode(entityId, 2_100_351);
        var resolver = new SceneIdentityResolver(builder.ToScope(), registry);

        Assert.True(resolver.TryGetPcMetadata(100, out var pc));
        Assert.Equal("Scoped Player", pc.Nickname);
        Assert.Equal(Faction.Light, pc.Faction);
        Assert.True(resolver.TryGetNpcCode(entityId, out var npcCode));
        Assert.Equal(2_100_351, npcCode);
    }

    [Fact]
    public void SceneIdentityResolver_FallsBackToGlobalRegistryForLiveEmptyScope()
    {
        var registry = new RuntimeMetadataRegistry();
        registry.UpsertPcMetadata(100, "Live Player", Faction.Light);
        registry.UpsertNpcCode(9001, 2_100_350);

        var resolver = new SceneIdentityResolver(SceneIdentityScope.Empty, registry);

        Assert.True(resolver.TryGetPcMetadata(100, out var pc));
        Assert.Equal("Live Player", pc.Nickname);
        Assert.Equal(Faction.Light, pc.Faction);
        Assert.True(resolver.TryGetNpcCode(9001, out var npcCode));
        Assert.Equal(2_100_350, npcCode);
    }

    [Fact]
    public void DomainEventApplier_PreservesFactionInRuntimeMetadataRegistry()
    {
        var entities = new EntityStore();
        var boundary = new SceneBoundaryStore();
        var registry = new RuntimeMetadataRegistry();
        var applier = new DomainEventApplier(entities, boundary, registry, new CombatStore());

        ApplyState(applier, 100, new StateObservation(100, StateCodes.PlayerIdentity, 0, 0, 0, "Perigee", Faction.Light));

        Assert.True(registry.TryGetPcMetadata(100, out var metadata));
        Assert.Equal("Perigee", metadata.Nickname);
        Assert.Equal(Faction.Light, metadata.Faction);
    }

    [Fact]
    public void DomainEventApplier_PreservesLocalPlayerInRuntimeMetadataRegistry()
    {
        var entities = new EntityStore();
        var boundary = new SceneBoundaryStore();
        var registry = new RuntimeMetadataRegistry();
        var applier = new DomainEventApplier(entities, boundary, registry, new CombatStore());

        ApplyState(applier, 100, new StateObservation(100, StateCodes.PlayerIdentity, 0, 0, 0, "Perigee", Faction.Light, CharacterClass.Elementalist, IsLocalPlayer: true));
        ApplyState(applier, 100, new StateObservation(100, StateCodes.PlayerIdentity, 0, 0, 0, "Perigee", Faction.Light));

        Assert.True(registry.TryGetPcMetadata(100, out var metadata));
        Assert.True(metadata.IsLocalPlayer);
        Assert.Equal(CharacterClass.Elementalist, metadata.CharacterClass);
    }

    [Fact]
    public void DomainEventApplier_PreservesLegionNameInRuntimeMetadataRegistry()
    {
        var entities = new EntityStore();
        var boundary = new SceneBoundaryStore();
        var registry = new RuntimeMetadataRegistry();
        var applier = new DomainEventApplier(entities, boundary, registry, new CombatStore());

        ApplyState(applier, 100, new StateObservation(100, StateCodes.PlayerIdentity, 0, 0, 0, "Perigee", Faction.Light, LegionName: "Aether"));
        ApplyState(applier, 100, new StateObservation(100, StateCodes.PlayerIdentity, 0, 0, 0, "Perigee", Faction.Light));

        Assert.True(registry.TryGetPcMetadata(100, out var metadata));
        Assert.Equal("Aether", metadata.LegionName);
    }

    // A spawn's side, rank, combat power and gear score (the PlayerIdentity state's Value0, Value1 and DetailRaw, the gear
    // score in its high 32 bits since build 133; made-up values) stay through the identity packets that send none, until
    // another spawn brings its own. A journal from before build 133 holds the combat power alone: no gear score.
    [Fact]
    public void A_Spawns_Side_Rank_Combat_Power_And_Gear_Score_Stay_Until_A_Spawn_Brings_New_Ones()
    {
        var registry = new RuntimeMetadataRegistry();
        var applier = new DomainEventApplier(new EntityStore(), new SceneBoundaryStore(), registry, new CombatStore());

        ApplyState(applier, 100, new StateObservation(100, StateCodes.PlayerIdentity, 1, 5, 192_378 | 2_860L << 32, "Efgh"));
        Assert.Equal((1, 5, 192_378, 2_860), Spawned(100));
        ApplyState(applier, 100, new StateObservation(100, StateCodes.PlayerIdentity, 0, 0, 0, "Efgh"));
        Assert.Equal((1, 5, 192_378, 2_860), Spawned(100));
        ApplyState(applier, 100, new StateObservation(100, StateCodes.PlayerIdentity, 2, 4, 200_000 | 2_901L << 32, "Efgh"));
        Assert.Equal((2, 4, 200_000, 2_901), Spawned(100));
        ApplyState(applier, 200, new StateObservation(200, StateCodes.PlayerIdentity, 1, 5, 192_378, "Ijkl"));
        Assert.Equal((1, 5, 192_378, 0), Spawned(200));

        (int, int, int, int) Spawned(int id) => registry.TryGetPcMetadata(id, out var player) ? (player.Side, player.Rank, player.CombatPower, player.GearScore) : default;
    }

    // Your combat power by your id alone (0x5636; the user's wish, 16 Dec 2026), through the applier, is a number for the
    // player the scene has and nothing else: for another id (a late one on the map before's connection) no player, no
    // metadata and not the next map's own id. Nor does it claim the map before's id carried over, which a stranger's name
    // still takes from you (PlayerKnownByIdTests).
    [Fact]
    public void Your_Combat_Power_By_Id_Alone_Goes_Only_To_The_Player_The_Scene_Has()
    {
        var entities = new EntityStore();
        var registry = new RuntimeMetadataRegistry();
        var applier = new DomainEventApplier(entities, new SceneBoundaryStore(), registry, new CombatStore());
        ApplyState(applier, 4507, new StateObservation(4507, StateCodes.PlayerIdentity, 0, 0, 0, "Abcd", IsLocalPlayer: true, OriginServerId: 1001));

        ApplyState(applier, 5012, Power(5012, 250_000));
        Assert.False(registry.TryGetPcMetadata(5012, out _));
        Assert.False(entities.TryGet(5012, out var other) && other.IsPlayer);
        Assert.Equal(4507, new RuntimeMetadataRegistry(registry.CreateContinuity()).LocalPlayerEntityId);

        ApplyState(applier, 4507, Power(4507, 192_378 | 2_860L << 32));
        Assert.True(registry.TryGetPcMetadata(4507, out var you));
        Assert.Equal(("Abcd", 192_378, 2_860), (you.Nickname, you.CombatPower, you.GearScore));

        var previousMap = new RuntimeMetadataRegistry();
        previousMap.UpsertPcMetadata(4507, string.Empty, isLocalPlayer: true);
        var next = new RuntimeMetadataRegistry(previousMap.CreateContinuity());
        ApplyState(new DomainEventApplier(new EntityStore(), new SceneBoundaryStore(), next, new CombatStore()), 4507, Power(4507, 192_378));
        Assert.True(next.TryGetPcMetadata(4507, out var carried));
        Assert.Equal(192_378, carried.CombatPower);
        next.UpsertPcMetadata(4507, "Efgh", originServerId: 1002);
        Assert.Equal(0, next.LocalPlayerEntityId);

        static StateObservation Power(int entityId, long detailRaw) => new(entityId, StateCodes.PlayerIdentity, 0, 0, detailRaw, string.Empty, IsLocalPlayer: true);
    }

    // Your side in a PvP area (made-up players, Abcd you on server 2304): nothing from a player of another server, nor
    // from one of yours alone or a tie (the server-only scan can misread a server); the side most of your server's
    // players are on once two agree; a party member's side before all (made up to show the order).
    [Fact]
    public void Your_Side_Comes_From_Your_Group_Then_From_Most_Players_Of_Your_Server()
    {
        var registry = new RuntimeMetadataRegistry();
        registry.UpsertPcMetadata(100, "Abcd", isLocalPlayer: true, originServerId: 2304);

        registry.UpsertPcMetadata(200, "Efgh", originServerId: 2303, side: 1);
        Assert.Equal(0, registry.LocalPlayerSide());
        registry.UpsertPcMetadata(300, "Ijkl", originServerId: 2304, side: 2);
        Assert.Equal(0, registry.LocalPlayerSide());
        registry.UpsertPcMetadata(400, "Qrst", originServerId: 2304, side: 1);
        Assert.Equal(0, registry.LocalPlayerSide());
        registry.UpsertPcMetadata(500, "Mnop", originServerId: 2304, side: 2);
        Assert.Equal(2, registry.LocalPlayerSide());
        registry.UpsertPlayerGroupMembership(400, PlayerGroupMembership.Party(1));
        Assert.Equal(1, registry.LocalPlayerSide());
    }

    // A spawn that carried a side marks the map a PvP area (WorkflowTriggerTracker.IsPvpArea): not one without, nor your own
    // character's; the registry's Clear forgets it.
    [Fact]
    public void A_Side_Spawn_Marks_The_Map_A_PvP_Area()
    {
        var registry = new RuntimeMetadataRegistry();
        var applier = new DomainEventApplier(new EntityStore(), new SceneBoundaryStore(), registry, new CombatStore());
        Assert.False(registry.SidesSeen);

        registry.UpsertPcMetadata(100, "Abcd", isLocalPlayer: true, originServerId: 2304);
        ApplyState(applier, 200, new StateObservation(200, StateCodes.PlayerIdentity, 0, 0, 0, "Efgh"));
        Assert.False(registry.SidesSeen);
        ApplyState(applier, 300, new StateObservation(300, StateCodes.PlayerIdentity, 1, 5, 192_378, "Ijkl"));
        Assert.True(registry.SidesSeen);
        ApplyState(applier, 300, new StateObservation(300, StateCodes.PlayerIdentity, 0, 0, 0, "Ijkl"));
        Assert.True(registry.SidesSeen);

        registry.Clear();
        Assert.False(registry.SidesSeen);
    }

    // Party rows make a PartyMember, force rows a ForceMember, both a PartyMember (b123: party rows named every member of
    // your party and no one else in 13 force scenes); your own rows make you none. Made-up names: Abcd is you, Efgh of your
    // party in the force, Ijkl of its third party.
    [Fact]
    public void RuntimeMetadataRegistry_PlayerGroupMembership_ComputesLocalRelations()
    {
        var registry = new RuntimeMetadataRegistry();
        registry.UpsertPcMetadata(100, "Abcd", isLocalPlayer: true);
        registry.UpsertPcMetadata(200, "Efgh");
        registry.UpsertPcMetadata(300, "Ijkl");

        registry.UpsertPlayerGroupMembership(100, PlayerGroupMembership.Party(1));
        registry.UpsertPlayerGroupMembership(100, PlayerGroupMembership.Force(0, 1, 1));
        registry.UpsertPlayerGroupMembership(200, PlayerGroupMembership.Party(2));
        registry.UpsertPlayerGroupMembership(200, PlayerGroupMembership.Force(0, 1, 2));
        registry.UpsertPlayerGroupMembership(300, PlayerGroupMembership.Force(0, 3, 1));

        Assert.True(registry.TryGetPcMetadata(100, out var self));
        Assert.True(registry.TryGetPcMetadata(200, out var sameParty));
        Assert.True(registry.TryGetPcMetadata(300, out var otherSquad));
        Assert.Equal(PlayerGroupRelation.Unknown, self.GroupRelation);
        Assert.Equal(PlayerGroupRelation.PartyMember, sameParty.GroupRelation);
        Assert.Equal(PlayerGroupRelation.ForceMember, otherSquad.GroupRelation);

        registry.UpsertPlayerGroupMembership(300, PlayerGroupMembership.Party(4));
        Assert.True(registry.TryGetPcMetadata(300, out otherSquad));
        Assert.Equal(PlayerGroupRelation.PartyMember, otherSquad.GroupRelation);

        registry.UpsertPlayerGroupMembership(300, PlayerGroupMembership.Force(0, 3, 1));
        Assert.True(registry.TryGetPcMetadata(300, out otherSquad));
        Assert.Equal(PlayerGroupRelation.PartyMember, otherSquad.GroupRelation);
    }

    // The ids the UI goes through are the dictionary's, players a group packet named before their name came too.
    [Fact]
    public void RuntimeMetadataRegistry_PcEntityIds_AreThePlayersKnown()
    {
        var previousMap = new RuntimeMetadataRegistry();
        previousMap.UpsertPcMetadata(100, "Self", isLocalPlayer: true, originServerId: 2001);
        previousMap.UpsertPcMetadata(150, "Left Behind");
        var registry = new RuntimeMetadataRegistry(previousMap.CreateContinuity());
        Assert.Equal([100], registry.PcEntityIds.ToArray());
        registry.UpsertPcMetadata(200, "Same Party");
        registry.UpsertPcMetadata(200, "Same Party", characterClass: CharacterClass.Cleric);
        registry.UpsertPlayerGroupMembership(100, PlayerGroupMembership.Force(0, 1, 1));
        registry.UpsertPlayerGroupMembership(300, PlayerGroupMembership.Force(0, 1, 2));
        registry.UpsertPcMetadata(400, "Other", isLocalPlayer: true);
        registry.UpsertNpcCode(500, 2_000_001);

        Assert.Equal([100, 200, 300, 400], registry.PcEntityIds.ToArray().Order());
        Assert.Equal(registry.PcMetadataByEntityId.Keys.Order(), registry.PcEntityIds.ToArray().Order());

        registry.Clear();
        Assert.True(registry.PcEntityIds.IsEmpty);
    }

    // Hostile: a player who fought you or a member of your party or force, either way, by membership as it stands when
    // asked. One who fought a player who joins your force later is hostile from then on, a hostile player who joins your
    // party is no longer; you, your members and one who fought only others never are. Clear forgets the fights.
    [Fact]
    public void RuntimeMetadataRegistry_IsHostile_GoesByFightsWithYouOrYourGroupAsItStandsNow()
    {
        var registry = new RuntimeMetadataRegistry();
        registry.UpsertPcMetadata(100, "Abcd", isLocalPlayer: true);
        foreach (var (id, name) in new[] { (200, "Efgh"), (300, "Ijkl"), (400, "Mnop"), (500, "Qrst"), (600, "Uvwx") })
            registry.UpsertPcMetadata(id, name);
        registry.UpsertPlayerGroupMembership(200, PlayerGroupMembership.Party(1));
        registry.ObserveFight(300, 100);
        registry.ObserveFight(200, 400);
        registry.ObserveFight(500, 600);
        int[] players = [100, 200, 300, 400, 500, 600, 700];

        Assert.Equal([300, 400], players.Where(registry.IsHostile));

        registry.UpsertPlayerGroupMembership(600, PlayerGroupMembership.Force(0, 0, 2));
        registry.UpsertPlayerGroupMembership(300, PlayerGroupMembership.Party(2));
        Assert.Equal([400, 500], players.Where(registry.IsHostile));

        registry.Clear();
        registry.UpsertPcMetadata(100, "Abcd", isLocalPlayer: true);
        registry.UpsertPcMetadata(400, "Mnop");
        registry.UpsertPcMetadata(200, "Efgh");
        registry.UpsertPlayerGroupMembership(200, PlayerGroupMembership.Party(1));
        Assert.False(registry.IsHostile(400));
    }

    [Fact]
    public void RuntimeMetadataRegistry_LocalPlayerMetadata_RecalculatesExistingGroupRelations()
    {
        var registry = new RuntimeMetadataRegistry();
        registry.UpsertPcMetadata(100, "Self", originServerId: 2001);
        registry.UpsertPcMetadata(200, "Same Party");
        registry.UpsertPcMetadata(300, "Other Squad");

        registry.UpsertPlayerGroupProfile(2001, "Self", PlayerGroupMembership.Party(5));
        registry.UpsertPlayerGroupMembership(100, PlayerGroupMembership.Force(0, 2, 1));
        registry.UpsertPlayerGroupMembership(200, PlayerGroupMembership.Party(2));
        registry.UpsertPlayerGroupMembership(200, PlayerGroupMembership.Force(0, 2, 2));
        registry.UpsertPlayerGroupMembership(300, PlayerGroupMembership.Force(0, 3, 1));
        Assert.True(registry.TryGetPcMetadata(100, out var preLocalSelf));
        Assert.Equal(PlayerGroupRelation.PartyMember, preLocalSelf.GroupRelation);

        registry.UpsertPcMetadata(100, "Self", isLocalPlayer: true, originServerId: 2001);

        Assert.True(registry.TryGetPcMetadata(100, out var self));
        Assert.True(registry.TryGetPcMetadata(200, out var sameParty));
        Assert.True(registry.TryGetPcMetadata(300, out var otherSquad));
        Assert.Equal(PlayerGroupRelation.Unknown, self.GroupRelation);
        Assert.Equal(PlayerGroupRelation.PartyMember, sameParty.GroupRelation);
        Assert.Equal(PlayerGroupRelation.ForceMember, otherSquad.GroupRelation);
    }

    [Fact]
    public void RuntimeMetadataRegistry_DirectForceProfile_MarksForceMemberWithoutLocalForceRow()
    {
        var registry = new RuntimeMetadataRegistry();
        registry.UpsertPcMetadata(100, "Self", isLocalPlayer: true);
        registry.UpsertPcMetadata(200, "Force");

        registry.UpsertPlayerGroupMembership(200, PlayerGroupMembership.Force(0, 0, 2));

        Assert.True(registry.TryGetPcMetadata(200, out var forceMember));
        Assert.Equal(PlayerGroupRelation.ForceMember, forceMember.GroupRelation);
    }

    [Fact]
    public void RuntimeMetadataRegistry_PlayerGroupProfile_ResolvesWhenMatchingPcMetadataArrives()
    {
        var registry = new RuntimeMetadataRegistry();

        registry.UpsertPlayerGroupProfile(2002, "浮屠", PlayerGroupMembership.Party(5));
        registry.UpsertPcMetadata(9551, "浮屠", originServerId: 2002);

        Assert.True(registry.TryGetPcMetadata(9551, out var partyMember));
        Assert.Equal(PlayerGroupRelation.PartyMember, partyMember.GroupRelation);
    }

    [Fact]
    public void RuntimeMetadataRegistry_PlayerGroupProfile_ResolvesForceWhenMatchingPcMetadataArrives()
    {
        var registry = new RuntimeMetadataRegistry();

        registry.UpsertPlayerGroupProfile(2005, "折柳", PlayerGroupMembership.Force(0, 0, 2));
        registry.UpsertPcMetadata(1339, "折柳", originServerId: 2005);

        Assert.True(registry.TryGetPcMetadata(1339, out var forceMember));
        Assert.Equal(PlayerGroupRelation.ForceMember, forceMember.GroupRelation);
    }

    [Fact]
    public void RuntimeMetadataRegistry_PlayerGroupProfile_DoesNotDowngradePartyProfileToForce()
    {
        var registry = new RuntimeMetadataRegistry();

        registry.UpsertPlayerGroupProfile(2006, "娜烏西卡", PlayerGroupMembership.Force(0, 0, 5));
        registry.UpsertPlayerGroupProfile(2006, "娜烏西卡", PlayerGroupMembership.Party(5));
        registry.UpsertPlayerGroupProfile(2006, "娜烏西卡", PlayerGroupMembership.Force(0, 0, 5));
        registry.UpsertPcMetadata(7740, "娜烏西卡", originServerId: 2006);

        Assert.True(registry.TryGetPcMetadata(7740, out var partyMember));
        Assert.Equal(PlayerGroupRelation.PartyMember, partyMember.GroupRelation);
    }

    [Fact]
    public void RuntimeMetadataRegistry_Continuity_RehydratesLocalAndGroupProfilesAcrossEntityIds()
    {
        var source = new RuntimeMetadataRegistry();
        source.UpsertPcMetadata(
            100,
            "Self",
            Faction.Light,
            CharacterClass.Cleric,
            isLocalPlayer: true,
            originServerId: 2001);
        source.UpsertPcMetadata(200, "Ally", originServerId: 2002);
        source.UpsertPlayerGroupMembership(200, PlayerGroupMembership.Party(2));

        var continuity = source.CreateContinuity();
        var next = new RuntimeMetadataRegistry(continuity);

        Assert.True(next.TryGetPcMetadata(100, out var carriedLocal));
        Assert.True(carriedLocal.IsLocalPlayer);
        Assert.Equal(CharacterClass.Cleric, carriedLocal.CharacterClass);

        next.UpsertPcMetadata(300, "Self", Faction.Light, originServerId: 2001);
        next.UpsertPcMetadata(400, "Ally", originServerId: 2002);

        Assert.True(next.TryGetPcMetadata(300, out var local));
        Assert.True(local.IsLocalPlayer);
        Assert.False(next.TryGetPcMetadata(100, out var staleLocal) && staleLocal.IsLocalPlayer);
        Assert.True(next.TryGetPcMetadata(400, out var ally));
        Assert.Equal(PlayerGroupRelation.PartyMember, ally.GroupRelation);
    }

    [Fact]
    public void RuntimeMetadataRegistry_Continuity_DemotesStaleEntityWhenIdentityChanges()
    {
        var source = new RuntimeMetadataRegistry();
        source.UpsertPcMetadata(100, "Self", isLocalPlayer: true, originServerId: 2001);
        var next = new RuntimeMetadataRegistry(source.CreateContinuity());

        next.UpsertPcMetadata(100, "Other", originServerId: 2002);
        next.UpsertPcMetadata(300, "Self", originServerId: 2001);

        Assert.True(next.TryGetPcMetadata(100, out var other));
        Assert.False(other.IsLocalPlayer);
        Assert.True(next.TryGetPcMetadata(300, out var local));
        Assert.True(local.IsLocalPlayer);
    }

    // One who left your party (a PlayerGroupLeft entry, through the applier) stays a member of the map they left, for its
    // meter and fights, but their server and name aren't carried on, nor written back by a later identity packet of theirs
    // on that map. On the next map they are no member at their spawn, the one who stayed is; a group packet naming them a
    // member makes them one again, carried on from then. Made-up players of server 1001.
    [Fact]
    public void A_Leaver_Stays_A_Member_Of_Their_Map_But_Is_Carried_To_No_Later_One()
    {
        var registry = new RuntimeMetadataRegistry();
        var applier = new DomainEventApplier(new EntityStore(), new SceneBoundaryStore(), registry, new CombatStore());
        registry.UpsertPcMetadata(7601, "Efgh", originServerId: 1001);
        registry.UpsertPcMetadata(7602, "Ijkl", originServerId: 1001);
        registry.UpsertPlayerGroupMembership(7601, PlayerGroupMembership.Party(1));
        registry.UpsertPlayerGroupMembership(7602, PlayerGroupMembership.Party(2));

        ApplyState(applier, 7601, new StateObservation(7601, StateCodes.PlayerGroupLeft, 0, 0, 0, "Efgh"));
        Assert.Equal(PlayerGroupRelation.PartyMember, RelationOf(registry, 7601));
        registry.UpsertPcMetadata(7601, "Efgh", originServerId: 1001, legionName: "Qrst");
        Assert.Equal(["Ijkl"], Carried(registry));

        var next = new RuntimeMetadataRegistry(registry.CreateContinuity());
        next.UpsertPcMetadata(7701, "Efgh", originServerId: 1001);
        next.UpsertPcMetadata(7702, "Ijkl", originServerId: 1001);
        Assert.Equal((PlayerGroupRelation.Unknown, PlayerGroupRelation.PartyMember), (RelationOf(next, 7701), RelationOf(next, 7702)));

        next.UpsertPlayerGroupMembership(7701, PlayerGroupMembership.Party(1));
        Assert.Equal(PlayerGroupRelation.PartyMember, RelationOf(next, 7701));
        var after = new RuntimeMetadataRegistry(next.CreateContinuity());
        after.UpsertPcMetadata(7801, "Efgh", originServerId: 1001);
        Assert.Equal(PlayerGroupRelation.PartyMember, RelationOf(after, 7801));
    }

    // A leaver met on a later map is marked before their name comes (their spawn's PlayerGroupLeft comes first): the carried
    // membership of their server and name isn't applied to them, and goes.
    [Fact]
    public void A_Leaver_Marked_Before_Their_Name_Gets_No_Carried_Membership()
    {
        var map = new RuntimeMetadataRegistry();
        map.UpsertPlayerGroupProfile(1001, "Efgh", PlayerGroupMembership.Party(2));
        var registry = new RuntimeMetadataRegistry(map.CreateContinuity());

        registry.MarkPlayerGroupLeft(7611, "");
        registry.UpsertPcMetadata(7611, "Efgh", originServerId: 1001);

        Assert.Equal(PlayerGroupRelation.Unknown, RelationOf(registry, 7611));
        Assert.Empty(Carried(registry));
    }

    // A leave by name alone (no entity on this map the capture knew) drops that name on every server: until build 168 a spawn
    // could give another server than the rows. Whoever goes by it here (Efgh, 7622) stays a member of this map, but a later identity
    // packet of theirs here (their legion's) writes it back no more. You (Abcd) are never one who left, though rows read
    // before your own-character packet can say so.
    [Fact]
    public void A_Leave_By_Name_Drops_That_Name_On_Every_Server()
    {
        var registry = new RuntimeMetadataRegistry();
        registry.UpsertPcMetadata(7621, "Abcd", isLocalPlayer: true, originServerId: 1001);
        registry.UpsertPcMetadata(7622, "Efgh", originServerId: 1001);
        registry.UpsertPlayerGroupMembership(7622, PlayerGroupMembership.Party(1));
        registry.UpsertPlayerGroupProfile(1001, "Abcd", PlayerGroupMembership.Party(3));
        registry.UpsertPlayerGroupProfile(1001, "Efgh", PlayerGroupMembership.Party(1));
        registry.UpsertPlayerGroupProfile(2001, "Efgh", PlayerGroupMembership.Party(1));
        registry.UpsertPlayerGroupProfile(1001, "Ijkl", PlayerGroupMembership.Party(2));

        registry.MarkPlayerGroupLeft(0, "Efgh");
        registry.MarkPlayerGroupLeft(7621, "");
        registry.UpsertPcMetadata(7622, "Efgh", originServerId: 1001, legionName: "Mnop");

        Assert.Equal(["Abcd", "Ijkl"], Carried(registry));
        Assert.Equal(PlayerGroupRelation.PartyMember, RelationOf(registry, 7622));
    }

    // A force row's party number (b124, PcMetadata.Party) stays over force status and a tie (no number) and a party row,
    // which make the relation as they did; another force row's number replaces it, without moving GroupRevision (numbers
    // decide no one's UHS); named as another player, the id loses it with its group rows. Made-up names: Abcd is you.
    [Fact]
    public void A_Force_Rows_Party_Number_Stays_Over_Force_Status_And_A_Tie()
    {
        var registry = new RuntimeMetadataRegistry();
        registry.UpsertPcMetadata(7631, "Abcd", isLocalPlayer: true);
        registry.UpsertPcMetadata(7632, "Efgh");
        registry.UpsertPlayerGroupMembership(7632, PlayerGroupMembership.Force(0, 2, 1));
        Assert.Equal((PlayerGroupRelation.ForceMember, (byte)2), Player(registry, 7632));

        registry.UpsertPlayerGroupMembership(7632, PlayerGroupMembership.Force(0, 0, 0));
        registry.UpsertPlayerGroupMembership(7632, PlayerGroupMembership.Party(3));
        Assert.Equal((PlayerGroupRelation.PartyMember, (byte)2), Player(registry, 7632));

        var (groupRevision, revision) = (registry.GroupRevision, registry.Revision);
        registry.UpsertPlayerGroupMembership(7632, PlayerGroupMembership.Force(0, 3, 1));
        Assert.Equal((PlayerGroupRelation.PartyMember, (byte)3), Player(registry, 7632));
        Assert.Equal(groupRevision, registry.GroupRevision);
        Assert.NotEqual(revision, registry.Revision);

        registry.UpsertPcMetadata(7632, "Ijkl");
        Assert.Equal((PlayerGroupRelation.Unknown, (byte)0), Player(registry, 7632));
    }

    // Numbers ride no profile (server and name; GroupLeaves carries them): a force profile with one, applied when the name
    // comes, gives the id none; nor does the next map's registry carry any (CreateContinuity), not even yours; only a map
    // that starts with no map scope and no combat yet keeps the registry whole, numbers too (SceneSinkFactory's
    // StartMapContext).
    [Fact]
    public void No_Party_Number_Comes_From_A_Profile_Or_Crosses_To_The_Next_Map()
    {
        var registry = new RuntimeMetadataRegistry();
        registry.UpsertPlayerGroupProfile(1001, "Mnop", PlayerGroupMembership.Force(0, 4, 1));
        registry.UpsertPcMetadata(7651, "Mnop", originServerId: 1001);
        Assert.Equal((PlayerGroupRelation.ForceMember, (byte)0), Player(registry, 7651));

        registry.UpsertPcMetadata(7650, "Abcd", isLocalPlayer: true, originServerId: 1001);
        registry.UpsertPlayerGroupMembership(7650, PlayerGroupMembership.Force(0, 1, 1));
        registry.UpsertPcMetadata(7652, "Efgh", originServerId: 1001);
        registry.UpsertPlayerGroupMembership(7652, PlayerGroupMembership.Force(0, 2, 1));
        Assert.Equal([(byte)1, (byte)2], ((int[])[7650, 7652]).Select(id => Player(registry, id).Item2));

        var next = new RuntimeMetadataRegistry(registry.CreateContinuity());
        next.UpsertPcMetadata(7752, "Efgh", originServerId: 1001);
        Assert.Equal((PlayerGroupRelation.ForceMember, (byte)0), Player(next, 7752));
        Assert.True(next.TryGetPcMetadata(7650, out var you) && you.IsLocalPlayer);
        Assert.Equal(0, you.Party);
    }

    // Your id gets a party row and a force row with your number (GroupLeaves.OwnEntity, as your list gives it one too): once
    // a row names you on another id (a re-log, a list row naming your character on the next map's id), the earlier one is
    // of your party with your number, so it stays in the healer values (MainViewModel.InHealerGroup); with the force row
    // alone it would be a ForceMember and drop out of them.
    [Fact]
    public void Your_Earlier_Id_Stays_Of_Your_Party_With_Your_Number()
    {
        var registry = new RuntimeMetadataRegistry();
        registry.UpsertPcMetadata(7661, "Abcd", isLocalPlayer: true, originServerId: 1001);
        registry.UpsertPlayerGroupMembership(7661, PlayerGroupMembership.Party(0));
        registry.UpsertPlayerGroupMembership(7661, PlayerGroupMembership.Force(0, 1, 0));
        Assert.Equal((PlayerGroupRelation.Unknown, (byte)1), Player(registry, 7661));

        registry.UpsertPcMetadata(7662, "Abcd", originServerId: 1001);
        Assert.Equal(7662, registry.LocalPlayerEntityId);
        Assert.Equal((PlayerGroupRelation.PartyMember, (byte)1), Player(registry, 7661));
    }

    // The meter's context merges an entry's player with the live registry's (SceneDisplayContext.MergePcMetadata): the
    // entry's party number first, the registry's when the entry has none.
    [Fact]
    public void The_Display_Context_Takes_The_Entrys_Party_Number_Then_The_Registrys()
    {
        var builder = new SceneIdentityScopeBuilder();
        builder.AddPcMetadata(new PcMetadata(7671, "Efgh", GroupRelation: PlayerGroupRelation.ForceMember, Party: 2));
        builder.AddPcMetadata(new PcMetadata(7672, "Ijkl", GroupRelation: PlayerGroupRelation.ForceMember));
        var registry = new RuntimeMetadataRegistry();
        registry.UpsertPcMetadata(7671, "Efgh");
        registry.UpsertPcMetadata(7672, "Ijkl");
        registry.UpsertPlayerGroupMembership(7672, PlayerGroupMembership.Force(0, 3, 1));
        using var resources = new GameResourceService(new LanguageService());
        var context = new SceneDisplayContext(builder.ToScope(), registry, null, resources, "Unknown");

        Assert.Equal([2, 3], ((int[])[7671, 7672]).Select(id => context.TryResolvePcMetadata(id, out var player) ? player.Party : -1));
    }

    // The map before's own id, carried to the next map without a claim, can be another player's there. With your own row of
    // your party (its membership, and your server and name carried as a member's), the 0x3336 naming you on a new id leaves
    // it of your party, as your earlier id. Qrst, named on it, takes none of that over: no relation, none either after a
    // force row of yours, and no server and name of theirs carried on as a member's. Efgh, a member a spawn names with
    // another server (as spawns could until build 168), keeps theirs. Your own rows: a party row and, in a force, a force
    // row with your number (your list and GroupLeaves.OwnEntity give you both). Made-up players of server 2304.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void An_Id_Named_As_Another_Player_Loses_The_Group_Rows_Of_The_One_Before(bool force)
    {
        var map = new RuntimeMetadataRegistry();
        map.UpsertPcMetadata(7641, "Abcd", isLocalPlayer: true, originServerId: 2304);
        map.UpsertPlayerGroupMembership(7641, PlayerGroupMembership.Party(0));
        if (force)
            map.UpsertPlayerGroupMembership(7641, PlayerGroupMembership.Force(0, 1, 0));
        var registry = new RuntimeMetadataRegistry(map.CreateContinuity());
        registry.UpsertPcMetadata(7642, "Abcd", isLocalPlayer: true, originServerId: 2304);
        registry.UpsertPcMetadata(7643, "Efgh", originServerId: 2304);
        registry.UpsertPlayerGroupMembership(7643, PlayerGroupMembership.Party(1));
        Assert.Equal((PlayerGroupRelation.PartyMember, PlayerGroupRelation.PartyMember), (RelationOf(registry, 7641), RelationOf(registry, 7643)));

        var groupRevision = registry.GroupRevision;
        registry.UpsertPcMetadata(7641, "Qrst", originServerId: 2304);
        Assert.NotEqual(groupRevision, registry.GroupRevision);
        registry.UpsertPcMetadata(7643, "Efgh", originServerId: 2305);
        Assert.Equal((PlayerGroupRelation.Unknown, PlayerGroupRelation.PartyMember), (RelationOf(registry, 7641), RelationOf(registry, 7643)));

        registry.UpsertPlayerGroupMembership(7642, PlayerGroupMembership.Force(0, 0, 1));
        Assert.Equal((PlayerGroupRelation.Unknown, PlayerGroupRelation.PartyMember), (RelationOf(registry, 7641), RelationOf(registry, 7643)));
        Assert.DoesNotContain("Qrst", Carried(registry));
    }

    private static PlayerGroupRelation RelationOf(RuntimeMetadataRegistry registry, int entityId) =>
        registry.TryGetPcMetadata(entityId, out var metadata) ? metadata.GroupRelation : PlayerGroupRelation.Unknown;

    // An id's relation and party number (PcMetadata.Party) as the registry has them.
    private static (PlayerGroupRelation, byte) Player(RuntimeMetadataRegistry registry, int entityId) =>
        registry.TryGetPcMetadata(entityId, out var metadata) ? (metadata.GroupRelation, metadata.Party) : default;

    // The names whose group membership the registry would carry to the next map.
    private static string[] Carried(RuntimeMetadataRegistry registry) =>
        [.. registry.CreateContinuity().GroupProfiles.ToArray().Select(static profile => profile.Identity.Nickname).Order(StringComparer.Ordinal)];

    [Fact]
    public void DomainEventApplier_RecordsMapInstanceCodeInRuntimeMetadataRegistry()
    {
        var boundary = new SceneBoundaryStore();
        var registry = new RuntimeMetadataRegistry();
        var applier = new DomainEventApplier(new EntityStore(), boundary, registry, new CombatStore());

        ApplyScene(applier, new SceneObservation(200003, 0, SceneObservationKind.CurrentMap));
        ApplyScene(applier, new SceneObservation(0, 515552, SceneObservationKind.MapEventRegistered));

        Assert.True(registry.TryGetMapCode(515552, out var mapCode));
        Assert.Equal(200003u, mapCode);
    }

    private static void ApplyState(DomainEventApplier applier, int sourceEntityId, in StateObservation observation)
    {
        var journal = new ObservedEventJournal();
        var header = new ObservedEventHeader(Guid.Empty, default, sourceEntityId, 0, default);
        journal.Append(in header, in observation);
        journal.ReadEntry(0, entry =>
        {
            _ = applier.ApplyEntry(entry);
        });
    }

    private static void ApplyScene(DomainEventApplier applier, in SceneObservation observation)
    {
        var journal = new ObservedEventJournal();
        var header = new ObservedEventHeader(Guid.Empty, default, 0, 0, default);
        journal.Append(in header, in observation);
        journal.ReadEntry(0, entry =>
        {
            _ = applier.ApplyEntry(entry);
        });
    }
}
