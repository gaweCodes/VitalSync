using VitalSync.Bff;
using VitalSync.Bff.Preferences;
using VitalSync.Bff.Profile;
using VitalSync.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.Services.AddBackendForFrontend();

var app = builder.Build();
app.UseBackendForFrontend();
app.MapDefaultEndpoints();
app.MapProfileEndpoints();
app.MapPreferencesEndpoints();
await app.RunAsync().ConfigureAwait(false);
