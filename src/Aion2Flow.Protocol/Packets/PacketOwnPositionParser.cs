using System.Buffers.Binary;
using System.Numerics;
using Cloris.Aion2Flow.Protocol.Readers;

namespace Cloris.Aion2Flow.Protocol.Packets;

// Frames besides the player's own auras that say where the player (self) stands, each checked against the player's
// own aura positions (66 recordings of a Cleric, 3 Dec 2026; upstream's replay logs of other classes agree):
// - aimed at them by someone else, where the target stands: an NPC's aimed skill 0x0938 [source][mode][skill u32]
//   [marker][flag 2][target][bearing f32][x, y, z]... (94 % within 2 m) and a player's 0x1C38, the same head, then
//   [4 bytes][x, y, z]...; a player's 0x0338 [source][0][target][skill u32][byte][instance][x, y, z][7 or 8 bytes], of
//   an 8-digit skill only (89 %; an NPC's 7-digit one holds another spot, 17 m off in the median, but for 1803012, the
//   waves of Ludra's Trial, which aim at every player a second before they hit: 0.4 m off, 2.0 m at the 90th percentile
//   of 92, 27 Dec 2026); a skill effect 0x0E38 [source][mode][target][skill u32][byte][instance][x, y, z][6 bytes]
//   [x, y, z] (87 %, 93 % within 0.1 s of an aura; with 7 bytes between, a spot about 2 m off: loose);
// - where the server stops them, their entity first: 0x1638 [entity][varint][u32][x, y, z][3 bytes] (Salvation
//   breaking a knock-back, 96 %), 0x3E37 and 0x3F37 [entity][2 bytes][x, y, z][2 bytes] (100 % within 0.1 s of an aura).
// False for any other frame, one about someone else and any other layout. packet: the frame, its length first.
internal static class PacketOwnPositionParser
{
    public static bool TryRead(ReadOnlySpan<byte> packet, int self, out Vector3 position, out bool loose)
    {
        position = default;
        loose = false;
        var reader = new PacketSpanReader(packet);
        if (self <= 0 || !reader.TryReadVarInt(out _) || reader.Remaining < 2)
            return false;

        var (opcode0, opcode1) = (packet[reader.Offset], packet[reader.Offset + 1]);
        reader.TryAdvance(2);
        int source, target, entity, skill;
        byte flag;
        switch (opcode0, opcode1)
        {
            case (0x09 or 0x1c, 0x38):
                if (!reader.TryReadVarInt(out source) || !reader.TryReadVarInt(out _) || !reader.TryAdvance(5) ||
                    !reader.TryReadByte(out flag) || !reader.TryReadVarInt(out target) ||
                    flag != 2 || target != self || source == self || reader.Remaining < 16)
                    return false;
                return TryReadAt(reader.RemainingSpan[4..], out position);
            case (0x03, 0x38):
                if (!reader.TryReadVarInt(out source) || !reader.TryReadVarInt(out _) || !reader.TryReadVarInt(out target) ||
                    !reader.TryReadUInt32Le(out skill) || !reader.TryAdvance(1) || !reader.TryReadVarInt(out _) ||
                    target != self || source == self || skill is < 10_000_000 and not 1_803_012 || reader.Remaining is not (19 or 20))
                    return false;
                return TryReadAt(reader.RemainingSpan, out position);
            case (0x0e, 0x38):
                if (!reader.TryReadVarInt(out source) || !reader.TryReadVarInt(out _) || !reader.TryReadVarInt(out target) ||
                    !reader.TryAdvance(5) || !reader.TryReadVarInt(out _) ||
                    target != self || source == self || reader.Remaining is not (30 or 31))
                    return false;
                loose = reader.Remaining == 31;
                return TryReadAt(reader.RemainingSpan, out position);
            case (0x16, 0x38):
                if (!reader.TryReadVarInt(out entity) || !reader.TryReadVarInt(out _) || !reader.TryAdvance(4) ||
                    entity != self || reader.Remaining != 15)
                    return false;
                return TryReadAt(reader.RemainingSpan, out position);
            case (0x3e or 0x3f, 0x37):
                if (!reader.TryReadVarInt(out entity) || !reader.TryAdvance(2) || entity != self || reader.Remaining != 14)
                    return false;
                return TryReadAt(reader.RemainingSpan, out position);
            default:
                return false;
        }
    }

    // at: 12 bytes or more (each case's length check).
    private static bool TryReadAt(ReadOnlySpan<byte> at, out Vector3 position)
    {
        position = new Vector3(BinaryPrimitives.ReadSingleLittleEndian(at), BinaryPrimitives.ReadSingleLittleEndian(at[4..]),
            BinaryPrimitives.ReadSingleLittleEndian(at[8..]));
        return MapPosition.IsOnMap(position);
    }
}
