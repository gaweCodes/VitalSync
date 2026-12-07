namespace VitalSync.People.Application.Persons.Queries.GetPreferences;

public sealed class GetPreferencesHandler(IPreferencesStore store) : IQueryHandler<GetPreferencesQuery, PreferencesView>
{
    public async Task<Result<PreferencesView>> HandleAsync(GetPreferencesQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var view = await store.FindAsync(query.PersonId, cancellationToken).ConfigureAwait(false);
        return view is null ? PersonFailures.NotFound(query.PersonId) : view;
    }
}
