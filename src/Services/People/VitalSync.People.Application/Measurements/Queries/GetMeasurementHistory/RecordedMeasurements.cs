using VitalSync.People.Domain.Measurements;

namespace VitalSync.People.Application.Measurements.Queries.GetMeasurementHistory;

public sealed record RecordedMeasurements(
    IReadOnlyList<RecordedMeasurement<decimal>> BodyWeights,
    IReadOnlyList<RecordedMeasurement<int>> Heights,
    IReadOnlyList<RecordedMeasurement<DailyActivityLevel>> DailyActivityLevels);

public sealed record RecordedMeasurement<TValue>(DateOnly Day, TValue Value, DateTimeOffset RecordedAt);
