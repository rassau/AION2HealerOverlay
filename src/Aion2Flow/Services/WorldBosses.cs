using System.Globalization;
using System.Text.Json;
using Cloris.Aion2Flow.Capture.Streams;

namespace Cloris.Aion2Flow.Services;

// A world boss: its NPC code, which its name and its ticks in the settings go by, and its place on the world map
// (WorldBossSeen.Place), the first of Places in a row for Guardian Lord Nahma: three of him come at once in the lower Abyss,
// one at either of two places in the Middle Abyss. It comes back Cycle minutes after it was killed or, in the Abyss, at fixed
// times (Comes).
public sealed record WorldBoss(int Code, int Place, int Cycle = 0, WorldBossSchedule? Comes = null, int Places = 1)
{
    public uint Map => (uint)Place / 100;

    // For how long it's worth a trip once it came: not one of the 7 bosses with 6 or 11 hours stood for 2 minutes in the
    // recordings, while of the others most still did after 5. An event is open to join for 3.
    internal long Stays => (Map == 0 ? 3 : Cycle >= 360 ? 2 : 5) * WorldBosses.Minute;
}

// The times an Abyss boss or an event comes at: so long after the Thursday's artifact siege begins, and again each time Every is
// over. The siege begins at 21:00 by the servers' clock, 5 or 10 minutes later for some of them (dealt anew with each new
// matching); OnTheHour: not this one.
// ponytail: from the siege the game told last, so an hour off from a change to or from summer time, and up to 10 minutes from
// a new matching, until the game tells the next one (the Abyss's entry window does).
public sealed record WorldBossSchedule(TimeSpan[] After, TimeSpan Every, bool OnTheHour = false)
{
    // The first of its times after a moment. siege: any of the artifact sieges, Thursdays and Saturdays.
    internal long Next(long siege, long after)
    {
        // By UTC, America's are on Friday and Sunday.
        var thursday = siege - (DateTimeOffset.FromUnixTimeMilliseconds(siege).DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ? 2 * WorldBosses.Day : 0)
            - (OnTheHour ? siege % (30 * WorldBosses.Minute) : 0);
        var every = Every.TotalMilliseconds;
        return After.Min(from =>
        {
            var first = thursday + (long)from.TotalMilliseconds;
            return first + ((long)Math.Floor((after - first) / every) + 1) * (long)every;
        });
    }
}

// How sure a world boss's next time is. About: worked out from its last known one, as it's killed as soon as it's back.
// Exact: the game told it, or the boss comes at fixed times. Up: it's there, or came a moment ago.
public enum WorldBossState : byte
{
    Unknown,
    About,
    Exact,
    Up,
}

// At: when it comes, epoch ms by the server's clock, or since when it's up (0: not known).
public readonly record struct WorldBossSpawn(WorldBossState State, long At);

// Where a world boss stands on its home map's picture (Assets/Images/Maps), 0 to 1 across and down, and the teleport point to go
// there by: its names in the game's languages, each with its number in the game's list, how many metres the boss is from it on
// the map, whatever their heights (350 at most, but 880 to 1,760 for four bosses on islands without one), and in which direction,
// in degrees clockwise from north (build 164, the user's wish, 31 Dec 2026). The game sets you down 3 to 30 m beside its spot.
public sealed record WorldBossPlace(double X, double Y, Dictionary<string, string> Teleport, int Away, int Bearing);

// The world bosses and when they come back (build 159, the user's wish, 30 Dec 2026), for the frame "World bosses" and its
// list in the settings (WorldBossesViewModel).
internal static class WorldBosses
{
    internal const long Minute = 60_000, Day = 24 * 60 * Minute;
    private const uint Altgard = 1110, Verteron = 1010;

    // Three events in the same list (the user's wish, 30 Dec 2026), with numbers of their own and on no map. The Shugo Festival's
    // games open at every full hour. A Dimensional Invasion may open at any half past, but only one in two did, by no rule, so it
    // has no time until the game tells of one. The Abyss Outland opens every half hour from 11:10 to 13:40 and from 20:10 to 23:40
    // by the servers' clock, on which the siege's 21:00 is.
    public static readonly WorldBoss Festival = new(210000, 1, Comes: new([default], new(1, 0, 0), OnTheHour: true)), Invasion = new(220000, 2),
        Outland = new(300002, 3, Comes: new([.. HalfHours(-590, 6), .. HalfHours(-50, 8)], new(1, 0, 0, 0), OnTheHour: true));

    private static IEnumerable<TimeSpan> HalfHours(int from, int count) => Enumerable.Range(0, count).Select(i => TimeSpan.FromMinutes(from + 30 * i));

    // The Abyss's times, in days, hours and minutes after the Thursday's siege: Argo, the Spirit King at 10:30 and 22:30, Watcher
    // Kaira at 01:00 and every 3 hours, Guardian Lord Nahma on Fridays and Sundays at the siege's time, the Executors and the
    // Middle Abyss's three half an hour after each siege.
    private static readonly WorldBossSchedule TwiceADay = new([new(1, 30, 0)], new(12, 0, 0), OnTheHour: true);
    private static readonly WorldBossSchedule EveryThreeHours = new([new(1, 0, 0)], new(3, 0, 0), OnTheHour: true);
    private static readonly WorldBossSchedule DayAfterSiege = new([new(1, 0, 0, 0), new(3, 0, 0, 0)], new(7, 0, 0, 0));
    private static readonly WorldBossSchedule AfterSiege = new([new(0, 0, 30, 0), new(2, 0, 30, 0)], new(7, 0, 0, 0));

    // The maps of the two sides, of which a player only gets their own side's times.
    public static readonly uint[] Homes = [Altgard, Verteron];

    // By map, in the order of their places. The cycles are measured: Altgard's on the recordings (the time between two of a
    // boss's returns), Verteron's on the live timers of 46 European servers 6 hours after their restart of 30 Dec 2026
    // (questlog.gg, told by players' games), which bear out Altgard's and both Abyss layers' times as well. Morheim and Eltnen
    // aren't open yet.
    public static readonly WorldBoss[] All =
    [
        // Danar, Aed, Rajit, Vargor, Garsan, Lannar, Trid, Kelpina, Nutah, Resana, Linx, Newbold
        .. Field(Altgard, (2400017, 30), (2400074, 30), (2400140, 30), (2400141, 60), (2400212, 120), (2400223, 90), (2400274, 120), (2400335, 120), (2400353, 120),
            (2400358, 180), (2400419, 180), (2400424, 240),
            // Axios, Hardirun, Barthien, Guruta, Shujakan, Karuka, Vishwada, Shylak, Gartua, Lagta, Kashapa, Dartan
            (2400425, 240), (2400474, 180), (2400504, 240), (2400593, 360), (2400607, 180), (2400608, 240), (2400659, 360), (2400709, 360), (2400800, 660),
            (2400853, 660), (2400854, 360), (2400855, 360)),
        // Neikel, Kutar, Kernon, Kusan, Garshim, Teegant, Korin, Saursus, Pnyn, Layla, Lawa, Kasia
        .. Field(Verteron, (2100003, 30), (2100040, 30), (2100050, 30), (2100076, 120), (2100077, 120), (2100079, 90), (2100141, 60), (2100177, 180), (2100178, 180),
            (2100582, 180), (2100617, 240), (2100661, 360),
            // Demiros, Ansas, Moshav, K'nash, Aulla, Aullamu, Taulo, Setram, Gartua, Dartan, Kashapa, Lagta
            (2100708, 240), (2100718, 360), (2100876, 180), (2100877, 240), (2100988, 120), (2100989, 240), (2100991, 120), (2101016, 360), (2101074, 660),
            (2101120, 360), (2101122, 360), (2101131, 660)),
        // The lower Abyss: Argo, the Spirit King, Watcher Kaira, Guardian Lord Nahma, the Executors Tamasa, Argo and Kaira.
        new(2600068, 2001, Comes: TwiceADay), new(2600089, 2002, Comes: EveryThreeHours), new(2600094, 2003, Comes: DayAfterSiege, Places: 3),
        new(2600096, 2006, Comes: AfterSiege), new(2600097, 2007, Comes: AfterSiege), new(2600098, 2008, Comes: AfterSiege),
        // The Middle Abyss: Enraged Guardian Lord Nahma, Dramos, Ducal, Marakha.
        new(2600479, 2201, Comes: DayAfterSiege, Places: 2), new(2600520, 2203, Comes: AfterSiege), new(2600521, 2204, Comes: AfterSiege), new(2600522, 2205, Comes: AfterSiege),
        Festival, Invasion, Outland,
    ];

    // The home maps' (build 161, the user's wish, 31 Dec 2026), from Assets/world-boss-places.json, which tools/world-boss-places
    // (outside the repository) makes with the pictures from questlog.gg's public map. The game tells the spot of a boss that's up
    // as well (WorldBossTimes): in 90 recordings all 24 of Altgard always came back at theirs in this file.
    // ponytail: fixed spots; make the file anew should an update ever move a boss.
    private static readonly Lazy<Dictionary<int, WorldBossPlace>> Places = new(static () =>
    {
        using var stream = typeof(WorldBosses).Assembly.GetManifestResourceStream("world-boss-places.json")
            ?? throw new InvalidOperationException("world-boss-places.json is missing from the program.");
        using var json = JsonDocument.Parse(stream);
        return json.RootElement.EnumerateObject().ToDictionary(static boss => int.Parse(boss.Name, CultureInfo.InvariantCulture), static boss => new WorldBossPlace(
            boss.Value.GetProperty("x").GetDouble(), boss.Value.GetProperty("y").GetDouble(),
            boss.Value.GetProperty("teleport").EnumerateObject().ToDictionary(static name => name.Name, static name => name.Value.GetString()!), boss.Value.GetProperty("away").GetInt32(),
            boss.Value.GetProperty("bearing").GetInt32()));
    });

    // Null for one of the Abyss and for an event.
    public static WorldBossPlace? PlaceOf(WorldBoss boss) => Places.Value.GetValueOrDefault(boss.Code);

    private static IEnumerable<WorldBoss> Field(uint map, params (int Code, int Cycle)[] bosses) =>
        bosses.Select((boss, at) => new WorldBoss(boss.Code, (int)map * 100 + at + 1, boss.Cycle));

    // When a boss comes next. report: what the game last told of its map, null: nothing yet; siege: an artifact siege of its
    // Abyss, 0 until the game told one; now: the server's clock.
    public static WorldBossSpawn Next(WorldBoss boss, WorldBossReport? report, long siege, long now)
    {
        // Of several places one that's up; Place 0: the game told nothing of it.
        var seen = report?.Bosses.Where(seen => seen.Place >= boss.Place && seen.Place < boss.Place + boss.Places).OrderByDescending(static seen => seen.IsUp).FirstOrDefault() ?? default;
        var readAt = report?.ReadAt ?? 0;
        if (boss.Comes is { } comes)
            return Next(comes, boss.Stays, seen, !seen.IsUp || now - readAt < boss.Stays ? readAt : 0, siege, now);
        // What was told before the weekly restart no longer counts, nor in the half hour after it, as the servers went down, but
        // while it's still told (every 3 s on its map).
        if (seen.Place == 0 || readAt < LastRestart(now) + 30 * Minute && now - readAt > 10_000)
            return default;
        if (seen.IsUp && now - readAt < boss.Stays)
            return new WorldBossSpawn(WorldBossState.Up, seen.Time);
        if (!seen.IsUp && seen.Time > now - boss.Stays)
            return new WorldBossSpawn(seen.Time > now ? WorldBossState.Exact : WorldBossState.Up, seen.Time);

        // Not there to see it since. The big ones are killed as soon as they're back, so their next times can be worked out: in
        // the recordings a round took the cycle and 16 s (11 h), 26 s (6 h) or 90 s (4 h), and after days the time was still
        // right to 2 minutes for the first two; for the third to 7 minutes for 3 rounds. Those with 3 h or less stand too long.
        var (stood, rounds) = boss.Cycle switch { 660 => (16_000L, int.MaxValue), 360 => (26_000, int.MaxValue), 240 => (90_000, 3), _ => (0, 0) };
        if (rounds == 0 || seen.Time == 0)
            return default;

        var cycle = boss.Cycle * Minute;
        var at = (seen.IsUp ? Math.Max(seen.Time + stood, readAt) : seen.Time + stood) + cycle;
        for (; at <= now - boss.Stays; at += cycle + stood)
            rounds--;
        return rounds > 0 && at < LastRestart(now) + 7 * Day ? new WorldBossSpawn(WorldBossState.About, at) : default;
    }

    // When an event opens, "up" while it's open to join. told: the newest invasion the game told of; siege: any artifact siege, 0
    // until the game told one: 21:00 is then the PC's own.
    public static WorldBossSpawn NextEvent(WorldBoss one, InvasionSeen? told, long siege, long now)
    {
        if (siege == 0)
            siege = new DateTimeOffset(DateTimeOffset.FromUnixTimeMilliseconds(now).LocalDateTime.Date.AddHours(21)).ToUnixTimeMilliseconds();
        var at = one.Comes?.Next(siege, now - one.Stays) ?? (told is not null && now < told.Start + one.Stays ? told.Start : 0);
        return at == 0 ? default : new WorldBossSpawn(at > now ? WorldBossState.Exact : WorldBossState.Up, at);
    }

    // seenAt: when the game last told it; 0 if it was up then and that's longer ago than it stays.
    private static WorldBossSpawn Next(WorldBossSchedule comes, long stays, WorldBossSeen seen, long seenAt, long siege, long now)
    {
        // Since when, as long as that's half an hour at most: the Abyss's bosses leave after that.
        if (seenAt != 0 && seen.IsUp)
            return new WorldBossSpawn(WorldBossState.Up, siege != 0 && comes.Next(siege, now - 35 * Minute) is var since && since <= now ? since : 0);

        // The time the game gives, if any (it did on one of the recorded days), is the boss's next one, also while it's up. They
        // were up within 3 s of their time, so one that isn't a moment later was killed.
        var at = seen.Time > now - stays ? seen.Time : siege != 0 ? comes.Next(siege, now - stays) : 0;
        if (at != 0 && at < seenAt - 5_000)
            at = siege != 0 ? comes.Next(siege, now) : 0;
        return at == 0 ? default : new WorldBossSpawn(at > now ? WorldBossState.Exact : WorldBossState.Up, at);
    }

    // The servers restart in the weekly maintenance, on Wednesdays from 06:30 UTC: every boss is up afterwards, whatever its time
    // was. 1 Jan 1970 was a Thursday.
    // ponytail: only that one; after a restart in between, the times are the old ones until you're on the map again.
    private static long LastRestart(long now)
    {
        const long first = 6 * Day + 390 * Minute;
        return first + (now - first) / (7 * Day) * (7 * Day);
    }
}
