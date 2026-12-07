using System.Globalization;
using GaWeCodes.Thessera;
using GaWeCodes.Thessera.Core.DependencyInjection;
using VitalSync.People.Application.Persons.Commands.RemovePerson;
using VitalSync.People.Domain.Measurements;
using VitalSync.People.Domain.Persons;
using VitalSync.People.Infrastructure;
using VitalSync.People.Infrastructure.Persistence;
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
var masterKey = Required(builder.Configuration, "KeyStore:MasterKey");
var currentPseudonymSecretVersion = int.Parse(
    Required(builder.Configuration, "Pseudonyms:CurrentSecretVersion"),
    CultureInfo.InvariantCulture);
var pseudonymSecrets = builder.Configuration.GetSection("Pseudonyms:Secrets").GetChildren()
    .ToDictionary(
        secret => int.Parse(secret.Key, CultureInfo.InvariantCulture),
        secret => Required(builder.Configuration, secret.Path));

builder.Services.AddPeopleInfrastructure(readConnectionString);
builder.AddThessera(options => options
    .AddHandlersFrom(typeof(RemovePersonCommand).Assembly)
    .AddHandlersFrom(typeof(PeopleWriteDbContext).Assembly)
    .AddDomainEventsFrom(typeof(Person).Assembly)
    .UseEfCoreStateStore<PeopleWriteDbContext>(writeConnectionString)
    .UseMartenEventStore(writeConnectionString, typeof(MeasurementHistory))
    .UseWolverineMessaging(messagingUri, VitalSyncMessaging.IntegrationEventExchangeName, "people")
    .UseGdpr(
        keyStoreConnectionString,
        masterKey,
        TimeSpan.FromDays(30),
        subjectId => new RemovePersonCommand(new PersonId(Guid.Parse(subjectId, CultureInfo.InvariantCulture))))
    .UseKeyedPseudonyms(currentPseudonymSecretVersion, pseudonymSecrets)
    .ProvisionInfrastructure(InfrastructureProvisioning.Never));

builder.Services.AddProblemDetails();

var app = builder.Build();
app.UseExceptionHandler();
app.MapGet("/", () => "VitalSync People service is running.");

app.MapDefaultEndpoints();
await app.RunAsync().ConfigureAwait(false);

static string Required(IConfiguration configuration, string key) =>
    configuration[key] is { Length: > 0 } value
        ? value
        : throw new InvalidOperationException(
            $"The configuration value '{key}' is missing. Does the AppHost pass it to the People service?");
