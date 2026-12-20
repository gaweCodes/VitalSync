using Grpc.Core;
using VitalSync.Bff.Identity;

namespace VitalSync.Bff.Profile;

internal sealed class ForgetRemovedPerson(RememberedPersonIds rememberedPersonIds) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        try
        {
            return await next(context).ConfigureAwait(false);
        }
        catch (RpcException exception) when (exception.StatusCode == StatusCode.NotFound)
        {
            rememberedPersonIds.Forget(context.HttpContext.User);
            throw;
        }
    }
}
