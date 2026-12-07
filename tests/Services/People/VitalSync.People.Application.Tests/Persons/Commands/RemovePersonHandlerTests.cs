using GaWeCodes.Thessera.Application.Persistence;
using NSubstitute;
using VitalSync.People.Application.Persons.Commands.RemovePerson;
using VitalSync.People.Domain.Identities;
using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Tests.Persons.Commands;

public sealed class RemovePersonHandlerTests
{
    private static readonly AuthenticatedIdentityKey Pseudonym = new("1:3q2-7Pv0aZ");

    private readonly IRepository<Person, PersonId> repository = Substitute.For<IRepository<Person, PersonId>>();

    [Fact]
    public async Task Removing_a_person_raises_the_removal_and_removes_it()
    {
        var person = Person.Create(PersonId.New(), DisplayName.From("Anna Muster"), Pseudonym);
        repository.GetByIdAsync(person.Id, Arg.Any<CancellationToken>()).Returns(person);

        var result = await new RemovePersonHandler(repository).HandleAsync(
            new RemovePersonCommand(person.Id),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Contains(new PersonRemoved(person.Id, [Pseudonym]), person.DomainEvents.OfType<PersonRemoved>());
        await repository.Received(1).RemoveAsync(person, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Removing_a_missing_person_succeeds()
    {
        var result = await new RemovePersonHandler(repository).HandleAsync(
            new RemovePersonCommand(PersonId.New()),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        await repository.DidNotReceive().RemoveAsync(Arg.Any<Person>(), Arg.Any<CancellationToken>());
    }
}
