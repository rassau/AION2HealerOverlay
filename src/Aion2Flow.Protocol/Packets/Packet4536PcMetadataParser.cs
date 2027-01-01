using System.Buffers.Binary;
using System.Numerics;
using Cloris.Aion2Flow.Protocol.Readers;

namespace Cloris.Aion2Flow.Protocol.Packets;

// Position: where they stand as they come into sight, x, y, z in cm (see ReadPosition). Side: in PvP areas (the Abyss, the
// PvP boss fights) the player's side there, 1 or 2; 0 elsewhere (see TryParsePayload).
internal readonly record struct Packet4536PcMetadata(int EntityId, string Nickname, int NicknameLength, int TailOffset, int ClassCode, byte FactionCode, int OriginServerId, string LegionName, Vector3? Position = null, byte Side = 0);

internal static class Packet4536PcMetadataParser
{
    public static bool TryParse(ReadOnlySpan<byte> packet, out Packet4536PcMetadata result)
    {
        result = default;

        var reader = new PacketSpanReader(packet);
        if (!reader.TryReadVarInt(out _)) return false;
        return TryParsePayload(packet[reader.Offset..], out result);
    }

    public static bool TryParsePayload(ReadOnlySpan<byte> payload, out Packet4536PcMetadata result)
    {
        result = default;

        var reader = new PacketSpanReader(payload);
        if (reader.Remaining < 2) return false;
        if (payload[reader.Offset] != 0x45 || payload[reader.Offset + 1] != 0x36) return false;
        reader.TryAdvance(2);

        if (!reader.TryReadVarInt(out var entityId)) return false;

        if (!TryReadNamePrefix(payload, ref reader, out var prefix))
        {
            return false;
        }

        if (!NicknameParserUtil.TryReadLengthPrefixedNickname(payload, reader.Offset, out var sanitizedName, out var nicknameLength, out var tailOffset))
        {
            return false;
        }

        var classCode = NicknameParserUtil.TryReadClassCode(payload, tailOffset);
        if (classCode is not { } code)
        {
            return false;
        }

        // The faction byte follows the class code: a frame that ends before it is cut off (as in Packet3336NicknameParser).
        if (tailOffset + sizeof(int) + 1 > payload.Length)
        {
            return false;
        }

        var factionCode = NicknameParserUtil.TryReadFactionCode(payload, tailOffset + sizeof(int));
        var postClassOffset = tailOffset + sizeof(int) + 1;
        TryReadIdentity(payload, postClassOffset, out var originServerId, out var legionName, out var identityTailOffset);
        // The PvP areas' byte between the kind and the flags is the player's side there: the name's prefix 0x17 says it
        // comes (13,202 of 13,202 spawns in the Abyss and the PvP boss fights had it; 502 of 502 with 0x07, in battlefields
        // and PvE, had none), and the user's side had one value, every enemy the other (74 of 74 who fought, Nov-Dec 2026).
        var side = prefix == 0x17 && postClassOffset + 1 < payload.Length && payload[postClassOffset + 1] is 1 or 2 ? payload[postClassOffset + 1] : (byte)0;
        result = new Packet4536PcMetadata(entityId, sanitizedName, nicknameLength, identityTailOffset, code, factionCode, originServerId, legionName, ReadPosition(payload, postClassOffset), side);
        return true;
    }

    // The Abyss rank grade and the combat power at a player spawn's end, `packet` the whole frame: [21 f4 cb 1f][u32 pet]
    // [u32 grade][a byte, or a u32, or both, at times][u32 combat power][00 00 00 00][1-2 bytes]. The grade is 1-19, lower is
    // stronger: all 14,783 player spawns of 24 recordings up to 1 Dec 2026 (Abyss, PvP bosses, battlefields, PvE) had it,
    // but which grade is which rank isn't confirmed, and it changes only with a spawn. The combat power looks normalised in
    // battlefields (many players share one). (0, 0) without the tail, (grade, 0) without a combat power.
    // ponytail: the marker held from 8 Nov to 1 Dec 2026; check it again after game updates (as with the arrival).
    public static (int Rank, int CombatPower) ReadRank(ReadOnlySpan<byte> packet)
    {
        // In the last 64 bytes, after the u32's first byte (0x21, 0x24 or 0x26).
        var from = Math.Max(1, packet.Length - 64);
        var hit = from < packet.Length ? packet[from..].LastIndexOf(RankMarker) : -1;
        if (hit < 0)
            return (0, 0);

        var tail = packet[(from + hit + RankMarker.Length)..];
        if (tail.Length < 17)
            return (0, 0);

        var rank = BinaryPrimitives.ReadInt32LittleEndian(tail[4..]);
        if (rank is < 1 or > 19)
            return (0, 0);

        ReadOnlySpan<int> powerAt = [8, 9, 12, 13];
        foreach (var at in powerAt)
        {
            if (at + 8 > tail.Length)
                continue;

            var power = BinaryPrimitives.ReadInt32LittleEndian(tail[at..]);
            if (power is >= 10_000 and <= 2_000_000 && BinaryPrimitives.ReadInt32LittleEndian(tail[(at + 4)..]) == 0 && tail.Length - (at + 8) is 1 or 2)
                return (rank, power);
        }

        return (rank, 0);
    }

    private static ReadOnlySpan<byte> RankMarker => [0xf4, 0xcb, 0x1f];

    // The player's gear score, for the meter's GS column (the user's wish, 16 Dec 2026), `packet` the whole frame: the one
    // block [u64 character number][u8 n, 1-8][n x (u16 stat id, ascending, i32 value)][u32 level][u32 0][u32 gear score]
    // somewhere in it. In all 73 recordings up to 16 Dec 2026 each group member's spawn had exactly one, at their character
    // number with their heartbeats' gear score (766 of 766); 14,639 of 14,670 strangers' spawns had one, the other 31 a
    // second, false one (an odd stat id, a level out of range, gear score 0). Bounds: the number of a character's shape (as
    // PetProgress.IsCharacter, its low 32 bits not 0), stat ids 1-999, level 1-60, gear score 1-3,999 (the recordings had
    // 1,000-3,999 at level 45, less at lower levels). 0 unless exactly one block passes.
    // ponytail: found by its shape, not walked to through the spawn's fields; check it again after game updates (as with
    // ReadRank's marker).
    public static int ReadGearScore(ReadOnlySpan<byte> packet) => ReadGearScore(packet, out _, out _);

    // From the same block, 0 without it. level: theirs. server: the one in their character's number, in the battle royale theirs, as its
    // kill feed names it (819 of 819 spawns of 30 Dec 2026). Elsewhere one player in five is on another by now: the spawn's own counts
    // there (TryReadIdentity).
    public static int ReadGearScore(ReadOnlySpan<byte> packet, out int level, out int server)
    {
        var found = level = server = 0;
        for (var at = 0; at + 9 <= packet.Length; at++)
        {
            var number = BinaryPrimitives.ReadUInt64LittleEndian(packet[at..]);
            var count = packet[at + 8];
            var end = at + 9 + 6 * count;
            if (count is < 1 or > 8 || number >> 48 is < 1000 or > 2999 || (number >> 32 & 0xFFFF) != 0 || (uint)number == 0 || end + 12 > packet.Length)
                continue;

            var ascending = true;
            for (int k = 0, last = 0; k < count && ascending; k++)
            {
                var id = BinaryPrimitives.ReadUInt16LittleEndian(packet[(at + 9 + 6 * k)..]);
                ascending = id is >= 1 and <= 999 && id > last;
                last = id;
            }

            var gearScore = BinaryPrimitives.ReadInt32LittleEndian(packet[(end + 8)..]);
            if (!ascending || BinaryPrimitives.ReadInt32LittleEndian(packet[end..]) is < 1 or > 60 ||
                BinaryPrimitives.ReadInt32LittleEndian(packet[(end + 4)..]) != 0 || gearScore is < 1 or > 3_999)
                continue;

            if (found != 0)
                return level = server = 0;
            (found, level, server) = (gearScore, BinaryPrimitives.ReadInt32LittleEndian(packet[end..]), (int)(number >> 48));
        }

        return found;
    }

    // The levels of a player's passives (all ten), as their spawn lists their lasting auras: [u32 effect id][ff x8]
    // [80 75 d5 2a bb 03 00 00][caster varint][level varint], the caster and level where an aura open (0x2A38) has them.
    // Only the player's own ones at level 2 or more (1: the effect's numbers don't go by level), as many as fit `into`.
    // ponytail: the marker held in every recording up to 15 Nov 2026, the 11 Nov update included; check it again after
    // game updates (as with 0x2336 -> 0x5196).
    public static int ReadPassiveLevels(ReadOnlySpan<byte> packet, int entityId, Span<(uint Effect, int Level)> into)
    {
        var count = 0;
        for (var start = 0; count < into.Length;)
        {
            var hit = packet[start..].IndexOf(LastingAuraMarker);
            if (hit < 0)
                break;

            var marker = start + hit;
            start = marker + LastingAuraMarker.Length;
            if (marker >= sizeof(uint) &&
                PacketSpanReader.TryReadVarInt(packet, start, out var caster, out var casterLength) && caster == entityId &&
                PacketSpanReader.TryReadVarInt(packet, start + casterLength, out var level) && level >= 2)
            {
                into[count++] = (BinaryPrimitives.ReadUInt32LittleEndian(packet[(marker - sizeof(uint))..]), level);
            }
        }

        return count;
    }

    // The profile state header (TryReadProfileStateHeader) is its kind, flags and a byte, then x, y, z as floats and the
    // heading; it agrees with the party's 0x1C92 positions to a metre or two. In PvP areas (the Abyss, the PvP boss fights)
    // a byte, 1 or 2, comes between the kind and the flags; the flags are never 1 or 2. So it was in all 13,977 spawns of 25
    // recordings up to 19 Nov 2026, 12,984 with the byte: read without it, every one was wrong, 5,927 more than 100 km off.
    private static int FlagsOffset(ReadOnlySpan<byte> payload, int offset) =>
        offset + 1 < payload.Length && payload[offset + 1] is 1 or 2 ? offset + 2 : offset + 1;

    private static Vector3? ReadPosition(ReadOnlySpan<byte> payload, int offset)
    {
        if (offset < 0 || offset >= payload.Length || payload[offset] is not (1 or 2))
            return null;

        var at = FlagsOffset(payload, offset) + 2;
        if (at + 16 > payload.Length)
            return null;

        var position = new Vector3(
            BinaryPrimitives.ReadSingleLittleEndian(payload[at..]),
            BinaryPrimitives.ReadSingleLittleEndian(payload[(at + 4)..]),
            BinaryPrimitives.ReadSingleLittleEndian(payload[(at + 8)..]));
        var heading = BinaryPrimitives.ReadSingleLittleEndian(payload[(at + 12)..]);
        // A layout not seen yet reads the floats from other bytes: such a spawn gives no position (the player's moves and
        // 0x1C92 still do, see PlayerPositions.LinkSpawn) instead of one the group frame shows 2,147,483,647 m away. The
        // heading catches most that MapPosition doesn't.
        return MapPosition.IsOnMap(position) && heading is >= 0 and <= 360 ? position : null;
    }

    private static bool TryReadNamePrefix(ReadOnlySpan<byte> payload, ref PacketSpanReader reader, out byte prefix)
    {
        prefix = 0;
        while (reader.Remaining > 0)
        {
            if (reader.RemainingSpan[0] is 0x07 or 0x17 &&
                NicknameParserUtil.TryReadLengthPrefixedNickname(payload, reader.Offset + 1, out _, out _, out var tailOffset) &&
                NicknameParserUtil.TryReadClassCode(payload, tailOffset) is not null)
            {
                prefix = reader.RemainingSpan[0];
                return reader.TryAdvance(1);
            }

            if (!reader.TryReadVarInt(out _))
            {
                return false;
            }
        }

        return false;
    }

    private static bool TryReadIdentity(ReadOnlySpan<byte> payload, int postClassOffset, out int originServerId, out string legionName, out int identityTailOffset)
    {
        originServerId = 0;
        legionName = string.Empty;
        identityTailOffset = postClassOffset;

        var reader = new PacketSpanReader(payload[postClassOffset..]);
        if (!TryReadProfileStateHeader(ref reader))
            return false;

        while (reader.Remaining > 0)
        {
            var offset = postClassOffset + reader.Offset;
            if (TryReadLegionIdentity(payload, offset, out var legionServerId, out var legion, out var legionTailOffset))
            {
                (originServerId, legionName, identityTailOffset) = (legionServerId, legion, legionTailOffset);
                return true;
            }

            // A u32 id stands before the server (its last byte 0-2 in all 17,698 spawns of 91 recordings, 1 Jan 2027). That byte with the
            // server's first one can look like a server too (30 spawns were misread so, 2314 as 2562), and so can the server's second one
            // with the value behind it. So the last place that's a server's number counts, and a legion's goes before any.
            // ponytail: with a 4, 6, 8 or 9 behind the server the place after it could count (it did in none of them); take the first place
            // with a 0-2 before it if that shows.
            if (TryReadServerOnlyIdentity(payload, offset, out var serverId, out var serverTailOffset))
                (originServerId, identityTailOffset) = (serverId, serverTailOffset);

            if (TryReadServerOnlyMarker(payload, offset, out _) || !TryReadVarIntWide(ref reader, out _))
                break;
        }

        return originServerId > 0;
    }

    private static bool TryReadProfileStateHeader(ref PacketSpanReader reader)
    {
        if (!reader.TryReadByte(out var kind) || kind is not (1 or 2))
        {
            return false;
        }

        // In PvP areas a byte, 1 or 2, before the flags (see ReadPosition).
        if (reader.Remaining > 0 && reader.RemainingSpan[0] is 1 or 2)
        {
            reader.TryAdvance(1);
        }

        if (!reader.TryReadByte(out var flags))
        {
            return false;
        }

        if (!TryReadProfileStateHeaderBody(ref reader))
        {
            return false;
        }

        return ((ProfileStateFlags)flags & ProfileStateFlags.HeaderExtension) == 0 || TryReadProfileStateHeaderExtension(ref reader);
    }

    private static bool TryReadProfileStateHeaderBody(ref PacketSpanReader reader)
    {
        return reader.TryReadByte(out _) &&
            reader.TryReadUInt32Le(out _) &&
            reader.TryReadUInt32Le(out _) &&
            reader.TryReadUInt32Le(out _) &&
            reader.TryReadUInt32Le(out _);
    }

    private static bool TryReadProfileStateHeaderExtension(ref PacketSpanReader reader)
    {
        return reader.TryReadUInt32Le(out _) &&
            reader.TryReadUInt32Le(out _) &&
            reader.TryReadUInt32Le(out _);
    }

    private static bool TryReadLegionIdentity(ReadOnlySpan<byte> payload, int offset, out int originServerId, out string legionName, out int identityTailOffset)
    {
        originServerId = 0;
        legionName = string.Empty;
        identityTailOffset = 0;

        var reader = new PacketSpanReader(payload[offset..]);
        if (!reader.TryReadUInt16Le(out var serverId) || !IsOriginServerId(serverId))
        {
            return false;
        }

        if (!reader.TryReadUInt32Le(out _) || !reader.TryReadUInt16Le(out _))
        {
            return false;
        }

        if (!reader.TryReadUInt16Le(out var repeatedServerId) || repeatedServerId != serverId)
        {
            return false;
        }

        if (!NicknameParserUtil.TryReadLengthPrefixedIdentityText(payload, offset + reader.Offset, out var parsedLegionName, out _, out var textTailOffset))
        {
            return false;
        }

        if (!TryReadIdentityTextTrailer(payload, textTailOffset, out identityTailOffset))
        {
            return false;
        }

        originServerId = serverId;
        legionName = parsedLegionName;
        return true;
    }

    private static bool TryReadIdentityTextTrailer(ReadOnlySpan<byte> payload, int offset, out int tailOffset)
    {
        tailOffset = 0;
        if ((uint)offset >= (uint)payload.Length || payload[offset] is not (1 or 2))
        {
            return false;
        }

        if (offset + 4 <= payload.Length && payload[offset + 1] == 0x00 && payload[offset + 2] <= 0x02 && payload[offset + 3] == 0x00)
        {
            tailOffset = offset + 4;
            return true;
        }

        if (offset + 6 <= payload.Length && payload[offset + 2] == 0x00 && payload[offset + 3] == 0x08 && payload[offset + 4] == 0x02 && payload[offset + 5] == 0x00)
        {
            tailOffset = offset + 6;
            return true;
        }

        if (offset + 8 <= payload.Length && payload[offset + 1] == 0x00 && payload[offset + 2] == 0x02 && payload[offset + 4] == 0x00 && payload[offset + 5] == 0x06 && payload[offset + 6] == 0x02 && payload[offset + 7] == 0x00)
        {
            tailOffset = offset + 8;
            return true;
        }

        return false;
    }

    // The game's servers are 1001-1060 to 1501-1560 and 2001-2060 to 2501-2560 (its own list, 1 Jan 2027).
    // ponytail: one numbered otherwise some day isn't read here (the player goes without a server), only beside a legion; widen it then.
    private static bool TryReadServerOnlyIdentity(ReadOnlySpan<byte> payload, int offset, out int originServerId, out int identityTailOffset)
    {
        originServerId = 0;
        identityTailOffset = 0;

        var reader = new PacketSpanReader(payload[offset..]);
        if (!reader.TryReadUInt16Le(out var serverId) || !IsOriginServerId(serverId) || serverId % 1000 >= 600 || serverId % 100 is 0 or > 60)
        {
            return false;
        }

        if (!TryReadServerOnlyTrailer(payload, offset + reader.Offset, out identityTailOffset))
        {
            return false;
        }

        originServerId = serverId;
        return true;
    }

    private static bool TryReadServerOnlyTrailer(ReadOnlySpan<byte> payload, int offset, out int tailOffset)
    {
        tailOffset = 0;
        var reader = new PacketSpanReader(payload[offset..]);
        var secondMode = 0;
        var index = 0;

        while (reader.Remaining > 0)
        {
            var readerOffset = offset + reader.Offset;
            if (TryReadServerOnlyMarker(payload, readerOffset, out tailOffset))
            {
                return index >= 3;
            }

            if (!TryReadVarIntWide(ref reader, out var value))
            {
                return false;
            }

            if (index == 0 && (value is < 3 or > 60))
            {
                return false;
            }

            if (index == 1)
            {
                if (value == 1)
                {
                    secondMode = 1;
                }
                else if (value is >= 0x10 and <= 0x13)
                {
                    secondMode = 2;
                }
                else
                {
                    return false;
                }
            }

            if (index == 2 && secondMode == 1 && value != 3)
            {
                return false;
            }

            index++;
        }

        return false;
    }

    // Where an aura open has its duration and clock, a lasting aura in a spawn has none (ff x8) and a value that never changes.
    private static ReadOnlySpan<byte> LastingAuraMarker => [0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0x80, 0x75, 0xd5, 0x2a, 0xbb, 0x03, 0x00, 0x00];

    private static bool TryReadServerOnlyMarker(ReadOnlySpan<byte> payload, int offset, out int tailOffset)
    {
        tailOffset = 0;
        if (payload[offset..].StartsWith(LastingAuraMarker))
        {
            tailOffset = offset + LastingAuraMarker.Length;
            return true;
        }

        if (offset + 5 <= payload.Length &&
            payload[offset] == 0xff &&
            payload[offset + 1] == 0x01 &&
            payload[offset + 2] == 0x00 &&
            TryReadVarIntWide(payload, offset + 3, out _, out var trailerByteCount))
        {
            var markerOffset = offset + 3 + trailerByteCount;
            if (payload[markerOffset..].StartsWith(LastingAuraMarker[8..]))
            {
                tailOffset = markerOffset + 8;
                return true;
            }
        }

        return false;
    }

    private static bool IsOriginServerId(int value) => value is >= 1000 and < 3000;

    private static bool TryReadVarIntWide(ref PacketSpanReader reader, out int value)
    {
        value = 0;
        ulong wideValue = 0;
        var shift = 0;
        while (reader.Remaining > 0 && shift < sizeof(ulong) * 8)
        {
            if (!reader.TryReadByte(out var byteValue))
            {
                return false;
            }

            wideValue |= (ulong)(byteValue & 0x7f) << shift;
            if ((byteValue & 0x80) == 0)
            {
                value = wideValue > int.MaxValue ? int.MaxValue : (int)wideValue;
                return true;
            }

            shift += 7;
        }

        value = 0;
        return false;
    }

    private static bool TryReadVarIntWide(ReadOnlySpan<byte> payload, int offset, out int value, out int byteCount)
    {
        value = 0;
        byteCount = 0;
        if ((uint)offset >= (uint)payload.Length)
        {
            return false;
        }

        ulong wideValue = 0;
        var shift = 0;
        while (byteCount < 10)
        {
            if (offset + byteCount >= payload.Length)
            {
                return false;
            }

            var byteValue = payload[offset + byteCount];
            wideValue |= (ulong)(byteValue & 0x7f) << shift;
            byteCount++;
            if ((byteValue & 0x80) == 0)
            {
                value = wideValue > int.MaxValue ? int.MaxValue : (int)wideValue;
                return true;
            }

            shift += 7;
        }

        value = 0;
        byteCount = 0;
        return false;
    }

    [Flags]
    private enum ProfileStateFlags : byte
    {
        HeaderExtension = 1 << 3
    }
}
