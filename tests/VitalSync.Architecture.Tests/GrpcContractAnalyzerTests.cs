using System.Diagnostics;

namespace VitalSync.Architecture.Tests;

public sealed class GrpcContractAnalyzerTests
{
    [Fact]
    public async Task A_grpc_contract_with_broken_attributes_fails_the_build()
    {
        var project = Path.Combine(
            RepositoryRoot.Find(),
            "tests",
            "VitalSync.Architecture.Tests",
            "Fixtures",
            "BrokenGrpcContracts",
            "BrokenGrpcContracts.csproj");
        var startInfo = new ProcessStartInfo("dotnet")
        {
            ArgumentList = { "build", project, "-nologo", "-v", "q", "-tl:off" },
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        var cancellationToken = TestContext.Current.CancellationToken;

        using var build = Process.Start(startInfo) ?? throw new InvalidOperationException("dotnet could not be started.");
        var output = build.StandardOutput.ReadToEndAsync(cancellationToken);
        var error = build.StandardError.ReadToEndAsync(cancellationToken);
        await build.WaitForExitAsync(cancellationToken);
        var log = await output + await error;

        Assert.NotEqual(0, build.ExitCode);
        Assert.Contains("error PBN0003", log, StringComparison.Ordinal);
        Assert.Contains("error PBN0001", log, StringComparison.Ordinal);
        Assert.Contains("error PBN2008", log, StringComparison.Ordinal);
    }
}
