using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace VitalSync.People.Infrastructure.Persons.ReadModels;

internal sealed class PreferencesRowConfiguration : IEntityTypeConfiguration<PreferencesRow>
{
    public void Configure(EntityTypeBuilder<PreferencesRow> builder)
    {
        builder.ToTable("preferences");
        builder.HasKey(row => row.PersonId);
        builder.Property(row => row.PersonId).HasColumnName("person_id").ValueGeneratedNever();
        builder.Property(row => row.TimeZone).HasColumnName("time_zone");
        builder.Property(row => row.FirstDayOfWeek).HasColumnName("first_day_of_week");
        builder.Property(row => row.Version).HasColumnName("version");
    }
}