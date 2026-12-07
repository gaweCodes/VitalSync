using VitalSync.People.Domain.Persons;
using VitalSync.People.Domain.ProfilePictures;

namespace VitalSync.People.Application.ProfilePictures.Commands.DeleteProfilePicture;

public sealed class DeleteProfilePictureHandler(IRepository<ProfilePicture, PersonId> repository)
    : ICommandHandler<DeleteProfilePictureCommand>
{
    public async Task<Result> HandleAsync(DeleteProfilePictureCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var picture = await repository.GetByIdAsync(command.PersonId, cancellationToken).ConfigureAwait(false);
        if (picture is null)
        {
            return Result.Success();
        }

        picture.Delete();
        await repository.RemoveAsync(picture, cancellationToken).ConfigureAwait(false);

        return Result.Success();
    }
}
