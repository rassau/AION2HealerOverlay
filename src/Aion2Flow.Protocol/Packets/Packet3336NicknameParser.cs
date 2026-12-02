using System.Buffers.Binary;
using Cloris.Aion2Flow.Protocol.Readers;

namespace Cloris.Aion2Flow.Protocol.Packets;

internal readonly record struct Packet3336Nickname(int PlayerId, string Nickname, int NicknameLength, int TailOffset, int? OriginServerId, byte FactionCode, string LegionName);

internal static class Packet3336NicknameParser
{
    private const byte CurrentNamePrefix = 0x5f;
    private const byte CurrentContinuedNamePrefix = 0xdf;
    private const byte CurrentExtendedNamePrefix = 0x5e;
    private const byte CurrentNameMarker = 0x37;
    private const byte CurrentCrossServerNameMarker = 0x3f;

    public static bool TryParse(ReadOnlySpan<byte> packet, out Packet3336Nickname result)
    {
        result = default;

        var reader = new PacketSpanReader(packet);
        if (!reader.TryReadVarInt(out _)) return false;
        return TryParsePayload(packet[reader.Offset..], out result);
    }

    public static bool TryParsePayload(ReadOnlySpan<byte> payload, out Packet3336Nickname result)
    {
        result = default;

        var reader = new PacketSpanReader(payload);
        if (reader.Remaining < 2) return false;
        if (payload[reader.Offset] != 0x33 || payload[reader.Offset + 1] != 0x36) return false;
        reader.TryAdvance(2);

        if (!reader.TryReadVarInt(out var playerId)) return false;
        if (!TryReadNamePreamble(ref reader)) return false;
        if (!NicknameParserUtil.TryReadLengthPrefixedNickname(payload, reader.Offset, out var sanitizedName, out var nicknameLength, out var tailOffset)) return false;
        if (!NicknameParserUtil.TryReadOriginServerIdLe16(payload, tailOffset, out var originServerId)) return false;

        var postServerOffset = tailOffset + sizeof(ushort);
        if (postServerOffset + sizeof(int) + 1 > payload.Length) return false;

        var directFactionCode = NicknameParserUtil.TryReadFactionCode(payload, postServerOffset + sizeof(int));
        var factionCode = NicknameParserUtil.SelectFactionCode(directFactionCode, originServerId);
        var identityTailOffset = postServerOffset + sizeof(int) + 1;
        result = new Packet3336Nickname(playerId, sanitizedName, nicknameLength, identityTailOffset, originServerId, factionCode, string.Empty);
        return true;
    }

    // The character's number (6 bytes, the server's 2 on top, as party lists and loot owners name characters), which the
    // packet holds at no fixed place: in the record [current map, 4 bytes, current map again, 4 bytes, a saved place's map,
    // x, y, z][the number][current z][a 1]. Found by that shape from where the header ends: exactly one place fit in each
    // of the 128 own-character packets of 38 recordings (1 Dec 2026), with the number party lists, log-in packets and the
    // player's own loot named; none of the 42.5 million places in the other packets of all 58 recordings fit. 0 when
    // not exactly one place fits. packet and tailOffset as TryParse took and gave them.
    public static long ReadCharacterNumber(ReadOnlySpan<byte> packet, int tailOffset)
    {
        var reader = new PacketSpanReader(packet);
        if (!reader.TryReadVarInt(out _)) return 0;

        var payload = packet[reader.Offset..];
        long found = 0;
        for (var k = tailOffset + 32; k + 20 <= payload.Length; k++)
        {
            var number = BinaryPrimitives.ReadInt64LittleEndian(payload[k..]);
            var map = BinaryPrimitives.ReadUInt32LittleEndian(payload[(k - 32)..]);
            if ((ulong)number >> 48 is < 1000 or > 2999 || (number & 0xFFFF_FFFF_FFFF) == 0 || payload[k + 12] != 0x01
                || map == 0 || BinaryPrimitives.ReadUInt32LittleEndian(payload[(k - 24)..]) != map
                || !IsPlace(payload, k - 12) || !IsPlace(payload, k - 8) || !IsPlace(payload, k - 4) || !IsPlace(payload, k + 8))
                continue;

            if (found != 0)
                return 0;

            found = number;
        }

        return found;

        // A coordinate in cm: a number, within 10 km.
        static bool IsPlace(ReadOnlySpan<byte> bytes, int at) =>
            BinaryPrimitives.ReadSingleLittleEndian(bytes[at..]) is var value && float.IsFinite(value) && Math.Abs(value) <= 1e6f;
    }

    private static bool TryReadNamePreamble(ref PacketSpanReader reader)
    {
        if (!reader.TryReadByte(out var prefix))
        {
            return false;
        }

        switch (prefix)
        {
            case CurrentNamePrefix:
            case CurrentContinuedNamePrefix:
                break;
            case CurrentExtendedNamePrefix:
                if (!reader.TryReadByte(out _))
                {
                    return false;
                }

                break;
            default:
                return false;
        }

        return reader.TryReadVarInt(out _) &&
            reader.TryReadByte(out var marker) &&
            marker is CurrentNameMarker or CurrentCrossServerNameMarker;
    }
}
