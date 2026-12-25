namespace Cloris.Aion2Flow.Resources.Catalog;

// Skills the game renamed after the packs were made (the Steam data of 18 Nov 2026); to be dropped with packs made from
// Season 2 (16 Dec 2026) on.
internal static class SkillRenames
{
    public static void Apply(string language, Dictionary<int, string> skillNames)
    {
        // Season 2 made the Chanter's Sprint Mantra into Tempest's Call, under the same codes. Its parts (…1, …2) kept the old
        // name in the game, but only fights from before Season 2 have them, and the Buffs tab joins a buff's parts by name.
        var tempestsCall = language switch
        {
            ResourceLanguage.German => "Sturmzauber",
            ResourceLanguage.Korean => "폭풍의 주문",
            _ => "Tempest's Call"
        };
        foreach (var skillId in skillNames.Keys.Where(static skillId => skillId / 10_000 == 1816).ToArray())
            skillNames[skillId] = tempestsCall;
    }
}
