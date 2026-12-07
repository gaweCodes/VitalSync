using GaWeCodes.Thessera.Application.IntegrationEvents;

namespace VitalSync.People.IntegrationEvents.Persons;

[IntegrationEventTopic("people.first-day-of-week-changed")]
public sealed record FirstDayOfWeekChangedIntegrationEvent(
    Guid PersonId,
    string FirstDayOfWeek,
    Guid EventId,
    DateTimeOffset OccurredAt) : IIntegrationEvent;
