using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Measurements.Queries.GetMeasurementHistory;

public interface IMeasurementHistoryStore
{
    Task<MeasurementHistoryView?> FindAsync(PersonId personId, CancellationToken cancellationToken);
}
