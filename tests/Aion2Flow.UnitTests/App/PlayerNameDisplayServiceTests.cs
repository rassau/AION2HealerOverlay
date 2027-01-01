using Cloris.Aion2Flow.SceneRuntime.Identity;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.Tests.SceneRuntime;
using Cloris.Aion2Flow.ViewModels;

namespace Cloris.Aion2Flow.Tests.App;

public sealed class PlayerNameDisplayServiceTests
{
    [Fact]
    public void FormatAnonymousName_UsesLocalizedClassAndOrdinal()
    {
        var language = new LanguageService();
        language.SetLanguage(LanguageService.TraditionalChinese);
        using var localization = new LocalizationService(language);
        var settings = CreateSettings();
        using var display = new PlayerNameDisplayService(settings, localization);

        Assert.Equal("精靈星 2", display.FormatAnonymousName(CharacterClass.Elementalist, 2));
        Assert.Equal("玩家 1", display.FormatAnonymousName(null, 1));
    }

    [Fact]
    public void DisplayOptions_RaiseDisplayChanged()
    {
        var language = new LanguageService();
        language.SetLanguage(LanguageService.TraditionalChinese);
        using var localization = new LocalizationService(language);
        var settings = CreateSettings();
        using var display = new PlayerNameDisplayService(settings, localization);
        var count = 0;
        display.DisplayChanged += (_, _) => count++;

        display.ShowPlayerNames = false;
        display.ShowPlayerNames = false;
        display.ShowShortServerName = true;
        display.ServerNamesByFrame = new Dictionary<string, AggroColumnMode> { [SettingsFlyoutViewModel.MapKey] = AggroColumnMode.Show };
        display.HomeServerId = 1001;
        display.HomeServerId = 1001;
        display.ShowLegionName = true;
        display.SelfMarkerDisplayMode = PlayerSelfMarkerDisplayMode.Always;
        display.TintPlayerNamesByFaction = false;
        display.TintPlayerNamesByFaction = true;
        language.SetLanguage(LanguageService.English);

        Assert.Equal(9, count);
    }

    [Fact]
    public void FormatPcName_AppendsConfiguredMetadata_WhenNamesAreVisible()
    {
        var builder = new SceneIdentityScopeBuilder();
        builder.AddPcMetadata(new PcMetadata(100, "Perigee", Faction.Light, CharacterClass.Elementalist, IsLocalPlayer: true, OriginServerId: 1001, LegionName: "Aether"));
        var language = new LanguageService();
        language.SetLanguage(LanguageService.TraditionalChinese);
        using var localization = new LocalizationService(language);
        using var resources = new GameResourceService(language);
        var context = new SceneDisplayContext(builder.ToScope(), null, null, resources, "Unknown");
        var settings = CreateSettings();
        using var display = new PlayerNameDisplayService(settings, localization)
        {
            ShowShortServerName = true,
            ShowLegionName = true,
            SelfMarkerDisplayMode = PlayerSelfMarkerDisplayMode.Always
        };

        Assert.Equal("⭐Perigee[SIE]<Aether>", display.FormatPcName(context, 100));
    }

    // The server behind a name (the user's wish, 1 Jan 2027) is for those who aren't on yours, everyone while yours was never named; a
    // frame's own setting goes before the one in General, both ways. None while a player's isn't known; one the game data doesn't
    // have yet goes by its number.
    [Fact]
    public void Players_Of_Other_Servers_Have_Theirs_Behind_Their_Name_Where_The_Frame_Shows_It()
    {
        const string map = SettingsFlyoutViewModel.MapKey, recap = SettingsFlyoutViewModel.PvpRecapKey;
        var builder = new SceneIdentityScopeBuilder();
        builder.AddPcMetadata(new PcMetadata(100, "Abcd", OriginServerId: 1001));
        builder.AddPcMetadata(new PcMetadata(200, "Efgh", OriginServerId: 1301));
        builder.AddPcMetadata(new PcMetadata(300, "Ijkl"));
        builder.AddPcMetadata(new PcMetadata(400, "Mnop", OriginServerId: 99_999));
        var language = new LanguageService();
        language.SetLanguage(LanguageService.TraditionalChinese);
        using var localization = new LocalizationService(language);
        using var resources = new GameResourceService(language);
        var context = new SceneDisplayContext(builder.ToScope(), null, null, resources, "Unknown");
        using var display = new PlayerNameDisplayService(CreateSettings(), localization);
        string[] Names(string frame) => [.. new[] { 100, 200, 300, 400 }.Select(id => display.FormatPcName(context, id, frame))];
        string[] bare = ["Abcd", "Efgh", "Ijkl", "Mnop"];

        // Off at first, in every frame.
        Assert.Equal(bare, Names(SettingsFlyoutViewModel.MeterKey));
        Assert.Equal(bare, Names(map));

        // On in General; the map's own setting off.
        display.ShowShortServerName = true;
        display.ServerNamesByFrame = new Dictionary<string, AggroColumnMode> { [map] = AggroColumnMode.Hide, [recap] = AggroColumnMode.Auto };
        var efgh = $"Efgh[{resources.ResolveShortServerName(1301)}]";
        Assert.Equal(["Abcd[SIE]", efgh, "Ijkl", "Mnop[99999]"], Names(SettingsFlyoutViewModel.MeterKey));
        Assert.Equal(Names(SettingsFlyoutViewModel.MeterKey), Names(recap));
        Assert.Equal(bare, Names(map));
        display.HomeServerId = 1301;
        Assert.Equal(["Abcd[SIE]", "Efgh", "Ijkl", "Mnop[99999]"], Names(recap));
        display.HomeServerId = 1001;
        Assert.Equal(["Abcd", efgh, "Ijkl", "Mnop[99999]"], Names(recap));

        // Off in General; the map's own setting on.
        display.ShowShortServerName = false;
        display.ServerNamesByFrame = new Dictionary<string, AggroColumnMode> { [map] = AggroColumnMode.Show };
        Assert.Equal(bare, Names(recap));
        Assert.Equal(["Abcd", efgh, "Ijkl", "Mnop[99999]"], Names(map));
        Assert.Equal((true, false), (display.ShowsServerNames(map), display.ShowsServerNames(recap)));
        display.ShowPlayerNames = false;
        Assert.DoesNotContain(Names(map), static name => name.Contains('['));
    }

    [Fact]
    public void FormatPcName_HidesIdentityMetadata_WhenNamesAreNotShown()
    {
        var builder = new SceneIdentityScopeBuilder();
        builder.AddPcMetadata(new PcMetadata(100, "Perigee", Faction.Light, CharacterClass.Elementalist, IsLocalPlayer: true, OriginServerId: 1001, LegionName: "Aether"));
        var language = new LanguageService();
        language.SetLanguage(LanguageService.TraditionalChinese);
        using var localization = new LocalizationService(language);
        using var resources = new GameResourceService(language);
        var context = new SceneDisplayContext(builder.ToScope(), null, null, resources, "Unknown");
        var settings = CreateSettings();
        using var display = new PlayerNameDisplayService(settings, localization)
        {
            ShowPlayerNames = false,
            ShowShortServerName = true,
            ShowLegionName = true,
            SelfMarkerDisplayMode = PlayerSelfMarkerDisplayMode.WhenNamesHidden
        };

        Assert.Equal("⭐精靈星 1", display.FormatPcName(context, 100));
    }

    [Fact]
    public void SceneDisplayContext_AnonymousOrdinal_GroupsByClassAndEntityOrder()
    {
        var builder = new SceneIdentityScopeBuilder();
        builder.AddPcMetadata(new PcMetadata(300, "A", CharacterClass: CharacterClass.Elementalist));
        builder.AddPcMetadata(new PcMetadata(100, "B", CharacterClass: CharacterClass.Elementalist));
        builder.AddPcMetadata(new PcMetadata(200, "C", CharacterClass: CharacterClass.Cleric));
        var language = new LanguageService();
        using var resources = new GameResourceService(language);
        var context = new SceneDisplayContext(builder.ToScope(), null, null, resources, "Unknown");

        Assert.Equal(1, context.ResolvePcAnonymousOrdinal(100));
        Assert.Equal(2, context.ResolvePcAnonymousOrdinal(300));
        Assert.Equal(1, context.ResolvePcAnonymousOrdinal(200));
    }

    [Fact]
    public void SceneDisplayContext_AnonymousOrdinal_MergesScopeRegistryAndVisibleCombatants()
    {
        var builder = new SceneIdentityScopeBuilder();
        builder.AddPcMetadata(new PcMetadata(100, "Scoped Elementalist", CharacterClass: CharacterClass.Elementalist));
        var registry = new RuntimeMetadataRegistry();
        registry.UpsertPcMetadata(50, "Registry Elementalist", characterClass: CharacterClass.Elementalist);
        registry.UpsertPcMetadata(200, "Registry Cleric", characterClass: CharacterClass.Cleric);
        registry.UpsertPcMetadata(300, "Registry Elementalist", characterClass: CharacterClass.Elementalist);
        var snapshot = SceneSnapshotTestFactory.Create(
            combatants:
            [
                SceneSnapshotTestFactory.Combatant(150, SceneSnapshotTestFactory.VisibleMetrics(CharacterClass.Cleric)),
                SceneSnapshotTestFactory.Combatant(250, SceneSnapshotTestFactory.VisibleMetrics(CharacterClass.Elementalist)),
                SceneSnapshotTestFactory.Combatant(400, SceneSnapshotTestFactory.VisibleMetrics(CharacterClass.Elementalist))
            ]);
        var language = new LanguageService();
        using var resources = new GameResourceService(language);
        var context = new SceneDisplayContext(builder.ToScope(), registry, snapshot, resources, "Unknown");

        Assert.Equal(1, context.ResolvePcAnonymousOrdinal(50));
        Assert.Equal(2, context.ResolvePcAnonymousOrdinal(100));
        Assert.Equal(3, context.ResolvePcAnonymousOrdinal(250));
        Assert.Equal(4, context.ResolvePcAnonymousOrdinal(300));
        Assert.Equal(5, context.ResolvePcAnonymousOrdinal(400));
        Assert.Equal(1, context.ResolvePcAnonymousOrdinal(150));
        Assert.Equal(2, context.ResolvePcAnonymousOrdinal(200));
    }

    // Boss scenes (capture thread) and archives (pool thread) apply the journal to the registry the meter's frame hands the
    // UI, which reads it without a lock: hidden names' ordinals must not go through a dictionary another thread adds to.
    [Fact]
    public async Task SceneDisplayContext_AnonymousOrdinal_ReadsTheRegistryWhileAnotherThreadAddsPlayers()
    {
        var language = new LanguageService();
        using var resources = new GameResourceService(language);
        var registry = Registry();
        var stop = false;
        // Players keep coming; every 500 a fresh registry (a new map), so it stays small.
        var writer = Task.Run(() =>
        {
            var current = registry;
            for (var id = 1_000; !Volatile.Read(ref stop); id++)
            {
                if (id % 500 == 0)
                    Volatile.Write(ref registry, current = Registry());
                current.UpsertPcMetadata(id, "Player");
            }
        }, TestContext.Current.CancellationToken);

        // Until 200 builds of the ordinals saw players added meanwhile.
        var overlapped = 0;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            while (overlapped < 200 && watch.Elapsed < TimeSpan.FromSeconds(10))
            {
                var read = Volatile.Read(ref registry);
                var revision = read.Revision;
                Assert.Equal(1, new SceneDisplayContext(SceneIdentityScope.Empty, read, null, resources, "Unknown").ResolvePcAnonymousOrdinal(1));
                if (read.Revision != revision)
                    overlapped++;
            }
        }
        finally
        {
            Volatile.Write(ref stop, true);
            await writer;
        }

        Assert.True(overlapped > 0, "No build of the ordinals overlapped an added player.");

        static RuntimeMetadataRegistry Registry()
        {
            var fresh = new RuntimeMetadataRegistry();
            for (var id = 1; id <= 100; id++)
                fresh.UpsertPcMetadata(id, "Player");
            return fresh;
        }
    }

    [Fact]
    public void SceneDisplayContext_ExposesLocalPlayerMetadata()
    {
        var builder = new SceneIdentityScopeBuilder();
        builder.AddPcMetadata(new PcMetadata(100, "Perigee", CharacterClass: CharacterClass.Elementalist, IsLocalPlayer: true));
        var language = new LanguageService();
        using var resources = new GameResourceService(language);
        var context = new SceneDisplayContext(builder.ToScope(), null, null, resources, "Unknown");

        Assert.True(context.IsLocalPlayer(100));
        Assert.False(context.IsLocalPlayer(200));
    }

    [Fact]
    public void SceneDisplayContext_MergesIncompleteScopedMetadataWithLiveRegistry()
    {
        var builder = new SceneIdentityScopeBuilder();
        builder.AddPcMetadata(new PcMetadata(100, "Perigee", Faction.Light, CharacterClass.Elementalist));
        var registry = new RuntimeMetadataRegistry();
        registry.UpsertPcMetadata(100, "Perigee", originServerId: 1001, legionName: "Aether");
        var language = new LanguageService();
        language.SetLanguage(LanguageService.TraditionalChinese);
        using var resources = new GameResourceService(language);
        var context = new SceneDisplayContext(builder.ToScope(), registry, null, resources, "Unknown");
        using var localization = new LocalizationService(language);
        var settings = CreateSettings();
        using var display = new PlayerNameDisplayService(settings, localization)
        {
            ShowShortServerName = true,
            ShowLegionName = true
        };

        Assert.True(context.TryResolvePcMetadata(100, out var metadata));
        Assert.Equal(1001, metadata.OriginServerId);
        Assert.Equal("Aether", metadata.LegionName);
        Assert.Equal("Perigee[SIE]<Aether>", display.FormatPcName(context, 100));
    }

    [Fact]
    public void SettingsService_PersistsPlayerNameDisplayOptions()
    {
        var path = Path.Combine(Path.GetTempPath(), "Aion2Flow.Tests", $"{Guid.NewGuid():N}.json");
        var settings = new SettingsService(path);

        settings.Update(s =>
        {
            s.ShowPlayerNames = false;
            s.PlayerSelfMarkerDisplayMode = PlayerSelfMarkerDisplayMode.Always;
            s.ShowPlayerShortServerName = true;
            s.ServerNamesByFrame[SettingsFlyoutViewModel.MapKey] = AggroColumnMode.Hide;
            s.LocalPlayerServerId = 1001;
            s.ShowPlayerLegionName = true;
            s.TintPlayerNamesByFaction = true;
        });
        // Kept through a later save's copy of the settings.
        settings.Update(static s => s.ShowFocusStatusBar = false);

        var service = new SettingsService(path);
        var loaded = service.Current;

        Assert.False(loaded.ShowPlayerNames);
        Assert.Equal(PlayerSelfMarkerDisplayMode.Always, loaded.PlayerSelfMarkerDisplayMode);
        Assert.True(loaded.ShowPlayerShortServerName);
        Assert.Equal(AggroColumnMode.Hide, Assert.Single(loaded.ServerNamesByFrame, static frame => frame.Key == SettingsFlyoutViewModel.MapKey).Value);
        Assert.True(loaded.ShowPlayerLegionName);
        Assert.True(loaded.TintPlayerNamesByFaction);

        // The names go by them from the start.
        using var localization = new LocalizationService(new LanguageService());
        using var display = new PlayerNameDisplayService(service, localization);
        Assert.Equal((1001, true, false), (display.HomeServerId, display.ShowsServerNames(SettingsFlyoutViewModel.MeterKey), display.ShowsServerNames(SettingsFlyoutViewModel.MapKey)));
    }

    [Fact]
    public void SettingsService_PersistsCombatantStatisticsScope()
    {
        var path = Path.Combine(Path.GetTempPath(), "Aion2Flow.Tests", $"{Guid.NewGuid():N}.json");
        var settings = new SettingsService(path);

        settings.Update(static s => s.CombatantStatisticsScope = CombatantStatisticsScope.Force);

        Assert.Equal(CombatantStatisticsScope.Force, new SettingsService(path).Current.CombatantStatisticsScope);
    }

    [Fact]
    public void SettingsService_PersistsMainMetricVisibility()
    {
        var path = Path.Combine(Path.GetTempPath(), "Aion2Flow.Tests", $"{Guid.NewGuid():N}.json");
        var settings = new SettingsService(path);

        Assert.True(settings.Current.ShowDamagePerSecondColumn);
        Assert.True(settings.Current.ShowDamageColumn);
        Assert.False(settings.Current.ShowHealingPerSecondColumn);
        Assert.False(settings.Current.ShowHealingColumn);
        Assert.False(settings.Current.IncludeOverhealing);
        Assert.False(settings.Current.ShowDamageTakenColumn);
        Assert.False(settings.Current.ShowUnhealedHealthColumn);
        Assert.True(settings.Current.ShowTotalDamagePerSecond);
        Assert.True(settings.Current.ShowColumnHeaders);
        Assert.Equal(AggroColumnMode.Auto, settings.Current.RecoveryTimeColumn);
        Assert.False(settings.Current.ShowKillsColumn || settings.Current.ShowLastHitsColumn || settings.Current.ShowCreditedColumn);

        settings.Update(static s =>
        {
            s.RecoveryTimeColumn = AggroColumnMode.Hide;
            s.ShowLastHitsColumn = true;
            s.ShowDamagePerSecondColumn = false;
            s.ShowDamageColumn = false;
            s.ShowHealingPerSecondColumn = true;
            s.ShowHealingColumn = true;
            s.IncludeOverhealing = true;
            s.ShowDamageTakenColumn = true;
            s.ShowUnhealedHealthColumn = true;
            s.ShowTotalDamagePerSecond = false;
            s.ShowColumnHeaders = false;
            s.CombatantSortMetric = CombatantSortMetric.TotalHealing;
        });
        settings.Update(static s => s.ShowFocusStatusBar = false);

        var loaded = new SettingsService(path).Current;
        Assert.False(loaded.ShowDamagePerSecondColumn);
        Assert.False(loaded.ShowDamageColumn);
        Assert.True(loaded.ShowHealingPerSecondColumn);
        Assert.True(loaded.ShowHealingColumn);
        Assert.True(loaded.IncludeOverhealing);
        Assert.True(loaded.ShowDamageTakenColumn);
        Assert.True(loaded.ShowUnhealedHealthColumn);
        Assert.False(loaded.ShowTotalDamagePerSecond);
        Assert.False(loaded.ShowColumnHeaders);
        Assert.Equal(CombatantSortMetric.TotalHealing, loaded.CombatantSortMetric);
        // Kept through the later save's copy of the settings.
        Assert.Equal(AggroColumnMode.Hide, loaded.RecoveryTimeColumn);
        Assert.Equal((false, true, false), (loaded.ShowKillsColumn, loaded.ShowLastHitsColumn, loaded.ShowCreditedColumn));

        // A settings file from before the column headings existed shows them.
        var olderPath = Path.Combine(Path.GetTempPath(), "Aion2Flow.Tests", $"{Guid.NewGuid():N}.json");
        File.WriteAllText(olderPath, "{\"ShowDamageColumn\":false}");
        Assert.True(new SettingsService(olderPath).Current.ShowColumnHeaders);
    }

    [Fact]
    public void SettingsService_PersistsAndClampsOverlayOpacityPercent()
    {
        var path = Path.Combine(Path.GetTempPath(), "Aion2Flow.Tests", $"{Guid.NewGuid():N}.json");
        var settings = new SettingsService(path);

        Assert.Equal(60, settings.Current.OverlayOpacityPercent);

        settings.Update(s => s.OverlayOpacityPercent = 5);
        Assert.Equal(20, settings.Current.OverlayOpacityPercent);

        settings.Update(s => s.OverlayOpacityPercent = 65);
        Assert.Equal(65, new SettingsService(path).Current.OverlayOpacityPercent);

        Assert.Equal(60, settings.Current.DetailOpacityPercent);
        settings.Update(s => s.DetailOpacityPercent = 150);
        Assert.Equal(100, settings.Current.DetailOpacityPercent);
        settings.Update(s => s.DetailOpacityPercent = 85);
        Assert.Equal(85, new SettingsService(path).Current.DetailOpacityPercent);
    }

    [Fact]
    public void SettingsService_PersistsAndClampsUiScalePercent()
    {
        var path = Path.Combine(Path.GetTempPath(), "Aion2Flow.Tests", $"{Guid.NewGuid():N}.json");
        var settings = new SettingsService(path);

        Assert.Equal(100, settings.Current.UiScalePercent);

        settings.Update(s => s.UiScalePercent = 225);
        Assert.Equal(200, settings.Current.UiScalePercent);
        Assert.Equal(200, new SettingsService(path).Current.UiScalePercent);

        settings.Update(s => s.UiScalePercent = 25);
        Assert.Equal(50, settings.Current.UiScalePercent);
        Assert.Equal(50, new SettingsService(path).Current.UiScalePercent);

        // The group frame has its own scale, kept through other changes.
        Assert.Equal(100, settings.Current.GroupFrameScalePercent);
        settings.Update(s => s.GroupFrameScalePercent = 300);
        Assert.Equal(200, settings.Current.GroupFrameScalePercent);
        settings.Update(s => s.GroupFrameScalePercent = 130);
        settings.Update(s => s.UiScalePercent = 100);
        Assert.Equal(130, new SettingsService(path).Current.GroupFrameScalePercent);
    }

    private static SettingsService CreateSettings()
    {
        var path = Path.Combine(Path.GetTempPath(), "Aion2Flow.Tests", $"{Guid.NewGuid():N}.json");
        return new SettingsService(path);
    }
}
