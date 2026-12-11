using GaWeCodes.Thessera.Application.ReadModels;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VitalSync.People.Application.Measurements.Commands;
using VitalSync.People.Application.Measurements.Queries.GetMeasurementHistory;
using VitalSync.People.Application.Persons.Queries.GetPreferences;
using VitalSync.People.Application.Persons.Queries.GetProfile;
using VitalSync.People.Application.ProfilePictures.Commands.UploadProfilePicture;
using VitalSync.People.Application.ProfilePictures.Queries.GetProfilePicture;
using VitalSync.People.Domain.Measurements;
using VitalSync.People.Domain.Persons;
using VitalSync.People.Domain.ProfilePictures;
using VitalSync.People.Infrastructure.Identities;
using VitalSync.People.Infrastructure.Measurements.ReadModels;
using VitalSync.People.Infrastructure.Persistence;
using VitalSync.People.Infrastructure.Persons.ReadModels;
using VitalSync.People.Infrastructure.ProfilePictures;
using VitalSync.People.Infrastructure.ProfilePictures.ReadModels;

namespace VitalSync.People.Infrastructure;

public static class PeopleInfrastructureExtensions
{
    public static IServiceCollection AddPeopleInfrastructure(this IServiceCollection services, string readConnectionString)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(readConnectionString);

        services.AddDbContext<PeopleReadDbContext>(options => options.UseNpgsql(readConnectionString));

        services.AddScoped<IProfileStore, ProfileStore>();
        services.AddScoped<IPreferencesStore, PreferencesStore>();
        services.AddScoped<IPersonTimeZones, PersonTimeZones>();
        services.AddScoped<RecordedDays>();
        services.AddScoped<IProfilePictureStore, ProfilePictureStore>();
        services.AddScoped<IMeasurementHistoryStore, MeasurementHistoryStore>();

        services.AddSingleton<IProfilePictureProcessor, ProfilePictureProcessor>();

        services.AddScoped<IStagedReadModelRebuilder<Person, PersonId>, PersonReadModelRebuilder>();
        services.AddScoped<IStagedReadModelRebuilder<ProfilePicture, PersonId>, ProfilePictureReadModelRebuilder>();
        services.AddScoped<IStagedReadModelRebuilder<MeasurementHistory, PersonId>, MeasurementHistoryReadModelRebuilder>();

        services.AddSingleton<OrphanedAuthenticatedIdentitySweep>();

        return services;
    }

    public static IServiceCollection AddPeopleBackgroundWork(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddHostedService<OrphanedAuthenticatedIdentitySweepService>();

        return services;
    }
}