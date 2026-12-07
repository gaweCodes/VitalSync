using VitalSync.People.Domain.ProfilePictures;

namespace VitalSync.People.Application.ProfilePictures.Commands.UploadProfilePicture;

public sealed record ReencodedProfilePicture(ProfilePictureFormat Format, ReadOnlyMemory<byte> Image);
