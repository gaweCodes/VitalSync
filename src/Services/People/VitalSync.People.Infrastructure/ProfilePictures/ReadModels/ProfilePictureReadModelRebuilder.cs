using GaWeCodes.Thessera.Application.ReadModels;
using GaWeCodes.Thessera.Domain.Aggregates;
using Microsoft.EntityFrameworkCore;
using VitalSync.People.Domain.Persons;
using VitalSync.People.Domain.ProfilePictures;
using VitalSync.People.Infrastructure.Persistence;

namespace VitalSync.People.Infrastructure.ProfilePictures.ReadModels;

internal sealed class ProfilePictureReadModelRebuilder(PeopleReadDbContext context)
    : IReadModelRebuilder<ProfilePicture, PersonId>
{
    public Task ClearAsync(CancellationToken cancellationToken) =>
        context.ProfilePictures.ExecuteDeleteAsync(cancellationToken);

    public async Task RebuildAsync(ProfilePicture aggregate, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(aggregate);

        context.ProfilePictures.Add(new ProfilePictureRow
        {
            PersonId = aggregate.Id.Value,
            PictureId = aggregate.PictureId.Value,
            Format = aggregate.Format,
            Image = aggregate.Image.ToArray(),
            Version = ((IStateOwner)aggregate).Version,
        });
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}