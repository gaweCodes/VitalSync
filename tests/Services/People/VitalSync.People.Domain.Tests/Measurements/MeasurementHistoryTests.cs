using VitalSync.People.Domain.Measurements;
using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Domain.Tests.Measurements;

public sealed class MeasurementHistoryTests
{
    private static readonly DateOnly Today = new(2026, 3, 15);

    private static readonly DateTimeOffset RecordedAt = new(2026, 3, 15, 7, 0, 0, TimeSpan.Zero);

    private readonly PersonId _personId = PersonId.New();

    [Fact]
    public void Starting_with_a_body_weight_records_it_for_the_person()
    {
        var history = MeasurementHistory.StartWith(_personId, Day(0), BodyWeight.FromKilograms(72.5m));

        Assert.Equal(_personId, history.Id);
        Assert.Equal(72.5m, history.CurrentBodyWeight);
        var recorded = Assert.IsType<BodyWeightRecorded>(Assert.Single(history.DomainEvents));
        Assert.Equal(new BodyWeightRecorded(_personId, Today, 72.5m, RecordedAt), recorded);
    }

    [Fact]
    public void Starting_with_a_height_or_an_activity_level_records_it_for_the_person()
    {
        var byHeight = MeasurementHistory.StartWith(_personId, Day(0), Height.FromCentimetres(180));
        var byLevel = MeasurementHistory.StartWith(_personId, Day(0), DailyActivityLevel.Sedentary);

        Assert.Equal(_personId, byHeight.Id);
        Assert.Equal(180, byHeight.CurrentHeight);
        Assert.IsType<HeightRecorded>(Assert.Single(byHeight.DomainEvents));
        Assert.Equal(_personId, byLevel.Id);
        Assert.Equal(DailyActivityLevel.Sedentary, byLevel.CurrentDailyActivityLevel);
        Assert.IsType<DailyActivityLevelRecorded>(Assert.Single(byLevel.DomainEvents));
    }

    [Fact]
    public void A_history_needs_a_person() =>
        Assert.Equal(
            "person.id.empty",
            Violations.CodeOf(() => MeasurementHistory.StartWith(default, Day(0), Height.FromCentimetres(180))));

    [Fact]
    public void Recording_another_value_on_the_same_day_corrects_it()
    {
        var history = MeasurementHistory.StartWith(_personId, Day(0), BodyWeight.FromKilograms(72.5m));

        history.Record(Day(0), BodyWeight.FromKilograms(72.0m));

        Assert.Equal(72.0m, history.CurrentBodyWeight);
        Assert.IsType<BodyWeightCorrected>(history.DomainEvents.Last());
    }

    [Fact]
    public void Recording_the_same_value_on_the_same_day_raises_nothing()
    {
        var history = MeasurementHistory.StartWith(_personId, Day(0), Height.FromCentimetres(180));

        history.Record(Day(0), Height.FromCentimetres(180));

        Assert.Single(history.DomainEvents);
    }

    [Fact]
    public void Each_kind_of_measurement_is_kept_on_its_own()
    {
        var history = MeasurementHistory.StartWith(_personId, Day(0), BodyWeight.FromKilograms(72.5m));

        history.Record(Day(0), Height.FromCentimetres(180));
        history.Record(Day(0), DailyActivityLevel.MostlyStandingOrWalking);

        Assert.Collection(
            history.DomainEvents,
            first => Assert.IsType<BodyWeightRecorded>(first),
            second => Assert.IsType<HeightRecorded>(second),
            third => Assert.IsType<DailyActivityLevelRecorded>(third));
        Assert.Equal(72.5m, history.CurrentBodyWeight);
        Assert.Equal(180, history.CurrentHeight);
        Assert.Equal(DailyActivityLevel.MostlyStandingOrWalking, history.CurrentDailyActivityLevel);
    }

    [Fact]
    public void The_value_on_a_day_is_the_one_last_recorded_up_to_that_day()
    {
        var history = MeasurementHistory.StartWith(_personId, Day(-10), BodyWeight.FromKilograms(75.0m));
        history.Record(Day(-5), BodyWeight.FromKilograms(74.0m));
        history.Record(Day(-1), BodyWeight.FromKilograms(73.0m));

        Assert.Null(history.BodyWeightOn(Today.AddDays(-11)));
        Assert.Equal(75.0m, history.BodyWeightOn(Today.AddDays(-6)));
        Assert.Equal(74.0m, history.BodyWeightOn(Today.AddDays(-5)));
        Assert.Equal(73.0m, history.BodyWeightOn(Today));
        Assert.Equal(73.0m, history.CurrentBodyWeight);
    }

    [Fact]
    public void A_value_recorded_late_for_an_earlier_day_does_not_become_the_current_one()
    {
        var history = MeasurementHistory.StartWith(_personId, Day(0), Height.FromCentimetres(180));

        history.Record(Day(-3), Height.FromCentimetres(179));

        Assert.Equal(180, history.CurrentHeight);
        Assert.Equal(179, history.HeightOn(Today.AddDays(-1)));
    }

    [Fact]
    public void Removing_a_value_falls_back_to_the_one_before()
    {
        var history = MeasurementHistory.StartWith(_personId, Day(-2), DailyActivityLevel.Sedentary);
        history.Record(Day(0), DailyActivityLevel.PhysicallyDemanding);

        history.RemoveDailyActivityLevel(Today);

        Assert.Equal(DailyActivityLevel.Sedentary, history.CurrentDailyActivityLevel);
        Assert.Equal(
            new DailyActivityLevelRemoved(_personId, Today),
            Assert.IsType<DailyActivityLevelRemoved>(history.DomainEvents.Last()));
    }

    [Fact]
    public void Removing_the_only_value_leaves_none()
    {
        var history = MeasurementHistory.StartWith(_personId, Day(0), BodyWeight.FromKilograms(72.5m));

        history.RemoveBodyWeight(Today);

        Assert.Null(history.CurrentBodyWeight);
        Assert.IsType<BodyWeightRemoved>(history.DomainEvents.Last());
    }

    [Fact]
    public void A_day_without_a_value_cannot_be_removed()
    {
        var history = MeasurementHistory.StartWith(_personId, Day(0), BodyWeight.FromKilograms(72.5m));

        Assert.Equal("measurement.day.no-value", Violations.BrokenRuleOf(() => history.RemoveHeight(Today)));
        Assert.Equal(
            "measurement.day.no-value",
            Violations.BrokenRuleOf(() => history.RemoveBodyWeight(Today.AddDays(-1))));
    }

    [Fact]
    public void Removing_the_history_raises_an_event_without_personal_data()
    {
        var history = MeasurementHistory.StartWith(_personId, Day(0), BodyWeight.FromKilograms(72.5m));

        history.Remove();

        Assert.Equal(new MeasurementHistoryRemoved(_personId), history.DomainEvents.Last());
    }

    [Fact]
    public void An_undefined_activity_level_is_rejected() =>
        Assert.Equal(
            "measurement.daily-activity-level.unknown",
            Violations.CodeOf(() => MeasurementHistory.StartWith(_personId, Day(0), (DailyActivityLevel)4)));

    [Fact]
    public void Applying_the_events_rebuilds_the_history()
    {
        var state = MeasurementHistoryState.Empty
            .Apply(new HeightRecorded(_personId, Today.AddDays(-1), 180, RecordedAt))
            .Apply(new BodyWeightRecorded(_personId, Today, 72.5m, RecordedAt))
            .Apply(new BodyWeightCorrected(_personId, Today, 72.0m, RecordedAt))
            .Apply(new HeightRemoved(_personId, Today.AddDays(-1)));

        Assert.Equal(_personId, state.Id);
        Assert.Equal(new RecordedValue<decimal>(72.0m, RecordedAt), state.BodyWeights[Today]);
        Assert.Empty(state.Heights);
    }

    [Fact]
    public void A_correction_keeps_the_time_it_was_recorded_and_the_same_value_keeps_the_first()
    {
        var corrected = RecordedAt.AddHours(2);
        var later = RecordedAt.AddHours(5);
        var history = MeasurementHistory.StartWith(_personId, Day(0), BodyWeight.FromKilograms(72.5m));
        history.Record(Day(-1), Height.FromCentimetres(180));

        history.Record(RecordedDay.From(Today, corrected, Today), BodyWeight.FromKilograms(72.0m));
        history.Record(RecordedDay.From(Today.AddDays(-1), later, Today), Height.FromCentimetres(180));

        Assert.Equal(new RecordedValue<decimal>(72.0m, corrected), history.BodyWeights[Today]);
        Assert.Equal(new RecordedValue<int>(180, RecordedAt), history.Heights[Today.AddDays(-1)]);
        Assert.Empty(history.DailyActivityLevels);
    }

    [Fact]
    public void Applying_an_erased_event_does_not_fail()
    {
        var state = MeasurementHistoryState.Empty.Apply(new BodyWeightRecorded(_personId, default, default, RecordedAt));

        Assert.Equal(0m, state.BodyWeights[default].Value);
    }

    private static RecordedDay Day(int offset) => RecordedDay.From(Today.AddDays(offset), RecordedAt, Today);
}
