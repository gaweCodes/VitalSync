namespace VitalSync.Web.Preferences;

internal abstract record PreferencesChange
{
    private PreferencesChange()
    {
    }

    internal sealed record Saved : PreferencesChange;

    internal sealed record Rejected(IReadOnlyList<string> Fields) : PreferencesChange;

    internal sealed record Failed : PreferencesChange;
}
