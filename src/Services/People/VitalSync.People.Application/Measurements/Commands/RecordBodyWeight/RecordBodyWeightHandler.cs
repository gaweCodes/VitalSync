using VitalSync.People.Domain.Measurements;
using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Measurements.Commands.RecordBodyWeight;

public sealed class RecordBodyWeightHandler(IRepository<MeasurementHistory, PersonId> repository, RecordedDays recordedDays)
    : ICommandHandler<RecordBodyWeightCommand>
{
    public async Task<Result> HandleAsync(RecordBodyWeightCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var value = BodyWeight.FromKilograms(command.Kilograms);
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
