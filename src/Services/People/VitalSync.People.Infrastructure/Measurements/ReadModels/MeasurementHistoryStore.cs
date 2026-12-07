using Microsoft.EntityFrameworkCore;
using VitalSync.People.Application.Measurements.Queries.GetMeasurementHistory;
using VitalSync.People.Domain.Measurements;
using VitalSync.People.Domain.Persons;
using VitalSync.People.Infrastructure.Persistence;

namespace VitalSync.People.Infrastructure.Measurements.ReadModels;

internal sealed class MeasurementHistoryStore(PeopleReadDbContext context) : IMeasurementHistoryStore
{
    public async Task<MeasurementHistoryView?> FindAsync(PersonId personId, CancellationToken cancellationToken)
    {
        if (!await context.MeasurementHistories.AnyAsync(history => history.PersonId == personId.Value, cancellationToken).ConfigureAwait(false))
        {
            return null;
        }

        var entries = await context.MeasurementEntries
            .AsNoTracking()
            .Where(entry => entry.PersonId == personId.Value)
            .OrderBy(entry => entry.Day)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var bodyWeights = Entries(entries, MeasurementKind.BodyWeight, value => value);
        var heights = Entries(entries, MeasurementKind.Height, value => (int)value);
        var dailyActivityLevels = Entries(entries, MeasurementKind.DailyActivityLevel, value => (DailyActivityLevel)(int)value);

        return new MeasurementHistoryView(
            Latest(bodyWeights),
            Latest(heights),
            Latest(dailyActivityLevels),
            bodyWeights,
            heights,
            dailyActivityLevels);
    }

    private static List<MeasurementEntry<TValue>> Entries<TValue>(
        IEnumerable<MeasurementEntryRow> rows,
        MeasurementKind kind,
        Func<decimal, TValue> convert) =>
        [.. rows
            .Where(row => row.Kind == kind)
            .Select(row => new MeasurementEntry<TValue>(row.Day, convert(row.Value), row.RecordedAt))];

    private static TValue? Latest<TValue>(List<MeasurementEntry<TValue>> entries)
        where TValue : struct =>
        entries.Count == 0 ? null : entries[^1].Value;
}