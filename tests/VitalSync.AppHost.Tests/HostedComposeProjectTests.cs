using System.Text.RegularExpressions;
using static VitalSync.AppHost.Tests.ComposeNode;

namespace VitalSync.AppHost.Tests;

public class HostedComposeProjectTests(PublishedComposeProject compose) : IClassFixture<PublishedComposeProject>
{
    private static readonly string[] HostedProjects =
        ["people-service", "nutrition-service", "fitness-service", "health-analytics-service", "backend-for-frontend", "web-frontend"];

    private static readonly string[] MigrationWorkers =
        ["people-migration-service", "nutrition-migration-service", "fitness-migration-service", "health-analytics-migration-service"];

    public static TheoryData<string> LongRunningServices =>
        [.. HostedProjects, "messaging", "postgres", "pgadmin"];

    public static TheoryData<string> HostedProjectNames => [.. HostedProjects];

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
    [MemberData(nameof(MigrationWorkerNames))]
    public void MigrationWorker_NeedsOnlyTheDatabaseServer(string name)
    {
        var service = compose.Service(name);

        Assert.Equal(["postgres"], Section(service, "depends_on").Keys.Cast<string>());
        Assert.DoesNotContain(
            Section(service, "environment").Keys.Cast<string>(),
            key => key.Contains("messaging", StringComparison.OrdinalIgnoreCase));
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

        Assert.Equal("8080;8081", Scalar(environment, "HTTP_PORTS"));
        Assert.Equal("8081", Scalar(environment, "ManagementPort"));
    }

    [Theory]
    [MemberData(nameof(HostedProjectNames))]
    public void HostedProject_UsesPlainHttpOnly(string name)
    {
        var environment = Section(compose.Service(name), "environment");

        Assert.Equal("true", Scalar(environment, "ServiceDiscovery__AllowPlainHttp"));
        Assert.DoesNotContain(environment.Values.OfType<string>(), value => value.StartsWith("https://", StringComparison.Ordinal));
    }

    [Fact]
    public void Volumes_HaveStableNames()
    {
        Assert.Equal(
            ["vitalsync-messaging-data", "vitalsync-pgadmin-data", "vitalsync-postgres-data", "vitalsync-web-keys"],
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
    public void PeopleService_TakesTheMasterKeyAndThePseudonymSecretsFromParameters()
    {
        var environment = Section(compose.Service("people-service"), "environment");

        Assert.Equal("${VITALSYNC_KEYS_MASTER_KEY}", Scalar(environment, "KeyStore__MasterKey"));
        Assert.Equal("${PEOPLE_PSEUDONYM_SECRET_VERSION}", Scalar(environment, "Pseudonyms__CurrentSecretVersion"));
        Assert.Equal("${PEOPLE_PSEUDONYM_SECRET_1}", Scalar(environment, "Pseudonyms__Secrets__1"));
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
    public void MasterKeyAndPseudonymSecrets_ReachOnlyThePeopleService()
    {
        var reaching = compose.Services
            .Where(service => Section(service.Value, "environment").Keys.Cast<string>()
                .Any(key => key.StartsWith("KeyStore__", StringComparison.Ordinal) || key.StartsWith("Pseudonyms__", StringComparison.Ordinal)))
            .Select(service => service.Key);

        Assert.Equal(["people-service"], reaching);
    }

    [Fact]
    public void Dashboard_RunsTheReleasedImageAtAFixedVersion()
    {
        Assert.Equal("mcr.microsoft.com/aspire/dashboard:17.0.0", Scalar(compose.Service("vitalsync-dashboard"), "image"));
    }

    [Theory]
    [InlineData("postgres", "docker.io/library/postgres:18.3")]
    [InlineData("messaging", "docker.io/library/rabbitmq:4.3-management")]
    [InlineData("pgadmin", "docker.io/dpage/pgadmin4:9.15.0")]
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
