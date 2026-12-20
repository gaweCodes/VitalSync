using System.Text.Json;
using Grpc.Core;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using VitalSync.Grpc;

namespace VitalSync.Bff.Failures;

internal sealed class RpcFailureProblemDetails(IProblemDetailsService problemDetailsService) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(httpContext);

        if (exception is not RpcException rpcException || ToHttpStatusCode(rpcException.StatusCode) is not { } statusCode)
        {
            return false;
        }

        var problemDetails = rpcException.StatusCode == StatusCode.InvalidArgument
            ? new ValidationProblemDetails(FieldErrors(rpcException))
            : new ProblemDetails();
        problemDetails.Status = statusCode;
        httpContext.Response.StatusCode = statusCode;

        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problemDetails,
        }).ConfigureAwait(false);
    }

    public static int? ToHttpStatusCode(StatusCode statusCode) => statusCode switch
    {
        StatusCode.InvalidArgument => StatusCodes.Status400BadRequest,
        StatusCode.PermissionDenied => StatusCodes.Status403Forbidden,
        StatusCode.NotFound => StatusCodes.Status404NotFound,
        StatusCode.Aborted => StatusCodes.Status409Conflict,
        StatusCode.FailedPrecondition => StatusCodes.Status422UnprocessableEntity,
        _ => null,
    };

    private static Dictionary<string, string[]> FieldErrors(RpcException exception) =>
        FailureStatusMapping.ToFailures(exception)
            .GroupBy(static failure => failure.Target is null ? string.Empty : JsonNamingPolicy.CamelCase.ConvertName(failure.Target))
            .ToDictionary(static field => field.Key, static field => field.Select(static failure => failure.Code).ToArray());
}
