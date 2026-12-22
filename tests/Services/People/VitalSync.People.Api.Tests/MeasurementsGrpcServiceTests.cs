using GaWeCodes.Thessera.Application.Results;
using Grpc.Core;
using NSubstitute;
using VitalSync.Grpc;
using VitalSync.People.Application.Measurements.Commands;
using VitalSync.People.Application.Measurements.Commands.RecordBodyWeight;
using VitalSync.People.Application.Measurements.Commands.RecordDailyActivityLevel;
using VitalSync.People.Application.Measurements.Commands.RecordHeight;
using VitalSync.People.Application.Measurements.Commands.RemoveBodyWeight;
using VitalSync.People.Application.Measurements.Commands.RemoveDailyActivityLevel;
using VitalSync.People.Application.Measurements.Commands.RemoveHeight;
using VitalSync.People.Application.Measurements.Queries.GetMeasurementHistory;
using VitalSync.People.Domain.Persons;
using VitalSync.People.Grpc.Contracts;
using ContractDailyActivityLevel = VitalSync.People.Grpc.Contracts.DailyActivityLevel;
using DomainDailyActivityLevel = VitalSync.People.Domain.Measurements.DailyActivityLevel;

namespace VitalSync.People.Api.Tests;

public sealed class MeasurementsGrpcServiceTests
{
    private static readonly DateOnly Today = new(2026, 12, 22);
    private static readonly DateOnly Yesterday = new(2026, 12, 21);
    private static readonly DateTime RecordedAt = new(2026, 12, 22, 13, 28, 41, 123);

    public static TheoryData<ContractDailyActivityLevel, DomainDailyActivityLevel> Levels => new()
    {
        { ContractDailyActivityLevel.Sedentary, DomainDailyActivityLevel.Sedentary },
        { ContractDailyActivityLevel.MostlySedentary, DomainDailyActivityLevel.MostlySedentary },
        { ContractDailyActivityLevel.MostlyStandingOrWalking, DomainDailyActivityLevel.MostlyStandingOrWalking },
        { ContractDailyActivityLevel.PhysicallyDemanding, DomainDailyActivityLevel.PhysicallyDemanding },
    };

    public static TheoryData<DateOnly?> Days => new() { (DateOnly?)null, Yesterday };

    [Fact]
    public async Task Get_history_reaches_the_handler_and_returns_today_and_every_entry()
    {
        await using var host = await PeopleApiHost.StartAsync();
        var personId = PersonId.New();
        host.Sender
            .SendAsync(new GetMeasurementHistoryQuery(personId), Arg.Any<CancellationToken>())
            .Returns(Result.Success(new MeasurementHistoryView(
                Today,
                [
                    new MeasurementEntry<decimal>(Yesterday, 72.4m, RecordedAt.AddDays(-1)),
                    new MeasurementEntry<decimal>(Today, 72.1m, RecordedAt),
                ],
                [new MeasurementEntry<int>(Yesterday, 178, RecordedAt.AddDays(-1))],
                [new MeasurementEntry<DomainDailyActivityLevel>(Today, DomainDailyActivityLevel.MostlySedentary, RecordedAt)])));

        var reply = await host.Client<IMeasurementsService>().GetHistoryAsync(
            new GetMeasurementHistoryRequest { PersonId = personId.Value.ToString() });

        Assert.Equal(Today, reply.Today);
        Assert.Collection(
            reply.BodyWeights,
            entry =>
            {
                Assert.Equal(Yesterday, entry.Day);
                Assert.Equal(72.4m, entry.Kilograms);
                Assert.Equal(RecordedAt.AddDays(-1), entry.RecordedAt);
            },
            entry =>
            {
                Assert.Equal(Today, entry.Day);
                Assert.Equal(72.1m, entry.Kilograms);
                Assert.Equal(RecordedAt, entry.RecordedAt);
            });
        var height = Assert.Single(reply.Heights);
        Assert.Equal((Yesterday, 178, RecordedAt.AddDays(-1)), (height.Day, height.Centimetres, height.RecordedAt));
        var level = Assert.Single(reply.DailyActivityLevels);
        Assert.Equal(
            (Today, ContractDailyActivityLevel.MostlySedentary, RecordedAt),
            (level.Day, level.Level, level.RecordedAt));
    }

    [Fact]
    public async Task Get_history_returns_today_for_an_empty_history()
    {
        await using var host = await PeopleApiHost.StartAsync();
        host.Sender
            .SendAsync(Arg.Any<GetMeasurementHistoryQuery>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(new MeasurementHistoryView(Today, [], [], [])));

        var reply = await host.Client<IMeasurementsService>().GetHistoryAsync(
            new GetMeasurementHistoryRequest { PersonId = Guid.NewGuid().ToString() });

        Assert.Equal(Today, reply.Today);
        Assert.Empty(reply.BodyWeights);
        Assert.Empty(reply.Heights);
        Assert.Empty(reply.DailyActivityLevels);
    }

    [Theory]
    [MemberData(nameof(Levels))]
    public async Task Get_history_maps_every_daily_activity_level(
        ContractDailyActivityLevel contractLevel,
        DomainDailyActivityLevel domainLevel)
    {
        await using var host = await PeopleApiHost.StartAsync();
        host.Sender
            .SendAsync(Arg.Any<GetMeasurementHistoryQuery>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(new MeasurementHistoryView(
                Today,
                [],
                [],
                [new MeasurementEntry<DomainDailyActivityLevel>(Today, domainLevel, RecordedAt)])));

        var reply = await host.Client<IMeasurementsService>().GetHistoryAsync(
            new GetMeasurementHistoryRequest { PersonId = Guid.NewGuid().ToString() });

        Assert.Equal(contractLevel, Assert.Single(reply.DailyActivityLevels).Level);
    }

    [Theory]
    [MemberData(nameof(Days))]
    public async Task Record_body_weight_reaches_the_handler_and_returns_the_day_and_the_time(DateOnly? requestedDay)
    {
        await using var host = await PeopleApiHost.StartAsync();
        var personId = PersonId.New();
        host.Sender
            .SendAsync(new RecordBodyWeightCommand(personId, 72.4m, requestedDay), Arg.Any<CancellationToken>())
            .Returns(Result.Success(new RecordMeasurementResult(requestedDay ?? Today, RecordedAt)));

        var reply = await host.Client<IMeasurementsService>().RecordBodyWeightAsync(new RecordBodyWeightRequest
        {
            PersonId = personId.Value.ToString(),
            Kilograms = 72.4m,
            Day = requestedDay,
        });

        Assert.Equal(requestedDay ?? Today, reply.Day);
        Assert.Equal(RecordedAt, reply.RecordedAt);
    }

    [Fact]
    public async Task Record_height_reaches_the_handler_and_returns_the_day_and_the_time()
    {
        await using var host = await PeopleApiHost.StartAsync();
        var personId = PersonId.New();
        host.Sender
            .SendAsync(new RecordHeightCommand(personId, 178, Yesterday), Arg.Any<CancellationToken>())
            .Returns(Result.Success(new RecordMeasurementResult(Yesterday, RecordedAt)));

        var reply = await host.Client<IMeasurementsService>().RecordHeightAsync(new RecordHeightRequest
        {
            PersonId = personId.Value.ToString(),
            Centimetres = 178,
            Day = Yesterday,
        });

        Assert.Equal((Yesterday, RecordedAt), (reply.Day, reply.RecordedAt));
    }

    [Theory]
    [MemberData(nameof(Levels))]
    public async Task Record_daily_activity_level_reaches_the_handler_with_the_mapped_level(
        ContractDailyActivityLevel contractLevel,
        DomainDailyActivityLevel domainLevel)
    {
        await using var host = await PeopleApiHost.StartAsync();
        var personId = PersonId.New();
        host.Sender
            .SendAsync(new RecordDailyActivityLevelCommand(personId, domainLevel, null), Arg.Any<CancellationToken>())
            .Returns(Result.Success(new RecordMeasurementResult(Today, RecordedAt)));

        var reply = await host.Client<IMeasurementsService>().RecordDailyActivityLevelAsync(new RecordDailyActivityLevelRequest
        {
            PersonId = personId.Value.ToString(),
            Level = contractLevel,
        });

        Assert.Equal((Today, RecordedAt), (reply.Day, reply.RecordedAt));
    }

    [Fact]
    public async Task Remove_reaches_the_handler_of_each_measurement()
    {
        await using var host = await PeopleApiHost.StartAsync();
        var personId = PersonId.New();
        host.Sender.SendAsync(Arg.Any<RemoveBodyWeightCommand>(), Arg.Any<CancellationToken>()).Returns(Result.Success());
        host.Sender.SendAsync(Arg.Any<RemoveHeightCommand>(), Arg.Any<CancellationToken>()).Returns(Result.Success());
        host.Sender.SendAsync(Arg.Any<RemoveDailyActivityLevelCommand>(), Arg.Any<CancellationToken>()).Returns(Result.Success());
        var request = new RemoveMeasurementRequest { PersonId = personId.Value.ToString(), Day = Yesterday };
        var client = host.Client<IMeasurementsService>();

        await client.RemoveBodyWeightAsync(request);
        await client.RemoveHeightAsync(request);
        await client.RemoveDailyActivityLevelAsync(request);

        await host.Sender.Received(1).SendAsync(new RemoveBodyWeightCommand(personId, Yesterday), Arg.Any<CancellationToken>());
        await host.Sender.Received(1).SendAsync(new RemoveHeightCommand(personId, Yesterday), Arg.Any<CancellationToken>());
        await host.Sender.Received(1).SendAsync(new RemoveDailyActivityLevelCommand(personId, Yesterday), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Removing_a_day_without_a_value_arrives_as_a_failed_precondition_with_its_details()
    {
        await using var host = await PeopleApiHost.StartAsync();
        host.Sender
            .SendAsync(Arg.Any<RemoveBodyWeightCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failed(Failure.BusinessRule("measurement.day.no-value", "The day has no value to remove.")));

        var exception = await Assert.ThrowsAsync<RpcException>(async () =>
            await host.Client<IMeasurementsService>().RemoveBodyWeightAsync(
                new RemoveMeasurementRequest { PersonId = Guid.NewGuid().ToString(), Day = Yesterday }));

        Assert.Equal(StatusCode.FailedPrecondition, exception.StatusCode);
        Assert.Equal(
            [new RpcFailure("measurement.day.no-value", "The day has no value to remove.", null)],
            FailureStatusMapping.ToFailures(exception));
    }

    [Fact]
    public async Task Validation_failures_of_a_recording_arrive_with_their_fields()
    {
        await using var host = await PeopleApiHost.StartAsync();
        host.Sender
            .SendAsync(Arg.Any<RecordBodyWeightCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failed<RecordMeasurementResult>(
                new Failure("measurement.body-weight.range", "A body weight must lie between 1 and 700 kg.", FailureCategory.Validation)
                {
                    Target = "Kilograms",
                }));

        var exception = await Assert.ThrowsAsync<RpcException>(async () =>
            await host.Client<IMeasurementsService>().RecordBodyWeightAsync(
                new RecordBodyWeightRequest { PersonId = Guid.NewGuid().ToString(), Kilograms = 0m }));

        Assert.Equal(StatusCode.InvalidArgument, exception.StatusCode);
        Assert.Equal(
            [new RpcFailure("measurement.body-weight.range", "A body weight must lie between 1 and 700 kg.", "Kilograms")],
            FailureStatusMapping.ToFailures(exception));
    }

    [Fact]
    public async Task A_failure_of_the_query_arrives_with_its_status_code_and_details()
    {
        await using var host = await PeopleApiHost.StartAsync();
        host.Sender
            .SendAsync(Arg.Any<GetMeasurementHistoryQuery>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failed<MeasurementHistoryView>(Failure.NotFound("person.not_found", "The person does not exist.")));

        var exception = await Assert.ThrowsAsync<RpcException>(async () =>
            await host.Client<IMeasurementsService>().GetHistoryAsync(
                new GetMeasurementHistoryRequest { PersonId = Guid.NewGuid().ToString() }));

        Assert.Equal(StatusCode.NotFound, exception.StatusCode);
        Assert.Equal(
            [new RpcFailure("person.not_found", "The person does not exist.", null)],
            FailureStatusMapping.ToFailures(exception));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-a-person")]
    public async Task An_invalid_person_id_is_rejected_before_the_handler(string personId)
    {
        await using var host = await PeopleApiHost.StartAsync();
        var client = host.Client<IMeasurementsService>();
        var remove = new RemoveMeasurementRequest { PersonId = personId, Day = Yesterday };
        Func<Task>[] calls =
        [
            async () => await client.GetHistoryAsync(new GetMeasurementHistoryRequest { PersonId = personId }),
            async () => await client.RecordBodyWeightAsync(new RecordBodyWeightRequest { PersonId = personId, Kilograms = 72.4m }),
            async () => await client.RemoveBodyWeightAsync(remove),
            async () => await client.RecordHeightAsync(new RecordHeightRequest { PersonId = personId, Centimetres = 178 }),
            async () => await client.RemoveHeightAsync(remove),
            async () => await client.RecordDailyActivityLevelAsync(new RecordDailyActivityLevelRequest
            {
                PersonId = personId,
                Level = ContractDailyActivityLevel.Sedentary,
            }),
            async () => await client.RemoveDailyActivityLevelAsync(remove),
        ];

        foreach (var call in calls)
        {
            var exception = await Assert.ThrowsAsync<RpcException>(call);
            Assert.Equal(StatusCode.InvalidArgument, exception.StatusCode);
        }

        Assert.Empty(host.Sender.ReceivedCalls());
    }

    [Theory]
    [InlineData(ContractDailyActivityLevel.Unspecified)]
    [InlineData((ContractDailyActivityLevel)99)]
    public async Task A_missing_or_unknown_daily_activity_level_is_rejected_before_the_handler(ContractDailyActivityLevel level)
    {
        await using var host = await PeopleApiHost.StartAsync();

        var exception = await Assert.ThrowsAsync<RpcException>(async () =>
            await host.Client<IMeasurementsService>().RecordDailyActivityLevelAsync(new RecordDailyActivityLevelRequest
            {
                PersonId = Guid.NewGuid().ToString(),
                Level = level,
            }));

        Assert.Equal(StatusCode.InvalidArgument, exception.StatusCode);
        Assert.Empty(host.Sender.ReceivedCalls());
    }
}
