using GaWeCodes.Thessera.Application.Privacy;
using VitalSync.People.Domain.Identities;

namespace VitalSync.People.Application.Identities;

public static class IdentityPseudonyms
{
    public const string Purpose = "authenticated-identity";

    public static AuthenticatedIdentityKey Current(IPseudonymizer pseudonymizer, string issuer, string subject)
    {
        ArgumentNullException.ThrowIfNull(pseudonymizer);

        return new AuthenticatedIdentityKey(pseudonymizer.Compute(Purpose, issuer, subject).Value);
    }

    public static IReadOnlyList<AuthenticatedIdentityKey> UnderEverySecret(
        IPseudonymizer pseudonymizer,
        string issuer,
        string subject)
    {
        ArgumentNullException.ThrowIfNull(pseudonymizer);

        return pseudonymizer.ComputeUnderEverySecret(Purpose, issuer, subject)
            .Select(pseudonym => new AuthenticatedIdentityKey(pseudonym.Value))
            .ToList();
    }
}
