using GaWeCodes.Thessera.Application.DomainEvents;

namespace VitalSync.People.Application.Tests;

internal static class Metadata
{
    public static DomainEventMetadata Any { get; } =
        new(Guid.NewGuid(), "aggregate", "id", 1, DateTimeOffset.UnixEpoch);
}
