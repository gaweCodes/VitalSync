using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Measurements.Commands.RemoveBodyWeight;

public sealed record RemoveBodyWeightCommand(PersonId PersonId, DateOnly Day) : ICommand;
