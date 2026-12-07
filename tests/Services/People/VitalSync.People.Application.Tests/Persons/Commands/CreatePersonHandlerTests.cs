using GaWeCodes.Thessera.Application.Persistence;
using NSubstitute;
using VitalSync.People.Application.Persons.Commands.CreatePerson;
using VitalSync.People.Domain.Identities;
using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Tests.Persons.Commands;

public sealed class CreatePersonHandlerTests
{
    private static readonly AuthenticatedIdentityKey Pseudonym = new("1:3q2-7Pv0aZ");

    private readonly IRepository<Person, PersonId> repository = Substitute.For<IRepository<Person, PersonId>>();

    [Fact]
    public async Task Creating_a_person_adds_it_with_its_display_name_and_pseudonym()
    {
        var personId = PersonId.New();
        var handler = new CreatePersonHandler(repository);

        var result = await handler.HandleAsync(
            new CreatePersonCommand(personId, "Anna Muster", Pseudonym),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        await repository.Received(1).AddAsync(
            Arg.Is<Person>(person => person.Id == personId
                && person.DisplayName == "Anna Muster"
                && person.Pseudonyms.Contains(Pseudonym)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Creating_a_person_that_already_exists_succeeds_without_adding_it_again()
    {
        var person = Person.Create(PersonId.New(), DisplayName.From("Anna Muster"), Pseudonym);
        repository.GetByIdAsync(person.Id, Arg.Any<CancellationToken>()).Returns(person);
        var handler = new CreatePersonHandler(repository);

        var result = await handler.HandleAsync(
            new CreatePersonCommand(person.Id, "Anna Muster", Pseudonym),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        await repository.DidNotReceive().AddAsync(Arg.Any<Person>(), Arg.Any<CancellationToken>());
    }
}
