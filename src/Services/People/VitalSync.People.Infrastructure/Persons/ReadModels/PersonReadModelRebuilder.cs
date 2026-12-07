using GaWeCodes.Thessera.Application.ReadModels;
using GaWeCodes.Thessera.Domain.Aggregates;
using Microsoft.EntityFrameworkCore;
using VitalSync.People.Domain.Persons;
using VitalSync.People.Infrastructure.Persistence;

namespace VitalSync.People.Infrastructure.Persons.ReadModels;

internal sealed class PersonReadModelRebuilder(PeopleReadDbContext context) : IReadModelRebuilder<Person, PersonId>
{
    public async Task ClearAsync(CancellationToken cancellationToken)
    {
        await context.Profiles.ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        await context.Preferences.ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task RebuildAsync(Person aggregate, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(aggregate);

        context.Profiles.Add(new ProfileRow
        {
            PersonId = aggregate.Id.Value,
            DisplayName = aggregate.DisplayName,
            DateOfBirth = aggregate.DateOfBirth,
            BiologicalSex = aggregate.BiologicalSex,
            Version = ((IStateOwner)aggregate).Version,
        });
        context.Preferences.Add(new PreferencesRow
        {
            PersonId = aggregate.Id.Value,
            TimeZone = aggregate.TimeZone,
            FirstDayOfWeek = aggregate.FirstDayOfWeek,
            Version = ((IStateOwner)aggregate).Version,
        });
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}