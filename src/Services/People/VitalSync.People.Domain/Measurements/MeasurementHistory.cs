using System.Collections.Immutable;
using GaWeCodes.Thessera.Domain.Aggregates;
using GaWeCodes.Thessera.Domain.Events;
using GaWeCodes.Thessera.Domain.Naming;
using GaWeCodes.Thessera.Domain.Rules;
using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Domain.Measurements;

[AggregateName("measurement-history")]
public sealed class MeasurementHistory : EventSourcedAggregateRoot<PersonId, MeasurementHistoryState>
{
    private MeasurementHistory() : base(MeasurementHistoryState.Empty)
    {
    }

    public decimal? CurrentBodyWeight => Latest(State.BodyWeights);

    public int? CurrentHeight => Latest(State.Heights);

    public DailyActivityLevel? CurrentDailyActivityLevel => Latest(State.DailyActivityLevels);

    public IReadOnlyDictionary<DateOnly, RecordedValue<decimal>> BodyWeights => State.BodyWeights;

    public IReadOnlyDictionary<DateOnly, RecordedValue<int>> Heights => State.Heights;

    public IReadOnlyDictionary<DateOnly, RecordedValue<DailyActivityLevel>> DailyActivityLevels => State.DailyActivityLevels;

    public static MeasurementHistory StartWith(PersonId personId, RecordedDay day, BodyWeight bodyWeight)
    {
        var history = Start(personId);
        history.Record(personId, day, bodyWeight);
        return history;
    }

    public static MeasurementHistory StartWith(PersonId personId, RecordedDay day, Height height)
    {
        var history = Start(personId);
        history.Record(personId, day, height);
        return history;
    }

    public static MeasurementHistory StartWith(PersonId personId, RecordedDay day, DailyActivityLevel level)
    {
        var history = Start(personId);
        history.Record(personId, day, level);
        return history;
    }

    public decimal? BodyWeightOn(DateOnly day) => ValueOn(State.BodyWeights, day);

    public int? HeightOn(DateOnly day) => ValueOn(State.Heights, day);

    public DailyActivityLevel? DailyActivityLevelOn(DateOnly day) => ValueOn(State.DailyActivityLevels, day);

    public void Record(RecordedDay day, BodyWeight bodyWeight) => Record(Id, day, bodyWeight);

    public void Record(RecordedDay day, Height height) => Record(Id, day, height);

    public void Record(RecordedDay day, DailyActivityLevel level) => Record(Id, day, level);

    public void RemoveBodyWeight(DateOnly day)
    {
        RuleChecker.CheckBusinessRule(new MeasurementMustExistOnDay(State.BodyWeights.ContainsKey(day)));
        RaiseEvent(new BodyWeightRemoved(Id, day));
    }

    public void RemoveHeight(DateOnly day)
    {
        RuleChecker.CheckBusinessRule(new MeasurementMustExistOnDay(State.Heights.ContainsKey(day)));
        RaiseEvent(new HeightRemoved(Id, day));
    }

    public void RemoveDailyActivityLevel(DateOnly day)
    {
        RuleChecker.CheckBusinessRule(new MeasurementMustExistOnDay(State.DailyActivityLevels.ContainsKey(day)));
        RaiseEvent(new DailyActivityLevelRemoved(Id, day));
    }

    public void Remove() => RaiseEvent(new MeasurementHistoryRemoved(Id));

    private static MeasurementHistory Start(PersonId personId)
    {
        RuleChecker.CheckValidationRule(new PersonIdMustNotBeEmpty(personId));
        return new MeasurementHistory();
    }

    private static TValue? Latest<TValue>(ImmutableSortedDictionary<DateOnly, RecordedValue<TValue>> values)
        where TValue : struct =>
        values.IsEmpty ? null : values.Values.Last().Value;

    private static TValue? ValueOn<TValue>(ImmutableSortedDictionary<DateOnly, RecordedValue<TValue>> values, DateOnly day)
        where TValue : struct =>
        values
            .Where(entry => entry.Key <= day)
            .Select(entry => (TValue?)entry.Value.Value)
            .LastOrDefault();

    private void Record(PersonId personId, RecordedDay day, BodyWeight bodyWeight)
    {
        ArgumentNullException.ThrowIfNull(day);
        ArgumentNullException.ThrowIfNull(bodyWeight);

        RecordOrCorrect(
            State.BodyWeights,
            day.Day,
            bodyWeight.Kilograms,
            new BodyWeightRecorded(personId, day.Day, bodyWeight.Kilograms, day.RecordedAt),
            new BodyWeightCorrected(personId, day.Day, bodyWeight.Kilograms, day.RecordedAt));
    }

    private void Record(PersonId personId, RecordedDay day, Height height)
    {
        ArgumentNullException.ThrowIfNull(day);
        ArgumentNullException.ThrowIfNull(height);

        RecordOrCorrect(
            State.Heights,
            day.Day,
            height.Centimetres,
            new HeightRecorded(personId, day.Day, height.Centimetres, day.RecordedAt),
            new HeightCorrected(personId, day.Day, height.Centimetres, day.RecordedAt));
    }

    private void Record(PersonId personId, RecordedDay day, DailyActivityLevel level)
    {
        ArgumentNullException.ThrowIfNull(day);
        RuleChecker.CheckValidationRule(new DailyActivityLevelMustBeKnown(level));

        RecordOrCorrect(
            State.DailyActivityLevels,
            day.Day,
            level,
            new DailyActivityLevelRecorded(personId, day.Day, level, day.RecordedAt),
            new DailyActivityLevelCorrected(personId, day.Day, level, day.RecordedAt));
    }

    private void RecordOrCorrect<TValue>(
        ImmutableSortedDictionary<DateOnly, RecordedValue<TValue>> values,
        DateOnly day,
        TValue value,
        IDomainEvent recorded,
        IDomainEvent corrected)
        where TValue : struct
    {
        if (!values.TryGetValue(day, out var existing))
        {
            RaiseEvent(recorded);
        }
        else if (!EqualityComparer<TValue>.Default.Equals(existing.Value, value))
        {
            RaiseEvent(corrected);
        }
    }
}
