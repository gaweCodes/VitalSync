using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Persons.Queries.GetPreferences;

public interface IPreferencesStore
{
    Task<PreferencesView?> FindAsync(PersonId personId, CancellationToken cancellationToken);
}
