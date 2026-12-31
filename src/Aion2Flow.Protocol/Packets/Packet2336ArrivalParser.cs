using Cloris.Aion2Flow.Protocol.Readers;

namespace Cloris.Aion2Flow.Protocol.Packets;

// The player arrived where 0x2136 sent them (map change, teleport, respawn), with that place's x, y, z. It was 0x2336
// (6 zero bytes, x, y, z, a count, 2 bytes) until the game update of 11 Nov 2026 made it 0x5196 (2 bytes, x, y, z,
// 10 bytes), and the one of 18 Nov 2026 0xf84e (4 zero bytes, a varint, x, y, z, a count, 2 zero bytes: x, y, z and the
// count where 0x2336 had them), and the one of 25 Nov 2026 0x9ed7 (x, y, z, 2 bytes, 6 zero bytes, a count, 3 zero
// bytes, as in all 58 of the recordings since), and the one of 2 Dec 2026 0xc836 (2 zero bytes, x, y, z, 2 bytes, a 5,
// 7 zero bytes, at both arrivals recorded since), and the one first seen on 10 Dec 2026 0x6fbf (0x9ed7's layout again,
// at both arrivals recorded since), and the Season 2 update (before 16 Dec 2026) 0x1678 (x, y, z, 6 zero bytes, a count
// 1-5, 3 zero bytes, 2 bytes: 0x6fbf's 2 bytes moved to the end; 27 of 27 arrivals recorded on 16 Dec 2026, each after its
// 0x2136 with its x, y, z, which the backup found until then), and the one of 23 Dec 2026 0xbc30, and the one of 30 Dec 2026
// 0x63b9 (both x, y, z from the 9th byte on: 66 of 67 and 11 of 11 arrivals; once from the 8th, in 23 bytes). Mostly 24 bytes
// after the opcode, 23 when 0xf84e's varint is a single byte.
internal static class Packet2336ArrivalParser
{
    public static bool TryParse(ReadOnlySpan<byte> packet)
    {
        var reader = new PacketSpanReader(packet);
        if (!reader.TryReadVarInt(out _)) return false;
        if (reader.Remaining < 2) return false;
        if ((packet[reader.Offset], packet[reader.Offset + 1]) is not ((0x23, 0x36) or (0x51, 0x96) or (0xf8, 0x4e) or (0x9e, 0xd7) or (0xc8, 0x36) or (0x6f, 0xbf) or (0x16, 0x78) or (0xbc, 0x30) or (0x63, 0xb9))) return false;
        reader.TryAdvance(2);

        return reader.Remaining >= 20;
    }
}
