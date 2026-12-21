using System.Text.Json.Serialization;

namespace VitalSync.Bff.Contracts;

[JsonConverter(typeof(JsonStringEnumConverter<BiologicalSex>))]
public enum BiologicalSex
{
    [JsonStringEnumMemberName("female")]
    Female = 0,

    [JsonStringEnumMemberName("male")]
    Male = 1,

    [JsonStringEnumMemberName("diverse")]
    Diverse = 2,
}
