using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace VitalSync.People.Infrastructure.ProfilePictures.ReadModels;

internal sealed class ProfilePictureRowConfiguration : IEntityTypeConfiguration<ProfilePictureRow>
{
    public void Configure(EntityTypeBuilder<ProfilePictureRow> builder)
    {
        builder.ToTable("profile_pictures");
        builder.HasKey(row => row.PersonId);
        builder.Property(row => row.PersonId).HasColumnName("person_id").ValueGeneratedNever();
        builder.Property(row => row.PictureId).HasColumnName("picture_id");
        builder.Property(row => row.Format).HasColumnName("format");
        builder.Property(row => row.Image).HasColumnName("image");
        builder.Property(row => row.Version).HasColumnName("version");
    }
}