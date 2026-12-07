namespace VitalSync.People.Domain.Measurements;

public sealed record RecordedValue<TValue>(TValue Value, DateTimeOffset RecordedAt)
    where TValue : struct;
