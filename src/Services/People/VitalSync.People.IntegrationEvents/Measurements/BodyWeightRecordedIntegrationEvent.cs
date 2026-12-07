using GaWeCodes.Thessera.Application.IntegrationEvents;
using GaWeCodes.Thessera.Domain.Privacy;

namespace VitalSync.People.IntegrationEvents.Measurements;

[IntegrationEventTopic("people.body-weight-recorded")]
public sealed record BodyWeightRecordedIntegrationEvent(
    [property: DataSubject] Guid PersonId,
    [property: PersonalData] DateOnly Day,
    [property: PersonalData] decimal Kilograms,
    DateTimeOffset RecordedAt,
    Guid EventId,
    DateTimeOffset OccurredAt) : IIntegrationEvent;
