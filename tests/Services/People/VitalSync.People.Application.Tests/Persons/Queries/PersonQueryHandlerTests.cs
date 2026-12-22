using NSubstitute;
using VitalSync.People.Application.Persons.Queries.GetPreferences;
using VitalSync.People.Application.Persons.Queries.GetProfile;
using VitalSync.People.Application.Persons.Queries.GetTimeZones;
using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Tests.Persons.Queries;

public sealed class PersonQueryHandlerTests
{
    private readonly IProfileStore profiles = Substitute.For<IProfileStore>();

    private readonly IPreferencesStore preferences = Substitute.For<IPreferencesStore>();

    [Fact]
    public async Task The_stored_profile_is_returned()
    {
        var personId = PersonId.New();
        var view = new ProfileView("Anna Muster", new DateOnly(1990, 5, 1), BiologicalSex.Female, Guid.NewGuid());
        profiles.FindAsync(personId, Arg.Any<CancellationToken>()).Returns(view);

        var result = await new GetProfileHandler(profiles).HandleAsync(
            new GetProfileQuery(personId),
            TestContext.Current.CancellationToken);

        Assert.Same(view, result.Value);
    }

    [Fact]
    public async Task A_missing_profile_is_not_found()
    {
        var result = await new GetProfileHandler(profiles).HandleAsync(
            new GetProfileQuery(PersonId.New()),
            TestContext.Current.CancellationToken);

        Assert.Equal("person.not_found", Assert.Single(result.Failures).Code);
    }

    [Fact]
    public async Task The_stored_preferences_are_returned()
    {
        var personId = PersonId.New();
        var view = new PreferencesView("Europe/Zurich", DayOfWeek.Monday);
        preferences.FindAsync(personId, Arg.Any<CancellationToken>()).Returns(view);

        var result = await new GetPreferencesHandler(preferences).HandleAsync(
            new GetPreferencesQuery(personId),
            TestContext.Current.CancellationToken);

        Assert.Same(view, result.Value);
    }

    [Fact]
    public async Task Missing_preferences_are_not_found()
    {
        var result = await new GetPreferencesHandler(preferences).HandleAsync(
            new GetPreferencesQuery(PersonId.New()),
            TestContext.Current.CancellationToken);

        Assert.Equal("person.not_found", Assert.Single(result.Failures).Code);
    }

    [Fact]
    public async Task The_time_zones_are_the_canonical_ones_with_their_former_names()
    {
        var result = await new GetTimeZonesHandler().HandleAsync(
            new GetTimeZonesQuery(),
            TestContext.Current.CancellationToken);

        Assert.Equal(CanonicalTimeZones.All.Select(zone => zone.Id), result.Value.Select(zone => zone.Id));
        Assert.Contains("Asia/Calcutta", result.Value.Single(zone => zone.Id == "Asia/Kolkata").Aliases);
    }
}
