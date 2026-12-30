using System.Text;
using Avalonia.Media;
using Cloris.Aion2Flow.SceneRuntime;
using Cloris.Aion2Flow.SceneRuntime.Combat;
using Cloris.Aion2Flow.SceneRuntime.Identity;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.SceneRuntime.Observation;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.ViewModels;
using Overlay = Cloris.Aion2Flow.Tests.Services.MeterShownTests.Overlay;

namespace Cloris.Aion2Flow.Tests.Services;

// A boss's review (BossReviewViewModel, builds 157 and 158): the table of who took how much from which attack and died to it,
// with each player's DPS and time alive. Its numbers: BossReviewTests; its frame: DetailsPopOutWindowTests.
public sealed class BossReviewTableTests : IDisposable
{
    private const int Abcd = 100, Efgh = 101, Ijkl = 102, Mnop = 103, Boss = 300, Mob = 310, Helper = 320;
    private const int BossCode = 2_301_038, HelperCode = 2_100_002;
    // Two versions of a stomp with one name, and swings without one.
    private const int Stomp = 1_990_002, HardStomp = 1_990_012, Swing = 1_990_001, OtherSwing = 1_990_003, HelpersSwing = 1_990_006;
    private static readonly DateTimeOffset Started = new(2026, 12, 29, 20, 0, 0, TimeSpan.Zero);

    private readonly Overlay _overlay = new();
    private readonly LocalizationService _localization;
    private readonly GameResourceService _resources;
    private readonly BossMechanics _mechanics;
    // How often a pull's events were read.
    private int _read;

    public BossReviewTableTests()
    {
        var language = new LanguageService();
        language.SetLanguage(LanguageService.English);
        (_localization, _resources) = (new LocalizationService(language), new GameResourceService(language));
        _mechanics = new BossMechanics(new MemoryStream(Encoding.UTF8.GetBytes("""
            {"mechanics":[{"opens":[1990002],"show":true,"name":{"en":"Stomp: jump twice"}},{"opens":[1990012],"show":true,"name":{"en":"Stomp: jump twice"}}],"fights":[]}
            """)), _resources, new SettingsService(_overlay.SettingsPath));
    }

    public void Dispose()
    {
        _resources.Dispose();
        _overlay.Dispose();
    }

    // The attacks down, what killed first, then by damage, those of one name in one row (two versions of the stomp), an
    // unnamed one by its number, with its caster's name if that isn't the boss; the players across, your group before the
    // stranger, who died most first. On top their DPS, DPS alive and time alive (a pull of 6 s: Efgh, who did nothing yet, was
    // down from its 2nd second on) and all attacks; that and the sums in front add up. With the scope Party the stranger and
    // his numbers are gone.
    [Fact]
    public void Attacks_Go_Down_And_Players_Across_The_Worst_First()
    {
        var entry = Scene("Abcd", "Efgh", sink =>
        {
            Hit(sink, 1, Abcd, Boss, 1_000);
            Hit(sink, 2, Boss, Abcd, 1_000, Swing);
            Hit(sink, 3, Boss, Efgh, 6_400, Stomp);
            Hp(sink, 3, Efgh, 0);
            Hit(sink, 4, Boss, Ijkl, 9_000, HelpersSwing + 1);
            Hit(sink, 5, Helper, Abcd, 1_600, HelpersSwing);
            Hit(sink, 6, Boss, Abcd, 100, HardStomp);
            Hit(sink, 7, Abcd, Boss, 1_000);
            Hit(sink, 7, Ijkl, Boss, 1_000);
        });
        var review = Review(allPulls: false, entry);

        Assert.Equal(["Sum", .. Ids(Efgh, Abcd, Ijkl)], review.Columns.Select(Head));
        Assert.Equal([
            "Stomp: jump twice | 6.5k (1) | 6.4k (1) | 100 | ",
            "Attack 1990007 | 9k | | | 9k",
            $"Attack 1990006 ({_resources.ResolveNpcName(HelperCode)}) | 1.6k | | 1.6k | ",
            "Attack 1990001 | 1k | | 1k | "], review.Rows.Select(Text));
        Assert.Equal([
            "DPS | 500 | 0 | 333 | 167",
            "DPS alive | 500 | 0 | 333 | 167",
            "Time alive | | 2 s (33%) | 6 s (100%) | 6 s (100%)",
            "All attacks | 18.1k (1) | 6.4k (1) | 2.7k | 9k"], review.Top.Select(Text));
        Assert.False(review.IsNobodyHit);
        Assert.Equal($"Boss #1 ({_resources.ResolveNpcName(BossCode)})", review.FrameTitle);
        Assert.Null(review.PlayersShown);

        // The hover texts: the numbers in full, and whose attack it is.
        Assert.Equal($"Stomp: jump twice\n{6_400:N0} damage · hits: 1 · hardest: {6_400:N0}\nDeaths: 1", review.Rows[0].Cells[1].Tip);
        Assert.Equal($"Stomp: jump twice\nFrom: {_resources.ResolveNpcName(BossCode)}", ((BossReviewLabel)review.Rows[0].Head!).Tip);
        Assert.Null(review.Rows[0].Cells[3].Tip);
        Assert.Equal(_localization["ColumnHeader_DpsAliveTip"], ((BossReviewLabel)review.Top[1].Head!).Tip);

        // A name of the player's own is there at once, until the review is closed.
        _mechanics.Rename([Stomp], "Hop: now");
        Assert.Equal(["Hop: now | 6.4k (1) | 6.4k (1) | | ", "Stomp: jump twice | 100 | | 100 | "], review.Rows.Select(Text).Where(static row => row.Contains(':')));
        review.Dispose();
        _mechanics.Rename([Stomp], "Hop: later");
        Assert.StartsWith("Hop: now", Text(review.Rows[0]));

        review.Show([(entry, 0)], CombatantStatisticsScope.Party, force: false);
        Assert.Equal(["Sum", .. Ids(Efgh, Abcd)], review.Columns.Select(Head));
        Assert.Equal(["DPS | 333 | 0 | 333", "All attacks | 9.1k (1) | 6.4k (1) | 2.7k"], [Text(review.Top[0]), Text(review.Top[3])]);
    }

    // "Switch sides" turns the table: the players down the side below all of them together, their values and the attacks across,
    // every cell the same; again, and it's as it was. The next review opens as the last one was set.
    [Fact]
    public void Switching_The_Sides_Turns_The_Table()
    {
        var entry = Table();
        var review = Review(allPulls: false, entry);
        var (heads, rows) = Whole(review);
        var built = 0;
        review.Built += () => built++;

        review.SwitchSidesCommand.Execute(null);
        var (turnedHeads, turnedRows) = Whole(review);
        Assert.Equal((1, 1, 3), (built, review.Top.Count, review.Rows.Count));
        Assert.Equal(["DPS", "DPS alive", "Time alive", "All attacks", "No hit seen", "Attack 1990001", "Stomp: jump twice", "Attack 1990003"], turnedHeads);
        Assert.Equal(["Sum", .. Ids(Efgh, Abcd, Ijkl)], turnedRows.Select(static row => row.Head));
        Assert.Equal(rows.Select(static row => row.Head), turnedHeads);
        Assert.Equal(heads, turnedRows.Select(static row => row.Head));
        for (var row = 0; row < rows.Count; row++)
            Assert.Equal(rows[row].Cells, turnedRows.Select(turned => turned.Cells[row]));

        Assert.Equal("Sum", Head(Review(allPulls: false, entry).Top.Single().Head!));
        Assert.True(new SettingsService(_overlay.SettingsPath).Current.BossReviewPlayersDown);
        review.SwitchSidesCommand.Execute(null);
        Assert.Equal(heads, Whole(review).Heads);
        Assert.Equal(rows.SelectMany(static row => row.Cells), Whole(review).Rows.SelectMany(static row => row.Cells));
    }

    // The colours, by the deaths at first, then by the damage. Max per player: the redder, the closer to that player's highest
    // value, nothing where there's none. The maps: green for the lowest number, yellow halfway, red for the highest, of each
    // player, of each attack or of all; of equal ones 0 is green and any other red. A cell without that number has no colour:
    // the attack never hit the player, or (by damage) its hit wasn't seen. Nor have the sums and the players' own values. The
    // next review opens with the same choice.
    [Theory]
    [InlineData(BossReviewColours.MaxPerPlayer, false, "t-R", "R--", "-R-", "---")]
    [InlineData(BossReviewColours.MapPerPlayer, false, "Y-R", "R-G", "-R-", "GG-")]
    [InlineData(BossReviewColours.MapPerAttack, false, "G-R", "R-G", "-R-", "GG-")]
    [InlineData(BossReviewColours.MapOverAll, false, "Y-R", "R-G", "-Y-", "GG-")]
    [InlineData(BossReviewColours.MaxPerPlayer, true, "---", "R-R", "-t-", "tR-")]
    [InlineData(BossReviewColours.MapPerPlayer, true, "---", "R-R", "-G-", "GR-")]
    [InlineData(BossReviewColours.MapPerAttack, true, "---", "R-G", "-R-", "GR-")]
    [InlineData(BossReviewColours.MapOverAll, true, "---", "R-G", "-g-", "rR-")]
    public void Cells_Are_Coloured_As_Chosen(BossReviewColours colours, bool byDamage, params string[] expected)
    {
        // Each a row (no hit seen, a swing, the stomp and another swing) of Efgh, Abcd and Ijkl.
        var entry = Table();
        var review = Review(allPulls: false, entry);
        Assert.Equal((false, 0, false), (review.PlayersDown, review.ColourIndex, review.ByDamage));
        (review.ColourIndex, review.ByDamage) = ((int)colours, byDamage);
        var saved = new SettingsService(_overlay.SettingsPath).Current;
        Assert.Equal((false, colours, byDamage), (saved.BossReviewPlayersDown, saved.BossReviewColours, saved.BossReviewByDamage));

        foreach (var shown in (BossReviewViewModel[])[review, Review(allPulls: false, entry)])
        {
            Assert.Equal((colours, byDamage, colours != BossReviewColours.MaxPerPlayer), ((BossReviewColours)shown.ColourIndex, shown.ByDamage, shown.IsMap));
            Assert.Equal(["No hit seen | – (3) | – (1) | | – (2)", "Attack 1990001 | 5k (2) | 4k (2) | | 1k", "Stomp: jump twice | 2k (1) | | 2k (1) | ", "Attack 1990003 | 7k | 3k | 4k | "], shown.Rows.Select(Text));
            Assert.Equal(expected, shown.Rows.Select(static row => string.Concat(row.Cells.Skip(1).Select(static cell => Colour(cell.Colour)))));
            Assert.All(shown.Top.SelectMany(static row => row.Cells).Concat(shown.Rows.Select(static row => row.Cells[0])), static cell => Assert.Null(cell.Colour));
        }
    }

    // All of a boss's pulls add up, those of the run's other entries too, where the same players go by other numbers, and a
    // member from another server by either; a player's DPS and time alive are over the pulls they were in, all players' DPS
    // over all of them. A pull worked out once stays as it is, and only the cells that change are made anew.
    [Fact]
    public void All_Pulls_Add_Up_By_The_Players_Names()
    {
        void Pull(IRuntimeObservationSink sink, long stomp)
        {
            Hit(sink, 1, Abcd, Boss, 1_000);
            Hit(sink, 2, Boss, Efgh, stomp, Stomp);
            Hp(sink, 2, Efgh, 0);
            Hit(sink, 3, Boss, Abcd, 500, Swing);
        }

        var first = Scene("Abcd", "Efgh", sink => Pull(sink, 4_000)) with { MapInstanceId = 37_456 };
        var second = Scene("Efgh", "Abcd", sink => sink.AppendNickname(Source(0.7), Efgh, "Abcd", originServerId: 2), sink => Pull(sink, 5_000));
        var review = Review(allPulls: true, first, second);

        Assert.Equal($"{_resources.ResolveNpcName(BossCode)} · all pulls (2)", review.FrameTitle);
        // Efgh died in the first, Abcd (there on 101) in the second.
        Assert.Equal(["Stomp: jump twice | 9k (2) | 5k (1) | 4k (1)", "Attack 1990001 | 1k | 500 | 500"], review.Rows.Select(Text));
        // Two pulls of 2 s, in which each dealt 1,000 once and was down for the last second of one.
        Assert.Equal(["DPS | 500 | 250 | 250", "DPS alive | 667 | 333 | 333", "Time alive | | 3 s (75%) | 3 s (75%)", "All attacks | 10k (2) | 5.5k (1) | 4.5k (1)"], review.Top.Select(Text));
        Assert.EndsWith($"\n{_localization["BossReview_PullsTip"]}", ((BossReviewLabel)review.Top[2].Head!).Tip);

        var changed = new List<string>();
        foreach (var row in review.Top.Concat(review.Rows))
            row.Cells.CollectionChanged += (_, e) => changed.Add($"{Head(row.Head!)} {e.NewStartingIndex}");
        review.Rows.CollectionChanged += (_, _) => changed.Add("rows");
        review.Columns.CollectionChanged += (_, _) => changed.Add("columns");
        review.Show([(first, 0), (second, 0)], CombatantStatisticsScope.All, force: false);
        review.Show([(first, 0), (second, 0)], CombatantStatisticsScope.All, force: true);
        Assert.Equal((0, 2), (changed.Count, _read));

        // Abcd alone in another one, for a second.
        var third = Scene("Abcd", "Efgh", sink => Hit(sink, 1, Abcd, Boss, 1_000), sink => Hit(sink, 2, Boss, Abcd, 5_500, Swing));
        review.Show([(first, 0), (second, 0), (third, 0)], CombatantStatisticsScope.All, force: false);
        Assert.Equal(["DPS | 600 | 400 | 250", "DPS alive | 767 | 500 | 333", "Time alive | | 4 s (80%) | 3 s (75%)", "All attacks | 15.5k (2) | 11k (1) | 4.5k (1)"], review.Top.Select(Text));
        Assert.Equal("Attack 1990001 | 6.5k | 6k | 500", Text(review.Rows[1]));
        Assert.Equal(["DPS 0", "DPS 1", "DPS alive 0", "DPS alive 1", "Time alive 1", "All attacks 0", "All attacks 1", "Attack 1990001 0", "Attack 1990001 1"], changed);

        // A live entry has a new context whenever anyone comes into sight: the players stay, so a long name scrolls on.
        var players = review.Columns.OfType<BossReviewPlayer>().ToArray();
        var context = new SceneDisplayContext(SceneIdentityScope.Empty, first.Context!.MetadataRegistry, first.Context.Snapshot, _resources, "?");
        review.Show([(first with { Context = context }, 0), (second, 0), (third, 0)], CombatantStatisticsScope.All, force: true);
        Assert.Equal(players, review.Columns.Skip(1));
        Assert.All(players, player => Assert.Same(context, player.Context));
    }

    // Two of one name in a pull of a dungeon (from two servers) share a column: their damage adds up, the pull's time counts once.
    [Fact]
    public void Two_Of_One_Name_Share_A_Column()
    {
        var review = Review(allPulls: false, Scene("Abcd", "Efgh", sink =>
        {
            sink.AppendNickname(Source(0.7), Ijkl, "Abcd", originServerId: 2, characterClass: CharacterClass.Ranger);
            Hit(sink, 1, Abcd, Boss, 1_000);
            Hit(sink, 3, Ijkl, Boss, 1_000);
        }) with { MapInstanceId = 37_456 });

        Assert.Equal(["DPS | 1k | 1k", "DPS alive | 1k | 1k", "Time alive | | 2 s (100%)"], review.Top.Take(3).Select(Text));
    }

    // One of your party whose class isn't known (yours is worked out from your skills) has a column, as they have a row in the
    // meter with the scope Party.
    [Fact]
    public void A_Member_Without_A_Known_Class_Is_There()
    {
        var review = Review(allPulls: false, Scene("Abcd", "Efgh", sink =>
        {
            sink.AppendNickname(Source(0.7), Mnop, "Mnop", originServerId: 1);
            sink.AppendPlayerGroupMember(Source(0.7), Mnop, PlayerGroupMembership.Party(1));
            Hit(sink, 1, Mnop, Boss, 1_000, Swing);
            Hit(sink, 2, Boss, Mnop, 2_000, Swing);
            Hit(sink, 3, Abcd, Boss, 1_000);
        }));

        Assert.Equal(["Sum", .. Ids(Mnop, Abcd)], review.Columns.Select(Head));
        Assert.Equal("Attack 1990001 | 2k | 2k | ", Text(Assert.Single(review.Rows)));
    }

    // A crowd at a field boss: 24 players, your group first, and a line says how many there were; the DPS of all adds up, as in
    // the meter. A pull nobody was hit in has no attack, but the players' DPS; one without HP of theirs doesn't tell their time
    // alive.
    [Fact]
    public void A_Crowd_Is_Cut_And_A_Pull_Without_A_Hit_Is_Empty()
    {
        var crowd = Review(allPulls: false, Scene("Abcd", "Efgh", sink =>
        {
            Hit(sink, 1, Abcd, Boss, 1_000);
            Hit(sink, 1.1, Efgh, Boss, 1_000);
            Hit(sink, 2, Boss, Efgh, 10, Swing);
            for (var i = 0; i < 30; i++)
            {
                sink.AppendNickname(Source(1.5), 1_000 + i, $"P{i}", characterClass: CharacterClass.Ranger);
                Hit(sink, 3, Boss, 1_000 + i, 1_000 + i, Swing);
                Hit(sink, 4, 1_000 + i, Boss, 1_000);
            }
        }));

        Assert.Equal(["Sum", .. Ids([Efgh, Abcd, .. Enumerable.Range(0, 22).Select(static i => 1_029 - i)])], crowd.Columns.Select(Head));
        Assert.StartsWith("24 of 32 players", crowd.PlayersShown);
        // 32 players' 1,000 in 3 s.
        Assert.Equal("10.7k", crowd.Top[0].Cells[0].Value);
        Assert.Equal(["–", "–"], (string[])[crowd.Top[1].Cells[^1].Value, crowd.Top[2].Cells[^1].Value]);

        var calm = Review(allPulls: false, Scene("Abcd", "Efgh", sink =>
        {
            Hit(sink, 1, Abcd, Boss, 1_000);
            Hit(sink, 3, Abcd, Boss, 1_000);
        }));
        Assert.Equal((true, 0), (calm.IsNobodyHit, calm.Rows.Count));
        Assert.Equal(["DPS | 1k | 1k", "DPS alive | 1k | 1k", "Time alive | | 2 s (100%)", "All attacks | | "], calm.Top.Select(Text));
    }

    private static string Text(BossReviewRow row) =>
        string.Join(" | ", row.Cells.Select(static cell => cell.Beside.Length > 0 ? $"{cell.Value} {cell.Beside}" : cell.Value).Prepend(Head(row.Head!))).Replace("|  |", "| |").Replace("|  |", "| |");

    // What a row or a column is about: its text, or the player's number.
    private static string Head(object head) => head is BossReviewPlayer player ? $"<{player.Id}>" : ((BossReviewLabel)head).Text;

    private static IEnumerable<string> Ids(params int[] players) => players.Select(static id => $"<{id}>");

    private static (List<string> Heads, List<(string Head, List<BossReviewCell> Cells)> Rows) Whole(BossReviewViewModel review) =>
        ([.. review.Columns.Select(Head)], [.. review.Top.Concat(review.Rows).Select(static row => (Head(row.Head!), row.Cells.ToList()))]);

    // A colour's place: the map's green, yellow and red, g and r between them; of the reds by player the strongest R, t a paler
    // one; - without one.
    private static string Colour(IBrush? colour) => colour is not ISolidColorBrush solid ? "-" : (solid.Color.ToString()[3..].ToUpperInvariant(), solid.Opacity) switch
    {
        ("E66767", 0.35) => "R",
        ("E66767", > 0 and < 0.35) => "t",
        ("2E9E5B", 0.55) => "G",
        ("C9A227", 0.55) => "Y",
        ("D23B3B", 0.55) => "R",
        (_, 0.55) => solid.Color.R < 0xC9 ? "g" : "r",
        _ => "?",
    };

    // Efgh takes 4,000 from a swing, which kills them twice, and 3,000 from another; Abcd 4,000 from that one and 2,000 from the
    // stomp, which kills them; Ijkl 1,000 from the first swing. Before that Efgh fell down once and Ijkl twice.
    private FightGraphSource Table() => Scene("Abcd", "Efgh", sink =>
    {
        Hit(sink, 1, Abcd, Boss, 1_000);
        Hit(sink, 1.5, Ijkl, Boss, 1_000);
        Hp(sink, 1.6, Efgh, 0);
        Hp(sink, 1.7, Efgh, 9_000);
        for (var i = 0; i < 2; i++)
        {
            Hp(sink, 1.6 + 0.2 * i, Ijkl, 0);
            Hp(sink, 1.7 + 0.2 * i, Ijkl, 9_000);
        }

        for (var i = 0; i < 2; i++)
        {
            Hit(sink, 2 + 2 * i, Boss, Efgh, 2_000, Swing);
            Hp(sink, 2 + 2 * i, Efgh, 0);
            Hp(sink, 3 + 2 * i, Efgh, 9_000);
        }

        Hit(sink, 6, Boss, Efgh, 3_000, OtherSwing);
        Hit(sink, 7, Boss, Abcd, 4_000, OtherSwing);
        Hit(sink, 8, Boss, Ijkl, 1_000, Swing);
        Hit(sink, 9, Boss, Abcd, 2_000, Stomp);
        Hp(sink, 9, Abcd, 0);
    });

    private BossReviewViewModel Review(bool allPulls, params FightGraphSource[] entries)
    {
        var review = new BossReviewViewModel(new BossReviewTarget(null, entries[0].EncounterId, 0, allPulls), _localization, _mechanics);
        review.Show([.. entries.Select(static entry => (entry, 0))], CombatantStatisticsScope.All, force: true);
        return review;
    }

    // An entry with a boss at full HP, his helper, you and a party member at 9,000 HP by these names, and Ijkl, a stranger. The
    // party member was at a mob before: down in the pull before they do anything, the meter has no row for them there.
    private FightGraphSource Scene(string you, string mate, params Action<IRuntimeObservationSink>[] fight)
    {
        var scene = new SceneLiveReadModel(Started);
        var sink = SceneSinkFactory.CreateForLive(scene)();
        sink.AppendNickname(Source(0.01), Abcd, you, originServerId: 1, characterClass: CharacterClass.Cleric, isLocalPlayer: true);
        sink.AppendNickname(Source(0.01), Efgh, mate, originServerId: 1, characterClass: CharacterClass.Elementalist);
        sink.AppendNickname(Source(0.01), Ijkl, "Ijkl", originServerId: 1, characterClass: CharacterClass.Ranger);
        sink.AppendPlayerGroupMember(Source(0.01), Efgh, PlayerGroupMembership.Party(1));
        sink.AppendNpcCode(Source(0.02), Boss, BossCode);
        sink.AppendNpcKind(Source(0.02), Boss, NpcKind.Boss);
        sink.AppendNpcCode(Source(0.02), Helper, HelperCode);
        sink.AppendNpcHp(Source(0.03), Boss, 10_000_000, 10_000_000);
        foreach (var player in (int[])[Abcd, Efgh, Ijkl])
            Hp(sink, 0.5, player, 9_000);
        Hit(sink, 0.6, Efgh, Mob, 1_000);
        foreach (var part in fight)
            part(sink);

        var frame = scene.CreateFrame();
        var context = new SceneDisplayContext(SceneIdentityScope.Empty, scene.Owner.MetadataRegistry, frame.Snapshot, _resources, "?");
        return new FightGraphSource(frame.Snapshot.EncounterId, Started, 0, frame.BossFights,
            [.. frame.BossFights.Select(pull => MainViewModel.BossFightTitle(pull, context, _localization, archived: false))],
            (players, from, to, since) =>
            {
                _read++;
                return scene.CreateFightEvents(frame.Snapshot, players, from, to, since);
            },
            () => (scene.Owner.CreateLiveTimelineSegment().CreateBoundedSnapshot(), null), null, static () => throw new NotSupportedException(), context, new Dictionary<int, int>());
    }

    private static void Hp(IRuntimeObservationSink sink, double atSeconds, int entityId, long hp) => sink.AppendNpcHp(Source(atSeconds, 0x008D), entityId, hp, 10_000);

    private static void Hit(IRuntimeObservationSink sink, double atSeconds, int sourceId, int targetId, long damage, int skillCode = 11_000_010)
    {
        var observation = new CombatWireObservation { SkillCode = skillCode, Damage = damage, HitCount = 1, AttemptCount = 1 };
        sink.AppendCombatWireObservation(Source(atSeconds, 0x0438), sourceId, targetId, in observation);
    }

    private static PacketObservationSource Source(double atSeconds, ushort opcode = 0) =>
        new(Started.ToUnixTimeMilliseconds() + (long)(atSeconds * 1_000), 0, opcode, 0, (long)(atSeconds * 1_000), default);
}
