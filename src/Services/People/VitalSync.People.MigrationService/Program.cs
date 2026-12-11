using GaWeCodes.Thessera;
using GaWeCodes.Thessera.Core.DependencyInjection;
using GaWeCodes.Thessera.Gdpr;
using GaWeCodes.Thessera.Gdpr.OpenBao;
using Microsoft.EntityFrameworkCore;
using VitalSync.People.Infrastructure;
using VitalSync.People.Infrastructure.Persistence;
using VitalSync.ServiceDefaults;

var builder = Host.CreateApplicationBuilder(args);
builder.AddServiceDefaults();

var writeConnectionString = Required(builder.Configuration, "ConnectionStrings:people-write");
var readConnectionString = Required(builder.Configuration, "ConnectionStrings:people-read");
var keyStoreConnectionString = Required(builder.Configuration, "ConnectionStrings:vitalsync-keys");
var messagingUri = new Uri(Required(builder.Configuration, "ConnectionStrings:messaging"));
var masterKey = MasterKey(builder);
var rebuildReadModels = builder.Configuration.GetValue<bool>("People:RebuildReadModels");

builder.Services.AddPeopleInfrastructure(readConnectionString);
builder.AddThessera(options => options
    .ComposePeople(new PeopleCompositionSettings(
        writeConnectionString,
        keyStoreConnectionString,
        messagingUri,
        VitalSyncMessaging.IntegrationEventExchangeName,
        masterKey,
        PseudonymSecrets.NotNeeded))
    .ProvisionInfrastructure(InfrastructureProvisioning.AtStartup)
    .RunAsMaintenanceJob());

using var host = builder.Build();

await host.EnsureDatabasesExistAsync(["people-write", "people-read", "vitalsync-keys"]).ConfigureAwait(false);
using (var scope = host.Services.CreateScope())
{
    await scope.ServiceProvider.GetRequiredService<PeopleWriteDbContext>().Database.MigrateAsync().ConfigureAwait(false);
    await scope.ServiceProvider.GetRequiredService<PeopleReadDbContext>().Database.MigrateAsync().ConfigureAwait(false);
}

await host.StartAsync().ConfigureAwait(false);
if (rebuildReadModels)
{
    await host.Services.RebuildPeopleReadModelsAsync(CancellationToken.None).ConfigureAwait(false);
}

await host.StopAsync().ConfigureAwait(false);

static Func<IServiceProvider, IMasterKey> MasterKey(HostApplicationBuilder builder)
{
    if (builder.Environment.IsDevelopment())
    {
        var developmentMasterKey = Required(builder.Configuration, "KeyStore:DevelopmentMasterKey");
        return services => new DevelopmentMasterKey(
            developmentMasterKey,
            services.GetRequiredService<IHostEnvironment>());
    }

    var openBao = new OpenBaoTransitOptions
    {
        Address = new Uri(Required(builder.Configuration, "OpenBao:Address")),
        KeyName = Required(builder.Configuration, "OpenBao:KeyName"),
        RoleId = Required(builder.Configuration, "OpenBao:RoleId"),
        SecretId = Required(builder.Configuration, "OpenBao:SecretId"),
    };
    return _ => new OpenBaoTransitMasterKey(openBao);
}

static string Required(IConfiguration configuration, string key) =>
    configuration[key] is { Length: > 0 } value
        ? value
        : throw new InvalidOperationException(
            $"The configuration value '{key}' is missing. Does the AppHost pass it to the People migration worker?");
