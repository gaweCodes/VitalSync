using VitalSync.People.Application.ProfilePictures.Commands.DeleteProfilePicture;
using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.ProfilePictures.Policies;

public sealed class DeleteProfilePictureOfRemovedPerson : IDomainEventPolicy<PersonRemoved>
{
    public IEnumerable<ICommand> Decide(PersonRemoved domainEvent, DomainEventMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);

        return [new DeleteProfilePictureCommand(domainEvent.PersonId)];
    }
}
