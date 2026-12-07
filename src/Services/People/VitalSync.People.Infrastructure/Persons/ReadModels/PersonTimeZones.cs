using Microsoft.EntityFrameworkCore;
using VitalSync.People.Application.Measurements.Commands;
using VitalSync.People.Domain.Persons;
using VitalSync.People.Infrastructure.Persistence;

namespace VitalSync.People.Infrastructure.Persons.ReadModels;

internal sealed class PersonTimeZones(PeopleReadDbContext context) : IPersonTimeZones
{
    public Task<string?> FindAsync(PersonId personId, CancellationToken cancellationToken) =>
        context.Preferences
            .AsNoTracking()
            .Where(preferences => preferences.PersonId == personId.Value)
            .Select(preferences => preferences.TimeZone)
            .SingleOrDefaultAsync(cancellationToken);
}