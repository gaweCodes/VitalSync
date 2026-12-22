using NodaTime;

namespace VitalSync.People.Domain.Persons;

public static class TimeZoneCalendar
{
    public static DateOnly Today(string timeZone, DateTimeOffset now) => InZone(timeZone, now).Date.ToDateOnly();

    public static DateTime LocalDateTime(string timeZone, DateTimeOffset instant) =>
        InZone(timeZone, instant).LocalDateTime.ToDateTimeUnspecified();

    private static ZonedDateTime InZone(string timeZone, DateTimeOffset instant) =>
        Instant.FromDateTimeOffset(instant).InZone(DateTimeZoneProviders.Tzdb[timeZone]);
}
