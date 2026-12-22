namespace VitalSync.Web.Measurements;

internal abstract record MeasurementRemoval
{
    private MeasurementRemoval()
    {
    }

    internal sealed record Removed : MeasurementRemoval;

    internal sealed record Failed : MeasurementRemoval;
}
