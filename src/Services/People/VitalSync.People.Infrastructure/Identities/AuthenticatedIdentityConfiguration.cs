using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VitalSync.People.Domain.Identities;

namespace VitalSync.People.Infrastructure.Identities;

internal sealed class AuthenticatedIdentityConfiguration : IEntityTypeConfiguration<AuthenticatedIdentityState>
{
    public const string Table = "authenticated_identities";

    public const string KeyColumn = "id";

    public void Configure(EntityTypeBuilder<AuthenticatedIdentityState> builder)
    {
        builder.ToTable(Table);
        builder.HasKey(state => state.Id);
        builder.Property(state => state.Id).HasColumnName(KeyColumn);
        builder.Property(state => state.PersonId).HasColumnName("person_id");
        builder.Property(state => state.Version).HasColumnName("version").IsConcurrencyToken();
    }
}
