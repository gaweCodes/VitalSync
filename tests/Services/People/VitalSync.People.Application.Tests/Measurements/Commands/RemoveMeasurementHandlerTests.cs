using GaWeCodes.Thessera.Application.Persistence;
using GaWeCodes.Thessera.Application.Results;
using NSubstitute;
using VitalSync.People.Application.Measurements.Commands.RemoveBodyWeight;
using VitalSync.People.Application.Measurements.Commands.RemoveDailyActivityLevel;
using VitalSync.People.Application.Measurements.Commands.RemoveHeight;
using VitalSync.People.Application.Measurements.Commands.RemoveMeasurementHistory;
using VitalSync.People.Domain.Measurements;
using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Tests.Measurements.Commands;

public sealed class RemoveMeasurementHandlerTests
{
    private static readonly DateOnly Day = new(2026, 3, 1);

    private readonly IRepository<MeasurementHistory, PersonId> repository =
        Substitute.For<IRepository<MeasurementHistory, PersonId>>();

    [Fact]
    public async Task Removing_a_body_weight_clears_the_day()
    {
        var history = HistoryWith(BodyWeight.FromKilograms(72.5m));

        var result = await new RemoveBodyWeightHandler(repository).HandleAsync(
            new RemoveBodyWeightCommand(history.Id, Day),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Null(history.BodyWeightOn(Day));
    }

    [Fact]
    public async Task Removing_a_height_clears_the_day()
    {
        var history = HistoryWith(Height.FromCentimetres(172));

        await new RemoveHeightHandler(repository).HandleAsync(
            new RemoveHeightCommand(history.Id, Day),
            TestContext.Current.CancellationToken);

        Assert.Null(history.HeightOn(Day));
    }

    [Fact]
    public async Task Removing_a_daily_activity_level_clears_the_day()
    {
        var history = HistoryWith(DailyActivityLevel.Sedentary);

        await new RemoveDailyActivityLevelHandler(repository).HandleAsync(
            new RemoveDailyActivityLevelCommand(history.Id, Day),
            TestContext.Current.CancellationToken);

        Assert.Null(history.DailyActivityLevelOn(Day));
    }

    [Theory]
    [InlineData("body-weight")]
    [InlineData("height")]
    [InlineData("daily-activity-level")]
    public async Task Removing_a_value_without_a_history_has_no_value_on_the_day(string measurement)
    {
        var personId = PersonId.New();
        var cancellationToken = TestContext.Current.CancellationToken;

        var result = measurement switch
        {
            "body-weight" => await new RemoveBodyWeightHandler(repository)
                .HandleAsync(new RemoveBodyWeightCommand(personId, Day), cancellationToken),
            "height" => await new RemoveHeightHandler(repository)
                .HandleAsync(new RemoveHeightCommand(personId, Day), cancellationToken),
            _ => await new RemoveDailyActivityLevelHandler(repository)
                .HandleAsync(new RemoveDailyActivityLevelCommand(personId, Day), cancellationToken),
        };

        var failure = Assert.Single(result.Failures);
        Assert.Equal("measurement.day.no-value", failure.Code);
        Assert.Equal(FailureCategory.BusinessRule, failure.Category);
    }

    [Fact]
    public async Task Removing_the_history_raises_the_removal_and_removes_it()
    {
        var history = HistoryWith(Height.FromCentimetres(172));

        var result = await new RemoveMeasurementHistoryHandler(repository).HandleAsync(
            new RemoveMeasurementHistoryCommand(history.Id),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Contains(new MeasurementHistoryRemoved(history.Id), history.DomainEvents.OfType<MeasurementHistoryRemoved>());
        await repository.Received(1).RemoveAsync(history, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Removing_a_missing_history_succeeds()
    {
        var result = await new RemoveMeasurementHistoryHandler(repository).HandleAsync(
            new RemoveMeasurementHistoryCommand(PersonId.New()),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        await repository.DidNotReceive().RemoveAsync(Arg.Any<MeasurementHistory>(), Arg.Any<CancellationToken>());
    }

    private MeasurementHistory HistoryWith(BodyWeight bodyWeight) =>
        Stored(MeasurementHistory.StartWith(PersonId.New(), RecordedDayOf(), bodyWeight));

    private MeasurementHistory HistoryWith(Height height) =>
        Stored(MeasurementHistory.StartWith(PersonId.New(), RecordedDayOf(), height));

    private MeasurementHistory HistoryWith(DailyActivityLevel level) =>
        Stored(MeasurementHistory.StartWith(PersonId.New(), RecordedDayOf(), level));

    private static RecordedDay RecordedDayOf() => RecordedDay.From(Day, DateTimeOffset.UnixEpoch, Day);

    private MeasurementHistory Stored(MeasurementHistory history)
    {
        repository.GetByIdAsync(history.Id, Arg.Any<CancellationToken>()).Returns(history);
        return history;
    }
}
