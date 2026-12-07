using VitalSync.People.Application.Measurements.Commands;
using VitalSync.People.Application.Persons.Commands.ChangeProfile;
using VitalSync.People.Application.Persons.Commands.SetPreferences;
using VitalSync.People.Application.Persons.Queries.GetPreferences;
using VitalSync.People.Application.Persons.Queries.GetProfile;
using VitalSync.People.Domain.Persons;
using Microsoft.Extensions.DependencyInjection;

namespace VitalSync.People.Infrastructure.Tests.Persons;

[Collection(SharedPeopleService.Name)]
public sealed class PersonReadModelTests(PeopleService service)
{
    [Fact]
    public async Task A_first_sign_in_projects_the_profile_and_the_default_preferences()
    {
        Assert.SkipWhen(service.SkipReason is not null, service.SkipReason ?? string.Empty);

        var personId = await service.SignInAsync("Anna Muster");

        var profile = await service.WaitUntilAsync(new GetProfileQuery(personId), _ => true);
        Assert.Equal("Anna Muster", profile.DisplayName);
        Assert.Null(profile.DateOfBirth);
        Assert.Null(profile.ProfilePictureVersion);
        var preferences = await service.WaitUntilAsync(new GetPreferencesQuery(personId), _ => true);
        Assert.Equal("Europe/Zurich", preferences.TimeZone);
        Assert.Equal(DayOfWeek.Monday, preferences.FirstDayOfWeek);
    }

    [Fact]
    public async Task A_changed_profile_reaches_the_profile_view()
    {
        Assert.SkipWhen(service.SkipReason is not null, service.SkipReason ?? string.Empty);
        var personId = await service.SignInAsync();
        await service.WaitUntilAsync(new GetProfileQuery(personId), _ => true);

        var changed = await service.SendAsync(
            new ChangeProfileCommand(personId, "Anna Beispiel", new DateOnly(1990, 4, 1), BiologicalSex.Female));

        Assert.True(changed.IsSuccess);
        var profile = await service.WaitUntilAsync(new GetProfileQuery(personId), view => view.DisplayName == "Anna Beispiel");
        Assert.Equal(new DateOnly(1990, 4, 1), profile.DateOfBirth);
        Assert.Equal(BiologicalSex.Female, profile.BiologicalSex);
    }

    [Fact]
    public async Task Set_preferences_reach_the_preferences_view_and_the_time_zone_lookup()
    {
        Assert.SkipWhen(service.SkipReason is not null, service.SkipReason ?? string.Empty);
        var personId = await service.SignInAsync();
        await service.WaitUntilAsync(new GetPreferencesQuery(personId), _ => true);

        var set = await service.SendAsync(new SetPreferencesCommand(personId, "America/New_York", DayOfWeek.Sunday));

        Assert.True(set.IsSuccess);
        var preferences = await service.WaitUntilAsync(
            new GetPreferencesQuery(personId),
            view => view.TimeZone == "America/New_York");
        Assert.Equal(DayOfWeek.Sunday, preferences.FirstDayOfWeek);
        using var scope = service.Services.CreateScope();
        var timeZones = scope.ServiceProvider.GetRequiredService<IPersonTimeZones>();
        Assert.Equal("America/New_York", await timeZones.FindAsync(personId, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task The_display_name_is_stored_encrypted_in_the_write_database()
    {
        Assert.SkipWhen(service.SkipReason is not null, service.SkipReason ?? string.Empty);

        var personId = await service.SignInAsync("Klartext Name");
        await service.WaitUntilAsync(new GetProfileQuery(personId), _ => true);

        var stored = await service.StoredDisplayNameAsync(personId);
        var text = Assert.IsType<string>(stored);
        Assert.DoesNotContain("Klartext", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_unknown_person_has_no_profile()
    {
        Assert.SkipWhen(service.SkipReason is not null, service.SkipReason ?? string.Empty);

        var result = await service.SendAsync(new GetProfileQuery(PersonId.New()));

        Assert.True(result.IsFailure);
    }
}