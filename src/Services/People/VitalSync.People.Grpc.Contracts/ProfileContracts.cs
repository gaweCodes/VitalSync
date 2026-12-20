using ProtoBuf;
using ProtoBuf.Grpc;
using ProtoBuf.Grpc.Configuration;

namespace VitalSync.People.Grpc.Contracts;

[Service]
public interface IProfileService
{
    ValueTask<ProfileReply> GetAsync(GetProfileRequest request, CallContext context = default);

    ValueTask<ChangeProfileReply> ChangeAsync(ChangeProfileRequest request, CallContext context = default);
}

[ProtoContract]
public sealed class GetProfileRequest
{
    [ProtoMember(1)]
    public string PersonId { get; set; } = string.Empty;
}

[ProtoContract]
public sealed class ProfileReply
{
    [ProtoMember(1)]
    public string DisplayName { get; set; } = string.Empty;

    [ProtoMember(2)]
    public DateOnly? DateOfBirth { get; set; }

    [ProtoMember(3)]
    public BiologicalSex BiologicalSex { get; set; }
}

[ProtoContract]
public sealed class ChangeProfileRequest
{
    [ProtoMember(1)]
    public string PersonId { get; set; } = string.Empty;

    [ProtoMember(2)]
    public string DisplayName { get; set; } = string.Empty;

    [ProtoMember(3)]
    public DateOnly? DateOfBirth { get; set; }

    [ProtoMember(4)]
    public BiologicalSex BiologicalSex { get; set; }
}

[ProtoContract]
public sealed class ChangeProfileReply
{
}

[ProtoContract]
public enum BiologicalSex
{
    Unspecified = 0,
    Female = 1,
    Male = 2,
    Diverse = 3,
}
