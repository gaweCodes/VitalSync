using GaWeCodes.Thessera.Domain.Rules;

namespace VitalSync.People.Domain.ProfilePictures;

public sealed record ProfilePictureUpload
{
    private ProfilePictureUpload(ProfilePictureFormat format) => Format = format;

    public ProfilePictureFormat Format { get; }

    public static ProfilePictureUpload From(
        ProfilePictureFormat format,
        long sizeInBytes,
        int widthInPixels,
        int heightInPixels)
    {
        RuleChecker.CheckAllValidationRules(
            new ProfilePictureFormatMustBeSupported(format),
            new ProfilePictureMustBeAtMostTwoMegabytes(sizeInBytes),
            new ProfilePictureMustBeSquare(widthInPixels, heightInPixels),
            new ProfilePictureMustBeAtMost4096PixelsPerSide(widthInPixels, heightInPixels));
        return new ProfilePictureUpload(format);
    }
}
