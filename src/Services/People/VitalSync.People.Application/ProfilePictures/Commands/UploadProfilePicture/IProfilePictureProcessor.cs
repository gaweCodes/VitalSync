using VitalSync.People.Domain.ProfilePictures;

namespace VitalSync.People.Application.ProfilePictures.Commands.UploadProfilePicture;

public interface IProfilePictureProcessor
{
    InspectedProfilePicture? Inspect(ReadOnlyMemory<byte> image);

    ReencodedProfilePicture Reencode(ReadOnlyMemory<byte> image, ProfilePictureFormat format, int maxSideInPixels);
}
