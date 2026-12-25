using Cloris.Aion2Flow.Protocol.Combat;
using Cloris.Aion2Flow.SceneRuntime.Combat;
using Cloris.Aion2Flow.SceneRuntime.Identity;
using Cloris.Aion2Flow.SceneRuntime.Journal;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.SceneRuntime.Runtime;
using Cloris.Aion2Flow.SceneRuntime.Stores;

namespace Cloris.Aion2Flow.SceneRuntime.Observation;

public sealed class JournalingRuntimeObservationSink : IRuntimeObservationSink
{
    private readonly ObservedEventJournal journal;
    private readonly SceneRuntimeClock clock;
    private readonly Func<Guid> sceneSessionId;
    private readonly Func<long>? nextFlushId;
    private readonly ILiveSceneCollectionPolicy? collectionPolicy;
    private readonly MapRuntimeObservationContext _mapContext;
    private readonly Dictionary<long, long> _mappedFlushIds = [];
    // The game's count of the player's credited kills as last sent (AppendKillCredit).
    private long _lastKillCredit = -1;

    public JournalingRuntimeObservationSink(ObservedEventJournal journal, SceneRuntimeClock clock, Guid sceneSessionId)
        : this(journal, clock, () => sceneSessionId, null, null, new MapRuntimeObservationContext())
    {
    }

    public JournalingRuntimeObservationSink(ObservedEventJournal journal, SceneRuntimeClock clock, Func<Guid> sceneSessionId, Func<long>? nextFlushId = null)
        : this(journal, clock, sceneSessionId, nextFlushId, null, new MapRuntimeObservationContext())
    {
    }

    internal JournalingRuntimeObservationSink(
        ObservedEventJournal journal,
        SceneRuntimeClock clock,
        Func<Guid> sceneSessionId,
        Func<long>? nextFlushId,
        ILiveSceneCollectionPolicy? collectionPolicy,
        MapRuntimeObservationContext mapContext)
    {
        this.journal = journal;
        this.clock = clock;
        this.sceneSessionId = sceneSessionId;
        this.nextFlushId = nextFlushId;
        this.collectionPolicy = collectionPolicy;
        _mapContext = mapContext;
    }

    public ObservedEventJournal Journal => journal;

    public int CurrentTarget
    {
        get => EntityIngress.Lifecycle.CurrentTarget;
        set => EntityIngress.Lifecycle.CurrentTarget = value;
    }

    public int ResolveLifecycleId(int rawInstanceId) => EntityIngress.Lifecycle.Resolve(rawInstanceId);

    public int RebindInstanceLifecycle(int rawInstanceId) => EntityIngress.Lifecycle.Rebind(rawInstanceId);

    // The game reuses ids: Eternal Ludra's objects and his comeback came under ids of players' summons, a player's summon under
    // a dead monster's. A spawn with another code than the id's last spawn (also a code the game data lacks, which only
    // SpawnCodes keeps; else the id's journaled code), or naming another owner than the id's current one, is another
    // creature: a new lifecycle, so no code, kind, owner link or HP carries over. The same code again without an owner is a
    // re-sight of the same one.
    // ponytail: a living boss the game data names whose id spawns again under a code it lacks would split too: the HP check
    // takes the new part for his helper (his exact pool), his bar stays on the old part and his fight misses the later hits
    // (one the HP check made would get a second, nameless bar instead); none in 68 recordings. Guard if it shows: no new
    // lifecycle for an owner-less spawn whose code the game data lacks while the id is a living boss.
    // ponytail: an id whose spawn the overlay never saw (it started late), or saw only without a code, has no code or owner
    // to compare, so the next spawn on it is taken for the same creature: a player's summon spawning on a dead boss the HP
    // check found takes him over (his fight keeps the damage, the meter drops it). A new lifecycle for a spawn on an id at 0
    // HP would split them; A/B it over all files first (corpses seen again would split too).
    public void ObserveSpawn(int rawInstanceId, int npcCode, int? ownerId)
    {
        var id = ResolveLifecycleId(rawInstanceId);
        int? lastCode = EntityIngress.SpawnCodes.TryGetValue(id, out var spawnCode) ? spawnCode : EntityIngress.NpcStates.TryGetValue(id, out var state) ? state.NpcCode : null;
        if (lastCode is int code && code != npcCode ||
            ownerId is int owner && EntityIngress.SummonOwnerByInstance.TryGetValue(id, out var currentOwner) && currentOwner != ResolveLifecycleId(owner))
            id = RebindInstanceLifecycle(rawInstanceId);
        EntityIngress.SpawnCodes[id] = npcCode;
    }

    public void SetLifecycleId(int rawInstanceId, int mappedInstanceId) => EntityIngress.Lifecycle.Set(rawInstanceId, mappedInstanceId);

    public bool IsKnownEntity(int id) =>
        id > 0 &&
        (EntityIngress.KnownEntities.Contains(id) ||
         EntityIngress.NpcStates.ContainsKey(id) ||
         EntityIngress.SummonOwnerByInstance.ContainsKey(id));

    public bool HasSummonOwner(int instanceId) =>
        instanceId > 0 &&
        EntityIngress.SummonOwnerByInstance.ContainsKey(ResolveLifecycleId(instanceId));

    public bool TryGetNpcRuntimeState(int instanceId, out RuntimeNpcStateSnapshot state)
    {
        if (EntityIngress.NpcStates.TryGetValue(ResolveLifecycleId(instanceId), out var current))
        {
            state = current.ToSnapshot();
            return true;
        }

        state = default;
        return false;
    }

    // Only a boss the game data files as one counts, not one the HP fallback made (IsFallbackBossFought). A nameless helper
    // carries such a boss's HP pool: exactly, like Vakron's and Ketu's helpers (also once their boss is dead: the helper of
    // Vakron's first boss reports in at 0 HP right after that boss dies), or a little under it, like the Fire Temple second
    // boss's helpers (22,790,524-22,805,235 of 22,809,600). A little under (up to 1 %) counts only while that boss is fought,
    // hit and not dead, so an idle boss with the same pool doesn't make a boss whose spawn the overlay missed its helper (map
    // 600033 has two of 24,316,500).
    public bool HasCatalogBossWithMaxHp(long maxHp)
    {
        foreach (var state in EntityIngress.NpcStates.Values)
        {
            if (state is not { NpcCode: int npcCode, Kind: NpcKind.Boss, MaxHp: long bossMaxHp } || !IsGameDataBoss(npcCode))
                continue;
            if (maxHp == bossMaxHp)
                return true;
            if (state.Hp > 0 && state.Hp < bossMaxHp && maxHp < bossMaxHp && maxHp >= bossMaxHp - bossMaxHp / 100)
                return true;
        }

        return false;
    }

    // A boss the HP fallback made: one without a code, or a summon of no owner (Eternal Ludra). Its pool tells no helpers: its
    // first HP stands in for a max the overlay missed, and after a wipe Eternal Ludra came back as a nameless NPC with his pool,
    // the boss again (map 1110, 22 Nov 2026: before the 18 Nov game data, which knows his raid's map 600081 and his boss code
    // 2301038). So while one is fought, a summon of no owner with a boss's pool is its add
    // (PacketStateHandler.ParseRemainHpPacket): alive, not out of battle, and its HP changed in the last 10 s. Such bosses stay
    // in the map's states once out of sight (9 in Eternal Ludra's), while an add's boss had its last HP update at most 0.3 s
    // before the add's first (92 adds in 45 saved histories, 22 Nov 2026).
    public bool IsFallbackBossFought(long capturedAtMilliseconds)
    {
        foreach (var state in EntityIngress.NpcStates.Values)
        {
            if (state is { Kind: NpcKind.Boss, Hp: > 0, BattleToggledOn: not false } &&
                capturedAtMilliseconds - state.HpCapturedAtMilliseconds <= FallbackBossFoughtMilliseconds &&
                !(state.NpcCode is int npcCode && IsGameDataBoss(npcCode)))
                return true;
        }

        return false;
    }

    private const long FallbackBossFoughtMilliseconds = 10_000;

    private static bool IsGameDataBoss(int npcCode) =>
        CombatResourceRegistry.TryResolveNpcCatalogEntry(npcCode, out var entry) && CombatResourceRegistry.ResolveNpcKind(entry.Kind) == NpcKind.Boss;

    public void SeedNpcRuntimeState(in PacketObservationSource packet, int instanceId, in RuntimeNpcStateSnapshot state, RawPacketReference? hpRaw = null)
    {
        instanceId = ResolveLifecycleId(instanceId);
        EntityIngress.NpcStates.TryGetValue(instanceId, out var cached);
        AddKnownEntity(instanceId);

        if (state.NpcCode is int npcCode)
        {
            var stamp = CreateStamp(in packet);
            journal.Append(
                CreateHeader(in stamp, instanceId, 0, cached?.NpcCodeRaw ?? packet.Raw),
                new StateObservation
                {
                    EntityId = instanceId,
                    StateCode = npcCode,
                    Value0 = 0,
                    Value1 = 0,
                    DetailRaw = 0
                });
        }

        if (state.Kind is NpcKind kind)
        {
            var stamp = CreateStamp(in packet);
            journal.Append(
                CreateHeader(in stamp, instanceId, 0, cached?.KindRaw ?? packet.Raw),
                new StateObservation
                {
                    EntityId = instanceId,
                    StateCode = StateCodes.NpcKind,
                    Value0 = (int)kind,
                    Value1 = 0,
                    DetailRaw = 0
                });
        }

        if (state.Hp is long hp)
        {
            var stamp = CreateStamp(in packet);
            journal.Append(
                CreateHeader(in stamp, instanceId, 0, hpRaw ?? cached?.HpRaw ?? packet.Raw),
                new EntityVitalObservation
                {
                    EntityId = instanceId,
                    CurrentHp = hp,
                    MaxHp = state.MaxHp
                });
        }

        // A time limit that began before the scene did (in 22 of 52 pulls its message came up to 3.6 s before the first hit,
        // which starts a boss scene).
        if (cached?.TimeLimit is { } limit)
            AppendNpcBattle(in packet, instanceId, isActive: true, limit.Milliseconds, packet.CaptureTimestampMilliseconds - limit.StartedAt);
    }

    public int ResolveNpcObservationSource() =>
        EntityIngress.Lifecycle.CurrentTarget > 0
            ? EntityIngress.Lifecycle.CurrentTarget
            : EntityIngress.Lifecycle.LastObservedNpcSource;

    public void RememberNpcObservationSource(int instanceId)
    {
        instanceId = ResolveLifecycleId(instanceId);
        EntityIngress.Lifecycle.RememberNpcObservationSource(instanceId);
        AddKnownEntity(instanceId);
    }

    public void SetCurrentMap(in PacketObservationSource packet, uint mapId)
    {
        if (_mapContext.TryConfirmCurrentMap(mapId, out var boundaryMapId))
        {
            StartMapContext(in packet, boundaryMapId);
            return;
        }

        AppendSceneMapObservation(in packet, mapId, SceneObservationKind.CurrentMap);
    }

    public void EnsureUnknownMapScope(in PacketObservationSource packet)
    {
        if (_mapContext.HasMapScope)
        {
            return;
        }

        StartMapContext(in packet, 0, provisional: true);
    }

    public bool StageMapCandidate(in PacketObservationSource packet, uint mapId)
    {
        switch (_mapContext.StageMapCandidate(mapId))
        {
            case MapScopeCandidateResult.CurrentMapAdopted:
                AppendSceneMapObservation(in packet, mapId, SceneObservationKind.CurrentMap);
                return false;
            case MapScopeCandidateResult.CandidateStaged:
                AppendSceneMapObservation(in packet, mapId, SceneObservationKind.MapCandidateObserved);
                return false;
            case MapScopeCandidateResult.ArrivalBoundary:
                var hadMapScope = _mapContext.HasMapScope;
                StartMapContext(in packet, mapId);
                return hadMapScope;
            default:
                return false;
        }
    }

    public bool ConfirmDestinationMapArrival(in PacketObservationSource packet)
    {
        if (_mapContext.TryCommitArrival(out var mapId))
        {
            StartMapContext(in packet, mapId);
            return true;
        }

        AppendSceneMapObservation(in packet, mapId, SceneObservationKind.DestinationMapArrival);
        return false;
    }

    private void AppendSceneMapObservation(
        in PacketObservationSource packet,
        uint mapId,
        SceneObservationKind kind)
    {
        var stamp = CreateStamp(in packet);
        journal.Append(
            CreateHeader(in stamp, 0, 0, packet.Raw),
            new SceneObservation
            {
                MapId = mapId,
                MapInstanceId = 0,
                Kind = kind
            });
    }

    public void RegisterMapEvent(in PacketObservationSource packet, uint instanceId)
    {
        _mapContext.RegisterMapEvent(instanceId);
        var stamp = CreateStamp(in packet);
        journal.Append(
            CreateHeader(in stamp, 0, 0, packet.Raw),
            new SceneObservation
            {
                MapId = 0,
                MapInstanceId = instanceId,
                Kind = SceneObservationKind.MapEventRegistered
            });
    }

    public void UnregisterMapEvent(in PacketObservationSource packet, uint instanceId)
    {
        _mapContext.UnregisterMapEvent(instanceId);
        var stamp = CreateStamp(in packet);
        journal.Append(
            CreateHeader(in stamp, 0, 0, packet.Raw),
            new SceneObservation
            {
                MapId = 0,
                MapInstanceId = instanceId,
                Kind = SceneObservationKind.MapEventUnregistered
            });
    }

    public void MarkTransportStreamActivated(in PacketObservationSource packet)
    {
        var stamp = CreateStamp(in packet);
        journal.Append(
            CreateHeader(in stamp, 0, 0, packet.Raw),
            new SceneObservation
            {
                MapId = 0,
                MapInstanceId = 0,
                Kind = SceneObservationKind.TransportStreamActivated
            });
    }

    private void StartMapContext(
        in PacketObservationSource packet,
        uint mapId,
        bool provisional = false)
    {
        var hadMapScope = _mapContext.HasMapScope;
        collectionPolicy?.StartMapContext(in packet, mapId);
        _mapContext.StartMapContext(mapId, provisional, preserveEntities: !hadMapScope);
        if (provisional)
            return;

        var stamp = CreateStamp(in packet);
        journal.Append(
            CreateHeader(in stamp, 0, 0, packet.Raw),
            new SceneObservation
            {
                MapId = mapId,
                MapInstanceId = 0,
                Kind = SceneObservationKind.MapContextStarted
            });
    }

    public void AppendCombatWireObservation(in PacketObservationSource packet, int sourceId, int targetId, in CombatWireObservation observation)
    {
        EnsureUnknownMapScope(in packet);
        sourceId = ResolveLifecycleId(sourceId);
        targetId = ResolveLifecycleId(targetId);
        if (collectionPolicy is not null && !collectionPolicy.ShouldAppendCombat(in packet, sourceId, targetId, this))
            return;
        _mapContext.MarkCombatObserved();
        AddKnownEntity(sourceId);
        AddKnownEntity(targetId);
        var stamp = CreateStamp(in packet);
        journal.Append(CreateHeader(in stamp, sourceId, targetId, packet.Raw), in observation);
    }

    public void CompleteFlush(long flushId)
    {
        journal.CompleteFlush(MapFlushId(flushId));
        // A chunk completes its own id once, at its end, and PacketFlushState never hands that id out again: without this
        // the map kept one entry per TCP chunk for as long as the connection lasted.
        _mappedFlushIds.Remove(flushId);
    }

    public void RegisterCompactValue0438(in PacketObservationSource packet, int targetId, int sourceId, int bodySkillVariantRaw, int marker, int layoutTag, int type)
    {
        EnsureUnknownMapScope(in packet);
        targetId = ResolveLifecycleId(targetId);
        sourceId = ResolveLifecycleId(sourceId);
        if (collectionPolicy is not null && !collectionPolicy.ShouldAppendCombat(in packet, sourceId, targetId, this))
            return;
        _mapContext.MarkCombatObserved();
        var stamp = CreateStamp(in packet);
        journal.Append(
            CreateHeader(in stamp, sourceId, targetId, packet.Raw),
            new CombatWireObservation
            {
                SkillCode = bodySkillVariantRaw,
                BodySkillVariantRaw = bodySkillVariantRaw,
                Damage = 0,
                HitCount = 0,
                AttemptCount = 0,
                DetailRaw = marker,
                Marker = marker,
                Type = type,
                LayoutTag = layoutTag
            });
    }

    public void RegisterCompactValue0438(in PacketObservationSource packet, int targetId, int sourceId, int bodySkillVariantRaw, int marker, int layoutTag, int type, int value)
    {
        EnsureUnknownMapScope(in packet);
        targetId = ResolveLifecycleId(targetId);
        sourceId = ResolveLifecycleId(sourceId);
        if (collectionPolicy is not null && !collectionPolicy.ShouldAppendCombat(in packet, sourceId, targetId, this))
            return;
        _mapContext.MarkCombatObserved();
        var stamp = CreateStamp(in packet);
        journal.Append(
            CreateHeader(in stamp, sourceId, targetId, packet.Raw),
            new CombatWireObservation
            {
                SkillCode = bodySkillVariantRaw,
                BodySkillVariantRaw = bodySkillVariantRaw,
                Damage = value,
                HitCount = 0,
                AttemptCount = 0,
                DetailRaw = marker,
                Marker = marker,
                Type = type,
                LayoutTag = layoutTag
            });
    }

    public void RegisterCompactControl0238(in PacketObservationSource packet, int sourceId, int mode, uint bodyCodeRaw, int marker, int flag, int echoSourceId, int? availableCountAfterControl = null, int? cooldownMilliseconds = null)
    {
        var shouldAppendExtendedObservation = collectionPolicy is null || collectionPolicy.ShouldAppendExtendedObservation();
        if (!shouldAppendExtendedObservation && cooldownMilliseconds is not > 0)
            return;

        sourceId = ResolveLifecycleId(sourceId);
        // The cast's target (flag 2) in its lifecycle too, like every entity in a header: an id the game gave a boss after
        // another creature had it runs under a new id, its hits and debuffs with it, and the skill monitor follows your
        // aimed cast's target to find your debuffs there (Earth Punishment never showed on such a boss).
        echoSourceId = ResolveLifecycleId(echoSourceId);
        if (shouldAppendExtendedObservation)
        {
            var stamp = CreateStamp(in packet);
            journal.Append(
                CreateHeader(in stamp, sourceId, 0, packet.Raw),
                new CombatWireObservation
                {
                    SkillCode = 0,
                    BodySkillVariantRaw = 0,
                    BodyCodeRaw = bodyCodeRaw,
                    Damage = 0,
                    HitCount = 0,
                    AttemptCount = 0,
                    DetailRaw = marker,
                    Marker = marker,
                    Flag = flag,
                    ChainId = echoSourceId,
                    Type = mode,
                    LayoutTag = 0
                });
        }

        // A negative mode (a 5-byte varint) can't be encoded: like the 0x2238 guard below, no entry rather than a throw.
        if (cooldownMilliseconds is not > 0 || mode < 0)
            return;

        // Encoded before CreateStamp: a throw after it took the ordinal would leave the clock ahead of the journal for good.
        var detailRaw = CooldownStartObservationDetail.Encode(mode, availableCountAfterControl);
        var cooldownStamp = CreateStamp(in packet);
        journal.Append(
            CreateHeader(in cooldownStamp, sourceId, 0, packet.Raw),
            new StateObservation
            {
                EntityId = sourceId,
                StateCode = StateCodes.CooldownStart0238,
                Value0 = bodyCodeRaw,
                Value1 = cooldownMilliseconds.Value,
                DetailRaw = detailRaw
            });
    }

    public void RegisterCompactControl0638(in PacketObservationSource packet, int sourceId, ResourceEffectRef bodyResourceEffectRef, int marker, int flag)
    {
        if (collectionPolicy is not null && !collectionPolicy.ShouldAppendExtendedObservation())
            return;
        sourceId = ResolveLifecycleId(sourceId);
        var stamp = CreateStamp(in packet);
        journal.Append(
            CreateHeader(in stamp, sourceId, 0, packet.Raw),
            new CombatWireObservation
            {
                SkillCode = 0,
                BodySkillVariantRaw = 0,
                BodyResourceEffectRef = bodyResourceEffectRef,
                Damage = 0,
                HitCount = 0,
                AttemptCount = 0,
                DetailRaw = marker,
                Marker = marker,
                Flag = flag,
                Type = 0,
                LayoutTag = 0
        });
    }

    public void RegisterCooldownCharge2238(in PacketObservationSource packet, byte state, int packetSkillCode, int availableCount, int nextChargeRemainingMilliseconds)
    {
        if (state is not 1 and not 3 || packetSkillCode <= 0 || availableCount < 0 ||
            state == 1 && nextChargeRemainingMilliseconds != 0 ||
            state == 3 && nextChargeRemainingMilliseconds <= 0)
        {
            return;
        }

        var stamp = CreateStamp(in packet);
        journal.Append(
            CreateHeader(in stamp, 0, 0, packet.Raw),
            new StateObservation
            {
                EntityId = 0,
                StateCode = StateCodes.CooldownCharge2238,
                Value0 = packetSkillCode,
                Value1 = nextChargeRemainingMilliseconds,
                DetailRaw = CooldownChargeObservationDetail.Encode(state, availableCount)
            });
    }

    public void RegisterCooldown4738(in PacketObservationSource packet, int rowBaseSkillId, int remainingMilliseconds)
    {
        if (rowBaseSkillId <= 0 || remainingMilliseconds < 0)
            return;

        var stamp = CreateStamp(in packet);
        journal.Append(
            CreateHeader(in stamp, 0, 0, packet.Raw),
            new StateObservation
            {
                EntityId = 0,
                StateCode = StateCodes.Cooldown4738,
                Value0 = rowBaseSkillId,
                Value1 = remainingMilliseconds,
                DetailRaw = 0
            });
    }

    public void RegisterObservation2A38(in PacketObservationSource packet, int entityId, int mode, int groupCode, int instanceSequenceId, uint headCode, ushort headValue, ulong headMiddleRaw, uint timelineValue, uint stableValue, int echoSourceId, int stackValue, ResourceEffectRef buffResourceEffectRef, int tailLength, ulong tailLow64, ulong tailHigh64)
    {
        if (collectionPolicy is not null && !collectionPolicy.ShouldAppendExtendedObservation())
            return;
        entityId = ResolveLifecycleId(entityId);
        // Its caster in its lifecycle too: after a spawn splits a reused id (ObserveSpawn), an aura comes from the new
        // creature, not the old one and its owner (without it, your Earth Spirit's auras on you, put on right after it
        // spawned on an id another creature had, dropped out of the group frame).
        echoSourceId = ResolveLifecycleId(echoSourceId);
        AddKnownEntity(entityId);
        var stamp = CreateStamp(in packet);
        journal.Append(
            CreateHeader(in stamp, entityId, 0, packet.Raw),
            new AuraObservation
            {
                Kind = AuraObservationKind.Open,
                EntityId = entityId,
                BuffResourceEffectRef = buffResourceEffectRef,
                StackCount = stackValue,
                InstanceSequenceId = instanceSequenceId,
                ResultCode = 0,
                OpenMode = mode,
                GroupCode = groupCode,
                HeadCode = headCode,
                HeadValue = headValue,
                HeadMiddleRaw = headMiddleRaw,
                TimelineValue = timelineValue,
                StableValue = stableValue,
                EchoSourceEntityId = echoSourceId,
                TailLength = tailLength,
                TailLow64 = tailLow64,
                TailHigh64 = tailHigh64
            });
    }

    public void RegisterObservation2B38(in PacketObservationSource packet, int sourceId, int sourceIdCopy, int phase, int instanceSequenceId, ResourceEffectRef actionResourceEffectRef, int sequenceValue, int stateValue, int detailValue, int tailLength)
    {
        if (collectionPolicy is not null && !collectionPolicy.ShouldAppendExtendedObservation())
            return;
        sourceId = ResolveLifecycleId(sourceId);
        sourceIdCopy = ResolveLifecycleId(sourceIdCopy);
        AddKnownEntity(sourceId);
        AddKnownEntity(sourceIdCopy);
        var stamp = CreateStamp(in packet);
        journal.Append(
            CreateHeader(in stamp, sourceId, 0, packet.Raw),
            new ActionObservation
            {
                SourceEntityId = sourceId,
                SourceEntityIdCopy = sourceIdCopy,
                Phase = phase,
                InstanceSequenceId = instanceSequenceId,
                ActionResourceEffectRef = actionResourceEffectRef,
                SequenceValue = sequenceValue,
                StateValue = stateValue,
                DetailValue = detailValue,
                TailLength = tailLength
            });
    }

    public void RegisterObservation2C38(in PacketObservationSource packet, int entityId, scoped ReadOnlySpan<AuraResultRecord> results)
    {
        entityId = ResolveLifecycleId(entityId);
        AddKnownEntity(entityId);
        var state = GetOrAddNpcState(entityId);
        RememberNpcObservationSource(entityId);
        if (collectionPolicy is not null && !collectionPolicy.ShouldAppendExtendedObservation())
            return;
        for (var resultIndex = 0; resultIndex < results.Length; resultIndex++)
        {
            ref readonly var result = ref results[resultIndex];
            state.Latest2C38 = (result.InstanceSequenceId, result.ResultCode);
            var stamp = CreateStamp(in packet);
            journal.Append(
                CreateHeader(in stamp, 0, entityId, packet.Raw),
                new AuraObservation
                {
                    Kind = AuraObservationKind.Result,
                    EntityId = entityId,
                    StackCount = 0,
                    InstanceSequenceId = result.InstanceSequenceId,
                    ResultCode = result.ResultCode,
                    ResultCount = results.Length,
                    ResultIndex = resultIndex,
                    StateCode = result.StateCode,
                    ResultDetailEntityId = result.DetailEntityId,
                    ResultDetailValue0 = result.DetailValue0,
                    ResultDetailValue1 = result.DetailValue1
                });
        }
    }

    public void AppendNickname(in PacketObservationSource packet, int uid, string nickname, Faction faction = Faction.Unknown, CharacterClass? characterClass = null, bool isLocalPlayer = false, int? originServerId = null, string legionName = "",
        int side = 0, int rank = 0, int combatPower = 0, int gearScore = 0)
    {
        uid = ResolveLifecycleId(uid);
        var detailRaw = (uint)combatPower | (long)gearScore << 32;
        if (!StateCodes.IsOwnPowerOnly(isLocalPlayer, nickname, originServerId, detailRaw))
            AddKnownEntity(uid);
        var stamp = CreateStamp(in packet);
        journal.Append(
            CreateHeader(in stamp, uid, 0, packet.Raw),
            new StateObservation
            {
                EntityId = uid,
                StateCode = StateCodes.PlayerIdentity,
                Value0 = side,
                Value1 = rank,
                DetailRaw = detailRaw,
                Text = nickname,
                Faction = faction,
                CharacterClass = characterClass,
                IsLocalPlayer = isLocalPlayer,
                OriginServerId = originServerId,
                LegionName = legionName
            });
    }

    public void AppendPlayerGroupMember(in PacketObservationSource packet, int uid, in PlayerGroupMembership membership)
    {
        uid = ResolveLifecycleId(uid);
        AddKnownEntity(uid);
        var stamp = CreateStamp(in packet);
        journal.Append(
            CreateHeader(in stamp, uid, 0, packet.Raw),
            new StateObservation
            {
                EntityId = uid,
                StateCode = StateCodes.PlayerGroupMembership,
                Value0 = (int)membership.Kind,
                Value1 = membership.SubPartyIndex,
                DetailRaw = ((long)membership.GroupId << 8) | membership.MemberSlotIndex,
                GroupMembership = membership
            });
    }

    public void AppendPlayerGroupProfile(in PacketObservationSource packet, int originServerId, string nickname, in PlayerGroupMembership membership)
    {
        if (originServerId <= 0 || string.IsNullOrWhiteSpace(nickname) || !membership.IsKnown)
            return;

        var stamp = CreateStamp(in packet);
        journal.Append(
            CreateHeader(in stamp, 0, 0, packet.Raw),
            new StateObservation
            {
                EntityId = 0,
                StateCode = StateCodes.PlayerGroupMembership,
                Value0 = (int)membership.Kind,
                Value1 = membership.SubPartyIndex,
                DetailRaw = ((long)membership.GroupId << 8) | membership.MemberSlotIndex,
                Text = nickname,
                OriginServerId = originServerId,
                GroupMembership = membership
            });
    }

    // Like a membership, boss scenes take it too.
    public void AppendPlayerGroupLeft(in PacketObservationSource packet, int entityId, string nickname)
    {
        if (entityId > 0)
            entityId = ResolveLifecycleId(entityId);
        var stamp = CreateStamp(in packet);
        journal.Append(
            CreateHeader(in stamp, entityId, 0, packet.Raw),
            new StateObservation
            {
                EntityId = entityId,
                StateCode = StateCodes.PlayerGroupLeft,
                Text = nickname ?? string.Empty
            });
    }

    // Like a leave, boss scenes take them too: who counts spans a boss scene's wait (the map's 0x3336 comes while it waits).
    public void AppendOwnPlace(in PacketObservationSource packet, int entityId, uint map, uint instance) =>
        AppendPlace(in packet, entityId, StateCodes.OwnPlace, map, instance, 0);

    public void AppendMemberPlace(in PacketObservationSource packet, int entityId, uint map, uint instance, bool inSight) =>
        AppendPlace(in packet, entityId, StateCodes.MemberPlace, map, instance, inSight ? 1 : 0);

    // No target in the header: a state naming its entity as the target is read as a summon.
    private void AppendPlace(in PacketObservationSource packet, int entityId, int stateCode, uint map, uint instance, long inSight)
    {
        entityId = ResolveLifecycleId(entityId);
        var stamp = CreateStamp(in packet);
        journal.Append(
            CreateHeader(in stamp, entityId, 0, packet.Raw),
            new StateObservation
            {
                EntityId = entityId,
                StateCode = stateCode,
                Value0 = map,
                Value1 = instance,
                DetailRaw = inSight
            });
    }

    public void AppendNpcCode(in PacketObservationSource packet, int instanceId, int npcCode)
    {
        instanceId = ResolveLifecycleId(instanceId);
        var state = GetOrAddNpcState(instanceId);
        state.NpcCode = npcCode;
        state.NpcCodeRaw = packet.Raw;
        AddKnownEntity(instanceId);
        var stamp = CreateStamp(in packet);
        journal.Append(
            CreateHeader(in stamp, instanceId, 0, packet.Raw),
            new StateObservation
            {
                EntityId = instanceId,
                StateCode = npcCode,
                Value0 = 0,
                Value1 = 0,
                DetailRaw = 0
            });
    }

    public void AppendNpcName(in PacketObservationSource packet, int npcCode, string name)
    {
        var stamp = CreateStamp(in packet);
        journal.Append(
            CreateHeader(in stamp, 0, 0, packet.Raw),
            new StateObservation
            {
                EntityId = npcCode,
                StateCode = StateCodes.LocalizedNpcName,
                Value0 = 0,
                Value1 = 0,
                DetailRaw = 0,
                Text = name
            });
    }

    public void AppendNpcKind(in PacketObservationSource packet, int instanceId, NpcKind kind)
    {
        instanceId = ResolveLifecycleId(instanceId);
        var state = GetOrAddNpcState(instanceId);
        state.Kind = kind;
        state.KindRaw = packet.Raw;
        AddKnownEntity(instanceId);
        var stamp = CreateStamp(in packet);
        journal.Append(
            CreateHeader(in stamp, instanceId, 0, packet.Raw),
            new StateObservation
            {
                EntityId = instanceId,
                StateCode = StateCodes.NpcKind,
                Value0 = (int)kind,
                Value1 = 0,
                DetailRaw = 0
            });
        collectionPolicy?.OnBossMetadataChanged();
    }

    public void AppendNpcHp(in PacketObservationSource packet, int instanceId, long hp)
    {
        instanceId = ResolveLifecycleId(instanceId);
        var state = GetOrAddNpcState(instanceId);
        state.Hp = hp;
        state.HpRaw = packet.Raw;
        state.HpObservedAtMilliseconds = ResolvePacketOffsetMilliseconds(in packet);
        state.HpCapturedAtMilliseconds = packet.CaptureTimestampMilliseconds;
        if (GroupFrameTracker.CountsHp(packet.Opcode, packet.CaptureTimestampMilliseconds, ref state.DirectHpCapturedAtMilliseconds))
            state.CountedHp = (hp, packet.Raw);
        if (hp == 0)
            state.BattleToggledOn = false;
        AddKnownEntity(instanceId);
        if (collectionPolicy is not null && !collectionPolicy.ShouldAppendEntityVitalObservation())
            return;
        var stamp = CreateStamp(in packet);
        state.HpObservedAtMilliseconds = stamp.OffsetTicks / TimeSpan.TicksPerMillisecond;
        journal.Append(
            CreateHeader(in stamp, instanceId, 0, packet.Raw),
            new EntityVitalObservation
            {
                EntityId = instanceId,
                CurrentHp = hp,
                MaxHp = null
            });
        collectionPolicy?.OnBossMetadataChanged();
    }

    public void AppendNpcHp(in PacketObservationSource packet, int instanceId, long hp, long maxHp)
    {
        instanceId = ResolveLifecycleId(instanceId);
        var state = GetOrAddNpcState(instanceId);
        state.Hp = hp;
        state.MaxHp = maxHp;
        state.HpRaw = packet.Raw;
        state.HpObservedAtMilliseconds = ResolvePacketOffsetMilliseconds(in packet);
        state.HpCapturedAtMilliseconds = packet.CaptureTimestampMilliseconds;
        if (GroupFrameTracker.CountsHp(packet.Opcode, packet.CaptureTimestampMilliseconds, ref state.DirectHpCapturedAtMilliseconds))
            state.CountedHp = (hp, packet.Raw);
        if (hp == 0)
            state.BattleToggledOn = false;
        AddKnownEntity(instanceId);
        if (collectionPolicy is not null && !collectionPolicy.ShouldAppendEntityVitalObservation())
            return;
        var stamp = CreateStamp(in packet);
        state.HpObservedAtMilliseconds = stamp.OffsetTicks / TimeSpan.TicksPerMillisecond;
        journal.Append(
            CreateHeader(in stamp, instanceId, 0, packet.Raw),
            new EntityVitalObservation
            {
                EntityId = instanceId,
                CurrentHp = hp,
                MaxHp = maxHp
            });
        collectionPolicy?.OnBossMetadataChanged();
    }

    public void SetNpcBattle(in PacketObservationSource packet, int instanceId, bool isActive, long timeLimitMilliseconds = 0)
    {
        instanceId = ResolveLifecycleId(instanceId);
        var state = GetOrAddNpcState(instanceId);
        state.BattleToggledOn = isActive && state.Hp != 0;
        state.TimeLimit = isActive && timeLimitMilliseconds > 0 ? (timeLimitMilliseconds, packet.CaptureTimestampMilliseconds) : null;
        AddKnownEntity(instanceId);
        if (collectionPolicy is not null && !collectionPolicy.ShouldAppendExtendedObservation())
            return;
        AppendNpcBattle(in packet, instanceId, isActive, timeLimitMilliseconds, 0);
        collectionPolicy?.OnBossMetadataChanged();
    }

    private void AppendNpcBattle(in PacketObservationSource packet, int instanceId, bool isActive, long timeLimitMilliseconds, long elapsedMilliseconds)
    {
        var stamp = CreateStamp(in packet);
        journal.Append(
            CreateHeader(in stamp, instanceId, 0, packet.Raw),
            new StateObservation
            {
                EntityId = instanceId,
                StateCode = StateCodes.NpcBattle,
                Value0 = isActive ? 1 : 0,
                Value1 = timeLimitMilliseconds,
                DetailRaw = elapsedMilliseconds
            });
    }

    public void ToggleNpcBattle(in PacketObservationSource packet, int instanceId)
    {
        instanceId = ResolveLifecycleId(instanceId);
        var state = GetOrAddNpcState(instanceId);
        var next = !(state.BattleToggledOn ?? false);
        state.BattleToggledOn = next && state.Hp != 0;
        AddKnownEntity(instanceId);
        if (collectionPolicy is not null && !collectionPolicy.ShouldAppendExtendedObservation())
            return;
        var stamp = CreateStamp(in packet);
        journal.Append(
            CreateHeader(in stamp, instanceId, 0, packet.Raw),
            new StateObservation
            {
                EntityId = instanceId,
                StateCode = StateCodes.NpcBattleToggle,
                Value0 = 0,
                Value1 = 0,
                DetailRaw = 0
            });
        collectionPolicy?.OnBossMetadataChanged();
    }

    public void AppendStaggerGauge(in PacketObservationSource packet, int instanceId, long current, long max)
    {
        instanceId = ResolveLifecycleId(instanceId);
        AddKnownEntity(instanceId);
        if (collectionPolicy is not null && !collectionPolicy.ShouldAppendExtendedObservation())
            return;
        var stamp = CreateStamp(in packet);
        journal.Append(
            CreateHeader(in stamp, instanceId, 0, packet.Raw),
            new StateObservation
            {
                EntityId = instanceId,
                StateCode = StateCodes.StaggerGauge,
                Value0 = current,
                Value1 = max,
                DetailRaw = 0
            });
    }

    // Always kept, also in a boss scene that isn't recording: the group frame goes by it, and it's rare.
    public void AppendBossTarget(in PacketObservationSource packet, int targetId)
    {
        targetId = ResolveLifecycleId(targetId);
        var stamp = CreateStamp(in packet);
        journal.Append(
            CreateHeader(in stamp, targetId, 0, packet.Raw),
            new StateObservation
            {
                EntityId = targetId,
                StateCode = StateCodes.BossTarget,
                Value0 = 0,
                Value1 = 0,
                DetailRaw = 0
            });
    }

    // Always kept, like the boss frame's target: a few a minute.
    public void AppendPing(in PacketObservationSource packet, double milliseconds)
    {
        var stamp = CreateStamp(in packet);
        journal.Append(
            CreateHeader(in stamp, 0, 0, packet.Raw),
            new StateObservation
            {
                EntityId = 0,
                StateCode = StateCodes.Ping,
                Value0 = (long)Math.Round(milliseconds * 1000),
                Value1 = 0,
                DetailRaw = 0
            });
    }

    // Always kept, like the ping: one or two a dungeon.
    public void AppendDungeonCleared(in PacketObservationSource packet)
    {
        var stamp = CreateStamp(in packet);
        journal.Append(
            CreateHeader(in stamp, 0, 0, packet.Raw),
            new StateObservation
            {
                EntityId = 0,
                StateCode = StateCodes.DungeonCleared,
                Value0 = 0,
                Value1 = 0,
                DetailRaw = 0
            });
    }

    public void AppendPosition(in PacketObservationSource packet, int entityId, System.Numerics.Vector3 position)
    {
        var stamp = CreateStamp(in packet);
        var (value0, value1) = StateCodes.PackPosition(position);
        journal.Append(
            CreateHeader(in stamp, entityId, 0, packet.Raw),
            new StateObservation
            {
                EntityId = entityId,
                StateCode = StateCodes.Position,
                Value0 = value0,
                Value1 = value1,
                DetailRaw = 0
            });
    }

    // Kept like the aura opens whose levels it stands beside. No target in the header: a state naming its entity as the
    // target is read as a summon.
    // ponytail: one state per passive and spawn, not deduplicated; dedupe per map if crowded towns bloat the journal.
    // ponytail: a boss scene keeps nothing from before the pull, spawns included; seed the map's known levels at the pull
    // if Boss-mode users miss them.
    public void AppendSkillLevel(in PacketObservationSource packet, int entityId, uint effectId, int level)
    {
        if (collectionPolicy is not null && !collectionPolicy.ShouldAppendExtendedObservation())
            return;
        entityId = ResolveLifecycleId(entityId);
        var stamp = CreateStamp(in packet);
        journal.Append(
            CreateHeader(in stamp, entityId, 0, packet.Raw),
            new StateObservation
            {
                EntityId = entityId,
                StateCode = StateCodes.SkillLevel,
                Value0 = effectId,
                Value1 = level,
                DetailRaw = 0
            });
    }

    // Kept like the stagger gauge, and in a boss scene its boss's death just froze (ShouldAppendKill). The killer in the
    // header, no target there (a state naming its entity as the target is read as a summon).
    public void AppendKill(in PacketObservationSource packet, int killedId, int killerId)
    {
        if (collectionPolicy is not null && !collectionPolicy.ShouldAppendKill(in packet))
            return;
        killedId = ResolveLifecycleId(killedId);
        killerId = ResolveLifecycleId(killerId);
        var stamp = CreateStamp(in packet);
        journal.Append(
            CreateHeader(in stamp, killerId, 0, packet.Raw),
            new StateObservation
            {
                EntityId = killedId,
                StateCode = StateCodes.Kill,
                Value0 = killerId,
                Value1 = 0,
                DetailRaw = 0
            });
        collectionPolicy?.OnKillAppended();
    }

    // Kept like the kill message, with the count the frame before named (-1: none yet), also one left out.
    public void AppendKillCredit(in PacketObservationSource packet, long count)
    {
        var previous = _lastKillCredit;
        _lastKillCredit = count;
        if (collectionPolicy is not null && !collectionPolicy.ShouldAppendKill(in packet))
            return;
        var stamp = CreateStamp(in packet);
        journal.Append(
            CreateHeader(in stamp, 0, 0, packet.Raw),
            new StateObservation
            {
                EntityId = 0,
                StateCode = StateCodes.KillCredit,
                Value0 = count,
                Value1 = previous,
                DetailRaw = 0
            });
        collectionPolicy?.OnKillAppended();
    }

    public void AppendNpc2136State(in PacketObservationSource packet, int instanceId, long sequence, long value0)
    {
        instanceId = ResolveLifecycleId(instanceId);
        var state = GetOrAddNpcState(instanceId);
        state.Sequence2136 = sequence;
        state.Value2136 = value0;
        AddKnownEntity(instanceId);
        var stamp = CreateStamp(in packet);
        journal.Append(
            CreateHeader(in stamp, instanceId, 0, packet.Raw),
            new StateObservation
            {
                EntityId = instanceId,
                StateCode = 2136,
                Value0 = sequence,
                Value1 = value0,
                DetailRaw = 0
            });
    }

    public void AppendNpc0140Value(in PacketObservationSource packet, int instanceId, long value0)
    {
        instanceId = ResolveLifecycleId(instanceId);
        var state = GetOrAddNpcState(instanceId);
        state.Value0140 = value0;
        AddKnownEntity(instanceId);
        var stamp = CreateStamp(in packet);
        journal.Append(
            CreateHeader(in stamp, instanceId, 0, packet.Raw),
            new StateObservation
            {
                EntityId = instanceId,
                StateCode = 140,
                Value0 = value0,
                Value1 = 0,
                DetailRaw = 0
            });
    }

    public void AppendNpc0240Value(in PacketObservationSource packet, int instanceId, long value0)
    {
        instanceId = ResolveLifecycleId(instanceId);
        var state = GetOrAddNpcState(instanceId);
        state.Value0240 = value0;
        AddKnownEntity(instanceId);
        var stamp = CreateStamp(in packet);
        journal.Append(
            CreateHeader(in stamp, instanceId, 0, packet.Raw),
            new StateObservation
            {
                EntityId = instanceId,
                StateCode = 240,
                Value0 = value0,
                Value1 = 0,
                DetailRaw = 0
            });
    }

    public void AppendNpc4636State(in PacketObservationSource packet, int instanceId, byte state0, byte state1)
    {
        instanceId = ResolveLifecycleId(instanceId);
        var state = GetOrAddNpcState(instanceId);
        state.State4636 = (state0, state1);
        AddKnownEntity(instanceId);
        var stamp = CreateStamp(in packet);
        journal.Append(
            CreateHeader(in stamp, instanceId, 0, packet.Raw),
            new StateObservation
            {
                EntityId = instanceId,
                StateCode = 4636,
                Value0 = state0,
                Value1 = state1,
                DetailRaw = 0
            });
    }

    public void AppendSummon(in PacketObservationSource packet, int ownerId, int summonInstanceId)
    {
        ownerId = ResolveLifecycleId(ownerId);
        summonInstanceId = ResolveLifecycleId(summonInstanceId);
        AddKnownEntity(ownerId);
        AddKnownEntity(summonInstanceId);
        EntityIngress.SummonOwnerByInstance[summonInstanceId] = ownerId;
        GetOrAddNpcState(summonInstanceId).Kind = NpcKind.Summon;
        var stamp = CreateStamp(in packet);
        journal.Append(
            CreateHeader(in stamp, ownerId, summonInstanceId, packet.Raw),
            new StateObservation
            {
                EntityId = summonInstanceId,
                StateCode = 0,
                Value0 = ownerId,
                Value1 = 0,
                DetailRaw = 0
            });
    }

    private long MapFlushId(long flushId)
    {
        if (nextFlushId is null || flushId <= 0)
            return flushId;

        if (_mappedFlushIds.TryGetValue(flushId, out var mapped))
            return mapped;

        mapped = nextFlushId();
        _mappedFlushIds[flushId] = mapped;
        return mapped;
    }

    private TimelineStamp CreateStamp(in PacketObservationSource packet) =>
        clock.CreateStamp(packet.CaptureTimestampMilliseconds, MapFlushId(packet.FlushId));

    private ObservedEventHeader CreateHeader(in TimelineStamp stamp, int sourceEntityId, int targetEntityId, RawPacketReference raw)
        => new(sceneSessionId(), stamp, sourceEntityId, targetEntityId, raw);

    private long ResolvePacketOffsetMilliseconds(in PacketObservationSource packet) =>
        Math.Max(0, packet.CaptureTimestampMilliseconds - clock.SceneStartedAtMilliseconds);

    private MapEntityIngressState EntityIngress => _mapContext.Entities;

    private RuntimeNpcState GetOrAddNpcState(int instanceId)
    {
        if (!EntityIngress.NpcStates.TryGetValue(instanceId, out var state))
        {
            state = new RuntimeNpcState();
            EntityIngress.NpcStates[instanceId] = state;
        }

        return state;
    }

    private void AddKnownEntity(int entityId)
    {
        if (entityId > 0)
            EntityIngress.KnownEntities.Add(entityId);
    }
}
