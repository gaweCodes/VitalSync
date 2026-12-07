using GaWeCodes.Thessera.Application.IntegrationEvents;
using GaWeCodes.Thessera.Domain.Privacy;

namespace VitalSync.People.IntegrationEvents.Measurements;

[IntegrationEventTopic("people.body-weight-removed")]
public sealed record BodyWeightRemovedIntegrationEvent(
    [property: DataSubject] Guid PersonId,
    [property: PersonalData] DateOnly Day,
    Guid EventId,
    DateTimeOffset OccurredAt) : IIntegrationEvent;
