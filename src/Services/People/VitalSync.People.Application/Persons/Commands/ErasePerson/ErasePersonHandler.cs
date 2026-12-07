using GaWeCodes.Thessera.Application.Privacy;

namespace VitalSync.People.Application.Persons.Commands.ErasePerson;

public sealed class ErasePersonHandler(IDataSubjectEraser eraser) : ICommandHandler<ErasePersonCommand>
{
    public async Task<Result> HandleAsync(ErasePersonCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        await eraser.EraseAsync(command.PersonId, cancellationToken).ConfigureAwait(false);

        return Result.Success();
    }
}
