using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using VitalSync.People.Domain.Identities;
using VitalSync.People.Domain.Persons;
using VitalSync.People.Infrastructure.Identities;
using VitalSync.People.Infrastructure.Persistence;

namespace VitalSync.People.Infrastructure.Tests.Identities;

[Collection(SharedPeopleService.Name)]
public sealed class OrphanedAuthenticatedIdentitySweepTests(PeopleService service)
{
    [Fact]
    public async Task A_sweep_removes_an_identity_whose_person_has_no_key_and_keeps_the_others()
    {
        Assert.SkipWhen(service.SkipReason is not null, service.SkipReason ?? string.Empty);
        var personId = await service.SignInAsync();
        var kept = await PseudonymOfAsync(personId);
        var orphan = await AddOrphanAsync();

        var removed = await service.Services.GetRequiredService<OrphanedAuthenticatedIdentitySweep>()
            .RunAsync(TestContext.Current.CancellationToken);

        Assert.True(removed >= 1);
        Assert.False(await ExistsAsync(orphan));
        Assert.True(await ExistsAsync(kept));
    }

    [Fact]
    public async Task The_sweep_runs_once_a_day_and_first_after_one_day()
    {
        Assert.SkipWhen(service.SkipReason is not null, service.SkipReason ?? string.Empty);
        var clock = new FakeTimeProvider();
        using var sweepService = new OrphanedAuthenticatedIdentitySweepService(
            service.Services.GetRequiredService<OrphanedAuthenticatedIdentitySweep>(),
            clock,
            NullLogger<OrphanedAuthenticatedIdentitySweepService>.Instance);
        await sweepService.StartAsync(TestContext.Current.CancellationToken);
        var first = await AddOrphanAsync();

        clock.Advance(OrphanedAuthenticatedIdentitySweepService.Interval - TimeSpan.FromMinutes(1));
        await Task.Delay(TimeSpan.FromMilliseconds(500), TestContext.Current.CancellationToken);
        Assert.True(await ExistsAsync(first));

        clock.Advance(TimeSpan.FromMinutes(1));
        await WaitUntilRemovedAsync(first);

        var second = await AddOrphanAsync();
        clock.Advance(OrphanedAuthenticatedIdentitySweepService.Interval);
        await WaitUntilRemovedAsync(second);

        await sweepService.StopAsync(TestContext.Current.CancellationToken);
    }

    private async Task<AuthenticatedIdentityKey> AddOrphanAsync()
    {
        var pseudonym = new AuthenticatedIdentityKey($"orphan-{Guid.NewGuid():N}");
        using var scope = service.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<PeopleWriteDbContext>();
        context.AuthenticatedIdentities.Add(new AuthenticatedIdentityState(pseudonym, PersonId.New()));
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        return pseudonym;
    }

    private async Task<AuthenticatedIdentityKey> PseudonymOfAsync(PersonId personId)
    {
        using var scope = service.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<PeopleWriteDbContext>().AuthenticatedIdentities
            .Where(identity => identity.PersonId == personId)
            .Select(identity => identity.Id)
            .SingleAsync(TestContext.Current.CancellationToken);
    }

    private async Task<bool> ExistsAsync(AuthenticatedIdentityKey pseudonym)
    {
        using var scope = service.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<PeopleWriteDbContext>().AuthenticatedIdentities
            .AnyAsync(identity => identity.Id == pseudonym, TestContext.Current.CancellationToken);
    }

    private async Task WaitUntilRemovedAsync(AuthenticatedIdentityKey pseudonym)
    {
        var deadline = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(30);
        while (await ExistsAsync(pseudonym))
        {
            if (DateTimeOffset.UtcNow > deadline)
            {
                Assert.Fail($"{pseudonym} was not swept.");
            }

            await Task.Delay(TimeSpan.FromMilliseconds(100), TestContext.Current.CancellationToken);
        }
    }
}