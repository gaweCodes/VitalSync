using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Persons.Commands.CreatePerson;

public sealed class CreatePersonHandler(IRepository<Person, PersonId> repository) : ICommandHandler<CreatePersonCommand>
{
    public async Task<Result> HandleAsync(CreatePersonCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var existing = await repository.GetByIdAsync(command.PersonId, cancellationToken).ConfigureAwait(false);
        if (existing is not null)
        {
            return Result.Success();
        }

        var person = Person.Create(command.PersonId, DisplayName.From(command.DisplayName), command.Pseudonym);
        await repository.AddAsync(person, cancellationToken).ConfigureAwait(false);

        return Result.Success();
    }
}
