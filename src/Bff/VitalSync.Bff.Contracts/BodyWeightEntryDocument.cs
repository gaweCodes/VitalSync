namespace VitalSync.Bff.Contracts;

public sealed record BodyWeightEntryDocument(DateOnly Day, decimal Kilograms, DateTime RecordedAt);