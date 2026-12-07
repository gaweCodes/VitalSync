using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.ProfilePictures.Commands.DeleteProfilePicture;

public sealed record DeleteProfilePictureCommand(PersonId PersonId) : ICommand;
