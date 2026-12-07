using SkiaSharp;
using VitalSync.People.Domain.ProfilePictures;
using VitalSync.People.Infrastructure.ProfilePictures;

namespace VitalSync.People.Infrastructure.Tests.ProfilePictures;

public sealed class ProfilePictureProcessorTests
{
    private readonly ProfilePictureProcessor processor = new();

    [Theory]
    [InlineData(SKEncodedImageFormat.Jpeg, ProfilePictureFormat.Jpeg)]
    [InlineData(SKEncodedImageFormat.Png, ProfilePictureFormat.Png)]
    [InlineData(SKEncodedImageFormat.Webp, ProfilePictureFormat.Webp)]
    public void Inspect_reads_the_format_and_the_size_from_the_bytes(SKEncodedImageFormat encoded, ProfilePictureFormat expected)
    {
        var inspected = processor.Inspect(TestImages.Encode(40, 30, encoded));

        Assert.NotNull(inspected);
        Assert.Equal(expected, inspected.Format);
        Assert.Equal(40, inspected.WidthInPixels);
        Assert.Equal(30, inspected.HeightInPixels);
    }

    [Fact]
    public void Inspect_reports_a_side_beyond_the_limit_so_the_domain_can_reject_it()
    {
        var inspected = processor.Inspect(TestImages.Encode(4097, 1, SKEncodedImageFormat.Png));

        Assert.NotNull(inspected);
        Assert.Equal(4097, inspected.WidthInPixels);
    }

    [Fact]
    public void Inspect_rejects_a_gif()
    {
        byte[] gif =
        [
            0x47, 0x49, 0x46, 0x38, 0x39, 0x61, 0x01, 0x00, 0x01, 0x00, 0x80, 0x00, 0x00, 0x00, 0x00, 0x00,
            0xFF, 0xFF, 0xFF, 0x21, 0xF9, 0x04, 0x01, 0x00, 0x00, 0x00, 0x00, 0x2C, 0x00, 0x00, 0x00, 0x00,
            0x01, 0x00, 0x01, 0x00, 0x00, 0x02, 0x02, 0x44, 0x01, 0x00, 0x3B,
        ];

        Assert.Null(processor.Inspect(gif));
    }

    [Fact]
    public void Inspect_rejects_bytes_that_are_no_image()
    {
        Assert.Null(processor.Inspect("not an image"u8.ToArray()));
    }

    [Theory]
    [InlineData(ProfilePictureFormat.Jpeg, SKEncodedImageFormat.Jpeg)]
    [InlineData(ProfilePictureFormat.Png, SKEncodedImageFormat.Png)]
    [InlineData(ProfilePictureFormat.Webp, SKEncodedImageFormat.Webp)]
    public void Reencode_shrinks_the_longer_side_to_the_maximum_and_keeps_the_format(ProfilePictureFormat format, SKEncodedImageFormat encoded)
    {
        var reencoded = processor.Reencode(TestImages.Encode(1024, 1024, encoded), format, 512);

        Assert.Equal(format, reencoded.Format);
        using var codec = SKCodec.Create(new MemoryStream(reencoded.Image.ToArray()));
        Assert.Equal(encoded, codec.EncodedFormat);
        Assert.Equal(512, codec.Info.Width);
        Assert.Equal(512, codec.Info.Height);
    }

    [Fact]
    public void Reencode_never_enlarges_a_small_picture()
    {
        var reencoded = processor.Reencode(TestImages.Encode(64, 64, SKEncodedImageFormat.Png), ProfilePictureFormat.Png, 512);

        using var bitmap = SKBitmap.Decode(reencoded.Image.ToArray());
        Assert.Equal(64, bitmap.Width);
        Assert.Equal(64, bitmap.Height);
    }

    [Fact]
    public void Reencode_turns_the_picture_upright_as_its_exif_orientation_says()
    {
        var rotatedClockwise = WithExifOrientation(TestImages.Encode(40, 20, SKEncodedImageFormat.Jpeg), 6);

        var reencoded = processor.Reencode(rotatedClockwise, ProfilePictureFormat.Jpeg, 512);

        using var bitmap = SKBitmap.Decode(reencoded.Image.ToArray());
        Assert.Equal(20, bitmap.Width);
        Assert.Equal(40, bitmap.Height);
        Assert.True(IsRed(bitmap.GetPixel(10, 5)));
        Assert.True(IsBlue(bitmap.GetPixel(10, 35)));
    }

    [Fact]
    public void Reencode_removes_the_exif_metadata()
    {
        var withExif = WithExifOrientation(TestImages.Encode(40, 40, SKEncodedImageFormat.Jpeg), 1);
        Assert.True(Contains(withExif, "Exif"u8));

        var reencoded = processor.Reencode(withExif, ProfilePictureFormat.Jpeg, 512).Image.ToArray();

        Assert.False(Contains(reencoded, "Exif"u8));
        Assert.False(Contains(reencoded, "ICC_PROFILE"u8));
    }

    [Theory]
    [InlineData(ProfilePictureFormat.Png, SKEncodedImageFormat.Png)]
    [InlineData(ProfilePictureFormat.Webp, SKEncodedImageFormat.Webp)]
    public void Reencode_writes_no_colour_profile_or_metadata_chunk(ProfilePictureFormat format, SKEncodedImageFormat encoded)
    {
        var reencoded = processor.Reencode(TestImages.Encode(40, 40, encoded), format, 512).Image.ToArray();

        Assert.False(Contains(reencoded, "iCCP"u8));
        Assert.False(Contains(reencoded, "eXIf"u8));
        Assert.False(Contains(reencoded, "ICCP"u8));
        Assert.False(Contains(reencoded, "EXIF"u8));
    }

    private static byte[] WithExifOrientation(byte[] jpeg, byte orientation)
    {
        byte[] app1 =
        [
            0xFF, 0xE1, 0x00, 0x22,
            0x45, 0x78, 0x69, 0x66, 0x00, 0x00,
            0x4D, 0x4D, 0x00, 0x2A, 0x00, 0x00, 0x00, 0x08,
            0x00, 0x01,
            0x01, 0x12, 0x00, 0x03, 0x00, 0x00, 0x00, 0x01, 0x00, orientation, 0x00, 0x00,
            0x00, 0x00, 0x00, 0x00,
        ];

        return [.. jpeg.AsSpan(0, 2), .. app1, .. jpeg.AsSpan(2)];
    }

    private static bool Contains(byte[] bytes, ReadOnlySpan<byte> value) => bytes.AsSpan().IndexOf(value) >= 0;

    private static bool IsRed(SKColor color) => color.Red > 200 && color.Blue < 60;

    private static bool IsBlue(SKColor color) => color.Blue > 200 && color.Red < 60;
}