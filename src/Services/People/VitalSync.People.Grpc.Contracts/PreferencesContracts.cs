using ProtoBuf;
using ProtoBuf.Grpc;
using ProtoBuf.Grpc.Configuration;

namespace VitalSync.People.Grpc.Contracts;

[Service]
public interface IPreferencesService
{
    ValueTask<PreferencesReply> GetAsync(GetPreferencesRequest request, CallContext context = default);

    ValueTask<SetPreferencesReply> SetAsync(SetPreferencesRequest request, CallContext context = default);

    ValueTask<TimeZonesReply> GetTimeZonesAsync(GetTimeZonesRequest request, CallContext context = default);
}

[ProtoContract]
public sealed class GetPreferencesRequest
{
    [ProtoMember(1)]
    public string PersonId { get; set; } = string.Empty;
}

[ProtoContract]
public sealed class PreferencesReply
{
    [ProtoMember(1)]
    public string TimeZone { get; set; } = string.Empty;

    [ProtoMember(2)]
    public FirstDayOfWeek FirstDayOfWeek { get; set; }
}

[ProtoContract]
public sealed class SetPreferencesRequest
{
    [ProtoMember(1)]
    public string PersonId { get; set; } = string.Empty;

    [ProtoMember(2)]
    public string TimeZone { get; set; } = string.Empty;

    [ProtoMember(3)]
    public FirstDayOfWeek FirstDayOfWeek { get; set; }
}

[ProtoContract]
public sealed class SetPreferencesReply
{
}

[ProtoContract]
public sealed class GetTimeZonesRequest
{
}

[ProtoContract]
public sealed class TimeZonesReply
{
    [ProtoMember(1)]
    public IList<TimeZoneEntry> TimeZones { get; } = [];
}

[ProtoContract]
public sealed class TimeZoneEntry
{
    [ProtoMember(1)]
    public string Id { get; set; } = string.Empty;

    [ProtoMember(2)]
    public IList<string> Aliases { get; } = [];
}

[ProtoContract]
public enum FirstDayOfWeek
{
    Unspecified = 0,
    Monday = 1,
    Tuesday = 2,
    Wednesday = 3,
    Thursday = 4,
    Friday = 5,
    Saturday = 6,
    Sunday = 7,
}
