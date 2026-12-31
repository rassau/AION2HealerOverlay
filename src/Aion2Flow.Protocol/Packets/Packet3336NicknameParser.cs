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
        result = new Packet3336Nickname(playerId, sanitizedName, nicknameLength, identityTailOffset, originServerId, factionCode,
            ReadLegionName(payload, identityTailOffset, originServerId, sanitizedName));
        return true;
    }

    // The player's legion: [its number, 8 bytes with the server's 2 on top][the name, length first], at no fixed place some
    // 250 bytes after the header (271-276 bytes after the opcode in each of the 135 own-character packets of 41 recordings,
    // 3 Dec 2026, with the legion the player's own kill messages and their legion mates' spawns named). The first place of
    // that shape within 512 bytes of the header, unless its name is the player's own: the only other place of that shape,
    // some 2,200 bytes further on, holds the player's name. None: no legion. from: where the header ends.
    // ponytail: found by its shape rather than walked to (the walk of Dec 2026 missed the older layout of upstream's replay
    // logs by 4 bytes; the shape found their legion 243-251 bytes after the header, as their own kill messages named it); a
    // character without a legion wasn't in the user's data, so the bound and the name check keep it from a wrong place then,
    // and a legion named like the player goes unread. Walk the packet's fields if a layout change ever fools it.
    private static string ReadLegionName(ReadOnlySpan<byte> payload, int from, int server, string nickname)
    {
        for (var k = from; k < from + 512 && k + sizeof(long) < payload.Length; k++)
        {
            var number = BinaryPrimitives.ReadUInt64LittleEndian(payload[k..]);
            if ((int)(number >> 48) == server && (number & 0xFFFF_FFFF_FFFF) != 0 &&
                NicknameParserUtil.TryReadLengthPrefixedIdentityText(payload, k + sizeof(long), out var legion, out _, out _) && legion != nickname)
                return legion;
        }

        return string.Empty;
    }

    // The character's number (6 bytes, the server's 2 on top, as party lists and loot owners name characters), which the
    // packet holds at no fixed place: in the record [current map, 4 bytes, current map again, 4 bytes, a saved place's map,
    // x, y, z][the number][current z][a 1]. Found by that shape from where the header ends: exactly one place fit in each
    // of the 128 own-character packets of 38 recordings (1 Dec 2026), with the number party lists, log-in packets and the
    // player's own loot named; none of the 42.5 million places in the other packets of all 58 recordings fit. 0 when
    // not exactly one place fits. packet and tailOffset as TryParse took and gave them. The record also says where the
    // player is (build 122): map, its current map (the scene's in 87 of 87 own packets of 14 recordings), and instance, the
    // 4 bytes after it, which copy of that map (the one members in sight named in 80,622 of 80,622 of their heartbeats,
    // 0x1C92/0x2C96 @16); both 0 with no number.
    public static long ReadCharacterNumber(ReadOnlySpan<byte> packet, int tailOffset, out uint map, out uint instance)
    {
        (map, instance) = (0, 0);
        var reader = new PacketSpanReader(packet);
        if (!reader.TryReadVarInt(out _)) return 0;

        var payload = packet[reader.Offset..];
        long found = 0;
        for (var k = tailOffset + 32; k + 20 <= payload.Length; k++)
        {
            var number = BinaryPrimitives.ReadInt64LittleEndian(payload[k..]);
            var current = BinaryPrimitives.ReadUInt32LittleEndian(payload[(k - 32)..]);
            if ((ulong)number >> 48 is < 1000 or > 2999 || (number & 0xFFFF_FFFF_FFFF) == 0 || payload[k + 12] != 0x01
                || current == 0 || BinaryPrimitives.ReadUInt32LittleEndian(payload[(k - 24)..]) != current
                || !IsPlace(payload, k - 12) || !IsPlace(payload, k - 8) || !IsPlace(payload, k - 4) || !IsPlace(payload, k + 8))
                continue;

            if (found != 0)
            {
                (map, instance) = (0, 0);
                return 0;
            }

            (found, map, instance) = (number, current, BinaryPrimitives.ReadUInt32LittleEndian(payload[(k - 28)..]));
        }

        return found;

        // A coordinate in cm: a number, within 10 km.
        static bool IsPlace(ReadOnlySpan<byte> bytes, int at) =>
            BinaryPrimitives.ReadSingleLittleEndian(bytes[at..]) is var value && float.IsFinite(value) && Math.Abs(value) <= 1e6f;
    }

    // The player's own gear score, for the meter's GS column (the user's wish, 16 Dec 2026): [u32 level][u32 gear score]
    // right where the header ends, in 150 of 150 own-character packets of 73 recordings (16 Dec 2026, level 45, gear score
    // 1,000-3,999 in all). 0 when the level isn't 1-60 or the gear score isn't 1-3,999. packet and tailOffset as TryParse
    // took and gave them.
    // ponytail: a fixed place after the header; check it again after game updates.
    public static int ReadGearScore(ReadOnlySpan<byte> packet, int tailOffset)
    {
        var reader = new PacketSpanReader(packet);
        if (!reader.TryReadVarInt(out _)) return 0;

        var payload = packet[reader.Offset..];
        if (tailOffset < 0 || tailOffset + 8 > payload.Length) return 0;

        var gearScore = BinaryPrimitives.ReadInt32LittleEndian(payload[(tailOffset + 4)..]);
        return BinaryPrimitives.ReadInt32LittleEndian(payload[tailOffset..]) is >= 1 and <= 60 && gearScore is >= 1 and <= 3_999 ? gearScore : 0;
    }

    // The prefix, three bytes of flags, the marker: in all 268 own-character packets of 87 recordings (30 Dec 2026) and the 69
    // of upstream's replay logs. Until build 160 the flags were read as one number whose bytes say whether another follows:
    // the usual ones (91 c1 2a, 81 c1 28) pass for that by chance, the Abyss Outland's (11 80 08, 13 80 08) don't, so there
    // you stayed unknown, and with you every distance.
    private static bool TryReadNamePreamble(ref PacketSpanReader reader) =>
        reader.TryReadByte(out var prefix) && prefix is CurrentNamePrefix or CurrentContinuedNamePrefix or CurrentExtendedNamePrefix &&
        reader.TryAdvance(3) &&
        reader.TryReadByte(out var marker) && marker is CurrentNameMarker or CurrentCrossServerNameMarker;
}
