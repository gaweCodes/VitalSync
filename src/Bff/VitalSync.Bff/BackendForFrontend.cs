using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using VitalSync.Bff.Failures;
using VitalSync.Bff.Identity;

namespace VitalSync.Bff;

internal static class BackendForFrontend
{
    private const string SuppressAutoDefaultScheme = "Microsoft.AspNetCore.Authentication.SuppressAutoDefaultScheme";

    public static IServiceCollection AddBackendForFrontend(this IServiceCollection services)
    {
        AppContext.SetSwitch(SuppressAutoDefaultScheme, isEnabled: true);

        services.AddAuthentication()
            .AddScheme<AuthenticationSchemeOptions, PlaceholderAuthenticationHandler>(PlaceholderAuthenticationHandler.SchemeName, configureOptions: null);
        services.AddAuthorizationBuilder()
            .SetDefaultPolicy(new AuthorizationPolicyBuilder(PlaceholderAuthenticationHandler.SchemeName)
                .RequireAuthenticatedUser()
                .Build());

        services.AddMemoryCache();
        services.AddSingleton<RememberedPersonIds>();
        services.AddTransient<IClaimsTransformation, PersonIdentification>();

        services.AddValidation();
        services.AddProblemDetails(static options => options.CustomizeProblemDetails = CamelCaseFieldErrors.Apply);
        services.AddExceptionHandler<RpcFailureProblemDetails>();

        return services;
    }

    public static WebApplication UseBackendForFrontend(this WebApplication app)
    {
        app.UseExceptionHandler();
        app.UseHttpsRedirection();
        app.UseAuthentication();
        app.UseAuthorization();

        return app;
    }
}
