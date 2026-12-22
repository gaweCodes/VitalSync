using VitalSync.Bff;
using VitalSync.Bff.Measurements;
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
app.MapMeasurementsEndpoints();
await app.RunAsync().ConfigureAwait(false);
