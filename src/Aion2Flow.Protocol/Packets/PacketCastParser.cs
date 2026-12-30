using Cloris.Aion2Flow.Protocol.Readers;

namespace Cloris.Aion2Flow.Protocol.Packets;

// Casts as anyone in sight begins them and breaks them off. packet: the frame, its length first.
// - 0x0938, a cast with a cast time begins: [caster][flags][skill u32][level][target flags][target][4 bytes with target flag
//   1][facing f32][x, y, z with target flag 2][length in ms]... Its 0x0238 follows as it goes off, that long after (the
//   length changes: Eternal Ludra casts up to three times as fast near the end). An instant cast has only its 0x0238.
// - 0x0C38, one is broken off: [caster][why u16][skill u32][cooldown].
internal static class PacketCastParser
{
    public static bool TryReadBegun(ReadOnlySpan<byte> packet, out int caster, out int skill, out int milliseconds)
    {
        (skill, milliseconds) = (0, 0);
        return TryReadCaster(packet, 0x09, out var reader, out caster) && reader.TryReadVarInt(out _) && reader.TryReadUInt32Le(out skill) && reader.TryAdvance(1) &&
            reader.TryReadByte(out var target) && reader.TryReadVarInt(out _) && reader.TryAdvance(((target & 1) != 0 ? 4 : 0) + 4 + ((target & 2) != 0 ? 12 : 0)) &&
            reader.TryReadVarInt(out milliseconds) && milliseconds is >= 0 and <= 60_000;
    }

    public static bool TryReadStopped(ReadOnlySpan<byte> packet, out int caster, out int skill)
    {
        skill = 0;
        return TryReadCaster(packet, 0x0c, out var reader, out caster) && reader.TryAdvance(2) && reader.TryReadUInt32Le(out skill);
    }

    private static bool TryReadCaster(ReadOnlySpan<byte> packet, byte opcode, out PacketSpanReader reader, out int caster)
    {
        reader = new PacketSpanReader(packet);
        caster = 0;
        return reader.TryReadVarInt(out _) && reader.TryReadByte(out var opcode0) && opcode0 == opcode && reader.TryReadByte(out var opcode1) && opcode1 == 0x38 &&
            reader.TryReadVarInt(out caster) && caster > 0;
    }
}
