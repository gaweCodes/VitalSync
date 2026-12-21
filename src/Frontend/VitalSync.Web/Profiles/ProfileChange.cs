namespace VitalSync.Web.Profiles;

internal abstract record ProfileChange
{
    private ProfileChange()
    {
    }

    internal sealed record Saved : ProfileChange;

    internal sealed record Rejected(IReadOnlyList<string> Fields) : ProfileChange;

    internal sealed record Failed : ProfileChange;
}
