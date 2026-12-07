using VitalSync.People.Domain.Measurements;
using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Measurements.Commands.RecordHeight;

public sealed class RecordHeightHandler(IRepository<MeasurementHistory, PersonId> repository, RecordedDays recordedDays)
    : ICommandHandler<RecordHeightCommand>
{
    public async Task<Result> HandleAsync(RecordHeightCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var value = Height.FromCentimetres(command.Centimetres);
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
