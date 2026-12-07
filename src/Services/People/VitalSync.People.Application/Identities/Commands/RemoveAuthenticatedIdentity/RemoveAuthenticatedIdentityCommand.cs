using VitalSync.People.Domain.Identities;

namespace VitalSync.People.Application.Identities.Commands.RemoveAuthenticatedIdentity;

public sealed record RemoveAuthenticatedIdentityCommand(AuthenticatedIdentityKey Pseudonym) : ICommand;
