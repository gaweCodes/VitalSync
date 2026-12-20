using GaWeCodes.Thessera.Application.Results;
using Grpc.Core;
using NSubstitute;
using VitalSync.Grpc;
using VitalSync.People.Application.Identities.Commands.SignIn;
using VitalSync.People.Domain.Persons;
using VitalSync.People.Grpc.Contracts;

namespace VitalSync.People.Api.Tests;

public sealed class IdentityGrpcServiceTests
{
    [Fact]
    public async Task Sign_in_reaches_the_handler_and_returns_the_person_id()
    {
        await using var host = await PeopleApiHost.StartAsync();
        var personId = PersonId.New();
        host.Sender
            .SendAsync(new SignInCommand("https://id.example", "subject-1", "Anna"), Arg.Any<CancellationToken>())
            .Returns(Result.Success(new SignInResult(personId)));

        var reply = await host.Client<IIdentityService>().SignInAsync(
            new SignInRequest { Issuer = "https://id.example", Subject = "subject-1", DisplayName = "Anna" });

        Assert.Equal(personId.Value.ToString(), reply.PersonId);
    }

    [Fact]
    public async Task Sign_in_without_a_person_returns_an_empty_person_id()
    {
        await using var host = await PeopleApiHost.StartAsync();
        host.Sender
            .SendAsync(Arg.Any<SignInCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(new SignInResult(null)));

        var reply = await host.Client<IIdentityService>().SignInAsync(
            new SignInRequest { Issuer = "https://id.example", Subject = "subject-1", DisplayName = "Anna" });

        Assert.Equal(string.Empty, reply.PersonId);
    }

    [Fact]
    public async Task A_sign_in_conflict_arrives_as_aborted_with_its_details()
    {
        await using var host = await PeopleApiHost.StartAsync();
        host.Sender
            .SendAsync(Arg.Any<SignInCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failed<SignInResult>(Failure.Conflict("identity.concurrent_sign_in", "Another sign-in won.")));

        var exception = await Assert.ThrowsAsync<RpcException>(async () => await host.Client<IIdentityService>().SignInAsync(
            new SignInRequest { Issuer = "https://id.example", Subject = "subject-1", DisplayName = "Anna" }));

        Assert.Equal(StatusCode.Aborted, exception.StatusCode);
        Assert.Equal(
            [new RpcFailure("identity.concurrent_sign_in", "Another sign-in won.", null)],
            FailureStatusMapping.ToFailures(exception));
    }
}
