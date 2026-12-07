using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Measurements;

public static class MeasurementFailures
{
    public static Failure NotFound(PersonId personId) =>
        Failure.NotFound(
            "measurement-history.not_found",
            $"No measurement history exists for the person with id '{personId.Value}'.");
}
