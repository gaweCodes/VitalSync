using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using VitalSync.Bff.Contracts;
using VitalSync.Bff.Identity;
using VitalSync.People.Grpc.Contracts;
using ContractFirstDayOfWeek = VitalSync.People.Grpc.Contracts.FirstDayOfWeek;
using FirstDayOfWeek = VitalSync.Bff.Contracts.FirstDayOfWeek;

namespace VitalSync.Bff.Preferences;

internal static class PreferencesEndpoints
{
    public static IEndpointRouteBuilder MapPreferencesEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var preferences = endpoints.MapGroup("/api/preferences")
            .RequireAuthorization()
            .AddEndpointFilter<ForgetRemovedPerson>();

        preferences.MapGet("/", GetAsync);
        preferences.MapPut("/", SetAsync);

        endpoints.MapGet("/api/time-zones", GetTimeZonesAsync)
            .RequireAuthorization();

        return endpoints;
    }

    private static async Task<Ok<PreferencesDocument>> GetAsync(
        ClaimsPrincipal user,
        IPreferencesService preferences,
        CancellationToken cancellationToken)
    {
        var request = new GetPreferencesRequest { PersonId = PersonClaims.PersonIdOf(user) };
        var reply = await preferences.GetAsync(request, cancellationToken).ConfigureAwait(false);

        return TypedResults.Ok(new PreferencesDocument(reply.TimeZone, ToDocument(reply.FirstDayOfWeek)));
    }

    private static async Task<NoContent> SetAsync(
        PreferencesDocument document,
        ClaimsPrincipal user,
        IPreferencesService preferences,
        CancellationToken cancellationToken)
    {
        var request = new SetPreferencesRequest
        {
            PersonId = PersonClaims.PersonIdOf(user),
            TimeZone = document.TimeZone,
            FirstDayOfWeek = ToContract(document.FirstDayOfWeek),
        };
        await preferences.SetAsync(request, cancellationToken).ConfigureAwait(false);

        return TypedResults.NoContent();
    }

    private static async Task<Ok<IReadOnlyList<TimeZoneDocument>>> GetTimeZonesAsync(
        IPreferencesService preferences,
        CancellationToken cancellationToken)
    {
        var reply = await preferences.GetTimeZonesAsync(new GetTimeZonesRequest(), cancellationToken).ConfigureAwait(false);

        return TypedResults.Ok<IReadOnlyList<TimeZoneDocument>>(
            [.. reply.TimeZones.Select(static zone => new TimeZoneDocument(zone.Id, [.. zone.Aliases]))]);
    }

    private static FirstDayOfWeek ToDocument(ContractFirstDayOfWeek firstDayOfWeek) => firstDayOfWeek switch
    {
        ContractFirstDayOfWeek.Monday => FirstDayOfWeek.Monday,
        ContractFirstDayOfWeek.Tuesday => FirstDayOfWeek.Tuesday,
        ContractFirstDayOfWeek.Wednesday => FirstDayOfWeek.Wednesday,
        ContractFirstDayOfWeek.Thursday => FirstDayOfWeek.Thursday,
        ContractFirstDayOfWeek.Friday => FirstDayOfWeek.Friday,
        ContractFirstDayOfWeek.Saturday => FirstDayOfWeek.Saturday,
        ContractFirstDayOfWeek.Sunday => FirstDayOfWeek.Sunday,
        _ => throw new ArgumentOutOfRangeException(nameof(firstDayOfWeek), firstDayOfWeek, "People answered with an unknown first day of the week."),
    };

    private static ContractFirstDayOfWeek ToContract(FirstDayOfWeek? firstDayOfWeek) => firstDayOfWeek switch
    {
        FirstDayOfWeek.Monday => ContractFirstDayOfWeek.Monday,
        FirstDayOfWeek.Tuesday => ContractFirstDayOfWeek.Tuesday,
        FirstDayOfWeek.Wednesday => ContractFirstDayOfWeek.Wednesday,
        FirstDayOfWeek.Thursday => ContractFirstDayOfWeek.Thursday,
        FirstDayOfWeek.Friday => ContractFirstDayOfWeek.Friday,
        FirstDayOfWeek.Saturday => ContractFirstDayOfWeek.Saturday,
        FirstDayOfWeek.Sunday => ContractFirstDayOfWeek.Sunday,
        _ => throw new ArgumentOutOfRangeException(nameof(firstDayOfWeek), firstDayOfWeek, "The first day of the week has no counterpart in the contract."),
    };
}
