using System.Security.Claims;
using Grpc.Core;
using Microsoft.AspNetCore.Authentication;
using VitalSync.People.Grpc.Contracts;

namespace VitalSync.Bff.Identity;

internal sealed class PersonIdentification(IIdentityService identityService, RememberedPersonIds rememberedPersonIds)
    : IClaimsTransformation
{
    public async Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
    {
        ArgumentNullException.ThrowIfNull(principal);

        if (principal.HasClaim(static claim => claim.Type == PersonClaims.PersonId)
            || AuthenticatedIdentity.Of(principal) is not { } identity)
        {
            return principal;
        }

        var personId = rememberedPersonIds.Find(identity);
        if (personId is null)
        {
            personId = await SignInAsync(identity, principal.FindFirstValue(ClaimTypes.Name) ?? string.Empty)
                .ConfigureAwait(false);
            rememberedPersonIds.Remember(identity, personId);
        }

        var identified = principal.Clone();
        identified.AddIdentity(new ClaimsIdentity([new Claim(PersonClaims.PersonId, personId)]));
        return identified;
    }

    private async Task<string> SignInAsync(AuthenticatedIdentity identity, string displayName)
    {
        var request = new SignInRequest
        {
            Issuer = identity.Issuer,
            Subject = identity.Subject,
            DisplayName = displayName,
        };

        var personId = await FirstSignInAsync(request).ConfigureAwait(false);
        if (personId.Length > 0)
        {
            return personId;
        }

        var reply = await identityService.SignInAsync(request).ConfigureAwait(false);
        return reply.PersonId is { Length: > 0 } secondPersonId
            ? secondPersonId
            : throw new InvalidOperationException("People mapped no person to the identity, even when signing in a second time.");
    }

    private async Task<string> FirstSignInAsync(SignInRequest request)
    {
        try
        {
            var reply = await identityService.SignInAsync(request).ConfigureAwait(false);
            return reply.PersonId;
        }
        catch (RpcException exception) when (exception.StatusCode == StatusCode.Aborted)
        {
            return string.Empty;
        }
    }
}
