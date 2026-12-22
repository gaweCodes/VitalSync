using GaWeCodes.Thessera.Application.Cqrs;
using Grpc.Core;
using ProtoBuf.Grpc;
using VitalSync.People.Application.Persons.Commands.SetPreferences;
using VitalSync.People.Application.Persons.Queries.GetPreferences;
using VitalSync.People.Application.Persons.Queries.GetTimeZones;
using VitalSync.People.Grpc.Contracts;
using static VitalSync.Grpc.FailureStatusMapping;
using ContractFirstDayOfWeek = VitalSync.People.Grpc.Contracts.FirstDayOfWeek;

namespace VitalSync.People.Api;

internal sealed class PreferencesGrpcService(ISender sender) : IPreferencesService
{
    public async ValueTask<PreferencesReply> GetAsync(GetPreferencesRequest request, CallContext context = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var query = new GetPreferencesQuery(PersonIdArgument.Parse(request.PersonId));
        var result = await sender.SendAsync(query, context.CancellationToken).ConfigureAwait(false);

        if (!result.IsSuccess)
        {
            throw ToRpcException(result);
        }

        var view = result.Value;
        return new PreferencesReply
        {
            TimeZone = view.TimeZone,
            FirstDayOfWeek = ToContract(view.FirstDayOfWeek),
        };
    }

    public async ValueTask<SetPreferencesReply> SetAsync(SetPreferencesRequest request, CallContext context = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var command = new SetPreferencesCommand(
            PersonIdArgument.Parse(request.PersonId),
            request.TimeZone,
            ToDomain(request.FirstDayOfWeek));
        var result = await sender.SendAsync(command, context.CancellationToken).ConfigureAwait(false);

        return result.IsSuccess ? new SetPreferencesReply() : throw ToRpcException(result);
    }

    public async ValueTask<TimeZonesReply> GetTimeZonesAsync(GetTimeZonesRequest request, CallContext context = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var result = await sender.SendAsync(new GetTimeZonesQuery(), context.CancellationToken).ConfigureAwait(false);

        if (!result.IsSuccess)
        {
            throw ToRpcException(result);
        }

        var reply = new TimeZonesReply();
        foreach (var zone in result.Value)
        {
            var entry = new TimeZoneEntry { Id = zone.Id };
            foreach (var alias in zone.Aliases)
            {
                entry.Aliases.Add(alias);
            }

            reply.TimeZones.Add(entry);
        }

        return reply;
    }

    private static ContractFirstDayOfWeek ToContract(DayOfWeek firstDayOfWeek) => firstDayOfWeek switch
    {
        DayOfWeek.Monday => ContractFirstDayOfWeek.Monday,
        DayOfWeek.Tuesday => ContractFirstDayOfWeek.Tuesday,
        DayOfWeek.Wednesday => ContractFirstDayOfWeek.Wednesday,
        DayOfWeek.Thursday => ContractFirstDayOfWeek.Thursday,
        DayOfWeek.Friday => ContractFirstDayOfWeek.Friday,
        DayOfWeek.Saturday => ContractFirstDayOfWeek.Saturday,
        DayOfWeek.Sunday => ContractFirstDayOfWeek.Sunday,
        _ => throw new ArgumentOutOfRangeException(nameof(firstDayOfWeek), firstDayOfWeek, "The first day of the week has no counterpart in the contract."),
    };

    private static DayOfWeek ToDomain(ContractFirstDayOfWeek firstDayOfWeek) => firstDayOfWeek switch
    {
        ContractFirstDayOfWeek.Monday => DayOfWeek.Monday,
        ContractFirstDayOfWeek.Tuesday => DayOfWeek.Tuesday,
        ContractFirstDayOfWeek.Wednesday => DayOfWeek.Wednesday,
        ContractFirstDayOfWeek.Thursday => DayOfWeek.Thursday,
        ContractFirstDayOfWeek.Friday => DayOfWeek.Friday,
        ContractFirstDayOfWeek.Saturday => DayOfWeek.Saturday,
        ContractFirstDayOfWeek.Sunday => DayOfWeek.Sunday,
        _ => throw new RpcException(new Status(StatusCode.InvalidArgument, $"'{firstDayOfWeek}' is not a valid first day of the week.")),
    };
}
