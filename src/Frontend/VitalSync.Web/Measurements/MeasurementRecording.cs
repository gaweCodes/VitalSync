using VitalSync.Bff.Contracts;

namespace VitalSync.Web.Measurements;

internal abstract record MeasurementRecording
{
    private MeasurementRecording()
    {
    }

    internal sealed record Recorded(RecordedMeasurementDocument Measurement) : MeasurementRecording;

    internal sealed record Rejected(IReadOnlyList<string> Fields) : MeasurementRecording;

    internal sealed record Failed : MeasurementRecording;
}
