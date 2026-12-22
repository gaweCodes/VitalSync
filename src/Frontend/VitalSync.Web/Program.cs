using Microsoft.Extensions.DependencyInjection.Extensions;
using VitalSync.DesignSystem.Accessibility;
using VitalSync.DesignSystem.Patterns.Feedback;
using VitalSync.DesignSystem.Primitives.Actions;
using VitalSync.ServiceDefaults;
using VitalSync.Web.Components;
using VitalSync.Web.Measurements;
using VitalSync.Web.Preferences;
using VitalSync.Web.Profiles;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddOutputCache();
builder.Services.AddScoped<LiveAnnouncer>();
builder.Services.AddScoped<ToastService>();
builder.Services.AddScoped<AlertBannerService>();
builder.Services.TryAddSingleton(TimeProvider.System);
builder.Services.AddHttpClient<ProfileClient>(static client => client.BaseAddress = new Uri("https+http://backend-for-frontend"));
builder.Services.AddHttpClient<PreferencesClient>(static client => client.BaseAddress = new Uri("https+http://backend-for-frontend"));
builder.Services.AddHttpClient<MeasurementsClient>(static client => client.BaseAddress = new Uri("https+http://backend-for-frontend"));

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseHttpsRedirection();

app.UseRequestLocalization(new RequestLocalizationOptions()
    .SetDefaultCulture("de-CH")
    .AddSupportedCultures("de-CH")
    .AddSupportedUICultures("de-CH"));

app.UseAntiforgery();

app.UseOutputCache();

app.MapStaticAssets();

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode()
    .AddAdditionalAssemblies(typeof(Button).Assembly);

app.MapDefaultEndpoints();

app.Run();
