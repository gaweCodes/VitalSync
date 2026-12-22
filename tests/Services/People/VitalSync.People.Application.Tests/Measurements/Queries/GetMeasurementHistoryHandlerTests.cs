using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using VitalSync.People.Application.Measurements;
using VitalSync.People.Application.Measurements.Queries.GetMeasurementHistory;
using VitalSync.People.Domain.Measurements;
using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Tests.Measurements.Queries;

public sealed class GetMeasurementHistoryHandlerTests
{
    private static readonly DateTimeOffset LateEveningInUtc = new(2026, 3, 14, 23, 30, 0, TimeSpan.Zero);

    private static readonly RecordedMeasurements Nothing = new([], [], []);

    private readonly IMeasurementHistoryStore store = Substitute.For<IMeasurementHistoryStore>();

    private readonly IPersonTimeZones timeZones = Substitute.For<IPersonTimeZones>();

    public GetMeasurementHistoryHandlerTests() =>
        timeZones.FindAsync(Arg.Any<PersonId>(), Arg.Any<CancellationToken>()).Returns((string?)null);

    [Fact]
    public async Task The_stored_measurements_are_shown_in_the_time_zone_of_the_person()
    {
        var personId = PersonId.New();
        timeZones.FindAsync(personId, Arg.Any<CancellationToken>()).Returns("America/New_York");
        store.GetAsync(personId, Arg.Any<CancellationToken>()).Returns(new RecordedMeasurements(
            [new RecordedMeasurement<decimal>(new DateOnly(2026, 3, 2), 72.5m, new DateTimeOffset(2026, 3, 2, 6, 15, 0, TimeSpan.Zero))],
            [new RecordedMeasurement<int>(new DateOnly(2026, 3, 1), 172, new DateTimeOffset(2026, 3, 1, 12, 0, 0, TimeSpan.Zero))],
            [new RecordedMeasurement<DailyActivityLevel>(
                new DateOnly(2026, 3, 3),
                DailyActivityLevel.Sedentary,
                new DateTimeOffset(2026, 3, 4, 2, 0, 0, TimeSpan.Zero))]));

        var view = await HistoryOfAsync(personId);

        Assert.Equal(new DateOnly(2026, 3, 14), view.Today);
        Assert.Equal(
            new MeasurementEntry<decimal>(new DateOnly(2026, 3, 2), 72.5m, new DateTime(2026, 3, 2, 1, 15, 0)),
            Assert.Single(view.BodyWeights));
        Assert.Equal(
            new MeasurementEntry<int>(new DateOnly(2026, 3, 1), 172, new DateTime(2026, 3, 1, 7, 0, 0)),
            Assert.Single(view.Heights));
        Assert.Equal(
            new MeasurementEntry<DailyActivityLevel>(new DateOnly(2026, 3, 3), DailyActivityLevel.Sedentary, new DateTime(2026, 3, 3, 21, 0, 0)),
            Assert.Single(view.DailyActivityLevels));
    }

    [Fact]
    public async Task The_current_values_are_the_latest_days()
    {
        var personId = PersonId.New();
        store.GetAsync(personId, Arg.Any<CancellationToken>()).Returns(Nothing with
        {
            BodyWeights =
            [
                new RecordedMeasurement<decimal>(new DateOnly(2026, 3, 5), 71.0m, DateTimeOffset.UnixEpoch),
                new RecordedMeasurement<decimal>(new DateOnly(2026, 3, 1), 72.5m, DateTimeOffset.UnixEpoch),
            ],
        });

        var view = await HistoryOfAsync(personId);

        Assert.Equal([new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 5)], view.BodyWeights.Select(entry => entry.Day));
        Assert.Equal(71.0m, view.CurrentBodyWeight);
        Assert.Null(view.CurrentHeight);
        Assert.Null(view.CurrentDailyActivityLevel);
    }

    [Fact]
    public async Task A_person_without_a_history_gets_an_empty_one_with_today_in_zurich()
    {
        var personId = PersonId.New();
        store.GetAsync(personId, Arg.Any<CancellationToken>()).Returns(Nothing);

        var view = await HistoryOfAsync(personId);

        Assert.Equal(new DateOnly(2026, 3, 15), view.Today);
        Assert.Empty(view.BodyWeights);
        Assert.Empty(view.Heights);
        Assert.Empty(view.DailyActivityLevels);
    }

    private async Task<MeasurementHistoryView> HistoryOfAsync(PersonId personId)
    {
        var calendars = new PersonCalendars(timeZones, new FakeTimeProvider(LateEveningInUtc));
        var result = await new GetMeasurementHistoryHandler(store, calendars).HandleAsync(
            new GetMeasurementHistoryQuery(personId),
            TestContext.Current.CancellationToken);

        return result.Value;
    }
}
