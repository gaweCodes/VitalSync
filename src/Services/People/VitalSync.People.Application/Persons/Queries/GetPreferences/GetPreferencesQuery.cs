using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Persons.Queries.GetPreferences;

public sealed record GetPreferencesQuery(PersonId PersonId) : IQuery<PreferencesView>;
