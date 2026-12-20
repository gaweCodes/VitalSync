using System.Text.Json;

namespace VitalSync.Bff.Profile;

internal sealed record ProfileDocument(string DisplayName, DateOnly? DateOfBirth, BiologicalSex? BiologicalSex)
{
    public const string DisplayNameRequired = "profile.display-name.required";
    public const string BiologicalSexUnknown = "profile.biological-sex.unknown";

    public Dictionary<string, string[]> ShapeErrors()
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);

        if (DisplayName is null)
        {
            errors[FieldOf(nameof(DisplayName))] = [DisplayNameRequired];
        }

        if (BiologicalSex is { } biologicalSex && !Enum.IsDefined(biologicalSex))
        {
            errors[FieldOf(nameof(BiologicalSex))] = [BiologicalSexUnknown];
        }

        return errors;
    }

    private static string FieldOf(string propertyName) => JsonNamingPolicy.CamelCase.ConvertName(propertyName);
}
