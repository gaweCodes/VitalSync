namespace VitalSync.People.Application.Persons.Queries.GetTimeZones;

public sealed record TimeZoneView(string Id, IReadOnlyList<string> Aliases);
