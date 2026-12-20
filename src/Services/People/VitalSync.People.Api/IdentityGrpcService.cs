using GaWeCodes.Thessera.Application.Cqrs;
using ProtoBuf.Grpc;
using VitalSync.People.Application.Identities.Commands.SignIn;
using VitalSync.People.Grpc.Contracts;
using static VitalSync.Grpc.FailureStatusMapping;

namespace VitalSync.People.Api;

internal sealed class IdentityGrpcService(ISender sender) : IIdentityService
{
    public async ValueTask<SignInReply> SignInAsync(SignInRequest request, CallContext context = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var command = new SignInCommand(request.Issuer, request.Subject, request.DisplayName);
        var result = await sender.SendAsync(command, context.CancellationToken).ConfigureAwait(false);

        return result.IsSuccess
            ? new SignInReply { PersonId = result.Value.PersonId?.Value.ToString() ?? string.Empty }
            : throw ToRpcException(result);
    }
}
