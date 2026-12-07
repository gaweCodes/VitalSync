using VitalSync.People.Domain.Measurements;
using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Measurements.Commands.RemoveDailyActivityLevel;

public sealed class RemoveDailyActivityLevelHandler(IRepository<MeasurementHistory, PersonId> repository)
    : ICommandHandler<RemoveDailyActivityLevelCommand>
{
    public async Task<Result> HandleAsync(RemoveDailyActivityLevelCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var history = await repository.GetByIdAsync(command.PersonId, cancellationToken).ConfigureAwait(false);
        if (history is null)
        {
            return MeasurementFailures.NotFound(command.PersonId);
        }

        history.RemoveDailyActivityLevel(command.Day);

        return Result.Success();
    }
}
