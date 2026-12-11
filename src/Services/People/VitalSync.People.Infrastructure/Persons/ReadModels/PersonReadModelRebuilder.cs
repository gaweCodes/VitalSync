using GaWeCodes.Thessera.Application.ReadModels;
using GaWeCodes.Thessera.Domain.Aggregates;
using GaWeCodes.Thessera.Persistence.EfCore.Postgres.ReadModels;
using VitalSync.People.Domain.Persons;
using VitalSync.People.Infrastructure.Persistence;

namespace VitalSync.People.Infrastructure.Persons.ReadModels;

internal sealed class PersonReadModelRebuilder(PeopleReadDbContext context) : IStagedReadModelRebuilder<Person, PersonId>
{
    private readonly PostgresShadowTable<PeopleReadDbContext, ProfileRow> _profiles = new(context);
    private readonly PostgresShadowTable<PeopleReadDbContext, PreferencesRow> _preferences = new(context);

    public async Task BeginAsync(CancellationToken cancellationToken)
    {
        await _profiles.BeginAsync(cancellationToken).ConfigureAwait(false);
        await _preferences.BeginAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task RebuildAsync(Person aggregate, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(aggregate);

        var version = ((IStateOwner)aggregate).Version;
        await _profiles.WriteAsync(
            [
                new ProfileRow
                {
                    PersonId = aggregate.Id.Value,
                    DisplayName = aggregate.DisplayName,
                    DateOfBirth = aggregate.DateOfBirth,
                    BiologicalSex = aggregate.BiologicalSex,
                    Version = version,
                },
            ],
            cancellationToken).ConfigureAwait(false);
        await _preferences.WriteAsync(
            [
                new PreferencesRow
                {
                    PersonId = aggregate.Id.Value,
                    TimeZone = aggregate.TimeZone,
                    FirstDayOfWeek = aggregate.FirstDayOfWeek,
                    Version = version,
                },
            ],
            cancellationToken).ConfigureAwait(false);
    }

    public async Task SwapAsync(CancellationToken cancellationToken)
    {
        await _profiles.SwapAsync(cancellationToken).ConfigureAwait(false);
        await _preferences.SwapAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task AbortAsync(CancellationToken cancellationToken)
    {
        await _profiles.AbortAsync(cancellationToken).ConfigureAwait(false);
        await _preferences.AbortAsync(cancellationToken).ConfigureAwait(false);
    }
}