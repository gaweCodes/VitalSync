using SkiaSharp;

namespace VitalSync.People.Infrastructure.Tests.ProfilePictures;

internal static class TestImages
{
    public static byte[] Encode(int width, int height, SKEncodedImageFormat format)
    {
        using var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Opaque));
        using (var canvas = new SKCanvas(bitmap))
        {
            using var red = new SKPaint { Color = SKColors.Red };
            using var blue = new SKPaint { Color = SKColors.Blue };
            canvas.DrawRect(0, 0, width / 2f, height, red);
            canvas.DrawRect(width / 2f, 0, width - (width / 2f), height, blue);
        }

        using var pixmap = bitmap.PeekPixels();
        using var stream = new MemoryStream();
        Assert.True(pixmap.Encode(stream, format, 95));
        return stream.ToArray();
    }
}