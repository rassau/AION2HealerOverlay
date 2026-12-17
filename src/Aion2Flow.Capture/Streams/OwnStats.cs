using System.Globalization;
using Cloris.Aion2Flow.Protocol.Packets;
using Cloris.Aion2Flow.Protocol.Readers;

namespace Cloris.Aion2Flow.Capture.Streams;

// The character's own stats as the server keeps them, every source already added in: gear, Daevanion, titles, wings,
// pets, Genus insight, wardrobe and running buffs. After each map arrival (log-in, teleport, instance) the game sends the
// whole table (0x4936: two zero bytes, a varint count, then per stat a u16 id and an i32 value, ids ascending and zeros
// left out, then 8 bytes), and each later change as the new values (0x4a36: the own entity id, a varint count, the same
// pairs, then 8 bytes). Percentages come x 100. Read from the 30 Nov 2026 recordings (histories/attributes_*,
// Full_Login_and_teleport, Login_ring_off_and_on, striping_gear) against the game's stats tab, which StatTable rebuilds
// exactly, with gear and without. Like OdyleEnergy only looked at here: every frame goes on to the parser as before.
internal static class OwnStats
{
    private static StatTable? s_table;
    private static StatTable? s_arrival;
    private static int s_ownId;
    private static long s_gameMaxHp = -1;
    private static int s_combatPower;

    // The character's own combat power as the last 0x5636 gave it (TryReadCombatPower), 0 until one came: the game sends it
    // at log-in, before the own-character packet (0x3336), and on each change (229 frames of 35 recordings, 194 of them a
    // change, 16 Dec 2026). PacketIdentityHandler sets it and gives it to you (the user's wish, 16 Dec 2026: the meter's CP
    // column).
    public static int CombatPower
    {
        get => Volatile.Read(ref s_combatPower);
        internal set => Volatile.Write(ref s_combatPower, value);
    }

    // Null until the first table: an overlay started mid-session waits for the next map change or teleport.
    public static StatTable? Current => Volatile.Read(ref s_table);

    // The last arrival's table as it came, before any change: the character's own numbers without the buffs, which come
    // after it as changes (112 of 113 arrival tables in the recordings of 6-30 Nov carry no Light of Protection; the one
    // that does is a log-in's). A gear change shows here from the next map change on. Null as Current is; a new arrival is
    // a new instance.
    public static StatTable? Arrival => Volatile.Read(ref s_arrival);

    // From the dispatcher, for every frame.
    public static void Observe(byte opcode0, byte opcode1, ReadOnlySpan<byte> packet)
    {
        switch (opcode0, opcode1)
        {
            case (0x49, 0x36) when TryReadTable(packet, out var values):
                var table = new StatTable(values) { OwnId = Volatile.Read(ref s_ownId), At = DateTimeOffset.Now };
                Volatile.Write(ref s_table, table);
                Volatile.Write(ref s_arrival, table);
                Log(table, Interlocked.Read(ref s_gameMaxHp));
                break;
            case (0x4a, 0x36) when TryReadChange(packet, out var ownId, out var changes):
                // A new own id (another map server, or a log-in, maybe as another character) is rebuilt from a state the
                // server never sends, so there is no table until that map's 0x4936: 3-8 s later in all 17 id changes the
                // recordings hold, while the map loads.
                if (Interlocked.Exchange(ref s_ownId, ownId) is var last && last != 0 && last != ownId)
                {
                    Volatile.Write(ref s_table, null);
                    Volatile.Write(ref s_arrival, null);
                }
                else if (changes.Count > 0 && Current is { } current)
                {
                    Volatile.Write(ref s_table, current.With(changes));
                }

                break;
            case (0x00, 0x8d) when Packet008DRemainHpParser.TryParse(packet, out var hp) && hp.MaxHp is { } maxHp
                                   && hp.NpcId == Volatile.Read(ref s_ownId):
                Interlocked.Exchange(ref s_gameMaxHp, maxHp);
                break;
        }
    }

    internal static void Clear()
    {
        Volatile.Write(ref s_table, null);
        Volatile.Write(ref s_arrival, null);
        Volatile.Write(ref s_ownId, 0);
        Interlocked.Exchange(ref s_gameMaxHp, -1);
        CombatPower = 0;
    }

    // [length][opcode][i32 combat power][u32 0][i32 a second combat power][u32 0], exactly, the first not 0: so in all 229
    // own 0x5636 of the recordings (16 Dec 2026); the first is the one your group rows carry.
    internal static bool TryReadCombatPower(ReadOnlySpan<byte> packet, out int combatPower)
    {
        var reader = new PacketSpanReader(packet);
        combatPower = 0;
        return reader.TryReadVarInt(out _) && reader.TryAdvance(2) && reader.Remaining == 16 && reader.TryReadUInt32Le(out combatPower) && combatPower > 0
               && reader.TryReadUInt32Le(out var zero) && zero == 0 && reader.TryAdvance(4) && reader.TryReadUInt32Le(out var last) && last == 0;
    }

    // [length][opcode][00 00][varint n][n x (u16 id, i32 value)][8 bytes], exactly.
    internal static bool TryReadTable(ReadOnlySpan<byte> packet, out Dictionary<int, int> values)
    {
        values = [];
        var reader = new PacketSpanReader(packet);
        return reader.TryReadVarInt(out _) && reader.TryAdvance(2) && reader.TryReadUInt16Le(out var zero) && zero == 0
               && reader.TryReadVarInt(out var count) && TryReadPairs(ref reader, count, values) && reader.Remaining == 8;
    }

    // [length][opcode][varint own id][varint n][n x (u16 id, i32 value)][8 bytes], exactly.
    internal static bool TryReadChange(ReadOnlySpan<byte> packet, out int ownId, out Dictionary<int, int> changes)
    {
        (ownId, changes) = (0, []);
        var reader = new PacketSpanReader(packet);
        return reader.TryReadVarInt(out _) && reader.TryAdvance(2) && reader.TryReadVarInt(out ownId) && ownId > 0
               && reader.TryReadVarInt(out var count) && TryReadPairs(ref reader, count, changes) && reader.Remaining == 8;
    }

    private static bool TryReadPairs(ref PacketSpanReader reader, int count, Dictionary<int, int> into)
    {
        if (count < 0 || count > reader.Remaining / 6)
            return false;
        for (var i = 0; i < count; i++)
        {
            if (!reader.TryReadUInt16Le(out var id) || !reader.TryReadUInt32Le(out var value))
                return false;
            into[id] = value;
        }

        return true;
    }

    // One line per table, with the game's own max HP (0x008d) beside the table's: if they part, a game update has
    // probably moved the ids.
    private static void Log(StatTable table, long gameMaxHp)
    {
        var known = gameMaxHp >= 0;
        var level = known && table.MaxHp != gameMaxHp ? CaptureLogLevel.Warning : CaptureLogLevel.Info;
        CaptureLog.Write(level, string.Create(CultureInfo.InvariantCulture,
            $"Own stat table ({table.Count} ids): Attack {table.Attack}, Defense {table.Defense}, Accuracy {table.Accuracy}, Evasion {table.Evasion}, Critical Hit {table.CriticalHit}, Critical Hit Resist {table.CriticalHitResist}, Block {table.Block}, HP {table.MaxHp} (game {(known ? gameMaxHp.ToString(CultureInfo.InvariantCulture) : "not seen yet")}), MP {table.MaxMp}, cooldown factor {table.CooldownFactor:0.###}"));
    }
}

// One snapshot of the own stat table, never changed once made, so readers on other threads keep a whole one.
internal sealed class StatTable(Dictionary<int, int> values)
{
    public int this[int id] => values.GetValueOrDefault(id);

    public int Count => values.Count;

    // Every stat by id, as the table came (zeros left out): a view that can't change it, as readers on other threads keep it.
    public IReadOnlyDictionary<int, int> Values { get; } = values.AsReadOnly();

    // The own entity id the table came for: the last own 0x4a36's before it (0 when none came first), so a reader can tell
    // whose it is; and when its arrival came.
    public int OwnId { get; init; }

    public DateTimeOffset At { get; init; }

    // Battlefields and events send a template (62-64 ids against 136-152): the live state there, but not the character's
    // own stats, so nothing should be calibrated from one.
    public bool IsTemplate => Count < 100;

    // A stat in 0.01 % units as a fraction: Damage Boost 1,421 is 0.1421.
    public double Fraction(int id) => this[id] / 10_000.0;

    // The stats tab: the flat parts times (1 + their increase), rounded down; HP and MP rounded up. Integer math, so no
    // floating-point error can carry a value across a whole number.
    public int Attack => (int)((2L * (this[StatIds.NonGearAttack] + this[StatIds.GearAttack]) + this[StatIds.WeaponMaxDamage]
                                + this[StatIds.WeaponMinDamage]) * (10_000 + this[StatIds.AttackIncrease]) / 20_000);

    public int Defense => Down(this[StatIds.NonGearDefense] + this[StatIds.GearDefense], this[StatIds.DefenseIncrease]);

    public int Accuracy => Down(this[StatIds.Accuracy] + this[StatIds.GearAccuracy], this[StatIds.AccuracyIncrease]);

    public int Evasion => Down(this[StatIds.Evasion] + this[StatIds.GearEvasion], this[StatIds.EvasionIncrease]);

    public int CriticalHit => Down(this[StatIds.CriticalHit], this[StatIds.CriticalHitIncrease]);

    public int CriticalHitResist => Down(this[StatIds.CriticalHitResist], this[StatIds.CriticalHitResistIncrease]);

    public int Block => Down(this[StatIds.Block], this[StatIds.BlockIncrease]);

    public int MaxHp => Up(this[StatIds.BaseHp], this[StatIds.HpIncrease]);

    public int MaxMp => Up(this[StatIds.BaseMp], this[StatIds.MpIncrease]);

    // What cooldowns take of their tooltip time: 1 - (Cooldown Reduction + Illusion's part), 0.888 on 30 Nov 2026 (the
    // tab's "Cooldown -11.2 %"); the server's cooldowns per cast fit it (0.928 until 19 Nov, then 0.888).
    public double CooldownFactor => 1 + (this[StatIds.IllusionCooldown] - this[StatIds.CooldownReduction]) / 10_000.0;

    internal StatTable With(Dictionary<int, int> changes)
    {
        // A stat set to 0 is gone, as a table leaves zeros out.
        var next = new Dictionary<int, int>(values);
        foreach (var (id, value) in changes)
        {
            if (value == 0)
                next.Remove(id);
            else
                next[id] = value;
        }

        return new StatTable(next) { OwnId = OwnId, At = At };
    }

    private static int Down(long flat, int increase) => (int)(flat * (10_000 + increase) / 10_000);

    private static int Up(long flat, int increase) => (int)((flat * (10_000 + increase) + 9_999) / 10_000);
}

// The stat ids the tab is built from (read on 30 Nov 2026; percentages in 0.01 %). Every other id is in the table too.
internal static class StatIds
{
    public const int NonGearAttack = 19;         // the character's base, Daevanion, Genus insight, titles, wings
    public const int DamageBoost = 28;
    public const int WeaponMaxDamage = 31;       // the weapon's damage range with its enchant and wardrobe bonus
    public const int WeaponDamageBoost = 32;
    public const int WeaponMinDamage = 33;
    public const int CriticalDamageBoost = 44;
    public const int PvEAttack = 50;             // flat; the damage counts it with the Attack, the stats tab doesn't
    public const int NonGearDefense = 52;
    public const int Accuracy = 104;
    public const int Evasion = 116;
    public const int CriticalHit = 128;
    public const int CriticalHitResist = 133;
    public const int BaseHp = 193;
    public const int HpIncrease = 196;
    public const int MpIncrease = 197;
    public const int BaseMp = 199;
    public const int MoveSpeed = 205;
    public const int CooldownReduction = 215;
    public const int HealBoost = 218;
    public const int LightOfProtection = 235;    // 1,000 while the Cleric's Light of Protection is on (a buff in the table)
    public const int Block = 255;
    public const int CombatSpeed = 282;
    public const int GearDefense = 307;
    public const int GearEvasion = 312;
    public const int GearAttack = 317;
    public const int GearAccuracy = 318;
    public const int PvEDamageBoost = 379;
    public const int IllusionCooldown = 385;     // negative: -10 per point of Illusion [Kaisinel]
    public const int AttackIncrease = 425;
    public const int DefenseIncrease = 426;
    public const int AccuracyIncrease = 427;
    public const int EvasionIncrease = 428;
    public const int CriticalHitIncrease = 429;
    public const int CriticalHitResistIncrease = 430;
    public const int BlockIncrease = 432;
    public const int PerfectChance = 442;
    public const int DoubleChance = 443;
    public const int FrontAttack = 587;          // flat, on hits from the front (Back Attack is id98)
    public const int FrontDamageBoost = 589;     // on hits from the front, as the damage of 30 Nov 2026 fits it [A]
}
