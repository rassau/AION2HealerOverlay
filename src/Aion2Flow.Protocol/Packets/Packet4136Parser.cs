using System.Buffers.Binary;
using System.Numerics;
using Cloris.Aion2Flow.Protocol.Readers;

namespace Cloris.Aion2Flow.Protocol.Packets;

// Position: where an NPC read by its code stands as it comes into sight (cm), null for summons and where it isn't read.
// Level: its level where the frame has the layout that carries it (ReadLevel), else 0 (unknown).
internal readonly record struct Packet4136State(int EntityId, byte Mode0, byte Mode1, byte Mode2, int? NpcCode, int? CurrentHp, int? MaxHp, int? OwnerId, int TailLength,
    Vector3? Position = null, int Level = 0);

internal static class Packet4136Parser
{
    // Right after the three mode bytes: where every monster, boss, object and friendly NPC carried its code from the
    // November 2026 client on, which creates all NPCs with 4136 (its 4036 spawn packet is gone), so this is where boss
    // names and kinds come from. +5 (+4 with mode 5F), the layouts before, are tried after it; since Season 2's update
    // (16 Dec 2026) +5 is the current one again: 0 of 14,206 spawns that evening had the code at +3 (rec#14), 98 % at +5.
    private const int NpcCodeOffsetAfterModes = 3;
    private const int NpcCodeOffsetFromModes = 5;
    private const int DirectMode5FMinimumNpcCodeOffsetFromModes = 4;
    // After the code: a flags byte, 02, then x, y, z (floats, cm) and the heading (a float, degrees). Flags 08 puts 12 more
    // bytes after the heading, before the HP pair (2,083 of 2,083 frames of two recordings, 1 Dec 2026).
    private const int FlagsOffsetFromNpcCode = 4;
    private const int PositionOffsetFromNpcCode = 6;
    private const byte ExtendedStateFlag = 0x08;

    private static ReadOnlySpan<byte> OwnerSectionSentinel => [0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff];

    private static ReadOnlySpan<byte> OwnerHeaderMarker => [0x80, 0x75, 0xd5, 0x2a, 0xbb, 0x03, 0x00, 0x00];

    private static ReadOnlySpan<byte> OwnerOpcodeMarker => [0x07, 0x02, 0x06];

    private static ReadOnlySpan<byte> OwnerOpcodeMarkerAlt => [0x07, 0x02, 0x01];

    public static bool TryParse(ReadOnlySpan<byte> packet, out Packet4136State result)
    {
        result = default;

        var reader = new PacketSpanReader(packet);
        if (!reader.TryReadVarInt(out _)) return false;
        if (reader.Remaining < 2) return false;
        if (packet[reader.Offset] != 0x41 || packet[reader.Offset + 1] != 0x36) return false;
        reader.TryAdvance(2);

        if (!reader.TryReadVarInt(out var entityId)) return false;
        var tailStart = reader.Offset;
        if (!reader.TryReadByte(out var mode0)) return false;
        if (!reader.TryReadByte(out var mode1)) return false;
        if (!reader.TryReadByte(out var mode2)) return false;

        int? npcCode = null;
        int? currentHp = null;
        int? maxHp = null;
        int? ownerId = null;
        Vector3? position = null;
        var level = 0;
        if (TryReadOwnedNpc(packet, tailStart, entityId, mode0, mode1, mode2, out var summonNpcCode, out var parsedOwnerId) ||
            TryReadSkillSpawnedOwnedNpc(packet, tailStart, entityId, mode0, mode2, out summonNpcCode, out parsedOwnerId))
        {
            npcCode = summonNpcCode;
            ownerId = parsedOwnerId;
        }
        else
        {
            if (TryReadNpcCode(packet, tailStart, mode0, mode2, out var parsedNpcCode, out var npcCodeOffset))
            {
                npcCode = parsedNpcCode;
                position = TryReadPosition(packet, npcCodeOffset);
                var hpOffset = npcCodeOffset + ResolveHpPairOffsetFromNpcCodeStart(packet, npcCodeOffset);
                if (PacketNpcStateFields.TryReadStateHpPair(packet, hpOffset, out var hp))
                {
                    currentHp = hp.CurrentHp;
                    maxHp = hp.MaxHp;
                    level = ReadLevel(packet, hpOffset);
                }
            }
        }

        result = new Packet4136State(entityId, mode0, mode1, mode2, npcCode, currentHp, maxHp, ownerId, reader.Remaining, position, level);
        return true;
    }

    // The level, read only where the frame has the layout of 1-2 Dec 2026 after the HP pair's 64 00 00 00 64 00 00 00 gauge
    // (G, just after it): G+0 16 zero bytes, G+16 a second pair, G+24 01 00 00 00, G+28 16 zero bytes, G+44 a byte (06
    // monsters, 04 friendly NPCs), G+45 00, G+46 a list of 1-3 non-zero bytes ending in 00 ([1], [2,1], [7,2,1], [9,1]),
    // then the level (u32). Anything else is 0 (unknown): bosses, eggs and objects carry other layouts. In 63 recordings the
    // Shadow Spiders (2400031), critters the minimap shows no dot for, say 1 and every other monster 13 or more.
    // ponytail: 4 of 4,402 monster frames read so are of another layout and give an NPC code as the level, never 1; only
    // level 1 is used (MapViewModel). Bound the value if a level is ever shown.
    private static int ReadLevel(ReadOnlySpan<byte> packet, int hpOffset)
    {
        if (!PacketSpanReader.TryReadVarInt(packet, hpOffset, out _, out var currentLength) ||
            !PacketSpanReader.TryReadVarInt(packet, hpOffset + currentLength, out _, out var maxLength))
            return 0;

        // The HP pair's reader has seen the gauge's 8 bytes, so G is within the frame.
        var tail = packet[(hpOffset + currentLength + maxLength + 8)..];
        if (tail.Length < 46 || tail[..16].ContainsAnyExcept((byte)0) || BinaryPrimitives.ReadInt32LittleEndian(tail[24..]) != 1 ||
            tail[28..44].ContainsAnyExcept((byte)0) || tail[45] != 0)
            return 0;

        var listLength = tail[46..].IndexOf((byte)0);
        var levelAt = 46 + listLength + 1;
        return listLength is >= 1 and <= 3 && levelAt + sizeof(int) <= tail.Length ? BinaryPrimitives.ReadInt32LittleEndian(tail[levelAt..]) : 0;
    }

    // The flags byte says where the HP pair is, not the frame's length: the extended frames of Nov 2026 are 112 and 122
    // bytes long after the id (the 106 and 116 this went by before never came), and their HP was lost (91 frames).
    private static int ResolveHpPairOffsetFromNpcCodeStart(ReadOnlySpan<byte> packet, int npcCodeOffset) =>
        npcCodeOffset + FlagsOffsetFromNpcCode < packet.Length && (packet[npcCodeOffset + FlagsOffsetFromNpcCode] & ExtendedStateFlag) != 0
            ? PacketNpcStateFields.ExtendedStateHpPairOffsetFromNpcCodeStart
            : PacketNpcStateFields.StateHpPairOffsetFromNpcCodeStart;

    // x, y, z on the map with a heading of 0-360 degrees, or nothing.
    private static Vector3? TryReadPosition(ReadOnlySpan<byte> packet, int npcCodeOffset)
    {
        var at = npcCodeOffset + PositionOffsetFromNpcCode;
        if (at < 0 || at + 16 > packet.Length)
            return null;

        var position = new Vector3(BinaryPrimitives.ReadSingleLittleEndian(packet[at..]), BinaryPrimitives.ReadSingleLittleEndian(packet[(at + 4)..]),
            BinaryPrimitives.ReadSingleLittleEndian(packet[(at + 8)..]));
        var heading = BinaryPrimitives.ReadSingleLittleEndian(packet[(at + 12)..]);
        return MapPosition.IsOnMap(position) && heading is >= 0 and <= 360 ? position : null;
    }

    private static bool TryReadNpcCode(ReadOnlySpan<byte> packet, int tailStart, byte mode0, byte mode2, out int npcCode, out int npcCodeOffset)
    {
        npcCodeOffset = tailStart + NpcCodeOffsetAfterModes;
        if (PacketNpcStateFields.TryReadNpcCatalogCode(packet, npcCodeOffset, out npcCode))
            return true;

        if (mode0 == 0x5f && mode2 == 0x00)
        {
            for (var offsetFromModes = DirectMode5FMinimumNpcCodeOffsetFromModes; offsetFromModes <= NpcCodeOffsetFromModes; offsetFromModes++)
            {
                npcCodeOffset = tailStart + offsetFromModes;
                if (PacketNpcStateFields.TryReadNpcCatalogCode(packet, npcCodeOffset, out npcCode))
                {
                    return true;
                }
            }

            npcCode = 0;
            npcCodeOffset = 0;
            return false;
        }

        npcCodeOffset = tailStart + NpcCodeOffsetFromModes;
        return PacketNpcStateFields.TryReadNpcCatalogCode(packet, npcCodeOffset, out npcCode);
    }

    private static bool TryReadOwnedNpc(
        ReadOnlySpan<byte> packet,
        int tailStart,
        int entityId,
        byte mode0,
        byte mode1,
        byte mode2,
        out int npcCode,
        out int ownerId)
    {
        npcCode = 0;
        ownerId = 0;

        if (mode0 == 0x5f &&
            mode1 == 0x00 &&
            mode2 == 0x00 &&
            HasNamePrefixedNpcLayout(packet, tailStart) &&
            TryReadNamePrefixedOwnedNpc(packet, tailStart, entityId, out npcCode, out ownerId))
        {
            return true;
        }

        if (mode0 == 0x5f && mode2 == 0x00)
        {
            for (var offsetFromModes = DirectMode5FMinimumNpcCodeOffsetFromModes; offsetFromModes <= NpcCodeOffsetFromModes; offsetFromModes++)
            {
                if (TryReadOwnedNpcAt(packet, entityId, tailStart + offsetFromModes, out npcCode, out ownerId))
                {
                    return true;
                }
            }

            return false;
        }

        if (mode0 != 0x1f || mode1 is not (0x00 or 0x10) || mode2 != 0x00)
        {
            return false;
        }

        if (HasNamePrefixedNpcLayout(packet, tailStart) &&
            TryReadNamePrefixedOwnedNpc(packet, tailStart, entityId, out npcCode, out ownerId))
        {
            return true;
        }

        return TryReadOwnedNpcAt(packet, entityId, tailStart + NpcCodeOffsetFromModes, out npcCode, out ownerId);
    }

    // Skill-spawned entities (Cleric Divine Aura, Sorcerer Fire Wall, ...): the npc code follows the
    // mode bytes directly, preceded by the owner's name when mode2 == 0x01.
    private static bool TryReadSkillSpawnedOwnedNpc(ReadOnlySpan<byte> packet, int tailStart, int entityId, byte mode0, byte mode2, out int npcCode, out int ownerId)
    {
        npcCode = 0;
        ownerId = 0;
        if (mode0 is not (0x5f or 0x1f) || mode2 is not (0x00 or 0x01))
        {
            return false;
        }

        var npcCodeOffset = tailStart + 3;
        if (mode2 == 0x01)
        {
            if ((uint)npcCodeOffset > (uint)packet.Length)
            {
                return false;
            }

            var nameReader = new PacketSpanReader(packet[npcCodeOffset..]);
            if (!nameReader.TryReadVarInt(out var nameByteLength) ||
                nameByteLength <= 0 ||
                !nameReader.TryAdvance(nameByteLength))
            {
                return false;
            }

            npcCodeOffset += nameReader.Offset;
        }

        return TryReadOwnedNpcAt(packet, entityId, npcCodeOffset, out npcCode, out ownerId);
    }

    private static bool HasNamePrefixedNpcLayout(ReadOnlySpan<byte> packet, int tailStart) =>
        (uint)(tailStart + 5) < (uint)packet.Length &&
        packet[tailStart + 3] == 0x00 &&
        packet[tailStart + 4] == 0x01;

    private static bool TryReadNamePrefixedOwnedNpc(ReadOnlySpan<byte> packet, int tailStart, int entityId, out int npcCode, out int ownerId)
    {
        npcCode = 0;
        ownerId = 0;
        var nameOffset = tailStart + NpcCodeOffsetFromModes;
        if ((uint)nameOffset > (uint)packet.Length)
        {
            return false;
        }

        var nameReader = new PacketSpanReader(packet[nameOffset..]);
        if (!nameReader.TryReadVarInt(out var nameByteLength) ||
            nameByteLength <= 0 ||
            !nameReader.TryAdvance(nameByteLength))
        {
            return false;
        }

        return TryReadOwnedNpcAt(packet, entityId, nameOffset + nameReader.Offset, out npcCode, out ownerId);
    }

    private static bool TryReadOwnedNpcAt(ReadOnlySpan<byte> packet, int entityId, int npcCodeOffset, out int npcCode, out int ownerId)
    {
        npcCode = 0;
        ownerId = 0;
        return PacketNpcStateFields.TryReadNpcCatalogCode(packet, npcCodeOffset, out npcCode) &&
               TryExtractSummonOwnerId(packet, entityId, npcCodeOffset + sizeof(int), out ownerId);
    }

    private static bool TryExtractSummonOwnerId(ReadOnlySpan<byte> packet, int entityId, int ownerSearchOffset, out int ownerId)
    {
        ownerId = 0;
        if ((uint)ownerSearchOffset > (uint)packet.Length)
        {
            return false;
        }

        var ownerTail = packet[ownerSearchOffset..];
        var sentinelOffset = ownerTail.IndexOf(OwnerSectionSentinel);
        ReadOnlySpan<byte> ownerSection;
        if (sentinelOffset >= 0)
        {
            ownerSection = ownerTail[(sentinelOffset + OwnerSectionSentinel.Length)..];
            if (TryExtractOwnerIdFromHeader(ownerSection, entityId, out ownerId))
            {
                return true;
            }
        }
        else
        {
            ownerSection = ownerTail;
        }

        var ownerMarkerOffset = ownerSection.LastIndexOf(OwnerOpcodeMarker);
        if (ownerMarkerOffset < 0)
        {
            ownerMarkerOffset = ownerSection.LastIndexOf(OwnerOpcodeMarkerAlt);
        }

        if (ownerMarkerOffset < 0)
        {
            return false;
        }

        var ownerOffset = ownerMarkerOffset + OwnerOpcodeMarker.Length;
        if (!BinaryPrimitives.TryReadInt32LittleEndian(ownerSection[ownerOffset..], out ownerId))
        {
            return false;
        }

        return ownerId > 0 && ownerId != entityId;
    }

    private static bool TryExtractOwnerIdFromHeader(ReadOnlySpan<byte> afterSentinel, int entityId, out int ownerId)
    {
        ownerId = 0;
        if (!afterSentinel.StartsWith(OwnerHeaderMarker))
        {
            return false;
        }

        var reader = new PacketSpanReader(afterSentinel[OwnerHeaderMarker.Length..]);
        if (!reader.TryReadVarInt(out var candidate) || candidate <= 0 || candidate == entityId)
        {
            return false;
        }

        var tail = afterSentinel[(OwnerHeaderMarker.Length + reader.Offset)..];
        if (tail.Length < 2 || tail[1] != 0x02 || tail[0] is < 0x0e or > 0x11)
        {
            return false;
        }

        ownerId = candidate;
        return true;
    }
}
