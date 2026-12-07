using SkiaSharp;
using VitalSync.People.Application.ProfilePictures.Commands.UploadProfilePicture;
using VitalSync.People.Domain.ProfilePictures;

namespace VitalSync.People.Infrastructure.ProfilePictures;

internal sealed class ProfilePictureProcessor : IProfilePictureProcessor
{
    private const int LossyQuality = 90;

    public InspectedProfilePicture? Inspect(ReadOnlyMemory<byte> image)
    {
        using var stream = new MemoryStream(image.ToArray(), writable: false);
        using var codec = SKCodec.Create(stream, out var result);
        return result == SKCodecResult.Success && FormatOf(codec.EncodedFormat) is { } format
            ? new InspectedProfilePicture(format, codec.Info.Width, codec.Info.Height)
            : null;
    }

    public ReencodedProfilePicture Reencode(ReadOnlyMemory<byte> image, ProfilePictureFormat format, int maxSideInPixels)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxSideInPixels);

        using var stream = new MemoryStream(image.ToArray(), writable: false);
        using var codec = SKCodec.Create(stream, out var created);
        if (created != SKCodecResult.Success)
        {
            throw new InvalidOperationException($"The profile picture could not be read: {created}.");
        }

        using var srgb = SKColorSpace.CreateSrgb();
        var alphaType = codec.Info.AlphaType == SKAlphaType.Opaque ? SKAlphaType.Opaque : SKAlphaType.Premul;
        var decodeInfo = new SKImageInfo(codec.Info.Width, codec.Info.Height, SKColorType.Rgba8888, alphaType, srgb);
        using var decoded = new SKBitmap(decodeInfo);
        var decodedResult = codec.GetPixels(decodeInfo, decoded.GetPixels());
        if (decodedResult is not (SKCodecResult.Success or SKCodecResult.IncompleteInput))
        {
            throw new InvalidOperationException($"The profile picture could not be decoded: {decodedResult}.");
        }

        using var source = SKImage.FromBitmap(decoded);
        var origin = codec.EncodedOrigin;
        var swapsSides = origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop
            or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        var orientedWidth = swapsSides ? decodeInfo.Height : decodeInfo.Width;
        var orientedHeight = swapsSides ? decodeInfo.Width : decodeInfo.Height;
        var scale = Math.Min(1d, (double)maxSideInPixels / Math.Max(orientedWidth, orientedHeight));
        var targetWidth = Math.Max(1, (int)Math.Round(orientedWidth * scale));
        var targetHeight = Math.Max(1, (int)Math.Round(orientedHeight * scale));

        using var target = new SKBitmap(new SKImageInfo(targetWidth, targetHeight, SKColorType.Rgba8888, alphaType));
        using (var canvas = new SKCanvas(target))
        {
            canvas.Clear(SKColors.Transparent);
            canvas.SetMatrix(SKMatrix
                .CreateScale((float)targetWidth / orientedWidth, (float)targetHeight / orientedHeight)
                .PreConcat(Orientation(origin, decodeInfo.Width, decodeInfo.Height)));
            canvas.DrawImage(source, 0, 0, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        }

        using var pixmap = target.PeekPixels();
        using var encoded = new MemoryStream();
        return pixmap.Encode(encoded, EncodedFormatOf(format), LossyQuality)
            ? new ReencodedProfilePicture(format, encoded.ToArray())
            : throw new InvalidOperationException("The profile picture could not be encoded.");
    }

    private static ProfilePictureFormat? FormatOf(SKEncodedImageFormat format) => format switch
    {
        SKEncodedImageFormat.Jpeg => ProfilePictureFormat.Jpeg,
        SKEncodedImageFormat.Png => ProfilePictureFormat.Png,
        SKEncodedImageFormat.Webp => ProfilePictureFormat.Webp,
        _ => null,
    };

    private static SKEncodedImageFormat EncodedFormatOf(ProfilePictureFormat format) => format switch
    {
        ProfilePictureFormat.Jpeg => SKEncodedImageFormat.Jpeg,
        ProfilePictureFormat.Png => SKEncodedImageFormat.Png,
        ProfilePictureFormat.Webp => SKEncodedImageFormat.Webp,
        _ => throw new ArgumentOutOfRangeException(nameof(format), format, "The profile picture format is not supported."),
    };

    private static SKMatrix Orientation(SKEncodedOrigin origin, int width, int height) => origin switch
    {
        SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, width, 0, 1, 0, 0, 0, 1),
        SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, width, 0, -1, height, 0, 0, 1),
        SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, height, 0, 0, 1),
        SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
        SKEncodedOrigin.RightTop => new SKMatrix(0, -1, height, 1, 0, 0, 0, 0, 1),
        SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, height, -1, 0, width, 0, 0, 1),
        SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, -1, 0, width, 0, 0, 1),
        _ => SKMatrix.Identity,
    };
}