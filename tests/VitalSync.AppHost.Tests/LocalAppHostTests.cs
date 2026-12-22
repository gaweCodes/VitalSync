using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;

namespace VitalSync.AppHost.Tests;

public sealed class LocalAppHostTests(LocalAppHost host) : IClassFixture<LocalAppHost>
{
    private const string BackendForFrontend = "backend-for-frontend";

    private static readonly Uri Profile = new("/api/profile", UriKind.Relative);
    private static readonly Uri Preferences = new("/api/preferences", UriKind.Relative);
    private static readonly Uri TimeZones = new("/api/time-zones", UriKind.Relative);
    private static readonly string[] Days = ["monday", "tuesday", "wednesday", "thursday", "friday", "saturday", "sunday"];
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(500);

    [Fact]
    public async Task PeopleMigrationWorker_PreparesPeopleAndExitsSoThatItsServiceBecomesHealthy()
    {
        Assert.SkipWhen(host.SkipReason is not null, host.SkipReason ?? string.Empty);
        using var timeout = Timeout();

        var worker = await host.App.ResourceNotifications.WaitForResourceAsync(
            "people-migration-service",
            resource => KnownResourceStates.TerminalStates.Contains(resource.Snapshot.State?.Text),
            timeout.Token);
        Assert.Equal(0, worker.Snapshot.ExitCode);
        await host.App.ResourceNotifications.WaitForResourceHealthyAsync("people-service", timeout.Token);
    }

    [Fact]
    public async Task The_BFF_changes_the_profile_in_the_People_service_and_reads_it_back()
    {
        Assert.SkipWhen(host.SkipReason is not null, host.SkipReason ?? string.Empty);
        using var timeout = Timeout();
        await host.App.ResourceNotifications.WaitForResourceHealthyAsync(BackendForFrontend, timeout.Token);
        using var client = host.App.CreateHttpClient(BackendForFrontend, "https");
        var displayName = $"Jane {Guid.NewGuid():N}";

        await ChangeProfileAsync(
            client,
            new { displayName, dateOfBirth = "1985-12-24", biologicalSex = "female" },
            timeout.Token);
        var profile = await ProfileNamedAsync(client, displayName, timeout.Token);

        Assert.Equal("1985-12-24", profile.GetProperty("dateOfBirth").GetString());
        Assert.Equal("female", profile.GetProperty("biologicalSex").GetString());
    }

    [Fact]
    public async Task The_BFF_changes_the_preferences_in_the_People_service_and_reads_them_back()
    {
        Assert.SkipWhen(host.SkipReason is not null, host.SkipReason ?? string.Empty);
        using var timeout = Timeout();
        await host.App.ResourceNotifications.WaitForResourceHealthyAsync(BackendForFrontend, timeout.Token);
        using var client = host.App.CreateHttpClient(BackendForFrontend, "https");
        var current = await ReadAsync(client, Preferences, _ => true, timeout.Token);
        var currentTimeZone = current.GetProperty("timeZone").GetString();
        var currentDay = Array.IndexOf(Days, current.GetProperty("firstDayOfWeek").GetString());
        var timeZones = await client.GetFromJsonAsync<JsonElement>(TimeZones, timeout.Token);
        string[] otherTimeZones = [.. timeZones.EnumerateArray()
            .Select(zone => zone.GetProperty("id").GetString()!)
            .Where(id => id != currentTimeZone)];
        var timeZone = otherTimeZones[RandomNumberGenerator.GetInt32(otherTimeZones.Length)];
        var firstDayOfWeek = Days[(Math.Max(currentDay, 0) + RandomNumberGenerator.GetInt32(1, Days.Length)) % Days.Length];

        await ChangeAsync(client, Preferences, new { timeZone, firstDayOfWeek }, timeout.Token);
        await ReadAsync(
            client,
            Preferences,
            preferences => preferences.GetProperty("timeZone").GetString() == timeZone
                && preferences.GetProperty("firstDayOfWeek").GetString() == firstDayOfWeek,
            timeout.Token);
    }

    private static async Task ChangeProfileAsync(HttpClient client, object profile, CancellationToken cancellationToken) =>
        await ChangeAsync(client, Profile, profile, cancellationToken);

    private static async Task ChangeAsync(HttpClient client, Uri resource, object document, CancellationToken cancellationToken)
    {
        while (true)
        {
            using var response = await client.PutAsJsonAsync(resource, document, cancellationToken);
            if (response.StatusCode == HttpStatusCode.NoContent)
            {
                return;
            }

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            await Task.Delay(PollInterval, cancellationToken);
        }
    }

    private static Task<JsonElement> ProfileNamedAsync(HttpClient client, string displayName, CancellationToken cancellationToken) =>
        ReadAsync(client, Profile, profile => profile.GetProperty("displayName").GetString() == displayName, cancellationToken);

    private static async Task<JsonElement> ReadAsync(
        HttpClient client,
        Uri resource,
        Func<JsonElement, bool> isExpected,
        CancellationToken cancellationToken)
    {
        while (true)
        {
            using var response = await client.GetAsync(resource, cancellationToken);
            if (response.StatusCode == HttpStatusCode.OK)
            {
                using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
                if (isExpected(document.RootElement))
                {
                    return document.RootElement.Clone();
                }
            }
            else
            {
                Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            }

            await Task.Delay(PollInterval, cancellationToken);
        }
    }

    private static CancellationTokenSource Timeout()
    {
        var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(LocalAppHost.Patience);
        return timeout;
    }
}
