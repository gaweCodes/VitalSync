using Microsoft.EntityFrameworkCore;
using VitalSync.People.Application.Measurements.Queries.GetMeasurementHistory;
using VitalSync.People.Domain.Measurements;
using VitalSync.People.Domain.Persons;
using VitalSync.People.Infrastructure.Persistence;

namespace VitalSync.People.Infrastructure.Measurements.ReadModels;

internal sealed class MeasurementHistoryStore(PeopleReadDbContext context) : IMeasurementHistoryStore
{
    public async Task<RecordedMeasurements> GetAsync(PersonId personId, CancellationToken cancellationToken)
    {
        var entries = await context.MeasurementEntries
            .AsNoTracking()
            .Where(entry => entry.PersonId == personId.Value)
            .OrderBy(entry => entry.Day)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return new RecordedMeasurements(
            Measurements(entries, MeasurementKind.BodyWeight, value => value),
            Measurements(entries, MeasurementKind.Height, value => (int)value),
            Measurements(entries, MeasurementKind.DailyActivityLevel, value => (DailyActivityLevel)(int)value));
    }

    private static List<RecordedMeasurement<TValue>> Measurements<TValue>(
        IEnumerable<MeasurementEntryRow> rows,
        MeasurementKind kind,
        Func<decimal, TValue> convert) =>
        [.. rows
            .Where(row => row.Kind == kind)
            .Select(row => new RecordedMeasurement<TValue>(row.Day, convert(row.Value), row.RecordedAt))];
}
