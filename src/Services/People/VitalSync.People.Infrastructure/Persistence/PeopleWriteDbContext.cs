using GaWeCodes.Thessera.Persistence.EfCore;
using GaWeCodes.Thessera.Persistence.EfCore.StateStored;
using Microsoft.EntityFrameworkCore;
using VitalSync.People.Domain.Identities;
using VitalSync.People.Domain.Persons;
using VitalSync.People.Domain.ProfilePictures;
using VitalSync.People.Infrastructure.Identities;
using VitalSync.People.Infrastructure.Persons;
using VitalSync.People.Infrastructure.ProfilePictures;

namespace VitalSync.People.Infrastructure.Persistence;

public sealed class PeopleWriteDbContext(DbContextOptions<PeopleWriteDbContext> options) : DbContext(options)
{
    public DbSet<PersonState> Persons => Set<PersonState>();

    public DbSet<AuthenticatedIdentityState> AuthenticatedIdentities => Set<AuthenticatedIdentityState>();

    public DbSet<ProfilePictureState> ProfilePictures => Set<ProfilePictureState>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.ApplyConfiguration(new PersonConfiguration());
        modelBuilder.ApplyConfiguration(new AuthenticatedIdentityConfiguration());
        modelBuilder.ApplyConfiguration(new ProfilePictureConfiguration());

        modelBuilder.MapThesseraProcessedCommands();
        modelBuilder.ApplyEntityKeyConversions();
    }
}
