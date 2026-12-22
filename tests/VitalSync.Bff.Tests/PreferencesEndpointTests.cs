using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GaWeCodes.Thessera.Application.Results;
using Grpc.Core;
using NSubstitute;
using ProtoBuf.Grpc;
using VitalSync.Grpc;
using VitalSync.People.Grpc.Contracts;

namespace VitalSync.Bff.Tests;

public sealed class PreferencesEndpointTests
{
    private static readonly Uri Preferences = new("/api/preferences", UriKind.Relative);
    private static readonly Uri TimeZones = new("/api/time-zones", UriKind.Relative);

    public static TheoryData<FirstDayOfWeek, string> Days => new()
    {
        { FirstDayOfWeek.Monday, "monday" },
        { FirstDayOfWeek.Tuesday, "tuesday" },
        { FirstDayOfWeek.Wednesday, "wednesday" },
        { FirstDayOfWeek.Thursday, "thursday" },
        { FirstDayOfWeek.Friday, "friday" },
        { FirstDayOfWeek.Saturday, "saturday" },
        { FirstDayOfWeek.Sunday, "sunday" },
    };

    [Theory]
    [MemberData(nameof(Days))]
    public async Task Get_returns_the_preferences(FirstDayOfWeek firstDayOfWeek, string expectedFirstDayOfWeek)
    {
        await using var host = await SignedInHostAsync();
        host.PreferencesService.PreferencesAnswers(Replies.Preferences(firstDayOfWeek));

        using var response = await host.Client.GetAsync(Preferences, TestContext.Current.CancellationToken);
        using var document = await ReadJsonAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Europe/Zurich", document.RootElement.GetProperty("timeZone").GetString());
        Assert.Equal(expectedFirstDayOfWeek, document.RootElement.GetProperty("firstDayOfWeek").GetString());
        await host.PreferencesService.Received(1).GetAsync(
            Arg.Is<GetPreferencesRequest>(request => request.PersonId == Replies.PersonId),
            Arg.Any<CallContext>());
    }

    [Theory]
    [MemberData(nameof(Days))]
    public async Task Put_sends_the_mapped_preferences(FirstDayOfWeek expectedFirstDayOfWeek, string firstDayOfWeek)
    {
        await using var host = await SignedInHostAsync();
        host.PreferencesService.SetAnswers(Replies.PreferencesSet());

        using var response = await host.Client.PutAsJsonAsync(
            Preferences,
            new { timeZone = "Asia/Tokyo", firstDayOfWeek },
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        await host.PreferencesService.Received(1).SetAsync(
            Arg.Is<SetPreferencesRequest>(request =>
                request.PersonId == Replies.PersonId
                && request.TimeZone == "Asia/Tokyo"
                && request.FirstDayOfWeek == expectedFirstDayOfWeek),
            Arg.Any<CallContext>());
    }

    [Fact]
    public async Task Put_without_values_is_rejected_with_a_code_per_field()
    {
        await using var host = await SignedInHostAsync();

        using var response = await host.Client.PutAsJsonAsync(
            Preferences,
            new { timeZone = string.Empty },
            TestContext.Current.CancellationToken);
        using var document = await ReadJsonAsync(response);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(["preferences.time-zone.required"], Codes(document, "timeZone"));
        Assert.Equal(["preferences.first-day-of-week.required"], Codes(document, "firstDayOfWeek"));
        await host.PreferencesService.DidNotReceive().SetAsync(Arg.Any<SetPreferencesRequest>(), Arg.Any<CallContext>());
    }

    [Fact]
    public async Task Put_with_an_unknown_first_day_of_the_week_is_rejected_with_a_code()
    {
        await using var host = await SignedInHostAsync();

        using var response = await host.Client.PutAsJsonAsync(
            Preferences,
            new { timeZone = "Europe/Zurich", firstDayOfWeek = 99 },
            TestContext.Current.CancellationToken);
        using var document = await ReadJsonAsync(response);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(["preferences.first-day-of-week.unknown"], Codes(document, "firstDayOfWeek"));
        await host.PreferencesService.DidNotReceive().SetAsync(Arg.Any<SetPreferencesRequest>(), Arg.Any<CallContext>());
    }

    [Fact]
    public async Task A_time_zone_people_does_not_know_arrives_with_its_code_on_the_field()
    {
        await using var host = await SignedInHostAsync();
        var rejection = FailureStatusMapping.ToRpcException(Result.Failed(
            new Failure("person.time-zone.unknown", "A time zone must be a canonical IANA time zone.", FailureCategory.Validation)
            {
                Target = "TimeZone",
            }));
        host.PreferencesService.SetAnswers(Replies.Failed<SetPreferencesReply>(rejection));

        using var response = await host.Client.PutAsJsonAsync(
            Preferences,
            new { timeZone = "US/Eastern", firstDayOfWeek = "monday" },
            TestContext.Current.CancellationToken);
        using var document = await ReadJsonAsync(response);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(["person.time-zone.unknown"], Codes(document, "timeZone"));
    }

    [Fact]
    public async Task A_removed_person_is_forgotten_and_signed_in_again()
    {
        await using var host = await SignedInHostAsync();
        host.PreferencesService.PreferencesAnswers(Replies.Failed<PreferencesReply>(StatusCode.NotFound), Replies.Preferences());

        using var removed = await host.Client.GetAsync(Preferences, TestContext.Current.CancellationToken);
        using var signedInAgain = await host.Client.GetAsync(Preferences, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, removed.StatusCode);
        Assert.Equal(HttpStatusCode.OK, signedInAgain.StatusCode);
        await host.IdentityService.Received(2).SignInAsync(Arg.Any<SignInRequest>(), Arg.Any<CallContext>());
    }

    [Fact]
    public async Task Get_time_zones_returns_every_zone_with_its_former_names()
    {
        await using var host = await SignedInHostAsync();
        host.PreferencesService.TimeZonesAnswers(_ =>
        {
            var kolkata = new TimeZoneEntry { Id = "Asia/Kolkata" };
            kolkata.Aliases.Add("Asia/Calcutta");
            var reply = new TimeZonesReply();
            reply.TimeZones.Add(kolkata);
            reply.TimeZones.Add(new TimeZoneEntry { Id = "Europe/Zurich" });
            return reply;
        });

        using var response = await host.Client.GetAsync(TimeZones, TestContext.Current.CancellationToken);
        using var document = await ReadJsonAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Collection(
            document.RootElement.EnumerateArray(),
            zone =>
            {
                Assert.Equal("Asia/Kolkata", zone.GetProperty("id").GetString());
                Assert.Equal(["Asia/Calcutta"], zone.GetProperty("aliases").EnumerateArray().Select(static alias => alias.GetString()));
            },
            zone =>
            {
                Assert.Equal("Europe/Zurich", zone.GetProperty("id").GetString());
                Assert.Empty(zone.GetProperty("aliases").EnumerateArray());
            });
    }

    private static async Task<BffHost> SignedInHostAsync()
    {
        var host = await BffHost.StartAsync();
        host.IdentityService.SignInAnswers(Replies.SignedIn(Replies.PersonId));
        return host;
    }

    private static async Task<JsonDocument> ReadJsonAsync(HttpResponseMessage response) =>
        await JsonDocument.ParseAsync(
            await response.Content.ReadAsStreamAsync(TestContext.Current.CancellationToken),
            cancellationToken: TestContext.Current.CancellationToken);

    private static string?[] Codes(JsonDocument document, string field) =>
        [.. document.RootElement.GetProperty("errors").GetProperty(field).EnumerateArray().Select(static code => code.GetString())];
}
