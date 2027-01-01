namespace VitalSync.Architecture.Tests;

public sealed class ReferenceRuleTests
{
    private const string Analyzers = "GaWeCodes.Thessera.Analyzers";
    private const string Domain = "VitalSync.People.Domain";
    private const string ProtobufNet = "protobuf-net";

    [Fact]
    public void The_source_projects_follow_the_reference_rules()
    {
        var projects = SourceProjects.Load(Path.Combine(RepositoryRoot.Find(), "src"));

        Assert.Contains(projects, project => project.Name == "VitalSync.People.Domain");
        Assert.Empty(ReferenceRules.Violations(projects));
    }

    [Fact]
    public void A_valid_composition_of_two_services_has_no_violation()
    {
        Assert.Empty(ReferenceRules.Violations(ValidComposition()));
    }

    [Theory]
    [InlineData("VitalSync.People.Domain", "VitalSync.People.Application")]
    [InlineData("VitalSync.People.Application", "VitalSync.People.Infrastructure")]
    [InlineData("VitalSync.People.Application", "VitalSync.People.IntegrationEvents")]
    [InlineData("VitalSync.People.Infrastructure", "VitalSync.People.Api")]
    [InlineData("VitalSync.People.Infrastructure", "VitalSync.People.Grpc.Contracts")]
    [InlineData("VitalSync.People.MigrationService", "VitalSync.People.Grpc.Contracts")]
    [InlineData("VitalSync.People.Grpc.Contracts", "VitalSync.People.Domain")]
    [InlineData("VitalSync.People.IntegrationEvents", "VitalSync.People.Domain")]
    [InlineData("VitalSync.People.IntegrationEvents", "VitalSync.Fitness.IntegrationEvents")]
    [InlineData("VitalSync.People.Domain", "VitalSync.ServiceDefaults")]
    [InlineData("VitalSync.Fitness.Application", "VitalSync.People.IntegrationEvents")]
    [InlineData("VitalSync.Fitness.Infrastructure", "VitalSync.People.Application")]
    [InlineData("VitalSync.Fitness.Api", "VitalSync.People.Grpc.Contracts")]
    [InlineData("VitalSync.Bff", "VitalSync.People.IntegrationEvents")]
    [InlineData("VitalSync.Bff", "VitalSync.People.Application")]
    [InlineData("VitalSync.Web", "VitalSync.People.Grpc.Contracts")]
    [InlineData("VitalSync.Web", "VitalSync.Bff")]
    [InlineData("VitalSync.Web", "VitalSync.Grpc")]
    [InlineData("VitalSync.Bff.Contracts", "VitalSync.ServiceDefaults")]
    [InlineData("VitalSync.Bff.Contracts", "VitalSync.People.Grpc.Contracts")]
    [InlineData("VitalSync.People.Application", "VitalSync.Grpc")]
    [InlineData("VitalSync.People.MigrationService", "VitalSync.Grpc")]
    [InlineData("VitalSync.People.Grpc.Contracts", "VitalSync.Grpc")]
    [InlineData("VitalSync.Grpc", "VitalSync.People.Application")]
    public void A_forbidden_reference_is_reported(string source, string target)
    {
        var projects = ValidComposition()
            .Select(project => project.Name == source
                ? project with { ProjectReferences = [.. project.ProjectReferences, target] }
                : project)
            .ToList();

        var violation = Assert.Single(ReferenceRules.Violations(projects));
        Assert.Equal($"{source} must not reference {target}.", violation);
    }

    [Theory]
    [InlineData("VitalSync.People.IntegrationEvents", "GaWeCodes.Thessera.Application", "Npgsql")]
    [InlineData("VitalSync.People.IntegrationEvents", "GaWeCodes.Thessera.Domain", null)]
    [InlineData("VitalSync.People.Grpc.Contracts", null, null)]
    [InlineData("VitalSync.People.Grpc.Contracts", "protobuf-net.Grpc", "GaWeCodes.Thessera.Application")]
    public void A_contract_project_without_exactly_its_one_package_is_reported(string contract, string? firstPackage, string? secondPackage)
    {
        var references = new[] { firstPackage, secondPackage }.OfType<string>();
        var projects = ValidComposition()
            .Select(project => project.Name == contract
                ? project with { PackageReferences = [.. project.PackageReferences.Where(package => package.BuildOnly), .. references.Select(name => new PackageReference(name, BuildOnly: false))] }
                : project)
            .ToList();

        var violation = Assert.Single(ReferenceRules.Violations(projects));
        Assert.StartsWith($"{contract} must reference ", violation, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Npgsql")]
    [InlineData("GaWeCodes.Thessera.Application")]
    [InlineData("NodaTime.Testing")]
    public void A_forbidden_package_in_a_domain_project_is_reported(string package)
    {
        var projects = WithDomainPackage(new PackageReference(package, BuildOnly: false));

        var violation = Assert.Single(ReferenceRules.Violations(projects));
        Assert.Equal($"{Domain} must not reference the package {package}.", violation);
    }

    [Theory]
    [InlineData("GaWeCodes.Thessera.Domain", false)]
    [InlineData("NodaTime", false)]
    [InlineData("Npgsql", true)]
    public void An_allowed_or_build_only_package_in_a_domain_project_is_not_reported(string package, bool buildOnly)
    {
        var projects = WithDomainPackage(new PackageReference(package, buildOnly));

        Assert.Empty(ReferenceRules.Violations(projects));
    }

    [Fact]
    public void A_grpc_contract_project_without_protobuf_net_as_a_build_only_package_is_reported()
    {
        const string contract = "VitalSync.People.Grpc.Contracts";
        var projects = ValidComposition()
            .Select(project => project.Name == contract
                ? project with { PackageReferences = [.. project.PackageReferences.Where(package => package.Name != ProtobufNet)] }
                : project)
            .ToList();

        var violation = Assert.Single(ReferenceRules.Violations(projects));
        Assert.Equal($"{contract} must reference {ProtobufNet} build-only, so that its analyzers run.", violation);
    }

    [Theory]
    [InlineData("VitalSync.People.Helpers", "Services/People/VitalSync.People.Helpers")]
    [InlineData("VitalSync.Nutrition.Domain", "Services/People/VitalSync.Nutrition.Domain")]
    [InlineData("VitalSync.People.Reporting.Domain", "Services/People/Reporting/VitalSync.People.Reporting.Domain")]
    public void A_project_in_a_service_folder_that_is_no_layer_of_it_is_reported(string name, string location)
    {
        var projects = ValidComposition()
            .Append(new ProjectFile(name, location, [], []))
            .ToList();

        var violation = Assert.Single(ReferenceRules.Violations(projects));
        Assert.Equal($"{name} in {location} is not a layer of its service.", violation);
    }

    private static List<ProjectFile> WithDomainPackage(PackageReference package) =>
        [.. ValidComposition()
            .Select(project => project.Name == Domain
                ? project with { PackageReferences = [.. project.PackageReferences, package] }
                : project)];

    private static List<ProjectFile> ValidComposition()
    {
        List<ProjectFile> projects =
        [
            new("VitalSync.ServiceDefaults", "Aspire/VitalSync.ServiceDefaults", [], []),
            new("VitalSync.Grpc", "Shared/VitalSync.Grpc", [], []),
            new("VitalSync.DesignSystem", "Frontend/VitalSync.DesignSystem", [], []),
            new("VitalSync.Bff.Contracts", "Bff/VitalSync.Bff.Contracts", [], []),
            new("VitalSync.Web", "Frontend/VitalSync.Web", ["VitalSync.ServiceDefaults", "VitalSync.DesignSystem", "VitalSync.Bff.Contracts"], []),
            new("VitalSync.Bff", "Bff/VitalSync.Bff", ["VitalSync.ServiceDefaults", "VitalSync.Grpc", "VitalSync.Bff.Contracts",  "VitalSync.People.Grpc.Contracts", "VitalSync.Fitness.Grpc.Contracts"], []),
        ];

        projects.AddRange(Service("People", []));
        projects.AddRange(Service("Fitness", ["VitalSync.People.IntegrationEvents"]));
        return projects;
    }

    private static IEnumerable<ProjectFile> Service(string context, string[] consumedEvents)
    {
        var prefix = $"VitalSync.{context}.";
        PackageReference[] analyzers = [new(Analyzers, BuildOnly: true)];

        ProjectFile Layer(string layer, string[] references, PackageReference[] packages) =>
            new(prefix + layer, $"Services/{context}/{prefix}{layer}", references, packages);

        yield return Layer("Domain", [], analyzers);
        yield return Layer("Application", [prefix + "Domain"], analyzers);
        yield return Layer("Infrastructure", [prefix + "Application", prefix + "IntegrationEvents", .. consumedEvents], analyzers);
        yield return Layer("Api", ["VitalSync.ServiceDefaults", "VitalSync.Grpc", prefix + "Infrastructure", prefix + "Grpc.Contracts"], analyzers);
        yield return Layer("MigrationService", ["VitalSync.ServiceDefaults", prefix + "Infrastructure"], analyzers);
        yield return Layer("Grpc.Contracts", [], [.. analyzers, new(ProtobufNet, BuildOnly: true), new("protobuf-net.Grpc", BuildOnly: false)]);
        yield return Layer("IntegrationEvents", [], [.. analyzers, new("GaWeCodes.Thessera.Application", BuildOnly: false)]);
    }
}
