using GaWeCodes.Thessera.Domain.Rules;

namespace VitalSync.People.Domain.Persons;

public sealed record TimeZoneMustBeKnown(string? TimeZone) : IDomainValidationRule
{
    public string Code => "person.time-zone.unknown";

    public string? Target => nameof(TimeZone);

    public string Message => "A time zone must be a canonical IANA time zone, such as Europe/Zurich.";

    public bool IsInvalid() => !CanonicalTimeZones.Contains(TimeZone);
}
