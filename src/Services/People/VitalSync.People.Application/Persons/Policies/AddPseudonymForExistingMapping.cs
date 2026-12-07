using VitalSync.People.Application.Persons.Commands.AddPseudonymToPerson;
using VitalSync.People.Domain.Identities;

namespace VitalSync.People.Application.Persons.Policies;

public sealed class AddPseudonymForExistingMapping : IDomainEventPolicy<AuthenticatedIdentityMappedToExistingPerson>
{
    public IEnumerable<ICommand> Decide(AuthenticatedIdentityMappedToExistingPerson domainEvent, DomainEventMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);

        return [new AddPseudonymToPersonCommand(domainEvent.PersonId, domainEvent.Pseudonym)];
    }
}
