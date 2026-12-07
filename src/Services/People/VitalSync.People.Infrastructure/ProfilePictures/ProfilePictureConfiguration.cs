using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VitalSync.People.Domain.ProfilePictures;

namespace VitalSync.People.Infrastructure.ProfilePictures;

internal sealed class ProfilePictureConfiguration : IEntityTypeConfiguration<ProfilePictureState>
{
    public void Configure(EntityTypeBuilder<ProfilePictureState> builder)
    {
        builder.ToTable("profile_pictures");
        builder.HasKey(state => state.Id);
        builder.Property(state => state.Id).HasColumnName("id");
        builder.Property(state => state.PictureId).HasColumnName("picture_id");
        builder.Property(state => state.Format).HasColumnName("format");
        builder.Property(state => state.Image).HasColumnName("image");
        builder.Property(state => state.Version).HasColumnName("version").IsConcurrencyToken();
    }
}
