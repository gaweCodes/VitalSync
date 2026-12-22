using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using VitalSync.People.Application.Measurements;
using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Tests.Measurements;

public sealed class PersonCalendarsTests
{
    private static readonly DateTimeOffset LateEveningInUtc = new(2026, 3, 14, 23, 30, 0, TimeSpan.Zero);

    private readonly IPersonTimeZones timeZones = Substitute.For<IPersonTimeZones>();

    [Fact]
    public async Task Without_a_chosen_day_the_day_is_today_in_the_time_zone_of_the_person()
    {
        var calendar = await CalendarInAsync("America/New_York");

        var day = calendar.DayToRecord(null);

        Assert.Equal(new DateOnly(2026, 3, 14), day.Day);
        Assert.Equal(LateEveningInUtc, day.RecordedAt);
    }

    [Fact]
    public async Task Without_a_known_time_zone_today_is_taken_in_zurich()
    {
        var calendar = await CalendarInAsync(null);

        Assert.Equal(new DateOnly(2026, 3, 15), calendar.Today);
        Assert.Equal(new DateOnly(2026, 3, 15), calendar.DayToRecord(null).Day);
    }

    [Fact]
    public async Task A_chosen_day_is_kept()
    {
        var calendar = await CalendarInAsync(null);

        var day = calendar.DayToRecord(new DateOnly(2026, 3, 1));

        Assert.Equal(new DateOnly(2026, 3, 1), day.Day);
    }

    [Fact]
    public async Task A_point_in_time_is_shown_in_the_time_zone_of_the_person()
    {
        var calendar = await CalendarInAsync("America/New_York");

        Assert.Equal(new DateTime(2026, 3, 14, 19, 30, 0, DateTimeKind.Unspecified), calendar.LocalDateTime(LateEveningInUtc));
    }

    private async Task<PersonCalendar> CalendarInAsync(string? timeZone)
    {
        var personId = PersonId.New();
        timeZones.FindAsync(personId, Arg.Any<CancellationToken>()).Returns(timeZone);

        return await new PersonCalendars(timeZones, new FakeTimeProvider(LateEveningInUtc))
            .OfAsync(personId, TestContext.Current.CancellationToken);
    }
}
