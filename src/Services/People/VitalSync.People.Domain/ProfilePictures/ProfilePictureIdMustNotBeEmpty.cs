using GaWeCodes.Thessera.Domain.Rules;

namespace VitalSync.People.Domain.ProfilePictures;

public sealed record ProfilePictureIdMustNotBeEmpty(ProfilePictureId ProfilePictureId) : IDomainValidationRule
{
    public string Code => "profile-picture.id-empty";

    public string? Target => nameof(ProfilePictureId);

    public string Message => "A profile picture identifier must not be empty.";

    public bool IsInvalid() => ProfilePictureId.IsEmpty;
}
