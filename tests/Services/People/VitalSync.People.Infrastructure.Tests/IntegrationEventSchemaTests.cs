using System.Runtime.CompilerServices;
using GaWeCodes.Thessera.Testing;
using VitalSync.People.IntegrationEvents.Persons;

namespace VitalSync.People.Infrastructure.Tests;

public sealed class IntegrationEventSchemaTests
{
    [Fact]
    public void The_published_integration_event_schema_matches_the_approved_snapshot() =>
        PersistedSchema.Verify(ApprovedFilePath(), [typeof(ProfileCreatedIntegrationEvent).Assembly]);

    private static string ApprovedFilePath([CallerFilePath] string testFilePath = "") =>
        Path.Combine(Path.GetDirectoryName(testFilePath)!, "IntegrationEventSchema.approved.txt");
}