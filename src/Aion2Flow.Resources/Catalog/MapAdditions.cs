namespace Cloris.Aion2Flow.Resources.Catalog;

// Maps the packs lack (the Steam data of 18 Nov 2026): Season 2's, and some there were before. Their numbers are what the game
// announces (0x2136), listed by the open-source meter aion2-combat-meter (mgauna-ar); three of them are in the user's recordings.
// To be dropped with packs made from Season 2 (16 Dec 2026) on.
internal static class MapAdditions
{
    // The maps From to To are named like Like, one the packs have.
    private static readonly (uint From, uint To, uint Like)[] Alike =
    [
        // The Abyss Corridor.
        (503_007, 503_010, 503_001), (504_007, 504_014, 504_001),
        // Krao Cave, Urugugu Canyon, the Fire Temple, Draupnir, Dying Dramata's Nest, the Deus Research Base, Shattered Arkanis.
        (600_003, 600_003, 600_001), (600_014, 600_014, 600_011), (600_024, 600_024, 600_021), (600_034, 600_034, 600_031),
        (600_043, 600_049, 600_041), (600_052, 600_059, 600_051), (600_062, 600_069, 600_061),
        // The Submerged Life Temple, then the last three again.
        (610_014, 610_019, 610_011), (610_041, 610_043, 610_044), (610_051, 610_053, 610_052), (610_061, 610_063, 610_062),
    ];

    // A name the packs have stays.
    public static void Apply(string language, Dictionary<uint, string> maps)
    {
        maps.TryAdd(190, language == ResourceLanguage.Korean ? "어비스 아웃랜드" : "Abyss Outland");
        // The Shugo Festival's two new games, for both sides.
        // ponytail: in English everywhere; the German patch notes name two games, but not which is which.
        foreach (var (map, name) in new[] { (500_052u, "On Thin Ice"), (510_047u, "On Thin Ice"), (500_053u, "Shugo's Dilemma"), (510_048u, "Shugo's Dilemma") })
            maps.TryAdd(map, name);
        foreach (var (from, to, like) in Alike)
        {
            for (var map = from; map <= to; map++)
                maps.TryAdd(map, maps[like]);
        }
    }
}
