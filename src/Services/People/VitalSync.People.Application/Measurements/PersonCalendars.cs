using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Measurements;

public sealed class PersonCalendars(IPersonTimeZones timeZones, TimeProvider timeProvider)
{
    public async Task<PersonCalendar> OfAsync(PersonId personId, CancellationToken cancellationToken)
    {
        var timeZone = await timeZones.FindAsync(personId, cancellationToken).ConfigureAwait(false)
            ?? TimeZoneId.Default.Value;

        return new PersonCalendar(timeZone, timeProvider.GetUtcNow());
    }
}
