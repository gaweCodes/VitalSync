using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace VitalSync.People.Infrastructure.Persons.ReadModels;

internal sealed class ProfileRowConfiguration : IEntityTypeConfiguration<ProfileRow>
{
    public void Configure(EntityTypeBuilder<ProfileRow> builder)
    {
        builder.ToTable("profiles");
        builder.HasKey(row => row.PersonId);
        builder.Property(row => row.PersonId).HasColumnName("person_id").ValueGeneratedNever();
        builder.Property(row => row.DisplayName).HasColumnName("display_name");
        builder.Property(row => row.DateOfBirth).HasColumnName("date_of_birth");
        builder.Property(row => row.BiologicalSex).HasColumnName("biological_sex");
        builder.Property(row => row.Version).HasColumnName("version");
    }
}