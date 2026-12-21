using System.Text.Json;
using Microsoft.AspNetCore.Http;

namespace VitalSync.Bff.Failures;

internal static class CamelCaseFieldErrors
{
    public static void Apply(ProblemDetailsContext context)
    {
        if (context.ProblemDetails is not HttpValidationProblemDetails validation)
        {
            return;
        }

        var errors = validation.Errors
            .GroupBy(static field => JsonNamingPolicy.CamelCase.ConvertName(field.Key))
            .ToDictionary(static field => field.Key, static field => field.SelectMany(static errors => errors.Value).ToArray());

        validation.Errors.Clear();
        foreach (var (field, codes) in errors)
        {
            validation.Errors[field] = codes;
        }
    }
}
