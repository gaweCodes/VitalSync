using VitalSync.People.Application.Identities.Commands.RemoveAuthenticatedIdentity;
using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Identities.Policies;

public sealed class RemoveIdentitiesOfRemovedPerson : IDomainEventPolicy<PersonRemoved>
{
    public IEnumerable<ICommand> Decide(PersonRemoved domainEvent, DomainEventMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);

        return domainEvent.Pseudonyms.Select(pseudonym => new RemoveAuthenticatedIdentityCommand(pseudonym));
    }
}
