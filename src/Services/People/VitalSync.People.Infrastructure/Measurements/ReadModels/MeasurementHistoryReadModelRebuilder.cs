using GaWeCodes.Thessera.Application.ReadModels;
using GaWeCodes.Thessera.Domain.Aggregates;
using GaWeCodes.Thessera.Persistence.EfCore.Postgres.ReadModels;
using VitalSync.People.Domain.Measurements;
using VitalSync.People.Domain.Persons;
using VitalSync.People.Infrastructure.Persistence;

namespace VitalSync.People.Infrastructure.Measurements.ReadModels;

internal sealed class MeasurementHistoryReadModelRebuilder(PeopleReadDbContext context)
    : IStagedReadModelRebuilder<MeasurementHistory, PersonId>
{
    private readonly PostgresShadowTable<PeopleReadDbContext, MeasurementHistoryRow> _histories = new(context);
    private readonly PostgresShadowTable<PeopleReadDbContext, MeasurementEntryRow> _entries = new(context);

    public async Task BeginAsync(CancellationToken cancellationToken)
    {
        await _histories.BeginAsync(cancellationToken).ConfigureAwait(false);
        await _entries.BeginAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task RebuildAsync(MeasurementHistory aggregate, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(aggregate);

        var personId = aggregate.Id.Value;
        await _histories.WriteAsync(
            [new MeasurementHistoryRow { PersonId = personId, Version = ((IStateOwner)aggregate).Version }],
            cancellationToken).ConfigureAwait(false);
        await _entries.WriteAsync(
            [
                .. Entries(personId, MeasurementKind.BodyWeight, aggregate.BodyWeights, value => value),
                .. Entries(personId, MeasurementKind.Height, aggregate.Heights, value => value),
                .. Entries(personId, MeasurementKind.DailyActivityLevel, aggregate.DailyActivityLevels, value => (int)value),
            ],
            cancellationToken).ConfigureAwait(false);
    }

    public async Task SwapAsync(CancellationToken cancellationToken)
    {
        await _histories.SwapAsync(cancellationToken).ConfigureAwait(false);
        await _entries.SwapAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task AbortAsync(CancellationToken cancellationToken)
    {
        await _histories.AbortAsync(cancellationToken).ConfigureAwait(false);
        await _entries.AbortAsync(cancellationToken).ConfigureAwait(false);
    }

    private static IEnumerable<MeasurementEntryRow> Entries<TValue>(
        Guid personId,
        MeasurementKind kind,
        IReadOnlyDictionary<DateOnly, RecordedValue<TValue>> entries,
        Func<TValue, decimal> convert)
        where TValue : struct =>
        entries.Select(entry => new MeasurementEntryRow
        {
            PersonId = personId,
            Kind = kind,
            Day = entry.Key,
            Value = convert(entry.Value.Value),
            RecordedAt = entry.Value.RecordedAt,
        });
}