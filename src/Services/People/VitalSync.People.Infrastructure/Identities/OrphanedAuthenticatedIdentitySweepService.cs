using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace VitalSync.People.Infrastructure.Identities;

internal sealed class OrphanedAuthenticatedIdentitySweepService(
    OrphanedAuthenticatedIdentitySweep sweep,
    TimeProvider timeProvider,
    ILogger<OrphanedAuthenticatedIdentitySweepService> logger) : BackgroundService
{
    public static readonly TimeSpan Interval = TimeSpan.FromDays(1);

    private static readonly Action<ILogger, int, Exception?> SweptAction =
        LoggerMessage.Define<int>(
            LogLevel.Information,
            new EventId(1, "OrphanedAuthenticatedIdentitiesSwept"),
            "Removed {Count} orphaned authenticated identities.");

    private static readonly Action<ILogger, Exception?> SweepFailedAction =
        LoggerMessage.Define(
            LogLevel.Error,
            new EventId(2, "OrphanedAuthenticatedIdentitySweepFailed"),
            "Sweeping orphaned authenticated identities failed; the next run tries again.");

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, timeProvider);
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
        {
            try
            {
                SweptAction(logger, await sweep.RunAsync(stoppingToken).ConfigureAwait(false), null);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                SweepFailedAction(logger, exception);
            }
        }
    }
}