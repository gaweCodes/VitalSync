using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using VitalSync.Bff.Identity;
using VitalSync.People.Grpc.Contracts;
using ContractBiologicalSex = VitalSync.People.Grpc.Contracts.BiologicalSex;

namespace VitalSync.Bff.Profile;

internal static class ProfileEndpoints
{
    public static RouteGroupBuilder MapProfileEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/profile")
            .RequireAuthorization()
            .AddEndpointFilter<ForgetRemovedPerson>();

        group.MapGet("/", GetAsync);
        group.MapPut("/", ChangeAsync);

        return group;
    }

    private static async Task<Ok<ProfileDocument>> GetAsync(
        ClaimsPrincipal user,
        IProfileService profiles,
        CancellationToken cancellationToken)
    {
        var request = new GetProfileRequest { PersonId = PersonClaims.PersonIdOf(user) };
        var reply = await profiles.GetAsync(request, cancellationToken).ConfigureAwait(false);

        return TypedResults.Ok(new ProfileDocument(reply.DisplayName, reply.DateOfBirth, ToDocument(reply.BiologicalSex)));
    }

    private static async Task<Results<NoContent, ValidationProblem>> ChangeAsync(
        ProfileDocument profile,
        ClaimsPrincipal user,
        IProfileService profiles,
        CancellationToken cancellationToken)
    {
        var shapeErrors = profile.ShapeErrors();
        if (shapeErrors.Count > 0)
        {
            return TypedResults.ValidationProblem(shapeErrors);
        }

        var request = new ChangeProfileRequest
        {
            PersonId = PersonClaims.PersonIdOf(user),
            DisplayName = profile.DisplayName,
            DateOfBirth = profile.DateOfBirth,
            BiologicalSex = ToContract(profile.BiologicalSex),
        };
        await profiles.ChangeAsync(request, cancellationToken).ConfigureAwait(false);

        return TypedResults.NoContent();
    }

    private static BiologicalSex? ToDocument(ContractBiologicalSex biologicalSex) => biologicalSex switch
    {
        ContractBiologicalSex.Unspecified => null,
        ContractBiologicalSex.Female => BiologicalSex.Female,
        ContractBiologicalSex.Male => BiologicalSex.Male,
        ContractBiologicalSex.Diverse => BiologicalSex.Diverse,
        _ => throw new ArgumentOutOfRangeException(nameof(biologicalSex), biologicalSex, "People answered with an unknown biological sex."),
    };

    private static ContractBiologicalSex ToContract(BiologicalSex? biologicalSex) => biologicalSex switch
    {
        null => ContractBiologicalSex.Unspecified,
        BiologicalSex.Female => ContractBiologicalSex.Female,
        BiologicalSex.Male => ContractBiologicalSex.Male,
        BiologicalSex.Diverse => ContractBiologicalSex.Diverse,
        _ => throw new ArgumentOutOfRangeException(nameof(biologicalSex), biologicalSex, "The biological sex has no counterpart in the contract."),
    };
}
