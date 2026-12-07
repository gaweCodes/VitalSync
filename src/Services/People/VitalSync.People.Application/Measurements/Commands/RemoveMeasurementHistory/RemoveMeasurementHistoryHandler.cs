using VitalSync.People.Domain.Measurements;
using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Measurements.Commands.RemoveMeasurementHistory;

public sealed class RemoveMeasurementHistoryHandler(IRepository<MeasurementHistory, PersonId> repository)
    : ICommandHandler<RemoveMeasurementHistoryCommand>
{
    public async Task<Result> HandleAsync(RemoveMeasurementHistoryCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var history = await repository.GetByIdAsync(command.PersonId, cancellationToken).ConfigureAwait(false);
        if (history is null)
        {
            return Result.Success();
        }

        history.Remove();
        await repository.RemoveAsync(history, cancellationToken).ConfigureAwait(false);

        return Result.Success();
    }
}
