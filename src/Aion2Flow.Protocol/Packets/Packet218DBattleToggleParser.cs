using System.Buffers.Binary;
using Cloris.Aion2Flow.Protocol.Readers;

namespace Cloris.Aion2Flow.Protocol.Packets;

// EndsAtUnixMilliseconds: when the boss's time limit runs out, by the server's clock; 0 without one.
internal readonly record struct Packet218DBattleToggle(int NpcId, bool? IsActive, int TailLength, long EndsAtUnixMilliseconds = 0);

internal static class Packet218DBattleToggleParser
{
    public static bool TryParse(ReadOnlySpan<byte> packet, out Packet218DBattleToggle result)
    {
        result = default;

        var reader = new PacketSpanReader(packet);
        if (!reader.TryReadVarInt(out _)) return false;
        if (reader.Remaining < 2) return false;
        if (packet[reader.Offset] != 0x21 || packet[reader.Offset + 1] != 0x8d) return false;
        if (!reader.TryAdvance(2)) return false;

        if (!reader.TryReadVarInt(out var npcId)) return false;
        if (npcId == 0) return false;

        // The first byte is 1 when the boss has a time limit: 8 more bytes then say when it runs out (Unix ms, 4 to 10 minutes
        // ahead; seen 52 times, all with battle on).
        bool? isActive = null;
        var endsAt = 0L;
        if (reader.Remaining >= 2 &&
            packet[reader.Offset] is 0x00 or 0x01 &&
            packet[reader.Offset + 1] is 0x00 or 0x01)
        {
            isActive = packet[reader.Offset + 1] == 0x01;
            if (packet[reader.Offset] == 0x01 && reader.Remaining >= 10)
                endsAt = BinaryPrimitives.ReadInt64LittleEndian(packet[(reader.Offset + 2)..]);
        }

        result = new Packet218DBattleToggle(npcId, isActive, reader.Remaining, endsAt);
        return true;
    }
}
