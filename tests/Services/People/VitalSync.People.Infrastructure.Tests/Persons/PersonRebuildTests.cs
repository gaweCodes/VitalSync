using GaWeCodes.Thessera.Persistence.EfCore.ReadModels;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VitalSync.People.Application.Persons.Commands.ChangeProfile;
using VitalSync.People.Application.Persons.Commands.SetPreferences;
using VitalSync.People.Application.Persons.Queries.GetPreferences;
using VitalSync.People.Application.Persons.Queries.GetProfile;
using VitalSync.People.Domain.Persons;
using VitalSync.People.Infrastructure.Persistence;

namespace VitalSync.People.Infrastructure.Tests.Persons;

[Collection(SharedPeopleService.Name)]
public sealed class PersonRebuildTests(PeopleService service)
{
    [Fact]
    public async Task A_rebuild_restores_a_lost_profile_and_lost_preferences_from_the_write_side()
    {
        Assert.SkipWhen(service.SkipReason is not null, service.SkipReason ?? string.Empty);
        var personId = await service.SignInAsync();
        await service.WaitUntilAsync(new GetProfileQuery(personId), _ => true);
        await service.SendAsync(new ChangeProfileCommand(personId, "Rita Rebuild", new DateOnly(1985, 2, 3), BiologicalSex.Female));
        await service.SendAsync(new SetPreferencesCommand(personId, "Asia/Tokyo", DayOfWeek.Saturday));
        await service.WaitUntilAsync(new GetProfileQuery(personId), view => view.DisplayName == "Rita Rebuild");
        await service.WaitUntilAsync(new GetPreferencesQuery(personId), view => view.TimeZone == "Asia/Tokyo");
        await service.ReadAsync(context => context.Profiles
            .Where(row => row.PersonId == personId.Value)
            .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.DisplayName, "Verfaelscht"), TestContext.Current.CancellationToken));
        await service.ReadAsync(context => context.Preferences
            .Where(row => row.PersonId == personId.Value)
            .ExecuteDeleteAsync(TestContext.Current.CancellationToken));

        await service.Services
            .GetRequiredService<StateStoredReadModelRebuildRunner<PeopleWriteDbContext>>()
            .RebuildWithoutDowntimeAsync<Person, PersonId, PersonState>(TestContext.Current.CancellationToken);

        var profile = await service.SendAsync(new GetProfileQuery(personId));
        Assert.Equal(new ProfileView("Rita Rebuild", new DateOnly(1985, 2, 3), BiologicalSex.Female, null), profile.Value);
        var preferences = await service.SendAsync(new GetPreferencesQuery(personId));
        Assert.Equal("Asia/Tokyo", preferences.Value.TimeZone);
        Assert.Equal(DayOfWeek.Saturday, preferences.Value.FirstDayOfWeek);
    }
}