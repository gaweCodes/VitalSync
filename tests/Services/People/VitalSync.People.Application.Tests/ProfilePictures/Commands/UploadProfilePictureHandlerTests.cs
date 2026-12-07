using GaWeCodes.Thessera.Application.Persistence;
using GaWeCodes.Thessera.Application.Results;
using GaWeCodes.Thessera.Domain.Rules;
using NSubstitute;
using VitalSync.People.Application.ProfilePictures.Commands.UploadProfilePicture;
using VitalSync.People.Domain.Persons;
using VitalSync.People.Domain.ProfilePictures;

namespace VitalSync.People.Application.Tests.ProfilePictures.Commands;

public sealed class UploadProfilePictureHandlerTests
{
    private static readonly ReadOnlyMemory<byte> Uploaded = new byte[] { 1, 2, 3 };
    private static readonly ReadOnlyMemory<byte> Reencoded = new byte[] { 9, 8 };

    private readonly IRepository<ProfilePicture, PersonId> repository =
        Substitute.For<IRepository<ProfilePicture, PersonId>>();

    private readonly IProfilePictureProcessor processor = Substitute.For<IProfilePictureProcessor>();

    [Fact]
    public async Task A_first_upload_stores_the_reencoded_picture()
    {
        var personId = PersonId.New();
        Inspected(new InspectedProfilePicture(ProfilePictureFormat.Png, 1024, 1024));
        ProfilePicture? added = null;
        await repository.AddAsync(Arg.Do<ProfilePicture>(picture => added = picture), Arg.Any<CancellationToken>());

        var result = await UploadAsync(personId);

        Assert.True(result.IsSuccess);
        processor.Received(1).Reencode(Arg.Any<ReadOnlyMemory<byte>>(), ProfilePictureFormat.Png, 512);
        Assert.NotNull(added);
        Assert.Equal(personId, added.Id);
        Assert.Equal(ProfilePictureFormat.Png, added.Format);
        Assert.Equal(Reencoded.ToArray(), added.Image.ToArray());
    }

    [Fact]
    public async Task A_new_upload_replaces_the_existing_picture_with_a_new_version()
    {
        var personId = PersonId.New();
        var existing = ProfilePicture.Upload(personId, ProfilePictureId.New(), ProfilePictureFormat.Jpeg, new byte[] { 7 });
        var previousVersion = existing.PictureId;
        repository.GetByIdAsync(personId, Arg.Any<CancellationToken>()).Returns(existing);
        Inspected(new InspectedProfilePicture(ProfilePictureFormat.Png, 1024, 1024));

        var result = await UploadAsync(personId);

        Assert.True(result.IsSuccess);
        Assert.NotEqual(previousVersion, existing.PictureId);
        Assert.Equal(Reencoded.ToArray(), existing.Image.ToArray());
        await repository.DidNotReceive().AddAsync(Arg.Any<ProfilePicture>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_picture_that_breaks_a_rule_is_never_reencoded()
    {
        Inspected(new InspectedProfilePicture(ProfilePictureFormat.Png, 1024, 768));

        var exception = await Assert.ThrowsAsync<DomainValidationException>(() => UploadAsync(PersonId.New()));

        Assert.Equal("profile-picture.not-square", Assert.Single(exception.Violations).Code);
        processor.DidNotReceive().Reencode(
            Arg.Any<ReadOnlyMemory<byte>>(),
            Arg.Any<ProfilePictureFormat>(),
            Arg.Any<int>());
    }

    [Fact]
    public async Task Bytes_that_are_no_recognisable_picture_are_rejected()
    {
        Inspected(null);

        var result = await UploadAsync(PersonId.New());

        Assert.Equal("profile-picture.format-unsupported", Assert.Single(result.Failures).Code);
        processor.DidNotReceive().Reencode(
            Arg.Any<ReadOnlyMemory<byte>>(),
            Arg.Any<ProfilePictureFormat>(),
            Arg.Any<int>());
    }

    private void Inspected(InspectedProfilePicture? inspected)
    {
        processor.Inspect(Arg.Any<ReadOnlyMemory<byte>>()).Returns(inspected);
        processor.Reencode(Arg.Any<ReadOnlyMemory<byte>>(), Arg.Any<ProfilePictureFormat>(), Arg.Any<int>())
            .Returns(callInfo => new ReencodedProfilePicture(callInfo.ArgAt<ProfilePictureFormat>(1), Reencoded));
    }

    private Task<Result> UploadAsync(PersonId personId) =>
        new UploadProfilePictureHandler(repository, processor).HandleAsync(
            new UploadProfilePictureCommand(personId, Uploaded),
            TestContext.Current.CancellationToken);
}
