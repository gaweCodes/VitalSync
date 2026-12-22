using GaWeCodes.Thessera.Application.Privacy;
using Microsoft.Extensions.DependencyInjection;
using VitalSync.People.Application.Measurements.Commands.RecordHeight;
using VitalSync.People.Application.Measurements.Queries.GetMeasurementHistory;
using VitalSync.People.Application.Persons.Commands.ErasePerson;
using VitalSync.People.Application.Persons.Queries.GetProfile;

namespace VitalSync.People.Infrastructure.Tests.Persons;

public sealed class PersonErasureAfterRestoreTests(PeopleService service) : IClassFixture<PeopleService>
{
    private static readonly string[] DataDatabases = ["people-write", "people-read"];

    [Fact]
    public async Task A_person_erased_after_a_backup_is_removed_again_once_the_data_is_restored_without_the_key_store()
    {
        Assert.SkipWhen(service.SkipReason is not null, service.SkipReason ?? string.Empty);
        var personId = await service.SignInAsync();
        Assert.True((await service.SendAsync(new RecordHeightCommand(personId, 175, null))).IsSuccess);
        await service.WaitUntilAsync(new GetMeasurementHistoryQuery(personId), view => view.Heights.Count == 1);
        await service.WaitUntilAsync(new GetProfileQuery(personId), _ => true);
        await service.RestartAsync(() => CopyDataAsync(database => database, database => $"{database}-backup"));

        await using (var erasure = await BrokerSubscription.OpenAsync(service.BrokerUri))
        {
            Assert.True((await service.SendAsync(new ErasePersonCommand(personId))).IsSuccess);
            await erasure.ReceiveAsync("people.person-removed", personId);
        }

        await using var afterRestore = await BrokerSubscription.OpenAsync(service.BrokerUri);
        await service.RestartAsync(async () =>
        {
            await CopyDataAsync(database => $"{database}-backup", database => database);
            Assert.NotNull(await service.StoredDisplayNameAsync(personId));
        });

        await afterRestore.ReceiveAsync("people.person-removed", personId);
        Assert.Null(await service.StoredDisplayNameAsync(personId));
        Assert.False(await HasKeyAsync());
        await service.WaitUntilFailedAsync(new GetProfileQuery(personId));
        await service.WaitUntilAsync(new GetMeasurementHistoryQuery(personId), view => view is { BodyWeights.Count: 0, Heights.Count: 0, DailyActivityLevels.Count: 0 });

        async Task<bool> HasKeyAsync()
        {
            using var scope = service.Services.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<IDataSubjectKeyCheck>()
                .HasKeyAsync(personId, TestContext.Current.CancellationToken);
        }
    }

    private async Task CopyDataAsync(Func<string, string> source, Func<string, string> target)
    {
        foreach (var database in DataDatabases)
        {
            await service.CopyDatabaseAsync(source(database), target(database));
        }
    }
}
