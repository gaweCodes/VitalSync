using System.Text.Json.Serialization;

namespace VitalSync.Bff.Profile;

[JsonConverter(typeof(JsonStringEnumConverter<BiologicalSex>))]
internal enum BiologicalSex
{
    [JsonStringEnumMemberName("female")]
    Female = 1,

    [JsonStringEnumMemberName("male")]
    Male = 2,

    [JsonStringEnumMemberName("diverse")]
    Diverse = 3,
}
