using GaWeCodes.Thessera.Persistence.EfCore.ReadModels;
using GaWeCodes.Thessera.Persistence.Marten.ReadModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using VitalSync.People.Domain.Measurements;
using VitalSync.People.Domain.Persons;
using VitalSync.People.Domain.ProfilePictures;
using VitalSync.People.Infrastructure.Persistence;

namespace VitalSync.People.Infrastructure;

public static class PeopleReadModelRebuild
{
    private static readonly Action<ILogger, string, Exception?> StartedAction =
        LoggerMessage.Define<string>(
            LogLevel.Information,
            new EventId(1, "PeopleReadModelRebuildStarted"),
            "Rebuilding the read models of {Aggregate} without downtime.");

    private static readonly Action<ILogger, string, Exception?> FinishedAction =
        LoggerMessage.Define<string>(
            LogLevel.Information,
            new EventId(2, "PeopleReadModelRebuildFinished"),
            "The read models of {Aggregate} are rebuilt.");

    public static async Task RebuildPeopleReadModelsAsync(this IServiceProvider services, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(services);

        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(PeopleReadModelRebuild));
        var stateStored = services.GetRequiredService<StateStoredReadModelRebuildRunner<PeopleWriteDbContext>>();
        var eventSourced = services.GetRequiredService<EventSourcedReadModelRebuildRunner>();

        await RebuildAsync(logger, nameof(Person), () =>
            stateStored.RebuildWithoutDowntimeAsync<Person, PersonId, PersonState>(cancellationToken)).ConfigureAwait(false);
        await RebuildAsync(logger, nameof(ProfilePicture), () =>
            stateStored.RebuildWithoutDowntimeAsync<ProfilePicture, PersonId, ProfilePictureState>(cancellationToken)).ConfigureAwait(false);
        await RebuildAsync(logger, nameof(MeasurementHistory), () =>
            eventSourced.RebuildWithoutDowntimeAsync<MeasurementHistory, PersonId>(cancellationToken)).ConfigureAwait(false);
    }

    private static async Task RebuildAsync(ILogger logger, string aggregate, Func<Task> rebuild)
    {
        StartedAction(logger, aggregate, null);
        await rebuild().ConfigureAwait(false);
        FinishedAction(logger, aggregate, null);
    }
}
