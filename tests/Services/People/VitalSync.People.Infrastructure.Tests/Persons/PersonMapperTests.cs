using GaWeCodes.Thessera.Application.DomainEvents;
using GaWeCodes.Thessera.Testing;
using VitalSync.People.Domain.Identities;
using VitalSync.People.Domain.Persons;
using VitalSync.People.Infrastructure.Persons.Messaging;
using VitalSync.People.IntegrationEvents.Persons;

namespace VitalSync.People.Infrastructure.Tests.Persons;

public sealed class PersonMapperTests
{
    private static readonly PersonId PersonId = PersonId.New();
    private static readonly DomainEventMetadata Metadata = TestMetadata.For<Person>(
        PersonId,
        3,
        Guid.NewGuid(),
        new DateTimeOffset(2026, 3, 14, 8, 30, 0, TimeSpan.Zero));

    [Fact]
    public void A_created_person_is_published_with_its_id_only()
    {
        var published = new PersonCreatedMapper().Map(
            new PersonCreated(PersonId, "Anna", new AuthenticatedIdentityKey("pseudonym")),
            Metadata);

        Assert.Equal(
            new ProfileCreatedIntegrationEvent(PersonId.Value, Metadata.EventId, Metadata.OccurredAt),
            Assert.Single(published));
    }

    [Fact]
    public void A_changed_profile_is_published_without_the_display_name_and_with_the_sex_as_text()
    {
        var published = new ProfileChangedMapper().Map(
            new ProfileChanged(PersonId, "Anna", new DateOnly(1990, 5, 1), BiologicalSex.Diverse),
            Metadata);

        Assert.Equal(
            new ProfileChangedIntegrationEvent(
                PersonId.Value,
                new DateOnly(1990, 5, 1),
                "Diverse",
                Metadata.EventId,
                Metadata.OccurredAt),
            Assert.Single(published));
    }

    [Fact]
    public void A_profile_without_birth_date_and_sex_is_published_with_empty_values()
    {
        var published = new ProfileChangedMapper().Map(new ProfileChanged(PersonId, "Anna", null, null), Metadata);

        var profileChanged = Assert.IsType<ProfileChangedIntegrationEvent>(Assert.Single(published));
        Assert.Null(profileChanged.DateOfBirth);
        Assert.Null(profileChanged.BiologicalSex);
    }

    [Fact]
    public void A_changed_time_zone_is_published_with_its_new_value()
    {
        var published = new TimeZoneChangedMapper().Map(new TimeZoneChanged(PersonId, "America/New_York"), Metadata);

        Assert.Equal(
            new TimeZoneChangedIntegrationEvent(PersonId.Value, "America/New_York", Metadata.EventId, Metadata.OccurredAt),
            Assert.Single(published));
    }

    [Fact]
    public void A_changed_first_day_of_week_is_published_as_text()
    {
        var published = new FirstDayOfWeekChangedMapper().Map(
            new FirstDayOfWeekChanged(PersonId, DayOfWeek.Sunday),
            Metadata);

        Assert.Equal(
            new FirstDayOfWeekChangedIntegrationEvent(PersonId.Value, "Sunday", Metadata.EventId, Metadata.OccurredAt),
            Assert.Single(published));
    }

    [Fact]
    public void A_removed_person_is_published_without_its_pseudonyms()
    {
        var published = new PersonRemovedMapper().Map(
            new PersonRemoved(PersonId, [new AuthenticatedIdentityKey("pseudonym")]),
            Metadata);

        Assert.Equal(
            new PersonRemovedIntegrationEvent(PersonId.Value, Metadata.EventId, Metadata.OccurredAt),
            Assert.Single(published));
    }
}