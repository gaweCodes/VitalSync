using Microsoft.EntityFrameworkCore;
using VitalSync.People.Application.Persons.Queries.GetPreferences;
using VitalSync.People.Domain.Persons;
using VitalSync.People.Infrastructure.Persistence;

namespace VitalSync.People.Infrastructure.Persons.ReadModels;

internal sealed class PreferencesStore(PeopleReadDbContext context) : IPreferencesStore
{
    public Task<PreferencesView?> FindAsync(PersonId personId, CancellationToken cancellationToken) =>
        context.Preferences
            .AsNoTracking()
            .Where(preferences => preferences.PersonId == personId.Value)
            .Select(preferences => new PreferencesView(preferences.TimeZone, preferences.FirstDayOfWeek))
            .SingleOrDefaultAsync(cancellationToken);
}