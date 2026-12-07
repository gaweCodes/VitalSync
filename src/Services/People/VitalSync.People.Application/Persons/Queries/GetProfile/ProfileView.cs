using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Persons.Queries.GetProfile;

public sealed record ProfileView(
    string DisplayName,
    DateOnly? DateOfBirth,
    BiologicalSex? BiologicalSex,
    Guid? ProfilePictureVersion);
