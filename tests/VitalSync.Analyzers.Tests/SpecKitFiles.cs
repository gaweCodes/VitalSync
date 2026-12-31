namespace VitalSync.Analyzers.Tests;

internal static class SpecKitFiles
{
    private static readonly string[] SuppliedPaths =
    [
        ".claude/skills/speckit-",
        ".specify/.gitignore",
        ".specify/extensions/",
        ".specify/integrations/",
        ".specify/scripts/",
        ".specify/templates/",
        ".specify/workflows/",
    ];

    public static bool Supplies(string file) =>
        SuppliedPaths.Any(path => file.StartsWith(path, StringComparison.Ordinal));
}
