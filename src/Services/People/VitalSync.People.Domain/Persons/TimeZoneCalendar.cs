using NodaTime;

namespace VitalSync.People.Domain.Persons;

public static class TimeZoneCalendar
{
    public static DateOnly Today(string timeZone, DateTimeOffset now) =>
        Instant.FromDateTimeOffset(now).InZone(DateTimeZoneProviders.Tzdb[timeZone]).Date.ToDateOnly();
}
