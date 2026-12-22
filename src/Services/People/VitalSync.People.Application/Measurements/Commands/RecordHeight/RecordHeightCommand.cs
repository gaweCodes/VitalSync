using VitalSync.People.Domain.Measurements;
using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Measurements.Commands.RecordHeight;

public sealed record RecordHeightCommand(PersonId PersonId, int Centimetres, DateOnly? Day) : ICommand<RecordMeasurementResult>;
