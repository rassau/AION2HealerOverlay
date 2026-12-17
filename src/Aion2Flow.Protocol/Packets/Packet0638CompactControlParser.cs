using Cloris.Aion2Flow.Protocol.Combat;
using Cloris.Aion2Flow.Protocol.Readers;

namespace Cloris.Aion2Flow.Protocol.Packets;

internal readonly record struct Packet0638CompactControl(int SourceId, ResourceEffectRef BodyResourceEffectRef, int Marker, int Flag);

internal static class Packet0638CompactControlParser
{
    public static bool TryParse(ReadOnlySpan<byte> packet, out Packet0638CompactControl result)
    {
        result = default;

        var reader = new PacketSpanReader(packet);
        if (!reader.TryReadVarInt(out var length)) return false;
        if (length <= 3 || length != packet.Length + 4 - reader.Offset) return false;
        if (reader.Remaining < 2) return false;
        if (packet[reader.Offset] != 0x06 || packet[reader.Offset + 1] != 0x38) return false;
        if (!reader.TryAdvance(2)) return false;

        if (!reader.TryReadVarInt(out var sourceId)) return false;
        if (!reader.TryReadUInt32Le(out var bodyResourceEffectRefRaw)) return false;
        if (!reader.TryReadByte(out var marker)) return false;
        if (!reader.TryReadByte(out var flag)) return false;
        // Since 16 Dec 2026 (Season 2) one more byte, 0 or 1, unread: all 57,546 recorded that evening had it, and none
        // was read until b135, so no 0x0238 opener was closed.
        if (reader.Remaining > 1) return false;

        result = new Packet0638CompactControl(sourceId, ResourceEffectRef.FromRaw(bodyResourceEffectRefRaw), marker, flag);
        return true;
    }
}
