namespace VitalSync.Grpc;

public sealed record RpcFailure(string Code, string Message, string? Target);
