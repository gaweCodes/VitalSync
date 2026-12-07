using System.Diagnostics.CodeAnalysis;
using VitalSync.People.Domain.ProfilePictures;

namespace VitalSync.People.Infrastructure.ProfilePictures.ReadModels;

internal sealed class ProfilePictureRow
{
    public Guid PersonId { get; init; }

    public Guid PictureId { get; set; }

    public ProfilePictureFormat Format { get; set; }

    [SuppressMessage(
        "Performance",
        "CA1819:Properties should not return arrays",
        Justification = "EF Core maps a bytea column to a byte array.")]
    public byte[] Image { get; set; } = [];

    public long Version { get; set; }
}