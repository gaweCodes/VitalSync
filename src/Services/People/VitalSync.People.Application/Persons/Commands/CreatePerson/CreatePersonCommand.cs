using VitalSync.People.Domain.Identities;
using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Persons.Commands.CreatePerson;

public sealed record CreatePersonCommand(PersonId PersonId, string DisplayName, AuthenticatedIdentityKey Pseudonym) : ICommand;
