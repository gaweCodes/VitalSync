using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Persons;

public static class PersonFailures
{
    public static Failure NotFound(PersonId personId) =>
        Failure.NotFound("person.not_found", $"No person with id '{personId.Value}' exists.");
}
