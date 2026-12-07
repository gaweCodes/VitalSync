using VitalSync.People.Domain.Persons;
using VitalSync.People.Domain.ProfilePictures;

namespace VitalSync.People.Domain.Tests.ProfilePictures;

public sealed class ProfilePictureTests
{
    private static readonly PersonId PersonId = PersonId.New();
    private static readonly byte[] FirstImage = [1, 2, 3];
    private static readonly byte[] SecondImage = [4, 5];

    [Fact]
    public void An_uploaded_picture_belongs_to_its_person_and_carries_its_image()
    {
        var pictureId = ProfilePictureId.New();

        var picture = ProfilePicture.Upload(PersonId, pictureId, ProfilePictureFormat.Png, FirstImage);

        Assert.Equal(PersonId, picture.Id);
        Assert.Equal(pictureId, picture.PictureId);
        Assert.Equal(ProfilePictureFormat.Png, picture.Format);
        Assert.Equal(FirstImage, picture.Image.ToArray());
        var uploaded = Assert.IsType<ProfilePictureUploaded>(Assert.Single(picture.DomainEvents));
        Assert.Equal(PersonId, uploaded.PersonId);
        Assert.Equal(pictureId.Value, uploaded.PictureId);
        Assert.Equal(FirstImage, uploaded.Image.ToArray());
    }

    [Fact]
    public void Replacing_the_picture_keeps_the_person_and_takes_the_new_picture_id_and_image()
    {
        var picture = ProfilePicture.Upload(PersonId, ProfilePictureId.New(), ProfilePictureFormat.Png, FirstImage);
        var pictureId = ProfilePictureId.New();

        picture.Replace(pictureId, ProfilePictureFormat.Webp, SecondImage);

        Assert.Equal(PersonId, picture.Id);
        Assert.Equal(pictureId, picture.PictureId);
        Assert.Equal(ProfilePictureFormat.Webp, picture.Format);
        Assert.Equal(SecondImage, picture.Image.ToArray());
        var uploaded = Assert.IsType<ProfilePictureUploaded>(picture.DomainEvents.Last());
        Assert.Equal(PersonId, uploaded.PersonId);
    }

    [Fact]
    public void Deleting_the_picture_names_only_the_person()
    {
        var picture = ProfilePicture.Upload(PersonId, ProfilePictureId.New(), ProfilePictureFormat.Jpeg, FirstImage);

        picture.Delete();

        Assert.Equal(new ProfilePictureDeleted(PersonId), picture.DomainEvents.Last());
    }

    [Fact]
    public void Every_broken_rule_of_an_upload_is_reported_at_once() =>
        Assert.Equal(
            [
                "person.id.empty",
                "profile-picture.id-empty",
                "profile-picture.format-unsupported",
                "profile-picture.size",
            ],
            Violations.CodesOf(() => ProfilePicture.Upload(default, default, (ProfilePictureFormat)3, ReadOnlyMemory<byte>.Empty)));

    [Fact]
    public void A_replacement_larger_than_two_megabytes_is_rejected()
    {
        var picture = ProfilePicture.Upload(PersonId, ProfilePictureId.New(), ProfilePictureFormat.Jpeg, FirstImage);

        Assert.Equal(
            "profile-picture.size",
            Violations.CodeOf(() => picture.Replace(ProfilePictureId.New(), ProfilePictureFormat.Jpeg, new byte[2_097_153])));
    }
}
