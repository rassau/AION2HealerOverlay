using Cloris.Aion2Flow.Protocol.Readers;

namespace Cloris.Aion2Flow.Protocol.Packets;

// 0x3238: whom a player in sight now acts on: [source entity varint][00][target entity varint], 0 for no one. It comes as
// the target changes, nearly always with that player's aimed skill at it (94 % within 1 s, the 0x3238 first), never for the
// user nor for NPCs, and not again while it stays. 73,178 of 73,178 frames of 6 recordings (8 Nov-1 Dec 2026) had this
// shape, nothing after the target.
internal static class Packet3238TargetParser
{
    public static bool TryParse(ReadOnlySpan<byte> packet, out int sourceId, out int targetId)
    {
        sourceId = 0;
        targetId = 0;
        var reader = new PacketSpanReader(packet);
        if (!reader.TryReadVarInt(out var length) || length != packet.Length + 4 - reader.Offset) return false;
        if (reader.Remaining < 2 || packet[reader.Offset] != 0x32 || packet[reader.Offset + 1] != 0x38) return false;
        reader.TryAdvance(2);
        return reader.TryReadVarInt(out sourceId) && sourceId > 0 &&
            reader.TryReadByte(out var middle) && middle == 0 &&
            reader.TryReadVarInt(out targetId) && targetId >= 0 &&
            reader.Remaining == 0;
    }
}
