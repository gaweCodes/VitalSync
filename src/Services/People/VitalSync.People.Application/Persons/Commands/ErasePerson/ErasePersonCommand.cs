using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Persons.Commands.ErasePerson;

public sealed record ErasePersonCommand(PersonId PersonId) : ICommand;
