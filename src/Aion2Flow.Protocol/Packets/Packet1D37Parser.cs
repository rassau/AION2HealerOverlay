using System.Numerics;
using Cloris.Aion2Flow.Protocol.Readers;

namespace Cloris.Aion2Flow.Protocol.Packets;

// Speed: which way and how fast the player moves on the map plane (x east, y south), in the game's units of about 10 cm/s,
// when the mask (GroupCode) says the frame has it: a signed byte for x after the count if the mask has 0x02, then one for
// y if it has 0x04, a part left out being 0; null with neither (masks 1 and 33). Fitted against moving players' tracks in
// the Abyss, dungeons, battlefields and towns (r 0.84-0.92; masks 39, 47 and 0x2A37's 31 carry both, 35 and 43 x only,
// 37, 45, 5 and 13 y only).
internal readonly record struct Packet1D37State(
    int SourceId,
    int GroupCode,
    int StateCode,
    int TailLength,
    Vector2? Speed);

// 0x1D37, and 0x2A37 in flight: [entity][mask, a byte][count, a byte][the speed, by the mask]... (NPCs' counts often
// reach 0x80 and more, players' never).
internal static class Packet1D37Parser
{
    public static bool TryParse(ReadOnlySpan<byte> packet, out Packet1D37State result)
    {
        result = default;

        var reader = new PacketSpanReader(packet);
        if (!reader.TryReadVarInt(out _)) return false;
        if (reader.Remaining < 2) return false;
        if (packet[reader.Offset] is not (0x1d or 0x2a) || packet[reader.Offset + 1] != 0x37) return false;
        reader.TryAdvance(2);

        if (!reader.TryReadVarInt(out var sourceId)) return false;
        if (!reader.TryReadByte(out var groupCode)) return false;
        if (!reader.TryReadByte(out var stateCode)) return false;

        var tail = reader.RemainingSpan;
        var at = 0;
        sbyte? x = (groupCode & 0x02) != 0 && at < tail.Length ? (sbyte)tail[at++] : null;
        sbyte? y = (groupCode & 0x04) != 0 && at < tail.Length ? (sbyte)tail[at] : null;
        result = new Packet1D37State(
            sourceId,
            groupCode,
            stateCode,
            tail.Length,
            x is null && y is null ? null : new Vector2(x ?? 0, y ?? 0));
        return true;
    }
}
