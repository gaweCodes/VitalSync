namespace VitalSync.People.Infrastructure.Measurements.ReadModels;

internal sealed class MeasurementEntryRow
{
    public Guid PersonId { get; init; }

    public MeasurementKind Kind { get; init; }

    public DateOnly Day { get; init; }

    public decimal Value { get; set; }

    public DateTimeOffset RecordedAt { get; set; }
}