using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Persons.Commands.AddPseudonymToPerson;

public sealed class AddPseudonymToPersonHandler(IRepository<Person, PersonId> repository)
    : ICommandHandler<AddPseudonymToPersonCommand>
{
    public async Task<Result> HandleAsync(AddPseudonymToPersonCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var person = await repository.GetByIdAsync(command.PersonId, cancellationToken).ConfigureAwait(false);
        person?.AddPseudonym(command.Pseudonym);

        return Result.Success();
    }
}
