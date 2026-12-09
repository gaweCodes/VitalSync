using GaWeCodes.Thessera.Domain.Aggregates;
using GaWeCodes.Thessera.Domain.Events;
using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Domain.Identities;

public sealed record AuthenticatedIdentityState(AuthenticatedIdentityKey Id, PersonId PersonId)
    : AggregateState<AuthenticatedIdentityState, AuthenticatedIdentityKey>
{
    public static AuthenticatedIdentityState Empty => new(default, default);

    public override AuthenticatedIdentityState Apply(IDomainEvent domainEvent) => domainEvent switch
    {
        AuthenticatedIdentityMappedToNewPerson mapped => this with { Id = mapped.Pseudonym, PersonId = mapped.PersonId },
        AuthenticatedIdentityMappedToExistingPerson mapped => this with { Id = mapped.Pseudonym, PersonId = mapped.PersonId },
        AuthenticatedIdentityRemoved => this,
        _ => this,
    };
}
