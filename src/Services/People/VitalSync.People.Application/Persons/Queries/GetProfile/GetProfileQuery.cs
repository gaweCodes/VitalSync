using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Persons.Queries.GetProfile;

public sealed record GetProfileQuery(PersonId PersonId) : IQuery<ProfileView>;
