using GaWeCodes.Thessera.Application.DomainEvents;
using GaWeCodes.Thessera.Application.IntegrationEvents;
using VitalSync.People.Domain.Persons;
using VitalSync.People.IntegrationEvents.Persons;

namespace VitalSync.People.Infrastructure.Persons.Messaging;

internal sealed class ProfileChangedMapper : IIntegrationEventMapper<ProfileChanged>
{
    public IReadOnlyCollection<IIntegrationEvent> Map(ProfileChanged domainEvent, DomainEventMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        ArgumentNullException.ThrowIfNull(metadata);

        return [new ProfileChangedIntegrationEvent(
            domainEvent.PersonId.Value,
            domainEvent.DateOfBirth,
            domainEvent.BiologicalSex?.ToString(),
            metadata.EventId,
            metadata.OccurredAt)];
    }
}