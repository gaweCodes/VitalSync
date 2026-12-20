namespace VitalSync.Architecture.Tests;

internal static class ReferenceRules
{
    private const string ServicesFolder = "Services/";
    private const string Bff = "VitalSync.Bff";
    private const string ServiceDefaults = "VitalSync.ServiceDefaults";
    private const string SharedGrpc = "VitalSync.Grpc";
    private const string Infrastructure = "Infrastructure";
    private const string GrpcContracts = "Grpc.Contracts";
    private const string IntegrationEvents = "IntegrationEvents";

    private static readonly Dictionary<string, string[]> SameServiceReferences = new(StringComparer.Ordinal)
    {
        ["Domain"] = [],
        ["Application"] = ["Domain"],
        [Infrastructure] = ["Domain", "Application", IntegrationEvents],
        ["Api"] = ["Domain", "Application", Infrastructure, GrpcContracts],
        ["MigrationService"] = ["Domain", "Application", Infrastructure],
        [GrpcContracts] = [],
        [IntegrationEvents] = [],
    };

    private static readonly Dictionary<string, string> ContractPackages = new(StringComparer.Ordinal)
    {
        [GrpcContracts] = "protobuf-net.Grpc",
        [IntegrationEvents] = "GaWeCodes.Thessera.Application",
    };

    private static readonly Dictionary<string, string> AnalyzerPackages = new(StringComparer.Ordinal)
    {
        [GrpcContracts] = "protobuf-net",
    };

    private static readonly Dictionary<string, string[]> SharedReferences = new(StringComparer.Ordinal)
    {
        ["Api"] = [ServiceDefaults, SharedGrpc],
        ["MigrationService"] = [ServiceDefaults],
    };

    public static IReadOnlyList<string> Violations(IReadOnlyCollection<ProjectFile> projects)
    {
        var layers = projects.ToDictionary(project => project.Name, LayerOf, StringComparer.Ordinal);
        var violations = new List<string>();

        foreach (var project in projects)
        {
            var layer = layers[project.Name];
            if (layer is null && project.Location.StartsWith(ServicesFolder, StringComparison.Ordinal))
            {
                violations.Add($"{project.Name} in {project.Location} is not a layer of its service.");
            }

            foreach (var target in project.ProjectReferences)
            {
                if (!IsAllowed(project.Name, layer, target, layers.GetValueOrDefault(target)))
                {
                    violations.Add($"{project.Name} must not reference {target}.");
                }
            }

            if (layer is not null && ContractPackages.TryGetValue(layer.Name, out var expected))
            {
                var packages = project.PackageReferences
                    .Where(package => !package.BuildOnly)
                    .Select(package => package.Name)
                    .ToList();

                if (packages.Count != 1 || !string.Equals(packages[0], expected, StringComparison.Ordinal))
                {
                    var found = packages.Count == 0 ? "none" : string.Join(", ", packages);
                    violations.Add($"{project.Name} must reference {expected} as its only package, but references {found}.");
                }
            }

            if (layer is not null
                && AnalyzerPackages.TryGetValue(layer.Name, out var analyzer)
                && !project.PackageReferences.Any(package => package.BuildOnly && string.Equals(package.Name, analyzer, StringComparison.Ordinal)))
            {
                violations.Add($"{project.Name} must reference {analyzer} build-only, so that its analyzers run.");
            }
        }

        return violations;
    }

    private static bool IsAllowed(string source, Layer? sourceLayer, string target, Layer? targetLayer) =>
        (sourceLayer, targetLayer) switch
        {
            (null, null) => true,
            (null, { } targetService) => string.Equals(source, Bff, StringComparison.Ordinal)
                && string.Equals(targetService.Name, GrpcContracts, StringComparison.Ordinal),
            ({ } sourceService, null) => SharedReferences.TryGetValue(sourceService.Name, out var allowed)
                && allowed.Contains(target, StringComparer.Ordinal),
            ({ } sourceService, { } targetService)
                when string.Equals(sourceService.Context, targetService.Context, StringComparison.Ordinal) =>
                SameServiceReferences[sourceService.Name].Contains(targetService.Name, StringComparer.Ordinal),
            ({ } sourceService, { } targetService) => string.Equals(sourceService.Name, Infrastructure, StringComparison.Ordinal)
                && string.Equals(targetService.Name, IntegrationEvents, StringComparison.Ordinal),
        };

    private static Layer? LayerOf(ProjectFile project)
    {
        var segments = project.Location.Split('/');
        if (segments.Length != 3
            || !project.Location.StartsWith(ServicesFolder, StringComparison.Ordinal)
            || !string.Equals(segments[2], project.Name, StringComparison.Ordinal))
        {
            return null;
        }

        var context = segments[1];
        var prefix = $"VitalSync.{context}.";
        if (!project.Name.StartsWith(prefix, StringComparison.Ordinal))
        {
            return null;
        }

        var name = project.Name[prefix.Length..];
        return SameServiceReferences.ContainsKey(name) ? new Layer(context, name) : null;
    }

    private sealed record Layer(string Context, string Name);
}
