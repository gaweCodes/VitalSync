using GaWeCodes.Thessera.Application.DomainEvents;
using Microsoft.EntityFrameworkCore;
using VitalSync.People.Domain.Persons;
using VitalSync.People.Infrastructure.Persistence;

namespace VitalSync.People.Infrastructure.Persons.ReadModels;

internal sealed class ProfileProjection(PeopleReadDbContext context)
    : IProjectionHandler<PersonCreated>,
      IProjectionHandler<ProfileChanged>,
      IProjectionHandler<PersonRemoved>
{
    public async Task HandleAsync(PersonCreated domainEvent, DomainEventMetadata metadata, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        ArgumentNullException.ThrowIfNull(metadata);

        if (await context.Profiles.FindAsync([domainEvent.PersonId.Value], cancellationToken).ConfigureAwait(false) is not null)
        {
            return;
        }

        context.Profiles.Add(new ProfileRow
        {
            PersonId = domainEvent.PersonId.Value,
            DisplayName = domainEvent.DisplayName,
            Version = metadata.Version,
        });
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task HandleAsync(ProfileChanged domainEvent, DomainEventMetadata metadata, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        ArgumentNullException.ThrowIfNull(metadata);

        var row = await context.Profiles.FindAsync([domainEvent.PersonId.Value], cancellationToken).ConfigureAwait(false);
        if (row is null || row.Version >= metadata.Version)
        {
            return;
        }

        row.DisplayName = domainEvent.DisplayName;
        row.DateOfBirth = domainEvent.DateOfBirth;
        row.BiologicalSex = domainEvent.BiologicalSex;
        row.Version = metadata.Version;
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task HandleAsync(PersonRemoved domainEvent, DomainEventMetadata metadata, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);

        await context.Profiles
            .Where(row => row.PersonId == domainEvent.PersonId.Value)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);
    }
}