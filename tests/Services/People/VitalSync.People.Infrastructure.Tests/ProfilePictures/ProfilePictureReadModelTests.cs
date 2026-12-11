using GaWeCodes.Thessera.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;
using VitalSync.People.Application.Persons.Queries.GetProfile;
using VitalSync.People.Application.ProfilePictures.Commands.DeleteProfilePicture;
using VitalSync.People.Application.ProfilePictures.Commands.UploadProfilePicture;
using VitalSync.People.Application.ProfilePictures.Queries.GetProfilePicture;
using VitalSync.People.Domain.Persons;
using VitalSync.People.Domain.ProfilePictures;
using VitalSync.People.Infrastructure.Persistence;
using VitalSync.People.Infrastructure.ProfilePictures.ReadModels;

namespace VitalSync.People.Infrastructure.Tests.ProfilePictures;

[Collection(SharedPeopleService.Name)]
public sealed class ProfilePictureReadModelTests(PeopleService service)
{
    [Fact]
    public async Task An_uploaded_picture_is_served_reencoded_and_versions_the_profile()
    {
        Assert.SkipWhen(service.SkipReason is not null, service.SkipReason ?? string.Empty);
        var personId = await service.SignInAsync();

        var uploaded = await service.SendAsync(
            new UploadProfilePictureCommand(personId, TestImages.Encode(1024, 1024, SKEncodedImageFormat.Png)));

        Assert.True(uploaded.IsSuccess);
        var picture = await service.WaitUntilAsync(new GetProfilePictureQuery(personId), _ => true);
        Assert.Equal(ProfilePictureFormat.Png, picture.Format);
        using var decoded = SKBitmap.Decode(picture.Image.ToArray());
        Assert.Equal(512, decoded.Width);
        var profile = await service.WaitUntilAsync(new GetProfileQuery(personId), _ => true);
        Assert.Equal(picture.Version, profile.ProfilePictureVersion);
    }

    [Fact]
    public async Task A_replaced_picture_gets_a_new_version()
    {
        Assert.SkipWhen(service.SkipReason is not null, service.SkipReason ?? string.Empty);
        var personId = await service.SignInAsync();
        await service.SendAsync(new UploadProfilePictureCommand(personId, TestImages.Encode(64, 64, SKEncodedImageFormat.Png)));
        var first = await service.WaitUntilAsync(new GetProfilePictureQuery(personId), _ => true);

        var replaced = await service.SendAsync(
            new UploadProfilePictureCommand(personId, TestImages.Encode(64, 64, SKEncodedImageFormat.Jpeg)));

        Assert.True(replaced.IsSuccess);
        var second = await service.WaitUntilAsync(new GetProfilePictureQuery(personId), view => view.Version != first.Version);
        Assert.Equal(ProfilePictureFormat.Jpeg, second.Format);
    }

    [Fact]
    public async Task A_deleted_picture_is_gone_from_both_views()
    {
        Assert.SkipWhen(service.SkipReason is not null, service.SkipReason ?? string.Empty);
        var personId = await service.SignInAsync();
        await service.SendAsync(new UploadProfilePictureCommand(personId, TestImages.Encode(64, 64, SKEncodedImageFormat.Webp)));
        await service.WaitUntilAsync(new GetProfilePictureQuery(personId), _ => true);

        var deleted = await service.SendAsync(new DeleteProfilePictureCommand(personId));

        Assert.True(deleted.IsSuccess);
        await service.WaitUntilFailedAsync(new GetProfilePictureQuery(personId));
        var profile = await service.WaitUntilAsync(new GetProfileQuery(personId), view => view.ProfilePictureVersion is null);
        Assert.Null(profile.ProfilePictureVersion);
    }

    [Fact]
    public async Task An_image_in_an_unsupported_format_is_rejected()
    {
        Assert.SkipWhen(service.SkipReason is not null, service.SkipReason ?? string.Empty);
        var personId = await service.SignInAsync();

        var uploaded = await service.SendAsync(new UploadProfilePictureCommand(personId, "GIF89a"u8.ToArray()));

        Assert.True(uploaded.IsFailure);
        Assert.Equal("profile-picture.format-unsupported", Assert.Single(uploaded.Failures).Code);
    }

    [Fact]
    public async Task A_rebuild_restores_a_lost_picture_from_the_write_side()
    {
        Assert.SkipWhen(service.SkipReason is not null, service.SkipReason ?? string.Empty);
        var personId = await service.SignInAsync();
        await service.SendAsync(new UploadProfilePictureCommand(personId, TestImages.Encode(64, 64, SKEncodedImageFormat.Png)));
        var before = await service.WaitUntilAsync(new GetProfilePictureQuery(personId), _ => true);
        await service.ReadAsync(context => context.ProfilePictures
            .Where(row => row.PersonId == personId.Value)
            .ExecuteDeleteAsync(TestContext.Current.CancellationToken));

        await service.Services.RebuildPeopleReadModelsAsync(TestContext.Current.CancellationToken);

        var after = await service.SendAsync(new GetProfilePictureQuery(personId));
        Assert.True(after.IsSuccess);
        Assert.Equal(before.Version, after.Value.Version);
        Assert.Equal(before.Image.ToArray(), after.Value.Image.ToArray());
    }

    [Fact]
    public async Task A_stale_deletion_keeps_a_newer_picture()
    {
        Assert.SkipWhen(service.SkipReason is not null, service.SkipReason ?? string.Empty);
        var personId = PersonId.New();
        await ProjectAsync(projection => projection.HandleAsync(
            new ProfilePictureUploaded(personId, Guid.NewGuid(), ProfilePictureFormat.Png, new byte[] { 1, 2, 3 }),
            TestMetadata.For<ProfilePicture>(personId, 3),
            TestContext.Current.CancellationToken));

        await ProjectAsync(projection => projection.HandleAsync(
            new ProfilePictureDeleted(personId),
            TestMetadata.For<ProfilePicture>(personId, 2),
            TestContext.Current.CancellationToken));

        Assert.True(await service.ReadAsync(context => context.ProfilePictures
            .AnyAsync(row => row.PersonId == personId.Value, TestContext.Current.CancellationToken)));
    }

    private async Task ProjectAsync(Func<ProfilePictureProjection, Task> project)
    {
        using var scope = service.Services.CreateScope();
        await project(new ProfilePictureProjection(scope.ServiceProvider.GetRequiredService<PeopleReadDbContext>()));
    }
}