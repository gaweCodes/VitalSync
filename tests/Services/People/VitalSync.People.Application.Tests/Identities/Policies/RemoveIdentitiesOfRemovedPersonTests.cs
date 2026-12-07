using VitalSync.People.Application.Identities.Commands.RemoveAuthenticatedIdentity;
using VitalSync.People.Application.Identities.Policies;
using VitalSync.People.Domain.Identities;
using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Tests.Identities.Policies;

public sealed class RemoveIdentitiesOfRemovedPersonTests
{
    [Fact]
    public void Every_pseudonym_of_a_removed_person_has_its_identity_removed()
    {
        AuthenticatedIdentityKey first = new("1:3q2-7Pv0aZ");
        AuthenticatedIdentityKey second = new("1:Zz9-4Qb1cY");

        var commands = new RemoveIdentitiesOfRemovedPerson().Decide(
            new PersonRemoved(PersonId.New(), [first, second]),
            Metadata.Any);

        Assert.Equal(
            [new RemoveAuthenticatedIdentityCommand(first), new RemoveAuthenticatedIdentityCommand(second)],
            commands);
    }
}
