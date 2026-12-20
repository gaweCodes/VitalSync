using GaWeCodes.Thessera.Application.Results;
using Grpc.Core;

namespace VitalSync.Grpc.Tests;

public sealed class FailureStatusMappingTests
{
    public static TheoryData<FailureCategory, StatusCode> Mappings => new()
    {
        { FailureCategory.Validation, StatusCode.InvalidArgument },
        { FailureCategory.BusinessRule, StatusCode.FailedPrecondition },
        { FailureCategory.NotFound, StatusCode.NotFound },
        { FailureCategory.Conflict, StatusCode.Aborted },
        { FailureCategory.Forbidden, StatusCode.PermissionDenied },
    };

    [Theory]
    [MemberData(nameof(Mappings))]
    public void ToStatusCode_ForADeclaredCategory_ReturnsTheAgreedStatus(FailureCategory category, StatusCode expected) =>
        Assert.Equal(expected, FailureStatusMapping.ToStatusCode(category));

    [Fact]
    public void EveryDeclaredCategory_IsMappedToSomethingOtherThanUnknown()
    {
        var unmapped = Enum.GetValues<FailureCategory>()
            .Where(static category => FailureStatusMapping.ToStatusCode(category) == StatusCode.Unknown)
            .ToList();

        Assert.True(
            unmapped.Count == 0,
            $"The gRPC mapping falls through to StatusCode.Unknown for: {string.Join(", ", unmapped)}. A switch over an enum always needs a discard arm, so the compiler cannot report this - add the category to the mapping and to this test.");
    }

    [Fact]
    public void ToStatusCode_ForAnUndeclaredCategory_FallsBackToUnknown() =>
        Assert.Equal(StatusCode.Unknown, FailureStatusMapping.ToStatusCode((FailureCategory)int.MaxValue));

    [Fact]
    public void ToRpcException_TakesTheStatusFromTheFirstFailure()
    {
        var result = Result.Failed(
        [
            Failure.NotFound("person.not_found", "No such person."),
            Failure.Conflict("identity.conflict", "The identity changed meanwhile."),
        ]);

        var exception = FailureStatusMapping.ToRpcException(result);

        Assert.Equal(StatusCode.NotFound, exception.StatusCode);
        Assert.Equal(
            "person.not_found: No such person.; identity.conflict: The identity changed meanwhile.",
            exception.Status.Detail);
    }

    [Fact]
    public void A_failure_sent_and_read_back_arrives_unchanged()
    {
        var result = Result.Failed(
        [
            new Failure("person.display_name.length", "The display name needs 1 to 100 characters.", FailureCategory.Validation)
            {
                Target = "displayName",
            },
            Failure.BusinessRule("person.removed", "A removed person cannot change."),
            new Failure("person.date_of_birth.past", "The date of birth must lie before today.", FailureCategory.Validation)
            {
                Target = "dateOfBirth",
            },
            Failure.Forbidden("person.foreign", "This person belongs to someone else."),
        ]);

        var failures = FailureStatusMapping.ToFailures(FailureStatusMapping.ToRpcException(result));

        Assert.Equal(
            [
                new RpcFailure("person.display_name.length", "The display name needs 1 to 100 characters.", "displayName"),
                new RpcFailure("person.removed", "A removed person cannot change.", null),
                new RpcFailure("person.date_of_birth.past", "The date of birth must lie before today.", "dateOfBirth"),
                new RpcFailure("person.foreign", "This person belongs to someone else.", null),
            ],
            failures);
    }

    [Fact]
    public void ToFailures_WithoutStatusDetails_ReturnsNoFailure()
    {
        var exception = new RpcException(new Status(StatusCode.Unavailable, "The service is not reachable."));

        Assert.Empty(FailureStatusMapping.ToFailures(exception));
    }

    [Fact]
    public void ToRpcException_ForASuccessfulResult_IsRejected() =>
        Assert.Throws<ArgumentException>(() => FailureStatusMapping.ToRpcException(Result.Success()));
}
