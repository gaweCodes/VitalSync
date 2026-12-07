using VitalSync.People.Application.Measurements.Commands.RemoveMeasurementHistory;
using VitalSync.People.Application.Measurements.Policies;
using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Tests.Measurements.Policies;

public sealed class RemoveMeasurementHistoryOfRemovedPersonTests
{
    [Fact]
    public void A_removed_person_has_its_measurement_history_removed()
    {
        var personId = PersonId.New();

        var commands = new RemoveMeasurementHistoryOfRemovedPerson().Decide(
            new PersonRemoved(personId, []),
            Metadata.Any);

        Assert.Equal(new RemoveMeasurementHistoryCommand(personId), Assert.Single(commands));
    }
}
