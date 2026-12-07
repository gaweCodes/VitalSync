using VitalSync.People.Application.Persons.Commands.CreatePerson;
using VitalSync.People.Domain.Identities;

namespace VitalSync.People.Application.Persons.Policies;

public sealed class CreatePersonForNewMapping : IDomainEventPolicy<AuthenticatedIdentityMappedToNewPerson>
{
    public IEnumerable<ICommand> Decide(AuthenticatedIdentityMappedToNewPerson domainEvent, DomainEventMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);

        return [new CreatePersonCommand(domainEvent.PersonId, domainEvent.DisplayName, domainEvent.Pseudonym)];
    }
}
