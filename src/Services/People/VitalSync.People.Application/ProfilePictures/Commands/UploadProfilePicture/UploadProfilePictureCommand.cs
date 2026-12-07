using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.ProfilePictures.Commands.UploadProfilePicture;

public sealed record UploadProfilePictureCommand(PersonId PersonId, ReadOnlyMemory<byte> Image) : ICommand;
