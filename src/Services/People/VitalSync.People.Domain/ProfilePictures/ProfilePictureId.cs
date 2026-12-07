namespace VitalSync.People.Domain.ProfilePictures;

public readonly record struct ProfilePictureId(Guid Value)
{
    public bool IsEmpty => Value == Guid.Empty;

    public static ProfilePictureId New() => new(Guid.NewGuid());
}
