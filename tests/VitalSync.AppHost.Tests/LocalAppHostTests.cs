using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;

namespace VitalSync.AppHost.Tests;

public sealed class LocalAppHostTests(LocalAppHost host) : IClassFixture<LocalAppHost>
{
    private const string BackendForFrontend = "backend-for-frontend";

    private static readonly Uri Profile = new("/api/profile", UriKind.Relative);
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

    private static async Task ChangeProfileAsync(HttpClient client, object profile, CancellationToken cancellationToken)
    {
        while (true)
        {
            using var response = await client.PutAsJsonAsync(Profile, profile, cancellationToken);
            if (response.StatusCode == HttpStatusCode.NoContent)
            {
                return;
            }

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            await Task.Delay(PollInterval, cancellationToken);
        }
    }

    private static async Task<JsonElement> ProfileNamedAsync(HttpClient client, string displayName, CancellationToken cancellationToken)
    {
        while (true)
        {
            using var response = await client.GetAsync(Profile, cancellationToken);
            if (response.StatusCode == HttpStatusCode.OK)
            {
                using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
                if (document.RootElement.GetProperty("displayName").GetString() == displayName)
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
