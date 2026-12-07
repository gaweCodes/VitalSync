using GaWeCodes.Thessera.Application.Results;
using NSubstitute;
using VitalSync.People.Application.ProfilePictures.Queries.GetProfilePicture;
using VitalSync.People.Domain.Persons;
using VitalSync.People.Domain.ProfilePictures;

namespace VitalSync.People.Application.Tests.ProfilePictures.Queries;

public sealed class GetProfilePictureHandlerTests
{
    private readonly IProfilePictureStore store = Substitute.For<IProfilePictureStore>();

    [Fact]
    public async Task The_stored_picture_is_returned()
    {
        var personId = PersonId.New();
        var view = new ProfilePictureView(new byte[] { 1 }, ProfilePictureFormat.Webp, Guid.NewGuid());
        store.FindAsync(personId, Arg.Any<CancellationToken>()).Returns(view);

        var result = await new GetProfilePictureHandler(store).HandleAsync(
            new GetProfilePictureQuery(personId),
            TestContext.Current.CancellationToken);

        Assert.Same(view, result.Value);
    }

    [Fact]
    public async Task A_missing_picture_is_not_found()
    {
        var result = await new GetProfilePictureHandler(store).HandleAsync(
            new GetProfilePictureQuery(PersonId.New()),
            TestContext.Current.CancellationToken);

        var failure = Assert.Single(result.Failures);
        Assert.Equal("profile-picture.not_found", failure.Code);
        Assert.Equal(FailureCategory.NotFound, failure.Category);
    }
}
