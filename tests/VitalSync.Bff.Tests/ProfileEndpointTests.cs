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

public sealed class ProfileEndpointTests
{
    private static readonly Uri Profile = new("/api/profile", UriKind.Relative);

    [Theory]
    [InlineData(BiologicalSex.Unspecified, null)]
    [InlineData(BiologicalSex.Female, "female")]
    [InlineData(BiologicalSex.Male, "male")]
    [InlineData(BiologicalSex.Diverse, "diverse")]
    public async Task Get_returns_the_profile(BiologicalSex biologicalSex, string? expectedBiologicalSex)
    {
        await using var host = await SignedInHostAsync();
        host.ProfileService.ProfileAnswers(Replies.Profile(biologicalSex, new DateOnly(1990, 4, 1)));

        using var response = await host.Client.GetAsync(Profile, TestContext.Current.CancellationToken);
        using var document = await ReadJsonAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("John Doe", document.RootElement.GetProperty("displayName").GetString());
        Assert.Equal("1990-04-01", document.RootElement.GetProperty("dateOfBirth").GetString());
        Assert.Equal(expectedBiologicalSex, document.RootElement.GetProperty("biologicalSex").GetString());
    }

    [Fact]
    public async Task Put_sends_the_mapped_change()
    {
        await using var host = await SignedInHostAsync();
        host.ProfileService.ChangeAnswers(Replies.Changed());

        using var response = await host.Client.PutAsJsonAsync(
            Profile,
            new { displayName = "Jane Doe", dateOfBirth = "1985-12-24", biologicalSex = "diverse" },
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        await host.ProfileService.Received(1).ChangeAsync(
            Arg.Is<ChangeProfileRequest>(request =>
                request.PersonId == Replies.PersonId
                && request.DisplayName == "Jane Doe"
                && request.DateOfBirth == new DateOnly(1985, 12, 24)
                && request.BiologicalSex == BiologicalSex.Diverse),
            Arg.Any<CallContext>());
    }

    [Fact]
    public async Task Put_without_an_answer_sends_the_biological_sex_unspecified()
    {
        await using var host = await SignedInHostAsync();
        host.ProfileService.ChangeAnswers(Replies.Changed());

        using var response = await host.Client.PutAsJsonAsync(
            Profile,
            new { displayName = "Jane Doe", dateOfBirth = (string?)null, biologicalSex = (string?)null },
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        await host.ProfileService.Received(1).ChangeAsync(
            Arg.Is<ChangeProfileRequest>(request =>
                request.DateOfBirth == null
                && request.BiologicalSex == BiologicalSex.Unspecified),
            Arg.Any<CallContext>());
    }

    [Fact]
    public async Task Put_without_a_display_name_is_rejected_with_a_code()
    {
        await using var host = await SignedInHostAsync();

        using var response = await host.Client.PutAsJsonAsync(
            Profile,
            new { dateOfBirth = "1985-12-24" },
            TestContext.Current.CancellationToken);
        using var document = await ReadJsonAsync(response);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(["profile.display-name.required"], Codes(document, "displayName"));
        await host.ProfileService.DidNotReceive().ChangeAsync(Arg.Any<ChangeProfileRequest>(), Arg.Any<CallContext>());
    }

    [Fact]
    public async Task Put_with_an_unknown_biological_sex_is_rejected_with_a_code()
    {
        await using var host = await SignedInHostAsync();

        using var response = await host.Client.PutAsJsonAsync(
            Profile,
            new { displayName = "Jane Doe", biologicalSex = 99 },
            TestContext.Current.CancellationToken);
        using var document = await ReadJsonAsync(response);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(["profile.biological-sex.unknown"], Codes(document, "biologicalSex"));
        await host.ProfileService.DidNotReceive().ChangeAsync(Arg.Any<ChangeProfileRequest>(), Arg.Any<CallContext>());
    }

    [Fact]
    public async Task Validation_failures_of_people_arrive_with_their_codes_per_field()
    {
        await using var host = await SignedInHostAsync();
        var rejection = FailureStatusMapping.ToRpcException(Result.Failed(
        [
            new Failure("person.display_name.length", "The display name needs 1 to 100 characters.", FailureCategory.Validation)
            {
                Target = "DisplayName",
            },
            new Failure("person.date_of_birth.past", "The date of birth must lie before today.", FailureCategory.Validation)
            {
                Target = "DateOfBirth",
            },
        ]));
        host.ProfileService.ChangeAnswers(Replies.Failed<ChangeProfileReply>(rejection));

        using var response = await host.Client.PutAsJsonAsync(
            Profile,
            new { displayName = "Jane Doe", dateOfBirth = "2999-01-01" },
            TestContext.Current.CancellationToken);
        using var document = await ReadJsonAsync(response);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(["person.display_name.length"], Codes(document, "displayName"));
        Assert.Equal(["person.date_of_birth.past"], Codes(document, "dateOfBirth"));
    }

    [Theory]
    [InlineData(StatusCode.PermissionDenied, HttpStatusCode.Forbidden)]
    [InlineData(StatusCode.NotFound, HttpStatusCode.NotFound)]
    [InlineData(StatusCode.Aborted, HttpStatusCode.Conflict)]
    [InlineData(StatusCode.FailedPrecondition, HttpStatusCode.UnprocessableEntity)]
    [InlineData(StatusCode.Unavailable, HttpStatusCode.InternalServerError)]
    public async Task A_failure_is_answered_as_problem_with_its_status(StatusCode statusCode, HttpStatusCode expected)
    {
        await using var host = await SignedInHostAsync();
        host.ProfileService.ProfileAnswers(Replies.Failed<ProfileReply>(statusCode));

        using var response = await host.Client.GetAsync(Profile, TestContext.Current.CancellationToken);

        Assert.Equal(expected, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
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
