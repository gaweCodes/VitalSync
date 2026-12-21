using System.ComponentModel.DataAnnotations;

namespace VitalSync.Bff.Contracts;

public sealed record ProfileDocument(
    [Required(ErrorMessage = "profile.display-name.required")] string DisplayName,
    DateOnly? DateOfBirth,
    [EnumDataType(typeof(BiologicalSex), ErrorMessage = "profile.biological-sex.unknown")] BiologicalSex? BiologicalSex);
