using System.Buffers.Binary;
using Cloris.Aion2Flow.Protocol.Readers;

namespace Cloris.Aion2Flow.Capture.Streams;

// The character's pets for the pet farming frame: each pet's level and its count towards the next, from the log-in list,
// the points a pet's items add as they're picked up, and the creatures whose loot gave them (learned this session, not
// saved). Read from the two pet-farm recordings and 53 histories (1 Dec 2026):
// - 0x0090, 0-6 s after every log-in or server change: [u32 summoned pet][varint n1][n1 x (u32 pet, u32 pet again, u32
//   stage 1-3)][varint n2][n2 x (u32 pet, u32 count)], then currencies and boards (not read), both lists by ascending pet.
//   A pet of the first list is owned: stage 1 counts to 25 (level 2), stage 2 to 75 (level 3), stage 3 is the last
//   (max). One only in the second isn't owned yet and counts to 5 (level 1), one in neither is at level 1 with 0 (5,550
//   rows of 32 lists, no exception).
// - 0x0D90, 41-61 ms after the pickup: [varint n][n x (u32 pet, u32 points)], never for a pet at max.
// - 0x1490 when a pet steps up: [u16 0][u32 pet][u32 new stage][13 bytes of its board] (seen at the step to 75 only).
// - 0x1E56, a drop of anyone's kill in sight: [u8 n][n x 63 bytes: u32 corpse, x/y/z twice, u32 object, u32 serial, u32
//   item, u32 count, u8, u64 owner, u64 time, 2 bytes][u8]. The owner is a character, or in a group the group: it owns
//   the loot then, and the game hands it out after any member's pickup.
// - 0x1F56, a pickup of anyone's loot in sight: [u8 1][u32 corpse's entity id][u32 object][u32 serial][u64 picker][u8
//   flag], the drop's object and serial; frames of 2-6 entries (strangers' loot vanishing, with no picker) lay them out
//   otherwise and aren't read.
// Only the player's loot farms (Ours): a drop of their character (its number from 0x3336) or of a group they're in
// (0x0092). Points without a pickup of it in the 150 ms before (a chest: one 0x0D90 for all its pets, +5 an item; boss
// loot straight into the bag) count towards the pets' levels but list none: of the 66 point packets in 58 recordings
// (1 Dec 2026), the 63 from loot all came 9-61 ms after such a pickup, the chest's and 2 boss drops' after none.
// A frame that counts (+n) is read once: the dispatcher marks these frames parsed, so a copy of one on another connection
// is dropped (CanonicalPacketMirrorDeduplicator).
internal static class PetProgress
{
    public const int MaxLevel = 4;
    // The pickups a point can come from: a pet's 0x0D90 came 41-61 ms after the user's pickup (49 of 49), and 9-59 ms after
    // a party member's pickup of group loot.
    private const long PickupWindowMilliseconds = 150;
    private const int MaxListed = 2_000;
    private const int DropLength = 63;
    // ponytail: past this many drops the oldest go (the busiest recordings: 678 in 19 minutes of pet farming, 120 in the
    // one minute of an Abyss zerg).
    private const int MaxDrops = 4_096;

    // Level 1-3 counts to Target (5, 25, 75), MaxLevel is the last; 0 while not known. Count: towards Target, null while the
    // log-in list hasn't come (the overlay started later; Gained, this session's points from the player's loot, shows
    // then). RoseAt: its last such point (capture clock); ListedAt: its first such point after ListedMinutes without, for
    // the frame's order. Codes: the creatures whose loot gave it points, LastCode the one of the latest (0: none known).
    public sealed record Pet(int Id, int Level, int? Count, int Gained, long RoseAt, long ListedAt, int[] Codes, int LastCode)
    {
        public int Target => TargetOf(Level);

        public bool IsMax => Level >= MaxLevel;
    }

    private static readonly Lock Gate = new();
    private static readonly Dictionary<int, Pet> ById = [];
    private static readonly List<(long At, int Code, long Owner)> Pickups = [];
    // Whose loot is the player's (Ours): their character's number (0x3336, at log-in and every map change; 0 while not
    // known), the groups they were in (0x0092), and each drop's owner by its object and serial (0x1E56).
    private static long s_ownCharacter;
    private static readonly HashSet<long> OwnGroups = [];
    private static readonly Dictionary<long, long> DropOwners = [];
    private static readonly Queue<long> DropOrder = [];
    // The last log-in list's level and count per pet; null until one came.
    private static Dictionary<int, (int Level, int Count)>? s_listed;
    private static Pet[] s_pets = [];
    private static int s_listedMinutes = 5;

    // The pets with points from the player's loot this session, as of the last change, the latest such point first: a
    // snapshot the UI reads without a lock.
    public static IReadOnlyList<Pet> Current => Volatile.Read(ref s_pets);

    // How long a pet stays in the frame after its last point, in minutes: the setting (5 at first, Settings → Pet farming),
    // which the UI thread sets and the capture thread reads too (Rise).
    public static int ListedMinutes
    {
        get => Volatile.Read(ref s_listedMinutes);
        set => Volatile.Write(ref s_listedMinutes, value);
    }

    private static long ListedMilliseconds => ListedMinutes * 60_000L;

    public static int TargetOf(int level) => level switch { 1 => 5, 2 => 25, 3 => 75, _ => 0 };

    // The pets the pet farming frame lists (a point within the last ListedMinutes, at most limit of them: those whose
    // points came last), from one snapshot, and the creatures whose loot feeds those of them not at max: the frame's lines,
    // arrows and sound, and the map frame's rings. listed: null when only the creatures are wanted.
    public static void CopyListed(long now, List<Pet>? listed, HashSet<int> codes, int limit)
    {
        listed?.Clear();
        codes.Clear();
        var kept = 0;
        // Over the arrays themselves: no enumerator to collect, as two frames call this on every display frame. The latest
        // point comes first, so the first past the listing time ends the listed ones.
        foreach (var pet in Volatile.Read(ref s_pets))
        {
            if (kept == limit || now - pet.RoseAt > ListedMilliseconds)
                break;

            kept++;
            listed?.Add(pet);
            if (!pet.IsMax)
            {
                foreach (var code in pet.Codes)
                    codes.Add(code);
            }
        }
    }

    // 0x0090: every level and count anew.
    public static bool ReadList(ReadOnlySpan<byte> packet)
    {
        if (!TryReadList(packet, out var listed))
            return false;

        lock (Gate)
        {
            s_listed = listed;
            foreach (var id in ById.Keys.ToArray())
            {
                var (level, count) = listed.GetValueOrDefault(id, (1, 0));
                ById[id] = ById[id] with { Level = level, Count = count };
            }

            Publish();
        }

        return true;
    }

    // 0x0D90: points for pets. After a pickup of the player's loot in the last 150 ms they list the pets, with the creature
    // all such pickups were of, if they were; without one (a chest, boss loot straight into the bag) they only count.
    public static bool ReadProgress(ReadOnlySpan<byte> packet, long now)
    {
        if (!TryReadProgress(packet, out var gains))
            return false;

        lock (Gate)
        {
            var (looted, code) = PickedCode(now);
            foreach (var (id, points) in gains)
            {
                var pet = ById.TryGetValue(id, out var known) ? known : New(id);
                ById[id] = looted ? Rise(pet, points, code, now) : Counted(pet, points);
            }

            Publish();
        }

        return true;
    }

    // 0x1490: the stage the game names (3: the last). A level the counting didn't reach starts its count at 0.
    // ponytail: seen at the step to max only; the next log-in list puts any other count right.
    public static bool ReadStageUp(ReadOnlySpan<byte> packet)
    {
        if (!TryReadStageUp(packet, out var id, out var stage))
            return false;

        lock (Gate)
        {
            var pet = ById.TryGetValue(id, out var known) ? known : New(id);
            var level = stage + 1;
            ById[id] = level == pet.Level ? pet : pet with { Level = level, Count = level >= MaxLevel ? 0 : pet.Count is null ? null : 0 };
            Publish();
        }

        return true;
    }

    // 0x1F56: whose corpse was looted, by the code it came into sight with (ids are reused), and whose loot it was.
    public static bool ReadPickup(ReadOnlySpan<byte> packet, long now)
    {
        if (!TryReadPickup(packet, out var corpse, out var drop))
            return false;

        var code = NpcSight.TryGetCode(corpse, out var known) ? known : 0;
        lock (Gate)
        {
            Pickups.RemoveAll(pickup => now - pickup.At > PickupWindowMilliseconds);
            Pickups.Add((now, code, DropOwners.GetValueOrDefault(drop)));
        }

        return true;
    }

    // 0x1E56: each drop's owner, for its pickup.
    public static bool ReadDrop(ReadOnlySpan<byte> packet)
    {
        if (!TryReadDrops(packet, out var drops))
            return false;

        lock (Gate)
        {
            foreach (var (drop, owner) in drops)
            {
                DropOwners[drop] = owner;
                DropOrder.Enqueue(drop);
                if (DropOrder.Count > MaxDrops)
                    DropOwners.Remove(DropOrder.Dequeue());
            }
        }

        return true;
    }

    // 0x3336, at log-in and every map change: the player's character number (0: not found in it). Another character's
    // groups aren't this one's.
    public static void SetOwnCharacter(long number)
    {
        lock (Gate)
        {
            if (number != 0 && s_ownCharacter != 0 && number != s_ownCharacter)
                OwnGroups.Clear();
            s_ownCharacter = number;
        }
    }

    // 0x0092, the list of a party (or force) the player is in: [length][opcode][u8][u64 the group's number]...
    public static void ReadGroup(ReadOnlySpan<byte> packet)
    {
        var reader = new PacketSpanReader(packet);
        if (!reader.TryReadVarInt(out _) || !reader.TryAdvance(2 + 1) || reader.Remaining < sizeof(long))
            return;

        var group = BinaryPrimitives.ReadInt64LittleEndian(packet[reader.Offset..]);
        if (group == 0 || IsCharacter(group))
            return;

        lock (Gate)
            OwnGroups.Add(group);
    }

    internal static void Clear()
    {
        lock (Gate)
        {
            ById.Clear();
            Pickups.Clear();
            s_listed = null;
            s_ownCharacter = 0;
            OwnGroups.Clear();
            DropOwners.Clear();
            DropOrder.Clear();
            Publish();
        }
    }

    // [length][opcode][u32 summoned pet][varint n1][n1 x (u32 pet, u32 pet again, u32 stage 1-3)][varint n2][n2 x (u32 pet,
    // u32 count)], each list by ascending pet; what follows isn't read.
    internal static bool TryReadList(ReadOnlySpan<byte> packet, out Dictionary<int, (int Level, int Count)> listed)
    {
        listed = [];
        var reader = new PacketSpanReader(packet);
        if (!reader.TryReadVarInt(out _) || !reader.TryAdvance(2 + 4) || !reader.TryReadVarInt(out var owned) || owned is < 0 or > MaxListed
            || owned > reader.Remaining / 12)
            return false;

        var last = int.MinValue;
        for (var i = 0; i < owned; i++)
        {
            if (!reader.TryReadUInt32Le(out var pet) || !reader.TryReadUInt32Le(out var again) || !reader.TryReadUInt32Le(out var stage)
                || again != pet || stage is < 1 or > 3 || pet <= last)
                return false;
            last = pet;
            listed[pet] = (stage + 1, 0);
        }

        if (!reader.TryReadVarInt(out var counted) || counted is < 0 or > MaxListed || counted > reader.Remaining / 8)
            return false;

        last = int.MinValue;
        for (var i = 0; i < counted; i++)
        {
            if (!reader.TryReadUInt32Le(out var pet) || !reader.TryReadUInt32Le(out var count) || count < 0 || pet <= last)
                return false;
            last = pet;
            // Owned: its count towards the next level (none at the last); not owned yet: towards owning it.
            listed[pet] = listed.TryGetValue(pet, out var ownedPet) ? (ownedPet.Level, ownedPet.Level >= MaxLevel ? 0 : count) : (1, count);
        }

        return true;
    }

    // [length][opcode][varint n][n x (u32 pet, u32 points)], exactly.
    internal static bool TryReadProgress(ReadOnlySpan<byte> packet, out (int Pet, int Points)[] gains)
    {
        gains = [];
        var reader = new PacketSpanReader(packet);
        if (!reader.TryReadVarInt(out _) || !reader.TryAdvance(2) || !reader.TryReadVarInt(out var count) || count < 1 || count > reader.Remaining / 8
            || reader.Remaining != count * 8)
            return false;

        var read = new (int, int)[count];
        for (var i = 0; i < count; i++)
        {
            if (!reader.TryReadUInt32Le(out var pet) || !reader.TryReadUInt32Le(out var points) || pet <= 0 || points <= 0)
                return false;
            read[i] = (pet, points);
        }

        gains = read;
        return true;
    }

    // [length][opcode][u16 0][u32 pet][u32 new stage 1-3][13 bytes: the board's key, level and experience], exactly.
    internal static bool TryReadStageUp(ReadOnlySpan<byte> packet, out int pet, out int stage)
    {
        (pet, stage) = (0, 0);
        var reader = new PacketSpanReader(packet);
        return reader.TryReadVarInt(out _) && reader.TryAdvance(2) && reader.Remaining == 23 && reader.TryReadUInt16Le(out var zero) && zero == 0
               && reader.TryReadUInt32Le(out pet) && pet > 0 && reader.TryReadUInt32Le(out stage) && stage is >= 1 and <= 3;
    }

    // [length][opcode][u8 1][u32 corpse's entity id][u32 object][u32 serial][u64 picker][u8 flag], exactly; drop: the
    // object and serial its drop (0x1E56) had.
    internal static bool TryReadPickup(ReadOnlySpan<byte> packet, out int corpse, out long drop)
    {
        (corpse, drop) = (0, 0);
        var reader = new PacketSpanReader(packet);
        if (!reader.TryReadVarInt(out _) || !reader.TryAdvance(2) || reader.Remaining != 22 || !reader.TryReadByte(out var count) || count != 1
            || !reader.TryReadUInt32Le(out corpse) || corpse <= 0 || !reader.TryReadUInt32Le(out var objectId) || !reader.TryReadUInt32Le(out var serial))
            return false;

        drop = DropKey(objectId, serial);
        return true;
    }

    // [length][opcode][u8 n][n x 63 bytes][u8], exactly: each drop's object (u32 at +28 of its entry) and serial (+32), with
    // its owner (u64 at +45).
    internal static bool TryReadDrops(ReadOnlySpan<byte> packet, out (long Drop, long Owner)[] drops)
    {
        drops = [];
        var reader = new PacketSpanReader(packet);
        if (!reader.TryReadVarInt(out _) || !reader.TryAdvance(2) || !reader.TryReadByte(out var count) || count < 1
            || reader.Remaining != count * DropLength + 1)
            return false;

        var entries = packet[reader.Offset..];
        var read = new (long, long)[count];
        for (var i = 0; i < count; i++)
        {
            var entry = entries[(i * DropLength)..];
            read[i] = (DropKey(BinaryPrimitives.ReadInt32LittleEndian(entry[28..]), BinaryPrimitives.ReadInt32LittleEndian(entry[32..])),
                BinaryPrimitives.ReadInt64LittleEndian(entry[45..]));
        }

        drops = read;
        return true;
    }

    private static long DropKey(int objectId, int serial) => (long)objectId << 32 | (uint)serial;

    // A pet seen for the first time this session, as the log-in list has it.
    private static Pet New(int id) =>
        s_listed is not { } listed ? new Pet(id, 0, null, 0, 0, 0, [], 0)
        : listed.TryGetValue(id, out var listedPet) ? new Pet(id, listedPet.Level, listedPet.Count, 0, 0, 0, [], 0)
        : new Pet(id, 1, 0, 0, 0, 0, [], 0);

    // Its points added: at its target a level up, the rest carried over (5 and 25, as the lists before and after showed);
    // at the last level the count is 0.
    private static Pet Counted(Pet pet, int points)
    {
        if (pet.Count is not { } counted || pet.Level is < 1 or >= MaxLevel)
            return pet;

        var level = pet.Level;
        counted += points;
        while (level < MaxLevel && counted >= TargetOf(level))
            counted -= TargetOf(level++);
        return pet with { Level = level, Count = level >= MaxLevel ? 0 : counted };
    }

    // Counted, and the player's farming: this session's points, the frame's times and the creature they came from.
    private static Pet Rise(Pet pet, int points, int code, long now)
    {
        var listedAt = pet.Gained > 0 && now - pet.RoseAt <= ListedMilliseconds ? pet.ListedAt : now;
        int[] codes = code > 0 && Array.IndexOf(pet.Codes, code) < 0 ? [.. pet.Codes, code] : pet.Codes;
        return Counted(pet, points) with
        {
            Gained = pet.Gained + points, RoseAt = now, ListedAt = listedAt, Codes = codes, LastCode = code > 0 ? code : pet.LastCode,
        };
    }

    // Whether the player's loot was picked up in the window, and the one creature all of it was of (0: mixed or one not
    // known). Pickups of loot that isn't Ours count for neither, so they can't spoil it in a crowd; another group's loot is
    // Ours while no group of the player's is known.
    // ponytail: a mixed window teaches nothing; the next point will.
    private static (bool Looted, int Code) PickedCode(long now)
    {
        var (looted, code) = (false, 0);
        foreach (var (at, picked, owner) in Pickups)
        {
            if (now - at is < 0 or > PickupWindowMilliseconds || !Ours(owner))
                continue;

            code = !looted || picked == code ? picked : 0;
            looted = true;
        }

        return (looted, code);
    }

    // A drop is the player's when its owner is their character, or a group they were in. Not known yet (an overlay started
    // mid-session sees no 0x3336 until the next map change and no party list until it changes; a player in no group gets
    // none, so any group's drop counts for them), or the drop not seen: it may be theirs, as every pickup counted before
    // owners were read.
    // ponytail: a group is known by its party list, which comes as a party or force forms (the force's number in it, in
    // the raids recorded); a group formed while the overlay missed its list counts only while no other group is known.
    private static bool Ours(long owner) =>
        owner == 0 || (IsCharacter(owner) ? s_ownCharacter == 0 || owner == s_ownCharacter : OwnGroups.Count == 0 || OwnGroups.Contains(owner));

    // A character's number is its server (1000-2999) over a 32-bit id, so bits 32-47 are zero (361 of 361 distinct in the
    // 58 recordings, 1 Dec 2026). A group's top 32 bits are a time in ms, one per server run (top 16 bits 0x47fe, 0x0019,
    // 0x2420, 0x48f8 in Nov 2026), so its top can come to 1000-2999 too (a run starting 18-55 hours after a reset); its
    // bits 32-47 were never zero (138 of 138).
    internal static bool IsCharacter(long number) => (ulong)number >> 48 is >= 1000 and <= 2999 && (number >> 32 & 0xFFFF) == 0;

    // The latest point first (CopyListed takes the first ones); of one moment, by pet.
    private static void Publish() =>
        Volatile.Write(ref s_pets, [.. ById.Values.Where(static pet => pet.Gained > 0).OrderByDescending(static pet => pet.RoseAt).ThenBy(static pet => pet.Id)]);
}
