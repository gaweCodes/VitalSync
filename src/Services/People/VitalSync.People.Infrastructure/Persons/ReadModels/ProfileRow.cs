using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Infrastructure.Persons.ReadModels;

internal sealed class ProfileRow
{
    public Guid PersonId { get; init; }

    public string DisplayName { get; set; } = string.Empty;

    public DateOnly? DateOfBirth { get; set; }

    public BiologicalSex? BiologicalSex { get; set; }

    public long Version { get; set; }
}