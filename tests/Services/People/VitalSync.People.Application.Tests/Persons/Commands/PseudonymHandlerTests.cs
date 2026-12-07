using GaWeCodes.Thessera.Application.Persistence;
using NSubstitute;
using VitalSync.People.Application.Persons.Commands.AddPseudonymToPerson;
using VitalSync.People.Application.Persons.Commands.RemovePseudonymFromPerson;
using VitalSync.People.Domain.Identities;
using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Tests.Persons.Commands;

public sealed class PseudonymHandlerTests
{
    private static readonly AuthenticatedIdentityKey FirstPseudonym = new("1:3q2-7Pv0aZ");
    private static readonly AuthenticatedIdentityKey SecondPseudonym = new("1:Xy9_k2LmQw");

    private readonly IRepository<Person, PersonId> repository = Substitute.For<IRepository<Person, PersonId>>();

    [Fact]
    public async Task Adding_a_pseudonym_adds_it_to_the_person()
    {
        var person = Person.Create(PersonId.New(), DisplayName.From("Anna Muster"), FirstPseudonym);
        repository.GetByIdAsync(person.Id, Arg.Any<CancellationToken>()).Returns(person);

        var result = await new AddPseudonymToPersonHandler(repository).HandleAsync(
            new AddPseudonymToPersonCommand(person.Id, SecondPseudonym),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Contains(SecondPseudonym, person.Pseudonyms);
    }

    [Fact]
    public async Task Adding_a_pseudonym_to_a_missing_person_succeeds()
    {
        var result = await new AddPseudonymToPersonHandler(repository).HandleAsync(
            new AddPseudonymToPersonCommand(PersonId.New(), SecondPseudonym),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Removing_a_pseudonym_removes_it_from_the_person()
    {
        var person = Person.Create(PersonId.New(), DisplayName.From("Anna Muster"), FirstPseudonym);
        person.AddPseudonym(SecondPseudonym);
        repository.GetByIdAsync(person.Id, Arg.Any<CancellationToken>()).Returns(person);

        var result = await new RemovePseudonymFromPersonHandler(repository).HandleAsync(
            new RemovePseudonymFromPersonCommand(person.Id, SecondPseudonym),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal([FirstPseudonym], person.Pseudonyms);
    }

    [Fact]
    public async Task Removing_a_pseudonym_from_a_missing_person_succeeds()
    {
        var result = await new RemovePseudonymFromPersonHandler(repository).HandleAsync(
            new RemovePseudonymFromPersonCommand(PersonId.New(), SecondPseudonym),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
    }
}
