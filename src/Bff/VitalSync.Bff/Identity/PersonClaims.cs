using System.Security.Claims;

namespace VitalSync.Bff.Identity;

internal static class PersonClaims
{
    public const string PersonId = "vitalsync:person_id";

    public static string PersonIdOf(ClaimsPrincipal principal) =>
        principal.FindFirstValue(PersonId)
        ?? throw new InvalidOperationException(
            "The request carries no person id. Does the endpoint require authorization, so that the person is identified?");
}
