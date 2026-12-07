using GaWeCodes.Thessera.Application.IntegrationEvents;
using GaWeCodes.Thessera.Domain.Privacy;

namespace VitalSync.People.IntegrationEvents.Measurements;

[IntegrationEventTopic("people.height-removed")]
public sealed record HeightRemovedIntegrationEvent(
    [property: DataSubject] Guid PersonId,
    [property: PersonalData] DateOnly Day,
    Guid EventId,
    DateTimeOffset OccurredAt) : IIntegrationEvent;
