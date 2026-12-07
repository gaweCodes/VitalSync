using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Measurements.Commands.RemoveMeasurementHistory;

public sealed record RemoveMeasurementHistoryCommand(PersonId PersonId) : ICommand;
