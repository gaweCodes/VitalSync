using System.Text;

namespace VitalSync.AppHost.Tests;

public class BackupScriptTests(ThrowawayDatabaseServer server) : IClassFixture<ThrowawayDatabaseServer>
{
    [Fact]
    public async Task Backup_KeepsUncompressedDumpsThatRestoreCompletely()
    {
        Assert.SkipWhen(server.SkipReason is not null, server.SkipReason ?? string.Empty);

        var (data, keys) = await BackUpAsync();

        Assert.True(await ShowsStoredTextAsync(Dump(data, ThrowawayDatabaseServer.DataDatabase)));
        Assert.True(await ShowsStoredTextAsync(Dump(keys, ThrowawayDatabaseServer.KeyStoreDatabase)));
        await AssertRestoresCompletelyAsync(data, keys);
    }

    [Fact]
    public async Task Restore_AcceptsAnOlderBackupWithCompressedDumps()
    {
        Assert.SkipWhen(server.SkipReason is not null, server.SkipReason ?? string.Empty);

        var (data, keys) = await BackUpAsync();
        foreach (var (folder, database) in new[] { (data, ThrowawayDatabaseServer.DataDatabase), (keys, ThrowawayDatabaseServer.KeyStoreDatabase) })
        {
            var dump = Dump(folder, database);
            await server.ReplaceWithCompressedDumpAsync(dump, database);
            Assert.False(await ShowsStoredTextAsync(dump));
        }

        await AssertRestoresCompletelyAsync(data, keys);
    }

    private async Task<(string Data, string Keys)> BackUpAsync()
    {
        var data = server.NewFolder();
        var keys = server.NewFolder();
        await ThrowawayDatabaseServer.RunHostingScriptAsync(
            "Backup-VitalSync.ps1", "-Project", server.Project, "-Destination", data, "-KeyDestination", keys);

        return (data, keys);
    }

    private static async Task AssertRestoresCompletelyAsync(string data, string keys)
    {
        var output = await ThrowawayDatabaseServer.RunHostingScriptAsync(
            "Restore-VitalSync.ps1", "-Destination", data, "-KeyDestination", keys);

        Assert.Contains("restore completely.", output, StringComparison.Ordinal);
    }

    private static string Dump(string folder, string database) =>
        Assert.Single(Directory.GetFiles(folder, $"{database}.dump", SearchOption.AllDirectories));

    private static async Task<bool> ShowsStoredTextAsync(string dump) =>
        (await File.ReadAllBytesAsync(dump, TestContext.Current.CancellationToken))
            .AsSpan()
            .IndexOf(Encoding.UTF8.GetBytes(ThrowawayDatabaseServer.StoredText)) >= 0;
}
