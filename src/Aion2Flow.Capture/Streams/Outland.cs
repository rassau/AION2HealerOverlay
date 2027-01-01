using System.Buffers.Binary;
using Cloris.Aion2Flow.Protocol.Packets;
using Cloris.Aion2Flow.Protocol.Readers;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.SceneRuntime.Runtime;

namespace Cloris.Aion2Flow.Capture.Streams;

// A match in the Abyss Outland as the game told it last. Phase: 1 to 6, 0 in the waiting room; From and Until: its start and end
// by the server's clock, in the waiting room Until is when the match begins (0: not told yet). Left: how many of the Players are
// still in it. Place: yours once you're out, 0 before. IsOver: it's decided. Lower, Middle and Upper: the stage of the poison on
// each of the three levels, 1 to 3, 0 for none. Hit: what it last took from you, at HitAt.
internal sealed record OutlandMatch(int Phase = 0, long From = 0, long Until = 0, int Players = 0, int Left = 0, int Place = 0, bool IsOver = false,
    int Lower = 0, int Middle = 0, int Upper = 0, int Hit = 0, long HitAt = 0);

// A player of the match's kill feed: their level as told last (0: not known), how many they killed, and whether they're out.
internal readonly record struct OutlandKiller(string Name, int ServerId, CharacterClass? Class, int Level, int Kills = 0, bool IsOut = false);

// A player's level in the match, 1 to 15 (0: not known), and their gear: the quality of each of its six pieces, 3 bits each (0:
// none), from the lowest up: weapon, guard, helm, breastplate, greaves and boots. Who: their name and server, as in the kill feed.
internal readonly record struct OutlandFighter(int Level, int Gear, (string Name, int ServerId) Who = default)
{
    // The level to sort by as by an Abyss rank: the lower the number the higher the level, 0 not known.
    public int Rank => Level > 0 ? 98 - Level : 0;

    public int Green => Count(5);

    public int Blue => Count(4);

    public int Yellow => Count(3);

    // The user's count (30 Dec 2026): 2 for a green piece, 3 for a blue one, 4 for a yellow one, so 24 at most.
    public int Points => 2 * Green + 3 * Blue + 4 * Yellow;

    internal int Pieces => Green + Blue + Yellow;

    public int Quality(int piece) => Gear >> 3 * piece & 7;

    // With a piece put on, by its item number; any other number changes nothing. 118 0Q0 00n is a weapon, 118 1Q0 a guard, 218 0Q0
    // to 218 3Q0 the armour; Q: 5 green, 4 blue, 3 yellow (there's neither grey nor heroic gear).
    internal OutlandFighter With(uint item)
    {
        var (kind, piece, quality) = (item / 1_000_000, (int)(item / 100_000 % 10), (int)(item / 10_000 % 10));
        if (item % 10_000 >= 10 || quality is < 3 or > 5 || !(kind == 118 && piece < 2 || kind == 218 && piece < 4))
            return this;

        var at = 3 * (kind == 118 ? piece : 2 + piece);
        return this with { Gear = Gear & ~(7 << at) | quality << at };
    }

    private int Count(int quality)
    {
        var count = 0;
        for (var gear = Gear; gear != 0; gear >>= 3)
            count += (gear & 7) == quality ? 1 : 0;
        return count;
    }
}

// The Abyss Outland, Season 2's battle royale of up to 100 players on map 190 (build 160, the user's wish, 30 Dec 2026): what the
// game tells of the match, for the frames "Battle royale" and "Leader board" (BattleRoyaleViewModel) and Players in sight. From
// seven recordings of that evening, two of them to the end; all numbers little-endian.
// 0x0465 as the match begins: [2 bytes][u8 phase][u64 from][u64 until][u16][u16 players]; 0x0165 at each further phase: the first
//   19 bytes of it. The six phases took 20, 300, 60, 180, 30 and 90 s in every match, however many were left.
// 0x0240: [u32 map][u8 count], then of each level [u32 1 lower, 2 middle, 3 upper][u8 state: 5 closed, 6 opening, 1 open, 2 to 4
//   poisoned in three stages][u64 since when]. The lower one is poisoned from phase 4 on, the middle one from phase 6 on, 30 s a
//   stage. 0x0061: [u32 map][u8 1 waiting room, 2 match, 3 decided, 4 closing].
// 0x0365: [u16 players left]. 0x0065 once you're out: [u16 your place]..., then who killed you, which nothing here reads.
// 0x0265, the feed in the game's top right corner, of all kills on the map: the killer, then who they killed, each [u8 length]
//   [name][u8 class, a quarter of the spawn's][u32 level][u16 server]; the killer all 0 when it was the poison. Those killed in it
//   and the players left made 100 at 271 of 272 moments. In its 486 kills no one's level was below one told before.
// 0x918D: [varint player][u32 level] as someone in sight gains a level, 0x088D: [u32 level] as you do. A player's spawn (0x4536)
//   has their level (ReadGearScore's block) and the item number of each piece of gear. 0x1C56, yours too: [varint player][u32 1 +
//   pieces][u8 changes], then of a change [u8 slot][u32 the old piece or 0]...[u32 the new one]...; whoever dies loses all of it.
// The poison takes a share of your health each second (0x0538, PacketCombatHandler, by the effects 5009000 to 5009008: three
//   stages on each of the three levels).
// Those with 65, 0x918D and 0x088D come in no other of 90 recordings. Only as the stream brings them (PacketOpcodeDispatcher); the
// frames go on as before.
internal static class Outland
{
    private static readonly Lock Gate = new();
    private static readonly Dictionary<int, OutlandFighter> Fighters = [];
    private static readonly Dictionary<(string Name, int ServerId), OutlandKiller> Feed = [];
    private static OutlandMatch? s_match;
    private static int s_ownLevel;

    // The match you're in or watching, or the waiting room; null: you're somewhere else.
    public static OutlandMatch? Match => Volatile.Read(ref s_match);

    // Your own level, 1 as a match begins; 0 while it isn't known.
    public static int OwnLevel => Volatile.Read(ref s_ownLevel);

    // As they came into sight, with what they gained while in sight; yours from the match's start on, without the level (OwnLevel).
    public static bool TryGetFighter(int entityId, out OutlandFighter fighter)
    {
        lock (Gate)
            return Fighters.TryGetValue(entityId, out fighter);
    }

    // How many a player who came into sight has killed so far, by the feed.
    public static int KillsOf(int entityId)
    {
        lock (Gate)
            return Fighters.TryGetValue(entityId, out var fighter) ? Feed.GetValueOrDefault(fighter.Who).Kills : 0;
    }

    // Everyone in the feed who killed someone: the most kills first, of as many those still in the match, then whoever came into
    // the feed first.
    public static OutlandKiller[] Killers()
    {
        lock (Gate)
            return [.. Feed.Values.Where(static one => one.Kills > 0).OrderByDescending(static one => one.Kills).ThenBy(static one => one.IsOut)];
    }

    // A map was announced (0x2136): on any other everything here is over, and so is a match you're out of once you come to the
    // next waiting room. A waiting room and its match are the same map, but the players in it get other numbers.
    public static void Entering(uint map)
    {
        lock (Gate)
        {
            if (map != SceneMapIdClassifier.AbyssOutland || s_match is { Place: > 0 } or { IsOver: true })
                Clear();
            Fighters.Clear();
            if (map == SceneMapIdClassifier.AbyssOutland)
                s_match ??= new OutlandMatch();
        }
    }

    // It opened to join (WorldBossTimes, the hourly events): the match begins then.
    public static void Opened(long until)
    {
        lock (Gate)
        {
            if (s_match is { Phase: 0 } waiting)
                s_match = waiting with { Until = until };
        }
    }

    public static void Clear()
    {
        lock (Gate)
        {
            Fighters.Clear();
            Feed.Clear();
            (s_match, s_ownLevel) = (null, 0);
        }
    }

    // A player came into sight. packet: their whole spawn. Each piece's number stands in it once, at no fixed place.
    public static void Spawned(int entityId, ReadOnlySpan<byte> packet, string name = "")
    {
        if (Match is null)
            return;

        Packet4536PcMetadataParser.ReadGearScore(packet, out var level, out var server);
        var fighter = WithAll(new OutlandFighter(level, 0, (name, server)), packet);
        lock (Gate)
            Set(entityId, fighter);
    }

    // Of someone in sight a level gained is told at once, in the feed with their next kill: the leader board has the higher one.
    private static void Set(int entityId, OutlandFighter fighter)
    {
        Fighters[entityId] = fighter;
        if (Feed.TryGetValue(fighter.Who, out var one) && one.Level < fighter.Level)
            Feed[fighter.Who] = one with { Level = fighter.Level };
    }

    // The poison took so much of your health.
    public static void Poisoned(int amount, long now)
    {
        lock (Gate)
        {
            if (s_match is { } match)
                s_match = match with { Hit = amount, HitAt = now };
        }
    }

    // body: what follows the opcode. Those that come only here also tell an overlay started in the middle of a match where you are.
    public static void Observe(byte opcode0, byte opcode1, ReadOnlySpan<byte> body)
    {
        lock (Gate)
        {
            var match = s_match ?? new OutlandMatch();
            switch (opcode0, opcode1)
            {
                case (0x04, 0x65) when body.Length >= 23 && TryReadPhase(body, ref match):
                    // A new match.
                    Feed.Clear();
                    s_ownLevel = 1;
                    s_match = new OutlandMatch(match.Phase, match.From, match.Until, BinaryPrimitives.ReadUInt16LittleEndian(body[21..]));
                    break;
                case (0x01, 0x65) when TryReadPhase(body, ref match):
                    s_match = match;
                    break;
                case (0x03, 0x65) when body.Length >= 2:
                    s_match = match with { Left = BinaryPrimitives.ReadUInt16LittleEndian(body) };
                    break;
                case (0x00, 0x65) when body.Length >= 2:
                    s_match = match with { Place = BinaryPrimitives.ReadUInt16LittleEndian(body) };
                    break;
                case (0x02, 0x65) when TryReadKill(body):
                    s_match = match;
                    break;
                case (0x02, 0x40) when IsHere(body) && TryReadLevels(body[4..], ref match):
                    s_match = match;
                    break;
                case (0x00, 0x61) when IsHere(body) && body.Length > 4:
                    s_match = match with { IsOver = body[4] >= 3 };
                    break;
                case (0x91, 0x8d) when PacketSpanReader.TryReadVarInt(body, 0, out var player, out var at) && body.Length >= at + 4 && Fighters.TryGetValue(player, out var fighter):
                    Set(player, fighter with { Level = BinaryPrimitives.ReadInt32LittleEndian(body[at..]) });
                    break;
                // Not without a match: a level gained elsewhere may well be told the same way (everyone recorded was at the highest).
                case (0x08, 0x8d) when s_match is not null && body.Length >= 4:
                    s_ownLevel = BinaryPrimitives.ReadInt32LittleEndian(body);
                    break;
                case (0x1c, 0x56) when s_match is not null:
                    ReadGear(body);
                    break;
            }
        }
    }

    private static bool IsHere(ReadOnlySpan<byte> body) => body.Length >= 4 && BinaryPrimitives.ReadUInt32LittleEndian(body) == SceneMapIdClassifier.AbyssOutland;

    private static bool TryReadPhase(ReadOnlySpan<byte> body, ref OutlandMatch match)
    {
        if (body.Length < 19 || body[2] is < 1 or > 6)
            return false;

        var (from, until) = (BinaryPrimitives.ReadInt64LittleEndian(body[3..]), BinaryPrimitives.ReadInt64LittleEndian(body[11..]));
        match = match with { Phase = body[2], From = from, Until = until };
        return WorldBossTimes.IsTime(from) && WorldBossTimes.IsTime(until);
    }

    private static bool TryReadLevels(ReadOnlySpan<byte> body, ref OutlandMatch match)
    {
        if (body.Length < 1 || body.Length < 1 + 13 * body[0])
            return false;

        for (var i = 0; i < body[0]; i++)
        {
            var level = body[(1 + 13 * i)..];
            var stage = level[4] is >= 2 and <= 4 ? level[4] - 1 : 0;
            match = level[0] switch
            {
                1 => match with { Lower = stage },
                2 => match with { Middle = stage },
                3 => match with { Upper = stage },
                _ => match
            };
        }

        return true;
    }

    private static bool TryReadKill(ReadOnlySpan<byte> body)
    {
        // Nobody: an empty name, class, level and server.
        OutlandKiller? killer = null;
        var at = 8;
        if (body.Length < at || body[0] != 0 && (killer = ReadPlayer(body, out at)) is null || ReadPlayer(body[at..], out _) is not { } victim)
            return false;

        // Nobody dies twice in a match, but it can come twice: on a second connection that carries the same traffic.
        if (Feed.TryGetValue((victim.Name, victim.ServerId), out var known) && known.IsOut)
            return true;

        if (killer is { } by)
        {
            var before = Feed.GetValueOrDefault((by.Name, by.ServerId));
            Feed[(by.Name, by.ServerId)] = by with { Kills = before.Kills + 1, IsOut = before.IsOut };
        }

        Feed[(victim.Name, victim.ServerId)] = victim with { Kills = Feed.GetValueOrDefault((victim.Name, victim.ServerId)).Kills, IsOut = true };
        return true;
    }

    private static OutlandKiller? ReadPlayer(ReadOnlySpan<byte> body, out int length)
    {
        length = 0;
        if (!NicknameParserUtil.TryReadLengthPrefixedNickname(body, 0, out var name, out _, out var at) || body.Length < at + 7)
            return null;

        length = at + 7;
        var level = BinaryPrimitives.ReadUInt32LittleEndian(body[(at + 1)..]);
        return new OutlandKiller(name, BinaryPrimitives.ReadUInt16LittleEndian(body[(at + 5)..]), PacketCharacterClassMapper.ToCharacterClass(4 * body[at]), level < 100 ? (int)level : 0);
    }

    // Of someone never seen, or of you in a match the overlay came into, a change doesn't tell all they have: only one that adds up.
    private static void ReadGear(ReadOnlySpan<byte> body)
    {
        if (!PacketSpanReader.TryReadVarInt(body, 0, out var player, out var at) || body.Length < at + 5)
            return;

        var pieces = BinaryPrimitives.ReadInt32LittleEndian(body[at..]) - 1;
        var isKnown = Fighters.TryGetValue(player, out var fighter);
        // Past the old piece: the new one is somewhere in the rest.
        fighter = pieces == 0 ? fighter with { Gear = 0 } : WithAll(fighter, body[Math.Min(body.Length, at + 10)..]);
        if (isKnown || fighter.Pieces == pieces)
            Fighters[player] = fighter;
    }

    private static OutlandFighter WithAll(OutlandFighter fighter, ReadOnlySpan<byte> bytes)
    {
        for (var at = 0; at + 4 <= bytes.Length; at++)
            fighter = fighter.With(BinaryPrimitives.ReadUInt32LittleEndian(bytes[at..]));
        return fighter;
    }
}
