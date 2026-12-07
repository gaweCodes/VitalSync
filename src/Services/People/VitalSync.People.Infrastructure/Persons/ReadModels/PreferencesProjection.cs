using GaWeCodes.Thessera.Application.DomainEvents;
using Microsoft.EntityFrameworkCore;
using VitalSync.People.Domain.Persons;
using VitalSync.People.Infrastructure.Persistence;

namespace VitalSync.People.Infrastructure.Persons.ReadModels;

internal sealed class PreferencesProjection(PeopleReadDbContext context)
    : IProjectionHandler<PersonCreated>,
      IProjectionHandler<TimeZoneChanged>,
      IProjectionHandler<FirstDayOfWeekChanged>,
      IProjectionHandler<PersonRemoved>
{
    public async Task HandleAsync(PersonCreated domainEvent, DomainEventMetadata metadata, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        ArgumentNullException.ThrowIfNull(metadata);

        if (await context.Preferences.FindAsync([domainEvent.PersonId.Value], cancellationToken).ConfigureAwait(false) is not null)
        {
            return;
        }

        var initial = PersonState.Empty;
        context.Preferences.Add(new PreferencesRow
        {
            PersonId = domainEvent.PersonId.Value,
            TimeZone = initial.TimeZone,
            FirstDayOfWeek = initial.FirstDayOfWeek,
            Version = metadata.Version,
        });
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task HandleAsync(TimeZoneChanged domainEvent, DomainEventMetadata metadata, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        ArgumentNullException.ThrowIfNull(metadata);

        var row = await context.Preferences.FindAsync([domainEvent.PersonId.Value], cancellationToken).ConfigureAwait(false);
        if (row is null || row.Version >= metadata.Version)
        {
            return;
        }

        row.TimeZone = domainEvent.TimeZone;
        row.Version = metadata.Version;
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task HandleAsync(FirstDayOfWeekChanged domainEvent, DomainEventMetadata metadata, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        ArgumentNullException.ThrowIfNull(metadata);

        var row = await context.Preferences.FindAsync([domainEvent.PersonId.Value], cancellationToken).ConfigureAwait(false);
        if (row is null || row.Version >= metadata.Version)
        {
            return;
        }

        row.FirstDayOfWeek = domainEvent.FirstDayOfWeek;
        row.Version = metadata.Version;
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task HandleAsync(PersonRemoved domainEvent, DomainEventMetadata metadata, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);

        await context.Preferences
            .Where(row => row.PersonId == domainEvent.PersonId.Value)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);
    }
}