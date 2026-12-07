using GaWeCodes.Thessera.Application.Privacy;
using VitalSync.People.Domain.Identities;

namespace VitalSync.People.Application.Identities.Commands.RemoveOrphanedAuthenticatedIdentity;

public sealed class RemoveOrphanedAuthenticatedIdentityHandler(
    IRepository<AuthenticatedIdentity, AuthenticatedIdentityKey> repository,
    IDataSubjectKeyCheck keyCheck)
    : ICommandHandler<RemoveOrphanedAuthenticatedIdentityCommand>
{
    public async Task<Result> HandleAsync(
        RemoveOrphanedAuthenticatedIdentityCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var identity = await repository.GetByIdAsync(command.Pseudonym, cancellationToken).ConfigureAwait(false);
        if (identity is null || await keyCheck.HasKeyAsync(identity.PersonId, cancellationToken).ConfigureAwait(false))
        {
            return Result.Success();
        }

        identity.Remove();
        await repository.RemoveAsync(identity, cancellationToken).ConfigureAwait(false);

        return Result.Success();
    }
}
