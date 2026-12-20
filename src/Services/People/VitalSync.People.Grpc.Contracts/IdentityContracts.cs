using ProtoBuf;
using ProtoBuf.Grpc;
using ProtoBuf.Grpc.Configuration;

namespace VitalSync.People.Grpc.Contracts;

[Service]
public interface IIdentityService
{
    ValueTask<SignInReply> SignInAsync(SignInRequest request, CallContext context = default);
}

[ProtoContract]
public sealed class SignInRequest
{
    [ProtoMember(1)]
    public string Issuer { get; set; } = string.Empty;

    [ProtoMember(2)]
    public string Subject { get; set; } = string.Empty;

    [ProtoMember(3)]
    public string DisplayName { get; set; } = string.Empty;
}

[ProtoContract]
public sealed class SignInReply
{
    [ProtoMember(1)]
    public string PersonId { get; set; } = string.Empty;
}
