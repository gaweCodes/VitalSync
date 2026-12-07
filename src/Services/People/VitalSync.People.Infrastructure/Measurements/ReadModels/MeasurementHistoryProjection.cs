using GaWeCodes.Thessera.Application.DomainEvents;
using Microsoft.EntityFrameworkCore;
using VitalSync.People.Domain.Measurements;
using VitalSync.People.Domain.Persons;
using VitalSync.People.Infrastructure.Persistence;

namespace VitalSync.People.Infrastructure.Measurements.ReadModels;

internal sealed class MeasurementHistoryProjection(PeopleReadDbContext context)
    : IProjectionHandler<BodyWeightRecorded>,
      IProjectionHandler<BodyWeightCorrected>,
      IProjectionHandler<BodyWeightRemoved>,
      IProjectionHandler<HeightRecorded>,
      IProjectionHandler<HeightCorrected>,
      IProjectionHandler<HeightRemoved>,
      IProjectionHandler<DailyActivityLevelRecorded>,
      IProjectionHandler<DailyActivityLevelCorrected>,
      IProjectionHandler<DailyActivityLevelRemoved>,
      IProjectionHandler<MeasurementHistoryRemoved>
{
    public Task HandleAsync(BodyWeightRecorded domainEvent, DomainEventMetadata metadata, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        return SetAsync(domainEvent.PersonId, MeasurementKind.BodyWeight, domainEvent.Day, domainEvent.Kilograms, domainEvent.RecordedAt, metadata, cancellationToken);
    }

    public Task HandleAsync(BodyWeightCorrected domainEvent, DomainEventMetadata metadata, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        return SetAsync(domainEvent.PersonId, MeasurementKind.BodyWeight, domainEvent.Day, domainEvent.Kilograms, domainEvent.RecordedAt, metadata, cancellationToken);
    }

    public Task HandleAsync(BodyWeightRemoved domainEvent, DomainEventMetadata metadata, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        return RemoveAsync(domainEvent.PersonId, MeasurementKind.BodyWeight, domainEvent.Day, metadata, cancellationToken);
    }

    public Task HandleAsync(HeightRecorded domainEvent, DomainEventMetadata metadata, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        return SetAsync(domainEvent.PersonId, MeasurementKind.Height, domainEvent.Day, domainEvent.Centimetres, domainEvent.RecordedAt, metadata, cancellationToken);
    }

    public Task HandleAsync(HeightCorrected domainEvent, DomainEventMetadata metadata, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        return SetAsync(domainEvent.PersonId, MeasurementKind.Height, domainEvent.Day, domainEvent.Centimetres, domainEvent.RecordedAt, metadata, cancellationToken);
    }

    public Task HandleAsync(HeightRemoved domainEvent, DomainEventMetadata metadata, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        return RemoveAsync(domainEvent.PersonId, MeasurementKind.Height, domainEvent.Day, metadata, cancellationToken);
    }

    public Task HandleAsync(DailyActivityLevelRecorded domainEvent, DomainEventMetadata metadata, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        return SetAsync(domainEvent.PersonId, MeasurementKind.DailyActivityLevel, domainEvent.Day, (int)domainEvent.Level, domainEvent.RecordedAt, metadata, cancellationToken);
    }

    public Task HandleAsync(DailyActivityLevelCorrected domainEvent, DomainEventMetadata metadata, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        return SetAsync(domainEvent.PersonId, MeasurementKind.DailyActivityLevel, domainEvent.Day, (int)domainEvent.Level, domainEvent.RecordedAt, metadata, cancellationToken);
    }

    public Task HandleAsync(DailyActivityLevelRemoved domainEvent, DomainEventMetadata metadata, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        return RemoveAsync(domainEvent.PersonId, MeasurementKind.DailyActivityLevel, domainEvent.Day, metadata, cancellationToken);
    }

    public async Task HandleAsync(MeasurementHistoryRemoved domainEvent, DomainEventMetadata metadata, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);

        await context.MeasurementEntries
            .Where(entry => entry.PersonId == domainEvent.PersonId.Value)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);
        await context.MeasurementHistories
            .Where(history => history.PersonId == domainEvent.PersonId.Value)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task SetAsync(
        PersonId personId,
        MeasurementKind kind,
        DateOnly day,
        decimal value,
        DateTimeOffset recordedAt,
        DomainEventMetadata metadata,
        CancellationToken cancellationToken)
    {
        if (await AdvanceAsync(personId, metadata, cancellationToken).ConfigureAwait(false) is false)
        {
            return;
        }

        var entry = await context.MeasurementEntries.FindAsync([personId.Value, kind, day], cancellationToken).ConfigureAwait(false);
        if (entry is null)
        {
            entry = new MeasurementEntryRow { PersonId = personId.Value, Kind = kind, Day = day };
            context.MeasurementEntries.Add(entry);
        }

        entry.Value = value;
        entry.RecordedAt = recordedAt;
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task RemoveAsync(
        PersonId personId,
        MeasurementKind kind,
        DateOnly day,
        DomainEventMetadata metadata,
        CancellationToken cancellationToken)
    {
        if (await AdvanceAsync(personId, metadata, cancellationToken).ConfigureAwait(false) is false)
        {
            return;
        }

        if (await context.MeasurementEntries.FindAsync([personId.Value, kind, day], cancellationToken).ConfigureAwait(false) is { } entry)
        {
            context.MeasurementEntries.Remove(entry);
        }

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task<bool> AdvanceAsync(PersonId personId, DomainEventMetadata metadata, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(metadata);

        var history = await context.MeasurementHistories.FindAsync([personId.Value], cancellationToken).ConfigureAwait(false);
        if (history is null)
        {
            context.MeasurementHistories.Add(new MeasurementHistoryRow { PersonId = personId.Value, Version = metadata.Version });
            return true;
        }

        if (history.Version >= metadata.Version)
        {
            return false;
        }

        history.Version = metadata.Version;
        return true;
    }
}