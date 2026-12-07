using GaWeCodes.Thessera.Domain.Aggregates;
using GaWeCodes.Thessera.Domain.Naming;
using GaWeCodes.Thessera.Domain.Rules;
using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Domain.ProfilePictures;

[AggregateName("profile-picture")]
public sealed class ProfilePicture : AggregateRoot<PersonId, ProfilePictureState>
{
    private ProfilePicture() : base(ProfilePictureState.Empty)
    {
    }

    public ProfilePictureId PictureId => new(State.PictureId);

    public ProfilePictureFormat Format => State.Format;

    public ReadOnlyMemory<byte> Image => State.Image;

    public static ProfilePicture Upload(
        PersonId personId,
        ProfilePictureId pictureId,
        ProfilePictureFormat format,
        ReadOnlyMemory<byte> image)
    {
        RuleChecker.CheckAllValidationRules([new PersonIdMustNotBeEmpty(personId), .. ImageRules(pictureId, format, image)]);
        var picture = new ProfilePicture();
        picture.RaiseEvent(new ProfilePictureUploaded(personId, pictureId.Value, format, image));
        return picture;
    }

    public void Replace(ProfilePictureId pictureId, ProfilePictureFormat format, ReadOnlyMemory<byte> image)
    {
        RuleChecker.CheckAllValidationRules(ImageRules(pictureId, format, image));
        RaiseEvent(new ProfilePictureUploaded(Id, pictureId.Value, format, image));
    }

    public void Delete() => RaiseEvent(new ProfilePictureDeleted(Id));

    private static IDomainValidationRule[] ImageRules(
        ProfilePictureId pictureId,
        ProfilePictureFormat format,
        ReadOnlyMemory<byte> image) =>
    [
        new ProfilePictureIdMustNotBeEmpty(pictureId),
        new ProfilePictureFormatMustBeSupported(format),
        new ProfilePictureMustBeAtMostTwoMegabytes(image.Length),
    ];
}
