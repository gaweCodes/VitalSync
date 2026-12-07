using GaWeCodes.Thessera.Domain.Rules;

namespace VitalSync.People.Domain.ProfilePictures;

public sealed record ProfilePictureMustBeSquare(int WidthInPixels, int HeightInPixels) : IDomainValidationRule
{
    public string Code => "profile-picture.not-square";

    public string? Target => nameof(WidthInPixels);

    public string Message => "A profile picture must be square.";

    public bool IsInvalid() => WidthInPixels < 1 || WidthInPixels != HeightInPixels;
}
