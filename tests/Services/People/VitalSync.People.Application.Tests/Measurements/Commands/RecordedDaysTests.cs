using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using VitalSync.People.Application.Measurements.Commands;
using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Tests.Measurements.Commands;

public sealed class RecordedDaysTests
{
    private static readonly DateTimeOffset LateEveningInUtc = new(2026, 3, 14, 23, 30, 0, TimeSpan.Zero);

    private readonly IPersonTimeZones timeZones = Substitute.For<IPersonTimeZones>();

    [Fact]
    public async Task Without_a_chosen_day_the_day_is_today_in_the_time_zone_of_the_person()
    {
        var personId = PersonId.New();
        timeZones.FindAsync(personId, Arg.Any<CancellationToken>()).Returns("America/New_York");

        var day = await new RecordedDays(timeZones, new FakeTimeProvider(LateEveningInUtc))
            .OnAsync(personId, null, TestContext.Current.CancellationToken);

        Assert.Equal(new DateOnly(2026, 3, 14), day.Day);
        Assert.Equal(LateEveningInUtc, day.RecordedAt);
    }

    [Fact]
    public async Task Without_a_known_time_zone_today_is_taken_in_zurich()
    {
        var personId = PersonId.New();
        timeZones.FindAsync(personId, Arg.Any<CancellationToken>()).Returns((string?)null);

        var day = await new RecordedDays(timeZones, new FakeTimeProvider(LateEveningInUtc))
            .OnAsync(personId, null, TestContext.Current.CancellationToken);

        Assert.Equal(new DateOnly(2026, 3, 15), day.Day);
    }

    [Fact]
    public async Task A_chosen_day_is_kept()
    {
        var personId = PersonId.New();
        timeZones.FindAsync(personId, Arg.Any<CancellationToken>()).Returns((string?)null);

        var day = await new RecordedDays(timeZones, new FakeTimeProvider(LateEveningInUtc))
            .OnAsync(personId, new DateOnly(2026, 3, 1), TestContext.Current.CancellationToken);

        Assert.Equal(new DateOnly(2026, 3, 1), day.Day);
    }
}
