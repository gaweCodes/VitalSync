namespace VitalSync.People.Infrastructure.Measurements.ReadModels;

internal sealed class MeasurementHistoryRow
{
    public Guid PersonId { get; init; }

    public long Version { get; set; }
}