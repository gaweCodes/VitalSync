namespace VitalSync.Bff.Contracts;

public sealed record MeasurementHistoryDocument(
    DateOnly Today,
    IReadOnlyList<BodyWeightEntryDocument> BodyWeights,
    IReadOnlyList<HeightEntryDocument> Heights,
    IReadOnlyList<DailyActivityLevelEntryDocument> DailyActivityLevels);