using ProtoBuf.Grpc.ClientFactory;
using VitalSync.Bff;
using VitalSync.Bff.Profile;
using VitalSync.People.Grpc.Contracts;
using VitalSync.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.Services.AddBackendForFrontend();

var peopleService = new Uri("https+http://people-service");
builder.Services.AddCodeFirstGrpcClient<IIdentityService>(options => options.Address = peopleService);
builder.Services.AddCodeFirstGrpcClient<IProfileService>(options => options.Address = peopleService);

var app = builder.Build();
app.UseBackendForFrontend();
app.MapDefaultEndpoints();
app.MapProfileEndpoints();
await app.RunAsync().ConfigureAwait(false);
