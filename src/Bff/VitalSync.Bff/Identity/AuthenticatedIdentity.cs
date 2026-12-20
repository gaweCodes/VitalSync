using System.Security.Claims;

namespace VitalSync.Bff.Identity;

internal sealed record AuthenticatedIdentity(string Issuer, string Subject)
{
    public static AuthenticatedIdentity? Of(ClaimsPrincipal principal) =>
        principal.FindFirst(ClaimTypes.NameIdentifier) is { } subject
            ? new AuthenticatedIdentity(subject.Issuer, subject.Value)
            : null;
}
