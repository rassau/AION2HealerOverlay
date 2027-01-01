using System.Globalization;
using Avalonia;
using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.Tests.Capture;
using Cloris.Aion2Flow.Tests.Support;
using Cloris.Aion2Flow.ViewModels;

namespace Cloris.Aion2Flow.Tests.Services;

// When a world boss comes next (WorldBosses), and the rows of the frame "World bosses" and of its list in the settings
// (WorldBossesViewModel). What the game told is the process's (WorldBossTimes): apart from the classes that parse frames
// (CaptureStoresCollection).
[Collection(CaptureStoresCollection.Name)]
public sealed class WorldBossesTests
{
    private const int Gartua = 2400800, Lagta = 2400853, Danar = 2400017, Newbold = 2400424, Resana = 2400358;
    private const int Argo = 2600068, Kaira = 2600089, Nahma = 2600094, Tamasa = 2600096, Enraged = 2600479, Dramos = 2600520;
    private const long Second = 1_000, Minute = 60 * Second, Hour = 60 * Minute;

    // A boss is there once, by its place and by its code: 24 on each side's map, in the order of the places; the Abyss's. Each
    // comes back so long after it's killed or at fixed times. The three events last, on no map; only of an invasion nobody
    // knows when it comes. The home maps' have a spot on their map's picture, not on another's, and a teleport point, by the same
    // number in each language: the distance and direction of all its bosses lead back to the same spot on the picture, which is
    // 5,760 m of Altgard wide and 5,600 m of Verteron, with north on top.
    [Fact]
    public void Every_Boss_Has_Its_Place()
    {
        Assert.Equal(WorldBosses.All.Length, WorldBosses.All.Select(static boss => boss.Code).Distinct().Count());
        var places = WorldBosses.All.SelectMany(static boss => Enumerable.Range(boss.Place, boss.Places)).ToArray();
        int[] expected = [.. Enumerable.Range(111001, 24), .. Enumerable.Range(101001, 24), .. Enumerable.Range(2001, 8), .. Enumerable.Range(2201, 5), 1, 2, 3];
        Assert.Equal(expected, places);
        Assert.Equal([1110u, 1010u, 20u, 22u, 0u], WorldBosses.All.Select(static boss => boss.Map).Distinct());
        Assert.All(WorldBosses.All, static boss => Assert.Equal(boss == WorldBosses.Invasion ? 0 : 1, (boss.Cycle > 0 ? 1 : 0) + (boss.Comes is null ? 0 : 1)));
        Assert.All(WorldBosses.All, static boss => Assert.Equal(WorldBosses.Homes.Contains(boss.Map), WorldBosses.PlaceOf(boss) is not null));
        Assert.All(WorldBosses.All.Take(48), static boss =>
        {
            var place = WorldBosses.PlaceOf(boss)!;
            Assert.True(place is { X: > 0.02 and < 0.98, Y: > 0.02 and < 0.98, Away: > 0 and < 2_000, Bearing: >= 0 and < 360 }, $"{boss.Code}: {place}");
            Assert.All(WorldBosses.All.Take(48).Where(other => other != boss && other.Map == boss.Map).Select(WorldBosses.PlaceOf),
                other => Assert.True(Math.Abs(other!.X - place.X) + Math.Abs(other.Y - place.Y) > 0.01, $"{boss.Code} stands on another"));
            Assert.Equal(["de", "en", "ko"], place.Teleport.Keys.Order());
            Assert.Matches(@"^\d+\. \S", place.Teleport["en"]);
            Assert.Single(place.Teleport.Values.Select(static name => name[..name.IndexOf(' ')]).Distinct());
        });

        var shared = WorldBosses.All.Take(48).GroupBy(static boss => (boss.Map, WorldBosses.PlaceOf(boss)!.Teleport["en"]), static boss =>
        {
            var (place, across, way) = (WorldBosses.PlaceOf(boss)!, boss.Map == 1110 ? 5_760 : 5_600, double.DegreesToRadians(WorldBosses.PlaceOf(boss)!.Bearing));
            return new Point(place.X * across - place.Away * Math.Sin(way), place.Y * across + place.Away * Math.Cos(way));
        }).Where(static spots => spots.Count() > 1).ToArray();
        Assert.Equal(7, shared.Length);
        Assert.All(shared, static spots => Assert.All(spots, spot => Assert.True(Point.Distance(spot, spots.First()) < 15, $"{spots.Key}: {string.Join(", ", spots)}")));
    }

    // The user's own example (31 Dec 2026), Black Warrior Aed: 250 m to the north-east of the teleport point, in each language with its
    // own 16 directions.
    [Theory]
    [InlineData(LanguageService.English, "Teleport: 8. Neglected Crematorium (250\u00a0m\u00a0NE)")]
    [InlineData(LanguageService.German, "Teleport: 8. Vergessenes Krematorium (250\u00a0m\u00a0NO)")]
    [InlineData(LanguageService.Korean, "텔레포트: 8. 방치된 화장터 (250\u00a0m\u00a0북동)")]
    [InlineData(LanguageService.TraditionalChinese, "傳送點：8. Neglected Crematorium（250\u00a0m\u00a0東北）")]
    public void A_Teleport_Point_Tells_The_Way_To_Its_Boss(string to, string expected)
    {
        var language = new LanguageService();
        language.SetLanguage(to);
        using var localization = new LocalizationService(language);
        var bosses = new WorldBossesViewModel(new SettingsService(Path.Combine(Path.GetTempPath(), $"aion2flow-world-bosses-{Guid.NewGuid():N}", "settings.json")), new GameResourceService(language), localization);
        Assert.Equal(expected, bosses.TeleportOf(WorldBosses.All.Single(static boss => boss.Code == 2400074)));
        Assert.Equal(16, localization["WorldBosses_Directions"].Split(' ').Distinct().Count());
    }

    // The time the game told, to the second; there from then on for as long as such a boss stands. Then, not on its map: the big
    // ones' next time worked out, round by round, a 4-hour one's for three rounds, not a quicker one's; never past the weekly
    // restart, which also ends what was told before it.
    [Fact]
    public void A_Killed_Boss_Comes_Back_When_The_Game_Says()
    {
        var (told, comes) = (At(24, 10), At(24, 15));
        AssertNext(Gartua, Dead(comes), told + 3 * Second, WorldBossState.Exact, comes);
        AssertNext(Gartua, Dead(comes), comes - Second, WorldBossState.Exact, comes);
        AssertNext(Gartua, Dead(comes), comes + 2 * Minute - Second, WorldBossState.Up, comes);
        var next = comes + 16 * Second + 11 * Hour;
        AssertNext(Gartua, Dead(comes), comes + 2 * Minute, WorldBossState.About, next);
        AssertNext(Gartua, Dead(comes), next + 2 * Minute - Second, WorldBossState.About, next);
        AssertNext(Gartua, Dead(comes), next + 2 * Minute, WorldBossState.About, next + 16 * Second + 11 * Hour);

        next = comes + 90 * Second + 4 * Hour;
        AssertNext(Newbold, Dead(comes), comes + 5 * Minute, WorldBossState.About, next);
        var third = next + 2 * (90 * Second + 4 * Hour);
        AssertNext(Newbold, Dead(comes), third, WorldBossState.About, third);
        AssertNext(Newbold, Dead(comes), third + 5 * Minute, WorldBossState.Unknown, 0);
        AssertNext(Resana, Dead(comes), comes + 5 * Minute, WorldBossState.Unknown, 0);
        AssertNext(Gartua, null, told, WorldBossState.Unknown, 0);
        AssertNext(Gartua, new WorldBossReport(1110, told, [new WorldBossSeen(111001, false, comes)]), told, WorldBossState.Unknown, 0);

        // The next restart: Wednesday 30 Dec, 06:30 UTC.
        var late = new WorldBossReport(1110, At(29, 23), [new WorldBossSeen(Place(Gartua), false, At(30, 5))]);
        AssertNext(Gartua, late, At(30, 5), WorldBossState.Up, At(30, 5));
        AssertNext(Gartua, late, At(30, 5, 2), WorldBossState.Unknown, 0);
        AssertNext(Gartua, late with { Bosses = [new WorldBossSeen(Place(Gartua), false, At(30, 9))] }, At(30, 6, 30), WorldBossState.Unknown, 0);
        // Told as the servers went down: only while it's still told.
        late = new WorldBossReport(1110, At(30, 6, 30, 7), [new WorldBossSeen(Place(Gartua), false, At(30, 9))]);
        AssertNext(Gartua, late, At(30, 6, 30, 10), WorldBossState.Exact, At(30, 9));
        AssertNext(Gartua, late, At(30, 6, 31), WorldBossState.Unknown, 0);
        AssertNext(Gartua, late with { ReadAt = At(30, 7) }, At(30, 7, 1), WorldBossState.Exact, At(30, 9));

        WorldBossReport Dead(long at) => new(1110, told, [.. WorldBosses.All.Where(static boss => boss.Map == 1110).Select(boss => new WorldBossSeen(boss.Place, false, at))]);
    }

    // One that's up shows since when, while you're on its map or left a moment ago; without a time right after a restart. Not
    // there any more, its next time counts from when it was seen last.
    [Fact]
    public void A_Boss_That_Is_Up()
    {
        var (since, told) = (At(24, 10), At(24, 10, 0, 30));
        var report = new WorldBossReport(1110, told, [new WorldBossSeen(Place(Gartua), true, since), new WorldBossSeen(Place(Danar), true, 0)]);
        AssertNext(Gartua, report, told + 9 * Second, WorldBossState.Up, since);
        AssertNext(Gartua, report, told + 2 * Minute - Second, WorldBossState.Up, since);
        AssertNext(Gartua, report, told + 2 * Minute, WorldBossState.About, told + 11 * Hour);
        AssertNext(Danar, report, told, WorldBossState.Up, 0);
        AssertNext(Danar, report, told + 5 * Minute, WorldBossState.Unknown, 0);
    }

    // The Abyss's by the artifact siege, whichever the game told: Thursday's or Saturday's, here at 21:05 Central European
    // time, or America's, a day later by UTC. The Spirit King and Watcher Kaira come on the hour or half hour whatever the
    // siege's minutes are; the others a day or half an hour after it.
    [Theory]
    [InlineData(24, 20, 5, 9)]
    [InlineData(26, 20, 5, 9)]
    [InlineData(25, 5, 10, 18)]
    [InlineData(27, 5, 10, 18)]
    public void The_Abyss_Goes_By_The_Siege(int day, int hour, int minute, int half)
    {
        var siege = At(day, hour, minute);
        var thursday = day > 25 ? siege - 48 * Hour : siege;
        // Argo at 10:30 and 22:30 by the servers' clock, Kaira at 01:00, 04:00 and so on.
        AssertNext(Argo, null, At(24, half), WorldBossState.Exact, At(24, half, 30), siege);
        AssertNext(Argo, null, At(24, half, 34), WorldBossState.Up, At(24, half, 30), siege);
        AssertNext(Argo, null, At(24, half, 35), WorldBossState.Exact, At(24, half, 30) + 12 * Hour, siege);
        AssertNext(Kaira, null, At(24, half, 5), WorldBossState.Exact, At(24, half) + 3 * Hour, siege);
        AssertNext(Nahma, null, thursday - Hour, WorldBossState.Exact, thursday + 24 * Hour, siege);
        AssertNext(Nahma, null, thursday + 25 * Hour, WorldBossState.Exact, thursday + 72 * Hour, siege);
        AssertNext(Enraged, null, thursday + 73 * Hour, WorldBossState.Exact, thursday + 8 * 24 * Hour, siege);
        AssertNext(Tamasa, null, thursday - Hour, WorldBossState.Exact, thursday + Hour / 2, siege);
        AssertNext(Dramos, null, thursday + Hour, WorldBossState.Exact, thursday + 48 * Hour + Hour / 2, siege);
        // Two weeks later still.
        AssertNext(Dramos, null, thursday + 14 * 24 * Hour, WorldBossState.Exact, thursday + 14 * 24 * Hour + Hour / 2, siege);
        AssertNext(Nahma, null, thursday, WorldBossState.Unknown, 0);
    }

    // On its map the game says whether an Abyss boss is up: one of Nahma's three is enough; not up a moment after its time, it
    // was killed, and stays gone once you've left; one still up then stays for its 5 minutes. Up for more than half an hour,
    // since when isn't told (the Spirit King may stay for hours). A time the game tells is its next one, also while it's up, and
    // comes before the one by the siege.
    [Fact]
    public void In_The_Abyss_The_Game_Tells_Who_Is_Up()
    {
        var (siege, friday) = (At(24, 20, 5), At(25, 20, 5));
        AssertNext(Nahma, Told(friday + 3 * Second, 2005), friday + 4 * Second, WorldBossState.Up, friday, siege);
        AssertNext(Nahma, Told(friday + 3 * Second), friday + 4 * Second, WorldBossState.Up, friday, siege);
        AssertNext(Nahma, Told(friday + 6 * Second), friday + 7 * Second, WorldBossState.Exact, friday + 48 * Hour, siege);
        AssertNext(Nahma, Told(friday + Minute), friday + 2 * Minute, WorldBossState.Exact, friday + 48 * Hour, siege);
        AssertNext(Nahma, Told(friday + 6 * Minute, 2004), friday + 7 * Minute, WorldBossState.Up, friday, siege);
        AssertNext(Nahma, Told(friday + 6 * Minute, 2004), friday + 11 * Minute, WorldBossState.Exact, friday + 48 * Hour, siege);
        AssertNext(Argo, Told(At(24, 12), 2001), At(24, 12), WorldBossState.Up, 0, siege);
        AssertNext(Nahma, Told(friday, 2004), friday, WorldBossState.Up, 0);

        var moved = friday + 5 * Minute;
        var told = new WorldBossReport(20, friday - Hour, [new WorldBossSeen(2003, false, moved), new WorldBossSeen(2006, true, moved)]);
        AssertNext(Nahma, told, friday, WorldBossState.Exact, moved, siege);
        AssertNext(Nahma, told, friday, WorldBossState.Exact, moved);
        AssertNext(Tamasa, told, friday - Hour, WorldBossState.Up, 0);
        AssertNext(Tamasa, told, friday, WorldBossState.Exact, moved);

        static WorldBossReport Told(long at, params int[] up) => new(20, at, [.. Enumerable.Range(2001, 8).Select(place => new WorldBossSeen(place, up.Contains(place), 0))]);
    }

    // The Shugo Festival at every full hour; the Abyss Outland every half hour from 11:10 to 13:40 and from 20:10 to 23:40 by the
    // clock on which the siege is at 21:00 (here an hour ahead of UTC), whichever siege the game told, and by the PC's until it
    // told one. Each open to join for 3 minutes. An invasion has no time until the game says one opened; its row then has which
    // one it is, and its notice comes then.
    [Fact]
    public void The_Events_Open_At_Their_Times_And_An_Invasion_Once_The_Game_Says_So()
    {
        var ten = At(24, 10);
        AssertEvent(WorldBosses.Festival, null, ten - Second, WorldBossState.Exact, ten);
        AssertEvent(WorldBosses.Festival, null, ten, WorldBossState.Up, ten);
        AssertEvent(WorldBosses.Festival, null, ten + 3 * Minute - Second, WorldBossState.Up, ten);
        AssertEvent(WorldBosses.Festival, null, ten + 3 * Minute, WorldBossState.Exact, ten + Hour);
        AssertEvent(WorldBosses.Festival, null, ten - Second, WorldBossState.Exact, ten, siege: At(24, 20, 5));
        var open = new InvasionSeen(2, ten + Hour / 2 + Second);
        AssertEvent(WorldBosses.Invasion, null, ten, WorldBossState.Unknown, 0);
        AssertEvent(WorldBosses.Invasion, open, open.Start + 2 * Minute, WorldBossState.Up, open.Start);
        AssertEvent(WorldBosses.Invasion, open, open.Start + 3 * Minute, WorldBossState.Unknown, 0);
        long[] rounds = [.. Enumerable.Range(0, 6).Select(static i => At(25, 10, 10) + i * Hour / 2), .. Enumerable.Range(0, 8).Select(static i => At(25, 19, 10) + i * Hour / 2)];
        Assert.All((long[])[At(24, 20, 5), At(26, 20), At(17, 20, 10)], siege => Assert.Equal(rounds, Rounds(siege, At(24, 23))));
        AssertEvent(WorldBosses.Outland, null, rounds[^1] + 3 * Minute - Second, WorldBossState.Up, rounds[^1], At(24, 20, 5));
        AssertEvent(WorldBosses.Outland, null, rounds[^1] + 3 * Minute, WorldBossState.Exact, rounds[0] + 24 * Hour, At(24, 20, 5));
        Assert.Equal(["11:10", "11:40", "12:10", "12:40", "13:10", "13:40", "20:10", "20:40", "21:10", "21:40", "22:10", "22:40", "23:10", "23:40"],
            Rounds(0, At(24, 10)).Select(static at => $"{DateTimeOffset.FromUnixTimeMilliseconds(at).LocalDateTime:HH:mm}").Order());

        var folder = Path.Combine(Path.GetTempPath(), $"aion2flow-world-bosses-{Guid.NewGuid():N}");
        try
        {
            WorldBossTimes.Clear();
            var language = new LanguageService();
            using var localization = new LocalizationService(language);
            var resources = new GameResourceService(language);
            var bosses = new WorldBossesViewModel(new SettingsService(Path.Combine(folder, "settings.json")), resources, localization);
            WorldBossTimes.Observe(0x05, 0xe3, WorldBossTimesTests.Siege(2001, At(24, 20)), ten);
            var events = bosses.Regions[^1];
            var (festival, invasion, outland) = (events.Rows[0], events.Rows[1], events.Rows[2]);
            Assert.Equal((localization["WorldBosses_Events"], 3, resources.ResolveMapName(190)), (events.Name, events.Rows.Count, outland.Name));
            Assert.Equal(3, events.Rows.Select(static row => row.Tip).Distinct().Count());
            festival.Notify = invasion.Notify = true;
            bosses.Step(ten + 26 * Minute);
            Assert.Equal((false, "–", "–", localization["WorldBosses_Invasion"]), (bosses.Show(5).First, invasion.Time, invasion.Left, invasion.Name));
            Assert.Empty(bosses.Shown);
            Assert.Equal((At(24, 10, 40), "14m 00s"), (outland.Spawn.At, outland.Left));
            WorldBossTimes.Observe(0x01, 0x60, WorldBossTimesTests.Event(220201, state: 1, open.Start), open.Start);
            bosses.Step(open.Start + Minute);
            Assert.Equal((true, "2m 00s", string.Format(localization["WorldBosses_InvasionOpen"], localization["WorldBosses_Invasion2"])), (bosses.Show(5).First, invasion.Left, invasion.Name));
            Assert.Equal([invasion], bosses.Shown);
            bosses.Step(open.Start + 3 * Minute);
            Assert.Equal((false, localization["WorldBosses_Invasion"], "–"), (bosses.Show(5).First, invasion.Name, invasion.Time));
            Assert.Empty(bosses.Shown);
            bosses.Step(ten + 55 * Minute);
            Assert.Equal((true, "5m 00s"), (bosses.Show(5).First, festival.Left));
            bosses.Step(ten + 61 * Minute);
            Assert.Equal((false, "2m 00s", true), (bosses.Show(5).First, festival.Left, festival.IsDue));
        }
        finally
        {
            WorldBossTimes.Clear();
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }

        static void AssertEvent(WorldBoss one, InvasionSeen? told, long now, WorldBossState state, long at, long siege = 0) =>
            Assert.Equal(new WorldBossSpawn(state, at), WorldBosses.NextEvent(one, told, siege, now));

        // The Outland's rounds of a day.
        static List<long> Rounds(long siege, long from)
        {
            var rounds = new List<long>();
            for (var now = from; WorldBosses.NextEvent(WorldBosses.Outland, null, siege, now).At is var at && at < from + 24 * Hour; now = at + 3 * Minute)
                rounds.Add(at);
            return rounds;
        }
    }

    // The rows: by map, both sides' until the game told one of them; a boss's time by the PC's clock and how long until then;
    // what the game told is kept for the next start, written only when a boss was killed or came back. The two ticks are kept
    // as they're set. A ticked boss is in the frame from so many minutes before it comes, its sound once each time, whatever
    // else changes; one that always shows all the time, the next to come on top, one nobody knows of last.
    [Fact]
    public void The_Rows_Tell_When_They_Come_And_Give_Notice_Once()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"aion2flow-world-bosses-{Guid.NewGuid():N}");
        try
        {
            WorldBossTimes.Clear();
            var path = Path.Combine(folder, "settings.json");
            var settings = new SettingsService(path);
            var language = new LanguageService();
            language.SetLanguage(CultureInfo.CurrentCulture.Name == LanguageService.German ? LanguageService.English : LanguageService.German);
            using var localization = new LocalizationService(language);
            var resources = new GameResourceService(language);
            var bosses = new WorldBossesViewModel(settings, resources, localization);
            Assert.Equal([24, 24, 6, 4, 3], bosses.Regions.Select(static region => region.Rows.Count));
            Assert.Equal([1110u, 1010u, 20u, 22u, 0u], bosses.Regions.Select(static region => region.Rows[0].Boss.Map));
            Assert.All(bosses.Regions.Take(4), region => Assert.Equal(resources.ResolveMapName(region.Rows[0].Boss.Map), region.Name));
            Assert.Equal(resources.ResolveNpcName(Gartua), Row(Gartua).Name);
            Assert.Equal(("–", "–", localization["WorldBosses_UnknownAbyss"]), (Row(Nahma).Time, Row(Nahma).Left, Row(Nahma).Tip.Split(Environment.NewLine)[^1]));

            // In Altgard: Gartua in 6 minutes, Lagta in 8, the rest in 11 hours but Danar, who's up.
            var now = At(24, 10);
            var told = Tell(now);
            bosses.Step(now);
            Assert.Equal([24, 6, 4, 3], bosses.Regions.Select(static region => region.Rows.Count));
            Assert.Equal((Clock(now + 6 * Minute), "6m 00s", false), (Row(Gartua).Time, Row(Gartua).Left, Row(Gartua).IsUp));
            Assert.Equal((Clock(now - Minute), localization["WorldBosses_Up"], true), (Row(Danar).Time, Row(Danar).Left, Row(Danar).IsUp));
            var teleport = WorldBosses.PlaceOf(Row(Newbold).Boss)!;
            Assert.Equal(("11h", string.Join(Environment.NewLine, string.Format(localization["WorldBosses_Cycle"], "4h"),
                string.Format(localization["WorldBosses_Teleport"], teleport.Teleport[language.CurrentLanguage[..2]], Math.Round(teleport.Away / 10d) * 10,
                localization["WorldBosses_Directions"].Split(' ')[1]))), (Row(Newbold).Left, Row(Newbold).Tip));
            Assert.False(bosses.Show(5).First);
            Assert.Empty(bosses.Shown);

            var steps = 0;
            bosses.Stepped += () => steps++;
            Row(Gartua).Notify = Row(Lagta).Always = Row(Nahma).Always = true;
            Assert.Equal((3, true, false), (steps, Row(Gartua).Notify, Row(Gartua).Always));
            Row(Gartua).Notify = true;
            Assert.Equal(3, steps);
            Assert.False(bosses.Show(5).First);
            Assert.Equal([Lagta, Nahma], bosses.Shown.Select(static row => row.Boss.Code));
            // Tried out with more minutes: heard, and again once it's due by the 5.
            Assert.Equal((true, false, false), (bosses.Show(10).First, bosses.Show(10).First, bosses.Show(4).First));

            // From 5 minutes before: in the frame, the sound once.
            bosses.Step(now + Minute);
            Assert.True(bosses.Show(5).First);
            Assert.Equal([Gartua, Lagta, Nahma], bosses.Shown.Select(static row => row.Boss.Code));
            Assert.Equal((true, false), (Row(Gartua).IsDue, Row(Lagta).IsDue));
            bosses.Step(now + 2 * Minute);
            Assert.Equal((false, "4m 00s"), (bosses.Show(5).First, Row(Gartua).Left));
            bosses.Step(now + 6 * Minute);
            Assert.Equal((false, true, true), (bosses.Show(5).First, Row(Gartua).IsUp, Row(Gartua).IsDue));
            Assert.Equal([Gartua, Lagta, Nahma], bosses.Shown.Select(static row => row.Boss.Code));

            // Away from its map its next time is worked out; a new notice, before that.
            bosses.Step(now + 8 * Minute);
            Assert.Equal((false, "≈" + Clock(now + 6 * Minute + 16 * Second + 11 * Hour), "10h 58m"), (bosses.Show(5).First, Row(Gartua).Time, Row(Gartua).Left));
            Assert.Contains(localization["WorldBosses_About"], Row(Gartua).Tip);
            Assert.False(Row(Gartua).IsDue);
            bosses.Step(now + 11 * Hour + 4 * Minute);
            Assert.Equal((true, "2m"), (bosses.Show(5).First, Row(Gartua).Left));
            // The game's own time, two minutes later than that, is no news.
            WorldBossTimes.Observe(0x01, 0x91, WorldBossTimesTests.List(1110, [.. Enumerable.Range(1, 24).Select(place => (false, now + 11 * Hour + 8 * Minute))]), now + 11 * Hour + 5 * Minute);
            bosses.Step(now + 11 * Hour + 5 * Minute);
            Assert.Equal((false, true, "3m 00s"), (bosses.Show(5).First, Row(Gartua).IsDue, Row(Gartua).Left));

            // The next start has it all, and a boss ticked off is out of the frame.
            var again = new WorldBossesViewModel(new SettingsService(path), resources, localization);
            WorldBossTimes.Clear();
            again.Step(now + 11 * Hour + 6 * Minute);
            var row = again.Regions[0].Rows.Single(static row => row.Boss.Code == Gartua);
            Assert.Equal((true, false, "2m 00s"), (row.Notify, row.Always, row.Left));
            Assert.True(again.Show(5).First);
            row.Notify = false;
            again.Show(5);
            Assert.Equal([Lagta, Nahma], again.Shown.Select(static row => row.Boss.Code));

            // Only a change is written: not the same list 3 s later.
            WorldBossTimes.Observe(0x01, 0x91, told, now);
            bosses.Step(now);
            var before = settings.Current.WorldBossReports;
            WorldBossTimes.Observe(0x01, 0x91, told, now + 3 * Second);
            bosses.Step(now + 3 * Second);
            Assert.Same(before, settings.Current.WorldBossReports);
            Assert.Single(before);

            // The siege told once, the Abyss's times stand.
            WorldBossTimes.Observe(0x05, 0xe3, WorldBossTimesTests.Siege(1001, At(24, 20, 5)), now);
            bosses.Step(now + 4 * Second);
            Assert.Equal((At(24, 20, 5), 0L), (settings.Current.LowerAbyssSiege, settings.Current.MiddleAbyssSiege));
            Assert.Equal((At(25, 20, 5), Clock(At(25, 20, 5)), localization["WorldBosses_Scheduled"]), (Row(Nahma).Spawn.At, Row(Nahma).Time, Row(Nahma).Tip));
            Assert.Equal(WorldBossState.Unknown, Row(Enraged).Spawn.State);

            WorldBossRow Row(int code) => bosses.Regions.SelectMany(static region => region.Rows).Single(row => row.Boss.Code == code);

            // By the PC's clock, wherever that is; on another day with its name in the overlay's language.
            string Clock(long at) => Local(at).ToString(Local(at).Date == Local(now).Date ? "HH:mm" : "ddd HH:mm", language.CurrentCulture);
        }
        finally
        {
            WorldBossTimes.Clear();
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }

        static DateTime Local(long at) => DateTimeOffset.FromUnixTimeMilliseconds(at).LocalDateTime;
    }

    // The frame's map: the bosses of the home map the game told of, by their time. The next to come is marked, of those with a tick,
    // whichever, or of all while none has one; one without a tick is only faint, one that's up green, and one with a tick has its
    // time beside it, to the second only for the next. Below it that one's name and teleport point. The second reminder has minutes
    // of its own, once each time as the first; the longer of the two decides from when on a boss is in the frame.
    [Fact]
    public void The_Map_Marks_The_Next_One_And_A_Second_Reminder_Follows()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"aion2flow-world-bosses-{Guid.NewGuid():N}");
        try
        {
            WorldBossTimes.Clear();
            var language = new LanguageService();
            using var localization = new LocalizationService(language);
            var resources = new GameResourceService(language);
            var bosses = new WorldBossesViewModel(new SettingsService(Path.Combine(folder, "settings.json")), resources, localization);
            var now = At(24, 10);
            bosses.Step(now);
            Assert.Equal((false, false), bosses.Show(5, 1));
            Assert.Equal((0u, 0, string.Empty), (bosses.Home, bosses.Spots.Count, bosses.Route));

            Tell(now);
            bosses.Step(now);
            bosses.Show(5, 1);
            Assert.Equal((1110u, 24), (bosses.Home, bosses.Spots.Count));
            AssertMarked(Gartua, (WorldBossMark.Next, "6m 00s"));

            // Lagta is the next of those with a tick, Danar is up.
            Row(Lagta).Always = Row(Danar).Notify = Row(Newbold).Notify = true;
            Assert.Equal((true, true), bosses.Show(5, 1));
            AssertMarked(Lagta, (WorldBossMark.Up, localization["WorldBosses_Up"]), (WorldBossMark.Next, "8m 00s"), (WorldBossMark.Ticked, "11h"));
            Row(Danar).Notify = Row(Newbold).Notify = false;
            Row(Gartua).Notify = true;
            Assert.Equal((false, false), bosses.Show(5, 1));
            AssertMarked(Gartua, (WorldBossMark.Next, "6m 00s"), (WorldBossMark.Ticked, "8m"));

            // The first reminder 5 minutes before, the second 1 minute before.
            Assert.Equal([(true, false), (false, false), (false, false), (false, false), (false, true), (false, false), (false, false)],
                Enumerable.Range(1, 7).Select(minute => Heard(minute, first: 5, second: 1)));
            AssertMarked(Lagta, (WorldBossMark.Up, localization["WorldBosses_Up"]), (WorldBossMark.Next, "1m 00s"));

            // Anew with the second one first: it's in the frame from then on; and with none.
            Row(Gartua).Notify = false;
            Row(Lagta).Notify = true;
            WorldBossTimes.Observe(0x01, 0x91, WorldBossTimesTests.List(1110, [.. Enumerable.Range(1, 24).Select(_ => (false, now + 20 * Minute))]), now + 8 * Minute);
            Assert.Equal([(false, false), (false, true), (false, false), (true, false)], ((int[])[9, 10, 11, 15]).Select(minute => Heard(minute, first: 5, second: 10)));
            Assert.True(Row(Lagta).IsDue);
            WorldBossTimes.Observe(0x01, 0x91, WorldBossTimesTests.List(1110, [.. Enumerable.Range(1, 24).Select(_ => (false, now + 60 * Minute))]), now + 21 * Minute);
            Assert.Equal([(false, false), (true, false), (false, false)], ((int[])[50, 55, 59]).Select(minute => Heard(minute, first: 5, second: 0)));

            (bool, bool) Heard(int minute, int first, int second)
            {
                bosses.Step(now + minute * Minute);
                return bosses.Show(first, second);
            }

            WorldBossRow Row(int code) => bosses.Regions[0].Rows.Single(row => row.Boss.Code == code);

            // The marked spots by their time; the next one's hover text and what's below the map.
            void AssertMarked(int next, params (WorldBossMark Mark, string Left)[] marked)
            {
                Assert.Equal(marked, bosses.Spots.Where(static spot => spot.Mark != WorldBossMark.Plain).Select(static spot => (spot.Mark, spot.Left)));
                Assert.All(bosses.Spots, static spot => Assert.True(spot.Mark != WorldBossMark.Plain || spot.Left.Length == 0));
                var (place, row, spot) = (WorldBosses.PlaceOf(Row(next).Boss)!, Row(next), bosses.Spots.Single(static spot => spot.Mark == WorldBossMark.Next));
                var teleport = bosses.TeleportOf(row.Boss)!;
                Assert.Contains(place.Teleport.GetValueOrDefault(resources.CurrentLanguage[..2]) ?? place.Teleport["en"], teleport);
                Assert.Equal((place.X, place.Y), (spot.X, spot.Y));
                Assert.Equal([row.Name, $"{row.Time}   {row.Left}", teleport], spot.Tip.Split(Environment.NewLine));
                Assert.Equal([string.Format(localization["WorldBosses_Next"], row.Name), teleport], bosses.Route.Split(Environment.NewLine));
            }
        }
        finally
        {
            WorldBossTimes.Clear();
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    // The next three (build 162, the user's wish, 31 Dec 2026): the first three to come on the home map are in the frame, with a tick or
    // without, their number before their name; on the map each has a ring and its number before the time, in gold with a tick and in white
    // without, and one that's up is green, with a tick or without. The frame has every boss with a tick in gold, also one that's not
    // of the three. Below the map stand the three teleport points. Only a tick for a notice brings a sound. Without it all's as before.
    [Fact]
    public void The_Next_Three_Have_Their_Numbers()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"aion2flow-world-bosses-{Guid.NewGuid():N}");
        try
        {
            WorldBossTimes.Clear();
            var language = new LanguageService();
            using var localization = new LocalizationService(language);
            var bosses = new WorldBossesViewModel(new SettingsService(Path.Combine(folder, "settings.json")), new GameResourceService(language), localization);
            var now = At(24, 10);
            Assert.Equal((false, false), bosses.Show(5, 1, three: true));
            Assert.Equal((0, 0, string.Empty), (bosses.Shown.Count, bosses.Spots.Count, bosses.Route));

            Tell(now);
            bosses.Step(now);
            var up = localization["WorldBosses_Up"];
            WorldBossRow[] next = [Row(Gartua), Row(Lagta), bosses.Regions[0].Rows.First(static row => row.Boss.Code is not (Gartua or Lagta or Danar))];
            var other = bosses.Regions[0].Rows.Last(static row => row.Boss.Code is not Danar);
            Assert.Equal((false, false), bosses.Show(10, 1, three: true));
            AssertShown([(next[0], false), (next[1], false), (next[2], false)], (WorldBossMark.Up, false, up), (WorldBossMark.Next, false, "1. 6m"), (WorldBossMark.Next, false, "2. 8m"),
                (WorldBossMark.Next, false, "3. 11h"));

            Row(Lagta).Notify = other.Always = true;
            Assert.Equal((false, false), bosses.Show(5, 1, three: true));
            AssertShown([(next[0], false), (next[1], true), (next[2], false), (other, true)], (WorldBossMark.Up, false, up), (WorldBossMark.Next, false, "1. 6m"), (WorldBossMark.Next, true, "2. 8m"),
                (WorldBossMark.Next, false, "3. 11h"), (WorldBossMark.Ticked, true, "11h"));
            Assert.Equal((true, false), bosses.Show(10, 1, three: true));

            // Gartua is up now: the next one moves up, and the one after the third comes in.
            bosses.Step(now + 7 * Minute);
            bosses.Show(5, 1, three: true);
            Assert.Equal((0, 1, 2), (Row(Gartua).Number, Row(Lagta).Number, next[2].Number));
            Assert.Equal(3, bosses.Regions[0].Rows.Max(static row => row.Number));

            Assert.Equal((false, false), bosses.Show(0));
            Assert.Equal([(other.Name, false)], bosses.Shown.Select(static row => (row.Line, row.IsGold)));
            Assert.All(bosses.Regions[0].Rows, static row => Assert.Equal((0, row.Name), (row.Number, row.Line)));

            WorldBossRow Row(int code) => bosses.Regions[0].Rows.Single(row => row.Boss.Code == code);

            void AssertShown((WorldBossRow Row, bool Gold)[] rows, params (WorldBossMark Mark, bool Gold, string Left)[] marked)
            {
                Assert.Equal(rows.Select((row, n) => (n < 3 ? $"{n + 1}. {row.Row.Name}" : row.Row.Name, row.Gold)), bosses.Shown.Select(static row => (row.Line, row.IsGold)));
                Assert.Equal(marked, bosses.Spots.Where(static spot => spot.Mark != WorldBossMark.Plain).Select(static spot => (spot.Mark, spot.Gold, spot.Left)));
                Assert.Equal(next.Select((row, n) => $"{n + 1}. {bosses.TeleportOf(row.Boss)}"), bosses.Route.Split(Environment.NewLine));
            }
        }
        finally
        {
            WorldBossTimes.Clear();
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    // In Altgard: Gartua in 6 minutes, Lagta in 8, the rest in 11 hours but Danar, who's up.
    private static byte[] Tell(long now)
    {
        var list = WorldBossTimesTests.List(1110, [.. WorldBosses.All.Take(24).Select(boss => boss.Code switch
        {
            Danar => (true, now - Minute),
            Gartua => (false, now + 6 * Minute),
            Lagta => (false, now + 8 * Minute),
            _ => (false, now + 11 * Hour)
        })]);
        WorldBossTimes.Observe(0x01, 0x91, list, now);
        return list;
    }

    private static void AssertNext(int code, WorldBossReport? report, long now, WorldBossState state, long at, long siege = 0) =>
        Assert.Equal(new WorldBossSpawn(state, at), WorldBosses.Next(WorldBosses.All.Single(boss => boss.Code == code), report, siege, now));

    private static int Place(int code) => WorldBosses.All.Single(boss => boss.Code == code).Place;

    // December 2026, UTC; the 24th is a Thursday, the 30th a Wednesday.
    private static long At(int day, int hour, int minute = 0, int second = 0) => new DateTimeOffset(2026, 12, day, hour, minute, second, TimeSpan.Zero).ToUnixTimeMilliseconds();
}
