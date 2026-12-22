using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Measurements.Queries.GetMeasurementHistory;

public interface IMeasurementHistoryStore
{
    Task<RecordedMeasurements> GetAsync(PersonId personId, CancellationToken cancellationToken);
}
