using VitalSync.People.Domain.Measurements;
using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Measurements.Commands.RecordDailyActivityLevel;

public sealed record RecordDailyActivityLevelCommand(PersonId PersonId, DailyActivityLevel Level, DateOnly? Day) : ICommand<RecordMeasurementResult>;
