using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.SceneRuntime.Model;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Audio;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace Cloris.Aion2Flow.Tests.Services;

public sealed class SettingsServiceTests
{
    // settings.json held by another process (OneDrive, a virus scanner) right when the last change was saved: the shutdown
    // saves it again once that's over.
    [Fact]
    public void Shutdown_Saves_A_Change_That_Met_A_Held_Settings_File()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "settings.json");
            var settings = new SettingsService(path);
            settings.Update(static s => s.MaxVisibleCombatantRows = 7);
            // Open without FileShare.Delete: nothing can replace the file meanwhile.
            using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                settings.Update(static s => s.MaxVisibleCombatantRows = 9);
            Assert.Equal(7, new SettingsService(path).Current.MaxVisibleCombatantRows);

            using var provider = new ServiceCollection().AddSingleton(settings).AddSingleton<UiScaleService>().BuildServiceProvider();
            Program.DisposeUiThreadServices(provider);

            Assert.Equal(9, new SettingsService(path).Current.MaxVisibleCombatantRows);
            Assert.False(File.Exists(path + ".tmp"));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    // A save that met a held settings.json is tried again 10 s, 1 min and 5 min after it failed (the user's wish, 10 Dec
    // 2026: the timer set for 10 s, then 50 s and 4 min more), each time with the newest settings: a change whose save
    // fails meanwhile sets no timer of its own, and once the file is free the third retry saves the last change.
    [Fact]
    public void A_Failed_Save_Is_Tried_Again_10_Seconds_1_Minute_And_5_Minutes_After()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "settings.json");
            var clock = new TimerClock();
            var settings = new SettingsService(path, clock);
            settings.Update(static s => s.MaxVisibleCombatantRows = 7);
            Assert.Null(clock.Due);

            // Held without sharing: nothing can replace it meanwhile.
            using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                settings.Update(static s => s.MaxVisibleCombatantRows = 8);
                Assert.Equal(TimeSpan.FromSeconds(10), clock.Due);
                settings.Update(static s => s.MaxVisibleCombatantRows = 9);
                clock.Fire();
                clock.Fire();
            }

            Assert.Equal(7, new SettingsService(path).Current.MaxVisibleCombatantRows);
            clock.Fire();
            Assert.Equal((9, (TimeSpan?)null), (new SettingsService(path).Current.MaxVisibleCombatantRows, clock.Due));
            Assert.Equal([TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(50), TimeSpan.FromMinutes(4)], clock.Set);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    // After the third retry fails nothing more is tried until a change's save fails again, which starts them over; a
    // change saved meanwhile ends them.
    [Fact]
    public void After_The_Third_Failed_Retry_A_Change_Starts_Them_Over_And_A_Save_That_Works_Ends_Them()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "settings.json");
            var clock = new TimerClock();
            var settings = new SettingsService(path, clock);
            settings.Update(static s => s.MaxVisibleCombatantRows = 7);

            using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                settings.Update(static s => s.MaxVisibleCombatantRows = 8);
                clock.Fire();
                clock.Fire();
                clock.Fire();
                Assert.Null(clock.Due);
                settings.Update(static s => s.MaxVisibleCombatantRows = 9);
                Assert.Equal(TimeSpan.FromSeconds(10), clock.Due);
            }

            settings.Update(static s => s.MaxVisibleCombatantRows = 10);
            Assert.Equal((10, (TimeSpan?)null), (new SettingsService(path).Current.MaxVisibleCombatantRows, clock.Due));
            Assert.Equal([TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(50), TimeSpan.FromMinutes(4), TimeSpan.FromSeconds(10), null], clock.Set);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    // "Use last battle's skill levels" is on at first, also in a settings file from before it; turned off, it stays off
    // through the other saves (each copies the settings first) and the next start.
    [Fact]
    public void Use_Seen_Skill_Levels_Is_On_At_First_And_Kept()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "settings.json");
            Assert.True(new SettingsService(path).Current.UseSeenSkillLevels);
            File.WriteAllText(path, """{"UpdateMyselfOnStart":true}""");
            Assert.True(new SettingsService(path).Current.UseSeenSkillLevels);

            var settings = new SettingsService(path);
            settings.Update(static s => s.UseSeenSkillLevels = false);
            settings.Update(static s => s.MaxVisibleCombatantRows = 7);

            Assert.Equal((false, 7), (new SettingsService(path).Current.UseSeenSkillLevels, new SettingsService(path).Current.MaxVisibleCombatantRows));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    // A workflow saved before build 118 has no NotInPvpAreas: it reads as on, as a new one is; turned off, it stays off
    // through the other saves (each copies the workflows) and the next start.
    [Fact]
    public void A_Workflow_Saved_Before_Stays_Out_Of_PvP_Areas()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "settings.json");
            File.WriteAllText(path, """{"Workflows":[{"Trigger":"BossFightStarted","SceneId":1}]}""");
            Assert.True(Assert.Single(new SettingsService(path).Current.Workflows).NotInPvpAreas);

            var settings = new SettingsService(path);
            settings.Update(static s => s.Workflows[0].NotInPvpAreas = false);
            settings.Update(static s => s.MaxVisibleCombatantRows = 7);
            var workflow = Assert.Single(new SettingsService(path).Current.Workflows);
            Assert.Equal((WorkflowTrigger.BossFightStarted, 1, false), (workflow.Trigger, workflow.SceneId, workflow.NotInPvpAreas));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    // The PvP areas' workflows (build 123) and the battle royale map's (build 163) are kept by their triggers' names, as the
    // others are: read from the file and written back the same.
    [Fact]
    public void PvP_Area_Workflows_Are_Kept_By_Name()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "settings.json");
            string[] names = ["EnteredPvpArea", "LeftPvpArea", "EnteredBattleRoyale", "LeftBattleRoyale"];
            File.WriteAllText(path, $$"""{"Workflows":[{{string.Join(',', names.Select(static name => $$"""{"Trigger":"{{name}}","SceneId":1}"""))}}]}""");
            new SettingsService(path).Update(static s => s.MaxVisibleCombatantRows = 7);

            var json = File.ReadAllText(path);
            Assert.All(names, name => Assert.Contains($"\"{name}\"", json));
            Assert.Equal([WorkflowTrigger.EnteredPvpArea, WorkflowTrigger.LeftPvpArea, WorkflowTrigger.EnteredBattleRoyale, WorkflowTrigger.LeftBattleRoyale],
                new SettingsService(path).Current.Workflows.Select(static workflow => workflow.Trigger));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    // Smooth position updates (build 115) is on at first, also in a settings file from before it; turned off, it stays off
    // through the other saves (each copies the settings first) and the next start.
    [Fact]
    public void Smooth_Position_Updates_Is_On_At_First_And_Kept()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "settings.json");
            Assert.True(new SettingsService(path).Current.SmoothPositionUpdates);
            File.WriteAllText(path, """{"MaxVisibleCombatantRows":7}""");
            Assert.True(new SettingsService(path).Current.SmoothPositionUpdates);

            var settings = new SettingsService(path);
            settings.Update(static s => s.SmoothPositionUpdates = false);
            settings.Update(static s => s.MaxVisibleCombatantRows = 8);
            Assert.False(new SettingsService(path).Current.SmoothPositionUpdates);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    // Smooth player movement (build 116) is on at first, also in a settings file from before it; turned off, it stays off
    // through the other saves (each copies the settings first) and the next start.
    [Fact]
    public void Smooth_Player_Movement_Is_On_At_First_And_Kept()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "settings.json");
            Assert.True(new SettingsService(path).Current.SmoothPlayerMovement);
            File.WriteAllText(path, """{"MaxVisibleCombatantRows":7}""");
            Assert.True(new SettingsService(path).Current.SmoothPlayerMovement);

            var settings = new SettingsService(path);
            settings.Update(static s => s.SmoothPlayerMovement = false);
            settings.Update(static s => s.MaxVisibleCombatantRows = 8);
            Assert.False(new SettingsService(path).Current.SmoothPlayerMovement);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    // The meter's deaths (build 119): beside the name shown and the column hidden at first, also in a settings file from
    // before them; switched they stay through the other saves (each copies the settings first) and the next start.
    [Fact]
    public void Deaths_Beside_The_Name_Are_Shown_And_The_Deaths_Column_Hidden_At_First_And_Both_Kept()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "settings.json");
            Assert.Equal((true, false), (new SettingsService(path).Current.MeterShowDeaths, new SettingsService(path).Current.ShowDeathsColumn));
            File.WriteAllText(path, """{"MaxVisibleCombatantRows":7}""");
            Assert.Equal((true, false), (new SettingsService(path).Current.MeterShowDeaths, new SettingsService(path).Current.ShowDeathsColumn));

            var settings = new SettingsService(path);
            settings.Update(static s => (s.MeterShowDeaths, s.ShowDeathsColumn, s.CombatantSortMetric) = (false, true, CombatantSortMetric.Deaths));
            settings.Update(static s => s.MaxVisibleCombatantRows = 8);
            var loaded = new SettingsService(path).Current;
            Assert.Equal((false, true, CombatantSortMetric.Deaths), (loaded.MeterShowDeaths, loaded.ShowDeathsColumn, loaded.CombatantSortMetric));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    // The pace line (build 151) is shown at first, also in a settings file from before it; hidden, it stays hidden through the
    // other saves (each copies the settings first) and the next start.
    [Fact]
    public void The_Pace_Line_Is_Shown_At_First_And_Kept()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "settings.json");
            File.WriteAllText(path, """{"MaxVisibleCombatantRows":7}""");
            Assert.True(new SettingsService(path).Current.ShowPaceLine);

            var settings = new SettingsService(path);
            settings.Update(static s => s.ShowPaceLine = false);
            settings.Update(static s => s.MaxVisibleCombatantRows = 8);
            Assert.False(new SettingsService(path).Current.ShowPaceLine);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    // The meter's Dungeon overview (build 135) is shown at first, also in a settings file from before it; hidden, it stays
    // hidden through the other saves (each copies the settings first) and the next start, by its own name.
    [Fact]
    public void The_Dungeon_Overview_Is_Shown_At_First_And_Kept()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "settings.json");
            Assert.True(new SettingsService(path).Current.MeterShowsDungeonOverview);
            File.WriteAllText(path, """{"MaxVisibleCombatantRows":7}""");
            Assert.True(new SettingsService(path).Current.MeterShowsDungeonOverview);

            var settings = new SettingsService(path);
            settings.Update(static s => s.MeterShowsDungeonOverview = false);
            settings.Update(static s => s.MaxVisibleCombatantRows = 8);
            Assert.Contains("\"MeterShowsDungeonOverview\": false", File.ReadAllText(path));
            Assert.False(new SettingsService(path).Current.MeterShowsDungeonOverview);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    // The meter's Boss fight list (build 136) likewise, also in a settings file of build 135 with its Dungeon overview hidden
    // (which then hid the list too): the list shows there until it's hidden itself.
    [Fact]
    public void The_Boss_Fight_List_Is_Shown_At_First_And_Kept()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "settings.json");
            Assert.True(new SettingsService(path).Current.MeterShowsBossFightList);
            File.WriteAllText(path, """{"MeterShowsDungeonOverview":false}""");
            Assert.True(new SettingsService(path).Current.MeterShowsBossFightList);

            var settings = new SettingsService(path);
            settings.Update(static s => s.MeterShowsBossFightList = false);
            settings.Update(static s => s.MaxVisibleCombatantRows = 8);
            Assert.Contains("\"MeterShowsBossFightList\": false", File.ReadAllText(path));
            var loaded = new SettingsService(path).Current;
            Assert.Equal((false, false), (loaded.MeterShowsBossFightList, loaded.MeterShowsDungeonOverview));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    // The meter's parties (build 124): Party numbers, Group rows by party and Add party sum rows are off at first, also in a
    // settings file from before them; turned on they stay through the other saves (each copies the settings first) and the
    // next start, each by its own name.
    [Fact]
    public void The_Party_Settings_Are_Off_At_First_And_Kept()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "settings.json");
            var fresh = new SettingsService(path).Current;
            Assert.Equal((false, false, false), (fresh.MeterShowPartyNumbers, fresh.MeterGroupByParty, fresh.ShowPartySumRows));
            File.WriteAllText(path, """{"MaxVisibleCombatantRows":7}""");
            var older = new SettingsService(path).Current;
            Assert.Equal((false, false, false), (older.MeterShowPartyNumbers, older.MeterGroupByParty, older.ShowPartySumRows));

            var settings = new SettingsService(path);
            settings.Update(static s => (s.MeterShowPartyNumbers, s.MeterGroupByParty, s.ShowPartySumRows) = (true, true, true));
            settings.Update(static s => s.MaxVisibleCombatantRows = 8);
            var loaded = new SettingsService(path).Current;
            Assert.Equal((true, true, true), (loaded.MeterShowPartyNumbers, loaded.MeterGroupByParty, loaded.ShowPartySumRows));
            var json = File.ReadAllText(path);
            Assert.Contains("\"MeterShowPartyNumbers\": true", json);
            Assert.Contains("\"MeterGroupByParty\": true", json);
            Assert.Contains("\"ShowPartySumRows\": true", json);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    // The meter's Add overview sum row (build 140) is off at first, on a new install too and in a settings file from before
    // it; turned on, it stays on through the other saves (each copies the settings first) and the next start, by its own
    // name.
    [Fact]
    public void The_Overview_Sum_Row_Is_Off_At_First_And_Kept()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "settings.json");
            Assert.False(new SettingsService(path).Current.ShowOverviewSumRow || new SettingsService(path, newInstall: true).Current.ShowOverviewSumRow);
            File.WriteAllText(path, """{"MaxVisibleCombatantRows":7}""");
            Assert.False(new SettingsService(path).Current.ShowOverviewSumRow);

            var settings = new SettingsService(path);
            settings.Update(static s => s.ShowOverviewSumRow = true);
            settings.Update(static s => s.MaxVisibleCombatantRows = 8);
            Assert.Contains("\"ShowOverviewSumRow\": true", File.ReadAllText(path));
            Assert.True(new SettingsService(path).Current.ShowOverviewSumRow);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    // The Time alive column (build 120) and DPS alive (build 130) are hidden at first, also in a settings file from before
    // them; shown, and the meter sorted by one (kept by its name), they stay through the other saves and the next start.
    [Fact]
    public void The_Time_Alive_Column_Is_Hidden_At_First_And_Kept()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "settings.json");
            Assert.False(new SettingsService(path).Current.ShowTimeAliveColumn || new SettingsService(path).Current.ShowDamagePerSecondAliveColumn);
            File.WriteAllText(path, """{"MaxVisibleCombatantRows":7}""");
            Assert.False(new SettingsService(path).Current.ShowTimeAliveColumn || new SettingsService(path).Current.ShowDamagePerSecondAliveColumn);

            var settings = new SettingsService(path);
            settings.Update(static s => (s.ShowTimeAliveColumn, s.ShowDamagePerSecondAliveColumn, s.CombatantSortMetric) = (true, true, CombatantSortMetric.DamagePerSecondAlive));
            settings.Update(static s => s.MaxVisibleCombatantRows = 8);
            var loaded = new SettingsService(path).Current;
            Assert.Equal((true, true, CombatantSortMetric.DamagePerSecondAlive), (loaded.ShowTimeAliveColumn, loaded.ShowDamagePerSecondAliveColumn, loaded.CombatantSortMetric));
            Assert.Contains("\"CombatantSortMetric\": \"DamagePerSecondAlive\"", File.ReadAllText(path));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    // The combat power and gear score columns (the user's wish, 16 Dec 2026) are hidden at first, also in a settings file
    // from before them; shown, and the meter sorted by one (kept by its name), they stay through the other saves and the
    // next start.
    [Fact]
    public void The_Combat_Power_And_Gear_Score_Columns_Are_Hidden_At_First_And_Kept()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "settings.json");
            Assert.False(new SettingsService(path).Current is { ShowCombatPowerColumn: true } or { ShowGearScoreColumn: true });
            File.WriteAllText(path, """{"MaxVisibleCombatantRows":7}""");
            Assert.False(new SettingsService(path).Current is { ShowCombatPowerColumn: true } or { ShowGearScoreColumn: true });

            var settings = new SettingsService(path);
            settings.Update(static s => (s.ShowCombatPowerColumn, s.ShowGearScoreColumn, s.CombatantSortMetric) = (true, true, CombatantSortMetric.GearScore));
            settings.Update(static s => s.MaxVisibleCombatantRows = 8);
            var loaded = new SettingsService(path).Current;
            Assert.Equal((true, true, CombatantSortMetric.GearScore), (loaded.ShowCombatPowerColumn, loaded.ShowGearScoreColumn, loaded.CombatantSortMetric));
            Assert.Contains("\"CombatantSortMetric\": \"GearScore\"", File.ReadAllText(path));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    // The meter's column order (build 131): as the columns come at first, also in a settings file from before it. A column
    // dropped onto another takes its place (after it dragged to the right, before it to the left), and the order stays by
    // name through the other saves and the next start; saved names this version doesn't know are skipped, the columns the
    // names miss go last.
    [Fact]
    public void The_Column_Order_Is_As_They_Come_At_First_And_Kept_By_Name()
    {
        var all = Enum.GetValues<CombatantSortMetric>();
        Assert.Equal(all, SettingsFlyoutViewModel.ColumnOrder([]));
        var moved = SettingsFlyoutViewModel.MovedColumn(all, CombatantSortMetric.DamagePerSecond, CombatantSortMetric.HealingPerSecond);
        Assert.Equal([CombatantSortMetric.TotalDamage, CombatantSortMetric.HealingPerSecond, CombatantSortMetric.DamagePerSecond], moved[..3]);
        Assert.Equal(all[3..], moved[3..]);
        Assert.Equal(all, SettingsFlyoutViewModel.MovedColumn(moved, CombatantSortMetric.DamagePerSecond, CombatantSortMetric.TotalDamage));
        Assert.Equal([CombatantSortMetric.Kills, CombatantSortMetric.DamagePerSecond, .. all.Where(static column => column is not (CombatantSortMetric.Kills or CombatantSortMetric.DamagePerSecond))],
            SettingsFlyoutViewModel.ColumnOrder(["Kills", "Nonsense", "99", "Kills", "DamagePerSecond"]));

        var directory = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "settings.json");
            Assert.Empty(new SettingsService(path).Current.MeterColumnOrder);
            File.WriteAllText(path, """{"MaxVisibleCombatantRows":7}""");
            Assert.Empty(new SettingsService(path).Current.MeterColumnOrder);

            var settings = new SettingsService(path);
            settings.Update(s => s.MeterColumnOrder = [.. moved.Select(static column => column.ToString())]);
            settings.Update(static s => s.MaxVisibleCombatantRows = 8);
            Assert.Equal(moved, SettingsFlyoutViewModel.ColumnOrder(new SettingsService(path).Current.MeterColumnOrder));
            Assert.Contains("\"HealingPerSecond\"", File.ReadAllText(path));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    // The bottom bar's own columns (build 142) and its starred ones (build 145): never picked at first (null, not even
    // written), also in a settings file from before them; picked, each list stays by name through the other saves (each
    // copies the settings first) and the next start, none picked too (empty, not null). Names this version doesn't know are
    // skipped, each column once, the starred list keeping Taken, UHS and Rec. alone; a list of builds 142-144 without a
    // starred one gives that its UHS and Rec.
    [Fact]
    public void The_Bottom_Bars_Columns_Are_Unpicked_At_First_And_Kept_By_Name()
    {
        Assert.Null(SettingsFlyoutViewModel.FooterColumnsOf(null));
        Assert.Empty(SettingsFlyoutViewModel.FooterColumnsOf([])!);
        Assert.Equal([CombatantSortMetric.Kills, CombatantSortMetric.UnhealedHealth], SettingsFlyoutViewModel.FooterColumnsOf(["Kills", "Nonsense", "99", "Kills", "UnhealedHealth"]));
        var (own, party) = SettingsFlyoutViewModel.FooterColumnsOf(null, null);
        Assert.True(own is null && party is null);
        (own, party) = SettingsFlyoutViewModel.FooterColumnsOf(["UnhealedHealth"], ["RecoveryTime", "Kills", "Nonsense", "DamageTaken", "RecoveryTime"]);
        Assert.Equal([CombatantSortMetric.UnhealedHealth], own);
        Assert.Equal([CombatantSortMetric.RecoveryTime, CombatantSortMetric.DamageTaken], party);
        (own, party) = SettingsFlyoutViewModel.FooterColumnsOf(["TotalDamage", "UnhealedHealth", "RecoveryTime"], null);
        Assert.Equal([CombatantSortMetric.TotalDamage], own);
        Assert.Equal([CombatantSortMetric.UnhealedHealth, CombatantSortMetric.RecoveryTime], party);

        var directory = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "settings.json");
            Assert.Null(new SettingsService(path).Current.MeterFooterColumns);
            Assert.Null(new SettingsService(path).Current.MeterFooterPartyColumns);
            File.WriteAllText(path, """{"MaxVisibleCombatantRows":7}""");
            var settings = new SettingsService(path);
            Assert.Null(settings.Current.MeterFooterColumns);
            Assert.Null(settings.Current.MeterFooterPartyColumns);
            settings.Update(static s => s.MaxVisibleCombatantRows = 8);
            Assert.DoesNotContain("MeterFooter", File.ReadAllText(path));

            settings.Update(static s =>
            {
                s.MeterFooterColumns = ["Kills", "UnhealedHealth"];
                s.MeterFooterPartyColumns = ["RecoveryTime"];
            });
            settings.Update(static s => s.MaxVisibleCombatantRows = 9);
            var picked = new SettingsService(path).Current;
            Assert.Equal(["Kills", "UnhealedHealth"], picked.MeterFooterColumns);
            Assert.Equal(["RecoveryTime"], picked.MeterFooterPartyColumns);

            settings.Update(static s =>
            {
                s.MeterFooterColumns = [];
                s.MeterFooterPartyColumns = [];
            });
            settings.Update(static s => s.MaxVisibleCombatantRows = 10);
            var none = new SettingsService(path).Current;
            Assert.NotNull(none.MeterFooterColumns);
            Assert.Empty(none.MeterFooterColumns);
            Assert.NotNull(none.MeterFooterPartyColumns);
            Assert.Empty(none.MeterFooterPartyColumns);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    // Use momentum (build 116) is off at first and the map frame rate 10 a second, also in a settings file from before them;
    // turned on and set to 45 they stay through the other saves (each copies the settings first) and the next start. The
    // frame rate is 10-60 only.
    [Fact]
    public void Use_Momentum_Is_Off_And_The_Map_Frame_Rate_10_At_First_And_Both_Are_Kept()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "settings.json");
            Assert.Equal((false, 10), (new SettingsService(path).Current.UseMomentum, new SettingsService(path).Current.MapFramesPerSecond));
            File.WriteAllText(path, """{"MaxVisibleCombatantRows":7}""");
            Assert.Equal((false, 10), (new SettingsService(path).Current.UseMomentum, new SettingsService(path).Current.MapFramesPerSecond));

            var settings = new SettingsService(path);
            settings.Update(static s =>
            {
                s.UseMomentum = true;
                s.MapFramesPerSecond = 45;
            });
            settings.Update(static s => s.MaxVisibleCombatantRows = 8);
            Assert.Equal((true, 45), (new SettingsService(path).Current.UseMomentum, new SettingsService(path).Current.MapFramesPerSecond));

            Assert.Equal((10, 60), (new AppSettings { MapFramesPerSecond = 5 }.MapFramesPerSecond, new AppSettings { MapFramesPerSecond = 90 }.MapFramesPerSecond));
            File.WriteAllText(path, """{"MapFramesPerSecond":0}""");
            Assert.Equal(10, new SettingsService(path).Current.MapFramesPerSecond);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    // The rotation explorer's place, body size, scale, opacity and its one "clickable without focus" go through the other
    // saves (each copies the settings first) and the next start.
    [Fact]
    public void Rotation_Explorer_Place_And_Size_Survive_Other_Saves()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "settings.json");
            var settings = new SettingsService(path);
            settings.Update(static s =>
            {
                s.RotationExplorerPosition = new System.Drawing.Point(120, 80);
                (s.RotationExplorerWidth, s.RotationExplorerHeight) = (1300, 700);
                (s.RotationExplorerScalePercent, s.RotationExplorerOpacityPercent) = (125, 60);
                s.RotationExplorerClickableAdded = true;
            });
            settings.Update(static s => s.MaxVisibleCombatantRows = 7);

            var kept = new SettingsService(path).Current;
            Assert.Equal(((System.Drawing.Point?)new System.Drawing.Point(120, 80), 1300, 700, 125, 60, true, 7), (kept.RotationExplorerPosition,
                kept.RotationExplorerWidth, kept.RotationExplorerHeight, kept.RotationExplorerScalePercent, kept.RotationExplorerOpacityPercent,
                kept.RotationExplorerClickableAdded, kept.MaxVisibleCombatantRows));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    // The player history's place and its one "clickable without focus" (on at first, like the twin library's), and the
    // player recap's switch and place (build 128), go through the other saves and the next start.
    [Fact]
    public void Player_History_And_Recap_Settings_Survive_Other_Saves()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "settings.json");
            var settings = new SettingsService(path);
            Assert.Contains("PlayerHistory", settings.Current.ClickableWithoutFocus);
            settings.Update(static s =>
            {
                (s.PlayerHistoryPosition, s.PlayerHistoryClickableAdded) = (new System.Drawing.Point(300, 40), true);
                (s.PlayerRecapEnabled, s.PlayerRecapPosition) = (true, new System.Drawing.Point(20, 500));
            });
            settings.Update(static s => s.MaxVisibleCombatantRows = 7);

            var kept = new SettingsService(path).Current;
            Assert.Equal(((System.Drawing.Point?)new System.Drawing.Point(300, 40), true, true, (System.Drawing.Point?)new System.Drawing.Point(20, 500), 7),
                (kept.PlayerHistoryPosition, kept.PlayerHistoryClickableAdded, kept.PlayerRecapEnabled, kept.PlayerRecapPosition, kept.MaxVisibleCombatantRows));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    // The player history's order (last played, the newest first) and the history's and the recap frame's size and opacity
    // (100 %) at first, also in a settings file from before them (the user's wishes, 16 Dec 2026); as set, through the other
    // saves (each copies the settings first) and the next start, the order kept by its column's name; size and opacity
    // within their bounds.
    [Fact]
    public void Player_History_Order_And_Both_Windows_Size_And_Opacity_Have_Their_Defaults_Survive_Other_Saves_And_Clamp()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "settings.json");
            static (PlayerHistorySort, bool, int, int, int, int) Look(AppSettings s) => (s.PlayerHistorySort, s.PlayerHistorySortReversed,
                s.PlayerHistoryScalePercent, s.PlayerHistoryOpacityPercent, s.PlayerRecapScalePercent, s.PlayerRecapOpacityPercent);
            File.WriteAllText(path, """{"MaxVisibleCombatantRows":7}""");
            Assert.Equal((PlayerHistorySort.LastPlayed, false, 100, 100, 100, 100), Look(new SettingsService(path).Current));

            var settings = new SettingsService(path);
            settings.Update(static s => (s.PlayerHistorySort, s.PlayerHistorySortReversed, s.PlayerHistoryScalePercent, s.PlayerHistoryOpacityPercent,
                s.PlayerRecapScalePercent, s.PlayerRecapOpacityPercent) = (PlayerHistorySort.Server, true, 125, 60, 150, 40));
            settings.Update(static s => s.MaxVisibleCombatantRows = 8);
            Assert.Equal((PlayerHistorySort.Server, true, 125, 60, 150, 40), Look(new SettingsService(path).Current));
            Assert.Contains("\"PlayerHistorySort\": \"Server\"", File.ReadAllText(path));

            settings.Update(static s => (s.PlayerHistoryScalePercent, s.PlayerHistoryOpacityPercent, s.PlayerRecapScalePercent, s.PlayerRecapOpacityPercent) =
                (49, 19, 49, 19));
            Assert.Equal((PlayerHistorySort.Server, true, 50, 20, 50, 20), Look(settings.Current));
            settings.Update(static s => (s.PlayerHistoryScalePercent, s.PlayerHistoryOpacityPercent, s.PlayerRecapScalePercent, s.PlayerRecapOpacityPercent) =
                (201, 101, 201, 101));
            Assert.Equal((PlayerHistorySort.Server, true, 200, 100, 200, 100), Look(settings.Current));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    // Whom the player recap lists besides your party (build 136): your force's players and the join requests, both shown at
    // first, also in a settings file from before them; hidden, each stays hidden through the other saves (each copies the
    // settings first) and the next start, by its own name.
    [Fact]
    public void The_Recaps_Force_And_Join_Requests_Are_Shown_At_First_And_Kept()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "settings.json");
            static (bool, bool) Shows(AppSettings s) => (s.PlayerRecapShowsForceMembers, s.PlayerRecapShowsJoinRequests);
            Assert.Equal((true, true), Shows(new SettingsService(path).Current));
            File.WriteAllText(path, """{"MaxVisibleCombatantRows":7}""");
            Assert.Equal((true, true), Shows(new SettingsService(path).Current));

            var settings = new SettingsService(path);
            settings.Update(static s => s.PlayerRecapShowsForceMembers = false);
            settings.Update(static s => s.MaxVisibleCombatantRows = 8);
            Assert.Contains("\"PlayerRecapShowsForceMembers\": false", File.ReadAllText(path));
            Assert.Equal((false, true), Shows(new SettingsService(path).Current));

            settings.Update(static s => (s.PlayerRecapShowsForceMembers, s.PlayerRecapShowsJoinRequests) = (true, false));
            settings.Update(static s => s.MaxVisibleCombatantRows = 9);
            Assert.Contains("\"PlayerRecapShowsJoinRequests\": false", File.ReadAllText(path));
            Assert.Equal((true, false), Shows(new SettingsService(path).Current));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    // The meter's height and width from its grip and its direction: automatic and downward at first, in a settings file
    // from before them too; as set, through the other saves (each copies the settings first) and the next start. 0
    // stays automatic; the width within 0-10,000 (in the meter's own units).
    [Fact]
    public void Meter_Size_And_Direction_Survive_Other_Saves()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "settings.json");
            static (int, int, bool) Meter(AppSettings s) => (s.MeterMaxHeight, s.MeterWidth, s.MeterGrowsUp);
            Assert.Equal((0, 0, false), Meter(new SettingsService(path).Current));
            File.WriteAllText(path, """{"MaxVisibleCombatantRows":7}""");
            Assert.Equal((0, 0, false), Meter(new SettingsService(path).Current));

            var settings = new SettingsService(path);
            settings.Update(static s => (s.MeterMaxHeight, s.MeterWidth, s.MeterGrowsUp) = (420, 520, true));
            settings.Update(static s => s.MaxVisibleCombatantRows = 8);
            var kept = new SettingsService(path).Current;
            Assert.Equal(((420, 520, true), 8), (Meter(kept), kept.MaxVisibleCombatantRows));

            settings.Update(static s => (s.MeterMaxHeight, s.MeterWidth) = (0, 0));
            Assert.Equal((0, 0, true), Meter(new SettingsService(path).Current));
            settings.Update(static s => (s.MeterMaxHeight, s.MeterWidth) = (-5, -5));
            Assert.Equal((0, 0), (settings.Current.MeterMaxHeight, settings.Current.MeterWidth));
            settings.Update(static s => s.MeterWidth = 10_001);
            Assert.Equal(10_000, new SettingsService(path).Current.MeterWidth);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    // The fight graphs' height from their grip, their direction and which corner their place is: automatic, downward and
    // the top left one at first, in a settings file from before them too; as set, through the other saves (each copies the
    // settings first) and the next start. 0 stays automatic.
    [Fact]
    public void Fight_Graphs_Height_Direction_And_Corner_Survive_Other_Saves()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "settings.json");
            static (int, bool, bool) Read(string file)
            {
                var current = new SettingsService(file).Current;
                return (current.FightGraphsHeight, current.FightGraphsGrowsUp, current.FightGraphsBottomCorner);
            }

            Assert.Equal((0, false, false), Read(path));
            File.WriteAllText(path, """{"MaxVisibleCombatantRows":7,"FightGraphsPosition":{"X":10,"Y":20}}""");
            Assert.Equal((0, false, false), Read(path));
            Assert.Equal(new System.Drawing.Point(10, 20), new SettingsService(path).Current.FightGraphsPosition);

            var settings = new SettingsService(path);
            settings.Update(static s => (s.FightGraphsHeight, s.FightGraphsGrowsUp, s.FightGraphsBottomCorner) = (480, true, true));
            settings.Update(static s => s.MaxVisibleCombatantRows = 8);
            Assert.Equal((480, true, true), Read(path));
            Assert.Equal(8, new SettingsService(path).Current.MaxVisibleCombatantRows);

            settings.Update(static s => s.FightGraphsHeight = 0);
            Assert.Equal(0, new SettingsService(path).Current.FightGraphsHeight);
            settings.Update(static s => s.FightGraphsHeight = -5);
            Assert.Equal(0, settings.Current.FightGraphsHeight);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    // The map frame: off, its body the small minimap's map area (350 × 233), 299 m across its width (200 m in dungeons, a
    // zoom of their own) and unstretched (100 % each way), the pets' creatures, the Hidden Cubes and Ludra's safe square shown
    // and at full opacity at first, also in a settings file from before it; as set, through the other saves (each copies the
    // settings first) and the next start; its size, zooms and stretch within their bounds.
    [Fact]
    public void Map_Frame_Settings_Survive_Other_Saves()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "settings.json");
            static (bool, System.Drawing.Point?, int, int, int, int, int, int, bool, bool, bool, int) Map(AppSettings s) =>
                (s.MapEnabled, s.MapPosition, s.MapWidth, s.MapHeight, s.MapMetersAcross, s.MapDungeonMetersAcross, s.MapStretchXPercent, s.MapStretchYPercent, s.MapShowPets,
                    s.MapShowCubes, s.MapShowSafeSquare, s.MapOpacityPercent);
            File.WriteAllText(path, """{"MaxVisibleCombatantRows":7}""");
            Assert.Equal((false, (System.Drawing.Point?)null, 350, 233, 299, 200, 100, 100, true, true, true, 100), Map(new SettingsService(path).Current));

            var settings = new SettingsService(path);
            settings.Update(static s =>
            {
                (s.MapEnabled, s.MapPosition, s.MapWidth, s.MapHeight) = (true, new System.Drawing.Point(120, 80), 582, 388);
                (s.MapMetersAcross, s.MapDungeonMetersAcross, s.MapStretchXPercent, s.MapStretchYPercent) = (450, 120, 104, 97);
                (s.MapShowPets, s.MapShowCubes, s.MapShowSafeSquare, s.MapOpacityPercent) = (false, false, false, 60);
            });
            settings.Update(static s => s.MaxVisibleCombatantRows = 8);
            Assert.Equal((true, (System.Drawing.Point?)new System.Drawing.Point(120, 80), 582, 388, 450, 120, 104, 97, false, false, false, 60), Map(new SettingsService(path).Current));

            settings.Update(static s => (s.MapWidth, s.MapHeight, s.MapMetersAcross, s.MapDungeonMetersAcross, s.MapStretchXPercent, s.MapStretchYPercent) = (10, 5_000, 20, 5_000, 10, 900));
            Assert.Equal((80, 2_000, 50, 1_500, 50, 150),
                (settings.Current.MapWidth, settings.Current.MapHeight, settings.Current.MapMetersAcross, settings.Current.MapDungeonMetersAcross, settings.Current.MapStretchXPercent,
                    settings.Current.MapStretchYPercent));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    // The map's marks: the cubes' diamonds and the arrows 12 px each, the pets' creatures' rings' line 2 px wide, the
    // players' ranks hidden and below their icons, your party and force and your legion's rings shown and those rings 2 px
    // wide at first, and 50 players shown, also in a settings file from before them; as set, through the other saves (each
    // copies the settings first) and the next start, the placement kept by its name; the sizes within 8-40 and 8-32 px, the
    // pets' rings' width within 1-10, the players' rings' within 1-8 and the players shown within 5-300, and a placement the
    // file holds as a number past the five (or below them) read as below.
    [Fact]
    public void Map_Mark_Sizes_And_Ranks_Have_Their_Defaults_Survive_Other_Saves_And_Clamp()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "settings.json");
            static (int, int, int, bool, MapRankPlacement, bool, bool, int, int) Look(AppSettings s) =>
                (s.MapCubeIconSize, s.MapArrowSize, s.MapPetRingWidth, s.MapShowRanks, s.MapRankPlacement, s.MapShowGroup, s.MapShowLegion, s.MapRingWidth, s.MapMaxPlayers);
            Assert.Equal((12, 12, 2, false, MapRankPlacement.Below, true, true, 2, 50), Look(new SettingsService(path).Current));
            File.WriteAllText(path, """{"MaxVisibleCombatantRows":7}""");
            Assert.Equal((12, 12, 2, false, MapRankPlacement.Below, true, true, 2, 50), Look(new SettingsService(path).Current));

            var settings = new SettingsService(path);
            settings.Update(static s => (s.MapCubeIconSize, s.MapArrowSize, s.MapPetRingWidth, s.MapShowRanks, s.MapRankPlacement, s.MapShowGroup, s.MapShowLegion, s.MapRingWidth,
                s.MapMaxPlayers) = (20, 24, 6, true, MapRankPlacement.OnTop, false, false, 5, 120));
            settings.Update(static s => s.MaxVisibleCombatantRows = 8);
            Assert.Equal((20, 24, 6, true, MapRankPlacement.OnTop, false, false, 5, 120), Look(new SettingsService(path).Current));
            Assert.Contains("\"MapRankPlacement\": \"OnTop\"", File.ReadAllText(path));

            settings.Update(static s => (s.MapCubeIconSize, s.MapArrowSize, s.MapPetRingWidth, s.MapRingWidth, s.MapMaxPlayers) = (7, 7, 0, 0, 4));
            Assert.Equal((8, 8, 1, 1, 5), (settings.Current.MapCubeIconSize, settings.Current.MapArrowSize, settings.Current.MapPetRingWidth, settings.Current.MapRingWidth,
                settings.Current.MapMaxPlayers));
            settings.Update(static s => (s.MapCubeIconSize, s.MapArrowSize, s.MapPetRingWidth, s.MapRingWidth, s.MapMaxPlayers) = (41, 33, 11, 9, 301));
            Assert.Equal((40, 32, 10, 8, 300), (settings.Current.MapCubeIconSize, settings.Current.MapArrowSize, settings.Current.MapPetRingWidth, settings.Current.MapRingWidth,
                settings.Current.MapMaxPlayers));

            foreach (var (stored, read) in new[] { ("\"Left\"", MapRankPlacement.Left), ("3", MapRankPlacement.Right), ("5", MapRankPlacement.Below), ("-1", MapRankPlacement.Below) })
            {
                File.WriteAllText(path, $$"""{"MapRankPlacement":{{stored}}}""");
                Assert.Equal(read, new SettingsService(path).Current.MapRankPlacement);
            }
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    // Lowest HP on top and the Low HP ring (build 133, the user's wishes of 16 Dec 2026): Auto (on while your character is a
    // Cleric) and 50 % at first, also in a settings file from before them; set to Off and 35 % they stay through the other
    // saves (each copies the settings first) and the next start, the mode kept by its name; the share within 0-95 % (0: no
    // red rings), also as a settings file holds it.
    [Fact]
    public void Lowest_HP_On_Top_And_The_Low_HP_Ring_Have_Their_Defaults_Survive_Other_Saves_And_Clamp()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "settings.json");
            static (AggroColumnMode, int) Party(AppSettings s) => (s.MapPartyByHp, s.MapLowHpPercent);
            Assert.Equal((AggroColumnMode.Auto, 50), Party(new SettingsService(path).Current));
            File.WriteAllText(path, """{"MaxVisibleCombatantRows":7}""");
            Assert.Equal((AggroColumnMode.Auto, 50), Party(new SettingsService(path).Current));

            var settings = new SettingsService(path);
            settings.Update(static s => (s.MapPartyByHp, s.MapLowHpPercent) = (AggroColumnMode.Hide, 35));
            settings.Update(static s => s.MaxVisibleCombatantRows = 8);
            Assert.Equal((AggroColumnMode.Hide, 35), Party(new SettingsService(path).Current));
            Assert.Contains("\"MapPartyByHp\": \"Hide\"", File.ReadAllText(path));

            settings.Update(static s => s.MapLowHpPercent = -5);
            Assert.Equal(0, settings.Current.MapLowHpPercent);
            settings.Update(static s => s.MapLowHpPercent = 96);
            Assert.Equal(95, settings.Current.MapLowHpPercent);
            File.WriteAllText(path, """{"MapLowHpPercent":200}""");
            Assert.Equal(95, new SettingsService(path).Current.MapLowHpPercent);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    // Pet ring width (build 115): a settings file's width read within 1-10 px, and a size across saved by build 111's Pet
    // ring size not read at all (the width 2 then, as at first) and gone from the file at the next save.
    [Fact]
    public void The_Pet_Ring_Width_Reads_Within_1_To_10_And_An_Old_Ring_Size_Is_Not_Carried_Over()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "settings.json");
            foreach (var (stored, read) in new[] { (0, 1), (1, 1), (6, 6), (10, 10), (25, 10) })
            {
                File.WriteAllText(path, $$"""{"MapPetRingWidth":{{stored}}}""");
                Assert.Equal((stored, read), (stored, new SettingsService(path).Current.MapPetRingWidth));
            }

            File.WriteAllText(path, """{"MapPetRingSize":30}""");
            var settings = new SettingsService(path);
            Assert.Equal(2, settings.Current.MapPetRingWidth);
            settings.Update(static s => s.MaxVisibleCombatantRows = 8);
            Assert.DoesNotContain("MapPetRingSize", File.ReadAllText(path));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    // The PvP death recap: off, at full size and opacity, the damage since full HP (0), 3 players with 5 skills each, shown
    // 30 s after the respawn at first, also in a settings file from before it; as set, through the other saves (each copies
    // the settings first) and the next start; its counts and seconds within their bounds, and the damage counted one of the
    // choices (a file's 25 or -5 reads as since full HP).
    [Fact]
    public void Pvp_Recap_Settings_Survive_Other_Saves()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "settings.json");
            static (bool, System.Drawing.Point?, int, int, int, int, int, int) Recap(AppSettings s) =>
                (s.PvpRecapEnabled, s.PvpRecapPosition, s.PvpRecapScalePercent, s.PvpRecapOpacityPercent, s.PvpRecapWindowSeconds, s.PvpRecapPlayers, s.PvpRecapSkills,
                    s.PvpRecapAfterRespawnSeconds);
            File.WriteAllText(path, """{"MaxVisibleCombatantRows":7}""");
            Assert.Equal((false, (System.Drawing.Point?)null, 100, 100, 0, 3, 5, 30), Recap(new SettingsService(path).Current));

            var settings = new SettingsService(path);
            settings.Update(static s =>
            {
                (s.PvpRecapEnabled, s.PvpRecapPosition, s.PvpRecapScalePercent, s.PvpRecapOpacityPercent) = (true, new System.Drawing.Point(120, 80), 125, 60);
                (s.PvpRecapWindowSeconds, s.PvpRecapPlayers, s.PvpRecapSkills, s.PvpRecapAfterRespawnSeconds) = (20, 5, 8, 45);
            });
            settings.Update(static s => s.MaxVisibleCombatantRows = 8);
            Assert.Equal((true, (System.Drawing.Point?)new System.Drawing.Point(120, 80), 125, 60, 20, 5, 8, 45), Recap(new SettingsService(path).Current));

            settings.Update(static s => (s.PvpRecapPlayers, s.PvpRecapSkills, s.PvpRecapAfterRespawnSeconds) = (0, 11, 5));
            Assert.Equal((1, 10, 10), (settings.Current.PvpRecapPlayers, settings.Current.PvpRecapSkills, settings.Current.PvpRecapAfterRespawnSeconds));
            settings.Update(static s => (s.PvpRecapPlayers, s.PvpRecapAfterRespawnSeconds) = (6, 61));
            Assert.Equal((5, 60), (settings.Current.PvpRecapPlayers, settings.Current.PvpRecapAfterRespawnSeconds));

            foreach (var seconds in new[] { 25, -5 })
            {
                File.WriteAllText(path, $$"""{"PvpRecapWindowSeconds":{{seconds}}}""");
                Assert.Equal(0, new SettingsService(path).Current.PvpRecapWindowSeconds);
            }
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    // Players in sight: off, at full size and opacity, 10 enemies and 5 allies shown, your party and force left out, no
    // arrows, by rank the highest first at first, also in a settings file from before it (or with build 108's default,
    // Distance, under that build's name for it, which build 109 leaves behind); as set (by distance, turned round),
    // through the other saves (each copies the settings first) and the next start; its counts, size and opacity within
    // their bounds.
    [Fact]
    public void Player_List_Settings_Have_Their_Defaults_Survive_Other_Saves_And_Clamp()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "settings.json");
            static (bool, System.Drawing.Point?, int, int, int, int, bool, bool, PlayerListSort, bool) List(AppSettings s) =>
                (s.PlayerListEnabled, s.PlayerListPosition, s.PlayerListScalePercent, s.PlayerListOpacityPercent, s.PlayerListMaxEnemies, s.PlayerListMaxAllies,
                    s.PlayerListHideGroup, s.PlayerListShowArrows, s.PlayerListSort, s.PlayerListSortReversed);
            File.WriteAllText(path, """{"MaxVisibleCombatantRows":7,"PlayerListSort":"Distance"}""");
            Assert.Equal((false, (System.Drawing.Point?)null, 100, 100, 10, 5, true, false, PlayerListSort.Rank, false), List(new SettingsService(path).Current));

            var settings = new SettingsService(path);
            settings.Update(static s =>
            {
                (s.PlayerListEnabled, s.PlayerListPosition, s.PlayerListScalePercent, s.PlayerListOpacityPercent) = (true, new System.Drawing.Point(120, 80), 125, 60);
                (s.PlayerListMaxEnemies, s.PlayerListMaxAllies, s.PlayerListHideGroup, s.PlayerListShowArrows) = (20, 0, false, true);
                (s.PlayerListSort, s.PlayerListSortReversed) = (PlayerListSort.Distance, true);
            });
            settings.Update(static s => s.MaxVisibleCombatantRows = 8);
            Assert.Equal((true, (System.Drawing.Point?)new System.Drawing.Point(120, 80), 125, 60, 20, 0, false, true, PlayerListSort.Distance, true),
                List(new SettingsService(path).Current));

            settings.Update(static s => (s.PlayerListMaxEnemies, s.PlayerListMaxAllies, s.PlayerListScalePercent, s.PlayerListOpacityPercent) = (0, -1, 49, 19));
            Assert.Equal((1, 0, 50, 20),
                (settings.Current.PlayerListMaxEnemies, settings.Current.PlayerListMaxAllies, settings.Current.PlayerListScalePercent, settings.Current.PlayerListOpacityPercent));
            settings.Update(static s => (s.PlayerListMaxEnemies, s.PlayerListMaxAllies, s.PlayerListScalePercent, s.PlayerListOpacityPercent) = (99, 31, 201, 101));
            Assert.Equal((30, 30, 200, 100),
                (settings.Current.PlayerListMaxEnemies, settings.Current.PlayerListMaxAllies, settings.Current.PlayerListScalePercent, settings.Current.PlayerListOpacityPercent));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    // The MVP frame (build 118): off, no place, 100 % size and opacity, pictures on at first, also in a settings file from
    // before it; as set, through the other saves (each copies the settings first) and the next start; size and opacity within
    // their bounds.
    [Fact]
    public void Mvp_Frame_Settings_Have_Their_Defaults_And_Survive_Other_Saves()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "settings.json");
            static (bool, System.Drawing.Point?, int, int, bool) Mvp(AppSettings s) => (s.MvpEnabled, s.MvpPosition, s.MvpScalePercent, s.MvpOpacityPercent, s.MvpPictures);
            File.WriteAllText(path, """{"MaxVisibleCombatantRows":7}""");
            Assert.Equal((false, (System.Drawing.Point?)null, 100, 100, true), Mvp(new SettingsService(path).Current));

            var settings = new SettingsService(path);
            settings.Update(static s => (s.MvpEnabled, s.MvpPosition, s.MvpScalePercent, s.MvpOpacityPercent, s.MvpPictures) =
                (true, new System.Drawing.Point(120, 80), 125, 60, false));
            settings.Update(static s => s.MaxVisibleCombatantRows = 8);
            Assert.Equal((true, (System.Drawing.Point?)new System.Drawing.Point(120, 80), 125, 60, false), Mvp(new SettingsService(path).Current));

            settings.Update(static s => (s.MvpScalePercent, s.MvpOpacityPercent) = (49, 19));
            Assert.Equal((50, 20), (settings.Current.MvpScalePercent, settings.Current.MvpOpacityPercent));
            settings.Update(static s => (s.MvpScalePercent, s.MvpOpacityPercent) = (201, 101));
            Assert.Equal((200, 100), (settings.Current.MvpScalePercent, settings.Current.MvpOpacityPercent));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    // The frame "World bosses" (build 159): off, no place, 100 % size and opacity, notices 5 minutes ahead with the dirty sonar
    // at 100 %, no boss ticked and nothing told at first, also in a settings file from before it; as set, through the other
    // saves and the next start, the chime (null) kept as the chime; within their bounds. Lists that aren't there, or a report
    // without its bosses, read as empty. The second reminder and the map (build 161) likewise: on, 1 minute ahead with the clean
    // sonar at 100 %, the map with the game's own and 320 px; and the next three (build 162): shown.
    [Fact]
    public void World_Bosses_Settings_Have_Their_Defaults_And_Survive_Other_Saves()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "settings.json");
            static (bool, System.Drawing.Point?, int, int, int, bool, string?, int, long, long) Frame(AppSettings s) => (s.WorldBossesEnabled, s.WorldBossesPosition, s.WorldBossesScalePercent,
                s.WorldBossesOpacityPercent, s.WorldBossesMinutes, s.WorldBossesSoundEnabled, s.WorldBossesSound, s.WorldBossesVolumePercent, s.LowerAbyssSiege, s.MiddleAbyssSiege);
            static (bool, int, string?, int, AggroColumnMode, int, bool) Second(AppSettings s) => (s.WorldBossesSecondEnabled, s.WorldBossesSecondMinutes, s.WorldBossesSecondSound,
                s.WorldBossesSecondVolumePercent, s.WorldBossesMap, s.WorldBossesMapSize, s.WorldBossesNextThree);
            File.WriteAllText(path, """{"MaxVisibleCombatantRows":7,"WorldBossesNotified":null,"WorldBossReports":[null,{"Map":1110,"ReadAt":5}]}""");
            var first = new SettingsService(path).Current;
            Assert.Equal((true, 1, AlertSounds.SonarName, 100, AggroColumnMode.Auto, 320, true), Second(first));
            Assert.Equal((false, (System.Drawing.Point?)null, 100, 100, 5, true, AlertSounds.SonarDirtyName, 100, 0L, 0L), Frame(first));
            Assert.Equal((0, 0, 0), (first.WorldBossesNotified.Count, first.WorldBossesAlways.Count, first.WorldBossReports.Count));

            var settings = new SettingsService(path);
            settings.Update(static s =>
            {
                (s.WorldBossesEnabled, s.WorldBossesPosition, s.WorldBossesScalePercent, s.WorldBossesOpacityPercent, s.WorldBossesMinutes) = (true, new System.Drawing.Point(120, 80), 125, 60, 15);
                (s.WorldBossesSoundEnabled, s.WorldBossesSound, s.WorldBossesVolumePercent, s.LowerAbyssSiege, s.MiddleAbyssSiege) = (false, null, 140, 1_798_747_500_000, 1_798_747_500_001);
                (s.WorldBossesSecondEnabled, s.WorldBossesSecondMinutes, s.WorldBossesSecondSound, s.WorldBossesSecondVolumePercent) = (false, 2, null, 30);
                (s.WorldBossesMap, s.WorldBossesMapSize, s.WorldBossesNextThree) = (AggroColumnMode.Hide, 480, false);
                (s.WorldBossesNotified, s.WorldBossesAlways) = ([2400800], [2400853, 2600068]);
                s.WorldBossReports = [new WorldBossReport(1110, 1_798_653_600_000, [new WorldBossSeen(111001, true, 0), new WorldBossSeen(111002, false, 1_798_653_700_000)])];
            });
            settings.Update(static s => s.MaxVisibleCombatantRows = 8);
            var next = new SettingsService(path).Current;
            Assert.Equal((true, (System.Drawing.Point?)new System.Drawing.Point(120, 80), 125, 60, 15, false, (string?)null, 140, 1_798_747_500_000L, 1_798_747_500_001L), Frame(next));
            Assert.Equal((false, 2, (string?)null, 30, AggroColumnMode.Hide, 480, false), Second(next));
            Assert.Equal([2400800], next.WorldBossesNotified);
            Assert.Equal([2400853, 2600068], next.WorldBossesAlways);
            var report = Assert.Single(next.WorldBossReports);
            Assert.Equal((1110u, 1_798_653_600_000L), (report.Map, report.ReadAt));
            Assert.Equal([new WorldBossSeen(111001, true, 0), new WorldBossSeen(111002, false, 1_798_653_700_000)], report.Bosses);

            settings.Update(static s => (s.WorldBossesScalePercent, s.WorldBossesOpacityPercent, s.WorldBossesMinutes, s.WorldBossesVolumePercent) = (49, 19, 0, -1));
            Assert.Equal((50, 20, 1, 0),
                (settings.Current.WorldBossesScalePercent, settings.Current.WorldBossesOpacityPercent, settings.Current.WorldBossesMinutes, settings.Current.WorldBossesVolumePercent));
            settings.Update(static s => (s.WorldBossesScalePercent, s.WorldBossesOpacityPercent, s.WorldBossesMinutes, s.WorldBossesVolumePercent) = (201, 101, 61, 201));
            Assert.Equal((200, 100, 60, 200),
                (settings.Current.WorldBossesScalePercent, settings.Current.WorldBossesOpacityPercent, settings.Current.WorldBossesMinutes, settings.Current.WorldBossesVolumePercent));
            settings.Update(static s => (s.WorldBossesSecondMinutes, s.WorldBossesSecondVolumePercent, s.WorldBossesMapSize) = (0, -1, 199));
            Assert.Equal((1, 0, 200), (settings.Current.WorldBossesSecondMinutes, settings.Current.WorldBossesSecondVolumePercent, settings.Current.WorldBossesMapSize));
            settings.Update(static s => (s.WorldBossesSecondMinutes, s.WorldBossesSecondVolumePercent, s.WorldBossesMapSize) = (61, 201, 801));
            Assert.Equal((60, 200, 800), (settings.Current.WorldBossesSecondMinutes, settings.Current.WorldBossesSecondVolumePercent, settings.Current.WorldBossesMapSize));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    // The frames "Battle royale" and "Leader board" (build 160): off, no place, 100 % size and opacity and 10 players on the board at
    // first, also in a settings file from before them; as set, through the other saves and the next start; within their bounds.
    [Fact]
    public void Battle_Royale_Settings_Have_Their_Defaults_And_Survive_Other_Saves()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "settings.json");
            static ((bool, System.Drawing.Point?, int, int), (bool, System.Drawing.Point?, int, int), int) Frames(AppSettings s) =>
                ((s.BattleRoyaleEnabled, s.BattleRoyalePosition, s.BattleRoyaleScalePercent, s.BattleRoyaleOpacityPercent),
                    (s.LeaderBoardEnabled, s.LeaderBoardPosition, s.LeaderBoardScalePercent, s.LeaderBoardOpacityPercent), s.LeaderBoardRows);
            File.WriteAllText(path, """{"MaxVisibleCombatantRows":7}""");
            Assert.Equal(((false, (System.Drawing.Point?)null, 100, 100), (false, (System.Drawing.Point?)null, 100, 100), 10), Frames(new SettingsService(path).Current));

            var settings = new SettingsService(path);
            settings.Update(static s =>
            {
                (s.BattleRoyaleEnabled, s.BattleRoyalePosition, s.BattleRoyaleScalePercent, s.BattleRoyaleOpacityPercent) = (true, new System.Drawing.Point(120, 80), 125, 60);
                (s.LeaderBoardEnabled, s.LeaderBoardPosition, s.LeaderBoardScalePercent, s.LeaderBoardOpacityPercent, s.LeaderBoardRows) = (true, new System.Drawing.Point(5, 7), 80, 70, 25);
            });
            settings.Update(static s => s.MaxVisibleCombatantRows = 8);
            Assert.Equal(((true, (System.Drawing.Point?)new System.Drawing.Point(120, 80), 125, 60), (true, (System.Drawing.Point?)new System.Drawing.Point(5, 7), 80, 70), 25),
                Frames(new SettingsService(path).Current));

            settings.Update(static s => (s.BattleRoyaleScalePercent, s.BattleRoyaleOpacityPercent, s.LeaderBoardScalePercent, s.LeaderBoardOpacityPercent, s.LeaderBoardRows) = (49, 19, 201, 101, 0));
            Assert.Equal((50, 20, 200, 100, 1), (settings.Current.BattleRoyaleScalePercent, settings.Current.BattleRoyaleOpacityPercent, settings.Current.LeaderBoardScalePercent,
                settings.Current.LeaderBoardOpacityPercent, settings.Current.LeaderBoardRows));
            settings.Update(static s => s.LeaderBoardRows = 31);
            Assert.Equal(30, settings.Current.LeaderBoardRows);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    // Players in sight's high-rank alert (on, from 3★ Officer up: grade 7, the sonar at 100 %) and stealth note (on, the knock
    // at 100 %), and the map frame's players (enemies shown, allies hidden, 22 px icons) at first, also in a settings file
    // from before them; as set, through the other saves and the next start, the chime (null) kept as the chime; the grade one
    // of the choices (any other reads as 7), the volumes 0-200 %, the icons 12-40 px.
    [Fact]
    public void Player_List_Alert_And_Map_Player_Settings_Have_Their_Defaults_Survive_Other_Saves_And_Clamp()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "settings.json");
            static (bool, int, string?, int, bool, string?, int, bool, bool, int) Alerts(AppSettings s) =>
                (s.PlayerListAlert, s.PlayerListAlertRank, s.PlayerListAlertSoundName, s.PlayerListAlertVolumePercent, s.PlayerListStealthNote, s.PlayerListStealthSoundName,
                    s.PlayerListStealthVolumePercent, s.MapShowEnemies, s.MapShowAllies, s.MapPlayerIconSize);
            File.WriteAllText(path, """{"MaxVisibleCombatantRows":7}""");
            Assert.Equal((true, 7, AlertSounds.SonarName, 100, true, AlertSounds.KnockName, 100, true, false, 22), Alerts(new SettingsService(path).Current));

            var settings = new SettingsService(path);
            settings.Update(static s =>
            {
                (s.PlayerListAlert, s.PlayerListAlertRank, s.PlayerListAlertSoundName, s.PlayerListAlertVolumePercent) = (false, 4, null, 150);
                (s.PlayerListStealthNote, s.PlayerListStealthSoundName, s.PlayerListStealthVolumePercent) = (false, null, 0);
                (s.MapShowEnemies, s.MapShowAllies, s.MapPlayerIconSize) = (false, true, 30);
            });
            settings.Update(static s => s.MaxVisibleCombatantRows = 8);
            Assert.Equal((false, 4, (string?)null, 150, false, (string?)null, 0, false, true, 30), Alerts(new SettingsService(path).Current));

            settings.Update(static s => (s.PlayerListAlertVolumePercent, s.PlayerListStealthVolumePercent, s.MapPlayerIconSize) = (-1, 201, 11));
            Assert.Equal((0, 200, 12), (settings.Current.PlayerListAlertVolumePercent, settings.Current.PlayerListStealthVolumePercent, settings.Current.MapPlayerIconSize));
            settings.Update(static s => s.MapPlayerIconSize = 41);
            Assert.Equal(40, settings.Current.MapPlayerIconSize);

            foreach (var (stored, read) in new[] { (4, 4), (5, 5), (6, 7), (8, 7), (9, 9), (19, 19), (0, 7), (20, 7) })
            {
                File.WriteAllText(path, $$"""{"PlayerListAlertRank":{{stored}}}""");
                Assert.Equal(read, new SettingsService(path).Current.PlayerListAlertRank);
            }
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    // What the rotation explorer's plane shows (the skip badges as a share, the buff and debuff marks where they start and
    // end) is off at first; as switched, it goes through the other saves and the next start.
    [Fact]
    public void Rotation_Explorer_Plane_Settings_Survive_Other_Saves()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "settings.json");
            static (bool, bool, bool, bool, bool) Plane(AppSettings s) =>
                (s.RotationExplorerLeftOutAsPercent, s.RotationExplorerBuffStarts, s.RotationExplorerBuffEnds, s.RotationExplorerDebuffStarts, s.RotationExplorerDebuffEnds);
            Assert.Equal((false, false, false, false, false), Plane(new SettingsService(path).Current));

            var settings = new SettingsService(path);
            settings.Update(static s => (s.RotationExplorerLeftOutAsPercent, s.RotationExplorerBuffStarts, s.RotationExplorerBuffEnds, s.RotationExplorerDebuffStarts,
                s.RotationExplorerDebuffEnds) = (true, false, true, true, false));
            settings.Update(static s => s.MaxVisibleCombatantRows = 7);

            Assert.Equal((true, false, true, true, false), Plane(new SettingsService(path).Current));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    // Which debuffs a heal can take off (build 162) is learned at first, also with a settings file from before it, with nothing learned
    // yet; both survive the other saves and the next start.
    [Fact]
    public void Learning_Removable_Debuffs_Is_On_At_First_And_Kept_With_What_It_Learned()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "settings.json");
            File.WriteAllText(path, """{"MaxVisibleCombatantRows":7,"GroupFrameDebuffsLearned":null}""");
            var settings = new SettingsService(path);
            Assert.True(settings.Current.GroupFrameLearnDebuffs);
            Assert.Empty(settings.Current.GroupFrameDebuffsLearned);

            settings.Update(static s => (s.GroupFrameLearnDebuffs, s.GroupFrameDebuffsLearned) = (false, new() { [18_034_004] = false, [4_000_000_001] = true }));
            settings.Update(static s => s.MaxVisibleCombatantRows = 8);
            var next = new SettingsService(path).Current;
            Assert.False(next.GroupFrameLearnDebuffs);
            Assert.Equal(new Dictionary<uint, bool> { [18_034_004] = false, [4_000_000_001] = true }, next.GroupFrameDebuffsLearned);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    // The group frame's HP bars as large as before their grip (180 x 24), with the class icons shown, at first, also in a
    // settings file from before them; as set, through the other saves (each copies the settings first) and the next start;
    // the size within 180-540 by 24-72.
    [Fact]
    public void Group_Frame_Bar_Size_And_Class_Icons_Have_Their_Defaults_Survive_Other_Saves_And_Clamp()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "settings.json");
            static (int, int, bool) Look(AppSettings s) => (s.GroupFrameBarWidth, s.GroupFrameBarHeight, s.GroupFrameShowClassIcons);
            Assert.Equal((180, 24, true), Look(new SettingsService(path).Current));
            File.WriteAllText(path, """{"MaxVisibleCombatantRows":7}""");
            Assert.Equal((180, 24, true), Look(new SettingsService(path).Current));

            var settings = new SettingsService(path);
            settings.Update(static s => (s.GroupFrameBarWidth, s.GroupFrameBarHeight, s.GroupFrameShowClassIcons) = (300, 40, false));
            settings.Update(static s => s.MaxVisibleCombatantRows = 8);
            Assert.Equal((300, 40, false), Look(new SettingsService(path).Current));

            settings.Update(static s => (s.GroupFrameBarWidth, s.GroupFrameBarHeight) = (179, 23));
            Assert.Equal((180, 24), (settings.Current.GroupFrameBarWidth, settings.Current.GroupFrameBarHeight));
            settings.Update(static s => (s.GroupFrameBarWidth, s.GroupFrameBarHeight) = (541, 73));
            Assert.Equal((540, 72), (settings.Current.GroupFrameBarWidth, settings.Current.GroupFrameBarHeight));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    // Pins the features' switches (build 138): a settings file from before them reads as everything on, the map and the
    // direction arrows shown and no class known; as set they stay through the other saves (each copies the settings first)
    // and the next start, the modes and the class kept by their names.
    [Fact]
    public void Feature_Switches_Read_As_Everything_On_From_An_Old_File_And_Survive_Other_Saves()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "settings.json");
            File.WriteAllText(path, """{"MaxVisibleCombatantRows":7}""");
            Assert.Equal(("", AggroColumnMode.Show, AggroColumnMode.Show, (CharacterClass?)null), Features(new SettingsService(path, newInstall: true).Current));

            var settings = new SettingsService(path);
            settings.Update(static s =>
            {
                s.DisabledFeatures = [SettingsFlyoutViewModel.MvpKey, SettingsFlyoutViewModel.TwinLibraryKey];
                (s.MapFeature, s.DirectionArrows, s.LastPlayerClass) = (AggroColumnMode.Auto, AggroColumnMode.Hide, CharacterClass.Chanter);
            });
            settings.Update(static s => s.MaxVisibleCombatantRows = 8);
            Assert.Equal(("Mvp,TwinLibrary", AggroColumnMode.Auto, AggroColumnMode.Hide, (CharacterClass?)CharacterClass.Chanter), Features(new SettingsService(path).Current));
            var saved = File.ReadAllText(path);
            Assert.Contains("\"MapFeature\": \"Auto\"", saved);
            Assert.Contains("\"LastPlayerClass\": \"Chanter\"", saved);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    // Pins a new install (build 138, the user's choice of 18 Dec 2026): with no settings file the overlay's own settings
    // (SettingsService() asks for a new install) start with the skill monitor, the PvP death recap, Players in sight, the MVP
    // frame, the twin library and the rotation explorer switched off, the map and the direction arrows by class (Auto), and
    // the first save keeps them. A file that can't be read isn't a new install: everything on, as before. The tests' own
    // settings files ask for none, so a missing one reads as everything on too.
    [Fact]
    public void Only_A_New_Install_Starts_With_Features_Switched_Off()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "settings.json");
            var everythingOn = ("", AggroColumnMode.Show, AggroColumnMode.Show, (CharacterClass?)null);
            var newInstall = ("SkillMonitor,PvpRecap,PlayerList,Mvp,TwinLibrary,RotationExplorer", AggroColumnMode.Auto, AggroColumnMode.Auto, (CharacterClass?)null);
            Assert.Equal(everythingOn, Features(new SettingsService(path).Current));
            var fresh = new SettingsService(path, newInstall: true);
            Assert.Equal(newInstall, Features(fresh.Current));
            Assert.False(File.Exists(path));

            fresh.Update(static s => s.MaxVisibleCombatantRows = 8);
            Assert.Equal(newInstall, Features(new SettingsService(path, newInstall: true).Current));
            Assert.Equal(newInstall, Features(new SettingsService(path).Current));

            File.WriteAllText(path, "{ not a settings file");
            Assert.Equal(everythingOn, Features(new SettingsService(path, newInstall: true).Current));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    // The features' switches as these tests compare them: the switched-off keys joined, the map's and the arrows' modes,
    // the last class.
    private static (string, AggroColumnMode, AggroColumnMode, CharacterClass?) Features(AppSettings settings) =>
        (string.Join(',', settings.DisabledFeatures), settings.MapFeature, settings.DirectionArrows, settings.LastPlayerClass);

    // A clock whose one timer goes off only when the test says (Fire): when it's due (null: stopped), and each time it was
    // set.
    private sealed class TimerClock : TimeProvider
    {
        private TimerCallback? _callback;
        private object? _state;

        public TimeSpan? Due { get; private set; }

        public List<TimeSpan?> Set { get; } = [];

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            (_callback, _state, Due) = (callback, state, dueTime == Timeout.InfiniteTimeSpan ? null : dueTime);
            return new HeldTimer(this);
        }

        public void Fire()
        {
            Assert.NotNull(Due);
            Due = null;
            _callback!(_state);
        }

        private sealed class HeldTimer(TimerClock clock) : ITimer
        {
            public bool Change(TimeSpan dueTime, TimeSpan period)
            {
                clock.Due = dueTime == Timeout.InfiniteTimeSpan ? null : dueTime;
                clock.Set.Add(clock.Due);
                return true;
            }

            public void Dispose() => clock.Due = null;

            public ValueTask DisposeAsync()
            {
                Dispose();
                return ValueTask.CompletedTask;
            }
        }
    }
}
