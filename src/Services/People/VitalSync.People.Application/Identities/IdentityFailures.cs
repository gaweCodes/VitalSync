using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Identities;

public static class IdentityFailures
{
    public static Failure MappedToOtherPerson(PersonId personId) =>
        Failure.BusinessRule(
            "authenticated-identity.mapped-to-other-person",
            $"The authenticated identity is already mapped to a person other than the one with id '{personId.Value}'.");
}
