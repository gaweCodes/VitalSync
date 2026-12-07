using GaWeCodes.Thessera.Application.IntegrationEvents;
using GaWeCodes.Thessera.Domain.Privacy;

namespace VitalSync.People.IntegrationEvents.Persons;

[IntegrationEventTopic("people.time-zone-changed")]
public sealed record TimeZoneChangedIntegrationEvent(
    [property: DataSubject] Guid PersonId,
    [property: PersonalData] string TimeZone,
    Guid EventId,
    DateTimeOffset OccurredAt) : IIntegrationEvent;
