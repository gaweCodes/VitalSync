namespace VitalSync.People.Infrastructure.Tests;

[CollectionDefinition(Name)]
public sealed class SharedPeopleService : ICollectionFixture<PeopleService>
{
    public const string Name = "People service";
}
