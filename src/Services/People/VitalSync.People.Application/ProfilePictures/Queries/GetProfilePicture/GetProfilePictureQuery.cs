using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.ProfilePictures.Queries.GetProfilePicture;

public sealed record GetProfilePictureQuery(PersonId PersonId) : IQuery<ProfilePictureView>;
