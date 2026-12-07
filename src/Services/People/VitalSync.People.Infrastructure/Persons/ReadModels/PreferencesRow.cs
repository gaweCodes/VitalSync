namespace VitalSync.People.Infrastructure.Persons.ReadModels;

internal sealed class PreferencesRow
{
    public Guid PersonId { get; init; }

    public string TimeZone { get; set; } = string.Empty;

    public DayOfWeek FirstDayOfWeek { get; set; }

    public long Version { get; set; }
}