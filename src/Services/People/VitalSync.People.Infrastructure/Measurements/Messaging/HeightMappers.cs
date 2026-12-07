using GaWeCodes.Thessera.Application.DomainEvents;
using GaWeCodes.Thessera.Application.IntegrationEvents;
using VitalSync.People.Domain.Measurements;
using VitalSync.People.IntegrationEvents.Measurements;

namespace VitalSync.People.Infrastructure.Measurements.Messaging;

internal sealed class HeightRecordedMapper : IIntegrationEventMapper<HeightRecorded>
{
    public IReadOnlyCollection<IIntegrationEvent> Map(HeightRecorded domainEvent, DomainEventMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        ArgumentNullException.ThrowIfNull(metadata);

        return [new HeightRecordedIntegrationEvent(
            domainEvent.PersonId.Value,
            domainEvent.Day,
            domainEvent.Centimetres,
            domainEvent.RecordedAt,
            metadata.EventId,
            metadata.OccurredAt)];
    }
}
internal sealed class HeightCorrectedMapper : IIntegrationEventMapper<HeightCorrected>
{
    public IReadOnlyCollection<IIntegrationEvent> Map(HeightCorrected domainEvent, DomainEventMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        ArgumentNullException.ThrowIfNull(metadata);

        return [new HeightRecordedIntegrationEvent(
            domainEvent.PersonId.Value,
            domainEvent.Day,
            domainEvent.Centimetres,
            domainEvent.RecordedAt,
            metadata.EventId,
            metadata.OccurredAt)];
    }
}
internal sealed class HeightRemovedMapper : IIntegrationEventMapper<HeightRemoved>
{
    public IReadOnlyCollection<IIntegrationEvent> Map(HeightRemoved domainEvent, DomainEventMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        ArgumentNullException.ThrowIfNull(metadata);

        return [new HeightRemovedIntegrationEvent(domainEvent.PersonId.Value, domainEvent.Day, metadata.EventId, metadata.OccurredAt)];
    }
}