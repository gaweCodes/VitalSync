using VitalSync.People.Domain.Measurements;
using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Measurements.Commands.RecordDailyActivityLevel;

public sealed class RecordDailyActivityLevelHandler(IRepository<MeasurementHistory, PersonId> repository, PersonCalendars calendars)
    : ICommandHandler<RecordDailyActivityLevelCommand, RecordMeasurementResult>
{
    public async Task<Result<RecordMeasurementResult>> HandleAsync(
        RecordDailyActivityLevelCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var value = command.Level;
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

        var recordedAt = history.DailyActivityLevels[day.Day].RecordedAt;
        return new RecordMeasurementResult(day.Day, calendar.LocalDateTime(recordedAt));
    }
}
