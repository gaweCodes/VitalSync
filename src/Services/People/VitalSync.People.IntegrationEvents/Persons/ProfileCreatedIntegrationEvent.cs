using GaWeCodes.Thessera.Application.IntegrationEvents;
using GaWeCodes.Thessera.Domain.Privacy;

namespace VitalSync.People.IntegrationEvents.Persons;

[IntegrationEventTopic("people.profile-created")]
public sealed record ProfileCreatedIntegrationEvent(
    [property: DataSubject] Guid PersonId,
    Guid EventId,
    DateTimeOffset OccurredAt) : IIntegrationEvent;
