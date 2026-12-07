using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Persons.Commands.ChangeProfile;

public sealed record ChangeProfileCommand(
    PersonId PersonId,
    string DisplayName,
    DateOnly? DateOfBirth,
    BiologicalSex? BiologicalSex) : ICommand;
