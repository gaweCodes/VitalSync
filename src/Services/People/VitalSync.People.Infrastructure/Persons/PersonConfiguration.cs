using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VitalSync.People.Domain.Identities;
using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Infrastructure.Persons;

internal sealed class PersonConfiguration : IEntityTypeConfiguration<PersonState>
{
    public void Configure(EntityTypeBuilder<PersonState> builder)
    {
        builder.ToTable("persons");
        builder.HasKey(state => state.Id);
        builder.Property(state => state.Id).HasColumnName("id");
        builder.Property(state => state.DisplayName).HasColumnName("display_name");
        builder.Property(state => state.DateOfBirth).HasColumnName("date_of_birth");
        builder.Property(state => state.BiologicalSex).HasColumnName("biological_sex");
        builder.Property(state => state.TimeZone).HasColumnName("time_zone");
        builder.Property(state => state.FirstDayOfWeek).HasColumnName("first_day_of_week");
        builder.Property(state => state.Pseudonyms)
            .HasColumnName("pseudonyms")
            .HasConversion(
                pseudonyms => pseudonyms.Select(pseudonym => pseudonym.Value).ToArray(),
                values => values.Select(value => new AuthenticatedIdentityKey(value)).ToList(),
                new ValueComparer<IReadOnlyCollection<AuthenticatedIdentityKey>>(
                    (left, right) => left!.SequenceEqual(right!),
                    pseudonyms => pseudonyms.Aggregate(0, (hash, pseudonym) => HashCode.Combine(hash, pseudonym)),
                    pseudonyms => pseudonyms.ToList()));
        builder.Property(state => state.Version).HasColumnName("version").IsConcurrencyToken();
    }
}
