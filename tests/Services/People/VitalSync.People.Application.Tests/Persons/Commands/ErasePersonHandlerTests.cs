using GaWeCodes.Thessera.Application.Privacy;
using GaWeCodes.Thessera.Domain.Entities;
using NSubstitute;
using VitalSync.People.Application.Persons.Commands.ErasePerson;
using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Tests.Persons.Commands;

public sealed class ErasePersonHandlerTests
{
    [Fact]
    public async Task Erasing_a_person_erases_the_key_of_the_person()
    {
        var eraser = Substitute.For<IDataSubjectEraser>();
        var personId = PersonId.New();

        var result = await new ErasePersonHandler(eraser).HandleAsync(
            new ErasePersonCommand(personId),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        await eraser.Received(1).EraseAsync(
            Arg.Is<IEntityKey>(key => key.Equals(personId)),
            Arg.Any<CancellationToken>());
    }
}
