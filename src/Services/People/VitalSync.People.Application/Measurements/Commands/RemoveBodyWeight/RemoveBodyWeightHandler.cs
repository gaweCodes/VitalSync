using VitalSync.People.Domain.Measurements;
using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Measurements.Commands.RemoveBodyWeight;

public sealed class RemoveBodyWeightHandler(IRepository<MeasurementHistory, PersonId> repository)
    : ICommandHandler<RemoveBodyWeightCommand>
{
    public async Task<Result> HandleAsync(RemoveBodyWeightCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var history = await repository.GetByIdAsync(command.PersonId, cancellationToken).ConfigureAwait(false);
        if (history is null)
        {
            return MeasurementFailures.NotFound(command.PersonId);
        }

        history.RemoveBodyWeight(command.Day);

        return Result.Success();
    }
}
