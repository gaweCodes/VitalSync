using System.Security.Cryptography;
using System.Text;
using GaWeCodes.Thessera.Application.Privacy;
using VitalSync.People.Domain.Identities;

namespace VitalSync.People.Application.Tests.Identities;

internal sealed class FakePseudonymizer(int currentSecretVersion, params int[] olderSecretVersions) : IPseudonymizer
{
    public int CurrentSecretVersion => currentSecretVersion;

    public Pseudonym Compute(string purpose, params ReadOnlySpan<string> parts) =>
        Under(currentSecretVersion, purpose, parts);

    public IReadOnlyList<Pseudonym> ComputeUnderEverySecret(string purpose, params ReadOnlySpan<string> parts)
    {
        List<Pseudonym> pseudonyms = [Under(currentSecretVersion, purpose, parts)];
        foreach (var version in olderSecretVersions.OrderDescending())
        {
            pseudonyms.Add(Under(version, purpose, parts));
        }

        return pseudonyms;
    }

    public static AuthenticatedIdentityKey KeyUnder(int secretVersion, string issuer, string subject) =>
        new(Under(secretVersion, "authenticated-identity", [issuer, subject]).Value);

    private static Pseudonym Under(int secretVersion, string purpose, ReadOnlySpan<string> parts)
    {
        var text = $"{secretVersion}|{purpose}|{string.Join('|', parts.ToArray())}";
        return new Pseudonym(secretVersion, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))));
    }
}
