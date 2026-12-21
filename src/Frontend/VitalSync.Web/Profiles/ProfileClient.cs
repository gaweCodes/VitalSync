using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Http;
using VitalSync.Bff.Contracts;

namespace VitalSync.Web.Profiles;

internal sealed partial class ProfileClient(HttpClient http, ILogger<ProfileClient> logger)
{
    private static readonly Uri Resource = new("api/profile", UriKind.Relative);

    public async Task<ProfileReading> ReadAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var response = await http.GetAsync(Resource, cancellationToken).ConfigureAwait(false);

            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return new ProfileReading.Missing();
            }

            response.EnsureSuccessStatusCode();
            var profile = await response.Content.ReadFromJsonAsync<ProfileDocument>(cancellationToken).ConfigureAwait(false);

            return profile is null ? new ProfileReading.Failed() : new ProfileReading.Found(profile);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            LogReadFailed(logger, exception);
            return new ProfileReading.Failed();
        }
    }

    public async Task<ProfileChange> ChangeAsync(ProfileDocument profile, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await http.PutAsJsonAsync(Resource, profile, cancellationToken).ConfigureAwait(false);

            if (response.IsSuccessStatusCode)
            {
                return new ProfileChange.Saved();
            }

            if (response.StatusCode == HttpStatusCode.BadRequest
                && await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(cancellationToken).ConfigureAwait(false) is { Errors.Count: > 0 } problem)
            {
                return new ProfileChange.Rejected([.. problem.Errors.Keys]);
            }

            LogChangeRefused(logger, (int)response.StatusCode);
            return new ProfileChange.Failed();
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            LogChangeFailed(logger, exception);
            return new ProfileChange.Failed();
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Reading the profile from the backend for frontend failed.")]
    private static partial void LogReadFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The backend for frontend refused the profile change with status {StatusCode}.")]
    private static partial void LogChangeRefused(ILogger logger, int statusCode);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Changing the profile through the backend for frontend failed.")]
    private static partial void LogChangeFailed(ILogger logger, Exception exception);
}
