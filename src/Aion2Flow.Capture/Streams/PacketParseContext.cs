using Cloris.Aion2Flow.Protocol.Packets;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.SceneRuntime.Observation;

namespace Cloris.Aion2Flow.Capture.Streams;

internal ref struct PacketParseContext(
    IRuntimeObservationSink sink,
    SceneObservationWriter writer,
    PacketFlushState flushState,
    PacketPlayerGroupState playerGroupState,
    Func<ProtocolRoundTripObservation, double?>? protocolRoundTripObserver,
    in TcpConnection connection,
    in PacketProcessingTimestamp timestamp,
    long captureSequence)
{
    public readonly IRuntimeObservationSink Sink = sink;
    public readonly SceneObservationWriter Writer = writer;
    public readonly TcpConnection Connection = connection;
    public readonly long TimestampMilliseconds = timestamp.TimelineUnixMilliseconds;
    public readonly long ArrivalTimestamp = timestamp.ArrivalTimestamp;
    public readonly long CaptureSequence = captureSequence;
    public bool Parsed;
    public PacketStructurePath CurrentStructurePath { get; private set; }
    public readonly PacketStructureReference CurrentStructure => CurrentStructurePath.Leaf;

    public readonly bool TryRegisterPartyStatusMember(int entityId) => playerGroupState.TryRegisterPartyStatusMember(entityId);

    public readonly bool TryRegisterForceStatusMember(int entityId) => playerGroupState.TryRegisterForceStatusMember(entityId);

    // A new map scope (the scene's new map): the status's first rows per map start over, and GroupLeaves' ties to this map's
    // entities.
    public readonly void ResetPlayerGroupStatus()
    {
        playerGroupState.Reset();
        GroupLeaves.MapChanged();
    }

    public readonly void RememberStatMaxHp(int entityId, long maxHp) => playerGroupState.RememberStatMaxHp(entityId, maxHp);

    public readonly bool TryGetStatMaxHp(int entityId, out long maxHp) => playerGroupState.TryGetStatMaxHp(entityId, out maxHp);

    public readonly void SetLocalPlayer(int entityId) => playerGroupState.LocalPlayerId = entityId;

    public readonly int LocalPlayerId => playerGroupState.LocalPlayerId;

    public readonly void SetServerClock(long serverUnixMilliseconds) => playerGroupState.ServerClockLeadMilliseconds = serverUnixMilliseconds - TimestampMilliseconds;

    // This moment by the server's clock (Unix ms); by this PC's until the connection's first round trip echo.
    public readonly long ServerNowMilliseconds => TimestampMilliseconds + playerGroupState.ServerClockLeadMilliseconds;

    public readonly void RememberCast(int sourceId, uint skill) => playerGroupState.RememberCast(sourceId, skill, TimestampMilliseconds);

    public readonly int MatchOwnSkill(uint skill) => playerGroupState.MatchOwnSkill(skill, TimestampMilliseconds);

    public readonly void ArmArrivalBackup(uint x, uint y, uint z) => playerGroupState.ArmArrivalBackup(x, y, z, TimestampMilliseconds);

    public readonly void DisarmArrivalBackup() => playerGroupState.DisarmArrivalBackup();

    public readonly bool MatchArrivalBackup(ReadOnlySpan<byte> body) => playerGroupState.MatchArrivalBackup(body, TimestampMilliseconds);

    // The spot the last map-change announcement gave, if `body` holds it (PacketPlayerGroupState.TryGetAnnouncedSpot).
    public readonly bool TryGetAnnouncedSpot(ReadOnlySpan<byte> body, out System.Numerics.Vector3 spot) =>
        playerGroupState.TryGetAnnouncedSpot(body, TimestampMilliseconds, out spot);

    // A group member's position, as this packet gives it, into the journal at most once a second: buff ranges read it, and
    // it goes into the history with the rest.
    public readonly void JournalPosition(ushort opcode, int payloadLength, int entityId, System.Numerics.Vector3 position)
    {
        if (playerGroupState.IsGroupMember(entityId) && playerGroupState.TryTakePositionSlot(entityId, TimestampMilliseconds))
            Sink.AppendPosition(CreateObservationSource(opcode, payloadLength), entityId, position);
    }

    // Where you stand, from a frame of yours other than your auras (those count as anyone's, PacketStateHandler): kept
    // as PlayerPositions.UpdateEntity keeps it (a loose fix only while no exact one is under 2 s old), then, if kept,
    // into the journal (buff ranges, the history) and the cube check, as your auras' are. Only frames as the stream
    // brings them: a slice the parser tries out could hold anything. Where the server stops you (0x1638, 0x3E37, 0x3F37)
    // or a square of Ludra's Trial strikes you (0x0438) is a halt: your position never runs on past it.
    public readonly void FixOwnPosition(ushort opcode, int payloadLength, System.Numerics.Vector3 position, bool loose = false)
    {
        if (LocalPlayerId <= 0 || !MapPosition.IsOnMap(position) || !PacketStateHandler.IsStreamFrame(CurrentStructurePath) ||
            !PlayerPositions.UpdateEntity(LocalPlayerId, position, TimestampMilliseconds, loose, halt: opcode is 0x0438 or 0x1638 or 0x3E37 or 0x3F37))
            return;

        JournalPosition(opcode, payloadLength, LocalPlayerId, position);
        HiddenCubes.Approached(position, TimestampMilliseconds);
    }

    // A step of an NPC's cast, or its hit on you (value: the cast's length in ms, the damage), with what's known of the NPC,
    // for the frame "Next mechanic" (BossCasts). Only frames as the stream brings them, as for your position.
    public readonly void TellBossCast(BossCasts.Step step, int entityId, int skill, int value = 0)
    {
        if (!BossCasts.Wants(skill) || !PacketStateHandler.IsStreamFrame(CurrentStructurePath))
            return;

        Sink.TryGetNpcRuntimeState(entityId, out var npc);
        BossCasts.Add(new BossCasts.Cast(step, entityId, npc.NpcCode ?? 0, npc.Kind == NpcKind.Boss, skill, TimestampMilliseconds, value,
            npc is { Hp: long hp, MaxHp: > 0 and long max } ? 100d * hp / max : 100));
    }

    public readonly void JournalCharacterPosition(ushort opcode, int payloadLength, long characterId, System.Numerics.Vector3 position)
    {
        foreach (var entityId in PlayerPositions.EntitiesOf(characterId))
            JournalPosition(opcode, payloadLength, entityId, position);
    }

    public readonly long FlushId => flushState.CurrentFlushId;

    public readonly PacketObservationSource CreateObservationSource(ushort opcode, int payloadLength, long captureSequence = 0)
        => new(TimestampMilliseconds, FlushId, opcode, payloadLength, captureSequence > 0 ? captureSequence : CaptureSequence, CurrentStructurePath);

    // The round trip it worked out (ms), if any.
    public readonly double? ObserveProtocolRoundTrip(long clientSentMonotonicMilliseconds)
        => protocolRoundTripObserver?.Invoke(new ProtocolRoundTripObservation(
            Connection,
            clientSentMonotonicMilliseconds,
            ArrivalTimestamp));

    public PacketStructurePath EnterStructure(PacketStructureKind kind, int offset, int length, int bodyOffset, int bodyLength, int siblingIndex)
    {
        var previous = CurrentStructurePath;
        var previousLeaf = previous.Leaf;
        var next = new PacketStructureReference(kind, flushState.NextStructureScopeId(), previousLeaf.ScopeId, previousLeaf.ScopeId == 0 ? 1 : previousLeaf.Depth + 1, siblingIndex, offset, length, bodyOffset, bodyLength);
        CurrentStructurePath = previous.Push(next);
        return previous;
    }

    public void RestoreStructure(PacketStructurePath previous) => CurrentStructurePath = previous;

    public bool MarkParsed()
    {
        Parsed = true;
        return true;
    }
}
