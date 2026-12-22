using VitalSync.People.Domain.Measurements;
using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Measurements.Commands.RecordBodyWeight;

public sealed class RecordBodyWeightHandler(IRepository<MeasurementHistory, PersonId> repository, PersonCalendars calendars)
    : ICommandHandler<RecordBodyWeightCommand, RecordMeasurementResult>
{
    public async Task<Result<RecordMeasurementResult>> HandleAsync(
        RecordBodyWeightCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var value = BodyWeight.FromKilograms(command.Kilograms);
        var calendar = await calendars.OfAsync(command.PersonId, cancellationToken).ConfigureAwait(false);
        var day = calendar.DayToRecord(command.Day);
        var history = await repository.GetByIdAsync(command.PersonId, cancellationToken).ConfigureAwait(false);
        if (history is null)
        {
            history = MeasurementHistory.StartWith(command.PersonId, day, value);
            await repository.AddAsync(history, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            history.Record(day, value);
        }

        var recordedAt = history.BodyWeights[day.Day].RecordedAt;
        return new RecordMeasurementResult(day.Day, calendar.LocalDateTime(recordedAt));
    }
}
