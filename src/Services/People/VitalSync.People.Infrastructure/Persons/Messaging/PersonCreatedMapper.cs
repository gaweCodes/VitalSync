using GaWeCodes.Thessera.Application.DomainEvents;
using GaWeCodes.Thessera.Application.IntegrationEvents;
using VitalSync.People.Domain.Persons;
using VitalSync.People.IntegrationEvents.Persons;

namespace VitalSync.People.Infrastructure.Persons.Messaging;

internal sealed class PersonCreatedMapper : IIntegrationEventMapper<PersonCreated>
{
    public IReadOnlyCollection<IIntegrationEvent> Map(PersonCreated domainEvent, DomainEventMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        ArgumentNullException.ThrowIfNull(metadata);

        return [new ProfileCreatedIntegrationEvent(domainEvent.PersonId.Value, metadata.EventId, metadata.OccurredAt)];
    }
}