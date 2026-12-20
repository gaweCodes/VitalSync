using System.Net;
using Grpc.Core;
using NSubstitute;
using ProtoBuf.Grpc;
using VitalSync.People.Grpc.Contracts;

namespace VitalSync.Bff.Tests;

public sealed class PersonIdentificationTests
{
    private static readonly Uri Profile = new("/api/profile", UriKind.Relative);

    [Fact]
    public async Task Signing_in_sends_the_placeholder_identity()
    {
        await using var host = await BffHost.StartAsync();
        host.IdentityService.SignInAnswers(Replies.SignedIn(Replies.PersonId));
        host.ProfileService.ProfileAnswers(Replies.Profile());

        using var response = await host.Client.GetAsync(Profile, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await host.IdentityService.Received(1).SignInAsync(
            Arg.Is<SignInRequest>(request =>
                request.Issuer == "urn:vitalsync:placeholder"
                && request.Subject == "owner"
                && request.DisplayName == "John Doe"),
            Arg.Any<CallContext>());
        await host.ProfileService.Received(1).GetAsync(
            Arg.Is<GetProfileRequest>(request => request.PersonId == Replies.PersonId),
            Arg.Any<CallContext>());
    }

    [Fact]
    public async Task The_person_id_is_remembered_between_requests()
    {
        await using var host = await BffHost.StartAsync();
        host.IdentityService.SignInAnswers(Replies.SignedIn(Replies.PersonId));
        host.ProfileService.ProfileAnswers(Replies.Profile());

        using var first = await host.Client.GetAsync(Profile, TestContext.Current.CancellationToken);
        using var second = await host.Client.GetAsync(Profile, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        await host.IdentityService.Received(1).SignInAsync(Arg.Any<SignInRequest>(), Arg.Any<CallContext>());
    }

    [Fact]
    public async Task A_sign_in_without_a_person_is_retried_once()
    {
        await using var host = await BffHost.StartAsync();
        host.IdentityService.SignInAnswers(Replies.NoPerson(), Replies.SignedIn(Replies.PersonId));
        host.ProfileService.ProfileAnswers(Replies.Profile());

        using var response = await host.Client.GetAsync(Profile, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await host.IdentityService.Received(2).SignInAsync(Arg.Any<SignInRequest>(), Arg.Any<CallContext>());
    }

    [Fact]
    public async Task A_sign_in_conflict_is_retried_once()
    {
        await using var host = await BffHost.StartAsync();
        host.IdentityService.SignInAnswers(Replies.Failed<SignInReply>(StatusCode.Aborted), Replies.SignedIn(Replies.PersonId));
        host.ProfileService.ProfileAnswers(Replies.Profile());

        using var response = await host.Client.GetAsync(Profile, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await host.IdentityService.Received(2).SignInAsync(Arg.Any<SignInRequest>(), Arg.Any<CallContext>());
    }

    [Fact]
    public async Task A_second_sign_in_conflict_is_answered_as_conflict()
    {
        await using var host = await BffHost.StartAsync();
        host.IdentityService.SignInAnswers(
            Replies.Failed<SignInReply>(StatusCode.Aborted),
            Replies.Failed<SignInReply>(StatusCode.Aborted));

        using var response = await host.Client.GetAsync(Profile, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        await host.ProfileService.DidNotReceive().GetAsync(Arg.Any<GetProfileRequest>(), Arg.Any<CallContext>());
    }

    [Fact]
    public async Task A_second_sign_in_without_a_person_is_a_server_error()
    {
        await using var host = await BffHost.StartAsync();
        host.IdentityService.SignInAnswers(Replies.NoPerson(), Replies.NoPerson());

        using var response = await host.Client.GetAsync(Profile, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        await host.ProfileService.DidNotReceive().GetAsync(Arg.Any<GetProfileRequest>(), Arg.Any<CallContext>());
    }

    [Fact]
    public async Task A_removed_person_is_forgotten_and_signed_in_again()
    {
        await using var host = await BffHost.StartAsync();
        host.IdentityService.SignInAnswers(Replies.SignedIn(Replies.PersonId));
        host.ProfileService.ProfileAnswers(Replies.Failed<ProfileReply>(StatusCode.NotFound), Replies.Profile());

        using var removed = await host.Client.GetAsync(Profile, TestContext.Current.CancellationToken);
        using var signedInAgain = await host.Client.GetAsync(Profile, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, removed.StatusCode);
        Assert.Equal(HttpStatusCode.OK, signedInAgain.StatusCode);
        await host.IdentityService.Received(2).SignInAsync(Arg.Any<SignInRequest>(), Arg.Any<CallContext>());
    }

    [Fact]
    public async Task A_health_check_does_not_sign_in()
    {
        await using var host = await BffHost.StartAsync();

        using var response = await host.Client.GetAsync(new Uri("/health", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await host.IdentityService.DidNotReceive().SignInAsync(Arg.Any<SignInRequest>(), Arg.Any<CallContext>());
    }
}
