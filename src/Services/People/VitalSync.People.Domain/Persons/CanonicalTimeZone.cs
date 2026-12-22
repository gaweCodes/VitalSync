namespace VitalSync.People.Domain.Persons;

public sealed record CanonicalTimeZone(string Id, IReadOnlyList<string> Aliases);
