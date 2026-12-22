namespace VitalSync.People.Application.Measurements.Queries.GetMeasurementHistory;

public sealed class GetMeasurementHistoryHandler(IMeasurementHistoryStore store, PersonCalendars calendars)
    : IQueryHandler<GetMeasurementHistoryQuery, MeasurementHistoryView>
{
    public async Task<Result<MeasurementHistoryView>> HandleAsync(
        GetMeasurementHistoryQuery query,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var calendar = await calendars.OfAsync(query.PersonId, cancellationToken).ConfigureAwait(false);
        var recorded = await store.GetAsync(query.PersonId, cancellationToken).ConfigureAwait(false);

        return new MeasurementHistoryView(
            calendar.Today,
            InZone(recorded.BodyWeights, calendar),
            InZone(recorded.Heights, calendar),
            InZone(recorded.DailyActivityLevels, calendar));
    }

    private static List<MeasurementEntry<TValue>> InZone<TValue>(
        IEnumerable<RecordedMeasurement<TValue>> measurements,
        PersonCalendar calendar) =>
        [.. measurements
            .OrderBy(measurement => measurement.Day)
            .Select(measurement => new MeasurementEntry<TValue>(
                measurement.Day,
                measurement.Value,
                calendar.LocalDateTime(measurement.RecordedAt)))];
}
