using Avalonia;
using Avalonia.Media.Imaging;
using Cloris.Aion2Flow.Controls;
using Cloris.Aion2Flow.Tests.Support;
using Cloris.Aion2Flow.ViewModels;
using SkiaSharp;

namespace Cloris.Aion2Flow.Tests.Controls;

// A Hidden Cube's arrow beside its diamond on the map: green and pointing up for a cube above you, red and pointing down
// for one below, none about level; at the map's right edge it goes left of the diamond. On a 100 × 100 map spanning
// 100 m, a cube in the middle has its arrow centred 12 px right of it.
[Collection(AvaloniaTestCollection.Name)]
public sealed class MapViewTests
{
    private static readonly SKColor Green = new(0x2E, 0x8B, 0x3A), Red = new(0xB3, 0x26, 0x1E);

    [Fact]
    public void A_Cube_Above_Or_Below_You_Gets_Its_Arrow()
    {
        AvaloniaTestHost.Run(() =>
        {
            // Pixel (62, 50) is the arrow's middle; (60, 51) lies in an up arrow's wide end, (60, 48) in a down arrow's.
            using (var up = Render(new MapMark(MapMarkKind.Cube, 0, 0, 1)))
                Assert.Equal((Green, Green, false), (up.GetPixel(62, 50), up.GetPixel(60, 51), up.GetPixel(60, 48) == Green));
            using (var down = Render(new MapMark(MapMarkKind.Cube, 0, 0, -1)))
                Assert.Equal((Red, Red, false), (down.GetPixel(62, 50), down.GetPixel(60, 48), down.GetPixel(60, 51) == Red));
            using (var level = Render(new MapMark(MapMarkKind.Cube, 0, 0)))
                Assert.Equal(0, level.GetPixel(62, 50).Alpha);
            // 40 m east the diamond sits at x 90: no room right of it, so the arrow goes left of it.
            using (var edge = Render(new MapMark(MapMarkKind.Cube, 40, 0, 1)))
                Assert.Equal(Green, edge.GetPixel(78, 50));
        });
    }

    // Out of your range a cube's diamond and arrow are faded to 45 % (about 115 of 255), the diamond's middle (50, 50) and
    // the arrow's (62, 50) alike.
    [Fact]
    public void A_Cube_Out_Of_Your_Range_Is_Faded()
    {
        AvaloniaTestHost.Run(() =>
        {
            using var shown = Render(new MapMark(MapMarkKind.Cube, 0, 0, 1));
            using var faded = Render(new MapMark(MapMarkKind.Cube, 0, 0, 1, Faded: true));
            Assert.Equal(((byte)255, (byte)255), (shown.GetPixel(50, 50).Alpha, shown.GetPixel(62, 50).Alpha));
            Assert.InRange(faded.GetPixel(50, 50).Alpha, 105, 125);
            Assert.InRange(faded.GetPixel(62, 50).Alpha, 105, 125);
        });
    }

    private static SKBitmap Render(MapMark mark)
    {
        var view = new MapView { Width = 100, Height = 100 };
        view.Measure(new Size(100, 100));
        view.Arrange(new Rect(0, 0, 100, 100));
        view.Show([mark], new MapScale(100, 100, 100), faded: false, calibrating: false);
        using var target = new RenderTargetBitmap(new PixelSize(100, 100));
        target.Render(view);
        using var stream = new MemoryStream();
        target.Save(stream, PngBitmapEncoderOptions.Default);
        stream.Position = 0;
        return SKBitmap.Decode(stream);
    }
}
