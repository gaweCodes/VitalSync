using GaWeCodes.Thessera.Application.Privacy;
using VitalSync.People.Domain.Identities;
using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Identities.Commands.SignIn;

public sealed class SignInHandler(
    IRepository<AuthenticatedIdentity, AuthenticatedIdentityKey> repository,
    IPseudonymizer pseudonymizer,
    IDataSubjectKeyCheck keyCheck)
    : ICommandHandler<SignInCommand, SignInResult>
{
    public async Task<Result<SignInResult>> HandleAsync(SignInCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var pseudonyms = IdentityPseudonyms.UnderEverySecret(pseudonymizer, command.Issuer, command.Subject);
        var current = pseudonyms[0];

        var identity = await repository.GetByIdAsync(current, cancellationToken).ConfigureAwait(false);
        if (identity is not null)
        {
            return await SignInWithCurrentMappingAsync(identity, cancellationToken).ConfigureAwait(false);
        }

        foreach (var older in pseudonyms.Skip(1))
        {
            var olderIdentity = await repository.GetByIdAsync(older, cancellationToken).ConfigureAwait(false);
            if (olderIdentity is not null)
            {
                return await MoveToCurrentSecretAsync(olderIdentity, current, cancellationToken).ConfigureAwait(false);
            }
        }

        var personId = PersonId.New();
        var displayName = DisplayName.From(command.DisplayName);
        await repository.AddAsync(AuthenticatedIdentity.MapToNewPerson(current, personId, displayName), cancellationToken)
            .ConfigureAwait(false);

        return new SignInResult(personId);
    }

    private async Task<SignInResult> SignInWithCurrentMappingAsync(
        AuthenticatedIdentity identity,
        CancellationToken cancellationToken)
    {
        if (await keyCheck.HasKeyAsync(identity.PersonId, cancellationToken).ConfigureAwait(false))
        {
            return new SignInResult(identity.PersonId);
        }

        identity.Remove();
        await repository.RemoveAsync(identity, cancellationToken).ConfigureAwait(false);

        return new SignInResult(null);
    }

    private async Task<SignInResult> MoveToCurrentSecretAsync(
        AuthenticatedIdentity olderIdentity,
        AuthenticatedIdentityKey current,
        CancellationToken cancellationToken)
    {
        var personId = olderIdentity.PersonId;
        olderIdentity.Remove();
        await repository.RemoveAsync(olderIdentity, cancellationToken).ConfigureAwait(false);

        if (!await keyCheck.HasKeyAsync(personId, cancellationToken).ConfigureAwait(false))
        {
            return new SignInResult(null);
        }

        await repository.AddAsync(AuthenticatedIdentity.MapToExistingPerson(current, personId), cancellationToken)
            .ConfigureAwait(false);

        return new SignInResult(personId);
    }
}
