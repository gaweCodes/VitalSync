using VitalSync.People.Domain.Measurements;
using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Measurements.Commands.RecordDailyActivityLevel;

public sealed class RecordDailyActivityLevelHandler(IRepository<MeasurementHistory, PersonId> repository, RecordedDays recordedDays)
    : ICommandHandler<RecordDailyActivityLevelCommand>
{
    public async Task<Result> HandleAsync(RecordDailyActivityLevelCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var value = command.Level;
        var day = await recordedDays.OnAsync(command.PersonId, command.Day, cancellationToken).ConfigureAwait(false);
        var history = await repository.GetByIdAsync(command.PersonId, cancellationToken).ConfigureAwait(false);
        if (history is null)
        {
            await repository.AddAsync(MeasurementHistory.StartWith(command.PersonId, day, value), cancellationToken)
                .ConfigureAwait(false);
        }
        else
        {
            history.Record(day, value);
        }

        return Result.Success();
    }
}
