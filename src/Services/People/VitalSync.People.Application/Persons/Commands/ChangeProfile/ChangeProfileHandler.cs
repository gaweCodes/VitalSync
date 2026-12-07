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
            ? DateOfBirth.From(value, Today(person.TimeZone))
            : null;
        person.ChangeProfile(displayName, dateOfBirth, command.BiologicalSex);

        return Result.Success();
    }

    private DateOnly Today(string timeZone)
    {
        var now = TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), TimeZoneInfo.FindSystemTimeZoneById(timeZone));
        return DateOnly.FromDateTime(now.DateTime);
    }
}
