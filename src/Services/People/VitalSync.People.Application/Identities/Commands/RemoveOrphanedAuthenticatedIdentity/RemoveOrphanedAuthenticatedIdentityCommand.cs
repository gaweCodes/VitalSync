using VitalSync.People.Domain.Identities;

namespace VitalSync.People.Application.Identities.Commands.RemoveOrphanedAuthenticatedIdentity;

public sealed record RemoveOrphanedAuthenticatedIdentityCommand(AuthenticatedIdentityKey Pseudonym) : ICommand;
