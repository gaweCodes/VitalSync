namespace VitalSync.People.Application.Persons.Queries.GetProfile;

public sealed class GetProfileHandler(IProfileStore store) : IQueryHandler<GetProfileQuery, ProfileView>
{
    public async Task<Result<ProfileView>> HandleAsync(GetProfileQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var view = await store.FindAsync(query.PersonId, cancellationToken).ConfigureAwait(false);
        return view is null ? PersonFailures.NotFound(query.PersonId) : view;
    }
}
