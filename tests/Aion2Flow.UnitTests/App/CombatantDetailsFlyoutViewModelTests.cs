using Cloris.Aion2Flow.Resources.Catalog;
using Cloris.Aion2Flow.SceneRuntime;
using Cloris.Aion2Flow.SceneRuntime.Archive;
using Cloris.Aion2Flow.SceneRuntime.Combat;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.SceneRuntime.Observation;
using Cloris.Aion2Flow.SceneRuntime.Projection;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.ViewModels;

namespace Cloris.Aion2Flow.Tests.App;

public sealed class CombatantDetailsFlyoutViewModelTests
{
    // The Buffs tab lists the buffs on the player, the longest up first, then their own: the best group uptime first, a
    // dash where one never was on them or reached no one else. Nothing at all says so.
    [Fact]
    public void Buffs_Tab_Lists_The_Buffs_On_The_Player_And_Their_Own()
    {
        var language = new LanguageService();
        using var localization = new LocalizationService(language);
        var viewModel = new CombatantDetailsFlyoutViewModel(localization, new UiFrameBatchService()) { IsBuffsSelected = true };
        static Cloris.Aion2Flow.SceneRuntime.Stores.BuffKey Buff(int caster, int skill) => new(caster, skill, default);
        var report = new Cloris.Aion2Flow.SceneRuntime.Stores.BuffUptimeReport(0, 10_000,
            [new(Buff(2, 11), 1, 0.4), new(Buff(1, 21), 1, 0.9), new(Buff(1, 22), 3, 0.5)],
            [new(Buff(1, 21), 0.9, null), new(Buff(1, 22), null, 0.5), new(Buff(2, 11), null, 0.8)]);

        viewModel.ShowBuffUptime(report, combatantId: 1);

        Assert.True(viewModel.IsBuffsSelected);
        Assert.Equal([("21", 1, 0.9), ("11", 2, 0.4)], viewModel.BuffsOnPlayer.Select(static row => (row.Name, row.CasterId, row.UptimeValue)));
        Assert.Equal([("22", false, true), ("21", true, false)], viewModel.BuffsOfPlayer.Select(static row => (row.Name, row.HasUptime, row.HasGroupUptime)));
        Assert.False(viewModel.HasNoBuffs);

        viewModel.ShowBuffUptime(Cloris.Aion2Flow.SceneRuntime.Stores.BuffUptimeReport.Empty, combatantId: 1);
        Assert.True(viewModel.HasNoBuffs);

        // An aura known only by its effect, as most are live: named from the skill code that its raw id is (it showed
        // no name at all, 11 Nov 2026).
        using var resources = new GameResourceService(language);
        viewModel.DisplayContext = new SceneDisplayContext(new Cloris.Aion2Flow.SceneRuntime.Identity.SceneIdentityScopeBuilder().ToScope(), null, null, resources, "Unknown");
        var aura = new Cloris.Aion2Flow.SceneRuntime.Stores.BuffKey(1, 0, Cloris.Aion2Flow.Protocol.Combat.ResourceEffectRef.FromRaw(17410031));
        viewModel.ShowBuffUptime(new(0, 10_000, [new(aura, 1, 0.5)], []), combatantId: 1);
        var name = Assert.Single(viewModel.BuffsOnPlayer).Name;
        Assert.Equal(resources.ResolveSkillName(17410031), name);
        Assert.NotEqual("17410031", name);

        // Hovering it says what it does; at the caster's level when their digital twin tells it.
        Assert.Contains("by 10.5–22.5%", viewModel.BuffsOnPlayer[0].Effect);
        viewModel.ShowBuffUptime(new(0, 10_000, [new(aura, 1, 0.5)], []), combatantId: 1, (caster, skill) => caster == 1 && skill == 17410031 ? (21, "Healy") : null);
        var row = Assert.Single(viewModel.BuffsOnPlayer);
        Assert.Equal(17410031, row.SkillCode);
        Assert.Contains("by 20.5% and", row.Effect);
        Assert.Contains("Healy", row.EffectNote);

        // The parts of one buff (Light of Protection: the caster's 17410030, the party's 17410031) are one row, with the
        // most either reached.
        var own = new Cloris.Aion2Flow.SceneRuntime.Stores.BuffKey(1, 17410030, default);
        var party = new Cloris.Aion2Flow.SceneRuntime.Stores.BuffKey(1, 17410031, default);
        viewModel.ShowBuffUptime(new(0, 10_000, [new(own, 1, 0.95), new(party, 1, 0.4)], [new(own, 0.95, null), new(party, 0.4, 0.9)]), combatantId: 1);
        Assert.Equal(0.95, Assert.Single(viewModel.BuffsOnPlayer).UptimeValue);
        var merged = Assert.Single(viewModel.BuffsOfPlayer);
        Assert.Equal((0.95, 0.9), (merged.UptimeValue, merged.GroupUptimeValue));
    }

    // Time alive in the head: 60 s dead of a 200 s fight is 140 s (70%), with the share as the culture writes it; a dash
    // when no HP of theirs came, nothing without a time. Seconds round half away from zero; dead longer than the time
    // shown (a stretch cut short) is all of it.
    [Fact]
    public void Time_Alive_Shows_Seconds_And_Share_Or_A_Dash()
    {
        var culture = System.Globalization.CultureInfo.CurrentCulture;
        var language = new LanguageService();
        using var localization = new LocalizationService(language);
        var viewModel = new CombatantDetailsFlyoutViewModel(localization, new UiFrameBatchService());
        try
        {
            language.SetLanguage(LanguageService.English);
            System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.GetCultureInfo("en-US");
            viewModel.ShowTimeAlive(60_000, 200_000);
            Assert.Equal("140 s (70%)", viewModel.TimeAliveText);
            viewModel.ShowTimeAlive(500, 2_000);
            Assert.Equal("2 s (75%)", viewModel.TimeAliveText);
            viewModel.ShowTimeAlive(5_000, 2_000);
            Assert.Equal("0 s (0%)", viewModel.TimeAliveText);

            language.SetLanguage(LanguageService.German);
            System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.GetCultureInfo("de-DE");
            viewModel.ShowTimeAlive(60_000, 200_000);
            Assert.Equal("140 s (70 %)", System.Text.RegularExpressions.Regex.Replace(viewModel.TimeAliveText!, @"\s", " "));

            viewModel.ShowTimeAlive(null, 200_000);
            Assert.Equal("–", viewModel.TimeAliveText);
            viewModel.ShowTimeAlive(0, 0);
            Assert.Null(viewModel.TimeAliveText);

            viewModel.ShowTimeAlive(0, 1_000);
            viewModel.Clear();
            Assert.Null(viewModel.TimeAliveText);
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = culture;
        }
    }

    [Fact]
    public void SelectBattleCombatant_Builds_Live_Battle_Sections_And_Filters_By_Target()
    {
        CombatResourceTestFixture.SetResources(BuildSkillMap(), new Dictionary<int, NpcDisplayEntry>());

        using var scene = new SceneTestHarness();
        var language = new LanguageService();
        using var localization = new LocalizationService(language);
        var viewModel = new CombatantDetailsFlyoutViewModel(localization, new UiFrameBatchService());

        const int playerId = 1001;
        const int healerId = 1002;
        const int bossId = 9001;
        const int addId = 9002;

        scene.AppendNickname(playerId, "Perigee");
        scene.AppendNickname(healerId, "Helper");

        ApplyContribution(scene.Owner, playerId, bossId, 11000010, 500, 1_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct);
        ApplyContribution(scene.Owner, playerId, playerId, 12000010, 250, 2_000, CombatMetricKind.Healing, CombatDeliveryKind.Direct);
        ApplyContribution(scene.Owner, bossId, playerId, 99000010, 180, 3_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct);
        ApplyContribution(scene.Owner, healerId, playerId, 13000010, 90, 4_000, CombatMetricKind.Healing, CombatDeliveryKind.Direct);
        ApplyContribution(scene.Owner, playerId, bossId, 11000010, 300, 5_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct);
        ApplyContribution(scene.Owner, playerId, addId, 11000010, 200, 5_500, CombatMetricKind.Damage, CombatDeliveryKind.Direct);

        var snapshot = scene.CreateSnapshot();
        SelectSceneCombatant(viewModel, scene, playerId);

        Assert.Equal(playerId, viewModel.SelectedCombatantId);
        Assert.Equal(1000, viewModel.OutgoingDamage.Total);
        Assert.Equal(3, viewModel.OutgoingDamage.Hits);
        Assert.Equal(250, viewModel.OutgoingHealing.Total);
        Assert.Equal(180, viewModel.IncomingDamage.Total);
        Assert.Equal(340, viewModel.IncomingHealing.Total);
        Assert.Equal(2, viewModel.OutgoingDetail.DamageCounterpartFilter.Counterparts.Count);
        Assert.Single(viewModel.OutgoingDetail.HealingCounterpartFilter.Counterparts);

        SelectOnlyCounterpart(viewModel.OutgoingDetail.DamageCounterpartFilter, bossId);

        Assert.Equal(800, viewModel.OutgoingDamage.Total);
        Assert.Single(viewModel.OutgoingDamage.Rows);
        Assert.Equal("Strike", SkillName(viewModel.OutgoingDamage.Rows[0]));
        Assert.Equal(800, viewModel.OutgoingDamage.Rows[0].TotalAmount);
    }

    [Fact]
    public void SelectBattleCombatant_WithOverhealingHidden_ShowsOnlyRestoredHp()
    {
        CombatResourceTestFixture.SetResources(BuildSkillMap(), new Dictionary<int, NpcDisplayEntry>());

        using var scene = new SceneTestHarness();
        var language = new LanguageService();
        using var localization = new LocalizationService(language);
        var viewModel = new CombatantDetailsFlyoutViewModel(localization, new UiFrameBatchService());

        const int playerId = 1001;
        const int allyId = 1002;
        const int bossId = 9001;

        scene.AppendNickname(playerId, "Perigee");
        scene.AppendNickname(allyId, "Ally");

        ApplyContribution(scene.Owner, playerId, bossId, 11000010, 500, 1_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct);
        ApplyContribution(scene.Owner, playerId, allyId, 12000010, 400, 2_000, CombatMetricKind.Healing, CombatDeliveryKind.Direct);
        scene.Owner.Combat.CreditEffectiveHealing(scene.Owner.Combat.Events.Count - 1, 300);
        ApplyContribution(scene.Owner, playerId, allyId, 12000010, 400, 3_000, CombatMetricKind.Healing, CombatDeliveryKind.Direct); // ally already full
        ApplyContribution(scene.Owner, playerId, bossId, 11000010, 500, 4_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct);

        viewModel.IncludeOverhealing = false;
        SelectSceneCombatant(viewModel, scene, playerId);

        Assert.Equal(300, viewModel.OutgoingHealing.Total);
        var row = Assert.Single(viewModel.OutgoingHealing.Rows);
        Assert.Equal(300, row.TotalAmount);
        Assert.Equal(1d, row.SharePercent, 6);
        Assert.Equal(300, Assert.Single(viewModel.OutgoingDetail.HealingCounterpartFilter.Counterparts).HealingAmount);

        viewModel.IncludeOverhealing = true;
        SelectSceneCombatant(viewModel, scene, playerId, forceRefresh: true);

        Assert.Equal(800, viewModel.OutgoingHealing.Total);
    }

    [Fact]
    public void SelectBattleCombatant_Computes_DamageSkillShare_From_CurrentSectionTotal()
    {
        CombatResourceTestFixture.SetResources(BuildSkillMap(), new Dictionary<int, NpcDisplayEntry>());

        using var scene = new SceneTestHarness();
        var language = new LanguageService();
        using var localization = new LocalizationService(language);
        var viewModel = new CombatantDetailsFlyoutViewModel(localization, new UiFrameBatchService());

        const int playerId = 1001;
        const int bossId = 9001;

        scene.AppendNickname(playerId, "Perigee");
        ApplyContribution(scene.Owner, playerId, bossId, 11000010, 700, 1_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct);
        ApplyContribution(scene.Owner, playerId, bossId, 99000010, 300, 2_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct);

        SelectSceneCombatant(viewModel, scene, playerId);

        Assert.Equal(1000, viewModel.OutgoingDamage.Total);
        var rows = viewModel.OutgoingDamage.Rows.OrderBy(static row => row.SkillCode).ToArray();
        Assert.Collection(
            rows,
            row =>
            {
                Assert.Equal(11000010, row.SkillCode);
                Assert.Equal(700, row.TotalAmount);
                Assert.Equal(0.7d, row.SharePercent, 10);
            },
            row =>
            {
                Assert.Equal(99000010, row.SkillCode);
                Assert.Equal(300, row.TotalAmount);
                Assert.Equal(0.3d, row.SharePercent, 10);
            });
    }

    [Fact]
    public void SelectBattleCombatant_Computes_PerDamage_Statistics_From_Filtered_Contributions()
    {
        CombatResourceTestFixture.SetResources(BuildSkillMap(), new Dictionary<int, NpcDisplayEntry>());

        using var scene = new SceneTestHarness();
        var language = new LanguageService();
        using var localization = new LocalizationService(language);
        var viewModel = new CombatantDetailsFlyoutViewModel(localization, new UiFrameBatchService());

        const int playerId = 1001;
        const int bossId = 9001;
        const int addId = 9002;

        scene.AppendNickname(playerId, "Perigee");
        ApplyContribution(scene.Owner, playerId, bossId, 11000010, 100, 1_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct);
        ApplyContribution(scene.Owner, playerId, bossId, 11000010, 250, 2_000, CombatMetricKind.Damage, CombatDeliveryKind.Periodic);
        ApplyContribution(scene.Owner, playerId, bossId, 11000010, 401, 3_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct);
        ApplyContribution(scene.Owner, playerId, addId, 11000010, 900, 4_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct);

        SelectSceneCombatant(viewModel, scene, playerId);
        SelectOnlyCounterpart(viewModel.OutgoingDetail.DamageCounterpartFilter, bossId);

        var row = Assert.Single(viewModel.OutgoingDamage.Rows);
        Assert.Equal(751, row.TotalAmount);
        Assert.Equal(100, row.MinimumDamage);
        Assert.Equal(401, row.MaximumDamage);
        Assert.Equal(751d / 3d, row.AverageDamage, 10);
    }

    [Fact]
    public void SelectBattleCombatant_Uses_Filtered_Damage_Duration_For_Subset_Counterparts()
    {
        CombatResourceTestFixture.SetResources(BuildSkillMap(), new Dictionary<int, NpcDisplayEntry>());

        using var scene = new SceneTestHarness();
        var language = new LanguageService();
        using var localization = new LocalizationService(language);
        var viewModel = new CombatantDetailsFlyoutViewModel(localization, new UiFrameBatchService());

        const int playerId = 1001;
        const int bossId = 9001;
        const int addId = 9002;
        const int farTargetId = 9003;

        scene.AppendNickname(playerId, "Perigee");

        ApplyContribution(scene.Owner, playerId, bossId, 11000010, 500, 10_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct);
        ApplyContribution(scene.Owner, playerId, bossId, 11000010, 500, 20_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct);
        ApplyContribution(scene.Owner, playerId, addId, 11000010, 500, 40_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct);
        ApplyContribution(scene.Owner, playerId, addId, 11000010, 500, 50_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct);
        ApplyContribution(scene.Owner, playerId, farTargetId, 11000010, 500, 70_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct);

        var snapshot = scene.CreateSnapshot();
        SelectSceneCombatant(viewModel, scene, snapshot, playerId);

        Assert.Equal(snapshot.EncounterTime / 1000d, viewModel.OutgoingDamage.Duration.TotalSeconds, 10);
        Assert.Equal(2500d / viewModel.OutgoingDamage.Duration.TotalSeconds, viewModel.OutgoingDamage.PerSecond, 10);

        SelectCounterparts(viewModel.OutgoingDetail.DamageCounterpartFilter, bossId, addId);

        Assert.Equal(2000, viewModel.OutgoingDamage.Total);
        Assert.Equal(40d, viewModel.OutgoingDamage.Duration.TotalSeconds, 10);
        Assert.Equal(50d, viewModel.OutgoingDamage.PerSecond, 10);

        SelectOnlyCounterpart(viewModel.OutgoingDetail.DamageCounterpartFilter, bossId);

        Assert.Equal(1000, viewModel.OutgoingDamage.Total);
        Assert.Equal(10d, viewModel.OutgoingDamage.Duration.TotalSeconds, 10);
        Assert.Equal(100d, viewModel.OutgoingDamage.PerSecond, 10);
    }

    [Fact]
    public void SelectBattleCombatant_Uses_Independent_Healing_And_Shield_Filters_And_Durations()
    {
        CombatResourceTestFixture.SetResources(BuildSkillMap(), new Dictionary<int, NpcDisplayEntry>());

        using var scene = new SceneTestHarness();
        var language = new LanguageService();
        using var localization = new LocalizationService(language);
        var viewModel = new CombatantDetailsFlyoutViewModel(localization, new UiFrameBatchService());

        const int playerId = 1001;
        const int allyOneId = 1002;
        const int allyTwoId = 1003;
        const int allyThreeId = 1004;
        const int healerOneId = 1005;
        const int healerTwoId = 1006;
        const int healerThreeId = 1007;
        const int bossId = 9001;

        scene.AppendNickname(playerId, "Perigee");
        scene.AppendNickname(allyOneId, "Alpha");
        scene.AppendNickname(allyTwoId, "Bravo");
        scene.AppendNickname(allyThreeId, "Charlie");
        scene.AppendNickname(healerOneId, "Healer A");
        scene.AppendNickname(healerTwoId, "Healer B");
        scene.AppendNickname(healerThreeId, "Healer C");

        ApplyContribution(scene.Owner, playerId, bossId, 11000010, 100, 1_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct);
        ApplyContribution(scene.Owner, playerId, bossId, 11000010, 100, 80_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct);
        ApplyContribution(scene.Owner, playerId, allyOneId, 12000010, 500, 10_000, CombatMetricKind.Healing, CombatDeliveryKind.Direct);
        ApplyContribution(scene.Owner, playerId, allyOneId, 12000010, 500, 20_000, CombatMetricKind.Healing, CombatDeliveryKind.Direct);
        ApplyContribution(scene.Owner, playerId, allyTwoId, 12000010, 500, 40_000, CombatMetricKind.Healing, CombatDeliveryKind.Direct);
        ApplyContribution(scene.Owner, playerId, allyTwoId, 12000010, 500, 50_000, CombatMetricKind.Healing, CombatDeliveryKind.Direct);
        ApplyContribution(scene.Owner, playerId, allyThreeId, 12000010, 500, 70_000, CombatMetricKind.Healing, CombatDeliveryKind.Direct);
        ApplyContribution(scene.Owner, playerId, allyOneId, 14000010, 300, 12_000, CombatMetricKind.ShieldGranted, CombatDeliveryKind.Pool);
        ApplyContribution(scene.Owner, playerId, allyOneId, 14000010, 300, 22_000, CombatMetricKind.ShieldGranted, CombatDeliveryKind.Pool);
        ApplyContribution(scene.Owner, playerId, allyTwoId, 14000010, 300, 42_000, CombatMetricKind.ShieldGranted, CombatDeliveryKind.Pool);
        ApplyContribution(scene.Owner, playerId, allyTwoId, 14000010, 300, 52_000, CombatMetricKind.ShieldGranted, CombatDeliveryKind.Pool);
        ApplyContribution(scene.Owner, playerId, allyThreeId, 14000010, 300, 72_000, CombatMetricKind.ShieldGranted, CombatDeliveryKind.Pool);
        ApplyContribution(scene.Owner, healerOneId, playerId, 13000010, 400, 15_000, CombatMetricKind.Healing, CombatDeliveryKind.Direct);
        ApplyContribution(scene.Owner, healerOneId, playerId, 13000010, 400, 25_000, CombatMetricKind.Healing, CombatDeliveryKind.Direct);
        ApplyContribution(scene.Owner, healerTwoId, playerId, 13000010, 400, 45_000, CombatMetricKind.Healing, CombatDeliveryKind.Direct);
        ApplyContribution(scene.Owner, healerTwoId, playerId, 13000010, 400, 55_000, CombatMetricKind.Healing, CombatDeliveryKind.Direct);
        ApplyContribution(scene.Owner, healerThreeId, playerId, 13000010, 400, 75_000, CombatMetricKind.Healing, CombatDeliveryKind.Direct);

        var snapshot = scene.CreateSnapshot();
        SelectSceneCombatant(viewModel, scene, snapshot, playerId);

        Assert.Equal(snapshot.EncounterTime / 1000d, viewModel.OutgoingHealing.Duration.TotalSeconds, 10);
        Assert.Equal(snapshot.EncounterTime / 1000d, viewModel.OutgoingShield.Duration.TotalSeconds, 10);
        Assert.Equal(snapshot.EncounterTime / 1000d, viewModel.IncomingHealing.Duration.TotalSeconds, 10);

        SelectCounterparts(viewModel.OutgoingDetail.HealingCounterpartFilter, allyOneId, allyTwoId);

        Assert.Equal(2000, viewModel.OutgoingHealing.Total);
        Assert.Equal(40d, viewModel.OutgoingHealing.Duration.TotalSeconds, 10);
        Assert.Equal(50d, viewModel.OutgoingHealing.PerSecond, 10);
        Assert.Equal(1500, viewModel.OutgoingShield.Total);
        Assert.Equal(snapshot.EncounterTime / 1000d, viewModel.OutgoingShield.Duration.TotalSeconds, 10);

        SelectCounterparts(viewModel.OutgoingDetail.ShieldCounterpartFilter, allyTwoId, allyThreeId);

        Assert.Equal(2000, viewModel.OutgoingHealing.Total);
        Assert.Equal(40d, viewModel.OutgoingHealing.Duration.TotalSeconds, 10);
        Assert.Equal(900, viewModel.OutgoingShield.Total);
        Assert.Equal(30d, viewModel.OutgoingShield.Duration.TotalSeconds, 10);
        Assert.Equal(30d, viewModel.OutgoingShield.PerSecond, 10);

        SelectCounterparts(viewModel.IncomingDetail.HealingCounterpartFilter, healerOneId, healerTwoId);

        Assert.Equal(1600, viewModel.IncomingHealing.Total);
        Assert.Equal(40d, viewModel.IncomingHealing.Duration.TotalSeconds, 10);
        Assert.Equal(40d, viewModel.IncomingHealing.PerSecond, 10);
    }

    [Fact]
    public void SelectBattleCombatant_Uses_One_Second_Minimum_For_Single_Filtered_Damage_Event()
    {
        CombatResourceTestFixture.SetResources(BuildSkillMap(), new Dictionary<int, NpcDisplayEntry>());

        using var scene = new SceneTestHarness();
        var language = new LanguageService();
        using var localization = new LocalizationService(language);
        var viewModel = new CombatantDetailsFlyoutViewModel(localization, new UiFrameBatchService());

        const int playerId = 1001;
        const int bossId = 9001;
        const int addId = 9002;

        scene.AppendNickname(playerId, "Perigee");

        ApplyContribution(scene.Owner, playerId, bossId, 11000010, 700, 10_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct);
        ApplyContribution(scene.Owner, playerId, addId, 11000010, 300, 50_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct);

        var snapshot = scene.CreateSnapshot();
        SelectSceneCombatant(viewModel, scene, snapshot, playerId);

        SelectOnlyCounterpart(viewModel.OutgoingDetail.DamageCounterpartFilter, bossId);

        Assert.Equal(700, viewModel.OutgoingDamage.Total);
        Assert.Equal(1d, viewModel.OutgoingDamage.Duration.TotalSeconds, 10);
        Assert.Equal(700d, viewModel.OutgoingDamage.PerSecond, 10);
    }

    [Fact]
    public void SelectBattleCombatant_Uses_One_Second_Minimum_For_Subsecond_Filtered_Healing_Events()
    {
        CombatResourceTestFixture.SetResources(BuildSkillMap(), new Dictionary<int, NpcDisplayEntry>());

        using var scene = new SceneTestHarness();
        var language = new LanguageService();
        using var localization = new LocalizationService(language);
        var viewModel = new CombatantDetailsFlyoutViewModel(localization, new UiFrameBatchService());

        const int playerId = 1001;
        const int allyId = 1002;
        const int farAllyId = 1003;
        const int bossId = 9001;

        scene.AppendNickname(playerId, "Perigee");
        scene.AppendNickname(allyId, "Alpha");
        scene.AppendNickname(farAllyId, "Bravo");

        ApplyContribution(scene.Owner, playerId, bossId, 11000010, 100, 1_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct);
        ApplyContribution(scene.Owner, playerId, bossId, 11000010, 100, 50_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct);
        ApplyContribution(scene.Owner, playerId, allyId, 12000010, 400, 10_000, CombatMetricKind.Healing, CombatDeliveryKind.Direct);
        ApplyContribution(scene.Owner, playerId, allyId, 12000010, 600, 10_500, CombatMetricKind.Healing, CombatDeliveryKind.Direct);
        ApplyContribution(scene.Owner, playerId, farAllyId, 12000010, 200, 40_000, CombatMetricKind.Healing, CombatDeliveryKind.Direct);

        var snapshot = scene.CreateSnapshot();
        SelectSceneCombatant(viewModel, scene, snapshot, playerId);

        SelectOnlyCounterpart(viewModel.OutgoingDetail.HealingCounterpartFilter, allyId);

        Assert.Equal(1000, viewModel.OutgoingHealing.Total);
        Assert.Equal(1d, viewModel.OutgoingHealing.Duration.TotalSeconds, 10);
        Assert.Equal(1000d, viewModel.OutgoingHealing.PerSecond, 10);
    }

    [Fact]
    public void SelectSceneEncounterCombatant_Builds_Live_Detail_From_Scene_Projection()
    {
        CombatResourceTestFixture.SetResources(BuildSkillMap(), new Dictionary<int, NpcDisplayEntry>());

        var language = new LanguageService();
        using var localization = new LocalizationService(language);
        var viewModel = new CombatantDetailsFlyoutViewModel(localization, new UiFrameBatchService());
        var scene = new SceneLiveReadModel();
        var sink = new JournalingRuntimeObservationSink(scene.Journal, scene.Clock, () => scene.SessionId, scene.NextFlushId);

        const int playerId = 1001;
        const int healerId = 1002;
        const int bossId = 9001;
        const int addId = 9002;

        sink.AppendNickname(playerId, "Perigee");
        sink.AppendNickname(healerId, "Helper");
        ApplySceneContribution(scene, playerId, bossId, 11000010, 500, 1_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct, 1);
        ApplySceneContribution(scene, playerId, playerId, 12000010, 250, 2_000, CombatMetricKind.Healing, CombatDeliveryKind.Direct, 2);
        ApplySceneContribution(scene, bossId, playerId, 99000010, 180, 3_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct, 3);
        ApplySceneContribution(scene, healerId, playerId, 13000010, 90, 4_000, CombatMetricKind.Healing, CombatDeliveryKind.Direct, 4);
        ApplySceneContribution(scene, playerId, bossId, 11000010, 300, 5_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct, 5);
        ApplySceneContribution(scene, playerId, addId, 11000010, 200, 5_500, CombatMetricKind.Damage, CombatDeliveryKind.Direct, 6);
        for (var i = 1; i <= 6; i++)
            sink.CompleteFlush(i);

        var snapshot = scene.Owner.CreateSnapshot();
        var detail = scene.Owner.CreateDetailDelta(snapshot, playerId);
        viewModel.SelectSceneEncounterCombatant(snapshot.EncounterId, playerId, snapshot, detail);

        Assert.Equal(playerId, viewModel.SelectedCombatantId);
        Assert.Equal(1000, viewModel.OutgoingDamage.Total);
        Assert.Equal(3, viewModel.OutgoingDamage.Hits);
        Assert.Equal(250, viewModel.OutgoingHealing.Total);
        Assert.Equal(180, viewModel.IncomingDamage.Total);
        Assert.Equal(340, viewModel.IncomingHealing.Total);
        Assert.Equal(2, viewModel.OutgoingDetail.DamageCounterpartFilter.Counterparts.Count);
        Assert.Single(viewModel.OutgoingDetail.HealingCounterpartFilter.Counterparts);
        Assert.Contains(viewModel.OutgoingDetail.DamageCounterpartFilter.Counterparts, x => x.CombatantId == bossId);
        Assert.Contains(viewModel.OutgoingDetail.HealingCounterpartFilter.Counterparts, x => x.CombatantId == playerId);
        Assert.Contains(viewModel.IncomingDetail.HealingCounterpartFilter.Counterparts, x => x.CombatantId == healerId);

        SelectOnlyCounterpart(viewModel.OutgoingDetail.DamageCounterpartFilter, bossId);

        Assert.Equal(800, viewModel.OutgoingDamage.Total);
        Assert.Single(viewModel.OutgoingDamage.Rows);
        Assert.Equal("Strike", SkillName(viewModel.OutgoingDamage.Rows[0]));
        Assert.Equal(800, viewModel.OutgoingDamage.Rows[0].TotalAmount);
    }

    [Fact]
    public void SelectSceneEncounterCombatant_Includes_Summon_Detail_Folded_To_Owner()
    {
        CombatResourceTestFixture.SetResources(BuildSkillMap(), new Dictionary<int, NpcDisplayEntry>());

        var language = new LanguageService();
        using var localization = new LocalizationService(language);
        var viewModel = new CombatantDetailsFlyoutViewModel(localization, new UiFrameBatchService());
        var scene = new SceneLiveReadModel();
        var sink = new JournalingRuntimeObservationSink(scene.Journal, scene.Clock, () => scene.SessionId, scene.NextFlushId);

        const int playerId = 1001;
        const int summonId = 5001;
        const int bossId = 9001;

        sink.AppendNickname(playerId, "Perigee");
        sink.AppendSummon(playerId, summonId);
        ApplySceneContribution(scene, summonId, bossId, 11000010, 700, 10_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct, 1);
        ApplySceneContribution(scene, summonId, bossId, 11000010, 300, 11_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct, 2);
        sink.CompleteFlush(1);
        sink.CompleteFlush(2);

        var snapshot = scene.Owner.CreateSnapshot();
        var detail = scene.Owner.CreateDetailDelta(snapshot, playerId);
        viewModel.SelectSceneEncounterCombatant(snapshot.EncounterId, playerId, snapshot, detail);

        Assert.Equal(playerId, viewModel.SelectedCombatantId);
        Assert.Equal(1000, viewModel.OutgoingDamage.Total);
        Assert.Equal(2, viewModel.OutgoingDamage.Hits);
        Assert.Single(viewModel.OutgoingDetail.DamageCounterpartFilter.Counterparts);
    }

    [Fact]
    public void SelectSceneEncounterCombatant_Uses_Archived_EncounterId_Context()
    {
        CombatResourceTestFixture.SetResources(BuildSkillMap(), new Dictionary<int, NpcDisplayEntry>());

        var language = new LanguageService();
        using var localization = new LocalizationService(language);
        var viewModel = new CombatantDetailsFlyoutViewModel(localization, new UiFrameBatchService());
        var archive = new EncounterArchiveService();
        var scene = new SceneLiveReadModel();
        var sink = new JournalingRuntimeObservationSink(scene.Journal, scene.Clock, () => scene.SessionId, scene.NextFlushId);

        const int playerId = 1001;
        const int bossId = 9001;

        sink.AppendNickname(playerId, "Perigee");
        ApplySceneContribution(scene, playerId, bossId, 11000010, 600, 10_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct, 1);
        ApplySceneContribution(scene, playerId, bossId, 11000010, 400, 15_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct, 2);
        sink.CompleteFlush(1);
        sink.CompleteFlush(2);

        var snapshot = scene.Owner.CreateSnapshot();
        var payload = scene.Owner.CreateArchivePayload();
        var record = archive.Archive(payload, "manual", isAutomatic: false);

        Assert.NotNull(record);

        scene.Reset();
        SelectArchivedSceneCombatant(viewModel, record!, playerId);

        Assert.Equal(playerId, viewModel.SelectedCombatantId);
        Assert.Equal(1000, viewModel.OutgoingDamage.Total);
        Assert.Equal(2, viewModel.OutgoingDamage.Hits);
        Assert.Single(viewModel.OutgoingDetail.DamageCounterpartFilter.Counterparts);
    }

    [Fact]
    public void SelectSceneEncounterCombatant_Uses_Archived_ScenePayload()
    {
        CombatResourceTestFixture.SetResources(BuildSkillMap(), new Dictionary<int, NpcDisplayEntry>());

        var language = new LanguageService();
        using var localization = new LocalizationService(language);
        var viewModel = new CombatantDetailsFlyoutViewModel(localization, new UiFrameBatchService());
        var archive = new EncounterArchiveService();
        var scene = new SceneLiveReadModel();
        var sink = new JournalingRuntimeObservationSink(scene.Journal, scene.Clock, () => scene.SessionId, scene.NextFlushId);

        const int playerId = 1001;
        const int bossId = 9001;

        sink.AppendNickname(playerId, "Scene Player");
        ApplySceneContribution(scene, playerId, bossId, 11000010, 600, 10_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct, 1);
        ApplySceneContribution(scene, playerId, bossId, 11000010, 400, 15_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct, 2);
        sink.CompleteFlush(1);
        sink.CompleteFlush(2);

        var snapshot = scene.Owner.CreateSnapshot();
        var payload = scene.Owner.CreateArchivePayload();
        var record = archive.Archive(payload, "manual", isAutomatic: false);

        Assert.NotNull(record);
        Assert.Equal(snapshot.EncounterId, record!.ScenePayload.Snapshot.EncounterId);

        scene.Reset();
        SelectArchivedSceneCombatant(viewModel, record, playerId);

        Assert.Equal(playerId, viewModel.SelectedCombatantId);
        Assert.Equal(1000, viewModel.OutgoingDamage.Total);
        Assert.Equal(2, viewModel.OutgoingDamage.Hits);
        Assert.Single(viewModel.OutgoingDetail.DamageCounterpartFilter.Counterparts);
    }

    [Fact]
    public void SelectBattleCombatant_Keeps_Selected_Combatant_Healing_Details_Outside_Damage_Window()
    {
        CombatResourceTestFixture.SetResources(BuildSkillMap(), new Dictionary<int, NpcDisplayEntry>());

        using var scene = new SceneTestHarness();
        var language = new LanguageService();
        using var localization = new LocalizationService(language);
        var viewModel = new CombatantDetailsFlyoutViewModel(localization, new UiFrameBatchService());

        const int playerId = 1001;
        const int bossId = 9001;

        scene.AppendNickname(playerId, "Perigee");

        ApplyContribution(scene.Owner, playerId, bossId, 11000010, 500, 1_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct);
        ApplyContribution(scene.Owner, playerId, playerId, 12000010, 150, 1_500, CombatMetricKind.Healing, CombatDeliveryKind.Direct);
        ApplyContribution(scene.Owner, playerId, playerId, 13000010, 250, 2_500, CombatMetricKind.Healing, CombatDeliveryKind.Direct);

        var snapshot = scene.CreateSnapshot();

        Assert.Equal(400, snapshot.Combatants[playerId].HealingAmount);

        SelectSceneCombatant(viewModel, scene, playerId);

        Assert.Equal(400, viewModel.OutgoingHealing.Total);
        Assert.Equal(400, viewModel.IncomingHealing.Total);
        Assert.Equal(2, viewModel.OutgoingHealing.Rows.Count);
        Assert.Contains(viewModel.OutgoingHealing.Rows, static row => SkillName(row) == "Second Wind");
        Assert.Contains(viewModel.OutgoingHealing.Rows, static row => SkillName(row) == "Ally Heal");
    }

    [Fact]
    public void SelectSceneEncounterCombatant_Uses_Archived_ScenePayload_For_Summon_Attribution()
    {
        CombatResourceTestFixture.SetResources(BuildSkillMap(), new Dictionary<int, NpcDisplayEntry>());

        var language = new LanguageService();
        using var localization = new LocalizationService(language);
        var viewModel = new CombatantDetailsFlyoutViewModel(localization, new UiFrameBatchService());
        var archive = new EncounterArchiveService();
        var scene = new SceneLiveReadModel();
        var sink = new JournalingRuntimeObservationSink(scene.Journal, scene.Clock, () => scene.SessionId, scene.NextFlushId);

        const int playerId = 1001;
        const int summonId = 5001;
        const int bossId = 9001;

        sink.AppendNickname(playerId, "Perigee");
        sink.AppendSummon(playerId, summonId);
        ApplySceneContribution(scene, summonId, bossId, 11000010, 700, 10_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct, 1);
        ApplySceneContribution(scene, summonId, bossId, 11000010, 300, 11_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct, 2);
        sink.CompleteFlush(1);
        sink.CompleteFlush(2);

        var snapshot = scene.Owner.CreateSnapshot();
        var payload = scene.Owner.CreateArchivePayload();
        var record = archive.Archive(payload, "manual", isAutomatic: false);

        Assert.NotNull(record);

        scene.Reset();
        SelectArchivedSceneCombatant(viewModel, record!, playerId);

        Assert.Equal(playerId, viewModel.SelectedCombatantId);
        Assert.Equal(1000, viewModel.OutgoingDamage.Total);
        Assert.Equal(2, viewModel.OutgoingDamage.Hits);
    }

    [Fact]
    public void SelectBattleCombatant_Splits_Healing_And_Shield_Sections_With_Independent_Scopes()
    {
        CombatResourceTestFixture.SetResources(BuildSkillMap(), new Dictionary<int, NpcDisplayEntry>());

        using var scene = new SceneTestHarness();
        var language = new LanguageService();
        using var localization = new LocalizationService(language);
        var viewModel = new CombatantDetailsFlyoutViewModel(localization, new UiFrameBatchService());

        const int playerId = 1001;
        const int allyId = 1002;
        const int bossId = 9001;

        scene.AppendNickname(playerId, "Perigee");
        scene.AppendNickname(allyId, "Helper");

        ApplyContribution(scene.Owner, playerId, bossId, 11000010, 450, 1_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct);
        ApplyContribution(scene.Owner, playerId, playerId, 12000010, 250, 2_000, CombatMetricKind.Healing, CombatDeliveryKind.Direct);
        ApplyContribution(scene.Owner, playerId, playerId, 14000010, 300, 3_000, CombatMetricKind.ShieldGranted, CombatDeliveryKind.Pool);
        ApplyContribution(scene.Owner, playerId, allyId, 14000010, 200, 4_000, CombatMetricKind.ShieldGranted, CombatDeliveryKind.Pool);

        var snapshot = scene.CreateSnapshot();
        SelectSceneCombatant(viewModel, scene, playerId);

        Assert.Equal(250, viewModel.OutgoingHealing.Total);
        Assert.Equal(500, viewModel.OutgoingShield.Total);
        Assert.Equal(250, viewModel.IncomingHealing.Total);
        Assert.Equal(300, viewModel.IncomingShield.Total);
        Assert.Single(viewModel.OutgoingDetail.DamageCounterpartFilter.Counterparts);
        Assert.Single(viewModel.OutgoingDetail.HealingCounterpartFilter.Counterparts);
        Assert.Equal(2, viewModel.OutgoingDetail.ShieldCounterpartFilter.Counterparts.Count);

        SelectOnlyCounterpart(viewModel.OutgoingDetail.ShieldCounterpartFilter, allyId);

        Assert.Equal(250, viewModel.OutgoingHealing.Total);
        Assert.Equal(200, viewModel.OutgoingShield.Total);
        Assert.Single(viewModel.OutgoingShield.Rows);
        Assert.Equal("Barrier Ward", SkillName(viewModel.OutgoingShield.Rows[0]));
    }

    [Fact]
    public void SelectBattleCombatant_Does_Not_Treat_Hostile_Shield_Absorption_As_Shield_Counterpart()
    {
        CombatResourceTestFixture.SetResources(BuildSkillMap(), new Dictionary<int, NpcDisplayEntry>());

        using var scene = new SceneTestHarness();
        var language = new LanguageService();
        using var localization = new LocalizationService(language);
        var viewModel = new CombatantDetailsFlyoutViewModel(localization, new UiFrameBatchService());

        const int playerId = 1001;
        const int healerId = 1002;
        const int bossId = 9001;

        scene.AppendNickname(playerId, "Perigee");
        scene.AppendNickname(healerId, "Helper");

        ApplyContribution(scene.Owner, playerId, bossId, 11000010, 450, 500, CombatMetricKind.Damage, CombatDeliveryKind.Direct);
        ApplyContribution(scene.Owner, healerId, playerId, 13000010, 90, 1_000, CombatMetricKind.Healing, CombatDeliveryKind.Direct);
        ApplyContribution(scene.Owner, bossId, playerId, 14000010, 300, 2_000, CombatMetricKind.ShieldAbsorbed, CombatDeliveryKind.Pool);

        var snapshot = scene.CreateSnapshot();
        SelectSceneCombatant(viewModel, scene, playerId);

        Assert.Equal(90, viewModel.IncomingHealing.Total);
        Assert.Equal(0, viewModel.IncomingShield.Total);
        Assert.Equal(300, viewModel.IncomingShield.ShieldAbsorbed);
        Assert.Contains(viewModel.IncomingDetail.HealingCounterpartFilter.Counterparts, static counterpart => counterpart.CombatantId == healerId);
        Assert.Empty(viewModel.IncomingDetail.ShieldCounterpartFilter.Counterparts);
    }

    [Fact]
    public void SelectBattleCombatant_Preserves_Live_Scope_Filter_Across_Refreshes()
    {
        CombatResourceTestFixture.SetResources(BuildSkillMap(), new Dictionary<int, NpcDisplayEntry>());

        using var scene = new SceneTestHarness();
        var language = new LanguageService();
        using var localization = new LocalizationService(language);
        var viewModel = new CombatantDetailsFlyoutViewModel(localization, new UiFrameBatchService());

        const int playerId = 1001;
        const int bossId = 9001;
        const int addId = 9002;

        scene.AppendNickname(playerId, "Perigee");
        ApplyContribution(scene.Owner, playerId, bossId, 11000010, 500, 1_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct);
        ApplyContribution(scene.Owner, playerId, addId, 11000010, 200, 2_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct);

        var snapshot = scene.CreateSnapshot();
        SelectSceneCombatant(viewModel, scene, playerId);
        SelectOnlyCounterpart(viewModel.OutgoingDetail.DamageCounterpartFilter, bossId);

        ApplyContribution(scene.Owner, playerId, bossId, 11000010, 300, 3_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct);
        SelectSceneCombatant(viewModel, scene, playerId);

        AssertSelectedCounterpartIds(viewModel.OutgoingDetail.DamageCounterpartFilter, bossId);
        Assert.Equal(800, viewModel.OutgoingDamage.Total);
        Assert.Single(viewModel.OutgoingDamage.Rows);
    }

    [Fact]
    public void SelectBattleCombatant_Preserves_Counterpart_ViewModel_Identity_Across_Relevant_Refreshes()
    {
        CombatResourceTestFixture.SetResources(BuildSkillMap(), new Dictionary<int, NpcDisplayEntry>());

        using var scene = new SceneTestHarness();
        var language = new LanguageService();
        using var localization = new LocalizationService(language);
        var viewModel = new CombatantDetailsFlyoutViewModel(localization, new UiFrameBatchService());

        const int playerId = 1001;
        const int bossId = 9001;
        const int addId = 9002;

        scene.AppendNickname(playerId, "Perigee");
        ApplyContribution(scene.Owner, playerId, bossId, 11000010, 500, 1_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct);
        ApplyContribution(scene.Owner, playerId, addId, 11000010, 200, 2_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct);

        var snapshot = scene.CreateSnapshot();
        SelectSceneCombatant(viewModel, scene, playerId);

        var originalBossCounterpart = Assert.Single(
            viewModel.OutgoingDetail.DamageCounterpartFilter.Counterparts,
            static counterpart => counterpart.CombatantId == bossId);

        ApplyContribution(scene.Owner, playerId, bossId, 11000010, 300, 3_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct);

        snapshot = scene.CreateSnapshot();
        SelectSceneCombatant(viewModel, scene, playerId);

        var refreshedBossCounterpart = Assert.Single(
            viewModel.OutgoingDetail.DamageCounterpartFilter.Counterparts,
            static counterpart => counterpart.CombatantId == bossId);

        Assert.Same(originalBossCounterpart, refreshedBossCounterpart);
        Assert.Equal(800, refreshedBossCounterpart.DamageAmount);
        Assert.Equal(1000, viewModel.OutgoingDamage.Total);
    }

    [Fact]
    public void SelectBattleCombatant_Builds_PerSkill_Damage_Modifier_Summaries()
    {
        CombatResourceTestFixture.SetResources(BuildSkillMap(), new Dictionary<int, NpcDisplayEntry>());

        using var scene = new SceneTestHarness();
        var language = new LanguageService();
        using var localization = new LocalizationService(language);
        var viewModel = new CombatantDetailsFlyoutViewModel(localization, new UiFrameBatchService());

        const int playerId = 1001;
        const int bossId = 9001;

        scene.AppendNickname(playerId, "Perigee");

        ApplyContribution(scene.Owner, playerId, bossId, 11000010, 500, 1_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct, type: 3, modifiers: DamageModifiers.Front | DamageModifiers.Back | DamageModifiers.Smite);
        ApplyContribution(scene.Owner, playerId, bossId, 11000010, 400, 2_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct, modifiers: DamageModifiers.Parry | DamageModifiers.Perfect);
        ApplyContribution(scene.Owner, playerId, bossId, 11000010, 300, 3_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct, modifiers: DamageModifiers.Endurance);
        ApplyContribution(scene.Owner, playerId, bossId, 11000010, 200, 4_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct, modifiers: DamageModifiers.Parry | DamageModifiers.DefensivePerfect);
        ApplyContribution(scene.Owner, playerId, bossId, 11000010, 100, 5_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct, modifiers: DamageModifiers.Block);
        ApplyContribution(scene.Owner, playerId, bossId, 11000010, 50, 6_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct, modifiers: DamageModifiers.Block | DamageModifiers.DefensivePerfect);

        var snapshot = scene.CreateSnapshot();
        SelectSceneCombatant(viewModel, scene, playerId);

        var row = Assert.Single(viewModel.OutgoingDamage.Rows);

        Assert.Equal(6, row.Hits);
        AssertModifierValues(row.Criticals, row.CriticalRate, 1, 6);
        AssertModifierValues(row.Perfect, row.PerfectRate, 1, 6);
        AssertModifierValues(row.Smite, row.SmiteRate, 1, 6);
        AssertModifierValues(row.Parry, row.ParryRate, 2, 6);
        AssertModifierValues(row.PerfectParry, row.PerfectParryRate, 1, 6);
        AssertModifierValues(row.Endurance, row.EnduranceRate, 1, 6);
        AssertModifierValues(row.Front, row.FrontRate, 1, 6);
        AssertModifierValues(row.Back, row.BackRate, 1, 6);
        AssertModifierValues(row.Block, row.BlockRate, 2, 6);
        AssertModifierValues(row.PerfectBlock, row.PerfectBlockRate, 1, 6);
        AssertModifierValues(row.Evades, row.EvadeRate, 0, 6);
        AssertModifierValues(viewModel.OutgoingDamage.ParryCount, viewModel.OutgoingDamage.ParryRate, 2, 6);
        AssertModifierValues(viewModel.OutgoingDamage.PerfectParryCount, viewModel.OutgoingDamage.PerfectParryRate, 1, 6);
        AssertModifierValues(viewModel.OutgoingDamage.FrontCount, viewModel.OutgoingDamage.FrontRate, 1, 6);
        AssertModifierValues(viewModel.OutgoingDamage.BlockCount, viewModel.OutgoingDamage.BlockRate, 2, 6);
        AssertModifierValues(viewModel.OutgoingDamage.PerfectBlockCount, viewModel.OutgoingDamage.PerfectBlockRate, 1, 6);
    }

    [Fact]
    public void SelectBattleCombatant_Tracks_MultiHit_Modifiers_Without_Inflating_Direct_Hits()
    {
        CombatResourceTestFixture.SetResources(
        [
            new SkillDisplayEntry(13060250, "突襲", SkillCategory.Assassin, SkillSourceType.PcSkill)
        ], new Dictionary<int, NpcDisplayEntry>());

        using var scene = new SceneTestHarness();
        var language = new LanguageService();
        using var localization = new LocalizationService(language);
        var viewModel = new CombatantDetailsFlyoutViewModel(localization, new UiFrameBatchService());

        const int playerId = 1001;
        const int bossId = 9001;

        scene.AppendNickname(playerId, "Perigee");

        ApplyContribution(scene.Owner, playerId, bossId, 13060250, 35515, 1_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct, type: 2, marker: 1);
        ApplyContribution(
            scene.Owner,
            playerId,
            bossId,
            13060250,
            152936,
            2_000,
            CombatMetricKind.Damage,
            CombatDeliveryKind.Direct,
            type: 3,
            modifiers: DamageModifiers.Back | DamageModifiers.Smite | DamageModifiers.MultiHit,
            marker: 4,
            multiHitCount: 1);

        var snapshot = scene.CreateSnapshot();
        SelectSceneCombatant(viewModel, scene, playerId);

        var row = Assert.Single(viewModel.OutgoingDamage.Rows);

        Assert.Equal(2, row.Hits);
        Assert.Equal(188451, row.TotalAmount);
        AssertModifierValues(row.Criticals, row.CriticalRate, 1, 2);
        AssertModifierValues(row.Smite, row.SmiteRate, 1, 2);
        AssertModifierValues(row.MultiHit, row.MultiHitRate, 1, 2);
        AssertModifierValues(row.Back, row.BackRate, 1, 2);
    }

    [Fact]
    public void SelectBattleCombatant_Counts_MultiHit_Once_Per_Activation_Group()
    {
        CombatResourceTestFixture.SetResources(
        [
            new SkillDisplayEntry(17010230, "大地報應", SkillCategory.Cleric, SkillSourceType.PcSkill),
            new SkillDisplayEntry(17730000, "主神恩寵", SkillCategory.Cleric, SkillSourceType.PcSkill)
        ], new Dictionary<int, NpcDisplayEntry>());

        using var scene = new SceneTestHarness();
        var language = new LanguageService();
        using var localization = new LocalizationService(language);
        var viewModel = new CombatantDetailsFlyoutViewModel(localization, new UiFrameBatchService());

        const int playerId = 1001;
        const int bossId = 9001;

        scene.AppendNickname(playerId, "Perigee");

        ApplyContribution(
            scene.Owner,
            playerId,
            bossId,
            17010230,
            19958,
            1_000,
            CombatMetricKind.Damage,
            CombatDeliveryKind.Direct,
            type: 3,
            marker: 1,
            modifiers: DamageModifiers.Back | DamageModifiers.Perfect | DamageModifiers.MultiHit,
            multiHitCount: 2);
        ApplyContribution(
            scene.Owner,
            playerId,
            bossId,
            17730000,
            16790,
            2_000,
            CombatMetricKind.Damage,
            CombatDeliveryKind.Direct,
            type: 3,
            marker: 2,
            modifiers: DamageModifiers.Back);
        ApplyContribution(
            scene.Owner,
            playerId,
            bossId,
            17010230,
            19322,
            3_000,
            CombatMetricKind.Damage,
            CombatDeliveryKind.Direct,
            type: 3,
            marker: 3,
            modifiers: DamageModifiers.Back | DamageModifiers.MultiHit,
            multiHitCount: 2);
        ApplyContribution(
            scene.Owner,
            playerId,
            bossId,
            17730000,
            16369,
            4_000,
            CombatMetricKind.Damage,
            CombatDeliveryKind.Direct,
            type: 3,
            marker: 4,
            modifiers: DamageModifiers.Back);

        var snapshot = scene.CreateSnapshot();
        SelectSceneCombatant(viewModel, scene, playerId);

        var rows = viewModel.OutgoingDamage.Rows.OrderBy(row => row.SkillCode).ToArray();

        Assert.Equal(2, rows.Length);
        Assert.Equal("大地報應", SkillName(rows[0]));
        AssertModifierValues(rows[0].MultiHit, rows[0].MultiHitRate, 2, 2);
        Assert.Equal("主神恩寵", SkillName(rows[1]));
        AssertModifierValues(rows[1].MultiHit, rows[1].MultiHitRate, 0, 2);
        AssertModifierValues(viewModel.OutgoingDamage.MultiHitCount, viewModel.OutgoingDamage.MultiHitRate, 2, 4);
    }

    [Fact]
    public void SelectBattleCombatant_Keeps_Very_Large_Periodic_Damage_Totals_Consistent()
    {
        CombatResourceTestFixture.SetResources(BuildSkillMap(), new Dictionary<int, NpcDisplayEntry>());

        using var scene = new SceneTestHarness();
        var language = new LanguageService();
        using var localization = new LocalizationService(language);
        var viewModel = new CombatantDetailsFlyoutViewModel(localization, new UiFrameBatchService());

        const int playerId = 1001;
        const int bossId = 9001;

        scene.AppendNickname(playerId, "Perigee");

        ApplyContribution(scene.Owner, playerId, bossId, 11000010, int.MaxValue, 1_000, CombatMetricKind.Damage, CombatDeliveryKind.Periodic, PeriodicEffectRelation.Target, 9);
        ApplyContribution(scene.Owner, playerId, bossId, 11000010, int.MaxValue, 2_000, CombatMetricKind.Damage, CombatDeliveryKind.Periodic, PeriodicEffectRelation.Target, 9);
        ApplyContribution(scene.Owner, playerId, bossId, 11000010, int.MaxValue, 3_000, CombatMetricKind.Damage, CombatDeliveryKind.Periodic, PeriodicEffectRelation.Target, 9);
        ApplyContribution(scene.Owner, playerId, bossId, 11000010, int.MaxValue, 4_000, CombatMetricKind.Damage, CombatDeliveryKind.Periodic, PeriodicEffectRelation.Target, 9);

        var snapshot = scene.CreateSnapshot();
        SelectSceneCombatant(viewModel, scene, playerId);

        var expectedDamage = 4L * int.MaxValue;

        Assert.Equal(expectedDamage, snapshot.Combatants[playerId].DamageAmount);
        Assert.Equal(expectedDamage, viewModel.OutgoingDamage.Total);
        Assert.Equal(0, viewModel.OutgoingDamage.Hits);
        Assert.Equal(4, viewModel.OutgoingDamage.PeriodicHits);

        var row = Assert.Single(viewModel.OutgoingDamage.Rows);
        Assert.Equal(expectedDamage, row.TotalAmount);
        Assert.Equal(0, row.Hits);
        Assert.Equal(4, row.PeriodicHits);
    }

    [Fact]
    public void SelectBattleCombatant_Damage_Hits_And_Modifier_Rates_Ignore_Periodic_Ticks()
    {
        CombatResourceTestFixture.SetResources(
        [
            new SkillDisplayEntry(17010010, "破滅之語", SkillCategory.Cleric, SkillSourceType.PcSkill),
            new SkillDisplayEntry(17020010, "痛苦連鎖", SkillCategory.Cleric, SkillSourceType.PcSkill),
            new SkillDisplayEntry(17030010, "弱化之印", SkillCategory.Cleric, SkillSourceType.PcSkill)
        ], new Dictionary<int, NpcDisplayEntry>());

        using var scene = new SceneTestHarness();
        var language = new LanguageService();
        using var localization = new LocalizationService(language);
        var viewModel = new CombatantDetailsFlyoutViewModel(localization, new UiFrameBatchService());

        const int playerId = 1001;
        const int bossId = 9001;

        scene.AppendNickname(playerId, "Perigee");

        ApplyContribution(scene.Owner, playerId, bossId, 17010010, 500, 1_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct, type: 3);
        ApplyContribution(scene.Owner, playerId, bossId, 17010010, 100, 1_500, CombatMetricKind.Damage, CombatDeliveryKind.Periodic, PeriodicEffectRelation.Target, 9);
        ApplyContribution(scene.Owner, playerId, bossId, 17010010, 100, 2_000, CombatMetricKind.Damage, CombatDeliveryKind.Periodic, PeriodicEffectRelation.Target, 9);

        ApplyContribution(scene.Owner, playerId, bossId, 17020010, 450, 3_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct);
        ApplyContribution(scene.Owner, playerId, bossId, 17020010, 90, 3_500, CombatMetricKind.Damage, CombatDeliveryKind.Periodic, PeriodicEffectRelation.Target, 9);
        ApplyContribution(scene.Owner, playerId, bossId, 17020010, 90, 4_000, CombatMetricKind.Damage, CombatDeliveryKind.Periodic, PeriodicEffectRelation.Target, 9);

        ApplyContribution(scene.Owner, playerId, bossId, 17030010, 300, 5_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct, modifiers: DamageModifiers.Back);
        ApplyContribution(scene.Owner, playerId, bossId, 17030010, 250, 5_500, CombatMetricKind.Damage, CombatDeliveryKind.Direct);
        ApplyContribution(scene.Owner, playerId, bossId, 17030010, 80, 6_000, CombatMetricKind.Damage, CombatDeliveryKind.Periodic, PeriodicEffectRelation.Target, 9);
        ApplyContribution(scene.Owner, playerId, bossId, 17030010, 80, 6_500, CombatMetricKind.Damage, CombatDeliveryKind.Periodic, PeriodicEffectRelation.Target, 9);
        ApplyContribution(scene.Owner, playerId, bossId, 17030010, 80, 7_000, CombatMetricKind.Damage, CombatDeliveryKind.Periodic, PeriodicEffectRelation.Target, 9);

        var snapshot = scene.CreateSnapshot();
        SelectSceneCombatant(viewModel, scene, playerId);

        Assert.Equal(4, viewModel.OutgoingDamage.Hits);
        Assert.Equal(7, viewModel.OutgoingDamage.PeriodicHits);
        AssertModifierValues(viewModel.OutgoingDamage.Criticals, viewModel.OutgoingDamage.CriticalRate, 1, 4);
        AssertModifierValues(viewModel.OutgoingDamage.BackCount, viewModel.OutgoingDamage.BackRate, 1, 4);

        Assert.Collection(
            viewModel.OutgoingDamage.Rows.OrderBy(static row => SkillName(row), StringComparer.Ordinal),
            row =>
            {
                Assert.Equal("弱化之印", SkillName(row));
                Assert.Equal(2, row.Hits);
                Assert.Equal(3, row.PeriodicHits);
                AssertModifierValues(row.Criticals, row.CriticalRate, 0, 2);
                AssertModifierValues(row.Back, row.BackRate, 1, 2);
            },
            row =>
            {
                Assert.Equal("痛苦連鎖", SkillName(row));
                Assert.Equal(1, row.Hits);
                Assert.Equal(2, row.PeriodicHits);
                AssertModifierValues(row.Criticals, row.CriticalRate, 0, 1);
            },
            row =>
            {
                Assert.Equal("破滅之語", SkillName(row));
                Assert.Equal(1, row.Hits);
                Assert.Equal(2, row.PeriodicHits);
                AssertModifierValues(row.Criticals, row.CriticalRate, 1, 1);
            });
    }

    [Fact]
    public void SelectBattleCombatant_Tracks_Evade_And_Block_Defense_Outcomes()
    {
        CombatResourceTestFixture.SetResources(
        [
            new SkillDisplayEntry(11000010, "Strike", SkillCategory.Gladiator, SkillSourceType.PcSkill),
            new SkillDisplayEntry(1100020, "Croka Light Beam", SkillCategory.Npc, SkillSourceType.Unknown)
        ], new Dictionary<int, NpcDisplayEntry>());

        using var scene = new SceneTestHarness();
        var language = new LanguageService();
        using var localization = new LocalizationService(language);
        var viewModel = new CombatantDetailsFlyoutViewModel(localization, new UiFrameBatchService());

        const int playerId = 1001;
        const int bossId = 9001;

        scene.AppendNickname(playerId, "Perigee");
        ApplyContribution(scene.Owner, playerId, bossId, 11000010, 100, 500, CombatMetricKind.Damage, CombatDeliveryKind.Direct);

        ApplyContribution(scene.Owner, bossId, playerId, 1100020, 1, 1_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct, modifiers: DamageModifiers.Endurance | DamageModifiers.Regeneration);
        ApplyContribution(scene.Owner, bossId, playerId, 1100020, 1, 2_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct, modifiers: DamageModifiers.Endurance);
        ApplyContribution(scene.Owner, bossId, playerId, 1100020, 0, 3_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct, modifiers: DamageModifiers.Evade, hitContribution: 0, attemptContribution: 1);
        ApplyContribution(scene.Owner, bossId, playerId, 1100020, 0, 4_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct, modifiers: DamageModifiers.Evade, hitContribution: 0, attemptContribution: 1);
        ApplyContribution(scene.Owner, bossId, playerId, 1100020, 11, 5_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct, modifiers: DamageModifiers.Parry);
        ApplyContribution(scene.Owner, bossId, playerId, 1100020, 1, 6_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct, modifiers: DamageModifiers.Endurance);
        ApplyContribution(scene.Owner, bossId, playerId, 1100020, 0, 7_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct, modifiers: DamageModifiers.Evade, hitContribution: 0, attemptContribution: 1);
        ApplyContribution(scene.Owner, bossId, playerId, 1100020, 11, 8_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct, modifiers: DamageModifiers.Block);
        ApplyContribution(scene.Owner, bossId, playerId, 1100020, 1, 9_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct, modifiers: DamageModifiers.Block | DamageModifiers.Perfect);
        ApplyContribution(scene.Owner, bossId, playerId, 1100020, 1, 10_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct, modifiers: DamageModifiers.Parry | DamageModifiers.DefensivePerfect);
        ApplyContribution(scene.Owner, bossId, playerId, 1100020, 1, 11_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct, modifiers: DamageModifiers.Block | DamageModifiers.DefensivePerfect);

        var snapshot = scene.CreateSnapshot();
        SelectSceneCombatant(viewModel, scene, playerId);

        var row = Assert.Single(viewModel.IncomingDamage.Rows);

        Assert.Equal(28, viewModel.IncomingDamage.Total);
        Assert.Equal(11, viewModel.IncomingDamage.Attempts);
        Assert.Equal(8, viewModel.IncomingDamage.Hits);
        Assert.Equal(3, viewModel.IncomingDamage.Evades);
        Assert.Equal(11, row.Attempts);
        Assert.Equal(8, row.Hits);
        AssertModifierValues(row.Parry, row.ParryRate, 2, 8);
        AssertModifierValues(row.PerfectParry, row.PerfectParryRate, 1, 8);
        AssertModifierValues(row.Endurance, row.EnduranceRate, 3, 8);
        AssertModifierValues(row.Regeneration, row.RegenerationRate, 1, 8);
        AssertModifierValues(row.Block, row.BlockRate, 3, 8);
        AssertModifierValues(row.PerfectBlock, row.PerfectBlockRate, 1, 8);
        AssertModifierValues(row.Perfect, row.PerfectRate, 1, 8);
        AssertModifierValues(row.Evades, row.EvadeRate, 3, 11);
        AssertModifierValues(viewModel.IncomingDamage.PerfectParryCount, viewModel.IncomingDamage.PerfectParryRate, 1, 8);
        AssertModifierValues(viewModel.IncomingDamage.PerfectBlockCount, viewModel.IncomingDamage.PerfectBlockRate, 1, 8);
        AssertModifierValues(viewModel.IncomingDamage.RegenerationCount, viewModel.IncomingDamage.RegenerationRate, 1, 8);
        AssertModifierValues(viewModel.IncomingDamage.Evades, viewModel.IncomingDamage.EvadeRate, 3, 11);
    }

    [Fact]
    public void SelectBattleCombatant_Keeps_Synthetic_Invincible_In_Summary_Without_Showing_Fake_Dodge_Row()
    {
        CombatResourceTestFixture.SetResources(
        [
            new SkillDisplayEntry(11000010, "Strike", SkillCategory.Gladiator, SkillSourceType.PcSkill)
        ], new Dictionary<int, NpcDisplayEntry>());

        using var scene = new SceneTestHarness();
        var language = new LanguageService();
        using var localization = new LocalizationService(language);
        var viewModel = new CombatantDetailsFlyoutViewModel(localization, new UiFrameBatchService());

        const int playerId = 1001;
        const int bossId = 9001;

        scene.AppendNickname(playerId, "Perigee");
        ApplyContribution(scene.Owner, playerId, bossId, 11000010, 100, 1_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct);
        ApplyContribution(
            scene.Owner,
            playerId,
            bossId,
            SyntheticCombatSkillCodes.UnresolvedInvincible,
            0,
            2_000,
            CombatMetricKind.Damage,
            CombatDeliveryKind.Direct,
            modifiers: DamageModifiers.Invincible,
            hitContribution: 0,
            attemptContribution: 1);

        var snapshot = scene.CreateSnapshot();
        SelectSceneCombatant(viewModel, scene, playerId);

        var row = Assert.Single(viewModel.OutgoingDamage.Rows);

        Assert.Equal("Strike", SkillName(row));
        Assert.Equal(2, viewModel.OutgoingDamage.Attempts);
        Assert.Equal(1, viewModel.OutgoingDamage.Hits);
        Assert.Equal(0, viewModel.OutgoingDamage.Evades);
        Assert.Equal(1, viewModel.OutgoingDamage.Invincible);
        AssertModifierValues(viewModel.OutgoingDamage.Evades, viewModel.OutgoingDamage.EvadeRate, 0, 2);
        AssertModifierValues(viewModel.OutgoingDamage.Invincible, viewModel.OutgoingDamage.InvincibleRate, 1, 2);
    }

    [Fact]
    public void SelectBattleCombatant_Counts_UnresolvedAttacker_Invincible_In_Incoming_Summary_Without_UnknownScope()
    {
        CombatResourceTestFixture.SetResources(
        [
            new SkillDisplayEntry(11000010, "Strike", SkillCategory.Gladiator, SkillSourceType.PcSkill),
            new SkillDisplayEntry(99000010, "Boss Slam", SkillCategory.Npc, SkillSourceType.Unknown)
        ], new Dictionary<int, NpcDisplayEntry>());

        using var scene = new SceneTestHarness();
        var language = new LanguageService();
        using var localization = new LocalizationService(language);
        var viewModel = new CombatantDetailsFlyoutViewModel(localization, new UiFrameBatchService());

        const int playerId = 1001;
        const int bossId = 9001;

        scene.AppendNickname(playerId, "Perigee");
        ApplyContribution(scene.Owner, playerId, bossId, 11000010, 100, 1_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct);
        ApplyContribution(scene.Owner, bossId, playerId, 99000010, 25, 2_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct);
        ApplyContribution(
            scene.Owner,
            0,
            playerId,
            SyntheticCombatSkillCodes.UnresolvedInvincible,
            0,
            3_000,
            CombatMetricKind.Damage,
            CombatDeliveryKind.Direct,
            modifiers: DamageModifiers.Invincible,
            hitContribution: 0,
            attemptContribution: 1);

        var snapshot = scene.CreateSnapshot();
        SelectSceneCombatant(viewModel, scene, playerId);

        var row = Assert.Single(viewModel.IncomingDamage.Rows);

        Assert.Equal("Boss Slam", SkillName(row));
        Assert.Equal(2, viewModel.IncomingDamage.Attempts);
        Assert.Equal(1, viewModel.IncomingDamage.Hits);
        Assert.Equal(1, viewModel.IncomingDamage.Invincible);
        Assert.DoesNotContain(viewModel.IncomingDamage.ScopeOptions, option => option.CombatantId == 0);
        AssertModifierValues(viewModel.IncomingDamage.Invincible, viewModel.IncomingDamage.InvincibleRate, 1, 2);
    }

    [Fact]
    public void SelectBattleCombatant_Separates_Healing_From_Mana_Change_Resources()
    {
        CombatResourceTestFixture.SetResources(BuildSkillMap(), new Dictionary<int, NpcDisplayEntry>());

        using var scene = new SceneTestHarness();
        var language = new LanguageService();
        using var localization = new LocalizationService(language);
        var viewModel = new CombatantDetailsFlyoutViewModel(localization, new UiFrameBatchService());

        const int playerId = 1001;
        const int allyId = 1002;
        const int bossId = 9001;

        scene.AppendNickname(playerId, "Perigee");
        scene.AppendNickname(allyId, "Helper");

        ApplyContribution(scene.Owner, playerId, bossId, 11000010, 100, 500, CombatMetricKind.Damage, CombatDeliveryKind.Direct);
        ApplyContribution(scene.Owner, playerId, playerId, 12000010, 250, 1_000, CombatMetricKind.Healing, CombatDeliveryKind.Direct);
        ApplyResource(scene.Owner, playerId, playerId, 12000010, 250, 1_000, CombatResourceKind.Health, CombatResourceDeliveryKind.Direct);
        ApplyResource(scene.Owner, playerId, playerId, 13000010, 40, 3_000, CombatResourceKind.Mana, CombatResourceDeliveryKind.Direct);
        ApplyResource(scene.Owner, allyId, playerId, 13000010, 30, 4_000, CombatResourceKind.Mana, CombatResourceDeliveryKind.Direct);
        ApplyContribution(scene.Owner, playerId, bossId, 11000010, 100, 5_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct);

        SelectSceneCombatant(viewModel, scene, playerId);

        Assert.Equal(250, viewModel.OutgoingHealing.Total);
        Assert.Equal(250, viewModel.IncomingHealing.Total);
        Assert.Equal(40, viewModel.OutgoingResource.ManaChange);
        Assert.Equal(1, viewModel.OutgoingResource.EventCount);
        Assert.Single(viewModel.OutgoingResource.Rows);
        Assert.Equal(70, viewModel.IncomingResource.ManaChange);
        Assert.Equal(2, viewModel.IncomingResource.EventCount);
        Assert.Equal(2, viewModel.IncomingResource.DirectEvents);
        Assert.Equal(0, viewModel.IncomingResource.PeriodicEvents);
        Assert.Single(viewModel.IncomingResource.Rows);

        Assert.Single(viewModel.OutgoingDetail.ResourceCounterpartFilter.Counterparts);
        Assert.Equal(2, viewModel.IncomingDetail.ResourceCounterpartFilter.Counterparts.Count);
        SelectOnlyCounterpart(viewModel.IncomingDetail.ResourceCounterpartFilter, allyId);

        Assert.Equal(30, viewModel.IncomingResource.ManaChange);
        Assert.Equal(1, viewModel.IncomingResource.EventCount);
        Assert.Single(viewModel.IncomingResource.Rows);
    }

    private static SkillDisplayCatalog BuildSkillMap()
    {
        return
        [
            new SkillDisplayEntry(11000010, "Strike", SkillCategory.Gladiator, SkillSourceType.PcSkill),
            new SkillDisplayEntry(12000010, "Second Wind", SkillCategory.Gladiator, SkillSourceType.PcSkill),
            new SkillDisplayEntry(13000010, "Ally Heal", SkillCategory.Cleric, SkillSourceType.PcSkill),
            new SkillDisplayEntry(14000010, "Barrier Ward", SkillCategory.Cleric, SkillSourceType.PcSkill),
            new SkillDisplayEntry(17730000, "Empyrean Lord's Grace", SkillCategory.Cleric, SkillSourceType.PcSkill),
            new SkillDisplayEntry(99000010, "Boss Slam", SkillCategory.Npc, SkillSourceType.Unknown)
        ];
    }

    private static void ApplyContribution(
        SceneReadModelOwner owner,
        int sourceId,
        int targetId,
        int skillCode,
        int amount,
        long timestamp,
        CombatMetricKind metric,
        CombatDeliveryKind delivery,
        PeriodicEffectRelation periodicRelation,
        int periodicMode,
        int type = 0,
        DamageModifiers modifiers = DamageModifiers.None,
        int marker = 0,
        int hitContribution = 1,
        int attemptContribution = 1,
        int multiHitCount = 0,
        RawPacketReference raw = default)
    {
        var wireModifiers = type == 3 ? modifiers | DamageModifiers.Critical : modifiers;
        var observation = new CombatWireObservation
        {
            SkillCode = skillCode,
            Damage = amount,
            HitCount = hitContribution,
            AttemptCount = attemptContribution,
            Marker = marker,
            Type = type,
            MultiHitCount = multiHitCount,
            Modifiers = wireModifiers,
            ResourceKind = metric == CombatMetricKind.Healing ? CombatResourceKind.Health : CombatResourceKind.Unknown,
            OutcomeKind = (wireModifiers & DamageModifiers.Invincible) != 0 ? CombatWireOutcomeKind.ActiveSkillInvincible : CombatWireOutcomeKind.None,
            PeriodicRelation = periodicRelation,
            PeriodicMode = periodicMode
        };
        var resolution = CreateResolution(metric, delivery, wireModifiers);
        if (amount > 0)
        {
            var contribution = new CombatContribution(metric, delivery, amount, resolution);
            owner.Combat.ApplyCombat(sourceId, targetId, in observation, in contribution, timestamp, raw: raw);
        }

        var tracksMechanics = metric == CombatMetricKind.Damage && delivery != CombatDeliveryKind.Periodic;
        if (!tracksMechanics)
            return;

        var hitCount = Math.Max(0, hitContribution);
        var attemptCount = Math.Max(hitCount, Math.Max(0, attemptContribution));
        var mechanic = new CombatMechanicOccurrence(
            wireModifiers,
            hitCount,
            attemptCount,
            (wireModifiers & DamageModifiers.Evade) != 0 ? attemptCount : 0,
            (wireModifiers & DamageModifiers.Invincible) != 0 ? attemptCount : 0,
            (wireModifiers & DamageModifiers.MultiHit) != 0 ? 1 : 0,
            Math.Max(0, multiHitCount),
            resolution);
        if (mechanic.HasFacts)
        {
            var sourceObservationOrdinal = Math.Max(owner.Combat.Revision, owner.Mechanics.Revision) + 1;
            owner.Mechanics.Apply(sourceId, targetId, in observation, in mechanic, timestamp, sourceObservationOrdinal, raw);
        }
    }

    private static void ApplyResource(
        SceneReadModelOwner owner,
        int sourceId,
        int targetId,
        int skillCode,
        long amount,
        long timestamp,
        CombatResourceKind resourceKind,
        CombatResourceDeliveryKind delivery)
    {
        var observation = new CombatWireObservation
        {
            SkillCode = skillCode,
            Damage = amount,
            ResourceKind = resourceKind,
            PeriodicRelation = delivery == CombatResourceDeliveryKind.Periodic
                ? PeriodicEffectRelation.Target
                : PeriodicEffectRelation.None,
            PeriodicMode = delivery == CombatResourceDeliveryKind.Periodic ? 9 : 0
        };
        var packetRule = (resourceKind, delivery) switch
        {
            (CombatResourceKind.Health, CombatResourceDeliveryKind.Direct) => CombatPacketRule.DirectHealthResource,
            (CombatResourceKind.Health, CombatResourceDeliveryKind.Periodic) => CombatPacketRule.PeriodicHealthResource,
            (CombatResourceKind.Mana, CombatResourceDeliveryKind.Direct) => CombatPacketRule.DirectManaResource,
            (CombatResourceKind.Mana, CombatResourceDeliveryKind.Periodic) => CombatPacketRule.PeriodicManaResource,
            _ => throw new ArgumentOutOfRangeException(nameof(resourceKind), resourceKind, null)
        };
        var resource = new CombatResourceOccurrence(
            resourceKind,
            CombatResourceFlowKind.Unknown,
            delivery,
            amount,
            CombatResolutionTrace.FromPacket(packetRule, default, default));
        var sourceObservationOrdinal = Math.Max(owner.Combat.Revision, owner.Resources.Revision) + 1;
        owner.Resources.Apply(sourceId, targetId, in observation, in resource, timestamp, sourceObservationOrdinal, default);
    }

    private static void ApplyContribution(
        SceneReadModelOwner owner,
        int sourceId,
        int targetId,
        int skillCode,
        int amount,
        long timestamp,
        CombatMetricKind metric,
        CombatDeliveryKind delivery,
        int type = 0,
        DamageModifiers modifiers = DamageModifiers.None,
        int marker = 0,
        int hitContribution = 1,
        int attemptContribution = 1,
        int multiHitCount = 0,
        RawPacketReference raw = default) =>
        ApplyContribution(
            owner,
            sourceId,
            targetId,
            skillCode,
            amount,
            timestamp,
            metric,
            delivery,
            delivery == CombatDeliveryKind.Periodic ? PeriodicEffectRelation.Target : PeriodicEffectRelation.None,
            delivery == CombatDeliveryKind.Periodic ? 9 : 0,
            type,
            modifiers,
            marker,
            hitContribution,
            attemptContribution,
            multiHitCount,
            raw);

    private static void ApplySceneContribution(
        SceneLiveReadModel scene,
        int sourceId,
        int targetId,
        int skillCode,
        int amount,
        long timestamp,
        CombatMetricKind metric,
        CombatDeliveryKind delivery,
        long flushId)
    {
        var raw = new RawPacketReference(0, 0, flushId);
        ApplyContribution(scene.Owner, sourceId, targetId, skillCode, amount, timestamp, metric, delivery, raw: raw);
    }

    private static CombatResolutionTrace CreateResolution(CombatMetricKind metric, CombatDeliveryKind delivery, DamageModifiers modifiers)
    {
        var packetRule = (metric, delivery, modifiers & (DamageModifiers.Evade | DamageModifiers.Invincible)) switch
        {
            (CombatMetricKind.Damage, _, DamageModifiers.Invincible) => CombatPacketRule.ActiveSkillInvincible,
            (CombatMetricKind.Damage, _, DamageModifiers.Evade) => CombatPacketRule.CompactAvoidance,
            (CombatMetricKind.Damage, CombatDeliveryKind.Periodic, _) => CombatPacketRule.PeriodicValue,
            (CombatMetricKind.Damage, _, _) => CombatPacketRule.DirectValue,
            (CombatMetricKind.Healing, CombatDeliveryKind.Periodic, _) => CombatPacketRule.PeriodicHealthResource,
            (CombatMetricKind.Healing, _, _) => CombatPacketRule.DirectHealthResource,
            (CombatMetricKind.ShieldGranted, _, _) => CombatPacketRule.PeriodicShieldGrant,
            (CombatMetricKind.ShieldAbsorbed, _, _) => CombatPacketRule.PeriodicShieldAbsorbed,
            _ => throw new ArgumentOutOfRangeException(nameof(metric), metric, "Combat metric is invalid.")
        };
        var materialization = metric switch
        {
            CombatMetricKind.ShieldGranted => CombatMaterializationKind.PeriodicPoolGrant,
            CombatMetricKind.ShieldAbsorbed => CombatMaterializationKind.PeriodicPoolAbsorb,
            _ => CombatMaterializationKind.Primary
        };
        var authority = packetRule is CombatPacketRule.DirectValue or CombatPacketRule.PeriodicValue
            ? CombatResolutionAuthority.PacketDefault
            : CombatResolutionAuthority.Packet;

        return new CombatResolutionTrace(
            packetRule,
            CombatSemanticMatchKind.None,
            authority,
            materialization,
            CombatAssociationKind.None,
            default,
            default,
            default,
            default,
            0,
            0,
            -1,
            0);
    }

    private static void AssertModifierValues(int actualCount, double actualRate, int expectedCount, int denominator)
    {
        Assert.Equal(expectedCount, actualCount);
        var expectedRate = denominator > 0 ? expectedCount / (double)denominator : 0d;
        Assert.Equal(expectedRate, actualRate, 10);
    }

    private static string SkillName(SkillDetailRowViewModel row)
        => CombatResourceRegistry.DisplaySkillNameFor(row.SkillCode);

    private static void SelectSceneCombatant(CombatantDetailsFlyoutViewModel viewModel, SceneTestHarness scene, int combatantId, bool forceRefresh = false)
    {
        var snapshot = scene.CreateSnapshot();
        SelectSceneCombatant(viewModel, scene, snapshot, combatantId, forceRefresh);
    }

    private static void SelectSceneCombatant(CombatantDetailsFlyoutViewModel viewModel, SceneTestHarness scene, SceneCombatSnapshot snapshot, int combatantId, bool forceRefresh = false)
    {
        var detail = scene.CreateDetailDelta(snapshot, combatantId, forceRefresh);
        viewModel.SelectSceneEncounterCombatant(snapshot.EncounterId, combatantId, snapshot, detail, forceRefresh);
    }

    private static void SelectSceneCombatant(CombatantDetailsFlyoutViewModel viewModel, SceneReadModelOwner scene, SceneCombatSnapshot snapshot, int combatantId, bool forceRefresh = false)
    {
        var detail = scene.CreateDetailDelta(snapshot, combatantId, forceRefresh);
        viewModel.SelectSceneEncounterCombatant(snapshot.EncounterId, combatantId, snapshot, detail, forceRefresh);
    }

    private static void SelectArchivedSceneCombatant(CombatantDetailsFlyoutViewModel viewModel, ArchivedEncounterRecord record, int combatantId, bool forceRefresh = false)
    {
        var detail = record.ScenePayload.CreateDetailDelta(combatantId);
        viewModel.SelectSceneEncounterCombatant(record.ScenePayload.Snapshot.EncounterId, combatantId, record.ScenePayload.Snapshot, detail, forceRefresh);
    }

    [Fact]
    public void ScopeOptions_Resolve_Npc_Name_From_Catalog_When_NpcCode_Set()
    {
        var catalog = ResourceCatalog.Load(ResourceLanguage.English).NpcCatalog;
        CombatResourceTestFixture.SetResources(BuildSkillMap(), catalog);

        using var scene = new SceneTestHarness();
        var language = new LanguageService();
        using var localization = new LocalizationService(language);
        var viewModel = new CombatantDetailsFlyoutViewModel(localization, new UiFrameBatchService());

        const int playerId = 1001;
        const int npcInstanceId = 29994;
        const int npcCode = 2400032;

        scene.AppendNickname(playerId, "Perigee");
        scene.AppendNpcCode(npcInstanceId, npcCode);
        scene.AppendNpcKind(npcInstanceId, NpcKind.Monster);

        ApplyContribution(scene.Owner, playerId, npcInstanceId, 11000010, 500, 1_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct);
        ApplyContribution(scene.Owner, playerId, npcInstanceId, 11000010, 300, 5_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct);

        var snapshot = scene.CreateSnapshot();
        SelectSceneCombatant(viewModel, scene, playerId);

        Assert.Equal(playerId, viewModel.SelectedCombatantId);
        Assert.Single(viewModel.OutgoingDetail.DamageCounterpartFilter.Counterparts);

        var counterpart = viewModel.OutgoingDetail.DamageCounterpartFilter.Counterparts.FirstOrDefault(x => x.CombatantId == npcInstanceId);
        Assert.NotNull(counterpart);
        Assert.True(catalog.ContainsKey(npcCode));
        Assert.Equal(npcInstanceId, counterpart!.CombatantId);
    }

    [Fact]
    public void ScopeOptions_Resolve_Npc_Name_From_Archived_ScenePayload()
    {
        var catalog = ResourceCatalog.Load(ResourceLanguage.English).NpcCatalog;
        CombatResourceTestFixture.SetResources(BuildSkillMap(), catalog);

        var language = new LanguageService();
        using var localization = new LocalizationService(language);
        var viewModel = new CombatantDetailsFlyoutViewModel(localization, new UiFrameBatchService());
        var archive = new EncounterArchiveService();
        var scene = new SceneLiveReadModel();
        var sink = new JournalingRuntimeObservationSink(scene.Journal, scene.Clock, () => scene.SessionId, scene.NextFlushId);

        const int playerId = 1001;
        const int npcInstanceId = 29994;
        const int npcCode = 2400032;

        sink.AppendNickname(playerId, "Perigee");
        sink.AppendNpcCode(npcInstanceId, npcCode);
        sink.AppendNpcKind(npcInstanceId, NpcKind.Monster);
        sink.AppendNpcName(npcCode, "訓練用稻草人");
        ApplySceneContribution(scene, playerId, npcInstanceId, 11000010, 600, 10_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct, 1);
        ApplySceneContribution(scene, playerId, npcInstanceId, 11000010, 400, 15_000, CombatMetricKind.Damage, CombatDeliveryKind.Direct, 2);
        sink.CompleteFlush(1);
        sink.CompleteFlush(2);

        var archivedSnapshot = scene.Owner.CreateSnapshot();
        var payload = scene.Owner.CreateArchivePayload();
        var record = archive.Archive(payload, "manual", isAutomatic: false);
        Assert.NotNull(record);

        scene.Reset();
        SelectArchivedSceneCombatant(viewModel, record!, playerId);

        var counterpart = viewModel.OutgoingDetail.DamageCounterpartFilter.Counterparts.FirstOrDefault(x => x.CombatantId == npcInstanceId);
        Assert.NotNull(counterpart);
        Assert.True(catalog.ContainsKey(npcCode));
        Assert.Equal(npcInstanceId, counterpart!.CombatantId);
    }

    private static void SelectOnlyCounterpart(DetailCounterpartFilterViewModel filter, int combatantId)
    {
        foreach (var counterpart in filter.Counterparts)
        {
            counterpart.IsSelected = counterpart.CombatantId == combatantId;
        }
    }

    private static void SelectCounterparts(DetailCounterpartFilterViewModel filter, params int[] combatantIds)
    {
        var selectedIds = combatantIds.ToHashSet();
        foreach (var counterpart in filter.Counterparts)
        {
            counterpart.IsSelected = selectedIds.Contains(counterpart.CombatantId);
        }
    }

    private static void AssertSelectedCounterpartIds(DetailCounterpartFilterViewModel filter, params int[] expectedCombatantIds)
    {
        var selectedIds = filter.Counterparts
            .Where(static counterpart => counterpart.IsSelected)
            .Select(static counterpart => counterpart.CombatantId)
            .OrderBy(static id => id)
            .ToArray();

        Array.Sort(expectedCombatantIds);
        Assert.Equal(expectedCombatantIds, selectedIds);
    }

    // The Digital twin tab: without a twin only why and the button; with one the header, the stat sums with their parts,
    // gear, skills with their level and how much of it gear and Daevanion add, boards and titles.
    [Fact]
    public void Twin_Tab_Shows_The_Twin_Or_Why_Not()
    {
        var language = new LanguageService();
        using var localization = new LocalizationService(language);
        var viewModel = new CombatantDetailsFlyoutViewModel(localization, new UiFrameBatchService()) { IsTwinSelected = true };
        var lookUps = 0;
        viewModel.TwinLookUpRequested += () => lookUps++;

        viewModel.ShowDigitalTwin(null, "Not looked up yet.", canLookUp: true);
        Assert.Equal((false, "Not looked up yet.", true), (viewModel.HasTwin, viewModel.TwinStatusText, viewModel.CanLookUpTwin));
        viewModel.LookUpTwinCommand.Execute(null);
        Assert.Equal(1, lookUps);

        var twin = Cloris.Aion2Flow.Tests.SceneRuntime.DigitalTwinBuilderTests.Build();
        viewModel.ShowDigitalTwin(twin, null, canLookUp: true);

        Assert.True(viewModel.IsTwinSelected);
        Assert.True(viewModel.HasTwin);
        Assert.Contains("Healy", viewModel.TwinSheet!.Header);
        Assert.Equal(twin.Totals.Length, viewModel.TwinSheet!.Stats.Length);
        Assert.Equal("Attack", viewModel.TwinSheet!.Stats[0].Label);
        Assert.Contains("Gear", viewModel.TwinSheet!.Stats[0].Detail);
        Assert.Equal(2, viewModel.TwinSheet!.Gear.Length);
        Assert.Contains("Attack 309–398 +146", viewModel.TwinSheet!.Gear[0].Detail);
        Assert.Equal("Radiant Recovery", viewModel.TwinSheet!.Skills[0].Rows[1].Label);
        // "10 (2 from gear)", in any language.
        Assert.Matches(@"^10 \(\D*2\D*\)$", viewModel.TwinSheet!.Skills[0].Rows[1].Value);
        Assert.Equal(2, viewModel.TwinSheet!.Boards.Length);
        Assert.Single(viewModel.TwinSheet!.Titles);

        // A skill has its icon, and its hover text has the numbers at the twin's own level of it.
        var retribution = viewModel.TwinSheet!.Skills[0].Rows[0];
        Assert.Equal("ICON_CL_SKILL_001.webp", retribution.IconAssetName);
        Assert.Equal("Earth's Retribution", retribution.Tip!.Name);
        Assert.False(string.IsNullOrEmpty(retribution.Tip.Effect));
        Assert.Contains("12", retribution.Tip.EffectNote);
        Assert.Contains("Healy", retribution.Tip.EffectNote);
        Assert.All(viewModel.TwinSheet!.Stats, static stat => Assert.Equal((null, null), (stat.IconAssetName, stat.Tip)));
    }

    // Hovering a skill in the details shows what it does: the player's own (outgoing) with the numbers at their level of it
    // when their twin tells it, and the specializations their code names; the incoming ones (whose casters vary) with the
    // levels' range. A row works its text out when first shown, and anew when the way to describe it changes.
    [Fact]
    public void Skills_In_The_Details_Show_What_They_Do_At_The_Player_s_Level()
    {
        var (localization, _) = ViewTestServices.Get();
        var viewModel = new CombatantDetailsFlyoutViewModel(localization, new UiFrameBatchService())
        {
            SelectedCombatantId = 5,
            SkillLevels = static (casterId, skillCode) => casterId == 5 && skillCode / 10_000 == 1709 ? (17, "Healy") : null,
        };

        var own = viewModel.OutgoingHealing.DescribeSkill!(17090350)!;
        Assert.False(string.IsNullOrEmpty(own.Effect));
        Assert.Contains("17", own.EffectNote);
        Assert.Contains("Healy", own.EffectNote);
        Assert.False(string.IsNullOrEmpty(own.Specializations));
        var incoming = viewModel.IncomingHealing.DescribeSkill!(17090350)!;
        Assert.DoesNotContain("Healy", incoming.EffectNote);
        Assert.NotEqual(own.Effect, incoming.Effect);

        var section = viewModel.OutgoingHealing;
        section.ReplaceRows([new SkillDetailRowData { BaseKey = new SkillBaseKey(new CombatEventKey(17090350, default, default)), SkillCode = 17090350, DisplayName = "x" }]);
        Assert.Equal(own.Effect, section.Rows[0].Tip!.Effect);
        viewModel.SkillLevels = null;
        viewModel.RefreshSkillTips();
        Assert.Equal(incoming.Effect, section.Rows[0].Tip!.Effect);
    }

    // Specializations from the fight: a stigma's number as "1–n" with every effect up to it, an active skill's picks with
    // theirs, other picks seen in brackets, "none" for a skill used without any.
    [Fact]
    public void Twin_Tab_Shows_The_Specializations_Seen()
    {
        var language = new LanguageService();
        using var localization = new LocalizationService(language);
        var viewModel = new CombatantDetailsFlyoutViewModel(localization, new UiFrameBatchService()) { IsTwinSelected = true };

        viewModel.ShowSeenSpecializations(
        [
            new(17070000, [3, 4], 77, []),
            new(17410000, [3], 5, []),
            new(12240000, [3, 5], 116, [[1, 4, 5]]),
            new(17010000, [], 33, [])
        ]);

        Assert.True(viewModel.HasTwinSpecializations);
        var rows = viewModel.TwinSpecializations;
        Assert.Equal("3 + 4", rows[0].Value);
        Assert.Equal("3: Has a 20% chance to inflict Knockdown on the target for 3s · 4: +10% PvE Damage Tolerance reduction and +5% PvP Damage Tolerance reduction", rows[0].Detail);
        Assert.Equal("1–3", rows[1].Value);
        Assert.Equal(3, rows[1].Detail!.Split(" · ").Length);
        Assert.StartsWith("3 + 5 (", rows[2].Value);
        Assert.Contains("1 + 4 + 5", rows[2].Value);
        Assert.Equal(localization["Twin_SpecNone"], rows[3].Value);
        Assert.False(rows[3].HasDetail);

        viewModel.ShowSeenSpecializations([]);
        Assert.False(viewModel.HasTwinSpecializations);
    }

    // The levels the game sent in what the details cover go onto the twin's skills, whether they come before the twin or
    // after it. The same again (the live tab sends them every 2 s) leaves the cards as they are within the minute; a fight
    // ending later is a new note. Off, the website's levels; on, the seen ones again; none, the website's.
    [Fact]
    public void Twin_Tab_Shows_The_Skill_Levels_Seen()
    {
        using var localization = new LocalizationService(new LanguageService());
        var twin = Cloris.Aion2Flow.Tests.SceneRuntime.DigitalTwinBuilderTests.Build();
        var at = new DateTimeOffset(2026, 11, 18, 20, 40, 0, TimeSpan.Zero);
        var seen = new Cloris.Aion2Flow.SceneRuntime.Twins.SeenSkillLevels(at, new Dictionary<int, int> { [17120000] = 14 });
        // Radiant Recovery: 10 (2 from gear) on the website.
        static DigitalTwinRowViewModel Recovery(CombatantDetailsFlyoutViewModel details) => details.TwinSheet!.Skills[0].Rows[1];

        var levelsFirst = new CombatantDetailsFlyoutViewModel(localization, new UiFrameBatchService()) { IsTwinSelected = true };
        levelsFirst.ShowSeenLevels(seen);
        levelsFirst.ShowDigitalTwin(twin, null, canLookUp: true);
        var viewModel = new CombatantDetailsFlyoutViewModel(localization, new UiFrameBatchService()) { IsTwinSelected = true };
        viewModel.ShowDigitalTwin(twin, null, canLookUp: true);
        viewModel.ShowSeenLevels(seen);
        Assert.Equal(("14", true), (Recovery(levelsFirst).Value, Recovery(levelsFirst).IsSeen));
        Assert.Equal(("14", true), (Recovery(viewModel).Value, Recovery(viewModel).IsSeen));
        Assert.False(viewModel.HasTwinSeenLevels);

        var sheet = viewModel.TwinSheet;
        viewModel.ShowSeenLevels(seen with { At = at.AddSeconds(20), Levels = new Dictionary<int, int> { [17120000] = 14 } });
        Assert.Same(sheet, viewModel.TwinSheet);
        viewModel.ShowSeenLevels(seen with { At = at.AddMinutes(5) });
        Assert.NotSame(sheet, viewModel.TwinSheet);
        Assert.EndsWith(string.Format(System.Globalization.CultureInfo.CurrentCulture, localization["Twin_SeenSummary"], at.AddMinutes(5).ToLocalTime()), viewModel.TwinSheet!.Summary);

        viewModel.UseSeenSkillLevels = false;
        Assert.Matches(@"^10 \(\D*2\D*\)$", Recovery(viewModel).Value);
        Assert.False(Recovery(viewModel).IsSeen);
        viewModel.UseSeenSkillLevels = true;
        Assert.Equal(("14", true), (Recovery(viewModel).Value, Recovery(viewModel).IsSeen));

        viewModel.ShowSeenLevels(null);
        Assert.Matches(@"^10 \(\D*2\D*\)$", Recovery(viewModel).Value);
        Assert.False(Recovery(viewModel).IsSeen);
    }

    // Without a twin, the levels seen are a card of their own: a line per skill by its id with its name, the level (seen,
    // in italics) and on hover the numbers at it, naming the player and the fight. Off, the card goes; cleared, too.
    [Fact]
    public void Without_A_Twin_The_Skill_Levels_Seen_Have_A_Card_Of_Their_Own()
    {
        var language = new LanguageService();
        using var localization = new LocalizationService(language);
        using var resources = new GameResourceService(language);
        var identities = new Cloris.Aion2Flow.SceneRuntime.Identity.SceneIdentityScopeBuilder();
        identities.AddPcMetadata(new Cloris.Aion2Flow.SceneRuntime.Identity.PcMetadata(5, "Healy"));
        var viewModel = new CombatantDetailsFlyoutViewModel(localization, new UiFrameBatchService())
        {
            IsTwinSelected = true,
            SelectedCombatantId = 5,
            DisplayContext = new SceneDisplayContext(identities.ToScope(), null, null, resources, "Unknown"),
        };
        var at = new DateTimeOffset(2026, 11, 18, 20, 40, 0, TimeSpan.Zero);
        viewModel.ShowDigitalTwin(null, "Not looked up yet.", canLookUp: true);

        viewModel.ShowSeenLevels(new Cloris.Aion2Flow.SceneRuntime.Twins.SeenSkillLevels(at, new Dictionary<int, int> { [17730000] = 16, [17090000] = 13 }));

        Assert.True(viewModel.HasTwinSeenLevels);
        Assert.Equal([(resources.ResolveSkillName(17090000), "13", true), (resources.ResolveSkillName(17730000), "16", true)],
            viewModel.TwinSeenLevels.Select(static row => (row.Label, row.Value, row.IsSeen)));
        Assert.NotEqual("17090000", viewModel.TwinSeenLevels[0].Label);
        Assert.Equal(string.Format(System.Globalization.CultureInfo.CurrentCulture, localization["Twin_SeenLevelTip"], 13, "Healy", at.ToLocalTime()),
            viewModel.TwinSeenLevels[0].Tip!.EffectNote);

        viewModel.UseSeenSkillLevels = false;
        Assert.Equal((false, 0), (viewModel.HasTwinSeenLevels, viewModel.TwinSeenLevels.Count));
        viewModel.UseSeenSkillLevels = true;
        Assert.Equal(2, viewModel.TwinSeenLevels.Count);
        viewModel.Clear();
        Assert.Equal((false, 0), (viewModel.HasTwinSeenLevels, viewModel.TwinSeenLevels.Count));
    }

    // A stigma the fight gave only a range for: without a twin on the levels' card beside the levels, by its id, a level
    // the fight sent winning over a range, its hover text naming the fight and the range; with a twin on its card (see
    // DigitalTwinSheet.SkillRow). The same ranges again leave the card as it is; changed ones are shown (10–14: the
    // website's 12 inside it). Off, the website's level.
    [Fact]
    public void Twin_Tab_Shows_The_Stigma_Ranges_Seen()
    {
        var language = new LanguageService();
        using var localization = new LocalizationService(language);
        using var resources = new GameResourceService(language);
        var culture = System.Globalization.CultureInfo.CurrentCulture;
        var identities = new Cloris.Aion2Flow.SceneRuntime.Identity.SceneIdentityScopeBuilder();
        identities.AddPcMetadata(new Cloris.Aion2Flow.SceneRuntime.Identity.PcMetadata(5, "Healy"));
        var viewModel = new CombatantDetailsFlyoutViewModel(localization, new UiFrameBatchService())
        {
            IsTwinSelected = true,
            SelectedCombatantId = 5,
            DisplayContext = new SceneDisplayContext(identities.ToScope(), null, null, resources, "Unknown"),
        };
        var at = new DateTimeOffset(2026, 11, 18, 20, 40, 0, TimeSpan.Zero);
        var seen = new Cloris.Aion2Flow.SceneRuntime.Twins.SeenSkillLevels(at, new Dictionary<int, int> { [17090000] = 13, [17410000] = 16 })
        {
            Ranges = new Dictionary<int, Cloris.Aion2Flow.SceneRuntime.Twins.SeenLevelRange> { [17160000] = new(15, 19), [17410000] = new(20, null) },
        };
        viewModel.ShowDigitalTwin(null, "Not looked up yet.", canLookUp: true);

        viewModel.ShowSeenLevels(seen);

        Assert.Equal([(resources.ResolveSkillName(17090000), "13", true), (resources.ResolveSkillName(17160000), "15–19", true), (resources.ResolveSkillName(17410000), "16", true)],
            viewModel.TwinSeenLevels.Select(static row => (row.Label, row.Value, row.IsSeen)));
        Assert.Equal(string.Format(culture, localization["GroupFrame_EffectLevels"], SkillEffects.Get(17160000)!.MaxLevel) + Environment.NewLine +
            string.Format(culture, localization["Twin_SeenRangeTip"], "15–19", at.ToLocalTime()), viewModel.TwinSeenLevels[1].Tip!.EffectNote);

        // Benevolence at 12 on the website: outside the range.
        var twin = Cloris.Aion2Flow.Tests.SceneRuntime.DigitalTwinBuilderTests.Build() with
        {
            Skills = [new Cloris.Aion2Flow.SceneRuntime.Twins.TwinSkill(17160000, "Benevolence", 12, "Dp", true)],
        };
        DigitalTwinRowViewModel Benevolence() => viewModel.TwinSheet!.Skills[0].Rows[0];
        viewModel.ShowDigitalTwin(twin, null, canLookUp: true);
        Assert.Equal(("15–19", true, false), (Benevolence().Value, Benevolence().IsSeen, viewModel.HasTwinSeenLevels));

        var sheet = viewModel.TwinSheet;
        viewModel.ShowSeenLevels(seen with { Ranges = new Dictionary<int, Cloris.Aion2Flow.SceneRuntime.Twins.SeenLevelRange>(seen.Ranges) });
        Assert.Same(sheet, viewModel.TwinSheet);
        viewModel.ShowSeenLevels(seen with { Ranges = new Dictionary<int, Cloris.Aion2Flow.SceneRuntime.Twins.SeenLevelRange> { [17160000] = new(10, 14), [17410000] = new(20, null) } });
        Assert.Equal(("12", string.Format(culture, localization["Twin_SeenRange"], "10–14"), true), (Benevolence().Value, Benevolence().Detail, Benevolence().IsSeen));

        viewModel.UseSeenSkillLevels = false;
        Assert.Equal(("12", false), (Benevolence().Value, Benevolence().IsSeen));
    }
}
