using GaWeCodes.Thessera.Application.ReadModels;
using GaWeCodes.Thessera.Domain.Aggregates;
using GaWeCodes.Thessera.Persistence.EfCore.Postgres.ReadModels;
using VitalSync.People.Domain.Persons;
using VitalSync.People.Domain.ProfilePictures;
using VitalSync.People.Infrastructure.Persistence;

namespace VitalSync.People.Infrastructure.ProfilePictures.ReadModels;

internal sealed class ProfilePictureReadModelRebuilder(PeopleReadDbContext context)
    : IStagedReadModelRebuilder<ProfilePicture, PersonId>
{
    private readonly PostgresShadowTable<PeopleReadDbContext, ProfilePictureRow> _pictures = new(context);

    public Task BeginAsync(CancellationToken cancellationToken) => _pictures.BeginAsync(cancellationToken);

    public Task RebuildAsync(ProfilePicture aggregate, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(aggregate);

        return _pictures.WriteAsync(
            [
                new ProfilePictureRow
                {
                    PersonId = aggregate.Id.Value,
                    PictureId = aggregate.PictureId.Value,
                    Format = aggregate.Format,
                    Image = aggregate.Image.ToArray(),
                    Version = ((IStateOwner)aggregate).Version,
                },
            ],
            cancellationToken);
    }

    public Task SwapAsync(CancellationToken cancellationToken) => _pictures.SwapAsync(cancellationToken);

    public Task AbortAsync(CancellationToken cancellationToken) => _pictures.AbortAsync(cancellationToken);
}