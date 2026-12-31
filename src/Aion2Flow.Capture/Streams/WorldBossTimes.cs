using System.Buffers.Binary;
using Cloris.Aion2Flow.Protocol.Readers;

namespace Cloris.Aion2Flow.Capture.Streams;

// What the game last told of a map's world bosses. ReadAt and the bosses' times are epoch ms by the server's clock. The
// settings keep one per map (AppSettings.WorldBossReports).
public sealed record WorldBossReport(uint Map, long ReadAt, WorldBossSeen[] Bosses);

// Place: the boss's on the world map, the map's number * 100 + 1, 2 and so on. Time: since when it's up, or when it comes
// back; 0 while the game tells none.
public readonly record struct WorldBossSeen(int Place, bool IsUp, long Time);

// A Dimensional Invasion that opened: which (1 the Beritra Air Raid, 2 the Accursed Sword, 3 the Incursion of the Spirits), and
// since when.
internal sealed record InvasionSeen(int Kind, long Start);

// When the world bosses come back, for the frame "World bosses" (build 159, the user's wish, 30 Dec 2026; the rule and the
// bosses are in WorldBosses, the frame's side in WorldBossesViewModel). Checked against 83 recordings, 6 Nov to 29 Dec 2026.
// 0x0191, every 3 s on a map with world bosses, the first 1 to 5 s after you arrive (15,070 of them), and every 1.05 s while the
//   map window is open, then of the map chosen in it (by a log of July): [u16, 0 unless it was refused][u32 map][varint count],
//   then each boss: [u8 1 up, 0 not][varint place][3 x f32 where it stands, only of one that's up][u8 with every eighth, from the
//   first on: which of those eight are up, a bit each][u64 time]. A boss killed gets its time at once, and 31 of 31 came back in
//   that very second. After a server restart all are up without a time. What follows, a dungeon's bosses and Altgard's rifts, isn't
//   read.
// 0x0C91, as the map window opens on your side's home map and every 1.2 s until it closes, at no other time (199 in 14 of 91
//   recordings, all on Altgard; the repo's logs of July have it on Verteron): [u16, 0 unless it was refused][u32 map][varint count]
//   [21 bytes each, not known of what]. By it, and by the list's faster pace, the overlay knows that the window is open
//   (MapWindowSeen), whichever key opened it: one typed into the chat sends nothing. As it closes nothing comes, and in the city
//   neither of the two ever did.
// 0x07E3, with the Abyss's entry window: [u16][varint count], then the lower and the middle Abyss: [u8 1 open, 0 not][u32
//   1001 or 2001][u8][u8][u64 the last artifact siege's end][u64 the next one's start, only of one that's open]; 0x05E3, in
//   the Abyss, has one of these alone. The Abyss's bosses go by the siege (WorldBossSchedule).
// 0x0160, as one of the hourly events opens, begins or ends, also in a dungeon or raid (in the Abyss only the festival's were
//   seen, in 3 half hours), and 0x0060, once some seconds after each login or change of server, with [varint count] and all that
//   are on: [u8 3][varint event][u8 1 open to join, 2 begun][u64 when it opened][u64 since when it's so][u64 until when]; of one
//   that's over [u8 0][varint event][u8 0][u64]. An event's number begins with 2 for Asmodians and, by the game's data, with 1
//   for Elyos (none of the recordings is theirs). The Shugo Festival's games (210101 to 211301) opened together at each of 24
//   full hours. An invasion (220101, 220201 or 220301; the data has four of each, one for each way in) opened only at half past,
//   at 15 of 28; nothing told of it before. The Abyss Outland is 300002, whose match begins as its time to join is over.
// Only as the stream brings them (PacketOpcodeDispatcher); the frames go on as before.
internal static class WorldBossTimes
{
    public const uint LowerAbyss = 20, MiddleAbyss = 22;

    private static WorldBossReport? s_newest;
    private static InvasionSeen? s_invasion;
    private static long s_lead, s_lowerSiege, s_middleSiege;
    // When the newest list came, by the capture's clock: the server's jumps by as much as the PC's is off at each connection's first
    // round trip echo, 10 s in. Only for Observe.
    // ponytail: one for all connections, so two characters played at once can look like the faster pace. Keep it per connection
    // (PacketPlayerGroupState) if anyone plays that way.
    private static long s_list;

    // The game's own map window is open: raised on the capture's thread at each sign of it, 1.2 s apart at most.
    public static event Action? MapWindowSeen;

    public static WorldBossReport? Newest => Volatile.Read(ref s_newest);

    // The next artifact siege in the lower and in the middle Abyss; 0 until the game told it.
    public static (long Lower, long Middle) Sieges => (Volatile.Read(ref s_lowerSiege), Volatile.Read(ref s_middleSiege));

    // The newest invasion the game told of.
    public static InvasionSeen? Invasion => Volatile.Read(ref s_invasion);

    // The server's clock: the PC's, plus how far the server's was ahead of it (up to 3 s) at the newest round trip echo (0x0336,
    // every 10 s on any map).
    public static long Now => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + Volatile.Read(ref s_lead);

    public static void Sync(long serverNow) => Volatile.Write(ref s_lead, serverNow - DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());

    // body: what follows the opcode; serverNow: the server's clock as it came; now: the capture's, for the lists' pace.
    public static void Observe(byte opcode0, byte opcode1, ReadOnlySpan<byte> body, long serverNow, long now = 0)
    {
        if (opcode1 == 0xe3)
        {
            ReadSieges(body, several: opcode0 == 0x07);
        }
        else if (opcode1 == 0x60)
        {
            ReadEvents(body, several: opcode0 == 0x00);
        }
        else if (opcode0 == 0x0c)
        {
            if (IsMapWindow(body))
                MapWindowSeen?.Invoke();
        }
        else if (body is [0, 0, ..])
        {
            if (Read(body, serverNow) is { } report)
                Volatile.Write(ref s_newest, report);
            // Of whichever map, as another may be chosen in the window, also one that Read doesn't take: Eltnen's bosses have their
            // NPC codes for places. Two at once are only late.
            if (now - s_list is > 100 and < 1_250)
                MapWindowSeen?.Invoke();
            s_list = now;
        }
    }

    internal static void Clear()
    {
        Volatile.Write(ref s_newest, null);
        Volatile.Write(ref s_invasion, null);
        Volatile.Write(ref s_lead, 0);
        Volatile.Write(ref s_lowerSiege, 0);
        Volatile.Write(ref s_middleSiege, 0);
        s_list = 0;
    }

    internal static WorldBossReport? Read(ReadOnlySpan<byte> body, long readAt)
    {
        var reader = new PacketSpanReader(body);
        if (!reader.TryReadUInt16Le(out var refused) || refused != 0 || !reader.TryReadUInt32Le(out var map) || !reader.TryReadVarInt(out var count) || count is < 0 or > 255)
            return null;

        var bosses = new WorldBossSeen[count];
        for (var i = 0; i < count; i++)
        {
            if (!reader.TryReadByte(out var up) || up > 1 || !reader.TryReadVarInt(out var place) || place / 100 != map
                || !reader.TryAdvance((up == 1 ? 12 : 0) + (i % 8 == 0 ? 1 : 0)) || !TryReadTime(ref reader, out var time))
                return null;
            bosses[i] = new WorldBossSeen(place, up == 1, time);
        }

        return new WorldBossReport((uint)map, readAt, bosses);
    }

    // One that was refused too (23, of map 0 with a count of 0: asked for within a second of the last one): only the open window asks.
    private static bool IsMapWindow(ReadOnlySpan<byte> body)
    {
        var reader = new PacketSpanReader(body);
        return reader.TryAdvance(6) && reader.TryReadVarInt(out var count) && reader.Remaining == 21 * count;
    }

    private static void ReadSieges(ReadOnlySpan<byte> body, bool several)
    {
        var reader = new PacketSpanReader(body);
        var count = 1;
        if (several && (!reader.TryAdvance(2) || !reader.TryReadVarInt(out count)))
            return;

        for (var i = 0; i < count; i++)
        {
            var next = 0L;
            if (!reader.TryReadByte(out var open) || open > 1 || !reader.TryReadUInt32Le(out var abyss) || !reader.TryAdvance(2 + 8) || open == 1 && !TryReadTime(ref reader, out next))
                return;
            if (next != 0 && abyss == 1001)
                Volatile.Write(ref s_lowerSiege, next);
            else if (next != 0 && abyss == 2001)
                Volatile.Write(ref s_middleSiege, next);
        }
    }

    private static void ReadEvents(ReadOnlySpan<byte> body, bool several)
    {
        var reader = new PacketSpanReader(body);
        var count = 1;
        if (several && !reader.TryReadVarInt(out count))
            return;

        for (var i = 0; i < count; i++)
        {
            if (!reader.TryReadByte(out var kind) || kind != 3 || !reader.TryReadVarInt(out var id) || !reader.TryReadByte(out var state)
                || !TryReadTime(ref reader, out var start) || !reader.TryAdvance(8) || !TryReadTime(ref reader, out var until))
                return;
            if (state == 1 && id / 10_000 is 12 or 22)
                Volatile.Write(ref s_invasion, new InvasionSeen(id / 100 % 100, start));
            else if (state == 1 && id == 300002)
                Outland.Opened(until);
        }
    }

    // Epoch ms between 2020 and 2052, or 0; anything else isn't one of these messages, or the game changed it.
    private static bool TryReadTime(ref PacketSpanReader reader, out long time)
    {
        time = 0;
        if (reader.Remaining < 8)
            return false;

        time = BinaryPrimitives.ReadInt64LittleEndian(reader.RemainingSpan);
        return reader.TryAdvance(8) && (time == 0 || IsTime(time));
    }

    internal static bool IsTime(long time) => time is > 1_600_000_000_000 and < 2_600_000_000_000;
}
