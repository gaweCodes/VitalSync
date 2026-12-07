using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace VitalSync.People.Infrastructure.Measurements.ReadModels;

internal sealed class MeasurementEntryRowConfiguration : IEntityTypeConfiguration<MeasurementEntryRow>
{
    public void Configure(EntityTypeBuilder<MeasurementEntryRow> builder)
    {
        builder.ToTable("measurement_entries");
        builder.HasKey(row => new { row.PersonId, row.Kind, row.Day });
        builder.Property(row => row.PersonId).HasColumnName("person_id");
        builder.Property(row => row.Kind).HasColumnName("kind");
        builder.Property(row => row.Day).HasColumnName("day");
        builder.Property(row => row.Value).HasColumnName("value");
        builder.Property(row => row.RecordedAt).HasColumnName("recorded_at");
    }
}