using Microsoft.EntityFrameworkCore;
using VitalSync.People.Infrastructure.Measurements.ReadModels;
using VitalSync.People.Infrastructure.Persons.ReadModels;
using VitalSync.People.Infrastructure.ProfilePictures.ReadModels;

namespace VitalSync.People.Infrastructure.Persistence;

public sealed class PeopleReadDbContext(DbContextOptions<PeopleReadDbContext> options) : DbContext(options)
{
    internal DbSet<ProfileRow> Profiles => Set<ProfileRow>();

    internal DbSet<PreferencesRow> Preferences => Set<PreferencesRow>();

    internal DbSet<ProfilePictureRow> ProfilePictures => Set<ProfilePictureRow>();

    internal DbSet<MeasurementHistoryRow> MeasurementHistories => Set<MeasurementHistoryRow>();

    internal DbSet<MeasurementEntryRow> MeasurementEntries => Set<MeasurementEntryRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.ApplyConfiguration(new ProfileRowConfiguration());
        modelBuilder.ApplyConfiguration(new PreferencesRowConfiguration());
        modelBuilder.ApplyConfiguration(new ProfilePictureRowConfiguration());
        modelBuilder.ApplyConfiguration(new MeasurementHistoryRowConfiguration());
        modelBuilder.ApplyConfiguration(new MeasurementEntryRowConfiguration());
    }
}