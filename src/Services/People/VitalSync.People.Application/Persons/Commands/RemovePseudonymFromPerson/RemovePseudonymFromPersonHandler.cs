using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Persons.Commands.RemovePseudonymFromPerson;

public sealed class RemovePseudonymFromPersonHandler(IRepository<Person, PersonId> repository)
    : ICommandHandler<RemovePseudonymFromPersonCommand>
{
    public async Task<Result> HandleAsync(RemovePseudonymFromPersonCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var person = await repository.GetByIdAsync(command.PersonId, cancellationToken).ConfigureAwait(false);
        person?.RemovePseudonym(command.Pseudonym);

        return Result.Success();
    }
}
