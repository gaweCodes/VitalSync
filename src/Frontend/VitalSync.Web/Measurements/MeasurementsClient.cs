using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Http;
using VitalSync.Bff.Contracts;

namespace VitalSync.Web.Measurements;

internal sealed partial class MeasurementsClient(HttpClient http, ILogger<MeasurementsClient> logger)
{
    private const string BodyWeights = "body-weights";
    private const string Heights = "heights";
    private const string DailyActivityLevels = "daily-activity-levels";

    private static readonly Uri History = new("api/measurements", UriKind.Relative);

    public async Task<MeasurementsReading> ReadAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var response = await http.GetAsync(History, cancellationToken).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            var history = await response.Content.ReadFromJsonAsync<MeasurementHistoryDocument>(cancellationToken).ConfigureAwait(false);

            return history is null ? new MeasurementsReading.Failed() : new MeasurementsReading.Found(history);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            LogReadFailed(logger, exception);
            return new MeasurementsReading.Failed();
        }
    }

    public Task<MeasurementRecording> RecordBodyWeightAsync(DateOnly day, decimal kilograms, CancellationToken cancellationToken) =>
        RecordAsync(BodyWeights, day, new BodyWeightDocument(kilograms), cancellationToken);

    public Task<MeasurementRecording> RecordHeightAsync(DateOnly day, int centimetres, CancellationToken cancellationToken) =>
        RecordAsync(Heights, day, new HeightDocument(centimetres), cancellationToken);

    public Task<MeasurementRecording> RecordDailyActivityLevelAsync(DateOnly day, DailyActivityLevel level, CancellationToken cancellationToken) =>
        RecordAsync(DailyActivityLevels, day, new DailyActivityLevelDocument(level), cancellationToken);

    public Task<MeasurementRemoval> RemoveBodyWeightAsync(DateOnly day, CancellationToken cancellationToken) =>
        RemoveAsync(BodyWeights, day, cancellationToken);

    public Task<MeasurementRemoval> RemoveHeightAsync(DateOnly day, CancellationToken cancellationToken) =>
        RemoveAsync(Heights, day, cancellationToken);

    public Task<MeasurementRemoval> RemoveDailyActivityLevelAsync(DateOnly day, CancellationToken cancellationToken) =>
        RemoveAsync(DailyActivityLevels, day, cancellationToken);

    private static Uri Entry(string measure, DateOnly day) =>
        new($"api/measurements/{measure}/{day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}", UriKind.Relative);

    private async Task<MeasurementRecording> RecordAsync<TDocument>(
        string measure,
        DateOnly day,
        TDocument document,
        CancellationToken cancellationToken)
    {
        try
        {
            using var response = await http.PutAsJsonAsync(Entry(measure, day), document, cancellationToken).ConfigureAwait(false);

            if (response.IsSuccessStatusCode
                && await response.Content.ReadFromJsonAsync<RecordedMeasurementDocument>(cancellationToken).ConfigureAwait(false) is { } recorded)
            {
                return new MeasurementRecording.Recorded(recorded);
            }

            if (response.StatusCode == HttpStatusCode.BadRequest
                && await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(cancellationToken).ConfigureAwait(false) is { Errors.Count: > 0 } problem)
            {
                return new MeasurementRecording.Rejected([.. problem.Errors.Keys]);
            }

            LogRecordRefused(logger, measure, (int)response.StatusCode);
            return new MeasurementRecording.Failed();
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            LogRecordFailed(logger, measure, exception);
            return new MeasurementRecording.Failed();
        }
    }

    private async Task<MeasurementRemoval> RemoveAsync(string measure, DateOnly day, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await http.DeleteAsync(Entry(measure, day), cancellationToken).ConfigureAwait(false);

            if (response.IsSuccessStatusCode || response.StatusCode == HttpStatusCode.UnprocessableEntity)
            {
                return new MeasurementRemoval.Removed();
            }

            LogRemoveRefused(logger, measure, (int)response.StatusCode);
            return new MeasurementRemoval.Failed();
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            LogRemoveFailed(logger, measure, exception);
            return new MeasurementRemoval.Failed();
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Reading the measurement history from the backend for frontend failed.")]
    private static partial void LogReadFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The backend for frontend refused to record a value of {Measure} with status {StatusCode}.")]
    private static partial void LogRecordRefused(ILogger logger, string measure, int statusCode);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Recording a value of {Measure} through the backend for frontend failed.")]
    private static partial void LogRecordFailed(ILogger logger, string measure, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The backend for frontend refused to remove a value of {Measure} with status {StatusCode}.")]
    private static partial void LogRemoveRefused(ILogger logger, string measure, int statusCode);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Removing a value of {Measure} through the backend for frontend failed.")]
    private static partial void LogRemoveFailed(ILogger logger, string measure, Exception exception);
}
