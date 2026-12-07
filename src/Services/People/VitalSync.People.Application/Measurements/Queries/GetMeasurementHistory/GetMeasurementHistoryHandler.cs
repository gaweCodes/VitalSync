namespace VitalSync.People.Application.Measurements.Queries.GetMeasurementHistory;

public sealed class GetMeasurementHistoryHandler(IMeasurementHistoryStore store)
    : IQueryHandler<GetMeasurementHistoryQuery, MeasurementHistoryView>
{
    public async Task<Result<MeasurementHistoryView>> HandleAsync(
        GetMeasurementHistoryQuery query,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var view = await store.FindAsync(query.PersonId, cancellationToken).ConfigureAwait(false);

        return view ?? MeasurementHistoryView.Empty;
    }
}
