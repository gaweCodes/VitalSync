using VitalSync.People.Domain.Measurements;

namespace VitalSync.People.Application.Measurements.Queries.GetMeasurementHistory;

public sealed record MeasurementHistoryView(
    decimal? CurrentBodyWeight,
    int? CurrentHeight,
    DailyActivityLevel? CurrentDailyActivityLevel,
    IReadOnlyList<MeasurementEntry<decimal>> BodyWeights,
    IReadOnlyList<MeasurementEntry<int>> Heights,
    IReadOnlyList<MeasurementEntry<DailyActivityLevel>> DailyActivityLevels)
{
    public static MeasurementHistoryView Empty { get; } = new(null, null, null, [], [], []);
}

public sealed record MeasurementEntry<TValue>(DateOnly Day, TValue Value, DateTimeOffset RecordedAt);
