using NSubstitute;
using VitalSync.People.Application.Measurements.Queries.GetMeasurementHistory;
using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Tests.Measurements.Queries;

public sealed class GetMeasurementHistoryHandlerTests
{
    private readonly IMeasurementHistoryStore store = Substitute.For<IMeasurementHistoryStore>();

    [Fact]
    public async Task The_stored_history_is_returned()
    {
        var personId = PersonId.New();
        var view = MeasurementHistoryView.Empty with
        {
            CurrentHeight = 172,
            Heights = [new MeasurementEntry<int>(new DateOnly(2026, 3, 1), 172, DateTimeOffset.UnixEpoch)],
        };
        store.FindAsync(personId, Arg.Any<CancellationToken>()).Returns(view);

        var result = await new GetMeasurementHistoryHandler(store).HandleAsync(
            new GetMeasurementHistoryQuery(personId),
            TestContext.Current.CancellationToken);

        Assert.Same(view, result.Value);
    }

    [Fact]
    public async Task A_person_without_a_history_gets_an_empty_one()
    {
        var result = await new GetMeasurementHistoryHandler(store).HandleAsync(
            new GetMeasurementHistoryQuery(PersonId.New()),
            TestContext.Current.CancellationToken);

        Assert.Same(MeasurementHistoryView.Empty, result.Value);
    }
}
