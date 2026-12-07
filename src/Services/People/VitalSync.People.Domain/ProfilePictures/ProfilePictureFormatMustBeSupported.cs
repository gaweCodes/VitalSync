using GaWeCodes.Thessera.Domain.Rules;

namespace VitalSync.People.Domain.ProfilePictures;

public sealed record ProfilePictureFormatMustBeSupported(ProfilePictureFormat Format) : IDomainValidationRule
{
    public string Code => "profile-picture.format-unsupported";

    public string? Target => nameof(Format);

    public string Message => "A profile picture must be a JPEG, PNG or WebP image.";

    public bool IsInvalid() => !Enum.IsDefined(Format);
}
