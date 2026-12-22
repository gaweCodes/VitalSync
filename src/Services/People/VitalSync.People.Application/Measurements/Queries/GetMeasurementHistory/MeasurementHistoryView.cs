using VitalSync.People.Domain.Measurements;

namespace VitalSync.People.Application.Measurements.Queries.GetMeasurementHistory;

public sealed record MeasurementHistoryView(
    DateOnly Today,
    IReadOnlyList<MeasurementEntry<decimal>> BodyWeights,
    IReadOnlyList<MeasurementEntry<int>> Heights,
    IReadOnlyList<MeasurementEntry<DailyActivityLevel>> DailyActivityLevels)
{
    public decimal? CurrentBodyWeight => Latest(BodyWeights);

    public int? CurrentHeight => Latest(Heights);

    public DailyActivityLevel? CurrentDailyActivityLevel => Latest(DailyActivityLevels);

    private static TValue? Latest<TValue>(IReadOnlyList<MeasurementEntry<TValue>> entries)
        where TValue : struct =>
        entries.Count == 0 ? null : entries[^1].Value;
}

public sealed record MeasurementEntry<TValue>(DateOnly Day, TValue Value, DateTime RecordedAt);
