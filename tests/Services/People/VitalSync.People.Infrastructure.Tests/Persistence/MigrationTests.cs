using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VitalSync.People.Infrastructure.Persistence;

namespace VitalSync.People.Infrastructure.Tests.Persistence;

[Collection(SharedPeopleService.Name)]
public sealed class MigrationTests(PeopleService service)
{
    [Fact]
    public void The_migrations_match_the_write_model()
    {
        Assert.SkipWhen(service.SkipReason is not null, service.SkipReason ?? string.Empty);
        using var scope = service.Services.CreateScope();

        Assert.False(scope.ServiceProvider.GetRequiredService<PeopleWriteDbContext>().Database.HasPendingModelChanges());
    }

    [Fact]
    public void The_migrations_match_the_read_model()
    {
        Assert.SkipWhen(service.SkipReason is not null, service.SkipReason ?? string.Empty);
        using var scope = service.Services.CreateScope();

        Assert.False(scope.ServiceProvider.GetRequiredService<PeopleReadDbContext>().Database.HasPendingModelChanges());
    }
}
