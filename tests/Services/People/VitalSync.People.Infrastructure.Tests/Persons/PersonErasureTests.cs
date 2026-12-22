using GaWeCodes.Thessera.Application.Cqrs;
using GaWeCodes.Thessera.Application.Persistence;
using GaWeCodes.Thessera.Application.Privacy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;
using VitalSync.People.Application.Identities.Commands.SignIn;
using VitalSync.People.Application.Measurements.Commands.RecordHeight;
using VitalSync.People.Application.Measurements.Commands.RemoveHeight;
using VitalSync.People.Application.Measurements.Queries.GetMeasurementHistory;
using VitalSync.People.Application.Persons.Commands.ChangeProfile;
using VitalSync.People.Application.Persons.Commands.ErasePerson;
using VitalSync.People.Application.Persons.Commands.RemovePerson;
using VitalSync.People.Application.Persons.Commands.SetPreferences;
using VitalSync.People.Application.Persons.Queries.GetPreferences;
using VitalSync.People.Application.Persons.Queries.GetProfile;
using VitalSync.People.Application.ProfilePictures.Commands.DeleteProfilePicture;
using VitalSync.People.Application.ProfilePictures.Commands.UploadProfilePicture;
using VitalSync.People.Application.ProfilePictures.Queries.GetProfilePicture;
using VitalSync.People.Domain.Measurements;
using VitalSync.People.Domain.Persons;
using VitalSync.People.Infrastructure.Persistence;
using VitalSync.People.Infrastructure.Tests.ProfilePictures;

namespace VitalSync.People.Infrastructure.Tests.Persons;

[Collection(SharedPeopleService.Name)]
public sealed class PersonErasureTests(PeopleService service)
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    [Fact]
    public async Task An_erased_person_leaves_no_row_no_readable_stream_and_no_key_behind()
    {
        Assert.SkipWhen(service.SkipReason is not null, service.SkipReason ?? string.Empty);
        var personId = await SignInAsync(Guid.NewGuid().ToString());
        Assert.True(await HasKeyAsync(personId));
        await service.SendAsync(new UploadProfilePictureCommand(personId, TestImages.Encode(64, 64, SKEncodedImageFormat.Png)));
        await service.SendAsync(new RecordHeightCommand(personId, 175, null));
        await service.WaitUntilAsync(new GetProfilePictureQuery(personId), _ => true);
        await service.WaitUntilAsync(new GetMeasurementHistoryQuery(personId), view => view.Heights.Count == 1);
        await service.WaitUntilAsync(new GetPreferencesQuery(personId), _ => true);

        var erased = await service.SendAsync(new ErasePersonCommand(personId));

        Assert.True(erased.IsSuccess);
        Assert.False(await HasKeyAsync(personId));
        await EventuallyAsync(() => NoWriteRowAsync(personId));
        Assert.Null(await LoadHistoryAsync(personId));
        await service.WaitUntilFailedAsync(new GetProfileQuery(personId));
        await service.WaitUntilFailedAsync(new GetPreferencesQuery(personId));
        await service.WaitUntilFailedAsync(new GetProfilePictureQuery(personId));
        await service.WaitUntilAsync(new GetMeasurementHistoryQuery(personId), view => view is { BodyWeights.Count: 0, Heights.Count: 0, DailyActivityLevels.Count: 0 });
        Assert.False(await service.ReadAsync(context => context.MeasurementEntries.AnyAsync(row => row.PersonId == personId.Value, TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task Erasing_or_removing_an_erased_person_again_succeeds()
    {
        Assert.SkipWhen(service.SkipReason is not null, service.SkipReason ?? string.Empty);
        var personId = await SignInAsync(Guid.NewGuid().ToString());
        Assert.True((await service.SendAsync(new ErasePersonCommand(personId))).IsSuccess);
        await EventuallyAsync(() => NoWriteRowAsync(personId));

        var erasedAgain = await service.SendAsync(new ErasePersonCommand(personId));
        var removedAgain = await service.SendAsync(new RemovePersonCommand(personId));

        Assert.True(erasedAgain.IsSuccess);
        Assert.True(removedAgain.IsSuccess);
    }

    [Fact]
    public async Task Commands_for_an_erased_person_end_in_the_expected_failure()
    {
        Assert.SkipWhen(service.SkipReason is not null, service.SkipReason ?? string.Empty);
        var personId = await SignInAsync(Guid.NewGuid().ToString());
        await service.SendAsync(new RecordHeightCommand(personId, 175, null));
        await service.WaitUntilAsync(new GetMeasurementHistoryQuery(personId), view => view.Heights.Count == 1);
        await service.SendAsync(new ErasePersonCommand(personId));
        await EventuallyAsync(() => NoWriteRowAsync(personId));
        await EventuallyAsync(async () => await LoadHistoryAsync(personId) is null);

        Assert.Equal("person.not_found", await FailureCodeAsync(new ChangeProfileCommand(personId, "Anna Muster", null, null)));
        Assert.Equal("person.not_found", await FailureCodeAsync(new SetPreferencesCommand(personId, "Europe/Zurich", DayOfWeek.Monday)));
        Assert.Equal(DataSubjectErasedException.FailureCode, await FailureCodeAsync(new RecordHeightCommand(personId, 176, null)));
        Assert.Equal("measurement.day.no-value", await FailureCodeAsync(new RemoveHeightCommand(personId, new DateOnly(2026, 1, 1))));
        Assert.Equal(DataSubjectErasedException.FailureCode, await FailureCodeAsync(new UploadProfilePictureCommand(personId, TestImages.Encode(64, 64, SKEncodedImageFormat.Png))));
        Assert.True((await service.SendAsync(new DeleteProfilePictureCommand(personId))).IsSuccess);
    }

    [Fact]
    public async Task Signing_in_again_after_erasure_maps_the_identity_to_a_new_person()
    {
        Assert.SkipWhen(service.SkipReason is not null, service.SkipReason ?? string.Empty);
        var subject = Guid.NewGuid().ToString();
        var personId = await SignInAsync(subject);
        await service.SendAsync(new ErasePersonCommand(personId));
        await EventuallyAsync(() => NoWriteRowAsync(personId));

        var again = await service.SendAsync(new SignInCommand(PeopleService.Issuer, subject, "Anna Muster"));

        Assert.True(again.IsSuccess);
        Assert.NotNull(again.Value.PersonId);
        Assert.NotEqual(personId, again.Value.PersonId.Value);
    }

    private async Task<PersonId> SignInAsync(string subject)
    {
        var signedIn = await service.SendAsync(new SignInCommand(PeopleService.Issuer, subject, "Anna Muster"));
        Assert.True(signedIn.IsSuccess);
        var personId = signedIn.Value.PersonId ?? throw new InvalidOperationException("The first sign-in mapped no person.");
        await service.WaitUntilAsync(new GetProfileQuery(personId), _ => true);
        return personId;
    }

    private async Task<string> FailureCodeAsync(ICommand command)
    {
        var result = await service.SendAsync(command);
        Assert.True(result.IsFailure);
        return Assert.Single(result.Failures).Code;
    }

    private async Task<string> FailureCodeAsync<TResult>(ICommand<TResult> command)
        where TResult : notnull
    {
        var result = await service.SendAsync(command);
        Assert.True(result.IsFailure);
        return Assert.Single(result.Failures).Code;
    }

    private async Task<bool> HasKeyAsync(PersonId personId)
    {
        using var scope = service.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IDataSubjectKeyCheck>()
            .HasKeyAsync(personId, TestContext.Current.CancellationToken);
    }

    private async Task<bool> NoWriteRowAsync(PersonId personId)
    {
        using var scope = service.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<PeopleWriteDbContext>();
        var cancellationToken = TestContext.Current.CancellationToken;
        return !await context.Persons.AnyAsync(state => state.Id == personId, cancellationToken)
            && !await context.AuthenticatedIdentities.AnyAsync(state => state.PersonId == personId, cancellationToken)
            && !await context.ProfilePictures.AnyAsync(state => state.Id == personId, cancellationToken);
    }

    private async Task<MeasurementHistory?> LoadHistoryAsync(PersonId personId)
    {
        using var scope = service.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IRepository<MeasurementHistory, PersonId>>()
            .GetByIdAsync(personId, TestContext.Current.CancellationToken);
    }

    private static async Task EventuallyAsync(Func<Task<bool>> condition)
    {
        var deadline = DateTimeOffset.UtcNow + Patience;
        while (!await condition())
        {
            if (DateTimeOffset.UtcNow > deadline)
            {
                Assert.Fail($"The erasure did not take effect within {Patience}.");
            }

            await Task.Delay(TimeSpan.FromMilliseconds(100), TestContext.Current.CancellationToken);
        }
    }
}