using Avalonia;
using Avalonia.Media.Imaging;
using Cloris.Aion2Flow.Controls;
using SkiaSharp;

namespace Cloris.Aion2Flow.Tests.Controls;

[Collection(AvaloniaTestCollection.Name)]
public sealed class BossPaceLineTests
{
    public BossPaceLineTests() => AvaloniaTestHost.EnsureInitialized();

    // The pace line stands where the bar's fill would end, over the bar's whole height; there's none at 0.
    [Fact]
    public void The_Line_Stands_Where_The_Fill_Would_End()
    {
        AvaloniaTestHost.Run(() =>
        {
            var bar = BossFocusProgressBarGeometry.Create(420, 26, 8, 2);
            foreach (var ratio in (double[])[0, 0.25, 0.5, 1])
            {
                var line = new BossPaceLine { Ratio = ratio };
                line.Measure(new Size(420, 26));
                line.Arrange(new Rect(0, 0, 420, 26));
                using var target = new RenderTargetBitmap(new PixelSize(420, 26));
                target.Render(line);
                using var stream = new MemoryStream();
                target.Save(stream, PngBitmapEncoderOptions.Default);
                stream.Position = 0;
                using var bitmap = SKBitmap.Decode(stream);

                var end = (int)Math.Round(bar.InnerLeft + bar.InnerWidth * ratio);
                foreach (var y in (int[])[0, 13, 25])
                    Assert.Equal(ratio > 0 ? [end - 1, end] : [], Enumerable.Range(0, 420).Where(x => bitmap.GetPixel(x, y) == new SKColor(0x5C, 0xE1, 0xFF)));
            }
        });
    }
}
