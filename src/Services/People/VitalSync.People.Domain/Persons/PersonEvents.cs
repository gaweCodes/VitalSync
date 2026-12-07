using GaWeCodes.Thessera.Domain.Events;
using GaWeCodes.Thessera.Domain.Naming;
using GaWeCodes.Thessera.Domain.Privacy;
using VitalSync.People.Domain.Identities;

namespace VitalSync.People.Domain.Persons;

[EventName("person-created-v1")]
public sealed record PersonCreated(
    [property: DataSubject] PersonId PersonId,
    [property: PersonalData] string DisplayName,
    AuthenticatedIdentityKey Pseudonym) : DomainEvent;

[EventName("profile-changed-v1")]
public sealed record ProfileChanged(
    [property: DataSubject] PersonId PersonId,
    [property: PersonalData] string DisplayName,
    [property: PersonalData] DateOnly? DateOfBirth,
    [property: PersonalData] BiologicalSex? BiologicalSex) : DomainEvent;

[EventName("time-zone-changed-v1")]
public sealed record TimeZoneChanged(
    [property: DataSubject] PersonId PersonId,
    [property: PersonalData] string TimeZone) : DomainEvent;

[EventName("first-day-of-week-changed-v1")]
public sealed record FirstDayOfWeekChanged(PersonId PersonId, DayOfWeek FirstDayOfWeek) : DomainEvent;

[EventName("pseudonym-added-v1")]
public sealed record PseudonymAdded(PersonId PersonId, AuthenticatedIdentityKey Pseudonym) : DomainEvent;

[EventName("pseudonym-removed-v1")]
public sealed record PseudonymRemoved(PersonId PersonId, AuthenticatedIdentityKey Pseudonym) : DomainEvent;

[EventName("person-removed-v1")]
public sealed record PersonRemoved(PersonId PersonId, IReadOnlyList<AuthenticatedIdentityKey> Pseudonyms) : DomainEvent
{
    public bool Equals(PersonRemoved? other) =>
        other is not null
        && base.Equals(other)
        && PersonId == other.PersonId
        && Pseudonyms.SequenceEqual(other.Pseudonyms);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(base.GetHashCode());
        hash.Add(PersonId);
        foreach (var pseudonym in Pseudonyms)
        {
            hash.Add(pseudonym);
        }

        return hash.ToHashCode();
    }
}
