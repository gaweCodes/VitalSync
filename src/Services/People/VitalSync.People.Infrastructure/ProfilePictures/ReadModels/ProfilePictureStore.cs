using Microsoft.EntityFrameworkCore;
using VitalSync.People.Application.ProfilePictures.Queries.GetProfilePicture;
using VitalSync.People.Domain.Persons;
using VitalSync.People.Infrastructure.Persistence;

namespace VitalSync.People.Infrastructure.ProfilePictures.ReadModels;

internal sealed class ProfilePictureStore(PeopleReadDbContext context) : IProfilePictureStore
{
    public async Task<ProfilePictureView?> FindAsync(PersonId personId, CancellationToken cancellationToken)
    {
        var row = await context.ProfilePictures
            .AsNoTracking()
            .SingleOrDefaultAsync(picture => picture.PersonId == personId.Value, cancellationToken)
            .ConfigureAwait(false);

        return row is null ? null : new ProfilePictureView(row.Image, row.Format, row.PictureId);
    }
}