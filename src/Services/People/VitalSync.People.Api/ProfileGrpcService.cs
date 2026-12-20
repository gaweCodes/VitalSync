using GaWeCodes.Thessera.Application.Cqrs;
using Grpc.Core;
using ProtoBuf.Grpc;
using VitalSync.People.Application.Persons.Commands.ChangeProfile;
using VitalSync.People.Application.Persons.Queries.GetProfile;
using VitalSync.People.Domain.Persons;
using VitalSync.People.Grpc.Contracts;
using static VitalSync.Grpc.FailureStatusMapping;
using ContractBiologicalSex = VitalSync.People.Grpc.Contracts.BiologicalSex;
using DomainBiologicalSex = VitalSync.People.Domain.Persons.BiologicalSex;

namespace VitalSync.People.Api;

internal sealed class ProfileGrpcService(ISender sender) : IProfileService
{
    public async ValueTask<ProfileReply> GetAsync(GetProfileRequest request, CallContext context = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var query = new GetProfileQuery(ParsePersonId(request.PersonId));
        var result = await sender.SendAsync(query, context.CancellationToken).ConfigureAwait(false);

        if (!result.IsSuccess)
        {
            throw ToRpcException(result);
        }

        var view = result.Value;
        return new ProfileReply
        {
            DisplayName = view.DisplayName,
            DateOfBirth = view.DateOfBirth,
            BiologicalSex = ToContract(view.BiologicalSex),
        };
    }

    public async ValueTask<ChangeProfileReply> ChangeAsync(ChangeProfileRequest request, CallContext context = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var command = new ChangeProfileCommand(
            ParsePersonId(request.PersonId),
            request.DisplayName,
            request.DateOfBirth,
            ToDomain(request.BiologicalSex));
        var result = await sender.SendAsync(command, context.CancellationToken).ConfigureAwait(false);

        return result.IsSuccess ? new ChangeProfileReply() : throw ToRpcException(result);
    }

    private static PersonId ParsePersonId(string value) =>
        Guid.TryParse(value, out var id)
            ? new PersonId(id)
            : throw new RpcException(new Status(StatusCode.InvalidArgument, $"'{value}' is not a valid person id."));

    private static ContractBiologicalSex ToContract(DomainBiologicalSex? biologicalSex) => biologicalSex switch
    {
        null => ContractBiologicalSex.Unspecified,
        DomainBiologicalSex.Female => ContractBiologicalSex.Female,
        DomainBiologicalSex.Male => ContractBiologicalSex.Male,
        DomainBiologicalSex.Diverse => ContractBiologicalSex.Diverse,
        _ => throw new ArgumentOutOfRangeException(nameof(biologicalSex), biologicalSex, "The biological sex has no counterpart in the contract."),
    };

    private static DomainBiologicalSex? ToDomain(ContractBiologicalSex biologicalSex) => biologicalSex switch
    {
        ContractBiologicalSex.Unspecified => null,
        ContractBiologicalSex.Female => DomainBiologicalSex.Female,
        ContractBiologicalSex.Male => DomainBiologicalSex.Male,
        ContractBiologicalSex.Diverse => DomainBiologicalSex.Diverse,
        _ => throw new RpcException(new Status(StatusCode.InvalidArgument, $"'{biologicalSex}' is not a valid biological sex.")),
    };
}
