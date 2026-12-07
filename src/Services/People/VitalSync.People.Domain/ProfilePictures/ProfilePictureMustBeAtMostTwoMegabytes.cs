using GaWeCodes.Thessera.Domain.Rules;

namespace VitalSync.People.Domain.ProfilePictures;

public sealed record ProfilePictureMustBeAtMostTwoMegabytes(long SizeInBytes) : IDomainValidationRule
{
    public const long MaximumSizeInBytes = 2 * 1024 * 1024;

    public string Code => "profile-picture.size";

    public string? Target => nameof(SizeInBytes);

    public string Message => "A profile picture must not be empty and must be at most 2 MB.";

    public bool IsInvalid() => SizeInBytes is < 1 or > MaximumSizeInBytes;
}
