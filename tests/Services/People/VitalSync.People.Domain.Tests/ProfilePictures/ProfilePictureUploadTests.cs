using VitalSync.People.Domain.ProfilePictures;

namespace VitalSync.People.Domain.Tests.ProfilePictures;

public sealed class ProfilePictureUploadTests
{
    [Fact]
    public void A_square_picture_of_a_supported_format_up_to_two_megabytes_and_4096_pixels_is_accepted() =>
        Assert.Equal(
            ProfilePictureFormat.Webp,
            ProfilePictureUpload.From(ProfilePictureFormat.Webp, 2_097_152, 4096, 4096).Format);

    [Theory]
    [InlineData(0)]
    [InlineData(2_097_153)]
    public void An_upload_is_neither_empty_nor_larger_than_two_megabytes(long sizeInBytes) =>
        Assert.Equal(
            "profile-picture.size",
            Violations.CodeOf(() => ProfilePictureUpload.From(ProfilePictureFormat.Jpeg, sizeInBytes, 512, 512)));

    [Theory]
    [InlineData(512, 511)]
    [InlineData(0, 0)]
    public void An_upload_is_square(int width, int height) =>
        Assert.Equal(
            "profile-picture.not-square",
            Violations.CodeOf(() => ProfilePictureUpload.From(ProfilePictureFormat.Png, 1000, width, height)));

    [Fact]
    public void An_upload_is_at_most_4096_pixels_on_a_side() =>
        Assert.Equal(
            "profile-picture.too-many-pixels",
            Violations.CodeOf(() => ProfilePictureUpload.From(ProfilePictureFormat.Png, 1000, 4097, 4097)));

    [Fact]
    public void Every_broken_rule_of_an_upload_is_reported_at_once() =>
        Assert.Equal(
            [
                "profile-picture.format-unsupported",
                "profile-picture.size",
                "profile-picture.not-square",
                "profile-picture.too-many-pixels",
            ],
            Violations.CodesOf(() => ProfilePictureUpload.From((ProfilePictureFormat)3, 0, 5000, 300)));
}
