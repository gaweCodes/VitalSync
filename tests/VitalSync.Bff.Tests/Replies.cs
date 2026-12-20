using Grpc.Core;
using NSubstitute;
using NSubstitute.Core;
using ProtoBuf.Grpc;
using VitalSync.People.Grpc.Contracts;

namespace VitalSync.Bff.Tests;

internal static class Replies
{
    public const string PersonId = "5f0c6a3e-8a52-4a0e-9d55-0e3c1f0b6a11";

    public static void SignInAnswers(
        this IIdentityService identityService,
        Func<CallInfo, SignInReply> first,
        params Func<CallInfo, SignInReply>[] then) =>
        identityService
            .SignInAsync(Arg.Any<SignInRequest>(), Arg.Any<CallContext>())
            .Returns(first, then);

    public static void ProfileAnswers(
        this IProfileService profileService,
        Func<CallInfo, ProfileReply> first,
        params Func<CallInfo, ProfileReply>[] then) =>
        profileService
            .GetAsync(Arg.Any<GetProfileRequest>(), Arg.Any<CallContext>())
            .Returns(first, then);

    public static void ChangeAnswers(this IProfileService profileService, Func<CallInfo, ChangeProfileReply> answer) =>
        profileService
            .ChangeAsync(Arg.Any<ChangeProfileRequest>(), Arg.Any<CallContext>())
            .Returns(answer);

    public static Func<CallInfo, SignInReply> SignedIn(string personId) =>
        _ => new SignInReply { PersonId = personId };

    public static Func<CallInfo, SignInReply> NoPerson() => SignedIn(string.Empty);

    public static Func<CallInfo, ProfileReply> Profile(
        BiologicalSex biologicalSex = BiologicalSex.Unspecified,
        DateOnly? dateOfBirth = null) =>
        _ => new ProfileReply
        {
            DisplayName = "John Doe",
            DateOfBirth = dateOfBirth,
            BiologicalSex = biologicalSex,
        };

    public static Func<CallInfo, ChangeProfileReply> Changed() =>
        _ => new ChangeProfileReply();

    public static Func<CallInfo, T> Failed<T>(StatusCode statusCode) =>
        Failed<T>(new RpcException(new Status(statusCode, "The call failed.")));

    public static Func<CallInfo, T> Failed<T>(RpcException exception) =>
        _ => throw exception;
}
