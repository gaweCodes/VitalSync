using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Persons.Commands.RemovePerson;

public sealed record RemovePersonCommand(PersonId PersonId) : ICommand;
