using System.Collections;
using System.Globalization;
using System.Text.RegularExpressions;
using Cloris.Aion2Flow.Localization;
using Cloris.Aion2Flow.Resources.Catalog;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Settings;

namespace Cloris.Aion2Flow.Tests.Resources;

public sealed partial class LocalizationServicesTests
{
    // Every text of the English interface in each other language, with the same placeholders.
    [Theory]
    [InlineData(LanguageService.German)]
    [InlineData(LanguageService.Korean)]
    [InlineData(LanguageService.TraditionalChinese)]
    public void Every_Language_Has_Every_Text_With_Its_Placeholders(string language)
    {
        var neutral = Strings.ResourceManager.GetResourceSet(CultureInfo.InvariantCulture, createIfNotExists: true, tryParents: true)!;
        var translated = Strings.ResourceManager.GetResourceSet(CultureInfo.GetCultureInfo(language), createIfNotExists: true, tryParents: false)!;

        foreach (DictionaryEntry entry in neutral)
        {
            var key = (string)entry.Key;
            var text = translated.GetString(key);
            Assert.False(string.IsNullOrWhiteSpace(text), $"{key} has no {language} text");
            Assert.True(Placeholders((string)entry.Value!).SequenceEqual(Placeholders(text!)), $"{key}: placeholders differ in {language}");
        }
    }

    [Fact]
    public void German_Interface_And_Game_Names_Follow_The_Language()
    {
        var languageService = new LanguageService();
        try
        {
            languageService.SetLanguage(LanguageService.German);
            using var localization = new LocalizationService(languageService);
            using var resources = new GameResourceService(languageService);

            Assert.Equal("Bereit", localization["Status_Ready"]);
            Assert.Equal("Beschwörer", localization["CharacterClass_Elementalist"]);
            Assert.True(resources.TryResolveNpcCatalogEntry(2320171, out var berk));
            Assert.Equal("Vollendete Berk", berk.Name);
        }
        finally
        {
            languageService.SetLanguage(LanguageService.English);
            CombatResourceRegistry.LoadSkillMap(LanguageService.English);
        }
    }

    // The saved language from the start, set on the thread as SetLanguage does (which then changes nothing); one the app
    // doesn't have, or none, leaves the Windows language.
    [Fact]
    public void The_Saved_Language_Is_There_From_The_Start()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"aion2heal-language-{Guid.NewGuid():N}");
        var (thread, process) = (CultureInfo.CurrentUICulture, CultureInfo.DefaultThreadCurrentUICulture);
        try
        {
            var settings = new SettingsService(Path.Combine(folder, "settings.json"));
            settings.Update(static s => s.Language = LanguageService.English);
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(LanguageService.German);
            var english = new LanguageService(settings);

            Assert.Equal(LanguageService.English, english.CurrentLanguage);
            Assert.Equal((LanguageService.English, LanguageService.English), (CultureInfo.CurrentUICulture.Name, CultureInfo.DefaultThreadCurrentUICulture?.Name));
            Assert.False(english.SetLanguage(LanguageService.English));

            foreach (var other in (string?[])["fr-FR", " en-US", "", null])
            {
                settings.Update(s => s.Language = other);
                CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(LanguageService.German);
                Assert.Equal(LanguageService.German, new LanguageService(settings).CurrentLanguage);
            }
        }
        finally
        {
            (CultureInfo.CurrentUICulture, CultureInfo.DefaultThreadCurrentUICulture) = (thread, process);
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    private static string[] Placeholders(string text) => [.. PlaceholderPattern().Matches(text).Select(static m => m.Value).Order(StringComparer.Ordinal)];

    [GeneratedRegex(@"\{\d+(:[^}]*)?\}")]
    private static partial Regex PlaceholderPattern();

    [Fact]
    public void LocalizationService_Indexer_Updates_When_Language_Changes()
    {
        var languageService = new LanguageService();
        languageService.SetLanguage(LanguageService.English);
        languageService.SetLanguage(LanguageService.TraditionalChinese);
        using var localization = new LocalizationService(languageService);

        Assert.Equal("就緒", localization["Status_Ready"]);

        var changed = languageService.SetLanguage(LanguageService.English);

        Assert.True(changed);
        Assert.Equal("Ready", localization["Status_Ready"]);
    }

    [Fact]
    public void GameResourceService_Reloads_Skill_And_Npc_Names_When_Language_Changes()
    {
        try
        {
            var languageService = new LanguageService();
            languageService.SetLanguage(LanguageService.English);
            languageService.SetLanguage(LanguageService.Korean);
            using var resources = new GameResourceService(languageService);

            var koSkills = ResourceCatalog.Load(ResourceLanguage.Korean).Skills;
            var enSkills = ResourceCatalog.Load(ResourceLanguage.English).Skills;
            var koCatalog = ResourceCatalog.Load(ResourceLanguage.Korean).NpcCatalog;
            var enCatalog = ResourceCatalog.Load(ResourceLanguage.English).NpcCatalog;
            var koServerNames = ResourceCatalog.Load(ResourceLanguage.Korean).ServerNames;
            var enServerNames = ResourceCatalog.Load(ResourceLanguage.English).ServerNames;

            Assert.True(koSkills.TryGetValue(2011101, out var koSkill));
            Assert.True(enSkills.TryGetValue(2011101, out var enSkill));
            Assert.NotEqual(koSkill.Name, enSkill.Name);

            Assert.True(koCatalog.TryGetValue(2000002, out var koNpc));
            Assert.True(enCatalog.TryGetValue(2000002, out var enNpc));
            Assert.NotEqual(koNpc.Name, enNpc.Name);

            Assert.True(koServerNames.TryGetValue(1001, out var koServer));
            Assert.True(enServerNames.TryGetValue(1001, out var enServer));
            Assert.NotEqual(koServer.ServerName, enServer.ServerName);

            Assert.Equal(koSkill.Name, resources.ResolveSkillName(2011101));
            Assert.True(resources.TryResolveNpcCatalogEntry(2000002, out var initialNpc));
            Assert.Equal(koNpc.Name, initialNpc.Name);
            Assert.Equal(koServer.ServerName, resources.ResolveServerName(1001));
            Assert.Equal(koServer.ShortServerName, resources.ResolveShortServerName(1001));

            string? changedLanguage = null;
            resources.ResourcesChanged += (_, language) => changedLanguage = language;

            var switched = languageService.SetLanguage(LanguageService.English);

            Assert.True(switched);
            Assert.Equal(LanguageService.English, changedLanguage);
            Assert.Equal(enSkill.Name, resources.ResolveSkillName(2011101));
            Assert.True(resources.TryResolveNpcCatalogEntry(2000002, out var updatedNpc));
            Assert.Equal(enNpc.Name, updatedNpc.Name);
            Assert.Equal(enServer.ServerName, resources.ResolveServerName(1001));
            Assert.Equal(enServer.ShortServerName, resources.ResolveShortServerName(1001));
        }
        finally
        {
            CombatResourceRegistry.LoadSkillMap(LanguageService.English);
        }
    }

    [Theory]
    [InlineData(100014, "Fire Spirit: Basic Attack", "ICON_EL_SKILL_010.webp")]
    [InlineData(100018, "Fire Spirit: Basic Attack", "ICON_EL_SKILL_010.webp")]
    [InlineData(100024, "Water Spirit: Basic Attack", "ICON_EL_SKILL_011.webp")]
    [InlineData(100028, "Water Spirit: Basic Attack", "ICON_EL_SKILL_011.webp")]
    [InlineData(100034, "Wind Spirit: Basic Attack", "ICON_EL_SKILL_012.webp")]
    [InlineData(100048, "Earth Spirit: Basic Attack", "ICON_EL_SKILL_013.webp")]
    [InlineData(17040257, "Divine Punishment", "ICON_CL_SKILL_005.webp")]
    [InlineData(170402571, "Divine Punishment", "ICON_CL_SKILL_005.webp")]
    [InlineData(16030047, "Earth Tremor", "ICON_EL_SKILL_003.webp")]
    [InlineData(160300471, "Earth Tremor", "ICON_EL_SKILL_003.webp")]
    [InlineData(17440047, "Noble Aura", "ICON_CL_SKILL_046.webp")]
    [InlineData(17730001, "Empyrean Lord's Grace", "ICON_CL_SKILL_Passive_012.webp")]
    [InlineData(3001110, "Theostone: Charna's Root", "Icon_Item_Usable_Godstone_WP_r_004.webp")]
    [InlineData(30011101, "Theostone: Charna's Root", "Icon_Item_Usable_Godstone_WP_r_004.webp")]
    [InlineData(3000122, "Theostone: Charna's Acumen", "Icon_Item_Usable_Godstone_WP_r_016.webp")]
    [InlineData(17270040, "Salvation", "ICON_CL_SKILL_026.webp")]
    [InlineData(17270047, "Salvation", "ICON_CL_SKILL_026.webp")]
    [InlineData(17280010, "Power Burst", "ICON_CL_SKILL_027.webp")]
    [InlineData(17290000, "Absolution", "ICON_CL_SKILL_028.webp")]
    [InlineData(17420010, "Yustiel's Power", "ICON_CL_SKILL_042.webp")]
    [InlineData(1227237, "Attack", "ICON_TE_SKILL_001.webp")]
    [InlineData(1227265, "Wraith Surge", "ICON_TE_SKILL_001.webp")]
    [InlineData(1607415, "Attack", "ICON_TE_SKILL_001.webp")]
    [InlineData(1607400, "Attack", "ICON_TE_SKILL_001.webp")]
    [InlineData(18160000, "Tempest's Call", "ICON_CH_SKILL_026.webp")]
    [InlineData(18160040, "Tempest's Call", "ICON_CH_SKILL_026.webp")]
    [InlineData(181600401, "Tempest's Call", "ICON_CH_SKILL_026.webp")]
    [InlineData(18160041, "Tempest's Call", "ICON_CH_SKILL_026.webp")]
    // Variants the game data doesn't know: their family's skill.
    [InlineData(11440038, "Upward Strike", "ICON_TE_SKILL_016.webp")]
    [InlineData(14080147, "Burst Arrow", "ICON_RA_SKILL_008.webp")]
    [InlineData(17800011, "Radiant Benediction", "ICON_CL_SKILL_Passive_007.webp")]
    public void GameResourceService_Resolves_Display_Names_And_Icons(int skillCode, string expectedName, string expectedIcon)
    {
        try
        {
            var languageService = new LanguageService();
            languageService.SetLanguage(LanguageService.English);
            languageService.SetLanguage(LanguageService.TraditionalChinese);
            using var resources = new GameResourceService(languageService);

            Assert.Equal(expectedName, resources.ResolveSkillName(skillCode));
            Assert.Equal(expectedIcon, resources.ResolveSkillIconAssetName(skillCode));
        }
        finally
        {
            CombatResourceRegistry.LoadSkillMap(LanguageService.English);
        }
    }

    // Of a basic attack family, of a family with no skill, and effects' numbers, also two of monsters' skills (1803013, and
    // 1980410, which the data doesn't know) that read like codes of Bolt Crush and Lightweight: no skill to name them after.
    [Theory]
    [InlineData(11000038)]
    [InlineData(12396505)]
    [InlineData(114400381)]
    [InlineData(18030131)]
    [InlineData(19804103)]
    public void GameResourceService_Keeps_The_Number_Of_A_Code_Of_No_Known_Skill(int skillCode)
    {
        using var resources = new GameResourceService(new LanguageService());

        Assert.Equal(skillCode.ToString(CultureInfo.InvariantCulture), resources.ResolveSkillName(skillCode));
        Assert.Null(resources.ResolveSkillIconAssetName(skillCode));
        Assert.False(resources.IsPlayerProfessionSkill(skillCode));
    }

    [Fact]
    public void GameResourceService_Resolves_RowBase_For_SameFamily_Skill()
    {
        var languageService = new LanguageService();
        languageService.SetLanguage(LanguageService.TraditionalChinese);
        using var resources = new GameResourceService(languageService);

        Assert.Equal(13_160_000, resources.ResolveBaseSkillIdForCode(13_160_007));
        Assert.Equal(13_160_000, resources.ResolveBaseSkillIdForCode(13_160_000));
    }

    [Theory]
    [InlineData(11_250_000, true)]
    [InlineData(11_250_010, true)]
    [InlineData(17_800_011, true)]
    [InlineData(2_210_103, false)]
    [InlineData(3_001_110, false)]
    public void GameResourceService_Identifies_Player_Profession_Skills(int skillCode, bool expected)
    {
        var languageService = new LanguageService();
        languageService.SetLanguage(LanguageService.TraditionalChinese);
        using var resources = new GameResourceService(languageService);

        Assert.Equal(expected, resources.IsPlayerProfessionSkill(skillCode));
    }

    [Theory]
    [InlineData(12130030, "Poach")]
    [InlineData(12780001, "Fury")]
    [InlineData(2210103, "Speed Scroll")]
    [InlineData(11190000, "Leaping Slam")]
    [InlineData(13130000, "Insignia Explosion")]
    [InlineData(13050000, "Flash Slice")]
    public void GameResourceService_Resolves_Runtime_Aura_And_Cooldown_RowBase_Ids(int resourceId, string expectedName)
    {
        try
        {
            var languageService = new LanguageService();
            languageService.SetLanguage(LanguageService.English);
            languageService.SetLanguage(LanguageService.TraditionalChinese);
            using var resources = new GameResourceService(languageService);

            Assert.Equal(expectedName, resources.ResolveSkillName(resourceId));
        }
        finally
        {
            CombatResourceRegistry.LoadSkillMap(LanguageService.English);
        }
    }
}
