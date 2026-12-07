using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Measurements.Commands.RemoveDailyActivityLevel;

public sealed record RemoveDailyActivityLevelCommand(PersonId PersonId, DateOnly Day) : ICommand;
