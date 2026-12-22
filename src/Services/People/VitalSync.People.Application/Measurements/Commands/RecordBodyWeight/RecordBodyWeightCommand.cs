using VitalSync.People.Domain.Measurements;
using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Measurements.Commands.RecordBodyWeight;

public sealed record RecordBodyWeightCommand(PersonId PersonId, decimal Kilograms, DateOnly? Day) : ICommand<RecordMeasurementResult>;
