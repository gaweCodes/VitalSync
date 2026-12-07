using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Persons.Commands.SetPreferences;

public sealed class SetPreferencesHandler(IRepository<Person, PersonId> repository)
    : ICommandHandler<SetPreferencesCommand>
{
    public async Task<Result> HandleAsync(SetPreferencesCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var person = await repository.GetByIdAsync(command.PersonId, cancellationToken).ConfigureAwait(false);
        if (person is null)
        {
            return PersonFailures.NotFound(command.PersonId);
        }

        person.ChangeTimeZone(TimeZoneId.From(command.TimeZone));
        person.ChangeFirstDayOfWeek(command.FirstDayOfWeek);

        return Result.Success();
    }
}
