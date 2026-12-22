using System.Text.Json.Serialization;

namespace VitalSync.Bff.Contracts;

[JsonConverter(typeof(JsonStringEnumConverter<FirstDayOfWeek>))]
public enum FirstDayOfWeek
{
    [JsonStringEnumMemberName("monday")]
    Monday = 0,

    [JsonStringEnumMemberName("tuesday")]
    Tuesday = 1,

    [JsonStringEnumMemberName("wednesday")]
    Wednesday = 2,

    [JsonStringEnumMemberName("thursday")]
    Thursday = 3,

    [JsonStringEnumMemberName("friday")]
    Friday = 4,

    [JsonStringEnumMemberName("saturday")]
    Saturday = 5,

    [JsonStringEnumMemberName("sunday")]
    Sunday = 6,
}
