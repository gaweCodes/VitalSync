using GaWeCodes.Thessera.Application.IntegrationEvents;
using GaWeCodes.Thessera.Domain.Privacy;

namespace VitalSync.People.IntegrationEvents.Measurements;

[IntegrationEventTopic("people.daily-activity-level-recorded")]
public sealed record DailyActivityLevelRecordedIntegrationEvent(
    [property: DataSubject] Guid PersonId,
    [property: PersonalData] DateOnly Day,
    [property: PersonalData] string Level,
    DateTimeOffset RecordedAt,
    Guid EventId,
    DateTimeOffset OccurredAt) : IIntegrationEvent;
