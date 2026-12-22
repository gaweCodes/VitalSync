using VitalSync.People.Domain.Measurements;
using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Measurements.Commands;

public sealed class RecordedDays(IPersonTimeZones timeZones, TimeProvider timeProvider)
{
    public async Task<RecordedDay> OnAsync(PersonId personId, DateOnly? day, CancellationToken cancellationToken)
    {
        var timeZone = await timeZones.FindAsync(personId, cancellationToken).ConfigureAwait(false)
            ?? TimeZoneId.Default.Value;
        var now = timeProvider.GetUtcNow();
        var today = TimeZoneCalendar.Today(timeZone, now);

        return RecordedDay.From(day ?? today, now, today);
    }
}
