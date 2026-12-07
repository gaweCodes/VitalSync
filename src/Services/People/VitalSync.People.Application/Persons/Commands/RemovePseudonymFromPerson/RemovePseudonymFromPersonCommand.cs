using VitalSync.People.Domain.Identities;
using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Persons.Commands.RemovePseudonymFromPerson;

public sealed record RemovePseudonymFromPersonCommand(PersonId PersonId, AuthenticatedIdentityKey Pseudonym) : ICommand;
