using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Measurements.Commands;

public interface IPersonTimeZones
{
    Task<string?> FindAsync(PersonId personId, CancellationToken cancellationToken);
}
