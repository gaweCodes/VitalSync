using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ProtoBuf.Grpc;
using ProtoBuf.Grpc.Server;
using VitalSync.Bff.Profile;
using VitalSync.People.Grpc.Contracts;
using VitalSync.ServiceDefaults;

namespace VitalSync.Bff.Tests;

public sealed class HostedPeopleServiceTests
{
    private static readonly Uri Profile = new("/api/profile", UriKind.Relative);

    [Fact]
    public async Task The_BFF_reads_and_changes_a_profile_on_a_service_that_accepts_only_HTTP2_without_TLS()
    {
        var people = new FakePeople();
        await using var peopleService = await StartPeopleAsync(people);
        await using var bff = await StartBffAsync(AddressOf(peopleService));
        using var client = bff.GetTestClient();

        using var change = await client.PutAsJsonAsync(
            Profile,
            new { displayName = "Jane Doe", dateOfBirth = "1985-12-24", biologicalSex = "female" },
            TestContext.Current.CancellationToken);
        using var reading = await client.GetAsync(Profile, TestContext.Current.CancellationToken);
        using var document = JsonDocument.Parse(await reading.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

        Assert.Equal(HttpStatusCode.NoContent, change.StatusCode);
        Assert.Equal(HttpStatusCode.OK, reading.StatusCode);
        Assert.Equal("Jane Doe", document.RootElement.GetProperty("displayName").GetString());
        Assert.Equal("1985-12-24", document.RootElement.GetProperty("dateOfBirth").GetString());
        Assert.Equal("female", document.RootElement.GetProperty("biologicalSex").GetString());
        Assert.Equal(Replies.PersonId, people.ChangedPersonId);
    }

    [Fact]
    public async Task The_service_in_the_test_refuses_HTTP1()
    {
        await using var peopleService = await StartPeopleAsync(new FakePeople());
        using var client = new HttpClient();

        using var response = await client.GetAsync(AddressOf(peopleService), TestContext.Current.CancellationToken);

        Assert.Equal(HttpVersion.Version11, response.Version);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static async Task<WebApplication> StartPeopleAsync(FakePeople people)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(kestrel =>
            kestrel.Listen(IPAddress.Loopback, 0, listen => listen.Protocols = HttpProtocols.Http2));
        builder.Services.AddCodeFirstGrpc();
        builder.Services.AddSingleton(people);

        var app = builder.Build();
        app.MapGrpcService<FakePeople>();
        await app.StartAsync(TestContext.Current.CancellationToken);

        return app;
    }

    private static async Task<WebApplication> StartBffAsync(Uri peopleService)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Configuration["services:people-service:http:0"] = peopleService.ToString();
        builder.Configuration[AspireExtensions.AllowPlainHttpKey] = "true";
        builder.AddServiceDefaults();
        builder.Logging.ClearProviders();
        builder.Services.AddBackendForFrontend();

        var app = builder.Build();
        app.UseBackendForFrontend();
        app.MapProfileEndpoints();
        await app.StartAsync(TestContext.Current.CancellationToken);

        return app;
    }

    private static Uri AddressOf(WebApplication app) => new(app.Urls.Single());

    private sealed class FakePeople : IIdentityService, IProfileService
    {
        private ProfileReply _profile = new() { DisplayName = "John Doe" };

        public string? ChangedPersonId { get; private set; }

        public ValueTask<SignInReply> SignInAsync(SignInRequest request, CallContext context = default) =>
            ValueTask.FromResult(new SignInReply { PersonId = Replies.PersonId });

        public ValueTask<ProfileReply> GetAsync(GetProfileRequest request, CallContext context = default) =>
            ValueTask.FromResult(_profile);

        public ValueTask<ChangeProfileReply> ChangeAsync(ChangeProfileRequest request, CallContext context = default)
        {
            ChangedPersonId = request.PersonId;
            _profile = new ProfileReply
            {
                DisplayName = request.DisplayName,
                DateOfBirth = request.DateOfBirth,
                BiologicalSex = request.BiologicalSex,
            };

            return ValueTask.FromResult(new ChangeProfileReply());
        }
    }
}
