using System.Numerics;
using Cloris.Aion2Flow.Capture;
using Cloris.Aion2Flow.Capture.Streams;
using Cloris.Aion2Flow.Services;
using Cloris.Aion2Flow.Services.Settings;
using Cloris.Aion2Flow.Tests.Support;
using Cloris.Aion2Flow.ViewModels;
using Overlay = Cloris.Aion2Flow.Tests.Services.MeterShownTests.Overlay;
using Point = System.Drawing.Point;

namespace Cloris.Aion2Flow.Tests.Services;

// The frame for Ludra's Trial (build 153, LudraTrialWindow): its settings, the scenes and Minimize all with it, and what it
// reads of a trial (LudraTrialViewModel), made up as the game has it: 36 NPCs in 6 x 6, their middles 6 m apart. It opens no
// window, so it runs with the windowless tests; LudraTrialWindowTests shows the frame, LudraTrialViewTests draws its floor.
[Collection(CaptureStoresCollection.Name)]
public sealed class LudraTrialTests : IDisposable
{
    private const string Key = SettingsFlyoutViewModel.LudraTrialKey;
    // Your entity, the time a trial begins, and where the middle of its north-west square is (cm, x east and y south).
    private const int Self = 7_915;
    private const long Now = 1_600_000;
    private static readonly Vector3 NorthWest = new(100_000, 40_000, 500);

    public LudraTrialTests() => ClearCapture();

    public void Dispose() => ClearCapture();

    // Off at first, its floor 300 px, at full opacity and with no place yet, also in a settings file from before it; turned
    // on, it's saved at once and on at the next start. Its size and its opacity (saved once let go) and its place (its window
    // saves it) stay through another save (each copies the settings first) and the next start, the size within 100-1000 and
    // the opacity within 20-100.
    [Fact]
    public void Is_Off_At_First_And_Kept_As_Left()
    {
        using var overlay = new Overlay();
        Directory.CreateDirectory(Path.GetDirectoryName(overlay.SettingsPath)!);
        File.WriteAllText(overlay.SettingsPath, """{"MaxVisibleCombatantRows":7}""");
        Assert.Equal((false, null, 300, 100), Saved());
        var settings = overlay.Start();
        Assert.Equal((false, 300, 100), (settings.LudraTrialEnabled, settings.LudraTrialSize, settings.LudraTrialOpacityPercent));

        settings.LudraTrialEnabled = true;
        Assert.True(Saved().Enabled);
        (settings.LudraTrialSize, settings.LudraTrialOpacityPercent) = (437, 60);
        settings.SaveOverlayOpacity();
        new SettingsService(overlay.SettingsPath).Update(static s => s.LudraTrialPosition = new Point(50, 60));
        var next = overlay.Start();
        Assert.Equal((true, 437, 60), (next.LudraTrialEnabled, next.LudraTrialSize, next.LudraTrialOpacityPercent));
        next.MaxVisibleCombatantRows = 8;
        Assert.Equal((true, new Point(50, 60), 437, 60), Saved());

        next.LudraTrialEnabled = false;
        new SettingsService(overlay.SettingsPath).Update(static s => (s.LudraTrialSize, s.LudraTrialOpacityPercent) = (99, 19));
        Assert.Equal((false, new Point(50, 60), 100, 20), Saved());
        new SettingsService(overlay.SettingsPath).Update(static s => (s.LudraTrialSize, s.LudraTrialOpacityPercent) = (1_001, 101));
        Assert.Equal((false, new Point(50, 60), 1_000, 100), Saved());

        (bool Enabled, Point? Position, int Size, int Opacity) Saved()
        {
            var saved = new SettingsService(overlay.SettingsPath).Current;
            return (saved.LudraTrialEnabled, saved.LudraTrialPosition, saved.LudraTrialSize, saved.LudraTrialOpacityPercent);
        }
    }

    // Scenes leave it alone, or the workflow that applies one as you enter the raid would switch it off: none has a row for it
    // or stores it, and one from before it as well as one saved while it was off leave it on, at its place, and folded or not
    // as it was. It takes no clicks while the game has focus either: it's in none of the lists for that.
    [Fact]
    public void Scenes_Leave_It_As_It_Is()
    {
        using var overlay = new Overlay();
        Directory.CreateDirectory(Path.GetDirectoryName(overlay.SettingsPath)!);
        File.WriteAllText(overlay.SettingsPath, """{"NextSceneId":2,"Scenes":[{"Id":1,"Name":"Before","Frames":{"Meter":{"State":"Open"},"Mvp":{"State":"Open"}}}]}""");
        overlay.Start().AddScene("Off");
        Assert.DoesNotContain(Key, overlay.Stored("Off").Keys);
        Assert.Equal(SettingsFlyoutViewModel.SceneFrames.Length, overlay.Stored("Off").Count);

        var place = new Point(50, 60);
        new SettingsService(overlay.SettingsPath).Update(s => (s.LudraTrialEnabled, s.LudraTrialPosition) = (true, place));
        var settings = overlay.Start();
        settings.AddScene("On");
        Assert.DoesNotContain(Key, overlay.Stored("On").Keys);
        Assert.Equal(3, settings.Scenes.Count);
        foreach (var folded in new[] { false, true })
        {
            if (folded)
                settings.ToggleMinimized(Key);
            foreach (var scene in settings.Scenes)
            {
                Assert.DoesNotContain(scene.Frames, static frame => frame.Frame == Key);
                settings.ApplyScene(scene);
                Assert.Equal((true, folded, (Point?)place), (settings.LudraTrialEnabled, settings.IsMinimized(Key), new SettingsService(overlay.SettingsPath).Current.LudraTrialPosition));
            }
        }

        Assert.DoesNotContain(Key, SettingsFlyoutViewModel.ClickableFrames);
        Assert.False(settings.IsClickableWithoutFocus(Key) || settings.IsTitleClickable(Key));
    }

    // Minimize all folds it like every frame and brings it back. On and open it's the one frame that's not minimized here, so
    // a press minimizes all; with its feature switched off it counts as off, so the press brings the others back.
    [Fact]
    public void Minimize_All_Folds_It_Unless_Its_Feature_Is_Off()
    {
        using var overlay = new Overlay();
        var settings = overlay.Start();
        settings.LudraTrialEnabled = true;
        settings.ToggleMinimizeAll();
        Assert.True(settings.IsMinimized(Key));
        settings.ToggleMinimizeAll();
        Assert.False(settings.IsMinimized(Key));

        foreach (var enabled in new[] { true, false })
        {
            settings.LudraTrialFeatureEnabled = enabled;
            (settings.MeterShown, settings.MinimizedFrames) = (true, [.. SettingsFlyoutViewModel.Frames.Where(static frame => frame != Key)]);
            settings.ToggleMinimizeAll();
            Assert.Equal((!enabled, enabled, enabled), (settings.MeterShown, settings.IsMinimized(Key), settings.IsMinimized(SettingsFlyoutViewModel.MvpKey)));
        }

        Assert.True(settings.LudraTrialEnabled);
    }

    // The safe square by its column, counted eastwards, and its row, counted southwards, from the floor's north-west corner,
    // whichever square it is; nothing before the trial, nor by the 35 others alone, nor while the driver isn't active.
    [Theory]
    [InlineData(0, 0)]
    [InlineData(5, 0)]
    [InlineData(1, 4)]
    [InlineData(0, 5)]
    [InlineData(5, 5)]
    public void The_Safe_Square_Is_Told_By_Its_Column_And_Its_Row(int column, int row)
    {
        using var overlay = new Overlay();
        var trial = Trial(overlay);
        trial.ProcessUiFrame(Now, Self);
        Assert.Null(trial.Shown);

        Cast(NorthWest, column, row, Now);
        trial.ProcessUiFrame(Now, Self);
        Assert.Equal((column, row, (Vector2?)null), (trial.Shown!.Value.Column, trial.Shown.Value.Row, trial.Shown.Value.You));

        trial.ProcessUiFrame();
        Assert.Null(trial.Shown);
        NpcSight.Left(Square(column, row));
        trial.ProcessUiFrame(Now, Self);
        Assert.Null(trial.Shown);
    }

    // Where you stand, in squares from the floor's north-west corner, eastwards and southwards: in a square's middle half a
    // square further than its column and row, off the floor on its edge. A position 2-10 s old is a guess, an older one or
    // none of yours isn't known; the safe square shows all the same.
    [Fact]
    public void You_Are_Placed_In_Squares_From_The_North_West_Corner()
    {
        using var overlay = new Overlay();
        var trial = Trial(overlay);
        Cast(NorthWest, 4, 1, Now);

        Assert.Equal((new Vector2(0.5f, 0.5f), false), You(0, 0));
        Assert.Equal((new Vector2(3.5f, 1.5f), false), You(1_800, 600));
        Assert.Equal((new Vector2(0.25f, 5.75f), false), You(-150, 3_150));
        Assert.Equal((new Vector2(0, 2.5f), false), You(-5_000, 1_200));
        Assert.Equal((new Vector2(6, 6), false), You(9_000, 4_000));
        Assert.Equal((new Vector2(2.5f, 0), true), You(1_200, -900, age: 2_001));
        Assert.Equal((null, true), You(0, 0, age: 10_001));
        PlayerPositions.UpdateEntity(Self, NorthWest, Now);
        trial.ProcessUiFrame(Now, 0);
        Assert.Equal(new LudraTrial(4, 1, null, true), trial.Shown);

        (Vector2? You, bool Guessed) You(float east, float south, long age = 0)
        {
            PlayerPositions.UpdateEntity(Self, NorthWest + new Vector3(east, south, 0), Now);
            trial.ProcessUiFrame(Now + age, Self);
            var shown = trial.Shown!.Value;
            Assert.Equal((4, 1), (shown.Column, shown.Row));
            return (shown.You, shown.Guessed);
        }
    }

    // The safe square protects you while it strikes you: until a second after its last strike, or another square's.
    [Fact]
    public void The_Safe_Square_Protects_You_While_It_Strikes_You()
    {
        using var overlay = new Overlay();
        var trial = Trial(overlay);
        Cast(NorthWest, 4, 3, Now);
        Assert.False(Protected(0));
        Strike(4, 3, 100);
        Assert.Equal((true, true, false), (Protected(100), Protected(1_100), Protected(1_101)));
        Strike(4, 3, 2_000);
        Assert.True(Protected(2_000));
        Strike(3, 3, 2_100);
        Assert.False(Protected(2_100));

        static void Strike(int column, int row, long after) => Assert.NotNull(NpcSight.StruckYou(Square(column, row), Now + after));

        bool Protected(long after)
        {
            trial.ProcessUiFrame(Now + after, Self);
            return trial.Shown!.Value.Protected;
        }
    }

    // At its end the squares leave sight one by one: the floor stays where it was while the western and northern ones go
    // first, and it's over once the safe one goes, whatever is still there. The next trial, elsewhere, starts anew, and a step
    // between the first squares and the last is put right by the next.
    [Fact]
    public void The_Floor_Stays_While_The_Squares_Leave_And_The_Next_Trial_Starts_Anew()
    {
        using var overlay = new Overlay();
        var trial = Trial(overlay);
        Cast(NorthWest, 4, 3, Now);
        PlayerPositions.UpdateEntity(Self, NorthWest + new Vector3(600, 600, 0), Now);
        trial.ProcessUiFrame(Now, Self);
        var shown = new LudraTrial(4, 3, new Vector2(1.5f, 1.5f), false);
        Assert.Equal(shown, trial.Shown);

        for (var row = 0; row < 6; row++)
        {
            for (var column = 0; column < 6; column++)
            {
                if (column < 4 || row < 3)
                    NpcSight.Left(Square(column, row));
            }
        }

        trial.ProcessUiFrame(Now + 100, Self);
        Assert.Equal(shown, trial.Shown);
        NpcSight.Left(Square(4, 3));
        trial.ProcessUiFrame(Now + 200, Self);
        Assert.Null(trial.Shown);

        NpcSight.Clear();
        var elsewhere = NorthWest + new Vector3(20_000, 30_000, 0);
        NpcSight.Saw(Square(1, 5), Safe, elsewhere + new Vector3(600, 3_000, 0), Now + 60_000, dead: false);
        trial.ProcessUiFrame(Now + 60_000, Self);
        Assert.Equal((0, 0), (trial.Shown!.Value.Column, trial.Shown.Value.Row));
        Cast(elsewhere, 1, 5, Now + 60_000);
        trial.ProcessUiFrame(Now + 60_100, Self);
        Assert.Equal((1, 5), (trial.Shown!.Value.Column, trial.Shown.Value.Row));
    }

    // A trial's squares count for a minute, three times as long as it lasts: those whose leaving got lost, as when the game is
    // closed in the middle of it, don't keep the frame up, nor does one of them put the next trial's floor off.
    [Fact]
    public void Squares_That_Never_Left_Are_Forgotten_After_A_Minute()
    {
        using var overlay = new Overlay();
        var trial = Trial(overlay);
        Cast(NorthWest, 4, 3, Now);
        trial.ProcessUiFrame(Now + 60_000, Self);
        Assert.Equal((4, 3), (trial.Shown!.Value.Column, trial.Shown.Value.Row));
        trial.ProcessUiFrame(Now + 60_001, Self);
        Assert.Null(trial.Shown);

        NpcSight.Saw(999, Other, NorthWest, Now, dead: false);
        Cast(NorthWest + new Vector3(1_200, 600, 0), 1, 2, Now + 60_001);
        trial.ProcessUiFrame(Now + 60_001, Self);
        Assert.Equal((1, 2), (trial.Shown!.Value.Column, trial.Shown.Value.Row));
    }

    private const int Safe = 2_920_771, Other = 2_920_772;

    // A square's NPC.
    internal static int Square(int column, int row) => 1_000 + row * 6 + column;

    // The floor's 36 squares come into sight, each an NPC, from the north-west one's middle on, the safe one with its code.
    internal static void Cast(Vector3 northWest, int column, int row, long at)
    {
        for (var i = 0; i < 36; i++)
            NpcSight.Saw(1_000 + i, i == row * 6 + column ? Safe : Other, northWest + new Vector3(i % 6 * 600, i / 6 * 600, 0), at, dead: false);
    }

    internal static void ClearCapture()
    {
        NpcSight.Clear();
        PlayerPositions.Clear();
    }

    private static LudraTrialViewModel Trial(Overlay overlay) => new(new WinDivertCaptureService(new ProcessPortDiscoveryService()), overlay.Start());
}
