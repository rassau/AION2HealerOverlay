using Avalonia;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.Views;
using Overlay = Cloris.Aion2Flow.Tests.Services.MeterShownTests.Overlay;

namespace Cloris.Aion2Flow.Tests.Services;

// The centre line (build 146, CenterLineWindow): its place on a screen and its setting. It opens no window, so it runs with
// the windowless tests; CenterLineWindowTests shows it.
public sealed class CenterLineTests
{
    // Through the middle of the screen from its top to its bottom, 2 px wide at 100 %, 3 at 150 % (here on a screen of an odd
    // width), 4 at 200 %, also on a screen left of and above the primary.
    [Theory]
    [InlineData(0, 0, 1920, 1080, 1.0, 959, 2)]
    [InlineData(1920, 0, 2561, 1440, 1.5, 3199, 3)]
    [InlineData(0, 0, 3840, 2160, 2.0, 1918, 4)]
    [InlineData(-1920, -200, 1920, 1080, 1.0, -961, 2)]
    public void Goes_Through_The_Middle_Of_The_Screen(int x, int y, int width, int height, double scaling, int lineX, int lineWidth) =>
        Assert.Equal(new PixelRect(lineX, y, lineWidth, height), CenterLineWindow.LineRect(new PixelRect(x, y, width, height), scaling));

    // Off at first, also in a settings file from before it; turned on by its button it's saved at once, stays on through the
    // other saves (each copies the settings first) and at the next start; turned off, likewise.
    [Fact]
    public void Is_Off_At_First_And_Kept_As_Left()
    {
        using var overlay = new Overlay();
        Directory.CreateDirectory(Path.GetDirectoryName(overlay.SettingsPath)!);
        File.WriteAllText(overlay.SettingsPath, """{"MaxVisibleCombatantRows":7}""");
        Assert.False(new SettingsService(overlay.SettingsPath).Current.CenterLineShown);
        var settings = overlay.Start();
        Assert.False(settings.CenterLineShown);

        settings.CenterLineShown = true;
        Assert.True(new SettingsService(overlay.SettingsPath).Current.CenterLineShown);
        new SettingsService(overlay.SettingsPath).Update(static s => s.MaxVisibleCombatantRows = 8);
        var next = overlay.Start();
        Assert.Equal((true, 8), (next.CenterLineShown, next.MaxVisibleCombatantRows));

        next.CenterLineShown = false;
        Assert.False(overlay.Start().CenterLineShown);
    }
}
