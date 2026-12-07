using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Persons.Commands.SetPreferences;

public sealed record SetPreferencesCommand(PersonId PersonId, string TimeZone, DayOfWeek FirstDayOfWeek) : ICommand;
