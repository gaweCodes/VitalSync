namespace VitalSync.People.Application.ProfilePictures.Queries.GetProfilePicture;

public sealed class GetProfilePictureHandler(IProfilePictureStore store)
    : IQueryHandler<GetProfilePictureQuery, ProfilePictureView>
{
    public async Task<Result<ProfilePictureView>> HandleAsync(
        GetProfilePictureQuery query,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var view = await store.FindAsync(query.PersonId, cancellationToken).ConfigureAwait(false);
        return view is null
            ? Failure.NotFound(
                "profile-picture.not_found",
                $"The person with id '{query.PersonId.Value}' has no profile picture.")
            : view;
    }
}
