using GaWeCodes.Thessera.Application.Cqrs;
using GaWeCodes.Thessera.Application.Results;
using Grpc.Core;
using ProtoBuf.Grpc;
using VitalSync.People.Application.Measurements.Commands;
using VitalSync.People.Application.Measurements.Commands.RecordBodyWeight;
using VitalSync.People.Application.Measurements.Commands.RecordDailyActivityLevel;
using VitalSync.People.Application.Measurements.Commands.RecordHeight;
using VitalSync.People.Application.Measurements.Commands.RemoveBodyWeight;
using VitalSync.People.Application.Measurements.Commands.RemoveDailyActivityLevel;
using VitalSync.People.Application.Measurements.Commands.RemoveHeight;
using VitalSync.People.Application.Measurements.Queries.GetMeasurementHistory;
using VitalSync.People.Grpc.Contracts;
using static VitalSync.Grpc.FailureStatusMapping;
using ContractDailyActivityLevel = VitalSync.People.Grpc.Contracts.DailyActivityLevel;
using DomainDailyActivityLevel = VitalSync.People.Domain.Measurements.DailyActivityLevel;

namespace VitalSync.People.Api;

internal sealed class MeasurementsGrpcService(ISender sender) : IMeasurementsService
{
    public async ValueTask<MeasurementHistoryReply> GetHistoryAsync(
        GetMeasurementHistoryRequest request,
        CallContext context = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var query = new GetMeasurementHistoryQuery(PersonIdArgument.Parse(request.PersonId));
        var result = await sender.SendAsync(query, context.CancellationToken).ConfigureAwait(false);

        if (!result.IsSuccess)
        {
            throw ToRpcException(result);
        }

        var view = result.Value;
        var reply = new MeasurementHistoryReply { Today = view.Today };
        foreach (var entry in view.BodyWeights)
        {
            reply.BodyWeights.Add(new BodyWeightEntry
            {
                Day = entry.Day,
                Kilograms = entry.Value,
                RecordedAt = entry.RecordedAt,
            });
        }

        foreach (var entry in view.Heights)
        {
            reply.Heights.Add(new HeightEntry
            {
                Day = entry.Day,
                Centimetres = entry.Value,
                RecordedAt = entry.RecordedAt,
            });
        }

        foreach (var entry in view.DailyActivityLevels)
        {
            reply.DailyActivityLevels.Add(new DailyActivityLevelEntry
            {
                Day = entry.Day,
                Level = ToContract(entry.Value),
                RecordedAt = entry.RecordedAt,
            });
        }

        return reply;
    }

    public async ValueTask<RecordMeasurementReply> RecordBodyWeightAsync(
        RecordBodyWeightRequest request,
        CallContext context = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var command = new RecordBodyWeightCommand(PersonIdArgument.Parse(request.PersonId), request.Kilograms, request.Day);
        return Recorded(await sender.SendAsync(command, context.CancellationToken).ConfigureAwait(false));
    }

    public async ValueTask<RemoveMeasurementReply> RemoveBodyWeightAsync(
        RemoveMeasurementRequest request,
        CallContext context = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var command = new RemoveBodyWeightCommand(PersonIdArgument.Parse(request.PersonId), request.Day);
        return Removed(await sender.SendAsync(command, context.CancellationToken).ConfigureAwait(false));
    }

    public async ValueTask<RecordMeasurementReply> RecordHeightAsync(
        RecordHeightRequest request,
        CallContext context = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var command = new RecordHeightCommand(PersonIdArgument.Parse(request.PersonId), request.Centimetres, request.Day);
        return Recorded(await sender.SendAsync(command, context.CancellationToken).ConfigureAwait(false));
    }

    public async ValueTask<RemoveMeasurementReply> RemoveHeightAsync(
        RemoveMeasurementRequest request,
        CallContext context = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var command = new RemoveHeightCommand(PersonIdArgument.Parse(request.PersonId), request.Day);
        return Removed(await sender.SendAsync(command, context.CancellationToken).ConfigureAwait(false));
    }

    public async ValueTask<RecordMeasurementReply> RecordDailyActivityLevelAsync(
        RecordDailyActivityLevelRequest request,
        CallContext context = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var command = new RecordDailyActivityLevelCommand(
            PersonIdArgument.Parse(request.PersonId),
            ToDomain(request.Level),
            request.Day);
        return Recorded(await sender.SendAsync(command, context.CancellationToken).ConfigureAwait(false));
    }

    public async ValueTask<RemoveMeasurementReply> RemoveDailyActivityLevelAsync(
        RemoveMeasurementRequest request,
        CallContext context = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var command = new RemoveDailyActivityLevelCommand(PersonIdArgument.Parse(request.PersonId), request.Day);
        return Removed(await sender.SendAsync(command, context.CancellationToken).ConfigureAwait(false));
    }

    private static RecordMeasurementReply Recorded(Result<RecordMeasurementResult> result) =>
        result.IsSuccess
            ? new RecordMeasurementReply { Day = result.Value.Day, RecordedAt = result.Value.RecordedAt }
            : throw ToRpcException(result);

    private static RemoveMeasurementReply Removed(Result result) =>
        result.IsSuccess ? new RemoveMeasurementReply() : throw ToRpcException(result);

    private static ContractDailyActivityLevel ToContract(DomainDailyActivityLevel level) => level switch
    {
        DomainDailyActivityLevel.Sedentary => ContractDailyActivityLevel.Sedentary,
        DomainDailyActivityLevel.MostlySedentary => ContractDailyActivityLevel.MostlySedentary,
        DomainDailyActivityLevel.MostlyStandingOrWalking => ContractDailyActivityLevel.MostlyStandingOrWalking,
        DomainDailyActivityLevel.PhysicallyDemanding => ContractDailyActivityLevel.PhysicallyDemanding,
        _ => throw new ArgumentOutOfRangeException(nameof(level), level, "The daily activity level has no counterpart in the contract."),
    };

    private static DomainDailyActivityLevel ToDomain(ContractDailyActivityLevel level) => level switch
    {
        ContractDailyActivityLevel.Sedentary => DomainDailyActivityLevel.Sedentary,
        ContractDailyActivityLevel.MostlySedentary => DomainDailyActivityLevel.MostlySedentary,
        ContractDailyActivityLevel.MostlyStandingOrWalking => DomainDailyActivityLevel.MostlyStandingOrWalking,
        ContractDailyActivityLevel.PhysicallyDemanding => DomainDailyActivityLevel.PhysicallyDemanding,
        _ => throw new RpcException(new Status(StatusCode.InvalidArgument, $"'{level}' is not a valid daily activity level.")),
    };
}
