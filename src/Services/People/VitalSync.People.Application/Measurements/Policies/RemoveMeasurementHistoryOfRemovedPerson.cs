using VitalSync.People.Application.Measurements.Commands.RemoveMeasurementHistory;
using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Measurements.Policies;

public sealed class RemoveMeasurementHistoryOfRemovedPerson : IDomainEventPolicy<PersonRemoved>
{
    public IEnumerable<ICommand> Decide(PersonRemoved domainEvent, DomainEventMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);

        return [new RemoveMeasurementHistoryCommand(domainEvent.PersonId)];
    }
}
