using VitalSync.People.Domain.Measurements;
using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Measurements;

public sealed record PersonCalendar(string TimeZone, DateTimeOffset Now)
{
    public DateOnly Today => TimeZoneCalendar.Today(TimeZone, Now);

    public RecordedDay DayToRecord(DateOnly? day)
    {
        var today = Today;
        return RecordedDay.From(day ?? today, Now, today);
    }

    public DateTime LocalDateTime(DateTimeOffset instant) => TimeZoneCalendar.LocalDateTime(TimeZone, instant);
}
