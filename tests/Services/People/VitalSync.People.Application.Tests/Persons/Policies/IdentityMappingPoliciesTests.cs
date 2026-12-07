using VitalSync.People.Application.Persons.Commands.AddPseudonymToPerson;
using VitalSync.People.Application.Persons.Commands.CreatePerson;
using VitalSync.People.Application.Persons.Commands.RemovePseudonymFromPerson;
using VitalSync.People.Application.Persons.Policies;
using VitalSync.People.Domain.Identities;
using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Tests.Persons.Policies;

public sealed class IdentityMappingPoliciesTests
{
    private static readonly AuthenticatedIdentityKey Pseudonym = new("1:3q2-7Pv0aZ");

    private readonly PersonId personId = PersonId.New();

    [Fact]
    public void A_mapping_to_a_new_person_creates_the_person()
    {
        var commands = new CreatePersonForNewMapping().Decide(
            new AuthenticatedIdentityMappedToNewPerson(Pseudonym, personId, "Anna Muster"),
            Metadata.Any);

        Assert.Equal(new CreatePersonCommand(personId, "Anna Muster", Pseudonym), Assert.Single(commands));
    }

    [Fact]
    public void A_mapping_to_an_existing_person_adds_the_pseudonym()
    {
        var commands = new AddPseudonymForExistingMapping().Decide(
            new AuthenticatedIdentityMappedToExistingPerson(Pseudonym, personId),
            Metadata.Any);

        Assert.Equal(new AddPseudonymToPersonCommand(personId, Pseudonym), Assert.Single(commands));
    }

    [Fact]
    public void A_removed_identity_removes_the_pseudonym()
    {
        var commands = new RemovePseudonymOfRemovedIdentity().Decide(
            new AuthenticatedIdentityRemoved(Pseudonym, personId),
            Metadata.Any);

        Assert.Equal(new RemovePseudonymFromPersonCommand(personId, Pseudonym), Assert.Single(commands));
    }
}
