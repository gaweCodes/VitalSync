using GaWeCodes.Thessera.Application.DomainEvents;
using GaWeCodes.Thessera.Application.IntegrationEvents;
using VitalSync.People.Domain.Persons;
using VitalSync.People.IntegrationEvents.Persons;

namespace VitalSync.People.Infrastructure.Persons.Messaging;

internal sealed class TimeZoneChangedMapper : IIntegrationEventMapper<TimeZoneChanged>
{
    public IReadOnlyCollection<IIntegrationEvent> Map(TimeZoneChanged domainEvent, DomainEventMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        ArgumentNullException.ThrowIfNull(metadata);

        return [new TimeZoneChangedIntegrationEvent(domainEvent.PersonId.Value, domainEvent.TimeZone, metadata.EventId, metadata.OccurredAt)];
    }
}