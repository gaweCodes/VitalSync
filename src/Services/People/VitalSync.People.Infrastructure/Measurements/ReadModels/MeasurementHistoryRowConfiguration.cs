using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace VitalSync.People.Infrastructure.Measurements.ReadModels;

internal sealed class MeasurementHistoryRowConfiguration : IEntityTypeConfiguration<MeasurementHistoryRow>
{
    public void Configure(EntityTypeBuilder<MeasurementHistoryRow> builder)
    {
        builder.ToTable("measurement_histories");
        builder.HasKey(row => row.PersonId);
        builder.Property(row => row.PersonId).HasColumnName("person_id").ValueGeneratedNever();
        builder.Property(row => row.Version).HasColumnName("version");
    }
}