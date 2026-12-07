using VitalSync.People.Domain.Measurements;
using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Measurements.Commands.RemoveHeight;

public sealed class RemoveHeightHandler(IRepository<MeasurementHistory, PersonId> repository)
    : ICommandHandler<RemoveHeightCommand>
{
    public async Task<Result> HandleAsync(RemoveHeightCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var history = await repository.GetByIdAsync(command.PersonId, cancellationToken).ConfigureAwait(false);
        if (history is null)
        {
            return MeasurementFailures.NotFound(command.PersonId);
        }

        history.RemoveHeight(command.Day);

        return Result.Success();
    }
}
