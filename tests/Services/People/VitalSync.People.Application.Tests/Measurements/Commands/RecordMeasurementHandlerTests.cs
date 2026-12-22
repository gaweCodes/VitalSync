using GaWeCodes.Thessera.Application.Persistence;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using VitalSync.People.Application.Measurements;
using VitalSync.People.Application.Measurements.Commands;
using VitalSync.People.Application.Measurements.Commands.RecordBodyWeight;
using VitalSync.People.Application.Measurements.Commands.RecordDailyActivityLevel;
using VitalSync.People.Application.Measurements.Commands.RecordHeight;
using VitalSync.People.Domain.Measurements;
using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Tests.Measurements.Commands;

public sealed class RecordMeasurementHandlerTests
{
    private static readonly DateOnly Today = new(2026, 3, 15);

    private static readonly DateOnly StartDay = new(2026, 3, 1);

    private readonly IRepository<MeasurementHistory, PersonId> repository =
        Substitute.For<IRepository<MeasurementHistory, PersonId>>();

    private readonly PersonCalendars calendars;

    public RecordMeasurementHandlerTests()
    {
        var timeZones = Substitute.For<IPersonTimeZones>();
        timeZones.FindAsync(Arg.Any<PersonId>(), Arg.Any<CancellationToken>()).Returns((string?)null);
        calendars = new PersonCalendars(timeZones, new FakeTimeProvider(new DateTimeOffset(2026, 3, 15, 12, 0, 0, TimeSpan.Zero)));
    }

    [Fact]
    public async Task The_first_body_weight_starts_the_history()
    {
        var personId = PersonId.New();

        var result = await new RecordBodyWeightHandler(repository, calendars).HandleAsync(
            new RecordBodyWeightCommand(personId, 72.5m, null),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        await repository.Received(1).AddAsync(
            Arg.Is<MeasurementHistory>(history => history.Id == personId && history.BodyWeightOn(Today) == 72.5m),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_body_weight_is_recorded_into_an_existing_history()
    {
        var history = StartedHistory();

        var result = await new RecordBodyWeightHandler(repository, calendars).HandleAsync(
            new RecordBodyWeightCommand(history.Id, 72.5m, Today),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(72.5m, history.BodyWeightOn(Today));
        await repository.DidNotReceive().AddAsync(Arg.Any<MeasurementHistory>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_first_height_starts_the_history()
    {
        var personId = PersonId.New();

        var result = await new RecordHeightHandler(repository, calendars).HandleAsync(
            new RecordHeightCommand(personId, 172, null),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        await repository.Received(1).AddAsync(
            Arg.Is<MeasurementHistory>(history => history.HeightOn(Today) == 172),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_daily_activity_level_is_recorded_into_an_existing_history()
    {
        var history = StartedHistory();

        var result = await new RecordDailyActivityLevelHandler(repository, calendars).HandleAsync(
            new RecordDailyActivityLevelCommand(history.Id, DailyActivityLevel.PhysicallyDemanding, null),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(DailyActivityLevel.PhysicallyDemanding, history.DailyActivityLevelOn(Today));
    }

    [Fact]
    public async Task Recording_answers_the_day_and_the_local_time_of_the_person()
    {
        var result = await new RecordBodyWeightHandler(repository, calendars).HandleAsync(
            new RecordBodyWeightCommand(PersonId.New(), 72.5m, null),
            TestContext.Current.CancellationToken);

        Assert.Equal(new RecordMeasurementResult(Today, new DateTime(2026, 3, 15, 13, 0, 0)), result.Value);
    }

    [Fact]
    public async Task Recording_a_changed_value_answers_the_new_point_in_time()
    {
        var history = StartedHistory();

        var result = await new RecordHeightHandler(repository, calendars).HandleAsync(
            new RecordHeightCommand(history.Id, 173, StartDay),
            TestContext.Current.CancellationToken);

        Assert.Equal(new RecordMeasurementResult(StartDay, new DateTime(2026, 3, 15, 13, 0, 0)), result.Value);
    }

    [Fact]
    public async Task Recording_the_same_value_again_answers_the_existing_point_in_time()
    {
        var history = StartedHistory();

        var result = await new RecordHeightHandler(repository, calendars).HandleAsync(
            new RecordHeightCommand(history.Id, 172, StartDay),
            TestContext.Current.CancellationToken);

        Assert.Equal(new RecordMeasurementResult(StartDay, new DateTime(1970, 1, 1, 1, 0, 0)), result.Value);
    }

    private MeasurementHistory StartedHistory()
    {
        var history = MeasurementHistory.StartWith(
            PersonId.New(),
            RecordedDay.From(StartDay, DateTimeOffset.UnixEpoch, Today),
            Height.FromCentimetres(172));
        repository.GetByIdAsync(history.Id, Arg.Any<CancellationToken>()).Returns(history);
        return history;
    }
}
