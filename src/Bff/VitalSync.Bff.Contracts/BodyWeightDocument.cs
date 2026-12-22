using System.ComponentModel.DataAnnotations;

namespace VitalSync.Bff.Contracts;

public sealed record BodyWeightDocument(
    [Required(ErrorMessage = "measurements.body-weight.required")] decimal? Kilograms);