using System.Globalization;
using GaWeCodes.Thessera;
using GaWeCodes.Thessera.Core.DependencyInjection;
using GaWeCodes.Thessera.Gdpr;
using VitalSync.People.Application.Persons.Commands.RemovePerson;
using VitalSync.People.Domain.Measurements;
using VitalSync.People.Domain.Persons;
using VitalSync.People.Infrastructure.Persistence;

namespace VitalSync.People.Infrastructure;

public static class PeopleComposition
{
    public const string ContextName = "people";

    public static readonly TimeSpan TombstoneRetention = TimeSpan.FromDays(30);

    public static ThesseraOptions ComposePeople(this ThesseraOptions options, PeopleCompositionSettings settings)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(settings);

        return options
            .AddHandlersFrom(typeof(RemovePersonCommand).Assembly)
            .AddHandlersFrom(typeof(PeopleWriteDbContext).Assembly)
            .AddDomainEventsFrom(typeof(Person).Assembly)
            .UseEfCoreStateStore<PeopleWriteDbContext>(settings.WriteConnectionString)
            .UseMartenEventStore(settings.WriteConnectionString, typeof(MeasurementHistory))
            .UseWolverineMessaging(settings.MessagingUri, settings.IntegrationEventExchangeName, ContextName)
            .UseGdpr(
                settings.KeyStoreConnectionString,
                settings.MasterKey,
                TombstoneRetention,
                subjectId => new RemovePersonCommand(new PersonId(Guid.Parse(subjectId, CultureInfo.InvariantCulture))))
            .UseKeyedPseudonyms(settings.PseudonymSecrets.CurrentVersion, settings.PseudonymSecrets.Secrets);
    }
}
