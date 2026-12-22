using System.ComponentModel.DataAnnotations;

namespace VitalSync.Bff.Contracts;

public sealed record HeightDocument(
    [Required(ErrorMessage = "measurements.height.required")] int? Centimetres);