using Grpc.Core;
using VitalSync.People.Domain.Persons;

namespace VitalSync.People.Api;

internal static class PersonIdArgument
{
    public static PersonId Parse(string value) =>
        Guid.TryParse(value, out var id)
            ? new PersonId(id)
            : throw new RpcException(new Status(StatusCode.InvalidArgument, $"'{value}' is not a valid person id."));
}
