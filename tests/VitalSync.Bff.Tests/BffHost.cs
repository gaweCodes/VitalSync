using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using VitalSync.Bff.Preferences;
using VitalSync.Bff.Profile;
using VitalSync.People.Grpc.Contracts;

namespace VitalSync.Bff.Tests;

internal sealed class BffHost : IAsyncDisposable
{
    private readonly WebApplication _app;

    private BffHost(
        WebApplication app,
        IIdentityService identityService,
        IProfileService profileService,
        IPreferencesService preferencesService)
    {
        _app = app;
        Client = app.GetTestClient();
        IdentityService = identityService;
        ProfileService = profileService;
        PreferencesService = preferencesService;
    }

    public HttpClient Client { get; }

    public IIdentityService IdentityService { get; }

    public IProfileService ProfileService { get; }

    public IPreferencesService PreferencesService { get; }

    public static async Task<BffHost> StartAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        var identityService = Substitute.For<IIdentityService>();
        var profileService = Substitute.For<IProfileService>();
        var preferencesService = Substitute.For<IPreferencesService>();
        builder.Services.AddBackendForFrontend();
        builder.Services.AddSingleton(identityService);
        builder.Services.AddSingleton(profileService);
        builder.Services.AddSingleton(preferencesService);
        builder.Services.AddHealthChecks();

        var app = builder.Build();
        app.UseBackendForFrontend();
        app.MapHealthChecks("/health");
        app.MapProfileEndpoints();
        app.MapPreferencesEndpoints();
        await app.StartAsync(TestContext.Current.CancellationToken);

        return new BffHost(app, identityService, profileService, preferencesService);
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await _app.DisposeAsync();
    }
}
