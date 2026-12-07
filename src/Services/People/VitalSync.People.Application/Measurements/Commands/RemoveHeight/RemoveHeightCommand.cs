using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Measurements.Commands.RemoveHeight;

public sealed record RemoveHeightCommand(PersonId PersonId, DateOnly Day) : ICommand;
