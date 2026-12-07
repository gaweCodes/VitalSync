using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Identities.Commands.MapIdentityToExistingPerson;

public sealed record MapIdentityToExistingPersonCommand(string Issuer, string Subject, PersonId PersonId) : ICommand;
