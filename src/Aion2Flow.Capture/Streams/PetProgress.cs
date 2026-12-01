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
// - 0x1F56, a pickup of anyone's loot in sight: [u8 1][u32 corpse's entity id][u32][u32 item serial][u64 picker][u8 flag];
//   frames of 2-6 pickups lay their entries out otherwise and aren't read.
// A frame that counts (+n) is read once: the dispatcher marks these frames parsed, so a copy of one on another connection
// is dropped (CanonicalPacketMirrorDeduplicator).
internal static class PetProgress
{
    public const int MaxLevel = 4;
    // A pet stays in the frame this long after its last point.
    public const long ListedMilliseconds = 300_000;
    // The pickups a point can come from: a pet's 0x0D90 came 41-61 ms after the user's pickup (49 of 49), and 9-59 ms after
    // a party member's pickup of group loot.
    private const long PickupWindowMilliseconds = 150;
    private const int MaxListed = 2_000;

    // Level 1-3 counts to Target (5, 25, 75), MaxLevel is the last; 0 while not known. Count: towards Target, null while the
    // log-in list hasn't come (the overlay started later; Gained, this session's points, shows then). RoseAt: its last point
    // (capture clock); ListedAt: its first point after 5 minutes without, for the frame's order. Codes: the creatures whose
    // loot gave it points, LastCode the one of the latest (0: none known).
    public sealed record Pet(int Id, int Level, int? Count, int Gained, long RoseAt, long ListedAt, int[] Codes, int LastCode)
    {
        public int Target => TargetOf(Level);

        public bool IsMax => Level >= MaxLevel;
    }

    private static readonly Lock Gate = new();
    private static readonly Dictionary<int, Pet> ById = [];
    private static readonly List<(long At, int Code)> Pickups = [];
    // The last log-in list's level and count per pet; null until one came.
    private static Dictionary<int, (int Level, int Count)>? s_listed;
    private static Pet[] s_pets = [];

    // The pets with points this session, as of the last change: a snapshot the UI reads without a lock.
    public static IReadOnlyList<Pet> Current => Volatile.Read(ref s_pets);

    public static int TargetOf(int level) => level switch { 1 => 5, 2 => 25, 3 => 75, _ => 0 };

    // The pets the pet farming frame lists (a point within the last 5 minutes), from one snapshot, and the creatures whose
    // loot feeds those of them not at max: the frame's lines, arrows and sound, and the map frame's rings. listed: null
    // when only the creatures are wanted.
    public static void CopyListed(long now, List<Pet>? listed, HashSet<int> codes)
    {
        listed?.Clear();
        codes.Clear();
        // Over the arrays themselves: no enumerator to collect, as two frames call this on every display frame.
        foreach (var pet in Volatile.Read(ref s_pets))
        {
            if (now - pet.RoseAt > ListedMilliseconds)
                continue;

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

    // 0x0D90: points for pets, from the creature all pickups of the last 150 ms were of, if they were.
    public static bool ReadProgress(ReadOnlySpan<byte> packet, long now)
    {
        if (!TryReadProgress(packet, out var gains))
            return false;

        lock (Gate)
        {
            var code = PickedCode(now);
            foreach (var (id, points) in gains)
                ById[id] = Rise(ById.TryGetValue(id, out var pet) ? pet : New(id), points, code, now);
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

    // 0x1F56: whose corpse was looted, by the code it came into sight with (ids are reused).
    public static bool ReadPickup(ReadOnlySpan<byte> packet, long now)
    {
        if (!TryReadPickup(packet, out var corpse))
            return false;

        var code = NpcSight.TryGetCode(corpse, out var known) ? known : 0;
        lock (Gate)
        {
            Pickups.RemoveAll(pickup => now - pickup.At > PickupWindowMilliseconds);
            Pickups.Add((now, code));
        }

        return true;
    }

    internal static void Clear()
    {
        lock (Gate)
        {
            ById.Clear();
            Pickups.Clear();
            s_listed = null;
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

    // [length][opcode][u8 1][u32 corpse's entity id][u32][u32 item serial][u64 picker][u8 flag], exactly.
    internal static bool TryReadPickup(ReadOnlySpan<byte> packet, out int corpse)
    {
        corpse = 0;
        var reader = new PacketSpanReader(packet);
        return reader.TryReadVarInt(out _) && reader.TryAdvance(2) && reader.Remaining == 22 && reader.TryReadByte(out var count) && count == 1
               && reader.TryReadUInt32Le(out corpse) && corpse > 0;
    }

    // A pet seen for the first time this session, as the log-in list has it.
    private static Pet New(int id) =>
        s_listed is not { } listed ? new Pet(id, 0, null, 0, 0, 0, [], 0)
        : listed.TryGetValue(id, out var listedPet) ? new Pet(id, listedPet.Level, listedPet.Count, 0, 0, 0, [], 0)
        : new Pet(id, 1, 0, 0, 0, 0, [], 0);

    // Its points added: at its target a level up, the rest carried over (5 and 25, as the lists before and after showed);
    // at the last level the count is 0.
    private static Pet Rise(Pet pet, int points, int code, long now)
    {
        var (level, count) = (pet.Level, pet.Count);
        if (count is { } counted && level is >= 1 and < MaxLevel)
        {
            counted += points;
            while (level < MaxLevel && counted >= TargetOf(level))
                counted -= TargetOf(level++);
            count = level >= MaxLevel ? 0 : counted;
        }

        var listedAt = pet.Gained > 0 && now - pet.RoseAt <= ListedMilliseconds ? pet.ListedAt : now;
        int[] codes = code > 0 && Array.IndexOf(pet.Codes, code) < 0 ? [.. pet.Codes, code] : pet.Codes;
        return pet with { Level = level, Count = count, Gained = pet.Gained + points, RoseAt = now, ListedAt = listedAt, Codes = codes, LastCode = code > 0 ? code : pet.LastCode };
    }

    // The one creature all pickups of the window were of, or 0: none, mixed or one not known.
    // ponytail: a mixed window teaches nothing; the next point will.
    private static int PickedCode(long now)
    {
        var code = 0;
        foreach (var (at, picked) in Pickups)
        {
            if (now - at is < 0 or > PickupWindowMilliseconds)
                continue;
            if (picked == 0 || code != 0 && picked != code)
                return 0;
            code = picked;
        }

        return code;
    }

    private static void Publish() => Volatile.Write(ref s_pets, [.. ById.Values.Where(static pet => pet.Gained > 0)]);
}
