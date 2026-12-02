using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Settings;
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

    // The meter's height from its grip and its direction: automatic and downward at first, in a settings file from before
    // them too; as set, through the other saves (each copies the settings first) and the next start. 0 stays automatic.
    [Fact]
    public void Meter_Height_And_Direction_Survive_Other_Saves()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "settings.json");
            Assert.Equal((0, false), (new SettingsService(path).Current.MeterMaxHeight, new SettingsService(path).Current.MeterGrowsUp));
            File.WriteAllText(path, """{"MaxVisibleCombatantRows":7}""");
            Assert.Equal((0, false), (new SettingsService(path).Current.MeterMaxHeight, new SettingsService(path).Current.MeterGrowsUp));

            var settings = new SettingsService(path);
            settings.Update(static s => (s.MeterMaxHeight, s.MeterGrowsUp) = (420, true));
            settings.Update(static s => s.MaxVisibleCombatantRows = 8);
            var kept = new SettingsService(path).Current;
            Assert.Equal((420, true, 8), (kept.MeterMaxHeight, kept.MeterGrowsUp, kept.MaxVisibleCombatantRows));

            settings.Update(static s => s.MeterMaxHeight = 0);
            Assert.Equal(0, new SettingsService(path).Current.MeterMaxHeight);
            settings.Update(static s => s.MeterMaxHeight = -5);
            Assert.Equal(0, settings.Current.MeterMaxHeight);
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

    // The map frame: off, its body the small minimap's map area (350 × 233), 299 m across its width and unstretched (100 %
    // each way), the pets' creatures and the Hidden Cubes shown and at full opacity at first, also in a settings file from
    // before it; as set, through the other saves (each copies the settings first) and the next start; its size, zoom and
    // stretch within their bounds.
    [Fact]
    public void Map_Frame_Settings_Survive_Other_Saves()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"aion2flow-settings-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "settings.json");
            static (bool, System.Drawing.Point?, int, int, int, int, int, bool, bool, int) Map(AppSettings s) =>
                (s.MapEnabled, s.MapPosition, s.MapWidth, s.MapHeight, s.MapMetersAcross, s.MapStretchXPercent, s.MapStretchYPercent, s.MapShowPets, s.MapShowCubes, s.MapOpacityPercent);
            File.WriteAllText(path, """{"MaxVisibleCombatantRows":7}""");
            Assert.Equal((false, (System.Drawing.Point?)null, 350, 233, 299, 100, 100, true, true, 100), Map(new SettingsService(path).Current));

            var settings = new SettingsService(path);
            settings.Update(static s =>
            {
                (s.MapEnabled, s.MapPosition, s.MapWidth, s.MapHeight) = (true, new System.Drawing.Point(120, 80), 582, 388);
                (s.MapMetersAcross, s.MapStretchXPercent, s.MapStretchYPercent) = (450, 104, 97);
                (s.MapShowPets, s.MapShowCubes, s.MapOpacityPercent) = (false, false, 60);
            });
            settings.Update(static s => s.MaxVisibleCombatantRows = 8);
            Assert.Equal((true, (System.Drawing.Point?)new System.Drawing.Point(120, 80), 582, 388, 450, 104, 97, false, false, 60), Map(new SettingsService(path).Current));

            settings.Update(static s => (s.MapWidth, s.MapHeight, s.MapMetersAcross, s.MapStretchXPercent, s.MapStretchYPercent) = (10, 5_000, 20, 10, 900));
            Assert.Equal((80, 2_000, 50, 50, 150),
                (settings.Current.MapWidth, settings.Current.MapHeight, settings.Current.MapMetersAcross, settings.Current.MapStretchXPercent, settings.Current.MapStretchYPercent));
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
}
