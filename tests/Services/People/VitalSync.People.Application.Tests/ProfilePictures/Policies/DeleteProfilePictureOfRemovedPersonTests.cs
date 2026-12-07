using VitalSync.People.Application.ProfilePictures.Commands.DeleteProfilePicture;
using VitalSync.People.Application.ProfilePictures.Policies;
using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Tests.ProfilePictures.Policies;

public sealed class DeleteProfilePictureOfRemovedPersonTests
{
    [Fact]
    public void A_removed_person_has_its_profile_picture_deleted()
    {
        var personId = PersonId.New();

        var commands = new DeleteProfilePictureOfRemovedPerson().Decide(new PersonRemoved(personId, []), Metadata.Any);

        Assert.Equal(new DeleteProfilePictureCommand(personId), Assert.Single(commands));
    }
}
