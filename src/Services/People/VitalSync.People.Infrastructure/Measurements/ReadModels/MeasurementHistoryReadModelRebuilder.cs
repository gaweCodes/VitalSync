using GaWeCodes.Thessera.Application.ReadModels;
using GaWeCodes.Thessera.Domain.Aggregates;
using Microsoft.EntityFrameworkCore;
using VitalSync.People.Domain.Measurements;
using VitalSync.People.Domain.Persons;
using VitalSync.People.Infrastructure.Persistence;

namespace VitalSync.People.Infrastructure.Measurements.ReadModels;

internal sealed class MeasurementHistoryReadModelRebuilder(PeopleReadDbContext context)
    : IReadModelRebuilder<MeasurementHistory, PersonId>
{
    public async Task ClearAsync(CancellationToken cancellationToken)
    {
        await context.MeasurementEntries.ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        await context.MeasurementHistories.ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task RebuildAsync(MeasurementHistory aggregate, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(aggregate);

        var personId = aggregate.Id.Value;
        context.MeasurementHistories.Add(new MeasurementHistoryRow
        {
            PersonId = personId,
            Version = ((IStateOwner)aggregate).Version,
        });
        AddEntries(personId, MeasurementKind.BodyWeight, aggregate.BodyWeights, value => value);
        AddEntries(personId, MeasurementKind.Height, aggregate.Heights, value => value);
        AddEntries(personId, MeasurementKind.DailyActivityLevel, aggregate.DailyActivityLevels, value => (int)value);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private void AddEntries<TValue>(
        Guid personId,
        MeasurementKind kind,
        IReadOnlyDictionary<DateOnly, RecordedValue<TValue>> entries,
        Func<TValue, decimal> convert)
        where TValue : struct =>
        context.MeasurementEntries.AddRange(entries.Select(entry => new MeasurementEntryRow
        {
            PersonId = personId,
            Kind = kind,
            Day = entry.Key,
            Value = convert(entry.Value.Value),
            RecordedAt = entry.Value.RecordedAt,
        }));
}
