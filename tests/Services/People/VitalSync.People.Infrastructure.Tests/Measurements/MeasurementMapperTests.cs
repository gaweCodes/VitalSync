using GaWeCodes.Thessera.Application.DomainEvents;
using GaWeCodes.Thessera.Testing;
using VitalSync.People.Domain.Measurements;
using VitalSync.People.Domain.Persons;
using VitalSync.People.Infrastructure.Measurements.Messaging;
using VitalSync.People.IntegrationEvents.Measurements;

namespace VitalSync.People.Infrastructure.Tests.Measurements;

public sealed class MeasurementMapperTests
{
    private static readonly PersonId PersonId = PersonId.New();
    private static readonly DateOnly Day = new(2026, 3, 13);
    private static readonly DateTimeOffset RecordedAt = new(2026, 3, 13, 19, 0, 0, TimeSpan.Zero);
    private static readonly DomainEventMetadata Metadata = TestMetadata.For<MeasurementHistory>(
        PersonId,
        7,
        Guid.NewGuid(),
        new DateTimeOffset(2026, 3, 14, 8, 30, 0, TimeSpan.Zero));

    [Fact]
    public void A_recorded_and_a_corrected_body_weight_are_both_published_as_recorded()
    {
        var expected = new BodyWeightRecordedIntegrationEvent(
            PersonId.Value,
            Day,
            72.4m,
            RecordedAt,
            Metadata.EventId,
            Metadata.OccurredAt);

        Assert.Equal(
            expected,
            Assert.Single(new BodyWeightRecordedMapper().Map(new BodyWeightRecorded(PersonId, Day, 72.4m, RecordedAt), Metadata)));
        Assert.Equal(
            expected,
            Assert.Single(new BodyWeightCorrectedMapper().Map(new BodyWeightCorrected(PersonId, Day, 72.4m, RecordedAt), Metadata)));
    }

    [Fact]
    public void A_recorded_and_a_corrected_height_are_both_published_as_recorded()
    {
        var expected = new HeightRecordedIntegrationEvent(
            PersonId.Value,
            Day,
            178,
            RecordedAt,
            Metadata.EventId,
            Metadata.OccurredAt);

        Assert.Equal(
            expected,
            Assert.Single(new HeightRecordedMapper().Map(new HeightRecorded(PersonId, Day, 178, RecordedAt), Metadata)));
        Assert.Equal(
            expected,
            Assert.Single(new HeightCorrectedMapper().Map(new HeightCorrected(PersonId, Day, 178, RecordedAt), Metadata)));
    }

    [Fact]
    public void A_recorded_and_a_corrected_daily_activity_level_are_both_published_as_text()
    {
        var expected = new DailyActivityLevelRecordedIntegrationEvent(
            PersonId.Value,
            Day,
            "MostlyStandingOrWalking",
            RecordedAt,
            Metadata.EventId,
            Metadata.OccurredAt);

        Assert.Equal(
            expected,
            Assert.Single(new DailyActivityLevelRecordedMapper().Map(
                new DailyActivityLevelRecorded(PersonId, Day, DailyActivityLevel.MostlyStandingOrWalking, RecordedAt),
                Metadata)));
        Assert.Equal(
            expected,
            Assert.Single(new DailyActivityLevelCorrectedMapper().Map(
                new DailyActivityLevelCorrected(PersonId, Day, DailyActivityLevel.MostlyStandingOrWalking, RecordedAt),
                Metadata)));
    }

    [Fact]
    public void A_removed_measurement_is_published_with_its_day()
    {
        Assert.Equal(
            new BodyWeightRemovedIntegrationEvent(PersonId.Value, Day, Metadata.EventId, Metadata.OccurredAt),
            Assert.Single(new BodyWeightRemovedMapper().Map(new BodyWeightRemoved(PersonId, Day), Metadata)));
        Assert.Equal(
            new HeightRemovedIntegrationEvent(PersonId.Value, Day, Metadata.EventId, Metadata.OccurredAt),
            Assert.Single(new HeightRemovedMapper().Map(new HeightRemoved(PersonId, Day), Metadata)));
        Assert.Equal(
            new DailyActivityLevelRemovedIntegrationEvent(PersonId.Value, Day, Metadata.EventId, Metadata.OccurredAt),
            Assert.Single(new DailyActivityLevelRemovedMapper().Map(new DailyActivityLevelRemoved(PersonId, Day), Metadata)));
    }
}