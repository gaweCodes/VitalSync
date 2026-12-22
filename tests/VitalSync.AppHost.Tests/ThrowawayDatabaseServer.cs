using System.Diagnostics;

namespace VitalSync.AppHost.Tests;

public sealed class ThrowawayDatabaseServer : IAsyncLifetime
{
    public const string DataDatabase = "people-write";

    public const string KeyStoreDatabase = "vitalsync-keys";

    public const string StoredText = "text that only an uncompressed dump shows";

    private const string ComposeFile = """
        services:
          postgres:
            image: postgres:18.3
            environment:
              POSTGRES_PASSWORD: throwaway
            healthcheck:
              test: ["CMD", "pg_isready", "-h", "127.0.0.1", "-U", "postgres"]
              interval: 1s
              retries: 90
        """;

    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("vitalsync-backup-");

    public string? SkipReason { get; private set; }

    public string Project { get; } = $"vitalsync-backup-{Guid.NewGuid():N}";

    private string ComposePath => Path.Combine(_directory.FullName, "compose.yaml");

    public async ValueTask InitializeAsync()
    {
        SkipReason = await LocalAppHost.ContainersSkipReasonAsync();
        if (SkipReason is not null)
        {
            return;
        }

        await File.WriteAllTextAsync(ComposePath, ComposeFile);
        await ComposeAsync("up", "-d", "--wait");

        foreach (var database in new[] { DataDatabase, KeyStoreDatabase })
        {
            await InPostgresAsync("createdb", "-U", "postgres", database);
            await InPostgresAsync(
                "psql", "-U", "postgres", "-d", database, "-v", "ON_ERROR_STOP=1",
                "-c", $"CREATE TABLE entries AS SELECT '{StoredText}' AS content FROM generate_series(1, 1000)");
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (File.Exists(ComposePath))
        {
            await ComposeAsync("down", "--volumes");
        }

        _directory.Delete(recursive: true);
    }

    public string NewFolder() => _directory.CreateSubdirectory(Guid.NewGuid().ToString("N")).FullName;

    public async Task ReplaceWithCompressedDumpAsync(string dump, string database)
    {
        await InPostgresAsync("pg_dump", "-U", "postgres", "--format=custom", "--file", "/tmp/compressed.dump", "--dbname", database);
        await ComposeAsync("cp", "postgres:/tmp/compressed.dump", dump);
    }

    public static Task<string> RunHostingScriptAsync(string script, params string[] arguments) =>
        RunAsync("pwsh", ["-NoProfile", "-NonInteractive", "-File", Path.Combine(RepositoryRoot(), "tools", "hosting", script), .. arguments]);

    private Task<string> InPostgresAsync(params string[] command) => ComposeAsync(["exec", "-T", "postgres", .. command]);

    private Task<string> ComposeAsync(params string[] arguments) =>
        RunAsync("docker", ["compose", "-p", Project, "-f", ComposePath, .. arguments]);

    private static async Task<string> RunAsync(string program, string[] arguments)
    {
        using var timeout = new CancellationTokenSource(LocalAppHost.Patience);
        using var process = Process.Start(new ProcessStartInfo(program, arguments)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        }) ?? throw new InvalidOperationException($"{program} could not be started.");

        var output = process.StandardOutput.ReadToEndAsync(timeout.Token);
        var error = process.StandardError.ReadToEndAsync(timeout.Token);
        await process.WaitForExitAsync(timeout.Token);

        var text = await output + await error;
        Assert.True(process.ExitCode == 0, $"{program} failed with exit code {process.ExitCode}: {text}");
        return text;
    }

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "VitalSync.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new DirectoryNotFoundException("The repository root with VitalSync.slnx was not found.");
    }
}
