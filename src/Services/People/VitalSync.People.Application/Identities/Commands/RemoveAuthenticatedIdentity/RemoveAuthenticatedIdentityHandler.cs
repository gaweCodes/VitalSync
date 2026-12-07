using VitalSync.People.Domain.Identities;

namespace VitalSync.People.Application.Identities.Commands.RemoveAuthenticatedIdentity;

public sealed class RemoveAuthenticatedIdentityHandler(
    IRepository<AuthenticatedIdentity, AuthenticatedIdentityKey> repository)
    : ICommandHandler<RemoveAuthenticatedIdentityCommand>
{
    public async Task<Result> HandleAsync(RemoveAuthenticatedIdentityCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var identity = await repository.GetByIdAsync(command.Pseudonym, cancellationToken).ConfigureAwait(false);
        if (identity is null)
        {
            return Result.Success();
        }

        identity.Remove();
        await repository.RemoveAsync(identity, cancellationToken).ConfigureAwait(false);

        return Result.Success();
    }
}
