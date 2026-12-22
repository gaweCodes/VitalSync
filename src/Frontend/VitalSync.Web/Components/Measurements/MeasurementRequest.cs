using VitalSync.Bff.Contracts;
using VitalSync.Web.Measurements;

namespace VitalSync.Web.Components.Measurements;

internal sealed record MeasurementRequest<TEntry>(
    Task<MeasurementRecording> Recording,
    Func<RecordedMeasurementDocument, TEntry> Entry);
