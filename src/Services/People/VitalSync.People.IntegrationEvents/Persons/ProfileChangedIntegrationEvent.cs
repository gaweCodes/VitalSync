using GaWeCodes.Thessera.Application.IntegrationEvents;
using GaWeCodes.Thessera.Domain.Privacy;

namespace VitalSync.People.IntegrationEvents.Persons;

[IntegrationEventTopic("people.profile-changed")]
public sealed record ProfileChangedIntegrationEvent(
    [property: DataSubject] Guid PersonId,
    [property: PersonalData] DateOnly? DateOfBirth,
    [property: PersonalData] string? BiologicalSex,
    Guid EventId,
    DateTimeOffset OccurredAt) : IIntegrationEvent;
