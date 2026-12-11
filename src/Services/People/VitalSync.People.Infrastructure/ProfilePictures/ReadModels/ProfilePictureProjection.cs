using GaWeCodes.Thessera.Application.DomainEvents;
using Microsoft.EntityFrameworkCore;
using VitalSync.People.Domain.ProfilePictures;
using VitalSync.People.Infrastructure.Persistence;

namespace VitalSync.People.Infrastructure.ProfilePictures.ReadModels;

internal sealed class ProfilePictureProjection(PeopleReadDbContext context)
    : IProjectionHandler<ProfilePictureUploaded>,
      IProjectionHandler<ProfilePictureDeleted>
{
    public async Task HandleAsync(ProfilePictureUploaded domainEvent, DomainEventMetadata metadata, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        ArgumentNullException.ThrowIfNull(metadata);

        var row = await context.ProfilePictures.FindAsync([domainEvent.PersonId.Value], cancellationToken).ConfigureAwait(false);
        if (row is null)
        {
            row = new ProfilePictureRow { PersonId = domainEvent.PersonId.Value };
            context.ProfilePictures.Add(row);
        }
        else if (row.Version >= metadata.Version)
        {
            return;
        }

        row.PictureId = domainEvent.PictureId;
        row.Format = domainEvent.Format;
        row.Image = domainEvent.Image.ToArray();
        row.Version = metadata.Version;
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task HandleAsync(ProfilePictureDeleted domainEvent, DomainEventMetadata metadata, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        ArgumentNullException.ThrowIfNull(metadata);

        await context.ProfilePictures
            .Where(row => row.PersonId == domainEvent.PersonId.Value && row.Version < metadata.Version)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);
    }
}