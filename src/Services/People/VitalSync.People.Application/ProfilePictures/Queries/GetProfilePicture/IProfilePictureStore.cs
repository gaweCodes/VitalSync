using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.ProfilePictures.Queries.GetProfilePicture;

public interface IProfilePictureStore
{
    Task<ProfilePictureView?> FindAsync(PersonId personId, CancellationToken cancellationToken);
}
