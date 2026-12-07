using VitalSync.People.Domain.Identities;
using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Domain.Tests.Persons;

public sealed class PersonTests
{
    private static readonly DateOnly Today = new(2026, 3, 15);
    private static readonly AuthenticatedIdentityKey FirstPseudonym = new("1:3q2-7Pv0aZ");
    private static readonly AuthenticatedIdentityKey SecondPseudonym = new("1:Xy9_k2LmQw");

    [Fact]
    public void A_new_person_has_its_display_name_its_pseudonym_and_the_swiss_defaults()
    {
        var personId = PersonId.New();

        var person = Person.Create(personId, DisplayName.From("Anna Muster"), FirstPseudonym);

        Assert.Equal(personId, person.Id);
        Assert.Equal("Anna Muster", person.DisplayName);
        Assert.Null(person.DateOfBirth);
        Assert.Null(person.BiologicalSex);
        Assert.Equal("Europe/Zurich", person.TimeZone);
        Assert.Equal(DayOfWeek.Monday, person.FirstDayOfWeek);
        Assert.Equal([FirstPseudonym], person.Pseudonyms);
        Assert.Equal(
            new PersonCreated(personId, "Anna Muster", FirstPseudonym),
            Assert.Single(person.DomainEvents));
    }

    [Fact]
    public void Every_broken_rule_of_a_new_person_is_reported_at_once() =>
        Assert.Equal(
            ["person.id.empty", "authenticated-identity.pseudonym.malformed"],
            Violations.CodesOf(() => Person.Create(default, DisplayName.From("Anna"), default)));

    [Fact]
    public void Changing_the_profile_sets_every_attribute()
    {
        var person = NewPerson();
        var dateOfBirth = DateOfBirth.From(new DateOnly(1990, 5, 1), Today);

        person.ChangeProfile(DisplayName.From("Anna"), dateOfBirth, BiologicalSex.Diverse);

        Assert.Equal("Anna", person.DisplayName);
        Assert.Equal(new DateOnly(1990, 5, 1), person.DateOfBirth);
        Assert.Equal(BiologicalSex.Diverse, person.BiologicalSex);
        Assert.Equal(
            new ProfileChanged(person.Id, "Anna", new DateOnly(1990, 5, 1), BiologicalSex.Diverse),
            person.DomainEvents.Last());
    }

    [Fact]
    public void Changing_the_profile_to_what_it_already_is_raises_nothing()
    {
        var person = NewPerson();

        person.ChangeProfile(DisplayName.From("Anna Muster"), null, null);

        Assert.Single(person.DomainEvents);
    }

    [Fact]
    public void An_undefined_biological_sex_is_rejected_in_the_profile() =>
        Assert.Equal(
            "person.biological-sex.unknown",
            Violations.CodeOf(() => NewPerson().ChangeProfile(DisplayName.From("Anna"), null, (BiologicalSex)3)));

    [Fact]
    public void Changing_the_time_zone_raises_an_event_only_for_another_zone()
    {
        var person = NewPerson();

        person.ChangeTimeZone(TimeZoneId.Default);
        person.ChangeTimeZone(TimeZoneId.From("America/New_York"));

        Assert.Equal("America/New_York", person.TimeZone);
        Assert.Collection(
            person.DomainEvents,
            created => Assert.IsType<PersonCreated>(created),
            changed => Assert.Equal(new TimeZoneChanged(person.Id, "America/New_York"), changed));
    }

    [Fact]
    public void Changing_the_first_day_of_the_week_raises_an_event_only_for_another_day()
    {
        var person = NewPerson();

        person.ChangeFirstDayOfWeek(DayOfWeek.Monday);
        person.ChangeFirstDayOfWeek(DayOfWeek.Sunday);

        Assert.Equal(DayOfWeek.Sunday, person.FirstDayOfWeek);
        Assert.Collection(
            person.DomainEvents,
            created => Assert.IsType<PersonCreated>(created),
            changed => Assert.Equal(new FirstDayOfWeekChanged(person.Id, DayOfWeek.Sunday), changed));
    }

    [Fact]
    public void An_undefined_first_day_of_the_week_is_rejected() =>
        Assert.Equal(
            "person.first-day-of-week.unknown",
            Violations.CodeOf(() => NewPerson().ChangeFirstDayOfWeek((DayOfWeek)7)));

    [Fact]
    public void Adding_a_pseudonym_the_person_already_lists_changes_nothing()
    {
        var person = NewPerson();

        person.AddPseudonym(SecondPseudonym);
        person.AddPseudonym(SecondPseudonym);
        person.AddPseudonym(FirstPseudonym);

        Assert.Equal([FirstPseudonym, SecondPseudonym], person.Pseudonyms);
        Assert.Equal(2, person.DomainEvents.Count);
    }

    [Fact]
    public void Taking_off_a_pseudonym_the_person_does_not_list_changes_nothing()
    {
        var person = NewPerson();

        person.RemovePseudonym(SecondPseudonym);
        person.RemovePseudonym(FirstPseudonym);

        Assert.Empty(person.Pseudonyms);
        Assert.Equal(new PseudonymRemoved(person.Id, FirstPseudonym), person.DomainEvents.Last());
        Assert.Equal(2, person.DomainEvents.Count);
    }

    [Fact]
    public void Removing_the_person_carries_its_pseudonyms_and_nothing_else()
    {
        var person = NewPerson();
        person.AddPseudonym(SecondPseudonym);

        person.Remove();

        Assert.Equal(
            new PersonRemoved(person.Id, [FirstPseudonym, SecondPseudonym]),
            person.DomainEvents.Last());
    }

    private static Person NewPerson() => Person.Create(PersonId.New(), DisplayName.From("Anna Muster"), FirstPseudonym);
}
