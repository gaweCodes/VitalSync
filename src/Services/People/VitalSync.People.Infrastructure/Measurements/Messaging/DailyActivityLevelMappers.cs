using GaWeCodes.Thessera.Application.DomainEvents;
using GaWeCodes.Thessera.Application.IntegrationEvents;
using VitalSync.People.Domain.Measurements;
using VitalSync.People.IntegrationEvents.Measurements;

namespace VitalSync.People.Infrastructure.Measurements.Messaging;

internal sealed class DailyActivityLevelRecordedMapper : IIntegrationEventMapper<DailyActivityLevelRecorded>
{
    public IReadOnlyCollection<IIntegrationEvent> Map(DailyActivityLevelRecorded domainEvent, DomainEventMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        ArgumentNullException.ThrowIfNull(metadata);

        return [new DailyActivityLevelRecordedIntegrationEvent(
            domainEvent.PersonId.Value,
            domainEvent.Day,
            domainEvent.Level.ToString(),
            domainEvent.RecordedAt,
            metadata.EventId,
            metadata.OccurredAt)];
    }
}
internal sealed class DailyActivityLevelCorrectedMapper : IIntegrationEventMapper<DailyActivityLevelCorrected>
{
    public IReadOnlyCollection<IIntegrationEvent> Map(DailyActivityLevelCorrected domainEvent, DomainEventMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        ArgumentNullException.ThrowIfNull(metadata);

        return [new DailyActivityLevelRecordedIntegrationEvent(
            domainEvent.PersonId.Value,
            domainEvent.Day,
            domainEvent.Level.ToString(),
            domainEvent.RecordedAt,
            metadata.EventId,
            metadata.OccurredAt)];
    }
}
internal sealed class DailyActivityLevelRemovedMapper : IIntegrationEventMapper<DailyActivityLevelRemoved>
{
    public IReadOnlyCollection<IIntegrationEvent> Map(DailyActivityLevelRemoved domainEvent, DomainEventMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        ArgumentNullException.ThrowIfNull(metadata);

        return [new DailyActivityLevelRemovedIntegrationEvent(domainEvent.PersonId.Value, domainEvent.Day, metadata.EventId, metadata.OccurredAt)];
    }
}