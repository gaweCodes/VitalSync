using System.Globalization;
using Aspire.Hosting.Docker.Resources.ComposeNodes;
using Aspire.Hosting.Docker.Resources.ServiceNodes;
using Aspire.Hosting.Dotnet;

var builder = DistributedApplication.CreateBuilder(args);

var isPublishMode = builder.ExecutionContext.IsPublishMode;

builder.AddDockerComposeEnvironment("vitalsync")
    .WithDashboard(dashboard => dashboard
        .WithImageRegistry("mcr.microsoft.com")
        .WithImage("aspire/dashboard", "17.0.1")
        .WithHostPort(18888)
        .WithEnvironment("ASPNETCORE_FORWARDEDHEADERS_ENABLED", "true"))
    .ConfigureComposeFile(file =>
    {
        BindToLoopback(file.Services["vitalsync-dashboard"], "18888:18888");
        file.AddVolume(new Volume { Name = WebKeysVolume });
        file.AddNetwork(new Network
        {
            Name = OpenBaoNetwork,
            Driver = "bridge",
            Internal = true,
            Ipam = new Ipam { Config = [new Dictionary<string, string> { ["subnet"] = OpenBaoSubnet }] },
        });

        foreach (var volume in file.Volumes.Values)
        {
            volume.External = true;
            volume.Driver = null;
        }

        foreach (var service in file.Services.Values.Where(service => service.DependsOn.ContainsKey(MessagingService)))
        {
            service.DependsOn[MessagingService] = new ServiceDependency { Condition = "service_healthy" };
        }
    });

var hostedMessagingPassword = isPublishMode ? builder.AddParameter("hosted-messaging-password", secret: true) : null;
var hostedPostgresPassword = isPublishMode ? builder.AddParameter("hosted-postgres-password", secret: true) : null;

var messaging = builder.AddRabbitMQ(MessagingService, password: hostedMessagingPassword)
    .WithImageTag("4.3")
    .WithManagementPlugin()
    .WithDataVolume(isPublishMode ? "vitalsync-messaging-data" : null)
    .PublishAsDockerComposeService((_, service) =>
    {
        service.Restart = "unless-stopped";
        BindToLoopback(service, "15672:15672");
        service.Healthcheck = new Healthcheck
        {
            Test = ["CMD", "rabbitmq-diagnostics", "-q", "check_port_connectivity"],
            Interval = "10s",
            Timeout = "10s",
            Retries = 3,
            StartPeriod = "30s",
        };
    });

var postgres = builder.AddPostgres("postgres", password: hostedPostgresPassword)
    .WithImageTag("18.3")
    .WithDataVolume(isPublishMode ? "vitalsync-postgres-data" : null)
    .PublishAsDockerComposeService((_, service) => service.Restart = "unless-stopped");

if (!isPublishMode)
{
    postgres.WithPgAdmin(pgAdmin => pgAdmin.WithImageTag("9.15.0"));
}

var keyStore = postgres.AddDatabase("vitalsync-keys", "vitalsync-keys");

var peoplePseudonymSecretVersion = builder.AddParameter("people-pseudonym-secret-version", secret: true);
var peoplePseudonymSecret1 = builder.AddParameter("people-pseudonym-secret-1", secret: true);

var peopleWrite = postgres.AddDatabase("people-write", "people-write");
var peopleRead = postgres.AddDatabase("people-read", "people-read");

var nutritionWrite = postgres.AddDatabase("nutrition-write", "nutrition-write");
var nutritionRead = postgres.AddDatabase("nutrition-read", "nutrition-read");

var fitnessWrite = postgres.AddDatabase("fitness-write", "fitness-write");
var fitnessRead = postgres.AddDatabase("fitness-read", "fitness-read");

var healthAnalyticsWrite = postgres.AddDatabase("health-analytics-write", "health-analytics-write");
var healthAnalyticsRead = postgres.AddDatabase("health-analytics-read", "health-analytics-read");

var peopleMigrationService = builder.AddDotnetProject("people-migration-service", "../../Services/People/VitalSync.People.MigrationService/VitalSync.People.MigrationService.csproj")
    .WithReference(peopleWrite)
    .WaitFor(peopleWrite)
    .WithReference(peopleRead)
    .WaitFor(peopleRead)
    .WithReference(keyStore)
    .WaitFor(keyStore)
    .WithReference(messaging)
    .WaitFor(messaging);

var nutritionMigrationService = builder.AddDotnetProject("nutrition-migration-service", "../../Services/Nutrition/VitalSync.Nutrition.MigrationService/VitalSync.Nutrition.MigrationService.csproj")
    .WithReference(nutritionWrite)
    .WaitFor(nutritionWrite)
    .WithReference(nutritionRead)
    .WaitFor(nutritionRead);

var fitnessMigrationService = builder.AddDotnetProject("fitness-migration-service", "../../Services/Fitness/VitalSync.Fitness.MigrationService/VitalSync.Fitness.MigrationService.csproj")
    .WithReference(fitnessWrite)
    .WaitFor(fitnessWrite)
    .WithReference(fitnessRead)
    .WaitFor(fitnessRead);

var healthAnalyticsMigrationService = builder.AddDotnetProject("health-analytics-migration-service", "../../Services/HealthAnalytics/VitalSync.HealthAnalytics.MigrationService/VitalSync.HealthAnalytics.MigrationService.csproj")
    .WithReference(healthAnalyticsWrite)
    .WaitFor(healthAnalyticsWrite)
    .WithReference(healthAnalyticsRead)
    .WaitFor(healthAnalyticsRead);

var peopleService = AsGrpcService(AsHostedService(builder.AddDotnetProject("people-service", "../../Services/People/VitalSync.People.Api/VitalSync.People.Api.csproj")))
    .WithReference(peopleRead)
    .WaitFor(peopleRead)
    .WithReference(peopleWrite)
    .WaitFor(peopleWrite)
    .WithReference(keyStore)
    .WaitFor(keyStore)
    .WithEnvironment("Pseudonyms__CurrentSecretVersion", peoplePseudonymSecretVersion)
    .WithEnvironment("Pseudonyms__Secrets__1", peoplePseudonymSecret1)
    .WithReference(messaging)
    .WaitFor(messaging)
    .WaitForCompletion(peopleMigrationService)
    .WithHttpHealthCheck("/health");

var nutritionService = AsHostedService(builder.AddDotnetProject("nutrition-service", "../../Services/Nutrition/VitalSync.Nutrition.Api/VitalSync.Nutrition.Api.csproj"))
    .WithReference(nutritionRead)
    .WaitFor(nutritionRead)
    .WithReference(nutritionWrite)
    .WaitFor(nutritionWrite)
    .WithReference(messaging)
    .WaitFor(messaging)
    .WaitForCompletion(nutritionMigrationService)
    .WithHttpHealthCheck("/health");

var fitnessService = AsHostedService(builder.AddDotnetProject("fitness-service", "../../Services/Fitness/VitalSync.Fitness.Api/VitalSync.Fitness.Api.csproj"))
    .WithReference(fitnessRead)
    .WaitFor(fitnessRead)
    .WithReference(fitnessWrite)
    .WaitFor(fitnessWrite)
    .WithReference(messaging)
    .WaitFor(messaging)
    .WaitForCompletion(fitnessMigrationService)
    .WithHttpHealthCheck("/health");

var healthAnalyticsService = AsHostedService(builder.AddDotnetProject("health-analytics-service", "../../Services/HealthAnalytics/VitalSync.HealthAnalytics.Api/VitalSync.HealthAnalytics.Api.csproj"))
    .WithReference(healthAnalyticsRead)
    .WaitFor(healthAnalyticsRead)
    .WithReference(healthAnalyticsWrite)
    .WaitFor(healthAnalyticsWrite)
    .WithReference(messaging)
    .WaitFor(messaging)
    .WaitForCompletion(healthAnalyticsMigrationService)
    .WithHttpHealthCheck("/health");

var backendForFrontend = AsHostedService(builder.AddDotnetProject("backend-for-frontend", "../../Bff/VitalSync.Bff/VitalSync.Bff.csproj"))
    .WithReference(peopleService)
    .WaitFor(peopleService)
    .WithReference(nutritionService)
    .WaitFor(nutritionService)
    .WithReference(fitnessService)
    .WaitFor(fitnessService)
    .WithReference(healthAnalyticsService)
    .WaitFor(healthAnalyticsService)
    .WithHttpHealthCheck("/health");

var webFrontend = AsHostedService(builder.AddDotnetProject("web-frontend", "../../Frontend/VitalSync.Web/VitalSync.Web.csproj"))
    .WithExternalHttpEndpoints()
    .WithHttpHealthCheck("/health")
    .WithReference(backendForFrontend)
    .WaitFor(backendForFrontend);

if (isPublishMode)
{
    webFrontend.PublishAsDockerComposeService((_, service) =>
    {
        BindToLoopback(service, $"{ApplicationPort}:{ApplicationPort}");
        service.AddVolume(new Volume { Name = WebKeysVolume, Type = "volume", Source = WebKeysVolume, Target = "/home/app" });
    });

    var pgAdminEmail = builder.AddParameter("pgadmin-email");
    var pgAdminPassword = builder.AddParameter("pgadmin-password", secret: true);

    builder.AddContainer("pgadmin", "dpage/pgadmin4", "9.15.0")
        .WithImageRegistry("docker.io")
        .WithEnvironment("PGADMIN_DEFAULT_EMAIL", pgAdminEmail)
        .WithEnvironment("PGADMIN_DEFAULT_PASSWORD", pgAdminPassword)
        .WithHttpEndpoint(targetPort: 80)
        .WithVolume(PgAdminVolume, "/var/lib/pgadmin")
        .WaitFor(postgres)
        .PublishAsDockerComposeService((_, service) =>
        {
            service.Restart = "unless-stopped";
            BindToLoopback(service, "5050:80");
        });

    var openBao = builder.AddContainer("openbao", "openbao/openbao", "2.7.3")
        .WithImageRegistry("docker.io")
        .WithArgs("server")
        .WithEnvironment("BAO_LOCAL_CONFIG", OpenBaoConfiguration)
        .WithEnvironment("BAO_ADDR", "https://127.0.0.1:8200")
        .WithEnvironment("BAO_CACERT", $"{OpenBaoCaDirectory}/ca.crt")
        .WithVolume(OpenBaoDataVolume, "/openbao/file")
        .WithVolume(OpenBaoAuditVolume, "/openbao/logs")
        .WithVolume(OpenBaoSealVolume, "/openbao/seal", isReadOnly: true)
        .WithVolume(OpenBaoTlsVolume, "/openbao/tls", isReadOnly: true)
        .WithVolume(OpenBaoCaVolume, OpenBaoCaDirectory, isReadOnly: true)
        .PublishAsDockerComposeService((_, service) =>
        {
            service.Restart = "unless-stopped";
            service.Networks = [OpenBaoNetwork];
            service.Healthcheck = new Healthcheck
            {
                Test = ["CMD", "bao", "status"],
                Interval = "10s",
                Timeout = "5s",
                Retries = 3,
                StartPeriod = "30s",
            };
            service.Logging = new Logging
            {
                Driver = "json-file",
                Options = new Dictionary<string, string> { ["max-size"] = "10m", ["max-file"] = "5" },
            };
        });

    UseOpenBao(peopleService, openBao);
    UseOpenBao(peopleMigrationService, openBao);
}
else
{
    var developmentMasterKey = builder.AddParameter("vitalsync-keys-master-key", secret: true);
    peopleService.WithEnvironment("KeyStore__DevelopmentMasterKey", developmentMasterKey);
    peopleMigrationService.WithEnvironment("KeyStore__DevelopmentMasterKey", developmentMasterKey);
}

await builder.Build().RunAsync().ConfigureAwait(false);

void UseOpenBao(IResourceBuilder<DotnetProjectResource> project, IResourceBuilder<ContainerResource> openBao)
{
    var role = project.Resource.Name;
    project
        .WithEnvironment("OpenBao__Address", "https://openbao:8200")
        .WithEnvironment("OpenBao__KeyName", "vitalsync-people")
        .WithEnvironment("OpenBao__RoleId", builder.AddParameter($"{role}-openbao-role-id", secret: true))
        .WithEnvironment("OpenBao__SecretId", builder.AddParameter($"{role}-openbao-secret-id", secret: true))
        .WithEnvironment("SSL_CERT_FILE", $"{OpenBaoCaDirectory}/ca.crt")
        .WaitFor(openBao)
        .PublishAsDockerComposeService((_, service) =>
        {
            service.AddVolume(new Volume { Name = OpenBaoCaVolume, Type = "volume", Source = OpenBaoCaVolume, Target = OpenBaoCaDirectory, ReadOnly = true });
            service.Networks.Add(OpenBaoNetwork);
            service.DependsOn["openbao"] = new ServiceDependency { Condition = "service_healthy" };
        });
}

IResourceBuilder<DotnetProjectResource> AsHostedService(IResourceBuilder<DotnetProjectResource> project)
{
    if (!isPublishMode)
    {
        return project;
    }

    foreach (var https in project.Resource.Annotations.OfType<EndpointAnnotation>().Where(e => e.UriScheme == "https").ToList())
    {
        project.Resource.Annotations.Remove(https);
    }

    return project
        .WithEndpoint("http", endpoint =>
        {
            endpoint.Port = ApplicationPort;
            endpoint.TargetPort = ApplicationPort;
        })
        .WithHttpEndpoint(name: "management", targetPort: ManagementPort)
        .WithEnvironment("ManagementPort", ManagementPort.ToString(CultureInfo.InvariantCulture))
        .WithEnvironment("ServiceDiscovery__AllowPlainHttp", "true")
        .PublishAsDockerComposeService((_, service) => service.Restart = "unless-stopped");
}

IResourceBuilder<DotnetProjectResource> AsGrpcService(IResourceBuilder<DotnetProjectResource> project) =>
    !isPublishMode
        ? project
        : project
            .WithEnvironment("Kestrel__Endpoints__Application__Url", $"http://*:{ApplicationPort.ToString(CultureInfo.InvariantCulture)}")
            .WithEnvironment("Kestrel__Endpoints__Application__Protocols", "Http2")
            .WithEnvironment("Kestrel__Endpoints__Management__Url", $"http://*:{ManagementPort.ToString(CultureInfo.InvariantCulture)}")
            .WithEnvironment("Kestrel__Endpoints__Management__Protocols", "Http1")
            .WithEnvironment(context => context.EnvironmentVariables["HTTP_PORTS"] = string.Empty);

static void BindToLoopback(Service service, string mapping) => service.Ports = [$"127.0.0.1:{mapping}"];

internal static partial class Program
{
    private const int ApplicationPort = 8080;
    private const int ManagementPort = 8081;
    private const string MessagingService = "messaging";
    private const string WebKeysVolume = "vitalsync-web-keys";
    private const string PgAdminVolume = "vitalsync-pgadmin-data";
    private const string OpenBaoDataVolume = "vitalsync-openbao-data";
    private const string OpenBaoAuditVolume = "vitalsync-openbao-audit";
    private const string OpenBaoSealVolume = "vitalsync-openbao-seal";
    private const string OpenBaoTlsVolume = "vitalsync-openbao-tls";
    private const string OpenBaoCaVolume = "vitalsync-openbao-ca";
    private const string OpenBaoCaDirectory = "/etc/ssl/vitalsync-openbao";
    private const string OpenBaoNetwork = "vitalsync-openbao";
    private const string OpenBaoSubnet = "10.48.0.0/28";

    private const string OpenBaoConfiguration = """
        {
          "api_addr": "https://openbao:8200",
          "cluster_addr": "https://openbao:8201",
          "storage": {
            "raft": {
              "path": "/openbao/file",
              "node_id": "openbao"
            }
          },
          "listener": [
            {
              "tcp": {
                "address": "0.0.0.0:8200",
                "tls_cert_file": "/openbao/tls/openbao.crt",
                "tls_key_file": "/openbao/tls/openbao.key",
                "tls_min_version": "tls13",
                "tls_auto_reload": true
              }
            }
          ],
          "seal": {
            "static": {
              "current_key_id": "seal-1",
              "current_key": "file:///openbao/seal/seal-1.key"
            }
          },
          "audit": [
            {
              "file": {
                "audit-file": {
                  "description": "Every request and response, written to the audit volume and rotated daily.",
                  "options": {
                    "file_path": "/openbao/logs/audit.log",
                    "elide_list_responses": "true",
                    "hmac_accessor": "false"
                  }
                }
              }
            },
            {
              "file": {
                "audit-stdout": {
                  "description": "Every request and response, written to the container log.",
                  "options": {
                    "file_path": "stdout",
                    "elide_list_responses": "true",
                    "hmac_accessor": "false"
                  }
                }
              }
            }
          ]
        }
        """;
}
