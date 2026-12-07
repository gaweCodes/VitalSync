using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Persons.Commands.RemovePerson;

public sealed class RemovePersonHandler(IRepository<Person, PersonId> repository) : ICommandHandler<RemovePersonCommand>
{
    public async Task<Result> HandleAsync(RemovePersonCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var person = await repository.GetByIdAsync(command.PersonId, cancellationToken).ConfigureAwait(false);
        if (person is null)
        {
            return Result.Success();
        }

        person.Remove();
        await repository.RemoveAsync(person, cancellationToken).ConfigureAwait(false);

        return Result.Success();
    }
}
