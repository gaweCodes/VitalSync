using System.Security.Claims;
using Microsoft.Extensions.Caching.Memory;

namespace VitalSync.Bff.Identity;

internal sealed class RememberedPersonIds(IMemoryCache cache)
{
    public static readonly TimeSpan SlidingExpiration = TimeSpan.FromHours(1);

    public string? Find(AuthenticatedIdentity identity) => cache.Get<string>(identity);

    public void Remember(AuthenticatedIdentity identity, string personId) =>
        cache.Set(identity, personId, new MemoryCacheEntryOptions { SlidingExpiration = SlidingExpiration });

    public void Forget(ClaimsPrincipal principal)
    {
        if (AuthenticatedIdentity.Of(principal) is { } identity)
        {
            cache.Remove(identity);
        }
    }
}
