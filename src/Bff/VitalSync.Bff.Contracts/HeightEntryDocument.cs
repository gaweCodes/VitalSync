namespace VitalSync.Bff.Contracts;

public sealed record HeightEntryDocument(DateOnly Day, int Centimetres, DateTime RecordedAt);