using GaWeCodes.Thessera.Application.DomainEvents;
using GaWeCodes.Thessera.Application.IntegrationEvents;
using VitalSync.People.Domain.Persons;
using VitalSync.People.IntegrationEvents.Persons;

namespace VitalSync.People.Infrastructure.Persons.Messaging;

internal sealed class FirstDayOfWeekChangedMapper : IIntegrationEventMapper<FirstDayOfWeekChanged>
{
    public IReadOnlyCollection<IIntegrationEvent> Map(FirstDayOfWeekChanged domainEvent, DomainEventMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        ArgumentNullException.ThrowIfNull(metadata);

        return [new FirstDayOfWeekChangedIntegrationEvent(
            domainEvent.PersonId.Value,
            domainEvent.FirstDayOfWeek.ToString(),
            metadata.EventId,
            metadata.OccurredAt)];
    }
}