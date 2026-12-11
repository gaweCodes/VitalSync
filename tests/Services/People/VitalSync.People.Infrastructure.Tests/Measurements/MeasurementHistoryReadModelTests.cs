using GaWeCodes.Thessera.Persistence.Marten.ReadModels;
using GaWeCodes.Thessera.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VitalSync.People.Application.Measurements.Commands.RecordBodyWeight;
using VitalSync.People.Application.Measurements.Commands.RecordDailyActivityLevel;
using VitalSync.People.Application.Measurements.Commands.RecordHeight;
using VitalSync.People.Application.Measurements.Commands.RemoveBodyWeight;
using VitalSync.People.Application.Measurements.Queries.GetMeasurementHistory;
using VitalSync.People.Domain.Measurements;
using VitalSync.People.Domain.Persons;
using VitalSync.People.Infrastructure.Measurements.ReadModels;
using VitalSync.People.Infrastructure.Persistence;

namespace VitalSync.People.Infrastructure.Tests.Measurements;

[Collection(SharedPeopleService.Name)]
public sealed class MeasurementHistoryReadModelTests(PeopleService service)
{
    private static readonly DateOnly Monday = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-10);

    [Fact]
    public async Task Recorded_corrected_and_removed_measurements_reach_the_history_view()
    {
        Assert.SkipWhen(service.SkipReason is not null, service.SkipReason ?? string.Empty);
        var personId = await service.SignInAsync();

        await service.SendAsync(new RecordBodyWeightCommand(personId, 72.5m, Monday));
        await service.SendAsync(new RecordBodyWeightCommand(personId, 71.0m, Monday.AddDays(2)));
        await service.SendAsync(new RecordHeightCommand(personId, 180, Monday));
        await service.SendAsync(new RecordDailyActivityLevelCommand(personId, DailyActivityLevel.MostlySedentary, Monday.AddDays(1)));
        await service.SendAsync(new RecordBodyWeightCommand(personId, 72.0m, Monday));
        var removed = await service.SendAsync(new RemoveBodyWeightCommand(personId, Monday.AddDays(2)));

        Assert.True(removed.IsSuccess);
        var history = await service.WaitUntilAsync(
            new GetMeasurementHistoryQuery(personId),
            view => view.BodyWeights.Count == 1 && view.BodyWeights[0].Value == 72.0m && view.Heights.Count == 1 && view.DailyActivityLevels.Count == 1);
        Assert.Equal(72.0m, history.CurrentBodyWeight);
        Assert.Equal(180, history.CurrentHeight);
        Assert.Equal(DailyActivityLevel.MostlySedentary, history.CurrentDailyActivityLevel);
        Assert.Equal(Monday, history.BodyWeights[0].Day);
        Assert.Equal(Monday.AddDays(1), history.DailyActivityLevels[0].Day);
    }

    [Fact]
    public async Task The_current_value_is_the_one_of_the_latest_day()
    {
        Assert.SkipWhen(service.SkipReason is not null, service.SkipReason ?? string.Empty);
        var personId = await service.SignInAsync();

        await service.SendAsync(new RecordBodyWeightCommand(personId, 70.0m, Monday.AddDays(3)));
        await service.SendAsync(new RecordBodyWeightCommand(personId, 75.0m, Monday));

        var history = await service.WaitUntilAsync(new GetMeasurementHistoryQuery(personId), view => view.BodyWeights.Count == 2);
        Assert.Equal(70.0m, history.CurrentBodyWeight);
        Assert.Equal([Monday, Monday.AddDays(3)], history.BodyWeights.Select(entry => entry.Day));
    }

    [Fact]
    public async Task A_redelivered_or_stale_event_changes_nothing()
    {
        Assert.SkipWhen(service.SkipReason is not null, service.SkipReason ?? string.Empty);
        var personId = PersonId.New();
        var recordedAt = new DateTimeOffset(2026, 1, 5, 8, 0, 0, TimeSpan.Zero);
        await ProjectAsync(projection => projection.HandleAsync(new BodyWeightRecorded(personId, Monday, 80.0m, recordedAt), TestMetadata.For<MeasurementHistory>(personId, 1), Token));
        await ProjectAsync(projection => projection.HandleAsync(new BodyWeightCorrected(personId, Monday, 79.5m, recordedAt.AddHours(1)), TestMetadata.For<MeasurementHistory>(personId, 2), Token));

        await ProjectAsync(projection => projection.HandleAsync(new BodyWeightRecorded(personId, Monday, 80.0m, recordedAt), TestMetadata.For<MeasurementHistory>(personId, 1), Token));
        await ProjectAsync(projection => projection.HandleAsync(new BodyWeightRemoved(personId, Monday), TestMetadata.For<MeasurementHistory>(personId, 2), Token));

        var entries = await service.ReadAsync(context => context.MeasurementEntries
            .AsNoTracking()
            .Where(row => row.PersonId == personId.Value)
            .ToListAsync(Token));
        var entry = Assert.Single(entries);
        Assert.Equal(79.5m, entry.Value);
        Assert.Equal(recordedAt.AddHours(1), entry.RecordedAt);
    }

    [Fact]
    public async Task A_removed_history_leaves_no_rows_behind()
    {
        Assert.SkipWhen(service.SkipReason is not null, service.SkipReason ?? string.Empty);
        var personId = PersonId.New();
        await ProjectAsync(projection => projection.HandleAsync(new HeightRecorded(personId, Monday, 170, DateTimeOffset.UnixEpoch), TestMetadata.For<MeasurementHistory>(personId, 1), Token));
        await ProjectAsync(projection => projection.HandleAsync(new MeasurementHistoryRemoved(personId), TestMetadata.For<MeasurementHistory>(personId, 2), Token));

        Assert.False(await service.ReadAsync(context => context.MeasurementEntries.AnyAsync(row => row.PersonId == personId.Value, Token)));
        Assert.False(await service.ReadAsync(context => context.MeasurementHistories.AnyAsync(row => row.PersonId == personId.Value, Token)));
    }

    [Fact]
    public async Task A_rebuild_restores_a_lost_history_from_the_event_streams()
    {
        Assert.SkipWhen(service.SkipReason is not null, service.SkipReason ?? string.Empty);
        var personId = await service.SignInAsync();
        await service.SendAsync(new RecordBodyWeightCommand(personId, 72.5m, Monday));
        await service.SendAsync(new RecordBodyWeightCommand(personId, 72.0m, Monday));
        await service.SendAsync(new RecordHeightCommand(personId, 180, Monday.AddDays(1)));
        await service.SendAsync(new RecordDailyActivityLevelCommand(personId, DailyActivityLevel.PhysicallyDemanding, Monday.AddDays(2)));
        var before = await service.WaitUntilAsync(
            new GetMeasurementHistoryQuery(personId),
            view => view.BodyWeights.Count == 1 && view.BodyWeights[0].Value == 72.0m && view.Heights.Count == 1 && view.DailyActivityLevels.Count == 1);
        await service.ReadAsync(context => context.MeasurementEntries
            .Where(row => row.PersonId == personId.Value && row.Kind == MeasurementKind.Height)
            .ExecuteDeleteAsync(Token));
        await service.ReadAsync(context => context.MeasurementEntries
            .Where(row => row.PersonId == personId.Value && row.Kind == MeasurementKind.BodyWeight)
            .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.Value, 99.9m), Token));

        await service.Services
            .GetRequiredService<EventSourcedReadModelRebuildRunner>()
            .RebuildWithoutDowntimeAsync<MeasurementHistory, PersonId>(Token);

        var after = (await service.SendAsync(new GetMeasurementHistoryQuery(personId))).Value;
        Assert.Equal(before.BodyWeights, after.BodyWeights);
        Assert.Equal(before.Heights, after.Heights);
        Assert.Equal(before.DailyActivityLevels, after.DailyActivityLevels);
        Assert.Equal(72.0m, after.CurrentBodyWeight);
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private async Task ProjectAsync(Func<MeasurementHistoryProjection, Task> project)
    {
        using var scope = service.Services.CreateScope();
        await project(new MeasurementHistoryProjection(scope.ServiceProvider.GetRequiredService<PeopleReadDbContext>()));
    }
}