using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Measurements.Queries.GetMeasurementHistory;

public sealed record GetMeasurementHistoryQuery(PersonId PersonId) : IQuery<MeasurementHistoryView>;
