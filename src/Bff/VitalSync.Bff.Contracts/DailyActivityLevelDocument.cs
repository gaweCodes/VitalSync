using System.ComponentModel.DataAnnotations;

namespace VitalSync.Bff.Contracts;

public sealed record DailyActivityLevelDocument(
    [Required(ErrorMessage = "measurements.daily-activity-level.required")]
    [EnumDataType(typeof(DailyActivityLevel), ErrorMessage = "measurements.daily-activity-level.unknown")]
    DailyActivityLevel? DailyActivityLevel);