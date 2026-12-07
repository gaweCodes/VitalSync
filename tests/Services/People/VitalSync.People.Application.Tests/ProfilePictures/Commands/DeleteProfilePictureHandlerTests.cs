using GaWeCodes.Thessera.Application.Persistence;
using NSubstitute;
using VitalSync.People.Application.ProfilePictures.Commands.DeleteProfilePicture;
using VitalSync.People.Domain.Persons;
using VitalSync.People.Domain.ProfilePictures;

namespace VitalSync.People.Application.Tests.ProfilePictures.Commands;

public sealed class DeleteProfilePictureHandlerTests
{
    private readonly IRepository<ProfilePicture, PersonId> repository =
        Substitute.For<IRepository<ProfilePicture, PersonId>>();

    [Fact]
    public async Task Deleting_a_picture_raises_the_deletion_and_removes_it()
    {
        var personId = PersonId.New();
        var picture = ProfilePicture.Upload(personId, ProfilePictureId.New(), ProfilePictureFormat.Png, new byte[] { 1 });
        repository.GetByIdAsync(personId, Arg.Any<CancellationToken>()).Returns(picture);

        var result = await new DeleteProfilePictureHandler(repository).HandleAsync(
            new DeleteProfilePictureCommand(personId),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(
            new ProfilePictureDeleted(personId),
            Assert.Single(picture.DomainEvents.OfType<ProfilePictureDeleted>()));
        await repository.Received(1).RemoveAsync(picture, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Deleting_a_missing_picture_succeeds()
    {
        var result = await new DeleteProfilePictureHandler(repository).HandleAsync(
            new DeleteProfilePictureCommand(PersonId.New()),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        await repository.DidNotReceive().RemoveAsync(Arg.Any<ProfilePicture>(), Arg.Any<CancellationToken>());
    }
}
