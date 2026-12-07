using GaWeCodes.Thessera.Application.Cqrs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VitalSync.People.Application.Identities.Commands.RemoveOrphanedAuthenticatedIdentity;
using VitalSync.People.Domain.Identities;
using VitalSync.People.Infrastructure.Persistence;

namespace VitalSync.People.Infrastructure.Identities;

internal sealed class OrphanedAuthenticatedIdentitySweep(IServiceScopeFactory scopes)
{
    public async Task<int> RunAsync(CancellationToken cancellationToken)
    {
        var pseudonyms = await ReadPseudonymsAsync(cancellationToken).ConfigureAwait(false);
        foreach (var pseudonym in pseudonyms)
        {
            using var scope = scopes.CreateScope();
            await scope.ServiceProvider.GetRequiredService<ISender>()
                .SendAsync(new RemoveOrphanedAuthenticatedIdentityCommand(pseudonym), cancellationToken)
                .ConfigureAwait(false);
        }

        var remaining = (await ReadPseudonymsAsync(cancellationToken).ConfigureAwait(false)).ToHashSet();
        return pseudonyms.Count(pseudonym => !remaining.Contains(pseudonym));
    }

    private async Task<List<AuthenticatedIdentityKey>> ReadPseudonymsAsync(CancellationToken cancellationToken)
    {
        using var scope = scopes.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<PeopleWriteDbContext>().AuthenticatedIdentities
            .AsNoTracking()
            .Select(identity => identity.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }
}