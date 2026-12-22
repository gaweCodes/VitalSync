using Microsoft.EntityFrameworkCore;
using SkiaSharp;
using VitalSync.People.Application.Measurements.Commands.RecordHeight;
using VitalSync.People.Application.Measurements.Queries.GetMeasurementHistory;
using VitalSync.People.Application.Persons.Commands.RemovePerson;
using VitalSync.People.Application.Persons.Queries.GetPreferences;
using VitalSync.People.Application.Persons.Queries.GetProfile;
using VitalSync.People.Application.ProfilePictures.Commands.UploadProfilePicture;
using VitalSync.People.Application.ProfilePictures.Queries.GetProfilePicture;
using VitalSync.People.Infrastructure.Tests.ProfilePictures;

namespace VitalSync.People.Infrastructure.Tests.Persons;

[Collection(SharedPeopleService.Name)]
public sealed class PersonRemovalTests(PeopleService service)
{
    [Fact]
    public async Task A_removed_person_leaves_no_row_in_any_read_model()
    {
        Assert.SkipWhen(service.SkipReason is not null, service.SkipReason ?? string.Empty);
        var personId = await service.SignInAsync();
        await service.SendAsync(new UploadProfilePictureCommand(personId, TestImages.Encode(64, 64, SKEncodedImageFormat.Png)));
        await service.SendAsync(new RecordHeightCommand(personId, 175, null));
        await service.WaitUntilAsync(new GetProfilePictureQuery(personId), _ => true);
        await service.WaitUntilAsync(new GetMeasurementHistoryQuery(personId), view => view.Heights.Count == 1);
        await service.WaitUntilAsync(new GetPreferencesQuery(personId), _ => true);

        var removed = await service.SendAsync(new RemovePersonCommand(personId));

        Assert.True(removed.IsSuccess);
        await service.WaitUntilFailedAsync(new GetProfileQuery(personId));
        await service.WaitUntilFailedAsync(new GetPreferencesQuery(personId));
        await service.WaitUntilFailedAsync(new GetProfilePictureQuery(personId));
        await service.WaitUntilAsync(new GetMeasurementHistoryQuery(personId), view => view is { BodyWeights.Count: 0, Heights.Count: 0, DailyActivityLevels.Count: 0 });
        Assert.False(await service.ReadAsync(context => context.MeasurementEntries.AnyAsync(row => row.PersonId == personId.Value, TestContext.Current.CancellationToken)));
        Assert.False(await service.ReadAsync(context => context.MeasurementHistories.AnyAsync(row => row.PersonId == personId.Value, TestContext.Current.CancellationToken)));
    }
}