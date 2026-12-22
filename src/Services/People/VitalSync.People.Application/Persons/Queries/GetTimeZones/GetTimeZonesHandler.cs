using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Application.Persons.Queries.GetTimeZones;

public sealed class GetTimeZonesHandler : IQueryHandler<GetTimeZonesQuery, IReadOnlyList<TimeZoneView>>
{
    private static readonly IReadOnlyList<TimeZoneView> Views =
        [.. CanonicalTimeZones.All.Select(zone => new TimeZoneView(zone.Id, zone.Aliases))];

    public Task<Result<IReadOnlyList<TimeZoneView>>> HandleAsync(
        GetTimeZonesQuery query,
        CancellationToken cancellationToken) =>
        Task.FromResult(Result.Success(Views));
}
