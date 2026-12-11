using System.ComponentModel;
using System.Diagnostics;
using System.Security.Cryptography;
using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;

namespace VitalSync.AppHost.Tests;

public class LocalAppHostTests
{
    private const string RequireContainersVariable = "THESSERA_REQUIRE_CONTAINERS";

    private static readonly TimeSpan Patience = TimeSpan.FromMinutes(5);

    [Fact]
    public async Task PeopleMigrationWorker_PreparesPeopleAndExitsSoThatItsServiceBecomesHealthy()
    {
        var dockerUnavailable = await DockerUnavailableReasonAsync();
        Assert.SkipWhen(
            dockerUnavailable is not null && Environment.GetEnvironmentVariable(RequireContainersVariable) != "1",
            dockerUnavailable ?? string.Empty);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(Patience);

        var builder = await DistributedApplicationTestingBuilder.CreateAsync<Projects.VitalSync_AppHost>(
            [
                $"--Parameters:vitalsync-keys-master-key={RandomSecret()}",
                "--Parameters:people-pseudonym-secret-version=1",
                $"--Parameters:people-pseudonym-secret-1={RandomSecret()}",
            ],
            timeout.Token);
        WithoutDataVolumes(builder);
        await using var app = await builder.BuildAsync(timeout.Token);
        await app.StartAsync(timeout.Token);

        var worker = await app.ResourceNotifications.WaitForResourceAsync(
            "people-migration-service",
            resource => KnownResourceStates.TerminalStates.Contains(resource.Snapshot.State?.Text),
            timeout.Token);
        Assert.Equal(0, worker.Snapshot.ExitCode);
        await app.ResourceNotifications.WaitForResourceHealthyAsync("people-service", timeout.Token);
    }

    private static void WithoutDataVolumes(IDistributedApplicationTestingBuilder builder)
    {
        foreach (var container in builder.Resources.OfType<ContainerResource>())
        {
            foreach (var volume in container.Annotations.OfType<ContainerMountAnnotation>()
                .Where(mount => mount.Type == ContainerMountType.Volume)
                .ToList())
            {
                container.Annotations.Remove(volume);
            }
        }
    }

    private static string RandomSecret() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    private static async Task<string?> DockerUnavailableReasonAsync()
    {
        try
        {
            using var docker = Process.Start(new ProcessStartInfo("docker", "info")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            });
            if (docker is null)
            {
                return "Docker could not be started.";
            }

            await docker.StandardOutput.ReadToEndAsync();
            await docker.StandardError.ReadToEndAsync();
            await docker.WaitForExitAsync();
            return docker.ExitCode == 0 ? null : "Docker is not running.";
        }
        catch (Win32Exception exception)
        {
            return $"Docker is not installed: {exception.Message}";
        }
    }
}
