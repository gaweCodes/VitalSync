using VitalSync.Bff.Contracts;

namespace VitalSync.Web.Profiles;

internal abstract record ProfileReading
{
    private ProfileReading()
    {
    }

    internal sealed record Found(ProfileDocument Profile) : ProfileReading;

    internal sealed record Missing : ProfileReading;

    internal sealed record Failed : ProfileReading;
}
