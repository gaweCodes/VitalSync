using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using ProtoBuf.Grpc.ClientFactory;
using VitalSync.Bff.Failures;
using VitalSync.Bff.Identity;
using VitalSync.People.Grpc.Contracts;
using VitalSync.ServiceDefaults;

namespace VitalSync.Bff;

internal static class BackendForFrontend
{
    private const string SuppressAutoDefaultScheme = "Microsoft.AspNetCore.Authentication.SuppressAutoDefaultScheme";

    private static readonly Uri SecurePeopleService = new("https://people-service");
    private static readonly Uri PlainPeopleService = new("http://people-service");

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

        services.AddCodeFirstGrpcClient<IIdentityService>(static (provider, options) => options.Address = PeopleService(provider));
        services.AddCodeFirstGrpcClient<IProfileService>(static (provider, options) => options.Address = PeopleService(provider));
        services.AddCodeFirstGrpcClient<IPreferencesService>(static (provider, options) => options.Address = PeopleService(provider));
        services.AddCodeFirstGrpcClient<IMeasurementsService>(static (provider, options) => options.Address = PeopleService(provider));

        return services;
    }

    private static Uri PeopleService(IServiceProvider provider) =>
        provider.GetRequiredService<IConfiguration>().GetValue<bool>(AspireExtensions.AllowPlainHttpKey)
            ? PlainPeopleService
            : SecurePeopleService;

    public static WebApplication UseBackendForFrontend(this WebApplication app)
    {
        app.UseExceptionHandler();
        app.UseHttpsRedirection();
        app.UseAuthentication();
        app.UseAuthorization();

        return app;
    }
}
