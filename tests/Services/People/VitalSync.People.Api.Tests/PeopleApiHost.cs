using GaWeCodes.Thessera.Application.Cqrs;
using Grpc.Net.Client;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using ProtoBuf.Grpc.Client;
using ProtoBuf.Grpc.Server;

namespace VitalSync.People.Api.Tests;

internal sealed class PeopleApiHost : IAsyncDisposable
{
    private readonly WebApplication _app;
    private readonly GrpcChannel _channel;

    private PeopleApiHost(WebApplication app, GrpcChannel channel, ISender sender)
    {
        _app = app;
        _channel = channel;
        Sender = sender;
    }

    public ISender Sender { get; }

    public static async Task<PeopleApiHost> StartAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        var sender = Substitute.For<ISender>();
        builder.Services.AddSingleton(sender);
        builder.Services.AddCodeFirstGrpc();

        var app = builder.Build();
        app.MapGrpcService<IdentityGrpcService>();
        app.MapGrpcService<ProfileGrpcService>();
        app.MapGrpcService<PreferencesGrpcService>();
        app.MapGrpcService<MeasurementsGrpcService>();
        await app.StartAsync(TestContext.Current.CancellationToken);

        var server = app.GetTestServer();
        var channel = GrpcChannel.ForAddress(
            server.BaseAddress,
            new GrpcChannelOptions { HttpHandler = server.CreateHandler() });
        return new PeopleApiHost(app, channel, sender);
    }

    public TService Client<TService>()
        where TService : class => _channel.CreateGrpcService<TService>();

    public async ValueTask DisposeAsync()
    {
        _channel.Dispose();
        await _app.DisposeAsync();
    }
}
