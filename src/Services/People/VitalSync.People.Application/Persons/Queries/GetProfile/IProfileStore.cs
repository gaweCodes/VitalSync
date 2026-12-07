using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Persons.Queries.GetProfile;

public interface IProfileStore
{
    Task<ProfileView?> FindAsync(PersonId personId, CancellationToken cancellationToken);
}
