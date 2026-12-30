using System.Text;
using System.Text.Json;
using Cloris.Aion2Flow.Capture;
using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.Tests.Support;
using Cloris.Aion2Flow.ViewModels;
using static Cloris.Aion2Flow.ViewModels.BossScript.Certainty;
using Line = Cloris.Aion2Flow.ViewModels.NextMechanic.Line;
using Overlay = Cloris.Aion2Flow.Tests.Services.MeterShownTests.Overlay;
using Point = System.Drawing.Point;
using Step = Cloris.Aion2Flow.Capture.Streams.BossCasts.Step;

namespace Cloris.Aion2Flow.Tests.Services;

// The frame "Next mechanic" (build 154, NextMechanicWindow): its settings, the bosses' mechanics it comes with
// (Assets/boss-mechanics.json) and what it tells of a fight (NextMechanicViewModel, BossScript), here a made-up boss's. It
// opens no window, so it runs with the windowless tests; NextMechanicWindowTests shows the frame.
[Collection(CaptureStoresCollection.Name)]
public sealed class NextMechanicTests : IDisposable
{
    private const string Key = SettingsFlyoutViewModel.NextMechanicKey;
    // A boss with a script: his plain swing (which the frame leaves out), a stomp (from the left or the right; its second
    // step is a part of it, 0.5 s after the first it hits), a breath and the waves a helper of his casts. Another version of
    // him begins with the breath (both have a name in the game, the same one). And one unknown, to the game as well.
    private const int Boss = 501, Other = 502, Helper = 503, Script = 2_990_001, Unknown = 2_990_011, Other_Version = 2_990_004;
    private const int Swing = 1_990_001, Stomp = 1_990_002, StompRight = 1_990_003, StompStep = 1_990_004, Breath = 1_990_005, Wave = 1_990_006;
    private static readonly string Mechanics = $$$"""
        {"mechanics":[
        {"opens":[1990001]},
        {"opens":[1990002,1990003],"parts":[1990004],"hit":0.5,"cast":1.5,"show":true,"name":{"en":"Stomp","de":"Stampfer","ko":"발구르기","zh-TW":"踏地"}},
        {"opens":[1990005],"cast":2,"show":true,"name":{"en":"Breath"}},
        {"opens":[1990006],"show":true,"name":{"en":"Wave"}}],
        "fights":[{{{string.Join(",", Enumerable.Repeat("""{"boss":2990001,"base":1990001,"casts":[0,0,100, 1,50,95, 4,60,90, 0,30,88, 0,30,86, 1,70,80, 5,80,70]}""", 12))}}},
        {"boss":2990004,"of":2990001,"base":1990001,"casts":[0,0,100, 4,70,95, 0,20,90, 0,30,88]}]}
        """;
    private const long Now = 1_795_000_000_000;
    // The game's word for an attack without a name, with which the number stands.
    private const string Attack = "Attack ";
    private readonly Overlay _overlay = new();
    private readonly GameResourceService _resources;

    public NextMechanicTests()
    {
        var language = new LanguageService();
        language.SetLanguage(LanguageService.English);
        _resources = new GameResourceService(language);
    }

    public void Dispose()
    {
        BossCasts.Listen(null);
        _resources.Dispose();
        _overlay.Dispose();
    }

    // Off at first, set to tell what comes next too, by the whole names, at full size and opacity and with no place yet, also
    // in a settings file from before it; switched, all three are saved at once and stay so at the next start. Its size and its
    // opacity (saved once let go) and its place (its window saves it) stay through another save (each copies the settings
    // first) and the next start, within 50-200 % and 20-100 %.
    // Scenes leave it as it is, and it takes no clicks while the game has focus: it's in none of the lists for that.
    [Fact]
    public void Is_Off_At_First_And_Kept_As_Left()
    {
        using var overlay = new Overlay();
        Directory.CreateDirectory(Path.GetDirectoryName(overlay.SettingsPath)!);
        File.WriteAllText(overlay.SettingsPath, """{"MaxVisibleCombatantRows":7}""");
        Assert.Equal((false, true, false, null, 100, 100), Saved());
        var settings = overlay.Start();
        Assert.Equal((false, true, false, 100, 100), Set(settings));

        settings.NextMechanicEnabled = true;
        Assert.True(Saved().Enabled);
        settings.NextMechanicForecast = false;
        Assert.False(Saved().Forecast);
        settings.NextMechanicToDoOnly = true;
        Assert.True(Saved().ToDoOnly);
        (settings.NextMechanicScalePercent, settings.NextMechanicOpacityPercent) = (140, 60);
        settings.SaveOverlayOpacity();
        new SettingsService(overlay.SettingsPath).Update(static s => s.NextMechanicPosition = new Point(50, 60));
        var next = overlay.Start();
        Assert.Equal((true, false, true, 140, 60), Set(next));
        next.MaxVisibleCombatantRows = 8;
        Assert.Equal((true, false, true, new Point(50, 60), 140, 60), Saved());
        next.AddScene("On");
        Assert.DoesNotContain(Key, overlay.Stored("On").Keys);
        next.ApplyScene(next.Scenes[^1]);
        Assert.True(next.NextMechanicEnabled);
        Assert.DoesNotContain(Key, SettingsFlyoutViewModel.ClickableFrames);

        new SettingsService(overlay.SettingsPath).Update(static s => (s.NextMechanicScalePercent, s.NextMechanicOpacityPercent) = (49, 19));
        Assert.Equal((true, false, true, new Point(50, 60), 50, 20), Saved());
        new SettingsService(overlay.SettingsPath).Update(static s => (s.NextMechanicScalePercent, s.NextMechanicOpacityPercent) = (201, 101));
        Assert.Equal((true, false, true, new Point(50, 60), 200, 100), Saved());

        (bool Enabled, bool Forecast, bool ToDoOnly, Point? Position, int Scale, int Opacity) Saved()
        {
            var saved = new SettingsService(overlay.SettingsPath).Current;
            return (saved.NextMechanicEnabled, saved.NextMechanicForecast, saved.NextMechanicToDoOnly, saved.NextMechanicPosition, saved.NextMechanicScalePercent, saved.NextMechanicOpacityPercent);
        }

        static (bool, bool, bool, int, int) Set(SettingsFlyoutViewModel settings) =>
            (settings.NextMechanicEnabled, settings.NextMechanicForecast, settings.NextMechanicToDoOnly, settings.NextMechanicScalePercent, settings.NextMechanicOpacityPercent);
    }

    // The file the overlay comes with: it loads (a cast in two mechanics would throw); each mechanic it shows has a name in
    // every language of the overlay, its own or a telling one of the game's, that fits the frame's row, so none goes by its
    // number, and a boss in whose list it stands; and each fight is a boss's, of 6 casts or more in their order, all of one pull.
    [Fact]
    public void The_File_Names_What_It_Shows_And_Its_Fights_Are_Whole()
    {
        var language = new LanguageService();
        using var resources = new GameResourceService(language);
        var mechanics = BossMechanics.Load(resources, new SettingsService(_overlay.SettingsPath));
        using var document = JsonDocument.Parse(typeof(BossMechanics).Assembly.GetManifestResourceStream("boss-mechanics.json")!);
        var shown = document.RootElement.GetProperty("mechanics").EnumerateArray().Where(static mechanic => mechanic.TryGetProperty("show", out _)).ToArray();
        Assert.True(shown.Length > 20, $"{shown.Length} shown");
        foreach (var code in LanguageService.SupportedLanguages)
        {
            language.SetLanguage(code);
            foreach (var mechanic in shown)
            {
                var key = mechanic.GetProperty("opens").EnumerateArray().Min(static skill => skill.GetInt32());
                Assert.True(mechanics.IsShown(key));
                Assert.Equal(key, mechanics.KeyOf(key));
                Assert.InRange(mechanics.Name(key).Length, 2, 36);
                Assert.DoesNotContain(key.ToString(), mechanics.Name(key));
                Assert.Contains(mechanics.Bosses, boss => mechanics.AttacksOf(boss).Contains(key));
            }
        }

        foreach (var fight in document.RootElement.GetProperty("fights").EnumerateArray())
        {
            var boss = fight.GetProperty("boss").GetInt32();
            var casts = fight.GetProperty("casts").EnumerateArray().Select(static number => number.GetInt32()).ToArray();
            Assert.True(resources.TryResolveNpcCatalogEntry(boss, out _), $"{boss} is no NPC");
            Assert.True(casts.Length >= 18 && casts.Length % 3 == 0, $"{casts.Length} numbers in a fight of {boss}");
            for (var i = 0; i < casts.Length; i += 3)
            {
                Assert.True(casts[i] >= 0 && casts[i + 1] >= 0 && casts[i + 2] is >= 0 and <= 100, $"cast {i / 3} in a fight of {boss}");
                Assert.True(i == 0 || casts[i + 2] < 99 || casts[i - 1] >= 95, $"cast {i / 3} in a fight of {boss} is the next pull's");
            }
        }
    }

    // The rule for the file's names, plain swings' too: the attack in front, what to do about it after one colon, the same
    // in all four languages. Nobody knows an answer to a few of those it shows; they have no colon.
    [Fact]
    public void The_Files_Names_Tell_What_To_Do_After_One_Colon()
    {
        var language = new LanguageService();
        using var resources = new GameResourceService(language);
        var mechanics = BossMechanics.Load(resources, new SettingsService(_overlay.SettingsPath));
        using var document = JsonDocument.Parse(typeof(BossMechanics).Assembly.GetManifestResourceStream("boss-mechanics.json")!);
        var names = document.RootElement.GetProperty("mechanics").EnumerateArray().Where(static mechanic => mechanic.TryGetProperty("name", out _)).ToArray();
        Assert.All(names, static mechanic => Assert.Equal(LanguageService.SupportedLanguages.Count, mechanic.GetProperty("name").EnumerateObject().Count()));
        var named = names.Select(static mechanic => mechanic.GetProperty(mechanic.GetProperty("opens").GetArrayLength() > 0 ? "opens" : "parts").EnumerateArray().Min(static skill => skill.GetInt32())).ToArray();
        var told = LanguageService.SupportedLanguages.Select(code =>
        {
            language.SetLanguage(code);
            return named.Where(key =>
            {
                var name = mechanics.Name(key);
                var parts = name.Split(code == LanguageService.TraditionalChinese ? "：" : ": ");
                Assert.True(parts.Length <= 2 && parts.All(static part => part.Length > 1 && part == part.Trim() && part.IndexOfAny([':', '：']) < 0), name);
                Assert.Equal(parts[^1], mechanics.ToDo(key));
                return parts.Length == 2;
            }).ToArray();
        }).ToArray();
        Assert.All(told, keys => Assert.Equal(told[0], keys));
        var (shown, answered) = (named.Count(key => !mechanics.IsPlain(key)), told[0].Count(key => !mechanics.IsPlain(key)));
        Assert.True(shown > 400 && answered > 0.95 * shown, $"{answered} of {shown}");
    }

    // What he casts is certain as soon as it begins: it counts down to when it lands and is the last one from then on, with
    // what it did to you: its parts' hits too, from the moment it went off; that stays until the next one lands, however long.
    // A cast broken off is gone. His plain swing never shows, nor is there anything to tell before his first mechanic.
    [Fact]
    public void A_Cast_Counts_Down_Until_It_Lands()
    {
        var frame = Frame(mechanics: """{"mechanics":[{"opens":[1990002,1990003],"parts":[1990004],"hit":0.5,"cast":1.5,"show":true,"name":{"en":"Stomp"}}],"fights":[]}""");
        Assert.Null(Read(frame, 0));
        Add(Step.GoesOff, Swing, 0);
        Assert.Null(Read(frame, 0));

        Add(Step.Begins, StompRight, 1_000, 1_500);
        Assert.Equal(new NextMechanic(new Line("Stomp", 20, Running), 1, null, null, null, 0), Read(frame, 1_000));
        Assert.Equal(new NextMechanic(new Line("Stomp", 5, Running), 0.25, null, null, null, 0), Read(frame, 2_500));
        Add(Step.GoesOff, StompRight, 2_510);
        Add(Step.HitsYou, StompRight, 2_990, 12_000);
        Add(Step.HitsYou, StompStep, 3_400, 3_000);
        Add(Step.HitsYou, Breath, 3_400, 999);
        Assert.Equal(new NextMechanic(null, 0, null, null, "Stomp", 15_000), Read(frame, 3_500));

        Add(Step.Begins, Stomp, 9_000, 1_500);
        Assert.Equal(new Line("Stomp", 20, Running), Read(frame, 9_000)!.Value.Next);
        Add(Step.Stops, Stomp, 9_700);
        Assert.Equal(new NextMechanic(null, 0, null, null, "Stomp", 15_000), Read(frame, 9_700));
        for (var at = 25_000; at <= 100_000; at += 25_000)
        {
            Add(Step.GoesOff, Swing, at);
            Assert.Equal(new NextMechanic(null, 0, null, null, "Stomp", 15_000), Read(frame, at));
        }
    }

    // Between his casts the file's fights say what comes: the next one he shows with its time, passing over his swings, and
    // the one after it, each as certain as its own votes. The bar runs out from when the row changed. Overdue by more than a
    // second it isn't expected any more: then it's what came in the other places, only likely as his HP was lower there, and
    // in the end nothing, whatever another boss who has the stomp too does after it.
    [Fact]
    public void His_Script_Tells_What_Comes_Next()
    {
        var mechanics = Data(Mechanics);
        mechanics.Remember(Unknown, [new(Stomp, 0, 100), new(Breath, 20_000, 99)]);
        var frame = Frame(mechanics);
        Add(Step.GoesOff, Swing, 0);
        Assert.Equal(new NextMechanic(new Line("Stomp", 55, Sure), 1, new Line("Breath", 110, Maybe), null, null, 0), Read(frame, 0));
        Assert.Equal(new NextMechanic(new Line("Stomp", 11, Sure), 0.2, new Line("Breath", 66, Sure), null, null, 0), Read(frame, 4_400));
        Add(Step.Begins, Stomp, 3_600, 1_500);
        Assert.Equal((new Line("Stomp", 12, Running), new Line("Breath", 67, Sure)), (Read(frame, 4_400)!.Value.Next, Read(frame, 4_400)!.Value.Then));
        Add(Step.GoesOff, Stomp, 5_100);
        Assert.Equal((new Line("Breath", 51, Sure), new Line("Stomp", 186, Sure), "Stomp"), (Read(frame, 6_000)!.Value.Next, Read(frame, 6_000)!.Value.Then, Read(frame, 6_000)!.Value.Last));

        // The breath goes off 6 s after the stomp and is cast 2 s: it should have begun at 9.1 s.
        Assert.Equal(new Line("Breath", 10, Sure), Read(frame, 10_100)!.Value.Next);
        Assert.Equal(new Line("Wave", 30, Maybe), Read(frame, 10_101)!.Value.Next);
        Assert.Equal(new NextMechanic(null, 0, null, null, "Stomp", 0), Read(frame, 14_101));
    }

    // Fights that went on differently: the likelier one is only likely, and the other one is named. The more of his last
    // mechanics a fight has in common with this one, the more it counts; another version of the boss counts a tenth. A single
    // fight is only likely as well, both what it says next and what then.
    [Fact]
    public void Fights_That_Differ_Make_It_Only_Likely()
    {
        var mechanics = Data(Mechanics);
        BossMechanics.Step[] other = [new(Swing, 0, 100), new(Breath, 7_000, 95), new(Swing, 9_000, 90), new(Swing, 12_000, 88)];
        mechanics.Remember(Script, other);
        mechanics.Remember(Script, other);
        var frame = Frame(mechanics);
        Add(Step.GoesOff, Swing, 0);
        Assert.Equal(new NextMechanic(new Line("Stomp", 55, Maybe), 1, null, "Breath", null, 0), Read(frame, 0));

        frame = Frame();
        Add(Step.GoesOff, Swing, 0);
        Assert.Equal((new Line("Stomp", 55, Sure), (string?)null), (Read(frame, 0)!.Value.Next, Read(frame, 0)!.Value.Or));

        mechanics = Data("""{"mechanics":[{"opens":[1990002],"show":true,"name":{"en":"Stomp"}},{"opens":[1990005],"show":true,"name":{"en":"Breath"}}],"fights":[]}""");
        mechanics.Remember(Script, other);
        mechanics.Remember(Script, [new(Swing, 0, 100), new(Stomp, 5_000, 95), new(Breath, 9_000, 90), new(Stomp, 15_000, 88)]);
        frame = Frame(mechanics);
        Add(Step.GoesOff, Stomp, 0);
        Assert.Equal(new NextMechanic(new Line("Breath", 40, Maybe), 1, new Line("Stomp", 100, Maybe), null, "Stomp", 0), Read(frame, 0));
    }

    // With "Show what comes next" off only what the server told: nothing before his first cast, then what's under way (the
    // bomb you carry, too) and what landed last. The fight is followed all the same: on again, what comes next is there.
    [Fact]
    public void Without_The_Forecast_It_Tells_Only_What_Is_Certain()
    {
        using var overlay = new Overlay();
        var settings = overlay.Start();
        settings.NextMechanicForecast = false;
        var frame = Frame(Data("""
            {"mechanics":[{"opens":[1990002],"hit":0.5,"show":true,"name":{"en":"Stomp"}},{"opens":[1990005],"hit":20,"show":true,"name":{"en":"Bomb"}}],
            "fights":[{"boss":2990001,"base":1990001,"casts":[0,0,100, 4,50,100, 1,30,100, 1,60,100, 0,30,100]}]}
            """), settings);
        Add(Step.GoesOff, Swing, 0);
        Assert.Null(Read(frame, 0));
        Add(Step.GoesOff, Breath, 5_000);
        Assert.Equal(new NextMechanic(new Line("Bomb", 200, Running), 1, null, null, null, 0), Read(frame, 5_000));
        Add(Step.Begins, Stomp, 7_000, 1_000);
        Assert.Equal((new Line("Stomp", 15, Running), new Line("Bomb", 180, Running)), (Read(frame, 7_000)!.Value.Next, Read(frame, 7_000)!.Value.Then));
        Add(Step.GoesOff, Stomp, 8_000);
        Assert.Equal((new Line("Bomb", 160, Running), null, "Stomp"), (Read(frame, 9_000)!.Value.Next, Read(frame, 9_000)!.Value.Then, Read(frame, 9_000)!.Value.Last));
        Assert.Equal(new NextMechanic(null, 0, null, null, "Bomb", 0), Read(frame, 25_000));

        settings.NextMechanicForecast = true;
        Assert.Equal((new Line("Stomp", 55, Maybe), new Line("Bomb", 160, Running), "Stomp"), (Read(frame, 9_000)!.Value.Next, Read(frame, 9_000)!.Value.Then, Read(frame, 9_000)!.Value.Last));
    }

    // A boss the overlay doesn't know: his casts of a second and more show as they begin, by the game's name or, when it has
    // none, by their number, the quick ones don't. All go into his list, for good. His fight over (he's dead or out of sight,
    // you're on another map, or he hasn't cast for 30 s), the frame shows nothing, and in the next one it tells what comes
    // next as well: only likely at its first cast, which alone has little in common with that one fight.
    [Fact]
    public void An_Unknown_Boss_Is_Known_By_The_Second_Pull()
    {
        const int quick = 1_991_001, slow = 1_991_002;
        var mechanics = Data(Mechanics);
        var frame = Frame(mechanics);
        Pull(0);
        Assert.Equal(Attack + slow, Read(frame, 31_000)!.Value.Last);
        Assert.Equal([quick, slow], mechanics.AttacksOf(Unknown).Order());
        Assert.Equal([quick, slow], Data(Mechanics).AttacksOf(Unknown).Order());
        Assert.Equal((false, true), (Data(Mechanics).IsShown(quick), Data(Mechanics).IsShown(slow)));
        Assert.Null(Read(frame, 31_000)!.Value.Next);
        NpcSight.Died(Other);
        Assert.Null(Read(frame, 31_100));

        Add(Step.GoesOff, quick, 60_000, entity: Other, code: Unknown);
        Assert.Equal(new Line(Attack + slow, 50, Maybe), Read(frame, 60_000)!.Value.Next);
        Add(Step.GoesOff, slow, 65_000, entity: Other, code: Unknown);
        NpcSight.Left(Boss);
        Assert.Equal(Attack + slow, Read(frame, 94_999)!.Value.Last);
        Assert.Null(Read(frame, 95_000));

        Add(Step.Begins, slow, 100_000, 2_000, entity: Other, code: Unknown);
        Assert.NotNull(Read(frame, 100_000));
        NpcSight.Left(Other);
        Assert.Null(Read(frame, 100_100));
        Add(Step.Begins, slow, 105_000, 2_000, entity: Other, code: Unknown);
        Assert.NotNull(Read(frame, 105_000));
        // The scene starts anew in the middle of the fight and his code is lost: his attacks are still his.
        Add(Step.GoesOff, slow + 1, 105_050, entity: Other, code: 0);
        Read(frame, 105_050);
        Assert.Equal([quick, slow, slow + 1], Data(Mechanics).AttacksOf(Unknown).Order());
        NpcSight.Clear();
        Assert.Null(Read(frame, 105_100));

        void Pull(long from)
        {
            for (var i = 0; i < 4; i++)
            {
                Add(Step.GoesOff, quick, from + i * 8_000, entity: Other, code: Unknown);
                Assert.Null(Read(frame, from + i * 8_000)?.Next is { Certainty: Running } next ? next.Name : null);
                Add(Step.Begins, slow, from + i * 8_000 + 3_000, 2_000, entity: Other, code: Unknown);
                Assert.Equal(new Line(Attack + slow, 20, Running), Read(frame, from + i * 8_000 + 3_000)!.Value.Next);
                Add(Step.GoesOff, slow, from + i * 8_000 + 5_000, entity: Other, code: Unknown);
            }
        }
    }

    // He opens a mechanic with his HP back at full: he was reset, and it's a new pull. The lost one is over and remembered at
    // once, so it tells what comes next. What the reset broke off is none yet, nor is a little more HP. While his code isn't
    // known his HP says nothing: it's of what he had left as the scene started anew.
    [Fact]
    public void Back_At_Full_Hp_Is_The_Next_Pull()
    {
        const string file = """{"mechanics":[{"opens":[1990002],"show":true,"name":{"en":"Stomp"}},{"opens":[1990005],"show":true,"name":{"en":"Breath"}}],"fights":[]}""";
        var frame = Frame(file);
        Pull(Script);
        Add(Step.Stops, Stomp, 26_000);
        Assert.Equal(new NextMechanic(null, 0, null, null, "Breath", 0), Read(frame, 26_000));

        Add(Step.Begins, Stomp, 35_000, 1_500);
        Assert.Equal(new NextMechanic(new Line("Stomp", 15, Running), 1, new Line("Breath", 65, Maybe), null, null, 0), Read(frame, 35_000));
        Add(Step.GoesOff, Stomp, 36_500);
        Add(Step.GoesOff, Breath, 41_500, hp: 96);
        Add(Step.Begins, Stomp, 46_000, 1_500);
        Assert.Equal((new Line("Stomp", 15, Running), "Breath"), (Read(frame, 46_000)!.Value.Next, Read(frame, 46_000)!.Value.Last));

        frame = Frame(file);
        Pull(code: 0);
        Add(Step.Begins, Stomp, 35_000, 1_500, code: 0);
        Assert.Equal(new NextMechanic(new Line("Stomp", 15, Running), 1, null, null, "Breath", 0), Read(frame, 35_000));

        void Pull(int code)
        {
            for (var i = 0; i < 6; i++)
                Add(Step.GoesOff, i % 2 == 0 ? Stomp : Breath, i * 5_000, code: code, hp: 100 - 5 * i);
        }
    }

    // The two rows go by when they land, not by when they go off: a bomb you carry for 20 s stands below the stomp after it.
    // Its carrier dead, it's gone and never landed; so is one still running once the next comes.
    [Fact]
    public void What_Lands_First_Stands_First()
    {
        var frame = Frame("""
            {"mechanics":[{"opens":[1990002],"hit":0.5,"show":true,"name":{"en":"Stomp"}},{"opens":[1990005],"parts":[1990004],"ends":[1990004,1990005],"hit":20,"show":true,"name":{"en":"Bomb"}}],
            "fights":[{"boss":2990001,"base":1990001,"casts":[0,0,100, 4,50,95, 1,30,90, 0,60,80]},{"boss":2990001,"base":1990001,"casts":[0,0,100, 4,50,95, 1,30,90, 0,60,80]}]}
            """);
        Add(Step.GoesOff, Swing, 0);
        Assert.Equal((new Line("Stomp", 85, Maybe), new Line("Bomb", 250, Maybe)), (Read(frame, 0)!.Value.Next, Read(frame, 0)!.Value.Then));
        Add(Step.GoesOff, Breath, 5_000);
        Assert.Equal((new Line("Stomp", 35, Maybe), new Line("Bomb", 200, Running)), (Read(frame, 5_000)!.Value.Next, Read(frame, 5_000)!.Value.Then));
        Add(Step.GoesOff, StompStep, 6_000);
        Assert.Equal((new Line("Stomp", 25, Maybe), null, null), (Read(frame, 6_000)!.Value.Next, Read(frame, 6_000)!.Value.Then, Read(frame, 6_000)!.Value.Last));

        Add(Step.GoesOff, Breath, 10_000);
        Add(Step.GoesOff, Breath, 20_000);
        Assert.Equal((new Line("Stomp", 35, Maybe), new Line("Bomb", 200, Running), null), (Read(frame, 20_000)!.Value.Next, Read(frame, 20_000)!.Value.Then, Read(frame, 20_000)!.Value.Last));
    }

    // The boss's own cast and his helpers' of the same name right after it are one mechanic, told once, and what the helpers'
    // did to you counts for it (Ludra's crosses). Later on the helpers' alone is one as well. Two of one name that he casts
    // himself are two (Rahu's bomb handed over, and a new one).
    [Fact]
    public void Casts_Of_One_Name_Are_One_Mechanic()
    {
        var frame = Frame("""{"mechanics":[{"opens":[1990002],"hit":1.5,"show":true,"name":{"en":"Crosses"}},{"opens":[1990006],"hit":0.1,"show":true,"name":{"en":"Crosses"}}],"fights":[]}""");
        Add(Step.GoesOff, Stomp, 0);
        Add(Step.Begins, Wave, 600, 800, entity: Helper, code: 0);
        Assert.Equal(new NextMechanic(new Line("Crosses", 9, Running), 1, null, null, null, 0), Read(frame, 600));
        Add(Step.GoesOff, Wave, 1_400, entity: Helper, code: 0);
        Add(Step.HitsYou, Wave, 1_450, 7_000, entity: Helper, code: 0);
        Assert.Equal(new NextMechanic(null, 0, null, null, "Crosses", 7_000), Read(frame, 1_600));
        Add(Step.Begins, Wave, 9_000, 800, entity: Helper, code: 0);
        Assert.Equal(new Line("Crosses", 9, Running), Read(frame, 9_000)!.Value.Next);

        Add(Step.GoesOff, Stomp, 15_000);
        Add(Step.Begins, Wave, 15_500, 1_800);
        Assert.Equal((new Line("Crosses", 10, Running), new Line("Crosses", 19, Running)), (Read(frame, 15_500)!.Value.Next, Read(frame, 15_500)!.Value.Then));
    }

    // A helper's cast that opens a mechanic is the boss's who's being fought; without a boss fight it's nothing. The next one
    // of its kind fills the bar again. What the helper hadn't finished when he's gone never comes. His own HP says nothing:
    // what follows goes by the boss's. With the driver not active there's no fight.
    [Fact]
    public void A_Helpers_Cast_Belongs_To_The_Boss()
    {
        var frame = Frame();
        Add(Step.Begins, Wave, 0, 2_800, entity: Helper, code: 0);
        Assert.Null(Read(frame, 0));
        Add(Step.GoesOff, Swing, 1_000);
        Add(Step.Begins, Wave, 2_000, 2_800, entity: Helper, code: 0);
        Assert.Equal(new Line("Wave", 28, Running), Read(frame, 2_000)!.Value.Next);
        Add(Step.Begins, Wave, 4_500, 4_000, entity: Helper, code: 0);
        Add(Step.GoesOff, Wave, 4_800, entity: Helper, code: 0);
        Assert.Equal((new Line("Wave", 37, Running), 1), (Read(frame, 4_800)!.Value.Next, Read(frame, 4_800)!.Value.Left));
        NpcSight.Left(Helper);
        Assert.Equal(new NextMechanic(null, 0, null, null, "Wave", 0), Read(frame, 9_000));

        var mechanics = Data(Mechanics);
        mechanics.Remember(Script, [new(Wave, 0, 100), new(Stomp, 5_000, 99)]);
        mechanics.Remember(Script, [new(Wave, 0, 20), new(Breath, 7_000, 19)]);
        frame = Frame(mechanics);
        Add(Step.GoesOff, Swing, 0, hp: 20);
        Add(Step.GoesOff, Wave, 1_000, entity: Helper, code: 0);
        Assert.Equal((new Line("Breath", 70, Maybe), "Stomp"), (Read(frame, 1_000)!.Value.Next, Read(frame, 1_000)!.Value.Or));
        frame.ProcessUiFrame();
        Assert.Null(frame.Shown);
        Assert.Null(Read(frame, 2_100));
    }

    // Names by the overlay's language, English where there's none; one the game has a telling name for by that (Kromede's
    // Flame Strike), one without by the game's word for an attack and its number, also while the game's own name is only that
    // word (Ludra's swing).
    [Fact]
    public void Names_Go_By_The_Overlays_Language()
    {
        var language = new LanguageService();
        using var resources = new GameResourceService(language);
        var mechanics = new BossMechanics(new MemoryStream(Encoding.UTF8.GetBytes(Mechanics)), resources, new SettingsService(_overlay.SettingsPath));
        foreach (var (code, stomp, nameless) in new[] { ("en-US", "Stomp", "Attack"), ("de-DE", "Stampfer", "Angriff"), ("ko-KR", "발구르기", "공격"), ("zh-TW", "踏地", "Attack") })
        {
            language.SetLanguage(code);
            Assert.Equal((stomp, "Breath", $"{nameless} 1999999", $"{nameless} 1803050"), (mechanics.Name(Stomp), mechanics.Name(Breath), mechanics.Name(1_999_999), mechanics.Name(1_803_050)));
        }
    }

    // What to do about an attack is what comes after the colon in its name, in the overlay's language. The player's own may
    // be typed without a space; a time's colon isn't one, nor a smiley's. A name without that shows as a whole, and so does
    // the game's own: its colon tells no such thing ("Beschwörung: Giftzone").
    [Fact]
    public void What_To_Do_Comes_After_The_Colon()
    {
        const int GamesOwn = 1_226_570;
        var language = new LanguageService();
        using var resources = new GameResourceService(language);
        var mechanics = new BossMechanics(new MemoryStream("""
            {"mechanics":[{"opens":[1990002],"name":{"en":"Stomp: jump twice","de":"Stampfer: zweimal springen","ko":"발구르기: 두 번 점프","zh-TW":"踏地：跳兩次"}},
            {"opens":[1990005],"name":{"en":"Breath"}}],"fights":[]}
            """u8.ToArray()), resources, new SettingsService(_overlay.SettingsPath));
        foreach (var (code, toDo) in new[] { ("en-US", "jump twice"), ("de-DE", "zweimal springen"), ("ko-KR", "두 번 점프"), ("zh-TW", "跳兩次") })
        {
            language.SetLanguage(code);
            Assert.Equal((toDo, "Breath", mechanics.Name(1_999_999)), (mechanics.ToDo(Stomp), mechanics.ToDo(Breath), mechanics.ToDo(1_999_999)));
        }

        language.SetLanguage(LanguageService.German);
        Assert.Contains(": ", mechanics.Name(GamesOwn));
        Assert.Equal(mechanics.Name(GamesOwn), mechanics.ToDo(GamesOwn));
        foreach (var (name, toDo) in new[] { ("Hop: now", "now"), ("Hop:now", "now"), ("Hop:2x", "2x"), ("Phase 2:run", "run"), ("踏地：2 次", "2 次"), ("Adds: 2: both", "2: both"), ("Hop", "Hop"), ("Hop:", "Hop:"), ("Wipe at 4:30", "Wipe at 4:30"), ("Wipe at 4:30: run", "run"), ("狂暴 4：30", "狂暴 4：30"), ("狂暴 4：30：快跑", "快跑"), ("Wipe :(", "Wipe :(") })
        {
            mechanics.Rename([Stomp], name);
            Assert.Equal((name, toDo), (mechanics.Name(Stomp), mechanics.ToDo(Stomp)));
        }
    }

    // With "Show only what to do" on, the rows show only that of an attack, from the frame's next step on; what landed last
    // keeps its whole name. What else may come isn't told where it asks for the same.
    [Fact]
    public void It_Can_Show_Only_What_To_Do()
    {
        using var overlay = new Overlay();
        var settings = overlay.Start();
        var mechanics = Data("""
            {"mechanics":[{"opens":[1990002],"show":true,"name":{"en":"Stomp: jump twice"}},{"opens":[1990005],"show":true,"name":{"en":"Breath: step aside"}},
            {"opens":[1990006],"show":true,"name":{"en":"Wave: step aside"}}],"fights":[]}
            """);
        mechanics.Remember(Script, [new(Swing, 0, 100), new(Breath, 5_000, 100), new(Swing, 9_000, 100)]);
        mechanics.Remember(Script, [new(Swing, 0, 100), new(Wave, 7_000, 100), new(Swing, 9_000, 100)]);
        var frame = Frame(mechanics, settings);
        Add(Step.GoesOff, Stomp, 0);
        Add(Step.GoesOff, Swing, 0);
        Assert.Equal(new NextMechanic(new Line("Breath: step aside", 50, Maybe), 1, null, "Wave: step aside", "Stomp: jump twice", 0), Read(frame, 0));
        settings.NextMechanicToDoOnly = true;
        Assert.Equal(new NextMechanic(new Line("step aside", 50, Maybe), 1, null, null, "Stomp: jump twice", 0), Read(frame, 0));
        mechanics.Rename([Wave], "Wave: run");
        Assert.Equal("run", Read(frame, 0)!.Value.Or);
        Add(Step.Begins, Stomp, 8_000, 1_000);
        Add(Step.Begins, Wave, 8_000, 2_000);
        Assert.Equal((new Line("jump twice", 10, Running), new Line("run", 20, Running)), (Read(frame, 8_000)!.Value.Next, Read(frame, 8_000)!.Value.Then));
    }

    // Only what's ticked shows, counts down and is told ahead: without the stomp the breath after it, and how certain that
    // is goes by what the fights say of the ticked ones; a swing ticked shows too. It counts at once, also in a fight. With
    // nothing ticked that comes within a minute, nothing is told.
    [Fact]
    public void Only_Ticked_Attacks_Show()
    {
        var mechanics = Data(Mechanics);
        var frame = Frame(mechanics);
        Add(Step.GoesOff, Swing, 0);
        Assert.Equal((new Line("Stomp", 55, Sure), "Breath"), (Read(frame, 0)!.Value.Next, Read(frame, 0)!.Value.Then?.Name));
        mechanics.Show([Stomp], false);
        Assert.Equal(new NextMechanic(new Line("Breath", 110, Maybe), 1, null, "Wave", null, 0), Read(frame, 0));
        Add(Step.Begins, Stomp, 3_500, 1_500);
        Assert.Equal(new Line("Breath", 73, Sure), Read(frame, 3_700)!.Value.Next);
        Add(Step.GoesOff, Stomp, 5_000);
        Assert.Equal(new NextMechanic(new Line("Breath", 50, Sure), 5 / 11d, new Line("Wave", 260, Sure), null, null, 0), Read(frame, 6_000));
        mechanics.Show([Stomp], null);
        Assert.Equal("Stomp", Read(frame, 6_000)!.Value.Last);
        mechanics.Show([Swing], true);
        mechanics.Rename([Swing], "Swing");
        Assert.Equal(new Line("Breath", 50, Sure), Read(frame, 6_000)!.Value.Next);
        Assert.Equal("Swing", Read(frame, 6_000)!.Value.Then?.Name);

        mechanics = Data("""
            {"mechanics":[{"opens":[1990002],"show":true,"name":{"en":"Stomp"}},{"opens":[1990005],"show":true,"name":{"en":"Breath"}}],
            "fights":[{"boss":2990001,"base":1990001,"casts":[0,0,100, 1,50,100, 0,100,100, 0,300,100, 0,200,100, 4,100,100]}]}
            """);
        frame = Frame(mechanics);
        mechanics.Show([Stomp], false);
        mechanics.Show([Swing], null);
        Add(Step.GoesOff, Stomp, 0);
        Assert.Null(Read(frame, 9_900));
        Assert.Equal(new Line("Breath", 600, Maybe), Read(frame, 10_000)?.Next);
    }

    // Plain swings right after one another are one in the fights that tell what comes next, but whoever ticked them is told
    // each: the one being cast with its time, and the one that landed last with its own damage. One broken off, or whose
    // caster is gone, never landed. The next one isn't told while more of the same may follow. The same goes for the casts of
    // a boss the overlay doesn't know.
    [Fact]
    public void Each_Swing_In_A_Row_Counts()
    {
        const int slow = 1_991_002;
        var swing = Attack + Swing;
        var mechanics = Data(Mechanics);
        mechanics.Show([Swing], true);
        mechanics.Show([Stomp, Breath, Wave], false);
        var frame = Frame(mechanics);
        Add(Step.GoesOff, Swing, 0);
        Add(Step.HitsYou, Swing, 20, 500);
        Assert.Equal(new NextMechanic(null, 0, null, null, swing, 500), Read(frame, 100));
        Add(Step.GoesOff, Swing, 2_000);
        Add(Step.HitsYou, Swing, 2_020, 700);
        Assert.Equal(new NextMechanic(null, 0, null, null, swing, 700), Read(frame, 2_100));
        Add(Step.Begins, Swing, 3_000, 1_000);
        Assert.Equal(new NextMechanic(new Line(swing, 10, Running), 1, null, null, swing, 700), Read(frame, 3_000));
        Add(Step.Stops, Swing, 3_500);
        Assert.Equal(new NextMechanic(null, 0, null, null, swing, 700), Read(frame, 3_500));
        Add(Step.GoesOff, Stomp, 5_000);
        Assert.Null(Read(frame, 6_500)!.Value.Next);
        Assert.Equal(new Line(swing, 75, Sure), Read(frame, 6_501)!.Value.Next);
        Add(Step.Begins, Swing, 14_000, 1_000, entity: Helper, code: 0);
        Assert.Equal(new Line(swing, 10, Running), Read(frame, 14_000)!.Value.Next);
        NpcSight.Left(Helper);
        Assert.Equal(new NextMechanic(null, 0, null, null, swing, 700), Read(frame, 14_100));

        frame = Frame();
        Add(Step.Begins, slow, 0, 1_500, entity: Other, code: Unknown);
        Add(Step.GoesOff, slow, 1_500, entity: Other, code: Unknown);
        Add(Step.Begins, slow, 2_000, 1_500, entity: Other, code: Unknown);
        Assert.Equal(new NextMechanic(new Line(Attack + slow, 15, Running), 1, null, null, Attack + slow, 0), Read(frame, 2_000));
    }

    // What the player does to the attacks is saved at once and there again at the next start: a name of their own, for all
    // attacks that are one thing, until it's emptied or typed as the first one; a tick, until it's back at what it was at
    // first. An attack met keeps its boss, his map once that's known, and that it's cast for a second or more; one of a boss
    // whose code isn't known counts only until the overlay is closed.
    [Fact]
    public void Names_Ticks_And_Met_Attacks_Are_Kept()
    {
        var mechanics = Data(Mechanics);
        var changes = 0;
        mechanics.Changed += (_, _) => changes++;
        mechanics.Rename([Stomp, Breath], "  Get\tout\u202E \n now ");
        mechanics.Show([Swing], true);
        mechanics.Show([Wave], false);
        Assert.Equal((3, 3), (changes, mechanics.Version));
        var next = Data(Mechanics);
        Assert.Equal(("Get out now", "Get out now", "Stomp"), (next.Name(Stomp), next.Name(Breath), next.FirstName(Stomp)));
        Assert.Equal((true, true, true, false), (next.IsShown(Swing), next.IsShown(Stomp), next.IsShown(Breath), next.IsShown(Wave)));
        next.Rename([Stomp], "Stomp");
        next.Rename([Breath], " ");
        next.Show([Swing, Wave], null);
        next = Data(Mechanics);
        Assert.Equal(("Stomp", "Breath", false, true), (next.Name(Stomp), next.Name(Breath), next.IsShown(Swing), next.IsShown(Wave)));
        var saved = new SettingsService(_overlay.SettingsPath).Current;
        Assert.Empty(saved.BossAttackNames);
        Assert.Empty(saved.BossAttacksShown);

        const int met = 1_991_001;
        changes = 0;
        next.Changed += (_, _) => changes++;
        next.Meet(Unknown, map: 0, met, castTime: 0);
        next.Meet(Unknown, map: 0, met, castTime: 900);
        Assert.Equal((1, false), (changes, next.IsShown(met)));
        next.Meet(Unknown, map: 600_151, met, castTime: 1_500);
        next.Meet(Unknown, map: 600_152, met, castTime: 2_500);
        next.Meet(Script, map: 600_152, Stomp, castTime: 1_500);
        Assert.Equal((2, true, 1_500), (changes, next.IsShown(met), next.CastTime(met)));
        next.Meet(0, map: 600_152, met + 1, castTime: 2_000);
        Assert.True(next.IsShown(met + 1));
        next = Data(Mechanics);
        Assert.Equal((600_151u, true, 1_500, false), (next.MapOf(Unknown), next.IsShown(met), next.CastTime(met), next.IsShown(met + 1)));
        Assert.Equal([Script, Other_Version, Unknown], next.Bosses);
        Assert.Equal([met], next.AttacksOf(Unknown));

        File.WriteAllText(_overlay.SettingsPath, """{"BossesMet":[null,{"Boss":2990011,"Attacks":{"1991001":1500}}]}""");
        Assert.Equal([met], Data(Mechanics).AttacksOf(Unknown));
    }

    // An attack that a later version of the file has as another one's takes along what the player gave it, unless that one has
    // its own.
    [Fact]
    public void Names_And_Ticks_Move_With_Their_Attack()
    {
        const int attack = 1_991_001, variant = 1_991_002, other = 1_991_003;
        var mechanics = Data(Mechanics);
        mechanics.Rename([variant], "Hop");
        mechanics.Rename([other], "Skip");
        mechanics.Show([variant, other], true);
        mechanics.Show([attack], false);
        mechanics = Data("""{"mechanics":[{"opens":[1991001,1991002]},{"opens":[1991003]}],"fights":[]}""");
        Assert.Equal(("Hop", false, "Skip", true), (mechanics.Name(attack), mechanics.IsShown(attack), mechanics.Name(other), mechanics.IsShown(other)));
        var saved = new SettingsService(_overlay.SettingsPath).Current;
        Assert.Equal([attack, other], saved.BossAttackNames.Keys.Order());
        Assert.Equal([attack, other], saved.BossAttacksShown.Keys.Order());
    }

    // A name fits: 40 characters at most, never half of one made of two.
    [Fact]
    public void Names_Are_Made_Safe_To_Show()
    {
        Assert.Null(BossMechanics.Clean(null));
        Assert.Null(BossMechanics.Clean(" \u200B\r\n"));
        Assert.Equal("Ab", BossMechanics.Clean("\u202EA\u0000b"));
        Assert.Equal(new string('x', 40), BossMechanics.Clean(new string('x', 41)));
        Assert.Equal(new string('x', 39), BossMechanics.Clean(new string('x', 39) + "\U0001F480"));
        Assert.Equal(new string('x', 38) + "\U0001F480", BossMechanics.Clean(new string('x', 38) + "\U0001F480y"));
        // The box it's typed in cuts at 40 as well.
        Assert.Equal(new string('x', 39), BossMechanics.Clean(new string('x', 39) + "\U0001F480"[..1]));
        Assert.Null(BossMechanics.Clean("\U0001F480"[..1]));
    }

    // The file to pass on: each boss something was changed for, with all his attacks. Another player takes in only the names,
    // or the ticks as well, those left as they are at first too; what isn't in it stays, and attacks they never met join
    // their boss, with his map. Taken back, everything is as it was before, also after a restart.
    [Fact]
    public void A_File_Passes_On_Names_And_Ticks()
    {
        const int met = 1_991_001, Other_Swing = 1_992_001;
        var mine = Data(Mechanics);
        Assert.Empty(mine.Export().Bosses);
        mine.Meet(Unknown, map: 600_151, met, castTime: 1_500);
        mine.Meet(Unknown, map: 600_151, met + 1, castTime: 0);
        mine.Rename([met], "Süß 발");
        mine.Show([met + 1], true);
        var file = Passed(mine.Export());
        Assert.Equal((Unknown, 600_151u, 2), (Assert.Single(file.Bosses).Code, file.Bosses[0].Map, file.Bosses[0].Attacks.Count));
        mine.Show([Stomp], false);
        file = Passed(mine.Export());
        Assert.Equal([Script, Other_Version, Unknown], file.Bosses.Select(static boss => boss.Code));
        Assert.Equal([(Swing, false), (Stomp, false), (Breath, true), (Wave, true)], file.Bosses[0].Attacks.Select(static attack => (attack.Id, attack.Show!.Value)));

        using var friend = new Overlay();
        var theirs = Of(friend);
        theirs.Rename([Breath], "Fire");
        theirs.Show([Breath, Wave], false);
        theirs.Show([Other_Swing], true);
        theirs.Import(file, ticks: false);
        theirs = Of(friend);
        Assert.Equal(("Süß 발", "Fire", "Attack 1991002"), (theirs.Name(met), theirs.Name(Breath), theirs.Name(met + 1)));
        Assert.Equal((true, false, true, false, 600_151u), (theirs.IsShown(met), theirs.IsShown(met + 1), theirs.IsShown(Stomp), theirs.IsShown(Breath), theirs.MapOf(Unknown)));
        theirs.Import(file, ticks: true);
        theirs = Of(friend);
        Assert.Equal((true, true, false, true, true), (theirs.IsShown(met), theirs.IsShown(met + 1), theirs.IsShown(Stomp), theirs.IsShown(Breath), theirs.IsShown(Wave)));
        Assert.Equal(("Fire", true), (theirs.Name(Breath), theirs.IsShown(Other_Swing)));

        using var third = new Overlay();
        theirs = Of(third);
        theirs.Rename([met, Stomp], "Mine");
        theirs.Show([Stomp, Wave], false);
        file.Bosses[0].Attacks[1].Name = "Theirs";
        var undo = theirs.Import(file, ticks: true);
        Assert.Equal(("Süß 발", "Theirs", true), (theirs.Name(met), theirs.Name(Stomp), theirs.IsShown(Wave)));
        Assert.Contains(Unknown, theirs.Bosses);
        undo();
        foreach (var it in new[] { theirs, Of(third) })
        {
            Assert.Equal(("Mine", "Mine", false, false, false), (it.Name(met), it.Name(Stomp), it.IsShown(Stomp), it.IsShown(Wave), it.IsShown(met)));
            Assert.Equal([Script, Other_Version], it.Bosses);
        }

        BossMechanics Of(Overlay overlay) => new(new MemoryStream(Encoding.UTF8.GetBytes(Mechanics)), _resources, new SettingsService(overlay.SettingsPath));

        static BossAttacksFile Passed(BossAttacksFile file)
        {
            using var stream = new MemoryStream();
            BossAttacksFile.Write(stream, file);
            stream.Position = 0;
            return Assert.IsType<BossAttacksFile>(BossAttacksFile.Read(stream));
        }
    }

    // Any other file is refused, a damaged one too, and one past anything the overlay writes: what it made up would stay in the
    // list. What a hand-made one may say is made safe: its names cleaned, a cast time within reason, a part of another attack
    // and an attack without a tick left alone, a variant taken as its attack, whose own entry counts more, wherever it stands.
    [Theory]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("""{"format":"aion2heal-rotation","version":1,"bosses":[{"boss":1,"attacks":[]}]}""")]
    [InlineData("""{"format":"aion2heal-boss-attacks","version":2,"bosses":[{"boss":1,"attacks":[]}]}""")]
    [InlineData("""{"format":"aion2heal-boss-attacks","bosses":[{"boss":1,"attacks":[]}]}""")]
    [InlineData("""{"format":"aion2heal-boss-attacks","version":1,"bosses":[]}""")]
    [InlineData("""{"format":"aion2heal-boss-attacks","version":1,"bosses":null}""")]
    [InlineData("""{"format":"aion2heal-boss-attacks","version":1,"bosses":[null]}""")]
    [InlineData("""{"format":"aion2heal-boss-attacks","version":1,"bosses":[{"boss":1,"attacks":null}]}""")]
    [InlineData("""{"format":"aion2heal-boss-attacks","version":1,"bosses":[{"boss":1,"attacks":[null]}]}""")]
    [InlineData("""{"format":"aion2heal-boss-attacks","version":1,"bosses":[{"attacks":[{"id":1990001}]}]}""")]
    [InlineData("""{"format":"aion2heal-boss-attacks","version":1,"bosses":[{"boss":1,"attacks":[{"id":-1990001}]}]}""")]
    [InlineData("""{"format":"aion2heal-boss-attacks","version":1,"bosses":[{"boss":1,"attacks":[{"id":1990001,"name":"\ud800"}]}]}""")]
    [InlineData("""{"format":"aion2heal-boss-attacks","version":1,"bosses":[{"boss":1,"attacks":[{"id":1990001}]}]""")]
    public void Other_Files_Are_Refused(string json) => Assert.Null(BossAttacksFile.Read(new MemoryStream(Encoding.UTF8.GetBytes(json))));

    [Theory]
    [InlineData(300, 10, 1_990_001, true)]
    [InlineData(301, 1, 1_990_001, false)]
    [InlineData(1, 300, 1_990_001, true)]
    [InlineData(1, 301, 1_990_001, false)]
    [InlineData(101, 30, 1_990_001, false)]
    [InlineData(1, 1, 1_000_000, true)]
    [InlineData(1, 1, 999_999, false)]
    [InlineData(1, 1, 9_999_999, true)]
    [InlineData(1, 1, 10_000_000, false)]
    public void A_File_Past_What_The_Overlay_Writes_Is_Refused(int bosses, int attacks, int from, bool read)
    {
        using var stream = new MemoryStream();
        BossAttacksFile.Write(stream, new BossAttacksFile
        {
            Format = BossAttacksFile.FormatName,
            Version = 1,
            Bosses = [.. Enumerable.Range(1, bosses).Select(code => new BossAttacksFile.Boss { Code = code, Attacks = [.. Enumerable.Range(from, attacks).Select(static id => new BossAttacksFile.Attack { Id = id })] })]
        });
        stream.Position = 0;
        Assert.Equal(read, BossAttacksFile.Read(stream) is not null);
    }

    [Fact]
    public void What_A_Hand_Made_File_Says_Is_Made_Safe()
    {
        var file = BossAttacksFile.Read(new MemoryStream(Encoding.UTF8.GetBytes("""
            {"format":"aion2heal-boss-attacks","version":1,"more":[1],"bosses":[{"boss":2990011,"attacks":[
            {"id":1990003,"name":"\u202E  Jump  \n twice "},{"id":1990004,"name":"Step","show":false},{"id":1991001,"cast":-5,"show":true},{"id":1991002,"cast":2000000000,"name":" "}]}]}
            """)));
        Assert.Equal(["Jump twice", "Step", null, null], file!.Bosses[0].Attacks.Select(static attack => attack.Name));
        var mechanics = Data(Mechanics);
        mechanics.Import(file, ticks: true);
        Assert.Equal(("Jump twice", true, 0), (mechanics.Name(Stomp), mechanics.IsShown(Stomp), new SettingsService(_overlay.SettingsPath).Current.BossAttackNames.GetValueOrDefault(StompStep)?.Length ?? 0));
        Assert.Equal((true, 0, 60_000), (mechanics.IsShown(1_991_001), mechanics.CastTime(1_991_001), mechanics.CastTime(1_991_002)));
        Assert.Equal([Stomp, 1_991_001, 1_991_002], mechanics.AttacksOf(Unknown).Order());
        BossAttacksFile.Attack[] both = [new() { Id = Stomp, Name = "Its own" }, new() { Id = StompRight, Name = "The variant's" }];
        foreach (var attacks in new[] { both, [.. both.Reverse()] })
        {
            mechanics.Import(new BossAttacksFile { Bosses = [new() { Code = Unknown, Attacks = [.. attacks] }] }, ticks: false);
            Assert.Equal("Its own", mechanics.Name(Stomp));
        }
    }

    private BossMechanics Data(string json) => new(new MemoryStream(Encoding.UTF8.GetBytes(json)), _resources, new SettingsService(_overlay.SettingsPath));

    private NextMechanicViewModel Frame(string? mechanics = null) => Frame(Data(mechanics ?? Mechanics));

    // The frame's view model, listening.
    private static NextMechanicViewModel Frame(BossMechanics mechanics, SettingsFlyoutViewModel? settings = null)
    {
        BossCasts.Listen(mechanics.Openers);
        return new NextMechanicViewModel(new WinDivertCaptureService(new ProcessPortDiscoveryService()), mechanics, settings);
    }

    private static void Add(Step step, int skill, long at, int value = 0, int entity = Boss, int code = Script, double hp = 100) =>
        BossCasts.Add(new BossCasts.Cast(step, entity, code, IsBoss: entity != Helper, skill, Now + at, value, hp));

    private static NextMechanic? Read(NextMechanicViewModel frame, long at)
    {
        frame.ProcessUiFrame(Now + at);
        return frame.Shown;
    }
}
