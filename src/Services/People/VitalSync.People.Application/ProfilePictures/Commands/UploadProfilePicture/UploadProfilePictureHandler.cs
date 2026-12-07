using VitalSync.People.Domain.Persons;
using VitalSync.People.Domain.ProfilePictures;

namespace VitalSync.People.Application.ProfilePictures.Commands.UploadProfilePicture;

public sealed class UploadProfilePictureHandler(
    IRepository<ProfilePicture, PersonId> repository,
    IProfilePictureProcessor processor)
    : ICommandHandler<UploadProfilePictureCommand>
{
    public const int StoredMaxSideInPixels = 512;

    public async Task<Result> HandleAsync(UploadProfilePictureCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var inspected = processor.Inspect(command.Image);
        if (inspected is null)
        {
            return Failure.Validation(
                "profile-picture.format-unsupported",
                "A profile picture must be a JPEG, PNG or WebP image.");
        }

        var upload = ProfilePictureUpload.From(
            inspected.Format,
            command.Image.Length,
            inspected.WidthInPixels,
            inspected.HeightInPixels);
        var reencoded = processor.Reencode(command.Image, upload.Format, StoredMaxSideInPixels);
        var pictureId = ProfilePictureId.New();

        var picture = await repository.GetByIdAsync(command.PersonId, cancellationToken).ConfigureAwait(false);
        if (picture is null)
        {
            await repository.AddAsync(
                    ProfilePicture.Upload(command.PersonId, pictureId, reencoded.Format, reencoded.Image),
                    cancellationToken)
                .ConfigureAwait(false);
        }
        else
        {
            picture.Replace(pictureId, reencoded.Format, reencoded.Image);
        }

        return Result.Success();
    }
}
