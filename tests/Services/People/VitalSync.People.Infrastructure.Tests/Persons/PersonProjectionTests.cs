using GaWeCodes.Thessera.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VitalSync.People.Domain.Identities;
using VitalSync.People.Domain.Persons;
using VitalSync.People.Infrastructure.Persistence;
using VitalSync.People.Infrastructure.Persons.ReadModels;

namespace VitalSync.People.Infrastructure.Tests.Persons;

[Collection(SharedPeopleService.Name)]
public sealed class PersonProjectionTests(PeopleService service)
{
    private static readonly AuthenticatedIdentityKey Pseudonym = new("pseudonym");

    [Fact]
    public async Task A_redelivered_creation_does_not_overwrite_a_later_change()
    {
        Assert.SkipWhen(service.SkipReason is not null, service.SkipReason ?? string.Empty);
        var personId = PersonId.New();
        await ProjectAsync(projection => projection.HandleAsync(new PersonCreated(personId, "Erst", Pseudonym), TestMetadata.For<Person>(personId, 1), Token));
        await ProjectAsync(projection => projection.HandleAsync(new ProfileChanged(personId, "Spaeter", null, null), TestMetadata.For<Person>(personId, 2), Token));

        await ProjectAsync(projection => projection.HandleAsync(new PersonCreated(personId, "Erst", Pseudonym), TestMetadata.For<Person>(personId, 1), Token));

        var row = await FindProfileAsync(personId);
        Assert.Equal("Spaeter", row?.DisplayName);
        Assert.Equal(2, row?.Version);
    }

    [Fact]
    public async Task A_stale_change_is_skipped()
    {
        Assert.SkipWhen(service.SkipReason is not null, service.SkipReason ?? string.Empty);
        var personId = PersonId.New();
        await ProjectAsync(projection => projection.HandleAsync(new PersonCreated(personId, "Erst", Pseudonym), TestMetadata.For<Person>(personId, 1), Token));
        await ProjectAsync(projection => projection.HandleAsync(new ProfileChanged(personId, "Neu", null, null), TestMetadata.For<Person>(personId, 3), Token));

        await ProjectAsync(projection => projection.HandleAsync(new ProfileChanged(personId, "Alt", null, null), TestMetadata.For<Person>(personId, 2), Token));
        await ProjectAsync(projection => projection.HandleAsync(new ProfileChanged(personId, "Nochmals", null, null), TestMetadata.For<Person>(personId, 3), Token));

        Assert.Equal("Neu", (await FindProfileAsync(personId))?.DisplayName);
    }

    [Fact]
    public async Task A_change_arriving_after_the_removal_does_not_bring_the_profile_back()
    {
        Assert.SkipWhen(service.SkipReason is not null, service.SkipReason ?? string.Empty);
        var personId = PersonId.New();
        await ProjectAsync(projection => projection.HandleAsync(new PersonCreated(personId, "Erst", Pseudonym), TestMetadata.For<Person>(personId, 1), Token));
        await ProjectAsync(projection => projection.HandleAsync(new PersonRemoved(personId, [Pseudonym]), TestMetadata.For<Person>(personId, 3), Token));

        await ProjectAsync(projection => projection.HandleAsync(new ProfileChanged(personId, "Zu spaet", null, null), TestMetadata.For<Person>(personId, 2), Token));

        Assert.Null(await FindProfileAsync(personId));
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private async Task ProjectAsync(Func<ProfileProjection, Task> project)
    {
        using var scope = service.Services.CreateScope();
        await project(new ProfileProjection(scope.ServiceProvider.GetRequiredService<PeopleReadDbContext>()));
    }

    private Task<ProfileRow?> FindProfileAsync(PersonId personId) =>
        service.ReadAsync(context => context.Profiles.AsNoTracking().SingleOrDefaultAsync(row => row.PersonId == personId.Value, Token));
}