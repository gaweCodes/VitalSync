using ProtoBuf;
using ProtoBuf.Grpc;
using ProtoBuf.Grpc.Configuration;

namespace BrokenGrpcContracts;

[Service]
public interface IBrokenService
{
    ValueTask<PlainReply> DuplicateAsync(DuplicateFieldRequest request, CallContext context = default);

    ValueTask<PlainReply> InvalidAsync(InvalidFieldRequest request, CallContext context = default);
}

[ProtoContract]
public sealed class DuplicateFieldRequest
{
    [ProtoMember(1)]
    public string First { get; set; } = string.Empty;

    [ProtoMember(1)]
    public string Second { get; set; } = string.Empty;
}

[ProtoContract]
public sealed class InvalidFieldRequest
{
    [ProtoMember(0)]
    public string Zero { get; set; } = string.Empty;

    [ProtoMember(19500)]
    public string Reserved { get; set; } = string.Empty;
}

public sealed class PlainReply
{
    public string Value { get; set; } = string.Empty;
}
