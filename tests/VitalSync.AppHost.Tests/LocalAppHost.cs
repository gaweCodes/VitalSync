using System.ComponentModel;
using System.Diagnostics;
using System.Security.Cryptography;
using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;

namespace VitalSync.AppHost.Tests;

public sealed class LocalAppHost : IAsyncLifetime
{
    private const string RequireContainersVariable = "THESSERA_REQUIRE_CONTAINERS";

    public static readonly TimeSpan Patience = TimeSpan.FromMinutes(5);

    private DistributedApplication? _app;

    public string? SkipReason { get; private set; }

    public DistributedApplication App => _app ?? throw new InvalidOperationException(SkipReason ?? "The AppHost has not started.");

    public async ValueTask InitializeAsync()
    {
        SkipReason = await ContainersSkipReasonAsync();
        if (SkipReason is not null)
        {
            return;
        }

        using var timeout = new CancellationTokenSource(Patience);
        var builder = await DistributedApplicationTestingBuilder.CreateAsync<Projects.VitalSync_AppHost>(
            [
                $"--Parameters:vitalsync-keys-master-key={RandomSecret()}",
                "--Parameters:people-pseudonym-secret-version=1",
                $"--Parameters:people-pseudonym-secret-1={RandomSecret()}",
            ],
            timeout.Token);
        WithoutDataVolumes(builder);
        _app = await builder.BuildAsync(timeout.Token);
        await _app.StartAsync(timeout.Token);
    }

    public async ValueTask DisposeAsync()
    {
        if (_app is not null)
        {
            await _app.DisposeAsync();
        }
    }

    internal static async Task<string?> ContainersSkipReasonAsync() =>
        Environment.GetEnvironmentVariable(RequireContainersVariable) == "1" ? null : await DockerUnavailableReasonAsync();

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
