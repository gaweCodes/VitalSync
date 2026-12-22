using GaWeCodes.Thessera.Domain.Rules;

namespace VitalSync.People.Domain.Persons;

public sealed record TimeZoneId
{
    private TimeZoneId(string value) => Value = value;

    public static TimeZoneId Default { get; } = new("Europe/Zurich");

    public string Value { get; }

    public static TimeZoneId From(string? value)
    {
        RuleChecker.CheckValidationRule(new TimeZoneMustBeKnown(value));
        return new TimeZoneId(value!);
    }
}
