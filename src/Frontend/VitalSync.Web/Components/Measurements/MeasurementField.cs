namespace VitalSync.Web.Components.Measurements;

internal sealed record MeasurementField(string Name, Func<ValueTask> Focus);
