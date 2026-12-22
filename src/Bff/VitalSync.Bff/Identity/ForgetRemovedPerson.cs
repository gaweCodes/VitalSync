using Grpc.Core;

namespace VitalSync.Bff.Identity;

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
