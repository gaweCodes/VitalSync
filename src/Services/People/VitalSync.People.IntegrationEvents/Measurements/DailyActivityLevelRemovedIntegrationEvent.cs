using GaWeCodes.Thessera.Application.IntegrationEvents;
using GaWeCodes.Thessera.Domain.Privacy;

namespace VitalSync.People.IntegrationEvents.Measurements;

[IntegrationEventTopic("people.daily-activity-level-removed")]
public sealed record DailyActivityLevelRemovedIntegrationEvent(
    [property: DataSubject] Guid PersonId,
    [property: PersonalData] DateOnly Day,
    Guid EventId,
    DateTimeOffset OccurredAt) : IIntegrationEvent;
