using Microsoft.EntityFrameworkCore;
using VitalSync.People.Application.Persons.Queries.GetProfile;
using VitalSync.People.Domain.Persons;
using VitalSync.People.Infrastructure.Persistence;

namespace VitalSync.People.Infrastructure.Persons.ReadModels;

internal sealed class ProfileStore(PeopleReadDbContext context) : IProfileStore
{
    public Task<ProfileView?> FindAsync(PersonId personId, CancellationToken cancellationToken) =>
        context.Profiles
            .AsNoTracking()
            .Where(profile => profile.PersonId == personId.Value)
            .Select(profile => new ProfileView(
                profile.DisplayName,
                profile.DateOfBirth,
                profile.BiologicalSex,
                context.ProfilePictures
                    .Where(picture => picture.PersonId == profile.PersonId)
                    .Select(picture => (Guid?)picture.PictureId)
                    .FirstOrDefault()))
            .SingleOrDefaultAsync(cancellationToken);
}