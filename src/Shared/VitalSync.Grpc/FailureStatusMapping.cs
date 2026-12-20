using GaWeCodes.Thessera.Application.Results;
using Google.Protobuf.WellKnownTypes;
using Google.Rpc;
using Grpc.Core;

namespace VitalSync.Grpc;

public static class FailureStatusMapping
{
    public const string ErrorDomain = "vitalsync";

    private const string MessageKey = "message";

    public static StatusCode ToStatusCode(FailureCategory category) => category switch
    {
        FailureCategory.Validation => StatusCode.InvalidArgument,
        FailureCategory.BusinessRule => StatusCode.FailedPrecondition,
        FailureCategory.NotFound => StatusCode.NotFound,
        FailureCategory.Conflict => StatusCode.Aborted,
        FailureCategory.Forbidden => StatusCode.PermissionDenied,
        _ => StatusCode.Unknown,
    };

    public static RpcException ToRpcException(Result result)
    {
        ArgumentNullException.ThrowIfNull(result);

        if (result.IsSuccess)
        {
            throw new ArgumentException("A successful result carries no failure to send.", nameof(result));
        }

        var status = new Google.Rpc.Status
        {
            Code = (int)ToStatusCode(result.Failures[0].Category),
            Message = string.Join("; ", result.Failures.Select(static failure => $"{failure.Code}: {failure.Message}")),
        };
        status.Details.AddRange(result.Failures.Select(Pack));

        return status.ToRpcException();
    }

    public static IReadOnlyList<RpcFailure> ToFailures(RpcException exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        var status = exception.GetRpcStatus();
        return status is null ? [] : [.. status.Details.SelectMany(Unpack)];
    }

    private static Any Pack(Failure failure) => failure.Target is null
        ? Any.Pack(new ErrorInfo
        {
            Reason = failure.Code,
            Domain = ErrorDomain,
            Metadata = { [MessageKey] = failure.Message },
        })
        : Any.Pack(new BadRequest
        {
            FieldViolations =
            {
                new BadRequest.Types.FieldViolation
                {
                    Field = failure.Target,
                    Description = failure.Message,
                    Reason = failure.Code,
                },
            },
        });

    private static IEnumerable<RpcFailure> Unpack(Any detail) =>
        detail.TryUnpack<BadRequest>(out var badRequest)
            ? badRequest.FieldViolations.Select(static violation =>
                new RpcFailure(violation.Reason, violation.Description, violation.Field))
            : detail.TryUnpack<ErrorInfo>(out var errorInfo)
                && string.Equals(errorInfo.Domain, ErrorDomain, StringComparison.Ordinal)
                ? [new RpcFailure(errorInfo.Reason, errorInfo.Metadata.GetValueOrDefault(MessageKey, string.Empty), null)]
                : [];
}
