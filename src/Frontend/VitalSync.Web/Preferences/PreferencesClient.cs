using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Http;
using VitalSync.Bff.Contracts;

namespace VitalSync.Web.Preferences;

internal sealed partial class PreferencesClient(HttpClient http, ILogger<PreferencesClient> logger)
{
    private static readonly Uri Resource = new("api/preferences", UriKind.Relative);
    private static readonly Uri TimeZones = new("api/time-zones", UriKind.Relative);

    public async Task<PreferencesReading> ReadAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var response = await http.GetAsync(Resource, cancellationToken).ConfigureAwait(false);

            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return new PreferencesReading.Missing();
            }

            response.EnsureSuccessStatusCode();
            var preferences = await response.Content.ReadFromJsonAsync<PreferencesDocument>(cancellationToken).ConfigureAwait(false);
            var timeZones = await http.GetFromJsonAsync<List<TimeZoneDocument>>(TimeZones, cancellationToken).ConfigureAwait(false);

            return preferences is null || timeZones is null
                ? new PreferencesReading.Failed()
                : new PreferencesReading.Found(preferences, timeZones);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            LogReadFailed(logger, exception);
            return new PreferencesReading.Failed();
        }
    }

    public async Task<PreferencesChange> ChangeAsync(PreferencesDocument preferences, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await http.PutAsJsonAsync(Resource, preferences, cancellationToken).ConfigureAwait(false);

            if (response.IsSuccessStatusCode)
            {
                return new PreferencesChange.Saved();
            }

            if (response.StatusCode == HttpStatusCode.BadRequest
                && await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(cancellationToken).ConfigureAwait(false) is { Errors.Count: > 0 } problem)
            {
                return new PreferencesChange.Rejected([.. problem.Errors.Keys]);
            }

            LogChangeRefused(logger, (int)response.StatusCode);
            return new PreferencesChange.Failed();
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            LogChangeFailed(logger, exception);
            return new PreferencesChange.Failed();
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Reading the preferences from the backend for frontend failed.")]
    private static partial void LogReadFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The backend for frontend refused the preferences change with status {StatusCode}.")]
    private static partial void LogChangeRefused(ILogger logger, int statusCode);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Changing the preferences through the backend for frontend failed.")]
    private static partial void LogChangeFailed(ILogger logger, Exception exception);
}
