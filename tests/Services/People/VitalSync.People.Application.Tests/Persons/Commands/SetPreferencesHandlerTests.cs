using GaWeCodes.Thessera.Application.Persistence;
using NSubstitute;
using VitalSync.People.Application.Persons.Commands.SetPreferences;
using VitalSync.People.Domain.Identities;
using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Tests.Persons.Commands;

public sealed class SetPreferencesHandlerTests
{
    private static readonly AuthenticatedIdentityKey Pseudonym = new("1:3q2-7Pv0aZ");

    private readonly IRepository<Person, PersonId> repository = Substitute.For<IRepository<Person, PersonId>>();

    [Fact]
    public async Task Setting_the_preferences_changes_the_time_zone_and_the_first_day_of_the_week()
    {
        var person = Person.Create(PersonId.New(), DisplayName.From("Anna Muster"), Pseudonym);
        repository.GetByIdAsync(person.Id, Arg.Any<CancellationToken>()).Returns(person);

        var result = await new SetPreferencesHandler(repository).HandleAsync(
            new SetPreferencesCommand(person.Id, "America/New_York", DayOfWeek.Sunday),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal("America/New_York", person.TimeZone);
        Assert.Equal(DayOfWeek.Sunday, person.FirstDayOfWeek);
    }

    [Fact]
    public async Task Setting_the_preferences_of_a_missing_person_is_not_found()
    {
        var result = await new SetPreferencesHandler(repository).HandleAsync(
            new SetPreferencesCommand(PersonId.New(), "Europe/Zurich", DayOfWeek.Monday),
            TestContext.Current.CancellationToken);

        Assert.Equal("person.not_found", Assert.Single(result.Failures).Code);
    }
}
