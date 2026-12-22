using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using VitalSync.Bff.Contracts;
using VitalSync.Bff.Identity;
using VitalSync.People.Grpc.Contracts;
using ContractDailyActivityLevel = VitalSync.People.Grpc.Contracts.DailyActivityLevel;
using DailyActivityLevel = VitalSync.Bff.Contracts.DailyActivityLevel;

namespace VitalSync.Bff.Measurements;

internal static class MeasurementsEndpoints
{
    public static RouteGroupBuilder MapMeasurementsEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/measurements")
            .RequireAuthorization()
            .AddEndpointFilter<ForgetRemovedPerson>();

        group.MapGet("/", GetHistoryAsync);
        group.MapPut("/body-weights/{day}", RecordBodyWeightAsync);
        group.MapDelete("/body-weights/{day}", RemoveBodyWeightAsync);
        group.MapPut("/heights/{day}", RecordHeightAsync);
        group.MapDelete("/heights/{day}", RemoveHeightAsync);
        group.MapPut("/daily-activity-levels/{day}", RecordDailyActivityLevelAsync);
        group.MapDelete("/daily-activity-levels/{day}", RemoveDailyActivityLevelAsync);

        return group;
    }

    private static async Task<Ok<MeasurementHistoryDocument>> GetHistoryAsync(
        ClaimsPrincipal user,
        IMeasurementsService measurements,
        CancellationToken cancellationToken)
    {
        var request = new GetMeasurementHistoryRequest { PersonId = PersonClaims.PersonIdOf(user) };
        var reply = await measurements.GetHistoryAsync(request, cancellationToken).ConfigureAwait(false);

        return TypedResults.Ok(new MeasurementHistoryDocument(
            reply.Today,
            [.. reply.BodyWeights.Select(static entry => new BodyWeightEntryDocument(entry.Day, entry.Kilograms, entry.RecordedAt))],
            [.. reply.Heights.Select(static entry => new HeightEntryDocument(entry.Day, entry.Centimetres, entry.RecordedAt))],
            [.. reply.DailyActivityLevels.Select(static entry =>
                new DailyActivityLevelEntryDocument(entry.Day, ToDocument(entry.Level), entry.RecordedAt))]));
    }

    private static async Task<Ok<RecordedMeasurementDocument>> RecordBodyWeightAsync(
        DateOnly day,
        BodyWeightDocument document,
        ClaimsPrincipal user,
        IMeasurementsService measurements,
        CancellationToken cancellationToken)
    {
        var request = new RecordBodyWeightRequest
        {
            PersonId = PersonClaims.PersonIdOf(user),
            Kilograms = document.Kilograms.GetValueOrDefault(),
            Day = day,
        };
        var reply = await measurements.RecordBodyWeightAsync(request, cancellationToken).ConfigureAwait(false);

        return Recorded(reply);
    }

    private static async Task<NoContent> RemoveBodyWeightAsync(
        DateOnly day,
        ClaimsPrincipal user,
        IMeasurementsService measurements,
        CancellationToken cancellationToken)
    {
        await measurements.RemoveBodyWeightAsync(Removal(user, day), cancellationToken).ConfigureAwait(false);

        return TypedResults.NoContent();
    }

    private static async Task<Ok<RecordedMeasurementDocument>> RecordHeightAsync(
        DateOnly day,
        HeightDocument document,
        ClaimsPrincipal user,
        IMeasurementsService measurements,
        CancellationToken cancellationToken)
    {
        var request = new RecordHeightRequest
        {
            PersonId = PersonClaims.PersonIdOf(user),
            Centimetres = document.Centimetres.GetValueOrDefault(),
            Day = day,
        };
        var reply = await measurements.RecordHeightAsync(request, cancellationToken).ConfigureAwait(false);

        return Recorded(reply);
    }

    private static async Task<NoContent> RemoveHeightAsync(
        DateOnly day,
        ClaimsPrincipal user,
        IMeasurementsService measurements,
        CancellationToken cancellationToken)
    {
        await measurements.RemoveHeightAsync(Removal(user, day), cancellationToken).ConfigureAwait(false);

        return TypedResults.NoContent();
    }

    private static async Task<Ok<RecordedMeasurementDocument>> RecordDailyActivityLevelAsync(
        DateOnly day,
        DailyActivityLevelDocument document,
        ClaimsPrincipal user,
        IMeasurementsService measurements,
        CancellationToken cancellationToken)
    {
        var request = new RecordDailyActivityLevelRequest
        {
            PersonId = PersonClaims.PersonIdOf(user),
            Level = ToContract(document.DailyActivityLevel),
            Day = day,
        };
        var reply = await measurements.RecordDailyActivityLevelAsync(request, cancellationToken).ConfigureAwait(false);

        return Recorded(reply);
    }

    private static async Task<NoContent> RemoveDailyActivityLevelAsync(
        DateOnly day,
        ClaimsPrincipal user,
        IMeasurementsService measurements,
        CancellationToken cancellationToken)
    {
        await measurements.RemoveDailyActivityLevelAsync(Removal(user, day), cancellationToken).ConfigureAwait(false);

        return TypedResults.NoContent();
    }

    private static RemoveMeasurementRequest Removal(ClaimsPrincipal user, DateOnly day) =>
        new() { PersonId = PersonClaims.PersonIdOf(user), Day = day };

    private static Ok<RecordedMeasurementDocument> Recorded(RecordMeasurementReply reply) =>
        TypedResults.Ok(new RecordedMeasurementDocument(reply.Day, reply.RecordedAt));

    private static DailyActivityLevel ToDocument(ContractDailyActivityLevel level) => level switch
    {
        ContractDailyActivityLevel.Sedentary => DailyActivityLevel.Sedentary,
        ContractDailyActivityLevel.MostlySedentary => DailyActivityLevel.MostlySedentary,
        ContractDailyActivityLevel.MostlyStandingOrWalking => DailyActivityLevel.MostlyStandingOrWalking,
        ContractDailyActivityLevel.PhysicallyDemanding => DailyActivityLevel.PhysicallyDemanding,
        _ => throw new ArgumentOutOfRangeException(nameof(level), level, "People answered with an unknown daily activity level."),
    };

    private static ContractDailyActivityLevel ToContract(DailyActivityLevel? level) => level switch
    {
        DailyActivityLevel.Sedentary => ContractDailyActivityLevel.Sedentary,
        DailyActivityLevel.MostlySedentary => ContractDailyActivityLevel.MostlySedentary,
        DailyActivityLevel.MostlyStandingOrWalking => ContractDailyActivityLevel.MostlyStandingOrWalking,
        DailyActivityLevel.PhysicallyDemanding => ContractDailyActivityLevel.PhysicallyDemanding,
        _ => throw new ArgumentOutOfRangeException(nameof(level), level, "The daily activity level has no counterpart in the contract."),
    };
}
