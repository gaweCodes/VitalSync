using System.ComponentModel.DataAnnotations;

namespace VitalSync.Bff.Contracts;

public sealed record PreferencesDocument(
    [Required(ErrorMessage = "preferences.time-zone.required")] string TimeZone,
    [Required(ErrorMessage = "preferences.first-day-of-week.required")]
    [EnumDataType(typeof(FirstDayOfWeek), ErrorMessage = "preferences.first-day-of-week.unknown")]
    FirstDayOfWeek? FirstDayOfWeek);
