using VitalSync.Bff.Contracts;

namespace VitalSync.Web.Measurements;

internal abstract record MeasurementsReading
{
    private MeasurementsReading()
    {
    }

    internal sealed record Found(MeasurementHistoryDocument History) : MeasurementsReading;

    internal sealed record Failed : MeasurementsReading;
}
