using VitalSync.Bff.Contracts;

namespace VitalSync.Web.Preferences;

internal abstract record PreferencesReading
{
    private PreferencesReading()
    {
    }

    internal sealed record Found(PreferencesDocument Preferences, IReadOnlyList<TimeZoneDocument> TimeZones) : PreferencesReading;

    internal sealed record Missing : PreferencesReading;

    internal sealed record Failed : PreferencesReading;
}
