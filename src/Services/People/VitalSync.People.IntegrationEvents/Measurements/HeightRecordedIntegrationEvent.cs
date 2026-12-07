using GaWeCodes.Thessera.Application.IntegrationEvents;
using GaWeCodes.Thessera.Domain.Privacy;

namespace VitalSync.People.IntegrationEvents.Measurements;

[IntegrationEventTopic("people.height-recorded")]
public sealed record HeightRecordedIntegrationEvent(
    [property: DataSubject] Guid PersonId,
    [property: PersonalData] DateOnly Day,
    [property: PersonalData] int Centimetres,
    DateTimeOffset RecordedAt,
    Guid EventId,
    DateTimeOffset OccurredAt) : IIntegrationEvent;
