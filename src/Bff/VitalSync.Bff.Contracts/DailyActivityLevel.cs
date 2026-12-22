using System.Text.Json.Serialization;

namespace VitalSync.Bff.Contracts;

[JsonConverter(typeof(JsonStringEnumConverter<DailyActivityLevel>))]
public enum DailyActivityLevel
{
    [JsonStringEnumMemberName("sedentary")]
    Sedentary = 0,

    [JsonStringEnumMemberName("mostly-sedentary")]
    MostlySedentary = 1,

    [JsonStringEnumMemberName("mostly-standing-or-walking")]
    MostlyStandingOrWalking = 2,

    [JsonStringEnumMemberName("physically-demanding")]
    PhysicallyDemanding = 3,
}