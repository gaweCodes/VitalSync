using GaWeCodes.Thessera.Application.IntegrationEvents;

namespace VitalSync.People.IntegrationEvents.Persons;

[IntegrationEventTopic("people.person-removed")]
public sealed record PersonRemovedIntegrationEvent(
    Guid PersonId,
    Guid EventId,
    DateTimeOffset OccurredAt) : IIntegrationEvent;
