using GaWeCodes.Thessera.Domain.Aggregates;
using GaWeCodes.Thessera.Domain.Naming;
using GaWeCodes.Thessera.Domain.Rules;
using VitalSync.People.Domain.Identities;

namespace VitalSync.People.Domain.Persons;

[AggregateName("person")]
public sealed class Person : AggregateRoot<PersonId, PersonState>
{
    private Person() : base(PersonState.Empty)
    {
    }

    public string DisplayName => State.DisplayName;

    public DateOnly? DateOfBirth => State.DateOfBirth;

    public BiologicalSex? BiologicalSex => State.BiologicalSex;

    public string TimeZone => State.TimeZone;

    public DayOfWeek FirstDayOfWeek => State.FirstDayOfWeek;

    public IReadOnlyCollection<AuthenticatedIdentityKey> Pseudonyms => State.Pseudonyms;

    public static Person Create(PersonId personId, DisplayName displayName, AuthenticatedIdentityKey pseudonym)
    {
        ArgumentNullException.ThrowIfNull(displayName);
        RuleChecker.CheckAllValidationRules(
            new PersonIdMustNotBeEmpty(personId),
            new AuthenticatedIdentityKeyMustBeWellFormed(pseudonym));

        var person = new Person();
        person.RaiseEvent(new PersonCreated(personId, displayName.Value, pseudonym));
        return person;
    }

    public void ChangeProfile(DisplayName displayName, DateOfBirth? dateOfBirth, BiologicalSex? biologicalSex)
    {
        ArgumentNullException.ThrowIfNull(displayName);
        if (biologicalSex is { } sex)
        {
            RuleChecker.CheckValidationRule(new BiologicalSexMustBeKnown(sex));
        }

        var changed = new ProfileChanged(Id, displayName.Value, dateOfBirth?.Value, biologicalSex);
        if (changed.DisplayName != State.DisplayName
            || changed.DateOfBirth != State.DateOfBirth
            || changed.BiologicalSex != State.BiologicalSex)
        {
            RaiseEvent(changed);
        }
    }

    public void ChangeTimeZone(TimeZoneId timeZone)
    {
        ArgumentNullException.ThrowIfNull(timeZone);
        if (timeZone.Value != State.TimeZone)
        {
            RaiseEvent(new TimeZoneChanged(Id, timeZone.Value));
        }
    }

    public void ChangeFirstDayOfWeek(DayOfWeek firstDayOfWeek)
    {
        RuleChecker.CheckValidationRule(new FirstDayOfWeekMustBeKnown(firstDayOfWeek));
        if (firstDayOfWeek != State.FirstDayOfWeek)
        {
            RaiseEvent(new FirstDayOfWeekChanged(Id, firstDayOfWeek));
        }
    }

    public void AddPseudonym(AuthenticatedIdentityKey pseudonym)
    {
        RuleChecker.CheckValidationRule(new AuthenticatedIdentityKeyMustBeWellFormed(pseudonym));
        if (!State.Pseudonyms.Contains(pseudonym))
        {
            RaiseEvent(new PseudonymAdded(Id, pseudonym));
        }
    }

    public void RemovePseudonym(AuthenticatedIdentityKey pseudonym)
    {
        if (State.Pseudonyms.Contains(pseudonym))
        {
            RaiseEvent(new PseudonymRemoved(Id, pseudonym));
        }
    }

    public void Remove() => RaiseEvent(new PersonRemoved(Id, [.. State.Pseudonyms]));
}
