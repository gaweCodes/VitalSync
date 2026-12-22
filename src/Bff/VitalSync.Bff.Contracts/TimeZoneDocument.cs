namespace VitalSync.Bff.Contracts;

public sealed record TimeZoneDocument(string Id, IReadOnlyList<string> Aliases);
