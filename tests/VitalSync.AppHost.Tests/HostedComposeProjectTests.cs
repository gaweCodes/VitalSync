using System.Text.Json;
using System.Text.RegularExpressions;
using static VitalSync.AppHost.Tests.ComposeNode;

namespace VitalSync.AppHost.Tests;

public class HostedComposeProjectTests(PublishedComposeProject compose) : IClassFixture<PublishedComposeProject>
{
    private static readonly string[] HostedProjects =
        ["people-service", "nutrition-service", "fitness-service", "health-analytics-service", "backend-for-frontend", "web-frontend"];

    private static readonly string[] MigrationWorkers =
        ["people-migration-service", "nutrition-migration-service", "fitness-migration-service", "health-analytics-migration-service"];

    private static readonly string[] GrpcServices = ["people-service"];

    public static TheoryData<string> LongRunningServices =>
        [.. HostedProjects, "messaging", "postgres", "pgadmin", "openbao"];

    public static TheoryData<string> HostedProjectNames => [.. HostedProjects];

    public static TheoryData<string> GrpcServiceNames => [.. GrpcServices];

    public static TheoryData<string> MigrationWorkerNames => [.. MigrationWorkers];

    [Theory]
    [MemberData(nameof(LongRunningServices))]
    public void LongRunningService_RestartsUnlessStopped(string name)
    {
        Assert.Equal("unless-stopped", Scalar(compose.Service(name), "restart"));
    }

    [Theory]
    [MemberData(nameof(MigrationWorkerNames))]
    public void MigrationWorker_IsNotRestarted(string name)
    {
        Assert.Null(Scalar(compose.Service(name), "restart"));
    }

    [Theory]
    [InlineData("nutrition-migration-service")]
    [InlineData("fitness-migration-service")]
    [InlineData("health-analytics-migration-service")]
    public void MigrationWorker_NeedsOnlyTheDatabaseServer(string name)
    {
        var service = compose.Service(name);

        Assert.Equal(["postgres"], Section(service, "depends_on").Keys.Cast<string>());
        Assert.DoesNotContain(
            Section(service, "environment").Keys.Cast<string>(),
            key => key.Contains("messaging", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void PeopleMigrationWorker_NeedsTheDatabaseServerTheBrokerAndAHealthyOpenBao()
    {
        var dependencies = Section(compose.Service("people-migration-service"), "depends_on");

        Assert.Equal(["messaging", "openbao", "postgres"], dependencies.Keys.Cast<string>().Order(StringComparer.Ordinal));
        Assert.Equal("service_healthy", Scalar(Section(dependencies, "openbao"), "condition"));
    }

    [Fact]
    public void PublishedPorts_AreExactlyTheIntendedOnesAndBoundToLoopback()
    {
        var published = compose.Services
            .SelectMany(service => Sequence(service.Value, "ports").Select(port => $"{service.Key} {port}"))
            .Order(StringComparer.Ordinal);

        Assert.Equal(
        [
            "messaging 127.0.0.1:15672:15672",
            "pgadmin 127.0.0.1:5050:80",
            "vitalsync-dashboard 127.0.0.1:18888:18888",
            "web-frontend 127.0.0.1:8080:8080",
        ],
            published);
    }

    [Theory]
    [MemberData(nameof(HostedProjectNames))]
    public void HostedProject_ListensOnTheApplicationAndTheManagementPort(string name)
    {
        var environment = Section(compose.Service(name), "environment");

        if (GrpcServices.Contains(name))
        {
            Assert.Equal("http://*:8080", Scalar(environment, "Kestrel__Endpoints__Application__Url"));
            Assert.Equal("http://*:8081", Scalar(environment, "Kestrel__Endpoints__Management__Url"));
        }
        else
        {
            Assert.Equal("8080;8081", Scalar(environment, "HTTP_PORTS"));
        }

        Assert.Equal("8081", Scalar(environment, "ManagementPort"));
    }

    [Theory]
    [MemberData(nameof(GrpcServiceNames))]
    public void GrpcService_AcceptsOnlyHttp2OnTheApplicationPort(string name)
    {
        var environment = Section(compose.Service(name), "environment");

        Assert.Equal("Http2", Scalar(environment, "Kestrel__Endpoints__Application__Protocols"));
        Assert.Equal("Http1", Scalar(environment, "Kestrel__Endpoints__Management__Protocols"));
        Assert.Equal(string.Empty, Scalar(environment, "HTTP_PORTS"));
    }

    [Theory]
    [MemberData(nameof(HostedProjectNames))]
    public void HostedProject_UsesPlainHttpOnly(string name)
    {
        var environment = Section(compose.Service(name), "environment");

        Assert.Equal("true", Scalar(environment, "ServiceDiscovery__AllowPlainHttp"));
        Assert.DoesNotContain(
            environment.Where(variable => (string)variable.Key != "OpenBao__Address").Select(variable => variable.Value).OfType<string>(),
            value => value.StartsWith("https://", StringComparison.Ordinal));
    }

    [Fact]
    public void Volumes_HaveStableNames()
    {
        Assert.Equal(
        [
            "vitalsync-messaging-data",
            "vitalsync-openbao-audit",
            "vitalsync-openbao-ca",
            "vitalsync-openbao-data",
            "vitalsync-openbao-seal",
            "vitalsync-openbao-tls",
            "vitalsync-pgadmin-data",
            "vitalsync-postgres-data",
            "vitalsync-web-keys",
        ],
            compose.VolumeNames.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Volumes_AreExternalSoTheirNamesDoNotDependOnTheProjectName()
    {
        Assert.All(compose.Volumes, volume =>
        {
            Assert.Equal("true", Scalar(volume.Value, "external"));
            Assert.Null(Scalar(volume.Value, "driver"));
        });
    }

    [Fact]
    public void VolumeSetupScript_CreatesExactlyThePublishedVolumes()
    {
        var script = File.ReadAllText(Path.Combine(RepositoryRoot(), "tools", "hosting", "New-VitalSyncVolumes.ps1"));

        var created = Regex.Matches(script, "'(vitalsync-[a-z-]+)'")
            .Select(match => match.Groups[1].Value)
            .Order(StringComparer.Ordinal);

        Assert.Equal(compose.VolumeNames.Order(StringComparer.Ordinal), created);
    }

    [Fact]
    public void WebFrontend_KeepsItsHomeDirectoryOnAVolume()
    {
        var volume = Assert.Single(Mappings(compose.Service("web-frontend"), "volumes"));

        Assert.Equal("vitalsync-web-keys", Scalar(volume, "source"));
        Assert.Equal("/home/app", Scalar(volume, "target"));
    }

    [Fact]
    public void PgAdmin_RequiresALoginFromParameters()
    {
        var environment = Section(compose.Service("pgadmin"), "environment");

        Assert.Equal("${PGADMIN_EMAIL}", Scalar(environment, "PGADMIN_DEFAULT_EMAIL"));
        Assert.Equal("${PGADMIN_PASSWORD}", Scalar(environment, "PGADMIN_DEFAULT_PASSWORD"));
        Assert.False(environment.ContainsKey("PGADMIN_CONFIG_SERVER_MODE"));
    }

    [Fact]
    public void Passwords_ComeFromHostedParametersAndAreNotWrittenIntoTheComposeFile()
    {
        Assert.Equal("${HOSTED_POSTGRES_PASSWORD}", Scalar(Section(compose.Service("postgres"), "environment"), "POSTGRES_PASSWORD"));
        Assert.Equal("${HOSTED_MESSAGING_PASSWORD}", Scalar(Section(compose.Service("messaging"), "environment"), "RABBITMQ_DEFAULT_PASS"));
    }

    [Fact]
    public void PeopleService_TakesItsOpenBaoLoginAndThePseudonymSecretsFromParameters()
    {
        var environment = Section(compose.Service("people-service"), "environment");

        Assert.Equal("https://openbao:8200", Scalar(environment, "OpenBao__Address"));
        Assert.Equal("vitalsync-people", Scalar(environment, "OpenBao__KeyName"));
        Assert.Equal("${PEOPLE_SERVICE_OPENBAO_ROLE_ID}", Scalar(environment, "OpenBao__RoleId"));
        Assert.Equal("${PEOPLE_SERVICE_OPENBAO_SECRET_ID}", Scalar(environment, "OpenBao__SecretId"));
        Assert.Equal("${PEOPLE_PSEUDONYM_SECRET_VERSION}", Scalar(environment, "Pseudonyms__CurrentSecretVersion"));
        Assert.Equal("${PEOPLE_PSEUDONYM_SECRET_1}", Scalar(environment, "Pseudonyms__Secrets__1"));
    }

    [Fact]
    public void PeopleMigrationWorker_TakesItsOwnOpenBaoLoginFromParameters()
    {
        var environment = Section(compose.Service("people-migration-service"), "environment");

        Assert.Equal("https://openbao:8200", Scalar(environment, "OpenBao__Address"));
        Assert.Equal("vitalsync-people", Scalar(environment, "OpenBao__KeyName"));
        Assert.Equal("${PEOPLE_MIGRATION_SERVICE_OPENBAO_ROLE_ID}", Scalar(environment, "OpenBao__RoleId"));
        Assert.Equal("${PEOPLE_MIGRATION_SERVICE_OPENBAO_SECRET_ID}", Scalar(environment, "OpenBao__SecretId"));
    }

    [Fact]
    public void KeyStore_IsReachableOnlyByThePeopleServiceAndItsMigrationWorker()
    {
        var reaching = compose.Services
            .Where(service => Section(service.Value, "environment").Keys.Cast<string>()
                .Any(key => key.Contains("vitalsync-keys", StringComparison.OrdinalIgnoreCase)))
            .Select(service => service.Key)
            .Order(StringComparer.Ordinal);

        Assert.Equal(["people-migration-service", "people-service"], reaching);
    }

    [Fact]
    public void OpenBaoLogin_ReachesOnlyThePeopleServiceAndItsMigrationWorker()
    {
        var reaching = compose.Services
            .Where(service => Section(service.Value, "environment").Keys.Cast<string>()
                .Any(key => key.StartsWith("OpenBao__", StringComparison.Ordinal)))
            .Select(service => service.Key)
            .Order(StringComparer.Ordinal);

        Assert.Equal(["people-migration-service", "people-service"], reaching);
    }

    [Fact]
    public void EachOpenBaoLogin_ReachesOnlyItsOwnService()
    {
        var logins = compose.Services
            .Select(service => Scalar(Section(service.Value, "environment"), "OpenBao__RoleId"))
            .OfType<string>();

        Assert.Equal(
            ["${PEOPLE_MIGRATION_SERVICE_OPENBAO_ROLE_ID}", "${PEOPLE_SERVICE_OPENBAO_ROLE_ID}"],
            logins.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void PseudonymSecrets_ReachOnlyThePeopleService()
    {
        var reaching = compose.Services
            .Where(service => Section(service.Value, "environment").Keys.Cast<string>()
                .Any(key => key.StartsWith("Pseudonyms__", StringComparison.Ordinal)))
            .Select(service => service.Key);

        Assert.Equal(["people-service"], reaching);
    }

    [Fact]
    public void HostedSystem_HasNoStaticMasterKey()
    {
        Assert.DoesNotContain(
            compose.Services.Values.SelectMany(service => Section(service, "environment").Keys.Cast<string>()),
            key => key.StartsWith("KeyStore__", StringComparison.Ordinal));
    }

    [Fact]
    public void OpenBaoNetwork_IsInternalWithAFixedSubnetAndJoinedOnlyByOpenBaoAndPeople()
    {
        var network = compose.Networks["vitalsync-openbao"];
        Assert.Equal("true", Scalar(network, "internal"));
        var addresses = Assert.Single(Mappings(Section(network, "ipam"), "config"));
        Assert.Equal("10.48.0.0/28", Scalar(addresses, "subnet"));

        var joining = compose.Services
            .Where(service => Sequence(service.Value, "networks").Contains("vitalsync-openbao"))
            .Select(service => service.Key)
            .Order(StringComparer.Ordinal);

        Assert.Equal(["openbao", "people-migration-service", "people-service"], joining);
        Assert.Equal(["vitalsync-openbao"], Sequence(compose.Service("openbao"), "networks"));
    }

    [Fact]
    public void PeopleService_StartsOnlyOnceOpenBaoIsHealthy()
    {
        var dependency = Section(Section(compose.Service("people-service"), "depends_on"), "openbao");

        Assert.Equal("service_healthy", Scalar(dependency, "condition"));
    }

    [Fact]
    public void Messaging_ReportsItsHealthOnceItsPortsAcceptConnections()
    {
        Assert.Equal(
            ["CMD", "rabbitmq-diagnostics", "-q", "check_port_connectivity"],
            Sequence(Section(compose.Service("messaging"), "healthcheck"), "test"));
    }

    [Theory]
    [InlineData("people-migration-service")]
    [InlineData("people-service")]
    [InlineData("nutrition-service")]
    [InlineData("fitness-service")]
    [InlineData("health-analytics-service")]
    public void ServiceUsingTheBroker_StartsOnlyOnceTheBrokerIsHealthy(string name)
    {
        var dependency = Section(Section(compose.Service(name), "depends_on"), "messaging");

        Assert.Equal("service_healthy", Scalar(dependency, "condition"));
    }

    [Fact]
    public void OpenBao_ReportsItsHealthAndLimitsItsContainerLog()
    {
        var service = compose.Service("openbao");

        Assert.Equal(["CMD", "bao", "status"], Sequence(Section(service, "healthcheck"), "test"));
        var logging = Section(service, "logging");
        Assert.Equal("json-file", Scalar(logging, "driver"));
        Assert.Equal("10m", Scalar(Section(logging, "options"), "max-size"));
        Assert.Equal("5", Scalar(Section(logging, "options"), "max-file"));
    }

    [Fact]
    public void OpenBao_RunsAsAServerAndPublishesNoPort()
    {
        var service = compose.Service("openbao");

        Assert.Equal(["server"], Sequence(service, "command"));
        Assert.Empty(Sequence(service, "ports"));
    }

    [Fact]
    public void OpenBao_IsReachableOnlyOverTls13AndUnsealsWithTheStaticKey()
    {
        using var configuration = OpenBaoConfiguration();
        var root = configuration.RootElement;

        var listener = Assert.Single(root.GetProperty("listener").EnumerateArray()).GetProperty("tcp");
        Assert.Equal("tls13", listener.GetProperty("tls_min_version").GetString());
        Assert.False(listener.TryGetProperty("tls_disable", out _));
        Assert.Equal("file:///openbao/seal/seal-1.key", root.GetProperty("seal").GetProperty("static").GetProperty("current_key").GetString());
        Assert.Equal("/openbao/file", root.GetProperty("storage").GetProperty("raft").GetProperty("path").GetString());
    }

    [Fact]
    public void OpenBao_AuditsToItsVolumeAndToTheContainerLog()
    {
        using var configuration = OpenBaoConfiguration();

        var paths = configuration.RootElement.GetProperty("audit").EnumerateArray()
            .SelectMany(device => device.GetProperty("file").EnumerateObject())
            .Select(device => device.Value.GetProperty("options").GetProperty("file_path").GetString())
            .Order(StringComparer.Ordinal);

        Assert.Equal(["/openbao/logs/audit.log", "stdout"], paths);
    }

    [Fact]
    public void OpenBaoServerKey_IsMountedOnlyIntoOpenBao()
    {
        var mounting = compose.Services
            .Where(service => Mappings(service.Value, "volumes").Any(volume => Scalar(volume, "source") is "vitalsync-openbao-tls" or "vitalsync-openbao-seal"))
            .Select(service => service.Key);

        Assert.Equal(["openbao"], mounting);
    }

    [Theory]
    [InlineData("people-service")]
    [InlineData("people-migration-service")]
    public void People_TrustsOpenBaosCertificateAuthorityReadOnly(string name)
    {
        var service = compose.Service(name);
        var volume = Assert.Single(Mappings(service, "volumes"));

        Assert.Equal("vitalsync-openbao-ca", Scalar(volume, "source"));
        Assert.Equal("true", Scalar(volume, "read_only"));
        Assert.Equal($"{Scalar(volume, "target")}/ca.crt", Scalar(Section(service, "environment"), "SSL_CERT_FILE"));
    }

    [Fact]
    public void Dashboard_RunsTheReleasedImageAtAFixedVersion()
    {
        Assert.Equal("mcr.microsoft.com/aspire/dashboard:17.0.1", Scalar(compose.Service("vitalsync-dashboard"), "image"));
    }

    [Theory]
    [InlineData("postgres", "docker.io/library/postgres:18.3")]
    [InlineData("messaging", "docker.io/library/rabbitmq:4.3-management")]
    [InlineData("pgadmin", "docker.io/dpage/pgadmin4:9.15.0")]
    [InlineData("openbao", "docker.io/openbao/openbao:2.7.3")]
    public void Infrastructure_RunsItsImageAtAFixedVersion(string name, string image)
    {
        Assert.Equal(image, Scalar(compose.Service(name), "image"));
    }

    [Fact]
    public void Dashboard_TakesTheSchemeFromTheProxyInFrontOfIt()
    {
        var environment = Section(compose.Service("vitalsync-dashboard"), "environment");

        Assert.Equal("true", Scalar(environment, "ASPNETCORE_FORWARDEDHEADERS_ENABLED"));
    }

    private JsonDocument OpenBaoConfiguration() =>
        JsonDocument.Parse(Scalar(Section(compose.Service("openbao"), "environment"), "BAO_LOCAL_CONFIG") ?? "{}");

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "VitalSync.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new DirectoryNotFoundException("The repository root with VitalSync.slnx was not found.");
    }
}
