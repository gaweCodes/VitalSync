using VitalSync.People.Domain.Identities;
using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Persons.Commands.AddPseudonymToPerson;

public sealed record AddPseudonymToPersonCommand(PersonId PersonId, AuthenticatedIdentityKey Pseudonym) : ICommand;
