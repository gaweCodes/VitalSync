using System.Diagnostics.CodeAnalysis;
using GaWeCodes.Thessera.Domain.Aggregates;
using GaWeCodes.Thessera.Domain.Events;
using GaWeCodes.Thessera.Domain.Privacy;
using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Domain.ProfilePictures;

public sealed record ProfilePictureState(
    [property: DataSubject] PersonId Id,
    Guid PictureId,
    ProfilePictureFormat Format,
    byte[]? Image)
    : AggregateState<ProfilePictureState, PersonId>
{
    [PersonalData]
    [SuppressMessage(
        "Performance",
        "CA1819:Properties should not return arrays",
        Justification = "Thessera maps a marked binary column of a state-stored aggregate from a byte array.")]
    public byte[]? Image { get; init; } = Image;

    public static ProfilePictureState Empty => new(default, Guid.Empty, ProfilePictureFormat.Jpeg, null);

    public override ProfilePictureState Apply(IDomainEvent domainEvent) => domainEvent switch
    {
        ProfilePictureUploaded uploaded => this with
        {
            Id = uploaded.PersonId,
            PictureId = uploaded.PictureId,
            Format = uploaded.Format,
            Image = uploaded.Image.ToArray(),
        },
        ProfilePictureDeleted => this,
        _ => this,
    };
}
