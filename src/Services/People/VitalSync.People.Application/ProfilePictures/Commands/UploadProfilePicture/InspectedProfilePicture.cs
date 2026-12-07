using VitalSync.People.Domain.ProfilePictures;

namespace VitalSync.People.Application.ProfilePictures.Commands.UploadProfilePicture;

public sealed record InspectedProfilePicture(ProfilePictureFormat Format, int WidthInPixels, int HeightInPixels);
