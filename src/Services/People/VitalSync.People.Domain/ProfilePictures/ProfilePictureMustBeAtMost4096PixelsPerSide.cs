using GaWeCodes.Thessera.Domain.Rules;

namespace VitalSync.People.Domain.ProfilePictures;

public sealed record ProfilePictureMustBeAtMost4096PixelsPerSide(int WidthInPixels, int HeightInPixels)
    : IDomainValidationRule
{
    public const int MaximumPixelsPerSide = 4096;

    public string Code => "profile-picture.too-many-pixels";

    public string? Target => nameof(WidthInPixels);

    public string Message => "A profile picture must be at most 4096 pixels on a side.";

    public bool IsInvalid() => WidthInPixels > MaximumPixelsPerSide || HeightInPixels > MaximumPixelsPerSide;
}
