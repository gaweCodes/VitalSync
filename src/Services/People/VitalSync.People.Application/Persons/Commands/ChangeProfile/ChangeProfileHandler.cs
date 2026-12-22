using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Persons.Commands.ChangeProfile;

public sealed class ChangeProfileHandler(IRepository<Person, PersonId> repository, TimeProvider timeProvider)
    : ICommandHandler<ChangeProfileCommand>
{
    public async Task<Result> HandleAsync(ChangeProfileCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var person = await repository.GetByIdAsync(command.PersonId, cancellationToken).ConfigureAwait(false);
        if (person is null)
        {
            return PersonFailures.NotFound(command.PersonId);
        }

        var displayName = DisplayName.From(command.DisplayName);
        var dateOfBirth = command.DateOfBirth is { } value
            ? DateOfBirth.From(value, TimeZoneCalendar.Today(person.TimeZone, timeProvider.GetUtcNow()))
            : null;
        person.ChangeProfile(displayName, dateOfBirth, command.BiologicalSex);

        return Result.Success();
    }
}
