using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.ViewModels;
using Overlay = Cloris.Aion2Flow.Tests.Services.MeterShownTests.Overlay;

namespace Cloris.Aion2Flow.Tests.Services;

// The settings' list of the bosses' attacks (build 156, BossAttacksViewModel), with the attacks the overlay comes with. It
// opens no window; BossAttacksWindowTests shows it, NextMechanicTests has what BossMechanics keeps and passes on.
public sealed class BossAttacksTests : IDisposable
{
    // Eternal Ludra on hard; her stomp and her helpers', one thing to the player; her plain swing. An attack of Manager
    // Nasium's that nobody has a name for. And bosses the game has no NPC of, from Unknown on.
    private const int Ludra = 2_300_290, Stomp = 1_803_140, HelpersStomp = 1_803_310, Swing = 1_803_050, Nameless = 1_606_140, Unknown = 9_990_001;
    private readonly Overlay _overlay = new();
    private readonly LanguageService _language = new();
    private readonly GameResourceService _resources;
    private readonly LocalizationService _localization;
    private readonly BossMechanics _mechanics;

    public BossAttacksTests()
    {
        _language.SetLanguage(LanguageService.English);
        _resources = new GameResourceService(_language);
        _localization = new LocalizationService(_language);
        _mechanics = BossMechanics.Load(_resources, new SettingsService(_overlay.SettingsPath));
    }

    public void Dispose()
    {
        _localization.Dispose();
        _resources.Dispose();
        _overlay.Dispose();
    }

    // By kind of dungeon, dungeon and boss, the bosses in the order they're killed in, each once with all his versions'
    // attacks; dungeons and bosses without a known attack aren't there. Closed at first. In the overlay's language.
    [Fact]
    public void Lists_The_Bosses_By_Kind_Dungeon_And_Kill_Order()
    {
        using var list = new BossAttacksViewModel(_mechanics, _resources, _localization);
        Assert.Equal(["Expedition", "Transcendence", "Sanctuary", "Other places"], list.Kinds.Select(static kind => kind.Name));
        Assert.Equal(["Krao Cave", "Urugugu Canyon", "Fire Temple", "Draupnir", "Vakron Sky Island", "Ferocious Horn Den", "Dying Dramata's Nest", "Cradle of Nihility"], Places(0));
        Assert.Equal(["Deus Research Base", "Shattered Arkanis", "Submerged Life Temple"], Places(1));
        Assert.Equal(["Abyssal Forge: Ludra", "Corroded Decontamination Facility"], Places(2));
        Assert.Equal(["Nightmare", "Sanctum of Loathing", "Chaotic Lower Reshanta", "Beritra Air Raid", "Accursed Sword"], Places(3));
        Assert.Equal(["Gelcos", "Nazmun", "Atiel"], Bosses("Deus Research Base"));
        Assert.Equal(["Central Abyss Fusion Reactor", "Isolation Specialist Rahu", "Abyssal Wings Ketu", "Eternal Ludra"], Bosses("Abyssal Forge: Ludra"));
        Assert.Equal(["Multiverse Veltiras", "Solemn Valkan", "Afflicted Bakarma"], Bosses("Cradle of Nihility"));
        var places = list.Kinds.SelectMany(static kind => kind.Places).ToArray();
        var bosses = places.SelectMany(static place => place.Bosses).ToArray();
        Assert.Equal(_mechanics.Bosses.Select(_resources.ResolveNpcName).Distinct().Order(), bosses.Select(static boss => boss.Name).Order());
        Assert.All(bosses, boss => Assert.Equal(_mechanics.Bosses.Where(code => _resources.ResolveNpcName(code) == boss.Name).SelectMany(_mechanics.AttacksOf).Distinct().Order(),
            boss.Rows.SelectMany(static row => row.Keys).Order()));
        // Two attacks of one boss with one name are one row: meant so for these and for no others.
        Assert.Equal(["1802500 1802501", "1802710 1802715", "1803140 1803310", "1803160 1803165"],
            bosses.SelectMany(static boss => boss.Rows).Where(static row => row.Keys.Length > 1).Select(static row => string.Join(' ', row.Keys)).Distinct().Order());
        Assert.DoesNotContain(places, static place => place.IsExpanded);
        Assert.DoesNotContain(bosses, static boss => boss.IsExpanded);

        _language.SetLanguage(LanguageService.German);
        Assert.Equal(["Expedition", "Transzendenz", "Weihestätte", "Andere Orte"], list.Kinds.Select(static kind => kind.Name));
        Assert.Equal("Forschungsbasis Deus", Places(1).First());

        IEnumerable<string> Places(int kind) => list.Kinds[kind].Places.Select(static place => place.Name);

        IEnumerable<string> Bosses(string dungeon) => list.Kinds.SelectMany(static kind => kind.Places).Single(place => place.Name == dungeon).Bosses.Select(static boss => boss.Name);
    }

    // An attack's row: its name with its number beside it, or the number in the name; the hover text has the number, the
    // original name once it's renamed, and other bosses it's an attack of. Two that are one thing to the player are one row,
    // renamed and ticked as one. The ones ticked at first stand first, then the plain ones, last those that are just a number,
    // each by name.
    [Fact]
    public void A_Row_Is_One_Attack_To_The_Player()
    {
        using var list = new BossAttacksViewModel(_mechanics, _resources, _localization);
        var ludra = Boss(list, "Eternal Ludra");
        var stomp = ludra.Rows.Single(static row => row.Keys.Contains(Stomp));
        Assert.Equal([Stomp, HelpersStomp], stomp.Keys);
        Assert.Equal(("Stomp: jump twice", Stomp.ToString(), $"Number: {Stomp}, {HelpersStomp}", true), (stomp.Name, stomp.Number, stomp.Tip, stomp.IsShown));
        var swing = ludra.Rows.Single(static row => row.Keys.Contains(Swing));
        Assert.Equal(("Cleave on the tank", Swing.ToString(), $"Number: {Swing}", false), (swing.Name, swing.Number, swing.Tip, swing.IsShown));
        var nasium = Boss(list, "Manager Nasium");
        Assert.Equal(($"Attack {Nameless}", null, $"Number: {Nameless}", false), (nasium.Rows[^1].Name, nasium.Rows[^1].Number, nasium.Rows[^1].Tip, nasium.Rows[^1].IsShown));
        var wall = ludra.Rows.Single(static row => row.Keys is [1_801_951]);
        Assert.Equal(["Number: 1801951", "Also an attack of: Abyssal Wings Ketu. The tick and the name count there too."], wall.Tip.Split(Environment.NewLine));
        Assert.All([ludra, nasium], static boss => Assert.Equal(
            boss.Rows.OrderByDescending(static row => row.IsShown).ThenBy(static row => row.Number is null).ThenBy(static row => row.Name, StringComparer.CurrentCulture), boss.Rows));
        Assert.Equal((true, false), (ludra.Rows[0].IsShown, ludra.Rows[^1].IsShown));

        List<string?> told = [];
        stomp.PropertyChanged += (_, e) => told.Add(e.PropertyName);
        stomp.Rename("Hop!");
        Assert.Equal([string.Empty], told);
        Assert.Equal(("Hop!", "Hop!", "Hop!"), (stomp.Name, _mechanics.Name(Stomp), _mechanics.Name(HelpersStomp)));
        Assert.Equal(["Original name: Stomp: jump twice"], stomp.Tip.Split(Environment.NewLine).Skip(1));
        stomp.IsShown = false;
        Assert.Equal((false, false), (_mechanics.IsShown(Stomp), _mechanics.IsShown(HelpersStomp)));
        stomp.Rename("");
        Assert.Equal("Stomp: jump twice", stomp.Name);
        Assert.Same(ludra, Boss(list, "Eternal Ludra"));
    }

    // A boss's buttons and how many of his attacks are ticked, of how many: all the overlay knows, also one no recorded fight
    // has, as it's always broken off (Atiel's Morphic World). Another boss's stay as they are, but for the one they share.
    [Fact]
    public void A_Boss_Has_All_His_Attacks_Ticked_None_Or_As_At_First()
    {
        using var list = new BossAttacksViewModel(_mechanics, _resources, _localization);
        var (ludra, ketu) = (Boss(list, "Eternal Ludra"), Boss(list, "Abyssal Wings Ketu"));
        var (first, others) = (ludra.Count, ketu.Count);
        var ticked = ludra.Rows.Count(static row => row.IsShown);
        Assert.Equal($"{ticked}/{ludra.Rows.Count}", first);
        Assert.InRange(ticked, 20, ludra.Rows.Count - 1);
        List<string?> told = [];
        ludra.PropertyChanged += (_, e) => told.Add(e.PropertyName);
        ludra.ClearAllCommand.Execute(null);
        Assert.Equal((1, $"0/{ludra.Rows.Count}"), (told.Count(static name => name == nameof(BossAttacksBoss.Count)), ludra.Count));
        Assert.Equal($"{int.Parse(others.Split('/')[0]) - 1}/{ketu.Rows.Count}", ketu.Count);
        ludra.SelectAllCommand.Execute(null);
        Assert.Equal($"{ludra.Rows.Count}/{ludra.Rows.Count}", ludra.Count);
        ludra.ResetCommand.Execute(null);
        Assert.Equal((first, others), (ludra.Count, ketu.Count));
        Assert.True(_mechanics.IsShown(1_801_530));
        Boss(list, "Atiel").ClearAllCommand.Execute(null);
        Assert.False(_mechanics.IsShown(1_801_530));
    }

    // Attacks that come up in a fight join the list while it's open, and what was open stays so: a new one of a boss it has,
    // and a boss it doesn't have, in the dungeon he was met in (known by its map's number or its name), behind its bosses; a
    // place of its own for one met elsewhere, without the map's difficulty, and one for those whose map wasn't known. While a
    // name is being typed the list stays as it is, and what's new joins it afterwards.
    [Fact]
    public void Attacks_Met_Join_Their_Boss_And_His_Place()
    {
        using var list = new BossAttacksViewModel(_mechanics, _resources, _localization);
        var (place, ludra) = (Place(list, "Abyssal Forge: Ludra"), Boss(list, "Eternal Ludra"));
        (place.IsExpanded, ludra.IsExpanded) = (true, true);
        _mechanics.Meet(Ludra, map: 600_083, 1_991_001, castTime: 2_000);
        Assert.NotSame(ludra, Boss(list, "Eternal Ludra"));
        Assert.Equal((true, true, false), (Place(list, "Abyssal Forge: Ludra").IsExpanded, Boss(list, "Eternal Ludra").IsExpanded, Boss(list, "Abyssal Wings Ketu").IsExpanded));
        Assert.True(Boss(list, "Eternal Ludra").Rows.Single(static row => row.Name == "Attack 1991001").IsShown);

        _mechanics.Meet(Unknown, map: 600_151, 1_991_002, castTime: 0);
        _mechanics.Meet(Unknown + 1, map: 610_051, 1_991_003, castTime: 0);
        _mechanics.Meet(Unknown + 2, map: 910_031, 1_991_004, castTime: 0);
        _mechanics.Meet(Unknown + 3, map: 910_011, 1_991_005, castTime: 0);
        _mechanics.Meet(Unknown + 4, map: 0, 1_991_006, castTime: 0);
        Assert.Equal(["Cradle of Nihility", "Citadel of the Fallen Daeva"], list.Kinds[0].Places.Select(static place => place.Name).TakeLast(2));
        Assert.Equal(["Gelcos", "Nazmun", "Atiel", $"NPC-{Unknown + 1}"], Place(list, "Deus Research Base").Bosses.Select(static boss => boss.Name));
        Assert.Equal(["Watchful Raptor Dodori", "Featherstorm Duduri", $"NPC-{Unknown + 2}"], Place(list, "Sanctum of Loathing").Bosses.Select(static boss => boss.Name));
        Assert.Equal(["Accursed Sword", "Nightmare Altar", "Unknown place"], list.Kinds[3].Places.Select(static place => place.Name).TakeLast(3));
        Assert.Equal("0/1", Place(list, "Unknown place").Bosses.Single().Count);
        _mechanics.Meet(Unknown + 4, map: 910_012, 1_991_006, castTime: 0);
        Assert.Equal([$"NPC-{Unknown + 3}", $"NPC-{Unknown + 4}"], Place(list, "Nightmare Altar").Bosses.Select(static boss => boss.Name));
        Assert.Equal("Nightmare Altar", list.Kinds[3].Places[^1].Name);

        // A plain attack the file has makes no new boss (Durvati's Poison Fluid); once he has another, it's his too.
        _mechanics.Meet(Unknown + 5, map: 600_151, Swing, castTime: 0);
        Assert.DoesNotContain(Unknown + 5, _mechanics.Bosses);
        _mechanics.Meet(Unknown + 5, map: 600_151, Stomp, castTime: 0);
        _mechanics.Meet(Unknown + 5, map: 600_151, Swing, castTime: 0);
        Assert.Equal([Swing, Stomp], _mechanics.AttacksOf(Unknown + 5).Order());

        var before = list.Kinds;
        list.IsHeld = true;
        _mechanics.Meet(Unknown + 6, map: 152_006, 1_991_007, castTime: 0);
        _mechanics.Meet(Unknown + 7, map: 152_009, 1_991_008, castTime: 0);
        Assert.Same(before, list.Kinds);
        list.IsHeld = false;
        Assert.Equal([$"NPC-{Unknown + 6}"], Place(list, "Deserter Encampment Treasure Storage").Bosses.Select(static boss => boss.Name));
        // In German the place itself stands in a bracket there.
        _language.SetLanguage(LanguageService.German);
        Assert.Equal([$"NPC-{Unknown + 7}"], Place(list, "Schatzkammer (Versteck der Abtrünnigen)").Bosses.Select(static boss => boss.Name));
    }

    // The file to pass on: none before anything was changed; its bosses are named in the question, each once.
    [Fact]
    public void Passes_On_What_Was_Changed()
    {
        using var list = new BossAttacksViewModel(_mechanics, _resources, _localization);
        Assert.Null(list.Export());
        Boss(list, "Eternal Ludra").Rows[0].IsShown = false;
        Boss(list, "Gelcos").Rows[0].Rename("First");
        var file = Assert.IsType<BossAttacksFile>(list.Export());
        Assert.Equal(["Eternal Ludra", "Gelcos"], list.BossesIn(file).Split(", ").Order());

        using var friend = new Overlay();
        var theirs = BossMechanics.Load(_resources, new SettingsService(friend.SettingsPath));
        using var other = new BossAttacksViewModel(theirs, _resources, _localization);
        var before = other.Kinds;
        other.Import(file, ticks: true);
        Assert.Same(before, other.Kinds);
        Assert.Equal((false, "First"), (Boss(other, "Eternal Ludra").Rows[0].IsShown, Boss(other, "Gelcos").Rows.Single(static row => row.Name == "First").Name));
        file.Bosses.AddRange(Enumerable.Range(Unknown, 11).Select(static code => new BossAttacksFile.Boss { Code = code }));
        Assert.EndsWith($", NPC-{Unknown + 7}, … (13)", list.BossesIn(file));
    }

    // All versions of a boss go together, as each may have attacks the others don't (Talisra of the Void). A boss changed only
    // at an attack he shares with another one has just that one in the file, so whoever takes it in keeps their choice for him.
    // One number of a row is enough for the whole row. With every attack changed it's still a file the overlay reads.
    [Fact]
    public void A_File_Has_What_Was_Meant()
    {
        const int wall = 1_801_951;
        using var list = new BossAttacksViewModel(_mechanics, _resources, _localization);
        var talisra = Boss(list, "Talisra of the Void");
        talisra.Rows.Single(static row => row.Keys is [1_801_596]).IsShown = false;
        Assert.Equal(talisra.Rows.SelectMany(static row => row.Keys).Order(), Ids("Talisra of the Void"));
        talisra.ResetCommand.Execute(null);
        Boss(list, "Abyssal Wings Ketu").ClearAllCommand.Execute(null);
        Assert.Equal([wall], Ids("Eternal Ludra"));
        Assert.Equal(Boss(list, "Abyssal Wings Ketu").Rows.SelectMany(static row => row.Keys).Order(), Ids("Abyssal Wings Ketu"));

        using var friend = new Overlay();
        var theirs = BossMechanics.Load(_resources, new SettingsService(friend.SettingsPath));
        theirs.Show([Stomp], false);
        theirs.Import(list.Export()!, ticks: true);
        Assert.Equal((false, false, true), (theirs.IsShown(Stomp), theirs.IsShown(wall), theirs.IsShown(HelpersStomp)));
        theirs.Import(new BossAttacksFile { Bosses = [new() { Code = Ludra, Attacks = [new() { Id = HelpersStomp, Name = "Hop!", Show = false }] }] }, ticks: true);
        Assert.Equal(("Hop!", "Hop!", false), (theirs.Name(Stomp), theirs.Name(HelpersStomp), theirs.IsShown(HelpersStomp)));

        foreach (var boss in list.Kinds.SelectMany(static kind => kind.Places).SelectMany(static place => place.Bosses))
            boss.SelectAllCommand.Execute(null);
        var file = list.Export()!;
        Assert.Equal(_mechanics.Bosses.Order(), file.Bosses.Select(static boss => boss.Code).Order());
        using var stream = new MemoryStream();
        BossAttacksFile.Write(stream, file);
        stream.Position = 0;
        Assert.Equal(file.Bosses.Sum(static boss => boss.Attacks.Count), BossAttacksFile.Read(stream)?.Bosses.Sum(static boss => boss.Attacks.Count));

        IEnumerable<int> Ids(string name) => list.Export()!.Bosses.Where(boss => boss.Name == name).SelectMany(static boss => boss.Attacks).Select(static attack => attack.Id).Distinct().Order();
    }

    private static BossAttacksPlace Place(BossAttacksViewModel list, string name) => list.Kinds.SelectMany(static kind => kind.Places).Single(place => place.Name == name);

    private static BossAttacksBoss Boss(BossAttacksViewModel list, string name) => list.Kinds.SelectMany(static kind => kind.Places).SelectMany(static place => place.Bosses).Single(boss => boss.Name == name);
}
