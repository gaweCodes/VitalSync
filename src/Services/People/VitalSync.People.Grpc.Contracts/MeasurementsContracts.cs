using ProtoBuf;
using ProtoBuf.Grpc;
using ProtoBuf.Grpc.Configuration;

namespace VitalSync.People.Grpc.Contracts;

[Service]
public interface IMeasurementsService
{
    ValueTask<MeasurementHistoryReply> GetHistoryAsync(GetMeasurementHistoryRequest request, CallContext context = default);

    ValueTask<RecordMeasurementReply> RecordBodyWeightAsync(RecordBodyWeightRequest request, CallContext context = default);

    ValueTask<RemoveMeasurementReply> RemoveBodyWeightAsync(RemoveMeasurementRequest request, CallContext context = default);

    ValueTask<RecordMeasurementReply> RecordHeightAsync(RecordHeightRequest request, CallContext context = default);

    ValueTask<RemoveMeasurementReply> RemoveHeightAsync(RemoveMeasurementRequest request, CallContext context = default);

    ValueTask<RecordMeasurementReply> RecordDailyActivityLevelAsync(
        RecordDailyActivityLevelRequest request,
        CallContext context = default);

    ValueTask<RemoveMeasurementReply> RemoveDailyActivityLevelAsync(
        RemoveMeasurementRequest request,
        CallContext context = default);
}

[ProtoContract]
public sealed class GetMeasurementHistoryRequest
{
    [ProtoMember(1)]
    public string PersonId { get; set; } = string.Empty;
}

[ProtoContract]
public sealed class MeasurementHistoryReply
{
    [ProtoMember(1)]
    public DateOnly Today { get; set; }

    [ProtoMember(2)]
    public IList<BodyWeightEntry> BodyWeights { get; } = [];

    [ProtoMember(3)]
    public IList<HeightEntry> Heights { get; } = [];

    [ProtoMember(4)]
    public IList<DailyActivityLevelEntry> DailyActivityLevels { get; } = [];
}

[ProtoContract]
public sealed class BodyWeightEntry
{
    [ProtoMember(1)]
    public DateOnly Day { get; set; }

    [ProtoMember(2)]
    public decimal Kilograms { get; set; }

    [ProtoMember(3)]
    public DateTime RecordedAt { get; set; }
}

[ProtoContract]
public sealed class HeightEntry
{
    [ProtoMember(1)]
    public DateOnly Day { get; set; }

    [ProtoMember(2)]
    public int Centimetres { get; set; }

    [ProtoMember(3)]
    public DateTime RecordedAt { get; set; }
}

[ProtoContract]
public sealed class DailyActivityLevelEntry
{
    [ProtoMember(1)]
    public DateOnly Day { get; set; }

    [ProtoMember(2)]
    public DailyActivityLevel Level { get; set; }

    [ProtoMember(3)]
    public DateTime RecordedAt { get; set; }
}

[ProtoContract]
public sealed class RecordBodyWeightRequest
{
    [ProtoMember(1)]
    public string PersonId { get; set; } = string.Empty;

    [ProtoMember(2)]
    public decimal Kilograms { get; set; }

    [ProtoMember(3)]
    public DateOnly? Day { get; set; }
}

[ProtoContract]
public sealed class RecordHeightRequest
{
    [ProtoMember(1)]
    public string PersonId { get; set; } = string.Empty;

    [ProtoMember(2)]
    public int Centimetres { get; set; }

    [ProtoMember(3)]
    public DateOnly? Day { get; set; }
}

[ProtoContract]
public sealed class RecordDailyActivityLevelRequest
{
    [ProtoMember(1)]
    public string PersonId { get; set; } = string.Empty;

    [ProtoMember(2)]
    public DailyActivityLevel Level { get; set; }

    [ProtoMember(3)]
    public DateOnly? Day { get; set; }
}

[ProtoContract]
public sealed class RecordMeasurementReply
{
    [ProtoMember(1)]
    public DateOnly Day { get; set; }

    [ProtoMember(2)]
    public DateTime RecordedAt { get; set; }
}

[ProtoContract]
public sealed class RemoveMeasurementRequest
{
    [ProtoMember(1)]
    public string PersonId { get; set; } = string.Empty;

    [ProtoMember(2)]
    public DateOnly Day { get; set; }
}

[ProtoContract]
public sealed class RemoveMeasurementReply
{
}

[ProtoContract]
public enum DailyActivityLevel
{
    Unspecified = 0,
    Sedentary = 1,
    MostlySedentary = 2,
    MostlyStandingOrWalking = 3,
    PhysicallyDemanding = 4,
}
