using GaWeCodes.Thessera.Application.Results;
using Grpc.Core;
using NSubstitute;
using VitalSync.Grpc;
using VitalSync.People.Application.Persons.Commands.SetPreferences;
using VitalSync.People.Application.Persons.Queries.GetPreferences;
using VitalSync.People.Application.Persons.Queries.GetTimeZones;
using VitalSync.People.Domain.Persons;
using VitalSync.People.Grpc.Contracts;
using ContractFirstDayOfWeek = VitalSync.People.Grpc.Contracts.FirstDayOfWeek;

namespace VitalSync.People.Api.Tests;

public sealed class PreferencesGrpcServiceTests
{
    public static TheoryData<ContractFirstDayOfWeek, DayOfWeek> Days => new()
    {
        { ContractFirstDayOfWeek.Monday, DayOfWeek.Monday },
        { ContractFirstDayOfWeek.Tuesday, DayOfWeek.Tuesday },
        { ContractFirstDayOfWeek.Wednesday, DayOfWeek.Wednesday },
        { ContractFirstDayOfWeek.Thursday, DayOfWeek.Thursday },
        { ContractFirstDayOfWeek.Friday, DayOfWeek.Friday },
        { ContractFirstDayOfWeek.Saturday, DayOfWeek.Saturday },
        { ContractFirstDayOfWeek.Sunday, DayOfWeek.Sunday },
    };

    [Theory]
    [MemberData(nameof(Days))]
    public async Task Get_reaches_the_handler_and_returns_the_preferences(ContractFirstDayOfWeek contractDay, DayOfWeek domainDay)
    {
        await using var host = await PeopleApiHost.StartAsync();
        var personId = PersonId.New();
        host.Sender
            .SendAsync(new GetPreferencesQuery(personId), Arg.Any<CancellationToken>())
            .Returns(Result.Success(new PreferencesView("America/New_York", domainDay)));

        var reply = await host.Client<IPreferencesService>().GetAsync(
            new GetPreferencesRequest { PersonId = personId.Value.ToString() });

        Assert.Equal("America/New_York", reply.TimeZone);
        Assert.Equal(contractDay, reply.FirstDayOfWeek);
    }

    [Theory]
    [MemberData(nameof(Days))]
    public async Task Set_reaches_the_handler_with_the_mapped_command(ContractFirstDayOfWeek contractDay, DayOfWeek domainDay)
    {
        await using var host = await PeopleApiHost.StartAsync();
        var personId = PersonId.New();
        host.Sender
            .SendAsync(Arg.Any<SetPreferencesCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        await host.Client<IPreferencesService>().SetAsync(new SetPreferencesRequest
        {
            PersonId = personId.Value.ToString(),
            TimeZone = "Asia/Tokyo",
            FirstDayOfWeek = contractDay,
        });

        await host.Sender.Received(1).SendAsync(
            new SetPreferencesCommand(personId, "Asia/Tokyo", domainDay),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Get_time_zones_returns_every_zone_with_its_former_names()
    {
        await using var host = await PeopleApiHost.StartAsync();
        host.Sender
            .SendAsync(Arg.Any<GetTimeZonesQuery>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success<IReadOnlyList<TimeZoneView>>(
            [
                new TimeZoneView("Asia/Kolkata", ["Asia/Calcutta"]),
                new TimeZoneView("Europe/Zurich", []),
            ]));

        var reply = await host.Client<IPreferencesService>().GetTimeZonesAsync(new GetTimeZonesRequest());

        Assert.Collection(
            reply.TimeZones,
            zone =>
            {
                Assert.Equal("Asia/Kolkata", zone.Id);
                Assert.Equal(["Asia/Calcutta"], zone.Aliases);
            },
            zone =>
            {
                Assert.Equal("Europe/Zurich", zone.Id);
                Assert.Empty(zone.Aliases);
            });
    }

    [Fact]
    public async Task An_unknown_time_zone_arrives_as_a_validation_failure_on_its_field()
    {
        await using var host = await PeopleApiHost.StartAsync();
        host.Sender
            .SendAsync(Arg.Any<SetPreferencesCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failed(
                new Failure("person.time-zone.unknown", "A time zone must be a canonical IANA time zone.", FailureCategory.Validation)
                {
                    Target = "timeZone",
                }));

        var exception = await Assert.ThrowsAsync<RpcException>(async () =>
            await host.Client<IPreferencesService>().SetAsync(ValidSet()));

        Assert.Equal(StatusCode.InvalidArgument, exception.StatusCode);
        Assert.Equal(
            [new RpcFailure("person.time-zone.unknown", "A time zone must be a canonical IANA time zone.", "timeZone")],
            FailureStatusMapping.ToFailures(exception));
    }

    [Fact]
    public async Task A_failure_of_the_query_arrives_with_its_status_code_and_details()
    {
        await using var host = await PeopleApiHost.StartAsync();
        host.Sender
            .SendAsync(Arg.Any<GetPreferencesQuery>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failed<PreferencesView>(Failure.NotFound("person.not_found", "The person does not exist.")));

        var exception = await Assert.ThrowsAsync<RpcException>(async () =>
            await host.Client<IPreferencesService>().GetAsync(new GetPreferencesRequest { PersonId = Guid.NewGuid().ToString() }));

        Assert.Equal(StatusCode.NotFound, exception.StatusCode);
        Assert.Equal(
            [new RpcFailure("person.not_found", "The person does not exist.", null)],
            FailureStatusMapping.ToFailures(exception));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-a-person")]
    public async Task An_invalid_person_id_is_rejected_before_the_handler(string personId)
    {
        await using var host = await PeopleApiHost.StartAsync();
        var set = ValidSet();
        set.PersonId = personId;

        var getException = await Assert.ThrowsAsync<RpcException>(async () =>
            await host.Client<IPreferencesService>().GetAsync(new GetPreferencesRequest { PersonId = personId }));
        var setException = await Assert.ThrowsAsync<RpcException>(async () =>
            await host.Client<IPreferencesService>().SetAsync(set));

        Assert.Equal(StatusCode.InvalidArgument, getException.StatusCode);
        Assert.Equal(StatusCode.InvalidArgument, setException.StatusCode);
        Assert.Empty(host.Sender.ReceivedCalls());
    }

    [Theory]
    [InlineData(ContractFirstDayOfWeek.Unspecified)]
    [InlineData((ContractFirstDayOfWeek)99)]
    public async Task A_missing_or_unknown_first_day_of_the_week_is_rejected_before_the_handler(ContractFirstDayOfWeek day)
    {
        await using var host = await PeopleApiHost.StartAsync();
        var request = ValidSet();
        request.FirstDayOfWeek = day;

        var exception = await Assert.ThrowsAsync<RpcException>(async () =>
            await host.Client<IPreferencesService>().SetAsync(request));

        Assert.Equal(StatusCode.InvalidArgument, exception.StatusCode);
        Assert.Empty(host.Sender.ReceivedCalls());
    }

    private static SetPreferencesRequest ValidSet() => new()
    {
        PersonId = Guid.NewGuid().ToString(),
        TimeZone = "Europe/Zurich",
        FirstDayOfWeek = ContractFirstDayOfWeek.Monday,
    };
}
