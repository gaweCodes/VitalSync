using System.Collections.Immutable;
using GaWeCodes.Thessera.Domain.Aggregates;
using GaWeCodes.Thessera.Domain.Events;
using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Domain.Measurements;

public sealed record MeasurementHistoryState(
    PersonId Id,
    ImmutableSortedDictionary<DateOnly, RecordedValue<decimal>> BodyWeights,
    ImmutableSortedDictionary<DateOnly, RecordedValue<int>> Heights,
    ImmutableSortedDictionary<DateOnly, RecordedValue<DailyActivityLevel>> DailyActivityLevels)
    : AggregateState<MeasurementHistoryState, PersonId>
{
    public static MeasurementHistoryState Empty => new(
        default,
        ImmutableSortedDictionary<DateOnly, RecordedValue<decimal>>.Empty,
        ImmutableSortedDictionary<DateOnly, RecordedValue<int>>.Empty,
        ImmutableSortedDictionary<DateOnly, RecordedValue<DailyActivityLevel>>.Empty);

    public override MeasurementHistoryState Apply(IDomainEvent domainEvent) => domainEvent switch
    {
        BodyWeightRecorded recorded => this with
        {
            Id = recorded.PersonId,
            BodyWeights = BodyWeights.SetItem(recorded.Day, new(recorded.Kilograms, recorded.RecordedAt)),
        },
        BodyWeightCorrected corrected => this with
        {
            BodyWeights = BodyWeights.SetItem(corrected.Day, new(corrected.Kilograms, corrected.RecordedAt)),
        },
        BodyWeightRemoved removed => this with { BodyWeights = BodyWeights.Remove(removed.Day) },
        HeightRecorded recorded => this with
        {
            Id = recorded.PersonId,
            Heights = Heights.SetItem(recorded.Day, new(recorded.Centimetres, recorded.RecordedAt)),
        },
        HeightCorrected corrected => this with
        {
            Heights = Heights.SetItem(corrected.Day, new(corrected.Centimetres, corrected.RecordedAt)),
        },
        HeightRemoved removed => this with { Heights = Heights.Remove(removed.Day) },
        DailyActivityLevelRecorded recorded => this with
        {
            Id = recorded.PersonId,
            DailyActivityLevels = DailyActivityLevels.SetItem(recorded.Day, new(recorded.Level, recorded.RecordedAt)),
        },
        DailyActivityLevelCorrected corrected => this with
        {
            DailyActivityLevels = DailyActivityLevels.SetItem(corrected.Day, new(corrected.Level, corrected.RecordedAt)),
        },
        DailyActivityLevelRemoved removed => this with
        {
            DailyActivityLevels = DailyActivityLevels.Remove(removed.Day),
        },
        MeasurementHistoryRemoved => this,
        _ => this,
    };
}
