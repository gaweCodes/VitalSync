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

    public static void PreferencesAnswers(
        this IPreferencesService preferencesService,
        Func<CallInfo, PreferencesReply> first,
        params Func<CallInfo, PreferencesReply>[] then) =>
        preferencesService
            .GetAsync(Arg.Any<GetPreferencesRequest>(), Arg.Any<CallContext>())
            .Returns(first, then);

    public static void SetAnswers(this IPreferencesService preferencesService, Func<CallInfo, SetPreferencesReply> answer) =>
        preferencesService
            .SetAsync(Arg.Any<SetPreferencesRequest>(), Arg.Any<CallContext>())
            .Returns(answer);

    public static void TimeZonesAnswers(this IPreferencesService preferencesService, Func<CallInfo, TimeZonesReply> answer) =>
        preferencesService
            .GetTimeZonesAsync(Arg.Any<GetTimeZonesRequest>(), Arg.Any<CallContext>())
            .Returns(answer);

    public static Func<CallInfo, PreferencesReply> Preferences(FirstDayOfWeek firstDayOfWeek = FirstDayOfWeek.Monday) =>
        _ => new PreferencesReply { TimeZone = "Europe/Zurich", FirstDayOfWeek = firstDayOfWeek };

    public static Func<CallInfo, SetPreferencesReply> PreferencesSet() =>
        _ => new SetPreferencesReply();

    public static Func<CallInfo, T> Failed<T>(StatusCode statusCode) =>
        Failed<T>(new RpcException(new Status(statusCode, "The call failed.")));

    public static Func<CallInfo, T> Failed<T>(RpcException exception) =>
        _ => throw exception;
}
