using GaWeCodes.Thessera.Application.Persistence;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using VitalSync.People.Application.Persons.Commands.ChangeProfile;
using VitalSync.People.Domain.Identities;
using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Tests.Persons.Commands;

public sealed class ChangeProfileHandlerTests
{
    private static readonly AuthenticatedIdentityKey Pseudonym = new("1:3q2-7Pv0aZ");

    private readonly IRepository<Person, PersonId> repository = Substitute.For<IRepository<Person, PersonId>>();

    [Fact]
    public async Task Changing_the_profile_sets_every_attribute()
    {
        var person = Person.Create(PersonId.New(), DisplayName.From("Anna Muster"), Pseudonym);
        repository.GetByIdAsync(person.Id, Arg.Any<CancellationToken>()).Returns(person);
        var handler = new ChangeProfileHandler(repository, new FakeTimeProvider(new DateTimeOffset(2026, 3, 15, 12, 0, 0, TimeSpan.Zero)));

        var result = await handler.HandleAsync(
            new ChangeProfileCommand(person.Id, "Anna Beispiel", new DateOnly(1990, 5, 1), BiologicalSex.Female),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal("Anna Beispiel", person.DisplayName);
        Assert.Equal(new DateOnly(1990, 5, 1), person.DateOfBirth);
        Assert.Equal(BiologicalSex.Female, person.BiologicalSex);
    }

    [Fact]
    public async Task The_date_of_birth_is_checked_against_today_in_the_time_zone_of_the_person()
    {
        var person = Person.Create(PersonId.New(), DisplayName.From("Anna Muster"), Pseudonym);
        repository.GetByIdAsync(person.Id, Arg.Any<CancellationToken>()).Returns(person);
        var lateEveningInUtc = new DateTimeOffset(2026, 3, 14, 23, 30, 0, TimeSpan.Zero);
        var handler = new ChangeProfileHandler(repository, new FakeTimeProvider(lateEveningInUtc));

        var result = await handler.HandleAsync(
            new ChangeProfileCommand(person.Id, "Anna Muster", new DateOnly(2026, 3, 14), null),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(new DateOnly(2026, 3, 14), person.DateOfBirth);
    }

    [Fact]
    public async Task Changing_the_profile_of_a_missing_person_is_not_found()
    {
        var handler = new ChangeProfileHandler(repository, new FakeTimeProvider());

        var result = await handler.HandleAsync(
            new ChangeProfileCommand(PersonId.New(), "Anna Muster", null, null),
            TestContext.Current.CancellationToken);

        Assert.Equal("person.not_found", Assert.Single(result.Failures).Code);
    }
}
