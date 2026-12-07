using VitalSync.People.Domain.ProfilePictures;

namespace VitalSync.People.Application.ProfilePictures.Queries.GetProfilePicture;

public sealed record ProfilePictureView(ReadOnlyMemory<byte> Image, ProfilePictureFormat Format, Guid Version);
