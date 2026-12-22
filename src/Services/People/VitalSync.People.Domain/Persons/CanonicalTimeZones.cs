using System.Collections.Frozen;
using NodaTime.TimeZones;

namespace VitalSync.People.Domain.Persons;

public static class CanonicalTimeZones
{
    private static readonly FrozenDictionary<string, CanonicalTimeZone> ById = Load();

    public static IReadOnlyList<CanonicalTimeZone> All { get; } =
        [.. ById.Values.OrderBy(zone => zone.Id, StringComparer.Ordinal)];

    public static bool Contains(string? id) => id is not null && ById.ContainsKey(id);

    private static FrozenDictionary<string, CanonicalTimeZone> Load()
    {
        var source = TzdbDateTimeZoneSource.Default;
        var locations = source.ZoneLocations
            ?? throw new InvalidOperationException("The time zone database carries no zone locations.");
        var ids = locations.Select(location => location.ZoneId).ToHashSet(StringComparer.Ordinal);
        var aliases = source.CanonicalIdMap
            .Where(pair => !ids.Contains(pair.Key) && ids.Contains(pair.Value))
            .ToLookup(pair => pair.Value, pair => pair.Key, StringComparer.Ordinal);

        return ids.ToFrozenDictionary(
            id => id,
            id => new CanonicalTimeZone(id, [.. aliases[id].Order(StringComparer.Ordinal)]),
            StringComparer.Ordinal);
    }
}
