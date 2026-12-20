using GaWeCodes.Thessera.Application.Results;
using Grpc.Core;
using NSubstitute;
using VitalSync.Grpc;
using VitalSync.People.Application.Persons.Commands.ChangeProfile;
using VitalSync.People.Application.Persons.Queries.GetProfile;
using VitalSync.People.Domain.Persons;
using VitalSync.People.Grpc.Contracts;
using ContractBiologicalSex = VitalSync.People.Grpc.Contracts.BiologicalSex;
using DomainBiologicalSex = VitalSync.People.Domain.Persons.BiologicalSex;

namespace VitalSync.People.Api.Tests;

public sealed class ProfileGrpcServiceTests
{
    private static readonly DateOnly DateOfBirth = new(1990, 4, 12);

    public static TheoryData<ContractBiologicalSex, DomainBiologicalSex?> BiologicalSexes => new()
    {
        { ContractBiologicalSex.Unspecified, null },
        { ContractBiologicalSex.Female, DomainBiologicalSex.Female },
        { ContractBiologicalSex.Male, DomainBiologicalSex.Male },
        { ContractBiologicalSex.Diverse, DomainBiologicalSex.Diverse },
    };

    public static TheoryData<FailureCategory, StatusCode> FailureCategories => new()
    {
        { FailureCategory.Validation, StatusCode.InvalidArgument },
        { FailureCategory.BusinessRule, StatusCode.FailedPrecondition },
        { FailureCategory.NotFound, StatusCode.NotFound },
        { FailureCategory.Conflict, StatusCode.Aborted },
        { FailureCategory.Forbidden, StatusCode.PermissionDenied },
    };

    [Theory]
    [MemberData(nameof(BiologicalSexes))]
    public async Task Get_reaches_the_handler_and_returns_the_profile(
        ContractBiologicalSex contractSex,
        DomainBiologicalSex? domainSex)
    {
        await using var host = await PeopleApiHost.StartAsync();
        var personId = PersonId.New();
        host.Sender
            .SendAsync(new GetProfileQuery(personId), Arg.Any<CancellationToken>())
            .Returns(Result.Success(new ProfileView("Anna", DateOfBirth, domainSex, Guid.NewGuid())));

        var reply = await host.Client<IProfileService>().GetAsync(
            new GetProfileRequest { PersonId = personId.Value.ToString() });

        Assert.Equal("Anna", reply.DisplayName);
        Assert.Equal(DateOfBirth, reply.DateOfBirth);
        Assert.Equal(contractSex, reply.BiologicalSex);
    }

    [Fact]
    public async Task Get_returns_a_profile_without_a_date_of_birth()
    {
        await using var host = await PeopleApiHost.StartAsync();
        host.Sender
            .SendAsync(Arg.Any<GetProfileQuery>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(new ProfileView("Anna", null, null, null)));

        var reply = await host.Client<IProfileService>().GetAsync(
            new GetProfileRequest { PersonId = Guid.NewGuid().ToString() });

        Assert.Null(reply.DateOfBirth);
    }

    [Theory]
    [MemberData(nameof(BiologicalSexes))]
    public async Task Change_reaches_the_handler_with_the_mapped_command(
        ContractBiologicalSex contractSex,
        DomainBiologicalSex? domainSex)
    {
        await using var host = await PeopleApiHost.StartAsync();
        var personId = PersonId.New();
        host.Sender
            .SendAsync(Arg.Any<ChangeProfileCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        await host.Client<IProfileService>().ChangeAsync(new ChangeProfileRequest
        {
            PersonId = personId.Value.ToString(),
            DisplayName = "Anna",
            DateOfBirth = DateOfBirth,
            BiologicalSex = contractSex,
        });

        await host.Sender.Received(1).SendAsync(
            new ChangeProfileCommand(personId, "Anna", DateOfBirth, domainSex),
            Arg.Any<CancellationToken>());
    }

    [Theory]
    [MemberData(nameof(FailureCategories))]
    public async Task A_failure_arrives_with_its_status_code_and_details(FailureCategory category, StatusCode statusCode)
    {
        await using var host = await PeopleApiHost.StartAsync();
        host.Sender
            .SendAsync(Arg.Any<ChangeProfileCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failed(new Failure("person.failure", "The change failed.", category)));

        var exception = await Assert.ThrowsAsync<RpcException>(async () =>
            await host.Client<IProfileService>().ChangeAsync(ValidChange()));

        Assert.Equal(statusCode, exception.StatusCode);
        Assert.Equal([new RpcFailure("person.failure", "The change failed.", null)], FailureStatusMapping.ToFailures(exception));
    }

    [Fact]
    public async Task A_failure_of_the_query_arrives_with_its_status_code_and_details()
    {
        await using var host = await PeopleApiHost.StartAsync();
        host.Sender
            .SendAsync(Arg.Any<GetProfileQuery>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failed<ProfileView>(Failure.NotFound("person.not_found", "The person does not exist.")));

        var exception = await Assert.ThrowsAsync<RpcException>(async () =>
            await host.Client<IProfileService>().GetAsync(new GetProfileRequest { PersonId = Guid.NewGuid().ToString() }));

        Assert.Equal(StatusCode.NotFound, exception.StatusCode);
        Assert.Equal(
            [new RpcFailure("person.not_found", "The person does not exist.", null)],
            FailureStatusMapping.ToFailures(exception));
    }

    [Fact]
    public async Task Validation_failures_arrive_with_their_fields()
    {
        await using var host = await PeopleApiHost.StartAsync();
        host.Sender
            .SendAsync(Arg.Any<ChangeProfileCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failed(
            [
                new Failure("person.display_name.length", "The display name needs 1 to 100 characters.", FailureCategory.Validation)
                {
                    Target = "displayName",
                },
                new Failure("person.date_of_birth.past", "The date of birth must lie before today.", FailureCategory.Validation)
                {
                    Target = "dateOfBirth",
                },
            ]));

        var exception = await Assert.ThrowsAsync<RpcException>(async () =>
            await host.Client<IProfileService>().ChangeAsync(ValidChange()));

        Assert.Equal(StatusCode.InvalidArgument, exception.StatusCode);
        Assert.Equal(
            [
                new RpcFailure("person.display_name.length", "The display name needs 1 to 100 characters.", "displayName"),
                new RpcFailure("person.date_of_birth.past", "The date of birth must lie before today.", "dateOfBirth"),
            ],
            FailureStatusMapping.ToFailures(exception));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-a-person")]
    public async Task An_invalid_person_id_is_rejected_before_the_handler(string personId)
    {
        await using var host = await PeopleApiHost.StartAsync();

        var getException = await Assert.ThrowsAsync<RpcException>(async () =>
            await host.Client<IProfileService>().GetAsync(new GetProfileRequest { PersonId = personId }));
        var changeException = await Assert.ThrowsAsync<RpcException>(async () =>
            await host.Client<IProfileService>().ChangeAsync(new ChangeProfileRequest { PersonId = personId, DisplayName = "Anna" }));

        Assert.Equal(StatusCode.InvalidArgument, getException.StatusCode);
        Assert.Equal(StatusCode.InvalidArgument, changeException.StatusCode);
        Assert.Empty(host.Sender.ReceivedCalls());
    }

    [Fact]
    public async Task An_unknown_biological_sex_is_rejected_before_the_handler()
    {
        await using var host = await PeopleApiHost.StartAsync();
        var request = ValidChange();
        request.BiologicalSex = (ContractBiologicalSex)99;

        var exception = await Assert.ThrowsAsync<RpcException>(async () =>
            await host.Client<IProfileService>().ChangeAsync(request));

        Assert.Equal(StatusCode.InvalidArgument, exception.StatusCode);
        Assert.Empty(host.Sender.ReceivedCalls());
    }

    private static ChangeProfileRequest ValidChange() => new()
    {
        PersonId = Guid.NewGuid().ToString(),
        DisplayName = "Anna",
        DateOfBirth = DateOfBirth,
        BiologicalSex = ContractBiologicalSex.Female,
    };
}
