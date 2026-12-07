using VitalSync.People.Application.Persons.Commands.RemovePseudonymFromPerson;
using VitalSync.People.Domain.Identities;

namespace VitalSync.People.Application.Persons.Policies;

public sealed class RemovePseudonymOfRemovedIdentity : IDomainEventPolicy<AuthenticatedIdentityRemoved>
{
    public IEnumerable<ICommand> Decide(AuthenticatedIdentityRemoved domainEvent, DomainEventMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);

        return [new RemovePseudonymFromPersonCommand(domainEvent.PersonId, domainEvent.Pseudonym)];
    }
}
