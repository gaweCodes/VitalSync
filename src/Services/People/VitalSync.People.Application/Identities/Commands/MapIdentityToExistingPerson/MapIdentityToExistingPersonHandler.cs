using GaWeCodes.Thessera.Application.Privacy;
using VitalSync.People.Domain.Identities;

namespace VitalSync.People.Application.Identities.Commands.MapIdentityToExistingPerson;

public sealed class MapIdentityToExistingPersonHandler(
    IRepository<AuthenticatedIdentity, AuthenticatedIdentityKey> repository,
    IPseudonymizer pseudonymizer)
    : ICommandHandler<MapIdentityToExistingPersonCommand>
{
    public async Task<Result> HandleAsync(MapIdentityToExistingPersonCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var pseudonym = IdentityPseudonyms.Current(pseudonymizer, command.Issuer, command.Subject);
        var identity = await repository.GetByIdAsync(pseudonym, cancellationToken).ConfigureAwait(false);
        if (identity is not null)
        {
            return identity.PersonId == command.PersonId
                ? Result.Success()
                : IdentityFailures.MappedToOtherPerson(command.PersonId);
        }

        await repository.AddAsync(AuthenticatedIdentity.MapToExistingPerson(pseudonym, command.PersonId), cancellationToken)
            .ConfigureAwait(false);

        return Result.Success();
    }
}
