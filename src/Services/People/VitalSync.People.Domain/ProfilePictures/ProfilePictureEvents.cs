using GaWeCodes.Thessera.Domain.Events;
using GaWeCodes.Thessera.Domain.Naming;
using GaWeCodes.Thessera.Domain.Privacy;
using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Domain.ProfilePictures;

[EventName("profile-picture-uploaded-v1")]
public sealed record ProfilePictureUploaded(
    [property: DataSubject] PersonId PersonId,
    Guid PictureId,
    ProfilePictureFormat Format,
    [property: PersonalData] ReadOnlyMemory<byte> Image) : DomainEvent;

[EventName("profile-picture-deleted-v1")]
public sealed record ProfilePictureDeleted(PersonId PersonId) : DomainEvent;
