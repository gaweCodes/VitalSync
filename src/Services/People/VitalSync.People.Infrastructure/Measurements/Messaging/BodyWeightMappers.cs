using GaWeCodes.Thessera.Application.DomainEvents;
using GaWeCodes.Thessera.Application.IntegrationEvents;
using VitalSync.People.Domain.Measurements;
using VitalSync.People.IntegrationEvents.Measurements;

namespace VitalSync.People.Infrastructure.Measurements.Messaging;

internal sealed class BodyWeightRecordedMapper : IIntegrationEventMapper<BodyWeightRecorded>
{
    public IReadOnlyCollection<IIntegrationEvent> Map(BodyWeightRecorded domainEvent, DomainEventMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        ArgumentNullException.ThrowIfNull(metadata);

        return [new BodyWeightRecordedIntegrationEvent(
            domainEvent.PersonId.Value,
            domainEvent.Day,
            domainEvent.Kilograms,
            domainEvent.RecordedAt,
            metadata.EventId,
            metadata.OccurredAt)];
    }
}
internal sealed class BodyWeightCorrectedMapper : IIntegrationEventMapper<BodyWeightCorrected>
{
    public IReadOnlyCollection<IIntegrationEvent> Map(BodyWeightCorrected domainEvent, DomainEventMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        ArgumentNullException.ThrowIfNull(metadata);

        return [new BodyWeightRecordedIntegrationEvent(
            domainEvent.PersonId.Value,
            domainEvent.Day,
            domainEvent.Kilograms,
            domainEvent.RecordedAt,
            metadata.EventId,
            metadata.OccurredAt)];
    }
}
internal sealed class BodyWeightRemovedMapper : IIntegrationEventMapper<BodyWeightRemoved>
{
    public IReadOnlyCollection<IIntegrationEvent> Map(BodyWeightRemoved domainEvent, DomainEventMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        ArgumentNullException.ThrowIfNull(metadata);

        return [new BodyWeightRemovedIntegrationEvent(domainEvent.PersonId.Value, domainEvent.Day, metadata.EventId, metadata.OccurredAt)];
    }
}