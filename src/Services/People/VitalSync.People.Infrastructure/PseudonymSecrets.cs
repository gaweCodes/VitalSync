namespace VitalSync.People.Infrastructure;

public sealed record PseudonymSecrets(int CurrentVersion, IReadOnlyDictionary<int, string> Secrets)
{
    public static PseudonymSecrets NotNeeded { get; } = new(0, new Dictionary<int, string>());
}
