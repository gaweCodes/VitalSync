using System.Globalization;
using GaWeCodes.Thessera;
using GaWeCodes.Thessera.Core.DependencyInjection;
using GaWeCodes.Thessera.Gdpr;
using GaWeCodes.Thessera.Gdpr.OpenBao;
using ProtoBuf.Grpc.Server;
using VitalSync.People.Api;
using VitalSync.People.Infrastructure;
using VitalSync.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.AddNpgSqlReadinessCheck(connectionName: "people-write", name: "people-write");
builder.AddNpgSqlReadinessCheck(connectionName: "people-read", name: "people-read");
builder.AddNpgSqlReadinessCheck(connectionName: "vitalsync-keys", name: "vitalsync-keys");
builder.AddRabbitMqReadinessCheck();

var writeConnectionString = Required(builder.Configuration, "ConnectionStrings:people-write");
var readConnectionString = Required(builder.Configuration, "ConnectionStrings:people-read");
var keyStoreConnectionString = Required(builder.Configuration, "ConnectionStrings:vitalsync-keys");
var messagingUri = new Uri(Required(builder.Configuration, "ConnectionStrings:messaging"));
var masterKey = MasterKey(builder);
var currentPseudonymSecretVersion = int.Parse(
    Required(builder.Configuration, "Pseudonyms:CurrentSecretVersion"),
    CultureInfo.InvariantCulture);
var pseudonymSecrets = builder.Configuration.GetSection("Pseudonyms:Secrets").GetChildren()
    .ToDictionary(
        secret => int.Parse(secret.Key, CultureInfo.InvariantCulture),
        secret => Required(builder.Configuration, secret.Path));

builder.Services.AddPeopleInfrastructure(readConnectionString);
builder.Services.AddPeopleBackgroundWork();
builder.AddThessera(options => options
    .ComposePeople(new PeopleCompositionSettings(
        writeConnectionString,
        keyStoreConnectionString,
        messagingUri,
        VitalSyncMessaging.IntegrationEventExchangeName,
        masterKey,
        new PseudonymSecrets(currentPseudonymSecretVersion, pseudonymSecrets)))
    .ProvisionInfrastructure(InfrastructureProvisioning.Never));

builder.Services.AddProblemDetails();
builder.Services.AddCodeFirstGrpc();

var app = builder.Build();
app.UseExceptionHandler();
app.MapGrpcService<IdentityGrpcService>();
app.MapGrpcService<ProfileGrpcService>();
app.MapGrpcService<PreferencesGrpcService>();
app.MapGrpcService<MeasurementsGrpcService>();

app.MapDefaultEndpoints();
await app.RunAsync().ConfigureAwait(false);

static Func<IServiceProvider, IMasterKey> MasterKey(WebApplicationBuilder builder)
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
            $"The configuration value '{key}' is missing. Does the AppHost pass it to the People service?");
