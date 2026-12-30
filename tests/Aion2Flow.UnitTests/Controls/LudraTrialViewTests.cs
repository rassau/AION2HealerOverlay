using System.Numerics;
using Avalonia;
using Avalonia.Media.Imaging;
using Cloris.Aion2Flow.Controls;
using Cloris.Aion2Flow.Tests.Support;
using Cloris.Aion2Flow.ViewModels;
using SkiaSharp;

namespace Cloris.Aion2Flow.Tests.Controls;

// The floor at Ludra's Trial as its frame draws it (LudraTrialView), on 307 x 307 px: its squares are 48 px and your dot 8 px
// round, so their thin lines are on the pixels 9, 57, 105 and so on to 297, both ways, with room for the dot round them. The
// safe square is the fourth in the second row unless a test says otherwise: from (153, 57) to (201, 105), its middle at
// (177, 81). LudraTrialTests has where it and you are.
[Collection(AvaloniaTestCollection.Name)]
public sealed class LudraTrialViewTests
{
    private static readonly SKColor SafeGreen = new(0x39, 0xE0, 0x7A), White = new(0xFF, 0xFF, 0xFF);

    // The empty floor has its lines alone, thin and see-through as the map's. During a trial the safe square has a green line
    // on its sides, 3 px wide, and its tint inside, whether it's known where you are or not; it's filled in while it protects
    // you, your dot still to be seen on it.
    [Fact]
    public void The_Safe_Square_Is_Green_On_The_Floors_Lines()
    {
        AvaloniaTestHost.Run(() =>
        {
            using (var empty = Draw(null))
            {
                Assert.All([(9, 33), (57, 33), (297, 33), (33, 9), (33, 57), (33, 297)], at => Assert.InRange(empty.GetPixel(at.Item1, at.Item2).Alpha, 108, 116));
                Assert.All([(4, 33), (33, 33), (56, 33), (58, 33), (177, 81), (302, 33)], at => Assert.Equal(0, empty.GetPixel(at.Item1, at.Item2).Alpha));
            }

            using var safe = Draw(new LudraTrial(3, 1, null, true));
            Assert.All([(152, 81), (154, 81), (200, 81), (202, 81), (177, 56), (177, 58), (177, 104), (177, 106)], at => Assert.Equal(SafeGreen, safe.GetPixel(at.Item1, at.Item2)));
            Assert.InRange(safe.GetPixel(177, 81).Alpha, 108, 116);
            Assert.True(safe.GetPixel(177, 81).Green > 150);
            Assert.All([(33, 81), (109, 81), (149, 81), (205, 81)], at => Assert.Equal(0, safe.GetPixel(at.Item1, at.Item2).Alpha));

            using var filled = Draw(new LudraTrial(3, 1, new Vector2(3.25f, 1.5f), false, Protected: true));
            Assert.Equal((SafeGreen, SafeGreen, White), (filled.GetPixel(158, 62), filled.GetPixel(190, 95), filled.GetPixel(165, 81)));
            Assert.InRange(filled.GetPixel(156, 81).Green, 0, 200);
        });
    }

    // You as a white dot with a dark edge in the middle of the first square of the safe one's row, (33, 81); from it a green
    // line runs to the safe square's middle. Dot and line are faded while where you are is a guess (the line doesn't show
    // through the dot), the safe square isn't. On the safe square there's no line; on the floor's edge beside it there is, as
    // you may be anywhere beyond that edge, and the dot is whole there.
    [Fact]
    public void You_Are_A_Dot_With_A_Line_To_The_Safe_Square_Unless_You_Stand_On_It()
    {
        AvaloniaTestHost.Run(() =>
        {
            using (var far = Draw(new LudraTrial(3, 1, new Vector2(0.5f, 1.5f), false)))
            {
                Assert.Equal((White, White), (far.GetPixel(33, 81), far.GetPixel(29, 81)));
                Assert.InRange(far.GetPixel(25, 81).Red, 0, 160);
                Assert.Equal((SafeGreen, SafeGreen), (far.GetPixel(109, 81), far.GetPixel(177, 81)));
                Assert.Equal((0, 0), (far.GetPixel(22, 81).Alpha, far.GetPixel(109, 77).Alpha));
            }

            using (var guess = Draw(new LudraTrial(3, 1, new Vector2(0.5f, 1.5f), true)))
            {
                Assert.All([(29, 81), (33, 81), (38, 81)], at => Assert.InRange(guess.GetPixel(at.Item1, at.Item2).Alpha, 105, 125));
                Assert.InRange(guess.GetPixel(109, 81).Alpha, 100, 180);
                Assert.Equal(SafeGreen, guess.GetPixel(177, 57));
            }

            using (var on = Draw(new LudraTrial(3, 1, new Vector2(3.25f, 1.5f), false)))
            {
                Assert.Equal(White, on.GetPixel(165, 81));
                Assert.InRange(on.GetPixel(177, 81).Alpha, 108, 116);
            }

            using var beside = Draw(new LudraTrial(0, 1, new Vector2(0, 1.5f), false));
            Assert.Equal((White, White, SafeGreen), (beside.GetPixel(3, 81), beside.GetPixel(9, 81), beside.GetPixel(27, 81)));
        });
    }

    // The window's clock shows it what there is ten times a second: only something new is drawn anew.
    [Fact]
    public void The_Same_Again_Is_Not_Drawn_Anew()
    {
        AvaloniaTestHost.Run(() =>
        {
            var view = new LudraTrialView();
            var trial = new LudraTrial(3, 1, new Vector2(0.5f, 1.5f), false);
            Assert.Equal([false, true, false, true, true, false],
                new[] { view.Show(null), view.Show(trial), view.Show(trial with { }), view.Show(trial with { Guessed = true }), view.Show(null), view.Show(null) });
        });
    }

    private static SKBitmap Draw(LudraTrial? trial)
    {
        var view = new LudraTrialView { Width = 307, Height = 307 };
        view.Measure(new Size(307, 307));
        view.Arrange(new Rect(0, 0, 307, 307));
        view.Show(trial);
        using var target = new RenderTargetBitmap(new PixelSize(307, 307));
        target.Render(view);
        using var stream = new MemoryStream();
        target.Save(stream, PngBitmapEncoderOptions.Default);
        stream.Position = 0;
        return SKBitmap.Decode(stream);
    }
}
